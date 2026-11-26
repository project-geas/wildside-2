// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;

namespace Wol.Games.Wild2.Installation;

/// <summary>
/// The installed <see cref="File"/> as the PlayStation loads it: a PS-X EXE, whose 0x800-byte header names (word +0x18)
/// the memory address the bytes after the header load at. The game's tables are read from it by their memory
/// addresses; this is the one place that maps an address to the file's bytes.
/// </summary>
public static class GameExecutable
{
    public const string File = "EXE/WILDARM2.EXE";
    public const int HeaderSize = 0x800;

    /// <summary><paramref name="length"/> bytes of <paramref name="executable"/> loaded at <paramref name="address"/>.</summary>
    /// <exception cref="InvalidDataException">The file is not a PS-X EXE, or the bytes lie outside it.</exception>
    public static ReadOnlySpan<byte> At(ReadOnlySpan<byte> executable, uint address, int length)
    {
        if (executable.Length < HeaderSize || !executable[..8].SequenceEqual("PS-X EXE"u8)) throw new InvalidDataException("WILDARM2.EXE is not an executable.");
        long offset = (long)address - BitConverter.ToUInt32(executable.Slice(0x18, 4)) + HeaderSize;
        if (length < 0 || offset < HeaderSize || offset + length > executable.Length)
            throw new InvalidDataException($"0x{address:X8} (+{length} bytes) lies outside WILDARM2.EXE.");
        return executable.Slice((int)offset, length);
    }

    /// <summary>The bytes of <paramref name="executable"/> from <paramref name="address"/> to the file's end, for a
    /// table whose length its own data gives.</summary>
    public static ReadOnlySpan<byte> From(ReadOnlySpan<byte> executable, uint address)
    {
        At(executable, address, 0);
        return executable[(int)((long)address - BitConverter.ToUInt32(executable.Slice(0x18, 4)) + HeaderSize)..];
    }

    /// <summary>The 32-bit word at <paramref name="address"/>.</summary>
    public static uint Word(ReadOnlySpan<byte> executable, uint address) => BitConverter.ToUInt32(At(executable, address, 4));
}
