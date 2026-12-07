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
    /// <summary>Whether the box is still the one the room's record shape gave the actor (no script has set it since).</summary>
    public bool BoxFromShape;
    /// <summary>Model +0x00 (s16): what actor_set_motion writes.</summary>
    public short Motion;
    /// <summary>
    /// Model +0x02 (s16): what actor_set_anim writes: the number of the animation the model plays. Its bit 0x8000
    /// freezes the model (it never advances again) and its bit 0x4000 makes the animation stop on its last frame
    /// instead of looping (the model's animation update 0x800641B0).
    /// </summary>
    public short Animation;
    /// <summary>
    /// Model +0x21: the animation's current frame, cleared by actor_set_anim and advanced once a field tick by the
    /// model's animation update (0x800641B0) while it is below the frame count less one.
    /// </summary>
    public byte AnimationByte21;
    /// <summary>Model +0x08, +0x0A, +0x0C (s16): the rotation actor_set_rotation writes, in 4096ths of a turn.</summary>
    public short RotationX, RotationY, RotationZ;
    /// <summary>+0x4C: the 32-bit flag word actor_change_flags edits; the bits' meanings are not established.</summary>
    public uint Flags;
    /// <summary>+0x50: the 16-bit flag word actor_change_flags edits.</summary>
    public ushort Flags50;
    /// <summary>+0x54 (s16): slot 25's floor switches hold it at -256 while pressed. Its meaning is not established.</summary>
    public short Word54;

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

    /// <summary>
    /// actor_set_anim(actor, anim): stores the animation and clears <see cref="AnimationByte21"/>. The retail's native
    /// routine (slot 23, 0x8014D63C) does exactly that and nothing more: it writes the number at the model's +0x02 and
    /// clears the model's +0x21, and leaves the frame count (+0x22) stale. The animation starts on the next field tick,
    /// when the model's animation update (0x800641B0) sees the cleared frame and resolves the animation's block again
    /// (0x800641E0: the table the loader 0x8002ECF8 gives for the id 0xDA, its entry a 32-bit offset added to the
    /// table's base; the block's first byte the number of frames and the frame list after it).
    /// </summary>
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
    /// actor's program and clears it when that program ends, as the retail's context does.
    /// </summary>
    public int RunningActor = -1;

    /// <summary>
    /// The one resolution of an <see cref="EventActor"/>: the leader, the running actor, or the actor with an id as
    /// <see cref="Actor(int)"/> finds it. Opcodes and natives encode actors differently (an opcode's -1 is the running
    /// actor, while several natives take -1 or 0 for the leader); each decodes its operand to an <see cref="EventActor"/>
    /// and resolves it here.
    /// </summary>
    /// <remarks>
    /// The running actor is nobody while no actor's script runs: the retail's script context holds -1 then (it takes
    /// the actor's table index when an actor's program starts and -1 again when it ends), and the retail's own
    /// statement routine returns at once for the index -1, so a statement that names the running actor does
    /// nothing rather than faulting.
    /// </remarks>
    public FieldActor? Actor(EventActor actor) => actor.Kind switch
    {
        EventActorKind.Leader => Leader,
        EventActorKind.Current => RunningActor >= 0 && RunningActor < Actors.Count ? Actors[RunningActor] : null,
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
    /// that id (none is an empty set, not a fault); the leader and the running actor name one, and the running
    /// actor is nobody while no actor's script runs (the retail's statement does nothing then).
    /// </summary>
    public void SetUpActor(EventActor actor, in ActorSetup setup)
    {
        if (actor.Kind != EventActorKind.Id)
        {
            if (Actor(actor) is { } entry) entry.SetUp(setup, Leader.Position);
            return;
        }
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
        var point = (actor is 0 or -1 ? Leader : Actor(actor)).Position;
        Camera.Focus(point.X + (x << 8), point.Y + (y << 8), point.Z + (z << 8), flags);
    }

    /// <summary>The position actor_copy_position names: the <see cref="Leader"/>'s for -1 (compared as 16 bits), otherwise the id's.</summary>
    public FieldPoint PositionOf(int actor) => ((short)actor == -1 ? Leader : Actor((short)actor)).Position;
}

