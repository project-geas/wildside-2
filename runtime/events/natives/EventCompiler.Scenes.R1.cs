// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-R1 slot-specific natives (fingerprints that are 1 mod 5). Each behaviour was established by reading the
/// routine's code in the installed slot (the user's allowed last resort) and is written independently; the state lives
/// in <c>FieldOverlay.Scenes.R1.cs</c>.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>Slot 30 scene_step(n), 18 sites: see <see cref="FieldOverlay.Slot30SceneStep"/>.</summary>
    [EventNative("slot30.scene_step", 0x22304dba48a7b803)]
    private void Slot30SceneStep(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.Slot30SceneStep(world, a[0]));

    /// <summary>Slot 30 rays_toggle(task), 3 sites (task 12): see <see cref="FieldOverlay.ToggleSlot30Rays"/>.</summary>
    [EventNative("slot30.rays_toggle", 0x10710952aa20995b)]
    private void Slot30RaysToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot30Rays(world, a[0]));

    /// <summary>ambient_sound(task, data, interval, frames), 5 sites in slots 3, 4 and 26: see <see cref="FieldOverlay.AddAmbientSound"/>.</summary>
    [EventNative("ambient.sound", 0x36a04ac0a707547b)]
    private void AmbientSound(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 4, (world, a) => world.Overlay.AddAmbientSound(slot, a[0], a[1], a[2], a[3]));
    }

    /// <summary>actor_lift(task, actor, height, frames, absolute), 6 sites in slots 35 and 38: see <see cref="FieldOverlay.StartLift"/>.</summary>
    [EventNative("actor.lift", 0x422bff12b7eeee91)]
    private void ActorLift(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartLift(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 85 lightning_toggle(task), 8 sites: see <see cref="FieldOverlay.ToggleLightning"/>.</summary>
    [EventNative("slot85.lightning", 0x85ac18766dfe3841)]
    private void Slot85Lightning(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleLightning(world, a[0]));

    /// <summary>Slot 117 motion_blend_toggle(task, actor, mode), 8 sites: see <see cref="FieldOverlay.ToggleMotionBlend"/>.</summary>
    [EventNative("slot117.motion_blend", 0x05194bfa32cdfa24)]
    private void Slot117MotionBlend(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.ToggleMotionBlend(world, a[0], a[1], a[2]));

    /// <summary>Slot 61 mark(task, actor, value), 8 sites: see <see cref="FieldOverlay.MarkSlot61"/>.</summary>
    [EventNative("slot61.mark", 0xb909e8576b832445)]
    private void Slot61Mark(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.MarkSlot61(world, a[0], a[1], a[2]));

    /// <summary>Slot 52 toggle(task, a, b, c, d), 8 sites: see <see cref="FieldOverlay.ToggleSlot52"/>.</summary>
    [EventNative("slot52.toggle", 0x6aef71ccff7a3568)]
    private void Slot52Toggle(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.ToggleSlot52(a[0], a[1], a[2], a[3], a[4]));
}
