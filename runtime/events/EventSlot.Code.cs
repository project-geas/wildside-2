// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.IO;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Addresses a slot's native code builds, for bindings that read a routine's data tables from the installed slot
/// rather than committing them: the slot data a <c>lui</c>/<c>addiu</c> pair points at, the routine a <c>jal</c>
/// calls, and the slot data a script passes a routine as a pointer.
/// </summary>
public sealed partial class EventSlot
{
    /// <summary>
    /// The image offset of the address the <c>lui</c> at <paramref name="lui"/> and the <c>addiu</c> at
    /// <paramref name="addiu"/> (absolute code addresses) build, which must leave <paramref name="length"/> bytes inside
    /// the image after the script header. Two words that are not that pair are rejected.
    /// </summary>
    public int BuiltAddress(uint lui, uint addiu, int length)
    {
        uint high = CodeWord(lui), low = CodeWord(addiu);
        if (high >> 26 != 15 || low >> 26 != 9) throw new InvalidDataException($"STGEVT slot {Index} does not build an address at {lui:X8}/{addiu:X8}.");
        long offset = (long)unchecked((high << 16) + (uint)(short)low) - Base;
        if (offset < ScriptStart || offset + length > Size) throw new InvalidDataException($"STGEVT slot {Index}: the address built at {lui:X8} lies outside the image.");
        return (int)offset;
    }

    /// <summary>The absolute target of the <c>jal</c> at <paramref name="at"/>, which must lie inside the image.</summary>
    public uint CallTarget(uint at)
    {
        uint word = CodeWord(at);
        if (word >> 26 != 3) throw new InvalidDataException($"STGEVT slot {Index} has no call at {at:X8}.");
        uint target = (at & 0xF0000000) | (word & 0x03FFFFFF) << 2;
        if (!Contains(target)) throw new InvalidDataException($"STGEVT slot {Index}: the call at {at:X8} leaves the image.");
        return target;
    }

    /// <summary>
    /// The slot data at a script data address that a native routine is passed as a pointer (an expression 0x15 value),
    /// from there to the end of the valid image. Fewer than <paramref name="least"/> bytes there, an address before the
    /// script, or an odd address when the routine loads halfwords (<paramref name="halfwords"/>) fault, naming
    /// <paramref name="routine"/>.
    /// </summary>
    public ReadOnlySpan<byte> ScriptData(int address, int least, bool halfwords, string routine)
    {
        int offset = OffsetOf((ushort)address);
        if (offset < ScriptStart || offset + least > ValidLength || (halfwords && (offset & 1) != 0))
            throw new InvalidOperationException($"{routine}: {least} bytes at {address:X4} lie outside slot {Index}'s valid image or are unaligned");
        return Image.Span[offset..ValidLength];
    }

    private uint CodeWord(uint at)
    {
        if (at < Base || at + 4 > Base + Size || (at & 3) != 0) throw new InvalidDataException($"STGEVT slot {Index}: {at:X8} is not a code word of the image.");
        return BinaryPrimitives.ReadUInt32LittleEndian(Image.Span[(int)(at - Base)..]);
    }
}