public sealed partial class FieldWorld
{
    /// <summary>
    /// Slot 35's routine 0xdbcf198538a733bb (1 site, passing 36, which it does not read): every actor in the table with
    /// id 36 gets <see cref="FieldActor.Word1E"/> = 0. Its value is 0.
    /// </summary>
    public int ClearActor36Word1E()
    {
        foreach (var actor in Actors)
            if (actor.Id == 36) actor.Word1E = 0;
        return 0;
    }

    /// <summary>
    /// Halfwords +0x28, +0x2A, +0x2C and +0x2E of the leader's record (the block G+0x810 points to) and the four
    /// halfwords at G+0x81C..+0x822, which routine 0x310b6da4bf38a1f6 writes with the same values, and +0x16 of the
    /// leader's record, which it copies for -1. Their meanings are not established.
    /// </summary>
    public readonly short[] LeaderWords28 = new short[4], GameWords81C = new short[4];

    public short LeaderWord16;

    /// <summary>
    /// Slot 28's box test (0xcb5e8dbadd192aaf; 3 sites, actors 50, 53, 56): 1 when the leader stands strictly within half
    /// the actor's box of it in x and in z (<see cref="FieldActor.BoxSizeX"/> &gt;&gt; 1 and
    /// <see cref="FieldActor.BoxSizeZ"/> &gt;&gt; 1 against the distance in whole units, positions shifted right by 8,
    /// rounding down), otherwise 0. The id is taken as 16 bits.
    /// </summary>
    public int LeaderInBox(int actor)
    {
        var entry = Actor((short)actor);
        if (Math.Abs((Leader.Position.X >> 8) - (entry.Position.X >> 8)) - (entry.BoxSizeX >> 1) >= 0) return 0;
        return Math.Abs((Leader.Position.Z >> 8) - (entry.Position.Z >> 8)) - (entry.BoxSizeZ >> 1) < 0 ? 1 : 0;
    }

    /// <summary>
    /// leader_place_at_actor(actor, dx, dy, dz): the leader's position becomes the actor's plus the offsets shifted
    /// left by 8 (full 32 bits), through the leader pointer at G+0x810. 8 reached sites in 6 slots.
    /// </summary>
    public void PlaceLeaderAt(int actor, int x, int y, int z)
    {
        var at = Actor(actor).Position;
        Leader.Position.Set(at.X + (x << 8), at.Y + (y << 8), at.Z + (z << 8));
    }

    /// <summary>
    /// Half-word +0x20 of the leader's record (the block G+0x810 points to): when positive, the 1-based table index of an
    /// actor that leader_touched_word reads. Its meaning (an actor the leader is in contact with is likely) is not established.
    /// </summary>
    public short LeaderWord20;

    /// <summary>
    /// leader_touched_word(): when <see cref="LeaderWord20"/> n is positive, <see cref="FieldActor.ObjectWord0C"/> of table
    /// entry n - 1 (sign-extended); otherwise 0.
    /// </summary>
    public int LeaderTouchedWord()
    {
        if (LeaderWord20 <= 0) return 0;
        if (LeaderWord20 > Actors.Count) throw new InvalidOperationException($"the leader's +0x20 names entry {LeaderWord20} of {Actors.Count}");
        return Actors[LeaderWord20 - 1].ObjectWord0C;
    }

    /// <summary>
    /// Slot 51's routine 0x85dec0a0aa849d4c (1 site): var[i] = the id of the actor table entry the leader's
    /// <see cref="LeaderWord20"/> names (1-based), or 0 when it is 0. A negative or too large entry faults.
    /// </summary>
    public void LeaderTouchedIdToVar(int index)
    {
        if (LeaderWord20 == 0) { Variables[index] = 0; return; }
        if (LeaderWord20 < 0 || LeaderWord20 > Actors.Count) throw new InvalidOperationException($"the leader's +0x20 names entry {LeaderWord20} of {Actors.Count}");
        Variables[index] = Actors[LeaderWord20 - 1].Id;
    }

