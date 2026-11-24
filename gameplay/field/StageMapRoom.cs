// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// One room of the installed <c>disc1/STG/STGMAP.BIN</c>: the memory image the game loads at <see cref="Base"/>, with
/// what the field's actors need from it: the room's video memory (texture pages and colour rows) and its sprite sets,
/// motion banks 0–4 (<see cref="ActorMotionBanks"/>).
/// </summary>
/// <remarks>
/// Layout, established by data inspection of all 1,159 rooms:
/// <list type="bullet">
/// <item>A room starts on a 2,048-byte boundary with a table of u32 section addresses from <see cref="Base"/>, ending at
/// the first 0. Section 0 always sits at +0x100 and section 1 at +0x120, so every room starts with the same eight bytes
/// (<see cref="Signature"/>); a room runs to the next one.</item>
/// <item>Section 1: 8 bytes, then 18 video memory slots of eight u16: a flag (0: the slot is loaded), the y of its
/// 256-colour row, 256, 1, then the page's x, y, width (halfwords) and height.</item>
/// <item>Section 20 holds 256-colour rows, 512 bytes each: in 1,149 rooms one for each loaded slot, in slot order; nine
/// rooms have one or two rows fewer or more than loaded slots (108, 112, 439, 960, …), where which slot a row belongs to
/// is not established and the rows are given to the slots in order as far as they go.</item>
/// <item>Sections 21 on are the loaded slots' pages in slot order: <see cref="Lzss"/> streams of 64 or 128 halfwords by
/// 256, one or more to a section; each stream goes to the next loaded slot of nonzero width and is put at its place at the stream's own width (a 128-wide stream in a slot marked 64 wide also covers the page beside it, rooms 26 and 763).</item>
/// <item>Sections 4–8 are the motion banks 0–4: a <see cref="SpriteSet"/> or a single 0 word. The executable's resource
/// lookup (its code, the user's allowed last resort) returns, for resource ids 400–499, the word at index id − 396 of
/// the table at 0x8015B000, so resource 400 + bank is section 4 + bank. Sections 9–13 (resources 209–214 and 405–409)
/// are another format and hold no sprite sets in any room.</item>
/// </list>
/// </remarks>
public sealed class StageMapRoom
{
    public const string File = "STG/STGMAP.BIN";
    public const uint Base = 0x8015B000;
    public const int Alignment = 2048, Slots = 18, FirstBank = 4, Banks = 5, ColoursSection = 20, PagesSection = 21;
    public static ReadOnlySpan<byte> Signature => [0x00, 0xB1, 0x15, 0x80, 0x20, 0xB1, 0x15, 0x80];

    /// <summary>A video memory slot of section 1.</summary>
    public readonly record struct Slot(bool Loaded, int ColourRow, int X, int Y, int Width, int Height);

    public int Index { get; }
    /// <summary>The room's section offsets, relative to its start.</summary>
    public IReadOnlyList<int> Sections { get; }
    public IReadOnlyList<Slot> VramSlots { get; }
    /// <summary>Motion banks 0–4; null where the room's bank is empty.</summary>
    public IReadOnlyList<SpriteSet?> MotionBanks { get; }
    /// <summary>
    /// The loaded slots the room holds no page for (set by <see cref="Vram"/>): 0 in most rooms; room 108 marks seven
    /// slots loaded and stores six pages. What the game shows there (presumably what an earlier room left in video
    /// memory) is not established; here those slots stay 0.
    /// </summary>
    public int UnfilledSlots { get; private set; }

    private readonly byte[] _room;
    private FieldVram? _vram;

