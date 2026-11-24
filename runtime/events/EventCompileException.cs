// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>Why a slot's bytecode could not be compiled.</summary>
public enum EventFault : byte
{
    /// <summary>A statement opcode or an expression tag no handler is registered for.</summary>
    UnknownOpcode,
    /// <summary>An operand that is truncated, out of range, of an unknown mode, or not assignable.</summary>
    BadOperand,
    /// <summary>A code address outside the valid script, into the middle of an instruction, or breaking the loop rules.</summary>
    BadTarget,
}

/// <summary>
/// The one failure the event compiler raises. It names the slot, the slot offset (and absolute address) of the
/// instruction and its opcode, so every rejection points at a byte of the installed file.
/// </summary>
public sealed class EventCompileException(EventFault fault, int slot, int offset, byte opcode, string reason)
    : Exception($"STGEVT slot {slot} +0x{offset:X5} ({EventSlot.Base + (uint)offset:X8}) opcode 0x{opcode:X2}: {fault}: {reason}")
{
    public EventFault Fault { get; } = fault;
    public int Slot { get; } = slot;
    public int Offset { get; } = offset;
    public byte Opcode { get; } = opcode;
    public string Reason { get; } = reason;
}