    /// <summary>
    /// actor_place_from(from, to, dx, dy, dz) (slots 38 and 118, 8 sites): <paramref name="to"/>'s position becomes
    /// <paramref name="from"/>'s plus the offsets (16-bit script units, shifted left by 8). Each of the two actors is the
    /// leader's record for -1 (compared as 16 bits) and otherwise the actor lookup's. Returns the last offset in field
    /// units (the routine's v0), which goes to the result register.
    /// </summary>
    public int PlaceActorFrom(int from, int to, int dx, int dy, int dz)
    {
        var source = (short)from == -1 ? Leader.Position : Actor((short)from).Position;
        var target = (short)to == -1 ? Leader.Position : Actor((short)to).Position;
        target.X = source.X + ((short)dx << 8);
        target.Y = source.Y + ((short)dy << 8);
        target.Z = source.Z + ((short)dz << 8);
        return (short)dz << 8;
    }

    /// <summary>
    /// leader_quarter(actor) (slots 26, 30, 32, 38; 6 sites): which side of the looked-up actor the leader is on, by the
    /// larger of the two horizontal distances (field units): along x (x strictly larger), 0 when the leader's x is
    /// greater than the actor's and 1 otherwise; along z, 2 when the leader's z is greater and 3 otherwise.
    /// </summary>
    public int LeaderQuarter(int actor)
    {
        var body = Actor(actor).Position; var leader = Leader.Position;
        int dx = System.Math.Abs(leader.X - body.X), dz = System.Math.Abs(leader.Z - body.Z);
        if (dz < dx) return body.X < leader.X ? 0 : 1;
        return body.Z < leader.Z ? 2 : 3;
    }

    /// <summary>
    /// leader_in_actor_box(actor, mx, my, mz) (slot 65, 8 sites, actors 105..115 with no margins): var[0] = 1 when the
    /// leader is inside the looked-up actor's box grown by the margins, else 0. Per axis the distance between the two
    /// positions, in whole map units (its magnitude shifted right by 8), must be below half the box size
    /// (<see cref="FieldActor.BoxSizeX"/>…, halved as unsigned bytes) plus the margin on x and z, and at most half the
    /// size plus the margin plus 24 on y; the margins are 16-bit. Returns 1 inside and, outside, the bank's address
    /// (the routine's v0 after it stores the 0), which goes to the result register (the scripts call it with 0x12).
    /// </summary>
    public int LeaderInActorBox(int actor, int mx, int my, int mz)
    {
        var body = Actor((short)actor);
        var leader = Leader.Position; var at = body.Position;
        bool inside = (System.Math.Abs(leader.X - at.X) >> 8) - (body.BoxSizeX >> 1) - (short)mx < 0
            && (System.Math.Abs(leader.Y - at.Y) >> 8) - (body.BoxSizeY >> 1) - ((short)my + 24) <= 0
            && (System.Math.Abs(leader.Z - at.Z) >> 8) - (body.BoxSizeZ >> 1) - (short)mz < 0;
        Variables[0] = inside ? 1 : 0;
        return inside ? 1 : VariablesAddress;
    }

    /// <summary>
    /// actor_flag_bit(actor, bit) (slot 49, 5 sites, actors 113 and 192..195, bit 2): sets bit <paramref name="bit"/>
    /// (low 5 bits) of the looked-up actor's <see cref="FieldActor.Flags"/>; returns the bit's mask (the routine's v0).
    /// </summary>
    public int SetActorFlagBit(int actor, int bit)
    {
        uint mask = 1u << (bit & 31);
        Actor(actor).Flags |= mask;
        return (int)mask;
    }

