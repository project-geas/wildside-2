// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;

namespace Wol.Games.Wild2.Installation;

/// <summary>
/// The installed <see cref="File"/> as the PlayStation loads it: a PS-X EXE, whose 0x800-byte header names (word +0x18)
/// the memory address the bytes after the header load at. The game's tables are read from it by their memory
/// addresses; this is the one place that maps an address to the file's bytes.
/// <para>The file's words are little-endian, the PlayStation's MIPS notwithstanding: the tables read as
/// little-endian halfwords (the battle camera's shot table at 0x800ED2AC holds 512, -512, 100, -100 that way and
/// 25,600 and -25,345 the other), and the code at the header's entry point (0x800D5494) reads as little-endian
/// MIPS (lui $v0, 0x800F, addiu $v0, $v0, 0x5F10: the stack pointer), so the words are taken as they stand.</para>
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
