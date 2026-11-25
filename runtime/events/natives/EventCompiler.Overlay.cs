// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Native routines over the slot's own state (<see cref="FieldWorld.Overlay"/>): the value stack, the completion bits
/// and the task records. Each behaviour was established by reading the routine's code (the user's allowed last resort)
/// and is written independently. Survey clusters are named for cross-reference.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>C0006 var_push(i): pushes var[i]; see <see cref="FieldOverlay.Push"/>.</summary>
    [EventNative("var_push", 0x4883560244c18c00)]
    private void VariablePush(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.Push(world.Variables[a[0]]));

    /// <summary>C0007 var_pop(): the popped value, to the result register; see <see cref="FieldOverlay.Pop"/>.</summary>
    [EventNative("var_pop", 0xed76e11bc317cfc7)]
    private void VariablePop(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.Overlay.Pop());

    /// <summary>C0015 overlay_bit_test(n): see <see cref="FieldOverlay.Bit"/>.</summary>
    [EventNative("overlay_bit_test", 0xb84baeef9a9e5d86)]
    private void OverlayBitTest(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.Overlay.Bit(a[0]));

    /// <summary>
    /// task_toggle(id): <see cref="FieldOverlay.ToggleTask"/>. Four codings of the same behaviour: C0033 through the find
    /// and allocate helpers, C0029 with both searches inline, slot 14's with 16-bit loop counters and slot 25's C0215
    /// written inline (each one's code read as the user's allowed last resort).
    /// </summary>
    [EventNative("task_toggle", 0xbae35743bfd36a91, 0xcc193a8aa7badffa, 0x84e12ab8489d6e77, 0x77deedf8db7b4ac5,
        // slot 69's copy (partition R1)
        0x956f6168b8b5b24d)]
    private void TaskToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleTask(a[0]));

    /// <summary>C0037 task_stop(id): see <see cref="FieldOverlay.StopTask"/>.</summary>
    [EventNative("task_stop", 0x9f2327869ef753fc,
        // slot 31's copy (partition R1)
        0xc553000739b465ab)]
    private void TaskStop(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StopTask(a[0]));
}
