// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// One call of a native routine, as its <see cref="EventNativeAttribute"/> binding receives it: the routine's absolute
/// address and <see cref="EventSlot.NativeFingerprint"/>, its compiled argument expressions in byte order, and the
/// opcode (0x12 <see cref="ReturnsResult"/>, 0x13 not).
/// </summary>
public sealed record EventNativeCall(int Slot, int Offset, uint Address, ulong Fingerprint, Func<FieldWorld, int>[] Arguments, bool ReturnsResult)
{
    /// <summary>
    /// Evaluates every argument in byte order, as the retail call does before entering the routine, and returns at least
    /// <paramref name="count"/> values. A routine that reads more arguments than the call passed reads uninitialised
    /// stack in the retail game (the handler's local int[16]); that value is not established and reads as 0 here.
    /// </summary>
    public int[] Evaluate(FieldWorld world, int count)
    {
        var values = new int[Math.Max(count, Arguments.Length)];
        for (int i = 0; i < Arguments.Length; i++) values[i] = Arguments[i](world);
        return values;
    }
}

/// <summary>
/// Native calls. A slot's image carries native routines after its script; opcodes 0x12 and 0x13 call one by its
/// absolute address. Every slot links its own copy of the same routines at its own addresses, so a routine is
/// identified by its <see cref="EventSlot.NativeFingerprint"/>, computed from the installed slot's bytes, and a binding
/// is an <see cref="EventNativeAttribute"/> method that lists the fingerprints it implements and emits ordinary flow.
/// A call with no binding is <b>unresolved</b>: it compiles to a fault and is listed in <see cref="UnresolvedNatives"/>.
/// </summary>
/// <remarks>
/// <para>All 13,907 reached native calls in the retail scripts target their own slot's image (3,255 distinct
/// (slot, address) pairs); a call outside it is rejected.</para>
/// <para>Calling convention, from the native survey (the 0x12/0x13 handler in the executable, read as the user's
/// allowed last resort): the arguments are evaluated into an int[16] and passed as the routine's C arguments; the
/// routine runs to completion within the instruction (natives never wait: scripts poll, for example on
/// cam_is_settled); and its return value is stored in the result register for <b>both</b> 0x12 and 0x13. A binding
/// whose routine returns a value therefore sets <see cref="FieldWorld.Result"/> whatever the opcode; one whose routine
/// returns nothing meaningful leaves it unchanged.</para>
/// <para>Bindings live in <c>natives/EventCompiler.&lt;Group&gt;.cs</c>, one file per behaviour group.</para>
/// </remarks>
public sealed partial class EventCompiler
{
    /// <summary>0x12 u32 u8 E…: calls a native routine with u8 arguments; its result goes to the result register.</summary>
    [EventOpcode(0x12, "native.result")]
    private void NativeWithResult() => Native(returnsResult: true);

    /// <summary>0x13 u32 u8 E…: calls a native routine with u8 arguments.</summary>
    [EventOpcode(0x13, "native")]
    private void NativeWithoutResult() => Native(returnsResult: false);

    private void Native(bool returnsResult)
    {
        uint address = U32();
        if (!Slot.Contains(address)) throw Fail(EventFault.BadOperand, $"native {address:X8} lies outside the slot's image");
        var arguments = new Func<FieldWorld, int>[U8()];
        for (int i = 0; i < arguments.Length; i++) arguments[i] = Expression().Evaluate;
        ulong? fingerprint = Slot.NativeFingerprint(address);
        var site = new EventNativeSite(Slot.Index, _at, address, fingerprint);
        if (fingerprint is { } known && Registered.Natives.TryGetValue(known, out var binding))
        {
            binding(this, new EventNativeCall(Slot.Index, _at, address, known, arguments, returnsResult));
            _resolved.Add(site);
            return;
        }
        _unresolved.Add(site);
        string message = $"STGEVT slot {Slot.Index} +0x{_at:X5}: native {address:X8} ({(fingerprint is { } f ? f.ToString("x16") : "no fingerprint")}) is unresolved.";
        Effect(_ => throw new InvalidOperationException(message));
    }

    /// <summary>
    /// Rejects a call whose argument count is not <paramref name="count"/>, for a binding whose routine must receive
    /// exactly that many (the retail scripts do pass fewer or more to some routines; see <see cref="EventNativeCall.Evaluate"/>).
    /// </summary>
    private void NativeArguments(EventNativeCall call, int count)
    {
        if (call.Arguments.Length != count)
            throw Fail(EventFault.BadOperand, $"native {call.Address:X8} ({NativeName(call.Fingerprint)}) takes {count} arguments, not {call.Arguments.Length}");
    }

    /// <summary>
    /// Compiles a call to a routine that reads <paramref name="count"/> arguments and runs <paramref name="routine"/>
    /// on them; its value, if it returns one, goes to the result register whatever the opcode.
    /// </summary>
    private void NativeEffect(EventNativeCall call, int count, Action<FieldWorld, int[]> routine) =>
        Effect(world => routine(world, call.Evaluate(world, count)));

    /// <inheritdoc cref="NativeEffect"/>
    private void NativeValue(EventNativeCall call, int count, Func<FieldWorld, int[], int> routine) =>
        Effect(world => world.Result = routine(world, call.Evaluate(world, count)));
}
