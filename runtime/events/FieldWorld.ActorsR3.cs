// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition R3: actor-table routines over <see cref="Actors"/> and <see cref="Leader"/>, and one render-block point
/// setter next to <see cref="PlaceRenderPoints"/>, established by reading each
/// routine's code (the user's allowed last resort) and written independently.
/// </summary>
public sealed partial class FieldWorld
{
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
    /// The address of the variable bank (<see cref="Variables"/>): the word at service-table entry 0x24 in the
    /// executable's table at 0x80011124 (entry 0x18 there is <see cref="GameStateAddress"/>). A routine that leaves the
    /// bank's address in v0 returns it.
    /// </summary>
    public const int VariablesAddress = unchecked((int)0x800F6870);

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
    /// Point A of the render block, as two slot routines set it (the routines' code, the user's allowed last resort): the
    /// mode bytes as <see cref="PlaceRenderPoints"/> leaves them (+0x15136 = 2, +0x17D and +0x17E cleared) and point A =
    /// (x, y, z) as 16 bits, returning -1. With x = -1, point A is instead render anchor <paramref name="anchor"/>'s x, y,
    /// and that anchor's z plus <paramref name="zOffset"/> (the anchor words read as unsigned 16 bits), and the routine
    /// returns that z. Slot 24's render_point_a (0x3cf54d55fc1ff9f9, 8 sites) uses anchor 1 and +200; slot 112's C0470
    /// (2 sites) anchor 0 and -200. The value goes to the result register.
    /// </summary>
    public int PlaceRenderPointA(int x, int y, int z, int anchor, int zOffset)
    {
        Render15136 = 2; Render17D = 0; Render17E = 0;
        if (x != -1)
        {
            RenderPointAX = (short)x; RenderPointAY = (short)y; RenderPointAZ = (short)z;
            return -1;
        }
        int anchorZ = (ushort)RenderAnchorZ[anchor] + zOffset;
        RenderPointAY = (short)y;
        RenderPointAX = (short)RenderAnchorX[anchor];
        RenderPointAZ = (short)anchorZ;
        return anchorZ;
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
    /// Field state (G+0x818) halfwords +0x54 (a latch), +0x56 (a value), +0x58 and +0x5A that slot 3's
    /// <see cref="LatchFieldState54"/> writes (and slot 35's C0514, with 8); slot 62's chain handler reads +0x54.
    /// Meanings not established.
    /// </summary>
    public short FieldState54, FieldState56, FieldState58, FieldState5A;

    /// <summary>
    /// Slot 3's latch_54(value) (3 sites, values 0, 4 and 12): when <see cref="FieldState54"/> is 0 it becomes 1,
    /// +0x56 the value, +0x5A the leader's y in map units (rounded towards zero) and +0x58 -3072; the routine then returns
    /// -3072. Otherwise it changes nothing and returns 1 (its v0, set in the branch delay slot; the value goes to the
    /// result register).
    /// </summary>
    public int LatchFieldState54(int value)
    {
        if (FieldState54 != 0) return 1;
        FieldState54 = 1;
        FieldState56 = (short)value;
        FieldState5A = (short)(Leader.Position.Y / 256);
        FieldState58 = -3072;
        return -3072;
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
}
