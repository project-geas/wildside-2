// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Native actor routines: synchronous changes of an entry of <see cref="FieldWorld.Actors"/>, found with
/// <see cref="FieldWorld.Actor"/>. Each behaviour was established by reading the routine's code (the user's allowed
/// last resort) and is written independently. Survey clusters are named for cross-reference.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>C0010 actor_set_box_size(actor, x, y, z): the three bytes of <see cref="FieldActor.BoxSizeX"/>….</summary>
    [EventNative("actor_set_box_size", 0x8886af31ce4d7f98)]
    private void ActorSetBoxSize(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.BoxSizeX = (byte)a[1]; actor.BoxSizeY = (byte)a[2]; actor.BoxSizeZ = (byte)a[3];
    });

    /// <summary>C0013 actor_set_motion(actor, motion): <see cref="FieldActor.Motion"/> (16 bits).</summary>
    [EventNative("actor_set_motion", 0x1d5b7126896edbf3)]
    private void ActorSetMotion(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Actor(a[0]).Motion = (short)a[1]);

    /// <summary>C0017 actor_set_rotation(actor, x, y, z): see <see cref="FieldActor.SetRotation"/>.</summary>
    [EventNative("actor_set_rotation", 0x04a897237d28b131)]
    private void ActorSetRotation(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Actor(a[0]).SetRotation(a[1], a[2], a[3]));

    /// <summary>C0020 actor_set_anim(actor, anim): see <see cref="FieldActor.SetAnimation"/>.</summary>
    [EventNative("actor_set_anim", 0xe6f1146283c70b46)]
    private void ActorSetAnimation(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Actor(a[0]).SetAnimation(a[1]));

    /// <summary>C0027 actor_copy_position(from, to): copies a position; see <see cref="FieldWorld.PositionOf"/> for -1.</summary>
    [EventNative("actor_copy_position", 0x0e04f2d27e6c59b5)]
    private void ActorCopyPosition(EventNativeCall call) => NativeEffect(call, 2, (world, a) =>
    {
        var from = world.PositionOf(a[0]);
        world.PositionOf(a[1]).CopyFrom(from);
    });

    /// <summary>C0030 actor_change_flags(actor, set, low, high, word50): see <see cref="FieldActor.ChangeFlags"/>; the actor id is taken as 16 bits.</summary>
    [EventNative("actor_change_flags", 0xe6301765f35bd75a)]
    private void ActorChangeFlags(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Actor((short)a[0]).ChangeFlags(a[1], a[2], a[3], a[4]));
}
