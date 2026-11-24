// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// One entry of the field's actor table (the retail table of 92-byte entries the overlays reach through service-table
/// entry 0x4C, counted by entry 0x48), with the members the native actor routines read and write. Offsets are the
/// entry's own (or, for the model members, those of the model block the entry points to at +0x08).
/// </summary>
/// <remarks>Established from the native routines' code (the user's allowed last resort): the actor lookup helper,
/// actor_set_box_size, actor_set_motion, actor_set_rotation, actor_set_anim, actor_copy_position, actor_change_flags and
/// cam_focus_actor.</remarks>
public sealed partial class FieldActor
{
    /// <summary>The script id of the actor: the byte at +0x0A of the object the entry points to at +0x00.</summary>
    public byte Id;
    /// <summary>+0x0C..+0x14: the actor's position in field units.</summary>
    public readonly FieldPoint Position = new();
    /// <summary>
    /// +0x27, +0x28, +0x29: the size of the actor's box in map units along x, y and z, which actor_set_box_size (C0010)
    /// writes and several routines clear. Earlier read as a tint; the uses show a size: slot 49's actors_settle_in_box
    /// takes +0x27 as the box's width in x and +0x29 as its depth in z, centred on the actor's position; C0513 swaps
    /// +0x28 and +0x29 as it turns actors 41..44; slot 33's C0361 clears them as it tips actors 53 and 54 over. What the
    /// executable's collision does with them is not established.
    /// </summary>
    public byte BoxSizeX, BoxSizeY, BoxSizeZ;
    /// <summary>Model +0x00 (s16): what actor_set_motion writes.</summary>
    public short Motion;
    /// <summary>Model +0x02 (s16): what actor_set_anim writes.</summary>
    public short Animation;
    /// <summary>Model +0x21: cleared by actor_set_anim; its meaning is not established.</summary>
    public byte AnimationByte21;
    /// <summary>Model +0x08, +0x0A, +0x0C (s16): the rotation actor_set_rotation writes, in 4096ths of a turn.</summary>
    public short RotationX, RotationY, RotationZ;
    /// <summary>+0x4C: the 32-bit flag word actor_change_flags edits; the bits' meanings are not established.</summary>
    public uint Flags;
    /// <summary>+0x50: the 16-bit flag word actor_change_flags edits.</summary>
    public ushort Flags50;

    /// <summary>The facing opcode 0x19 last set; <see cref="ActorFacingKind.Clear"/> holds no direction.</summary>
    public ActorFacing Facing = ActorFacing.Clear;
    /// <summary>The walking speed opcode 0x19 last set (field units × 256 per tick, see <see cref="ActorSetup"/>).</summary>
    public int Speed;
    /// <summary>The controller mode opcode 0x19 last set (0 idle; see <see cref="ActorSetup"/>).</summary>
    public int Behaviour;

    /// <summary>
    /// Opcode 0x19 on this actor: each axis kept, set to a value in field units (stored as 24.8 fixed point), or set to
    /// the leader's (<paramref name="leader"/>, in whole field units as the handler reads it); then the facing, speed
    /// and behaviour unless kept. Established from the statement handler (the user's allowed last resort), which writes
    /// the leader's record through G+0x810 and the other actors' entries.
    /// </summary>
    public void SetUp(in ActorSetup setup, FieldPoint leader)
    {
        Position.Set(Axis(setup.X, Position.X, leader.X), Axis(setup.Y, Position.Y, leader.Y), Axis(setup.Z, Position.Z, leader.Z));
        if (setup.Facing.Kind != ActorFacingKind.Keep) Facing = setup.Facing;
        if (setup.Speed is int speed) Speed = speed;
        if (setup.Behaviour is int behaviour) Behaviour = behaviour;
    }

    private static int Axis(ActorCoordinate axis, int current, int leader) => axis.Kind switch
    {
        ActorCoordinateKind.Keep => current,
        ActorCoordinateKind.Value => axis.Value << 8,
        ActorCoordinateKind.Leader => leader / 256 << 8,
        _ => throw new InvalidOperationException($"an actor setup takes no {axis.Kind} coordinate."),
    };

    /// <summary>
    /// actor_set_rotation(actor, x, y, z): the routine stores x and y with one 32-bit write of <c>y &lt;&lt; 16 | x</c>,
    /// so a negative x (sign-extended) also sets every bit of y; then z.
    /// </summary>
    public void SetRotation(int x, int y, int z)
    {
        uint packed = (uint)(y << 16) | (uint)x;
        RotationX = (short)packed; RotationY = (short)(packed >> 16); RotationZ = (short)z;
    }