    /// <summary>
    /// Slot 22's clear_actor_21() (4 sites): <see cref="FieldActor.Word1E"/> = 0 on every actor with id 21 from the last
    /// table index down to 1. Returns the routine's v0: the id of the actor at index 1 when the table has two or more,
    /// else the count (the scripts call it with 0x12, so the result register takes it).
    /// </summary>
    public int ClearActor21()
    {
        for (int index = Actors.Count - 1; index >= 1; index--)
            if (Actors[index].Id == 21) Actors[index].Word1E = 0;
        return Actors.Count > 1 ? Actors[1].Id : Actors.Count;
    }

    /// <summary>
    /// Slot 66's actor_wrap_yaw(actor) (3 sites): the looked-up actor's model y rotation (<see cref="FieldActor.RotationY"/>)
    /// becomes its remainder by 4096 (rounding towards zero) plus 4096 when negative, which is returned (the routine's
    /// v0, as 16 bits).
    /// </summary>
    public int WrapActorYaw(int actor)
    {
        var body = Actor(actor);
        int yaw = body.RotationY % 4096;
        if ((short)yaw < 0) yaw += 4096;
        body.RotationY = (short)yaw;
        return body.RotationY;
    }

    /// <summary>The slot 1 placement: <see cref="FieldStateCC"/> = 2 and the leader stands at (x, y, z) map units.</summary>
    public void PlaceLeader(int x, int y, int z)
    {
        FieldStateCC = 2;
        Leader.Position.Set(x << 8, y << 8, z << 8);
    }

    /// <summary>
    /// Byte +0x15 of the leader's record (the block G+0x810 points to, whose +0, +4 and +8 are the position), signed:
    /// the leader's facing in sixteenths of a turn (0 north, 4 east, 8 south, 12 west), -1 (0xFF) when the leader holds
    /// no direction. <c>var_from_leader_15(i)</c> copies it into var[i].
    /// </summary>
    /// <remarks>Established from the code that reads it (the user's allowed last resort): slot 19's leader_side
    /// (0xb9084d5ef4afd5c2) tests it for 4 and 12, the east and the west, and slot 0's routine (0x8014C8BC) copies it
    /// with its low bit cleared. The Gate Bridge's gate (slot 0's entry 39) asks for 12, the west, before it opens to
    /// the Bridge Key. The byte is the leader's own facing, so it follows it.</remarks>
    public sbyte LeaderByte15 => Leader.Facing.Kind switch
    {
        ActorFacingKind.Direction => (sbyte)Leader.Facing.Direction,
        ActorFacingKind.Clear => -1,
        _ => 0,
    };

    /// <summary>
    /// The actor lookup helper as a table index, the form the task launchers test: the highest index from count-1 down
    /// to 1 whose <see cref="FieldActor.Id"/> equals <paramref name="id"/>, otherwise 0, which the launchers read as
    /// "no such actor" (the helper never checks index 0). Established from the helper's code (the user's allowed last
    /// resort); <see cref="Actor(int)"/> is the same search returning the entry.
    /// </summary>
    public int ActorIndex(int id)
    {
        for (int index = Actors.Count - 1; index > 0; index--)
            if (Actors[index].Id == id) return index;
        return 0;
    }
}

public sealed partial class FieldActor
{
    /// <summary>
    /// Whether two actors' boxes meet, as slot 28's contact test computes it: the distance between their positions
    /// along x and along z, in whole map units (the absolute difference shifted right by 8), is at most half the sum of
    /// their box sizes (<see cref="BoxSizeX"/>, <see cref="BoxSizeZ"/>) plus <paramref name="margin"/>. Height is not
    /// compared.
    /// </summary>
    public bool Touches(FieldActor other, int margin) =>
        Math.Abs(other.Position.X - Position.X) >> 8 <= (BoxSizeX + other.BoxSizeX + margin) >> 1
        && Math.Abs(other.Position.Z - Position.Z) >> 8 <= (BoxSizeZ + other.BoxSizeZ + margin) >> 1;