    private StageMapRoom(int index, byte[] room)
    {
        Index = index; _room = room;
        var sections = new List<int>();
        for (int at = 0; at + 4 <= 0x100; at += 4)
        {
            uint address = BinaryPrimitives.ReadUInt32LittleEndian(room.AsSpan(at));
            if (address == 0) break;
            long offset = (long)address - Base;
            if (offset < 0x100 || offset >= room.Length) throw new InvalidDataException($"STGMAP room {index} section {sections.Count} lies outside the room.");
            sections.Add((int)offset);
        }
        if (sections.Count < FirstBank + Banks + 1) throw new InvalidDataException($"STGMAP room {index} has {sections.Count} sections.");
        Sections = sections;
        var slots = new Slot[Slots];
        for (int i = 0; i < Slots; i++)
        {
            int record = sections[1] + 8 + 16 * i;
            ushort Word(int k) => BinaryPrimitives.ReadUInt16LittleEndian(room.AsSpan(record + 2 * k));
            slots[i] = new Slot(Word(0) == 0, Word(1), Word(4), Word(5), Word(6), Word(7));
        }
        VramSlots = slots;
        var banks = new SpriteSet?[Banks];
        for (int bank = 0; bank < Banks; bank++)
        {
            int at = sections[FirstBank + bank], length = SectionLength(FirstBank + bank);
            banks[bank] = SpriteSet.IsSet(room, at, length) ? SpriteSet.Decode(room, at, length) : null;
            if (banks[bank] is null && length > 4) throw new InvalidDataException($"STGMAP room {index} bank {bank} is not a sprite set.");
        }
        MotionBanks = banks;
    }

    private int SectionLength(int section) => (section + 1 < Sections.Count ? Sections[section + 1] : _room.Length) - Sections[section];

    /// <summary>
    /// The room's video memory: each loaded slot's page and colour row (the rest of video memory is 0). Decoded on first
    /// use; the pages are about 7 LZSS streams of 32 KB.
    /// </summary>
    public FieldVram Vram => _vram ??= LoadVram();

    private FieldVram LoadVram()
    {
        var loaded = new List<Slot>();
        foreach (var slot in VramSlots) if (slot.Loaded) loaded.Add(slot);
        if (Sections.Count <= PagesSection) throw new InvalidDataException($"STGMAP room {Index} has no texture pages.");
        int colours = Sections[ColoursSection], rows = SectionLength(ColoursSection) / 512;
        var vram = new FieldVram();
        for (int i = 0; i < Math.Min(rows, loaded.Count); i++) vram.Upload(0, loaded[i].ColourRow, 256, 1, _room.AsSpan(colours + 512 * i, 512));
        // One stream to each loaded slot, in order, put at the slot's place at the stream's own width: a 128-halfword
        // stream in a slot marked 64 wide covers the page beside it too (rooms 26 and 763).
        int section = PagesSection, at = Sections[PagesSection], slotIndex = 0;
        while (slotIndex < loaded.Count)
        {
            // A loaded slot of width 0 (room 454) has a colour row and no page.
            if (loaded[slotIndex].Width == 0) { slotIndex++; continue; }
            int end = section + 1 < Sections.Count ? Sections[section + 1] : _room.Length;
            if (at + 4 > end || BinaryPrimitives.ReadInt32LittleEndian(_room.AsSpan(at)) is not (0x8000 or 0x10000))
            {
                if (++section >= Sections.Count) { UnfilledSlots = loaded.Count - slotIndex; break; }
                at = Sections[section];
                continue;
            }
            byte[] page = Lzss.Decode(_room, at, out int consumed);
            at = (at + consumed + 3) & ~3;
            var slot = loaded[slotIndex++];
            int width = page.Length / 2 / slot.Height;
            if (width * slot.Height * 2 != page.Length) throw new InvalidDataException($"STGMAP room {Index}: a {page.Length}-byte page does not fit a slot {slot.Height} high.");
            vram.Upload(slot.X, slot.Y, width, slot.Height, page);
        }
        return vram;
    }

    /// <summary>The room starts in the installed STGMAP.BIN: every 2,048-byte boundary that begins with the signature.</summary>
    public static int[] Starts(Stream file)
    {
        var starts = new List<int>();
        Span<byte> head = stackalloc byte[8];
        for (long at = 0; at + 8 <= file.Length; at += Alignment)
        {
            file.Position = at;
            file.ReadExactly(head);
            if (head.SequenceEqual(Signature)) starts.Add((int)at);
        }
        return starts.ToArray();
    }

    /// <summary>Reads room <paramref name="index"/> given the file and its <see cref="Starts"/>.</summary>
    public static StageMapRoom Read(Stream file, int[] starts, int index)
    {
        if (index < 0 || index >= starts.Length) throw new ArgumentOutOfRangeException(nameof(index));
        long end = index + 1 < starts.Length ? starts[index + 1] : file.Length;
        var room = new byte[end - starts[index]];
        file.Position = starts[index];
        file.ReadExactly(room);
        return new StageMapRoom(index, room);
    }
}
