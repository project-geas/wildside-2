// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.IO;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// One slot of the installed <c>disc1/STG/STGEVT.BIN</c>: a 0x16000-byte memory image the game loads at
/// <see cref="Base"/>. It owns the slot's header, its pointer list P0–P6, the entry points, the init script, the
/// mapping from the u16 script addresses to slot offsets and the slot's valid length. The bytes are read from the
/// installation unchanged.
/// </summary>
/// <remarks>
/// <para>Layout (established by data inspection of all 120 slots):</para>
/// <list type="bullet">
/// <item>+0x00..0x3F is a PS-X EXE header without its first 16 bytes: +0x00 the start address, +0x08 the load address
/// <see cref="Base"/> + 0x40, +0x0C the text size, +0x3C "Sony". Only the first 0x40 + text size bytes are valid; the
/// rest of the image is stale.</item>
/// <item>+0x40 holds seven u32 pointers P0–P6. P0 is a table of u16 script entries that runs up to P3; P3 holds the u16
/// entry of the init script. P1 points into native code, P2 to 0x14-byte records, P4 and P5 to identity tables and P6
/// is 0x58. In slots 6–11 and 63 the entry table itself starts at 0x5C (149 entries); slot 119 has one entry; slots
/// 42, 64 and 87 are stubs. P1, P2, P4, P5 and P6 are kept here for their owners; the compiler reads only P0 and P3.</item>
/// <item>A u16 script address names the slot offset <c>(address - 0x5000) &amp; 0xFFFF</c> (the low half of
/// <see cref="Base"/> + offset).</item>
/// </list>
/// </remarks>
public sealed partial class EventSlot
{
    /// <summary>The installed file, relative to disc 1's folder. Disc 2's copy is byte-identical.</summary>
    public const string File = "STG/STGEVT.BIN";
    public const int Size = 0x16000;
    public const uint Base = 0x80145000;
    /// <summary>The first byte after the header and the pointer list that script code may occupy.</summary>
    public const int ScriptStart = 0x40;

    public int Index { get; }
    public ReadOnlyMemory<byte> Image { get; }
    /// <summary>0x40 + the header's text size: bytes at or past it are stale and never decoded.</summary>
    public int ValidLength { get; }
    /// <summary>P0–P6 as slot offsets, or -1 where a pointer lies outside the valid image (slot 119's P5 and P6).</summary>
    public int[] Pointers { get; }
    /// <summary>The slot offset of each u16 entry in the P0 table, in table order.</summary>
    public int[] Entries { get; }
    /// <summary>The slot offset of the init script named by the u16 at P3.</summary>
    public int Init { get; }

    public EventSlot(int index, ReadOnlyMemory<byte> image)
    {
        if (image.Length != Size) throw new InvalidDataException($"STGEVT slot {index} is {image.Length} bytes, not {Size}.");
        Index = index; Image = image;
        var bytes = image.Span;
        if (BinaryPrimitives.ReadUInt32LittleEndian(bytes[0x08..]) != Base + ScriptStart)
            throw new InvalidDataException($"STGEVT slot {index} does not load at {Base + ScriptStart:X8}.");
        uint text = BinaryPrimitives.ReadUInt32LittleEndian(bytes[0x0C..]);
        if (text == 0 || text > Size - ScriptStart) throw new InvalidDataException($"STGEVT slot {index} has text size {text:X}.");
        ValidLength = ScriptStart + (int)text;
        Pointers = new int[7];
        for (int i = 0; i < Pointers.Length; i++)
        {
            long offset = (long)BinaryPrimitives.ReadUInt32LittleEndian(bytes[(0x40 + 4 * i)..]) - Base;
            Pointers[i] = offset >= 0 && offset < ValidLength ? (int)offset : -1;
        }
        int table = Pointers[0], init = Pointers[3];
        if (table < ScriptStart || init < table || init + 2 > ValidLength || (init - table) % 2 != 0)
            throw new InvalidDataException($"STGEVT slot {index} has no entry table (P0 {table:X}, P3 {init:X}).");
        Entries = new int[(init - table) / 2];
        for (int i = 0; i < Entries.Length; i++) Entries[i] = OffsetOf(BinaryPrimitives.ReadUInt16LittleEndian(bytes[(table + 2 * i)..]));
        Init = OffsetOf(BinaryPrimitives.ReadUInt16LittleEndian(bytes[init..]));
    }

    /// <summary>The slot offset a u16 script address names.</summary>
    public static int OffsetOf(ushort address) => (address - 0x5000) & 0xFFFF;

    /// <summary>Where this image lies in memory: <see cref="Base"/> for an STGEVT slot, a block's own origin otherwise.</summary>
    public uint Origin { get; } = Base;
    /// <summary>The first offset script code may occupy: <see cref="ScriptStart"/> for an STGEVT slot.</summary>
    public int CodeStart { get; } = ScriptStart;

    /// <summary>The image offset a u16 script address names (the address's low half less the origin's).</summary>
    public int Offset(ushort address) => (address - (int)(Origin & 0xFFFF)) & 0xFFFF;

    /// <summary>
    /// An event program outside STGEVT.BIN: a block the game loads at <paramref name="origin"/> and runs from
    /// <paramref name="entry"/> (its one entry, also its init), as slot <paramref name="index"/> (the game's own number for
    /// it, e.g. −10 for the communicator's). It has no PS-X header or pointer list.
    /// </summary>
    public static EventSlot Block(int index, ReadOnlyMemory<byte> image, uint origin, int entry) => new(index, image, origin, entry);

    private EventSlot(int index, ReadOnlyMemory<byte> image, uint origin, int entry)
    {
        if (entry < 0 || entry >= image.Length) throw new InvalidDataException($"Event block {index} has no entry at {entry:X}.");
        Index = index; Image = image; Origin = origin; CodeStart = entry;
        ValidLength = image.Length;
        Pointers = [];
        Entries = [entry];
        Init = entry;
    }

    /// <summary>The u16 script address of a slot offset below 0x10000.</summary>
    public static ushort AddressOf(int offset) => (ushort)(offset + 0x5000);

    /// <summary>True when the absolute address lies in this slot's valid image.</summary>
    public bool Contains(uint address) => address >= Origin && address - Origin < (uint)ValidLength;

    /// <summary>Reads slot <paramref name="index"/> of the installed STGEVT.BIN.</summary>
    public static EventSlot Read(RetailInstallation installation, int index)
    {
        using var file = new FileStream(Path.Combine(installation.DiscPath(RetailDiscs.First), File), FileMode.Open, FileAccess.Read);
        if (index < 0 || (long)(index + 1) * Size > file.Length) throw new ArgumentOutOfRangeException(nameof(index), $"STGEVT.BIN has no slot {index}.");
        var image = new byte[Size];
        file.Position = (long)index * Size;
        file.ReadExactly(image);
        return new EventSlot(index, image);
    }

    /// <summary>The number of slots in the installed STGEVT.BIN (120 on the retail disc).</summary>
    public static int Count(RetailInstallation installation) =>
        (int)(new FileInfo(Path.Combine(installation.DiscPath(RetailDiscs.First), File)).Length / Size);
}