    /// <summary>actor_set_anim(actor, anim): stores the animation and clears <see cref="AnimationByte21"/>.</summary>
    public void SetAnimation(int animation) { Animation = (short)animation; AnimationByte21 = 0; }

    /// <summary>
    /// actor_change_flags(actor, set, low, high, word50): the mask <c>high &lt;&lt; 16 | low</c> (low sign-extended from
    /// 16 bits, so a negative low covers the high half too) is set in or cleared from <see cref="Flags"/>, and
    /// <paramref name="word50"/> in or from <see cref="Flags50"/>; the low 16 bits of <paramref name="set"/> choose.
    /// </summary>
    public void ChangeFlags(int set, int low, int high, int word50)
    {
        uint mask = (uint)(high << 16) | (uint)(int)(short)low;
        if ((short)set != 0) { Flags |= mask; Flags50 = (ushort)(Flags50 | word50); }
        else { Flags &= ~mask; Flags50 = (ushort)(Flags50 & ~word50); }
    }
}

public sealed partial class FieldWorld
{
    /// <summary>The field's actor table, in table order. The field scene fills it when it loads a map.</summary>
    public readonly List<FieldActor> Actors = new();

    /// <summary>
    /// The leader, the character the player controls. The routines reach its record through a pointer in the game state
    /// (G+0x810) rather than through the table; the field scene sets this to the player's entry of <see cref="Actors"/>.
    /// </summary>
    public FieldActor Leader = new();

    /// <summary>
    /// The table index of the actor whose script is running (the script context's +0x0E), which
    /// <see cref="EventActorKind.Current"/> names; -1 while no actor's script runs. The host sets it when it runs an
    /// actor's program.
    /// </summary>
    public int RunningActor = -1;

    /// <summary>
    /// The one resolution of an <see cref="EventActor"/>: the leader, the running actor, or the actor with an id as
    /// <see cref="Actor(int)"/> finds it. Opcodes and natives encode actors differently (an opcode's -1 is the running
    /// actor, while several natives take -1 or 0 for the leader); each decodes its operand to an <see cref="EventActor"/>
    /// and resolves it here.
    /// </summary>
    public FieldActor Actor(EventActor actor) => actor.Kind switch
    {
        EventActorKind.Leader => Leader,
        EventActorKind.Current => RunningActor >= 0 && RunningActor < Actors.Count ? Actors[RunningActor]
            : throw new InvalidOperationException($"the running actor ({RunningActor}) is not in the actor table of {Actors.Count}."),
        _ => Actor(actor.Id),
    };

    /// <summary>
    /// The actor lookup every native actor routine uses: the highest table index from count-1 down to 1 whose
    /// <see cref="FieldActor.Id"/> equals <paramref name="id"/>, otherwise index 0. So an unknown id, or a negative
    /// one, names the first entry.
    /// </summary>
    public FieldActor Actor(int id)
    {
        if (Actors.Count == 0) throw new InvalidOperationException($"actor {id} is looked up in an empty actor table.");
        for (int index = Actors.Count - 1; index > 0; index--)
            if (Actors[index].Id == id) return Actors[index];
        return Actors[0];
    }

    /// <summary>
    /// Opcode 0x19: places, turns and configures <paramref name="actor"/>. An id names every actor in the table with
    /// that id (none is an empty set, not a fault); the leader and the running actor name one.
    /// </summary>
    public void SetUpActor(EventActor actor, in ActorSetup setup)
    {
        if (actor.Kind != EventActorKind.Id) { Actor(actor).SetUp(setup, Leader.Position); return; }
        foreach (var entry in Actors)
            if (entry.Id == actor.Id) entry.SetUp(setup, Leader.Position);
    }

    /// <summary>
    /// cam_focus_actor(actor, flags, dx, dy, dz): focuses <see cref="Camera"/> on an actor's position plus the offsets
    /// in script units (shifted left by 8). Actor 0 and -1 name the <see cref="Leader"/>; any other value is an id.
    /// Flags as <see cref="FieldCamera.Focus"/>.
    /// </summary>
    public void FocusCamera(int actor, int flags, int x, int y, int z)
    {
        var point = Actor(actor is 0 or -1 ? EventActor.Leader : EventActor.WithId(actor)).Position;
        Camera.Focus(point.X + (x << 8), point.Y + (y << 8), point.Z + (z << 8), flags);
    }

    /// <summary>The position actor_copy_position names: the <see cref="Leader"/>'s for -1 (compared as 16 bits), otherwise the id's.</summary>
    public FieldPoint PositionOf(int actor) => Actor((short)actor == -1 ? EventActor.Leader : EventActor.WithId((short)actor)).Position;
}
