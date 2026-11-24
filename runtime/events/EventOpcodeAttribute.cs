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
/// Marks the one <see cref="EventCompiler"/> method that compiles a native routine called by opcodes 0x12 and 0x13.
/// The routine is identified by its code, not by where it lies: <see cref="Fingerprints"/> lists every
/// <see cref="EventSlot.NativeFingerprint"/> the behaviour implements, in any slot. The method takes one
/// <see cref="EventNativeCall"/>. A fingerprint bound twice is rejected. Its doc comment says how the behaviour was
/// established.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class EventNativeAttribute(string name, params ulong[] fingerprints) : Attribute
{
    public string Name { get; } = name;
    public ulong[] Fingerprints { get; } = fingerprints;
}
