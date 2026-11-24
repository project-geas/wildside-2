// SPDX-License-Identifier: AGPL-3.0-only
using System.Buffers.Binary;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-R2 native routines (fingerprints ≡ 2 mod 5) that start tasks or read field state. Each behaviour was
/// established by reading the routine's code (the user's allowed last resort, local disassembly of the slot routine
/// only), written independently and checked against the arguments the scripts pass. State lives in
/// <c>FieldOverlay.Launchers.R2.cs</c>.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>particles(task, ground, landing): see <see cref="FieldOverlay.StartParticles"/>. 24 sites in slots 2, 24 and 85.</summary>
    [EventNative("display.particles", 0x20feaa3cf58da5d7)]
    private void Particles(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartParticles(a[0], a[1], a[2]));

    /// <summary>slot47.mover(task, actor, direction, word): see <see cref="FieldOverlay.StartSlot47Mover"/>. 15 sites.</summary>
    [EventNative("slot47.mover", 0x1b28b5d302e10871)]
    private void Slot47Mover(EventNativeCall call) =>
        NativeEffect(call, 4, (world, a) => world.Overlay.StartSlot47Mover(world, a[0], a[1], a[2], a[3]));

    /// <summary>slot66.table_toggle(task): see <see cref="FieldOverlay.ToggleSlot66Table"/>. 12 sites.</summary>
    [EventNative("slot66.table_toggle", 0xaa7e025b12f8c834)]
    private void Slot66TableToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot66Table(world, a[0]));

    /// <summary>camera.glide(task, actor, frames, mode): see <see cref="FieldOverlay.ToggleGlide"/>. 9 sites in slot 3.</summary>
    [EventNative("camera.glide", 0x4eb01062b9cca4d3)]
    private void CameraGlide(EventNativeCall call) =>
        NativeEffect(call, 4, (world, a) => world.Overlay.ToggleGlide(world, a[0], a[1], a[2], a[3]));

    /// <summary>slot3.ramp(task, rising, frames, hold): see <see cref="FieldOverlay.ToggleRamp"/>. 8 sites.</summary>
    [EventNative("slot3.ramp", 0x7e313eb3fd6c696e)]
    private void Slot3Ramp(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.ToggleRamp(a[0], a[1], a[2], a[3]));

    /// <summary>anchor_toggle(task, actor, x, y, z): see <see cref="FieldOverlay.ToggleAnchor"/>. 8 sites in slots 17 and 61.</summary>
    [EventNative("display.anchor_toggle", 0x5fe8750e9ad0f7b4)]
    private void AnchorToggle(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.ToggleAnchor(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>slot58.spinner(task, actor, speed, crosswise): see <see cref="FieldOverlay.StartSpinner"/>. 8 sites.</summary>
    [EventNative("slot58.spinner", 0x2771c8f2ae0603a0)]
    private void Slot58Spinner(EventNativeCall call) =>
        NativeEffect(call, 4, (world, a) => world.Overlay.StartSpinner(world, a[0], a[1], a[2], a[3]));

    /// <summary>slot26.group_release(value): see <see cref="FieldOverlay.ReleaseSlot26Group"/>; it returns 0. 7 sites.</summary>
    [EventNative("slot26.group_release", 0xd81c05327eeac4d9)]
    private void Slot26GroupRelease(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.Overlay.ReleaseSlot26Group(a[0]));

    /// <summary>slot31.toggle(task, mode): see <see cref="FieldOverlay.ToggleSlot31"/>. 6 sites.</summary>
    [EventNative("slot31.toggle", 0x99c5410820798747)]
    private void Slot31ModeToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot31(world, a[0], a[1]));

    /// <summary>slot40.actor_toggle(task, actor): see <see cref="FieldOverlay.ToggleSlot40Actor"/>. 6 sites.</summary>
    [EventNative("slot40.actor_toggle", 0x522d8e73bbfd8fbe)]
    private void Slot40ActorToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot40Actor(world, a[0], a[1]));

    /// <summary>
    /// Slot 4's fountain story routine (18 sites, no arguments): see <see cref="FieldWorld.Slot4Fountain"/>. Its three
    /// actor ids are the three halfwords of slot 4's data at 0x80152C84, which the routine copies before it runs (as
    /// does <c>story.slot4_clear_1e</c>); they are read from the installed slot here.
    /// </summary>
    [EventNative("story.slot4_fountain", 0xa84be545ebcebdc9)]
    private void Slot4Fountain(EventNativeCall call)
    {
        const uint table = 0x80152C84;
        if (Slot.Index != 4 || !Slot.Contains(table + 5))
            throw Fail(EventFault.BadOperand, $"the slot 4 fountain routine is linked in slot {Slot.Index}, whose actor table is not established");
        var bytes = Slot.Image.Span[(int)(table - EventSlot.Base)..];
        short[] actors = [BinaryPrimitives.ReadInt16LittleEndian(bytes), BinaryPrimitives.ReadInt16LittleEndian(bytes[2..]), BinaryPrimitives.ReadInt16LittleEndian(bytes[4..])];
        NativeEffect(call, 0, (world, _) => world.Slot4Fountain(actors));
    }

    /// <summary>slot59.block78_is_14(): see <see cref="FieldWorld.FieldBlock78Is14"/>; its value goes to the result register. 16 sites.</summary>
    [EventNative("slot59.block78_is_14", 0x01dc055435226586)]
    private void Slot59Block78(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.FieldBlock78Is14());
}
