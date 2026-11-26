// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;
using Wol.Engine.Flow;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Native routines that start effect tasks and set effect records. Each binding names the behaviour's fingerprints and
/// was established by reading the routine's code (the user's allowed last resort) unless its doc comment says
/// otherwise.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>ring_toggle(task, actor, red, green, blue): see <see cref="FieldOverlay.ToggleRings"/>. Slots 56..59.</summary>
    [EventNative("ring.toggle", 0x6884db449835afc6)]
    private void RingToggle(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.ToggleRings(a[0], a[1], a[2], a[3], a[4]));

    internal static void SettleInBox(IFieldStage stage, FieldWorld world, int id)
    {
        var box = world.Actor(id);
        int left = box.Position.X / 256 - (box.BoxSizeX >> 1), near = box.Position.Z / 256 - (box.BoxSizeZ >> 1);
        Settle(world.Leader.Position);
        for (int other = 192; other < 196; other++) Settle(world.Actor(other).Position);

        void Settle(FieldPoint point)
        {
            int x = point.X / 256, z = point.Z / 256;
            if (left < x && x < left + box.BoxSizeX && near < z && z < near + box.BoxSizeZ)
                point.Y = stage.GroundHeight(x, point.Y / 256 - 256, z, 8) << 8;
        }
    }

    /// <summary>C0085 fireball_add(task, x0, y0, z0, x1, y1, z1): see <see cref="FieldOverlay.AddFireball"/>. 26 sites in slot 56.</summary>
    [EventNative("fireball_add", 0x36187811587328e0)]
    private void FireballAdd(EventNativeCall call) =>
        NativeEffect(call, 7, (world, a) => world.Overlay.AddFireball(world, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));

    /// <summary>C0083 effect_ring(task, data): see <see cref="FieldOverlay.StartEffectRing"/>.</summary>
    [EventNative("effect.ring", 0xaa05dd50e3568ce0)]
    private void EffectRing(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) => world.Overlay.StartEffectRing(slot, a[0], a[1]));
    }

    /// <summary>effect_move(index, x, y, z, frames, absolute), 4 sites in slots 100, 102 and 104: see <see cref="FieldOverlay.MoveEffectMesh"/>.</summary>
    [EventNative("effect.move", 0x5997a8afd482ea52)]
    private void EffectMoveR1(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.MoveEffectMesh(a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>effect_ramp(index, red, green, blue, frames), 2 sites in slot 94: see <see cref="FieldOverlay.RampEffectMesh"/>.</summary>
    [EventNative("effect.ramp", 0xf0047f25766463ce)]
    private void EffectRampR1(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.RampEffectMesh(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>ambient_sound(task, data, interval, frames), 5 sites in slots 3, 4 and 26: see <see cref="FieldOverlay.AddAmbientSound"/>.</summary>
    [EventNative("ambient.sound", 0x36a04ac0a707547b)]
    private void AmbientSoundR1(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 4, (world, a) => world.Overlay.AddAmbientSound(slot, a[0], a[1], a[2], a[3]));
    }

    /// <summary>tint_toggle(task, a, b, red, green, blue), 5 sites in slots 55 and 77: see <see cref="FieldOverlay.ToggleTint"/>.</summary>
    [EventNative("tint.toggle", 0x15d37444aba41d2e)]
    private void TintToggleR1(EventNativeCall call) => NativeEffect(call, 6, (world, a) => world.Overlay.ToggleTint(a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>sphere_burst(task, actor, dx, dy, dz), 5 sites in slots 21, 37, 60 and 85: see <see cref="FieldOverlay.StartSphereBurst"/>.</summary>
    [EventNative("sphere.burst", 0x0c89c51c0d21afa6)]
    private void SphereBurstR1(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartSphereBurst(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>spoke_effect(task, count, data): see <see cref="FieldOverlay.StartSpokes"/>.</summary>
    [EventNative("effect.spokes", 0x80c74f651f3f6560)]
    private void SpokeEffect(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartSpokes(world, a[0], a[1], a[2]));

    /// <summary>sparkle_effect(task, actor, r, g, b): see <see cref="FieldOverlay.StartSparkles"/>.</summary>
    [EventNative("effect.sparkles", 0xd095bd6e8ff01af3)]
    private void SparkleEffect(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.StartSparkles(world, a[0], a[1], a[2], a[3], a[4]));
}
