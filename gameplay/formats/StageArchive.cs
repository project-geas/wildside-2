// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;

namespace Wol.Games.Wild2.Formats;

/// <summary>
/// The numbered entries of STG/STGMAP.BIN: rooms and the field's sound images. The game finds an entry through a table
/// in EXE/WILDARM2.EXE at 0x15944: 1,483 little-endian half-words, each an entry's start in 4096-byte units, rising;
/// the last is the end of the last entry (45,166 units; the file has one unit more). An entry runs to the next start.
/// </summary>
/// <remarks>
/// Evidence (data only): the run of 1,483 rising half-words is the only one in the executable whose values, doubled,
/// are the 2048-byte sectors where STGMAP.BIN's blocks begin (0, 196, 254, 350, 446, 550, …), and its last value is
/// within a unit of the file's length. The numbers the event scripts give opcode 0x22 and the music natives (1, 2, 8,
/// 9, 38, 262, 263, 469–471, 537, …) all land on sound images there (<see cref="Sound.SoundImage"/>); rooms (block
/// tables based at 0x8015B000) are the other entries. Entries are read from the installed file as they are asked for.
/// </remarks>
public sealed class StageArchive
{
    public const string Executable = "EXE/WILDARM2.EXE", File = "STG/STGMAP.BIN";
    private const int TableOffset = 0x15944, TableLength = 1483, Unit = 4096;

    private readonly int[] _starts;
    private readonly string _path;

    private StageArchive(int[] starts, string path) { _starts = starts; _path = path; }

    /// <summary>The number of entries.</summary>
    public int Count => _starts.Length - 1;

    /// <summary>Reads the entry table from the verified executable; entries are then read from <paramref name="archive"/>.</summary>
    public static StageArchive Open(ReadOnlySpan<byte> executable, string archive)
    {
        if (executable.Length < TableOffset + TableLength * 2) throw new InvalidDataException("WILDARM2.EXE is too short for the stage table.");
        var starts = new int[TableLength];
        for (int i = 0; i < TableLength; i++)
        {
            starts[i] = (executable[TableOffset + i * 2] | executable[TableOffset + i * 2 + 1] << 8) * Unit;
            if (i > 0 && starts[i] < starts[i - 1]) throw new InvalidDataException($"The stage table falls at entry {i}.");
        }
        long length = new FileInfo(archive).Length;
        if (starts[^1] > length || length - starts[^1] > Unit) throw new InvalidDataException("The stage table does not end with STGMAP.BIN.");
        return new StageArchive(starts, archive);
    }

    /// <summary>The bytes of entry <paramref name="number"/>.</summary>
    public byte[] Entry(int number)
    {
        if ((uint)number >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(number), $"STGMAP.BIN has no entry {number}.");
        var bytes = new byte[_starts[number + 1] - _starts[number]];
        using var file = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
        file.Position = _starts[number];
        file.ReadExactly(bytes);
        return bytes;
    }
}
