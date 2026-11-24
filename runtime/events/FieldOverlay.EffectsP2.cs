// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// A glowing disc a slot's task handler draws at a point of the field (whole field units, before projection). The
/// retail handler projects the point with the camera's transform and, when the projected point (sx, sy) lies within
/// -64..384 by -64..288, draws with additive blending (draw mode 0xE1000220) twelve sectors of 30° from angle 0
/// counter-clockwise on screen: an inner gouraud quad from the centre (255, 255, 0) to dark red (128, 0, 0) at radius
/// r = (24576 / depth) * 3 / 4, and an outer one from dark red at r to black at R = 24576 / depth (integer divisions
/// toward zero; each corner at (sx + cos(a) * radius / 4096, sy - sin(a) * radius / 4096) with a = sector * 4096 / 12),
/// all in the ordering-table entry depth / 4. The field scene owns the projection, so it draws this from the point.
/// </summary>
public readonly record struct FieldGlow(int X, int Y, int Z);

/// <summary>
/// The fireballs of slot 56. Established by reading the launcher and the handler (the user's allowed last resort) and
/// written independently.
/// </summary>
public sealed partial class FieldOverlay
{
    /// <summary>The discs the handlers drew this frame, in handler order; the field scene draws and clears them like <see cref="Quads"/>.</summary>
    public readonly List<FieldGlow> Glows = new();

    /// <summary>One of the 24 fireball entries (36 bytes each); positions in whole field units, y offsets in 1/256.</summary>
    public sealed class Fireball
    {
        public bool Active;
        public short Progress, Delay, Wait, Fall, Gravity, Rise;
        public short FromX, FromY, FromZ, ToX, ToY, ToZ;
        public int Life;
    }

    public const int FireballCount = 24;
    public readonly Fireball[] Fireballs = CreateFireballs();

    /// <summary>The overlay word the handler sets to 1 whenever a fireball sets off; the launcher clears it when it starts the task.</summary>
    public int FireballLaunched;

    private static Fireball[] CreateFireballs()
    {
        var fireballs = new Fireball[FireballCount];
        for (int i = 0; i < fireballs.Length; i++) fireballs[i] = new Fireball();
        return fireballs;
    }

    /// <summary>
    /// fireball_add(task, x0, y0, z0, x1, y1, z1), 26 sites in slot 56: starts the task unless it runs (clearing
    /// <see cref="FireballLaunched"/> and freeing the 24 entries); then the first free entry becomes a fireball from
    /// the first point to the second with a fall speed of -1536, gravity 73, a rise of 0, progress 0 and a life drawn
    /// as (rand % 10) * 2 + 10, which is also its first delay and wait. None free: nothing. The retail rand() sequence
    /// is not reproduced; the draw is <see cref="FieldWorld.NextRandom"/>(10).
    /// </summary>
    public void AddFireball(FieldWorld world, int task, int x0, int y0, int z0, int x1, int y1, int z1)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
        {
            FireballLaunched = 0;
            foreach (var entry in Fireballs) entry.Active = false;
        }
        var fireball = Array.Find(Fireballs, entry => !entry.Active);
        if (fireball is null) return;
        fireball.Active = true; fireball.Fall = -1536; fireball.Gravity = 73; fireball.Rise = 0; fireball.Progress = 0;
        fireball.Life = world.NextRandom(10) * 2 + 10;
        fireball.FromX = (short)x0; fireball.FromY = (short)y0; fireball.FromZ = (short)z0;
        fireball.ToX = (short)x1; fireball.ToY = (short)y1; fireball.ToZ = (short)z1;
        fireball.Delay = fireball.Wait = (short)fireball.Life;
    }

    /// <summary>
    /// The fireball handler, which never ends its task. For each active entry: while its delay runs it counts down.
    /// In flight (progress below 4096), progress 0 sets <see cref="FireballLaunched"/>; progress grows by 96 (held to
    /// 0..4096) and the point is (from * (4096 - p) + to * p) / 4096 per axis; the rise takes the fall speed (or 0 on
    /// the frame progress reaches 4096) and the fall speed takes gravity; the drawn y is (y + rise) / 256. The disc is
    /// drawn there (<see cref="FieldGlow"/>) and the point tested against the leader
    /// (<see cref="FieldWorld.Scorch"/>). Landed, the wait counts down and then the entry sets off again with its
    /// life as delay and wait. Divisions are toward zero.
    /// </summary>
    [FieldTaskHandler("display.fireballs", 0x9ddb943455266f48ul)]
    internal bool FireballHandler(FieldWorld world, int record)
    {
        foreach (var ball in Fireballs)
        {
            if (!ball.Active) continue;
            if (ball.Delay != 0) { ball.Delay--; continue; }
            if (ball.Progress == 4096)
            {
                if (ball.Wait != 0) { ball.Wait--; continue; }
                ball.Fall = -1536; ball.Progress = 0; ball.Rise = 0; ball.Gravity = 73;
                ball.Delay = ball.Wait = (short)ball.Life;
                continue;
            }
            if (ball.Progress == 0) FireballLaunched = 1;
            int p = Math.Clamp((short)(ball.Progress + 96), (short)0, (short)4096);
            ball.Progress = (short)p;
            int rest = 4096 - p;
            int x = (rest * ball.FromX + p * ball.ToX) / 4096;
            int y = (rest * ball.FromY + p * ball.ToY) / 4096;
            int z = (rest * ball.FromZ + p * ball.ToZ) / 4096;
            ball.Rise = p == 4096 ? (short)0 : (short)(ball.Rise + ball.Fall);
            ball.Fall = (short)(ball.Fall + ball.Gravity);
            y = (y + ball.Rise) / 256;
            Glows.Add(new FieldGlow(x, y, z));
            world.Scorch(x, y, z);
        }
        return true;
    }
}

public sealed partial class FieldWorld
{
    /// <summary>
    /// The block service-table entry 0x98 points to (next to the result register): a request byte, a byte and a
    /// halfword. The fireball's hit test fills it with 1, -1 and 100 when the request byte is clear; what the executable
    /// does with it (a hit on the leader is likely) is not established.
    /// </summary>
    public byte HitRequest;
    public sbyte HitByte1;
    public short HitAmount;

    /// <summary>
    /// The fireball's hit test: a point (whole units) within 16 of the leader in x and z and from 32 above to level with
    /// it in y (the leader's position divided by 256 toward zero; bounds inclusive) makes a hit request, unless
    /// <see cref="FieldMode"/> has bit 2 or a request is pending.
    /// </summary>
    public void Scorch(int x, int y, int z)
    {
        var leader = Leader.Position;
        int lx = leader.X / 256, ly = leader.Y / 256, lz = leader.Z / 256;
        if (x < lx - 16 || lx + 16 < x || y < ly - 32 || ly < y || z < lz - 16 || lz + 16 < z) return;
        if ((FieldMode & 2) != 0 || HitRequest != 0) return;
        HitRequest = 1; HitByte1 = -1; HitAmount = 100;
    }
}