    /// <summary>
    /// Motion player +0x20 and +0x22 (s16), the one model of both halfwords: slot 117's motion blend moves +0x20 between 0
    /// and 8192 and holds +0x22 at 8192, slot 17's task 6 launcher clears +0x20, and the flash handler drives both. Their
    /// effect is in the executable and is not established.
    /// </summary>
    public short MotionWord20, MotionWord22;

    /// <summary>
    /// Slot 5 flags_inverted(actor, clear, low, high, word50) (0xa71ca5d4c9677fad): sets bit 8 of <see cref="Flags50"/>;
    /// then when the low 16 bits of <paramref name="clear"/> are non-zero, clears <c>(int)(short)high | low &lt;&lt; 16</c>
    /// from <see cref="Flags"/> and <paramref name="word50"/> from <see cref="Flags50"/>; otherwise sets
    /// <c>high &lt;&lt; 16 | (int)(short)low</c> in <see cref="Flags"/> and <paramref name="word50"/> in
    /// <see cref="Flags50"/>. (Unlike <see cref="ChangeFlags"/>, a non-zero second argument clears, and the clearing mask
    /// takes the halves the other way round.)
    /// </summary>
    public void ChangeFlagsInverted(int clear, int low, int high, int word50)
    {
        Flags50 |= 8;
        if ((short)clear != 0)
        {
            Flags &= ~((uint)(int)(short)high | (uint)low << 16);
            Flags50 = (ushort)(Flags50 & ~word50);
        }
        else
        {
            Flags |= (uint)high << 16 | (uint)(int)(short)low;
            Flags50 = (ushort)(Flags50 | word50);
        }
    }

    /// <summary>Half-word +0x0C of the object the entry points to at +0x00 (next to <see cref="Id"/> at +0x0A). Its meaning is not established.</summary>
    public short ObjectWord0C;

    /// <summary>
    /// Model +0x18, +0x1A, +0x1C (s16), written by actor_model_offset. Their meaning is not established; scripts write
    /// small signed values (-128..64) on one axis at a time, as for an offset.
    /// </summary>
    public short ModelOffsetX, ModelOffsetY, ModelOffsetZ;

    /// <summary>Flags +0x50 bit 0x40: set when <paramref name="clear"/> is 0, cleared otherwise (fingerprint 0xa959ca86a0e0de9b).</summary>
    public void MarkFlag40(int clear) => Flags50 = clear != 0 ? (ushort)(Flags50 & ~0x40) : (ushort)(Flags50 | 0x40);

    /// <summary>Flags +0x50 bit 0x200, only on an actor with bit 0x4000: set when <paramref name="set"/> is non-zero, cleared otherwise (slot 62).</summary>
    public void MarkArc(int set)
    {
        if ((Flags50 & 0x4000) == 0) return;
        Flags50 = set != 0 ? (ushort)(Flags50 | 0x200) : (ushort)(Flags50 & ~0x200);
    }

    /// <summary>
    /// The slot 14 flag variant: a non-zero low byte of <paramref name="clear"/> clears <c>low &lt;&lt; 16 | (s16)high</c>
    /// from flags +0x4C, otherwise <c>high &lt;&lt; 16 | (s16)low</c> is set (the halves swap between the two ways, as in
    /// the code); flags +0x50 change by <paramref name="word50"/> the same way.
    /// </summary>
    public void ChangeFlagsSwapped(int clear, int low, int high, int word50)
    {
        if ((clear & 0xFF) != 0)
        {
            Flags &= ~((uint)(low << 16) | (uint)(int)(short)high);
            Flags50 = (ushort)(Flags50 & ~word50);
        }
        else
        {
            Flags |= (uint)(high << 16) | (uint)(int)(short)low;
            Flags50 = (ushort)(Flags50 | word50);
        }
    }

