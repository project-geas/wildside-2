// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Marks the one <see cref="EventCompiler"/> method that compiles statement opcode <see cref="Code"/>. The method is a
/// parameterless instance method; it reads exactly its operands and emits flow instructions.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class EventOpcodeAttribute(byte code, string name) : Attribute
{
    public byte Code { get; } = code;
    public string Name { get; } = name;
}

/// <summary>
/// Marks the one <see cref="EventCompiler"/> method that compiles native routine <see cref="Address"/> of STGEVT slot
/// <see cref="Slot"/>, called by opcodes 0x12 and 0x13. The method takes one <see cref="EventNativeCall"/>. Its
/// behaviour comes from footage and script context only, never from the routine's code.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class EventNativeAttribute(int slot, uint address, string name) : Attribute
{
    public int Slot { get; } = slot;
    public uint Address { get; } = address;
    public string Name { get; } = name;
}
