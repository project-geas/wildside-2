// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// One call of a native routine, as its <see cref="EventNativeAttribute"/> binding receives it: the routine's absolute
/// address, its compiled argument expressions in byte order, and whether the call (opcode 0x12) leaves a value in
/// <see cref="FieldWorld.Result"/>.
/// </summary>
public sealed record EventNativeCall(int Slot, int Offset, uint Address, Func<FieldWorld, int>[] Arguments, bool ReturnsResult);

/// <summary>
/// Native calls. A slot's image carries native routines after its script; opcodes 0x12 and 0x13 call one by its
/// absolute address. The same address means different code in different slots, so a binding is keyed by
/// (slot, address). A binding is an <see cref="EventNativeAttribute"/> method that emits ordinary flow, with
/// behaviour established from footage and script context only; the routines' code is never read. A call with no
/// binding is <b>unresolved</b>: it compiles to a fault and is listed in <see cref="UnresolvedNatives"/>.
/// </summary>
/// <remarks>All 13,907 reached native calls in the retail scripts target their own slot's image (3,255 distinct
/// (slot, address) pairs); a call outside it is rejected.</remarks>
public sealed partial class EventCompiler
{
    /// <summary>0x12 u32 u8 E…: calls a native routine with u8 arguments; its result goes to the result register.</summary>
    [EventOpcode(0x12, "native.result")]
    private void NativeWithResult() => Native(returnsResult: true);

    /// <summary>0x13 u32 u8 E…: calls a native routine with u8 arguments and no result.</summary>
    [EventOpcode(0x13, "native")]
    private void NativeWithoutResult() => Native(returnsResult: false);

    private void Native(bool returnsResult)
    {
        uint address = U32();
        if (!Slot.Contains(address)) throw Fail(EventFault.BadOperand, $"native {address:X8} lies outside the slot's image");
        var arguments = new Func<FieldWorld, int>[U8()];
        for (int i = 0; i < arguments.Length; i++) arguments[i] = Expression().Evaluate;
        var call = new EventNativeCall(Slot.Index, _at, address, arguments, returnsResult);
        if (Registered.Natives.TryGetValue((Slot.Index, address), out var binding)) { binding(this, call); return; }
        _unresolved.Add(new EventNativeSite(Slot.Index, _at, address));
        string message = $"STGEVT slot {Slot.Index} +0x{_at:X5}: native {address:X8} is unresolved.";
        Effect(_ => throw new InvalidOperationException(message));
    }
}
