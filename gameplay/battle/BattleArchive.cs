// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Battle;

/// <summary>
/// BTL/BATL.BIN, the battle data: <see cref="Count"/> entries at the sectors WILDARM2.EXE lists at
/// <see cref="IndexOffset"/> (<see cref="Count"/> + 1 rising 16-bit sector numbers, each entry ending where the next starts). Every entry
/// is a container: a 32-bit offset of its first part (8 × n), then n (offset, size) pairs, offsets from the entry's
/// start. Most parts of 4 bytes hold 0: empty slots.
/// </summary>
/// <remarks>
/// Established by data inspection: the index's 1,319 numbers rise and the last, 18707, is one sector short of the file's
/// 18,708; every entry's parts lie inside it. Entries 3 + 2s and 4 + 2s are battle stage s (<see cref="BattleStage"/>);
/// the battle units' entries follow from 313.
/// </remarks>
public sealed class BattleArchive
{
    public const string File = "BTL/BATL.BIN";
    /// <summary>The index's file offset in WILDARM2.EXE (0x80026E04).</summary>
    public const int IndexOffset = 0x164E0;
    public const int Count = 1318, SectorSize = 2048;

    private readonly byte[] _file;
    private readonly int[] _sectors;

    private BattleArchive(byte[] file, int[] sectors) { _file = file; _sectors = sectors; }

    /// <summary>Reads the index from the installed executable and checks it against the installed BATL.BIN.</summary>
    public static BattleArchive Open(ReadOnlySpan<byte> executable, byte[] file)
    {
        if (executable.Length < IndexOffset + 2 * (Count + 1)) throw new InvalidDataException("WILDARM2.EXE is too short for the battle index.");
        var sectors = new int[Count + 1];
        for (int i = 0; i <= Count; i++)
        {
            sectors[i] = BitConverter.ToUInt16(executable[(IndexOffset + 2 * i)..]);
            if (i > 0 && sectors[i] < sectors[i - 1]) throw new InvalidDataException($"The battle index falls at entry {i}.");
        }
        if ((long)sectors[Count] * SectorSize > file.Length) throw new InvalidDataException("The battle index runs past BATL.BIN's end.");
        return new BattleArchive(file, sectors);
    }

    /// <summary>The number of parts of entry <paramref name="entry"/>.</summary>
    public int Parts(int entry) => (int)BitConverter.ToUInt32(Entry(entry)) / 8;

    /// <summary>Part <paramref name="part"/> of entry <paramref name="entry"/>.</summary>
    public ReadOnlySpan<byte> Part(int entry, int part)
    {
        var data = Entry(entry);
        int parts = (int)BitConverter.ToUInt32(data) / 8;
        if ((uint)part >= (uint)parts) throw new InvalidDataException($"Battle entry {entry} has no part {part}.");
        int offset = (int)BitConverter.ToUInt32(data[(8 * part)..]), size = (int)BitConverter.ToUInt32(data[(8 * part + 4)..]);
        if (offset < 8 * parts || size < 0 || offset + size > data.Length) throw new InvalidDataException($"Battle entry {entry}'s part {part} lies outside it.");
        return data.Slice(offset, size);
    }

    /// <summary>
    /// The battle's common pages, entry 0's parts 23 to 31: four pairs of a colour line (256 colours, 512 bytes) and an
    /// LZSS 4-bit page of 256 by 256 (parts 23/24, 26/27, 28/29, 30/31; part 25 a page without its own line). Part 27 is
    /// the head-up page Lock On's drawer (group 23, 0x801CB3F0 and 0x801CB798) cuts its letters and frame from: letters
    /// A–P, Q–Z, '-' and '!' and the digits at v 32 in 6 by 8 cells, small digits 4 by 5 at v 8, the frame pieces at
    /// v 0–24; the drawer takes its colours from line 485 (0x800DBAC0 with y 0x1E5). The battle loads them (0x800AEB90,
    /// for k = 0, 1, 2): section 26 + 2k to colour line 485 + k (256 by 1) and section 27 + 2k to the page at x 640 +
    /// 64k, y 0; section 23 goes to line 490 and sections 24 and 25 to the pages at x 896 and 960 (0x800AE884).
    /// </summary>
    public (byte[] Pixels, ushort[] Colours) HeadUpPage()
    {
        var pixels = Lzss.Decode(Part(0, 27).ToArray(), 0);
        if (pixels.Length != 0x8000) throw new InvalidDataException("Battle entry 0's part 27 is not one 4-bit page.");
        var line = Part(0, 26);
        var colours = new ushort[line.Length / 2];
        for (int i = 0; i < colours.Length; i++) colours[i] = BitConverter.ToUInt16(line[(2 * i)..]);
        return (pixels, colours);
    }

    /// <summary>
    /// The battle's common unit pages (0x800AE884): entry 0's part 23 to colour line 490 (256 × 1) and parts 24 and 25
    /// to the 4-bit texture pages at (896, 0) and (960, 0) (64 × 256 halfwords each), which hold shared weapon and hair
    /// art such as Ashley's bayonet.
    /// </summary>
    public (int X, int Y, int Width, int Height, byte[] Pixels)[] CommonUnitPages() =>
    [
        (0, 490, 256, 1, Part(0, 23).ToArray()),
        (896, 0, 64, 256, Lzss.Decode(Part(0, 24), 0)),
        (960, 0, 64, 256, Lzss.Decode(Part(0, 25), 0)),
    ];

    private ReadOnlySpan<byte> Entry(int entry)
    {
        if ((uint)entry >= Count) throw new InvalidDataException($"There is no battle entry {entry}.");
        var data = _file.AsSpan(_sectors[entry] * SectorSize, (_sectors[entry + 1] - _sectors[entry]) * SectorSize);
        if (data.Length < 4) throw new InvalidDataException($"Battle entry {entry} is empty.");
        return data;
    }
}