    /// <summary>
    /// The slot 43 mark: when entry +0x59 is 0 it becomes 1, +0x4A clears and +0x49 takes 3, 0, 2 or 1 for actor ids
    /// 127, 128, 129, 130 (any other id leaves it).
    /// </summary>
    public void MarkSlot43(int id)
    {
        if (Byte59 != 0) return;
        Byte59 = 1; Word4A = 0;
        switch (id)
        {
            case 127: Byte49 = 3; break;
            case 128: Byte49 = 0; break;
            case 129: Byte49 = 2; break;
            case 130: Byte49 = 1; break;
        }
    }

    // Entry +0x1E (Word1E), +0x49 (Byte49), +0x4A (Word4A) and model +0x04..+0x07 (Shade*) are declared
    // in this file, as are +0x48 (Byte48) and +0x59 (Byte59); the partition-0 routines write them too (slot 86 row, slots 32, 43, 57, 62, 31, 38).

    /// <summary>
    /// Object +0x09: a second actor id next to <see cref="Id"/> (+0x0A). The fade task looks it up as an actor and fades
    /// that actor's model colour together with this one's, so it names a companion actor (a shadow or a part, for
    /// example); which one is not established.
    /// </summary>
    public byte CompanionId;

    /// <summary>
    /// Model +0x04, +0x05, +0x06: a colour the fade task ramps from 128 to 0, and model +0x07, which it sets to 0x21
    /// (33) on every frame of the fade. The layout is that of a GPU primitive's colour and command bytes; how the
    /// field scene uses them is not established.
    /// </summary>
    public byte ShadeRed, ShadeGreen, ShadeBlue, ShadeCode;

    /// <summary>Entry +0x1E (s16): cleared by the fade task when an actor's fade ends. Its meaning is not established.</summary>
    public short Word1E;

    /// <summary>Entry +0x49 (byte) and +0x4A (s16): cleared by slot 30's palette task launcher for actor 77. Meaning not established.</summary>
    public byte Byte49;

    /// <inheritdoc cref="Byte49"/>
    public short Word4A;

    /// <summary>
    /// Model +0x22: the number of frames of the animation the model plays, compared with <see cref="AnimationByte21"/> by
    /// the animation-end task (<see cref="FieldOverlay.AnimationEndHandler"/>), which ends when byte 0x21 equals this less
    /// one; so 0x21 reads as the current frame and 0x22 as the frame count. The count is the animation block's first byte
    /// (the model's animation update 0x800641E0), so it is stale until the next tick after an actor_set_anim.
    /// </summary>
    public byte AnimationByte22;

    /// <summary>Entry +0x48 and +0x59 (bytes), which the slot 57 and 65 actor routines write; meanings not established.</summary>
    public byte Byte48, Byte59;

    /// <summary>Entry +0x2A (s16): cleared by the counter routine of slot 39 (<c>actor.mark_counted</c>); its meaning is not established.</summary>
    public short Entry2A;

    /// <summary>Motion player +0x12 (u16): counted up by one by <c>actor.mark_counted</c>; its meaning is not established.</summary>
    public ushort MotionCounter12;

    /// <summary>
    /// Object +0x02 (s16): a story flag tied to the actor, -1 for none. <c>actor.mark_counted</c> sets the flag it names.
    /// </summary>
    public short ObjectFlag = -1;

    /// <summary>Entry bytes +0x20 and +0x21: set from <see cref="FieldWorld.FieldState00"/> by C0208. Meaning not established.</summary>
    public byte Entry20, Entry21;

    /// <summary>
    /// Entry bytes +0x24, +0x25, +0x26 (signed): the offset of the actor's box (<see cref="BoxSizeX"/>) from its
    /// position, in map units. C0226 and actor.set_box_offset (C0128) set it, C0513 sets y and z to 32 as it swaps the
    /// box's y and z sizes, and the C0073 launcher adds it to the actor's position (shifted left by 8) as the origin of
    /// its effect. That it offsets the box is read from those uses (the routines' code, the user's allowed last resort);
    /// what the executable does with it is not established.
    /// </summary>
    public sbyte BoxOffsetX, BoxOffsetY, BoxOffsetZ;
}
