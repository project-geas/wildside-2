// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Native routines of the fourth partition (fingerprints ≡ 3 mod 5): task launchers whose state and handlers live in
/// <c>FieldOverlay.TailP3.cs</c>, and plain actor and overlay setters. Each behaviour was established by reading the
/// routine's code (the user's allowed last resort) and is written independently; survey clusters are named for
/// cross-reference.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>C0534 cam_chase_actor(task, actor, frames, mode, dx, dy, dz): see <see cref="FieldOverlay.ChaseCamera"/>.</summary>
    [EventNative("camera.chase_actor", 0x6339131d9edf10ca)]
    private void CameraChaseActor(EventNativeCall call) =>
        NativeEffect(call, 7, (world, a) => world.Overlay.ChaseCamera(world, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));

    /// <summary>
    /// C0047 and C0082 actor_colour_fade(task, actor, colours, step): see <see cref="FieldOverlay.FadeColour"/>. The two
    /// codings differ only in how many fades the slot links: 6 (C0047, 51 reached sites) or 32 (C0082, 26).
    /// </summary>
    [EventNative("actor.colour_fade_6", 0x9c53614747048328)]
    private void ActorColourFadeSix(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 4, (world, a) => world.Overlay.FadeColour(slot, 6, a[0], a[1], a[2], a[3]));
    }

    /// <inheritdoc cref="ActorColourFadeSix"/>
    [EventNative("actor.colour_fade_32", 0x28c7f2e6093d51dd)]
    private void ActorColourFadeThirtyTwo(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 4, (world, a) => world.Overlay.FadeColour(slot, FieldOverlay.ColourFadeCapacity, a[0], a[1], a[2], a[3]));
    }

    /// <summary>C0056 actor_sequence(task, actor, mode, data): see <see cref="FieldOverlay.SequenceActorTask"/>.</summary>
    [EventNative("actor.sequence", 0xf672ba4708449222)]
    private void ActorSequence(EventNativeCall call) =>
        NativeEffect(call, 4, (world, a) => world.Overlay.SequenceActorTask(a[0], a[1], a[2], a[3]));

    /// <summary>C0066 actor_turn(task, actor, axis, angle, frames): see <see cref="FieldOverlay.TurnActor"/>.</summary>
    [EventNative("actor.turn", 0x718a35129bd49b31)]
    private void ActorTurn(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.TurnActor(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>C0080 task_level(task, direction): see <see cref="FieldOverlay.StartLevelTask"/>.</summary>
    [EventNative("task.level", 0x58b8978c8f194d55)]
    private void TaskLevel(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartLevelTask(a[0], a[1]));

    /// <summary>C0060 effect_level(value): <see cref="FieldOverlay.EffectLevel"/> = value (32 bits).</summary>
    [EventNative("overlay.effect_level", 0xa8d663ac6e3c2193)]
    private void EffectLevel(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.EffectLevel = a[0]);

    /// <summary>
    /// C0059 actor_model_offset(actor, x, y, z): <see cref="FieldActor.ModelOffsetX"/>, Y and Z (16 bits each). Slot 44
    /// writes it 40 times, one axis per call.
    /// </summary>
    [EventNative("actor.model_offset", 0xf3661c6c71e25b9d)]
    private void ActorModelOffset(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.ModelOffsetX = (short)a[1]; actor.ModelOffsetY = (short)a[2]; actor.ModelOffsetZ = (short)a[3];
    });
}
