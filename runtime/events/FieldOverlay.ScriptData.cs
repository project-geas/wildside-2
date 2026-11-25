// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The slot's script data as its routines see it. Some routines write into the script's data (points, parameter
/// blocks) for later instructions to read, so the overlay owns the slot's data: the loaded image until the first write,
/// then its own copy with the writes in it. The overlay starts afresh with each slot, as the game loads the slot's
/// image afresh. Every routine and handler reads script data through <see cref="ScriptHalf"/>.
/// </summary>
public sealed partial class FieldOverlay
{
    /// <summary>The slot image with the routines' writes, made at the first write; null until then.</summary>
    private byte[]? _script;

    /// <summary>The halfword at script address <paramref name="address"/> (expression 0x15) of <paramref name="slot"/>.</summary>
    public short ScriptHalf(EventSlot slot, int address)
    {
        int offset = ScriptOffset(slot, address);
        return BinaryPrimitives.ReadInt16LittleEndian(_script is { } written ? written.AsSpan(offset) : slot.Image.Span[offset..]);
    }

    /// <summary>Writes <paramref name="value"/> as the halfword at script address <paramref name="address"/>.</summary>
    public void WriteScriptHalf(EventSlot slot, int address, short value)
    {
        int offset = ScriptOffset(slot, address);
        _script ??= slot.Image.ToArray();
        BinaryPrimitives.WriteInt16LittleEndian(_script.AsSpan(offset), value);
    }

    /// <summary>Writes the point (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) as three halfwords at
    /// script address <paramref name="address"/>.</summary>
    public void WriteScriptPoint(EventSlot slot, int address, short x, short y, short z)
    {
        WriteScriptHalf(slot, address, x); WriteScriptHalf(slot, address + 2, y); WriteScriptHalf(slot, address + 4, z);
    }

    /// <summary>The three halfwords at script address <paramref name="address"/>.</summary>
    private (short X, short Y, short Z) Point(EventSlot slot, int address) =>
        (ScriptHalf(slot, address), ScriptHalf(slot, address + 2), ScriptHalf(slot, address + 4));

    private static int ScriptOffset(EventSlot slot, int address)
    {
        int offset = EventSlot.OffsetOf((ushort)address);
        if (offset < EventSlot.ScriptStart || offset + 2 > slot.ValidLength)
            throw new InvalidOperationException($"script data {address:X4} lies outside slot {slot.Index}'s valid image");
        return offset;
    }
}
