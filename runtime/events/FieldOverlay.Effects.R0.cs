// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// A flat line a task handler draws between two points of the field this frame, in script units (the field scene
/// projects both with its camera, as the retail routine does with the GTE): its colour and semi-transparency rule (null:
/// opaque). The retail handlers that draw these build a GP0 0x42 line (mono, semi-transparent) preceded by a draw-mode
/// primitive 0xE1000220 (blend rule 1, the picture plus the line, dithered), both linked at the head of ordering-table
/// entry <c>((z0 + z1) / 16) * 2</c> of the two projected depths, so lines in one entry draw last-linked first.
/// </summary>
public sealed record TaskWorldLine(short X0, short Y0, short Z0, short X1, short Y1, short Z1, ScreenColor Colour, ScreenBlend? Blend) : TaskDraw;

/// <summary>
/// Partition-0 effects: task handlers that draw, with their launchers' state. Each was established by reading the
/// launcher's and the handler's code (the user's allowed last resort) and is written independently.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- slot 43: drips that fall and splash -----------------------------------------------------------------------------

    /// <summary>One drip (18 bytes from an emitter's +0x14): state (0 free, 1 falling, 2 splashing), position in 1/64 script units relative to its emitter, level, velocity and gravity (which a splash reuses as its counter).</summary>
    public sealed class Drip
    {
        public short State, X, Y, Z, Level, VelocityX, VelocityY, VelocityZ, Gravity;
    }

    /// <summary>One of slot 43's four drip emitters (1,460 bytes at 0x80155570): in use (+0), position in script units (+2..+6), wind along x and z (+0x0A, +0x0C), a cleared word (+0x10) and 80 drips.</summary>
    public sealed class DripEmitter
    {
        public short Active, X, Y, Z, WindX, WindZ;
        public int Word10;
        public readonly Drip[] Drips = CreateDrips();

        private static Drip[] CreateDrips()
        {
            var drips = new Drip[DripsPerEmitter];
            for (int i = 0; i < drips.Length; i++) drips[i] = new Drip();
            return drips;
        }
    }

    public const int DripEmitterCount = 4, DripsPerEmitter = 80;
    public readonly DripEmitter[] DripEmitters = [new(), new(), new(), new()];

    /// <summary>
    /// drip_emitter_add(task, position, wind), slot 43's 0x589a9536971063bd (12 sites, task 14, each passing two script
    /// addresses: three halfwords x, y, z and two halfwords wind x, z): unless started, starts the task when a record is
    /// free, marks it started and frees every emitter and drip (the routine also fills a table of eight directions,
    /// sine and cosine of k × 512, which the splash reads; here they are <see cref="Sine"/> and <see cref="Cosine"/>).
    /// Then the first free emitter takes the point and the wind, clears its word and lets one drip go
    /// (<see cref="ReleaseDrip"/>). None free: nothing. The started flag is slot 43's halfword 0x8015514C, the word
    /// task_stop_unlatch clears there (called with the same task, 14), so it is <see cref="TaskLatch"/>; established by a
    /// store/load scan of both routines.
    /// </summary>
    public void AddDripEmitter(FieldWorld world, int task, short x, short y, short z, short windX, short windZ)
    {
        if (TaskLatch[IdIndex(task)] == 0 && StartTask(task) >= 0)
        {
            TaskLatch[IdIndex(task)] = 1;
            foreach (var emitter in DripEmitters)
            {
                emitter.Active = 0;
                foreach (var drip in emitter.Drips) drip.State = 0;
            }
        }
        int index = Array.FindIndex(DripEmitters, emitter => emitter.Active == 0);
        if (index < 0) return;
        var free = DripEmitters[index];
        free.Active = 1; free.X = x; free.Y = y; free.Z = z; free.WindX = windX; free.WindZ = windZ; free.Word10 = 0;
        ReleaseDrip(world, index);
    }

    /// <summary>
    /// Lets one drip of an emitter in use go: its first free drip starts falling from the emitter's point with level
    /// 8064, velocity (r % 32, -(r % 16 + 96), r % 32) and gravity r % 4 + 8, each r a fresh draw of the game's random
    /// generator (not reproduced: <see cref="FieldWorld.NextRandom"/> stands in). No free drip: nothing.
    /// </summary>
    private void ReleaseDrip(FieldWorld world, int emitter)
    {
        var source = DripEmitters[emitter];
        if (source.Active == 0) return;
        var drip = Array.Find(source.Drips, candidate => candidate.State == 0);
        if (drip is null) return;
        drip.State = 1; drip.X = 0; drip.Y = 0; drip.Z = 0; drip.Level = 8064;
        drip.VelocityX = (short)(world.NextRandom(32768) % 32);
        drip.VelocityY = (short)-(world.NextRandom(32768) % 16 + 96);
        drip.VelocityZ = (short)(world.NextRandom(32768) % 32);
        drip.Gravity = (short)(world.NextRandom(32768) % 4 + 8);
    }

    /// <summary>
    /// The drip handler, slot 43's task 14 (0x8e0a22e3ef248522), which never ends its task. For each emitter in turn it
    /// lets one drip go (<see cref="ReleaseDrip"/>) and then steps its 80 drips:
    /// <list type="bullet">
    /// <item>Falling: a <see cref="TaskWorldLine"/> in (64, 64, 128) from the drip's point (emitter + position / 64) to
    /// the point two frames of velocity on (emitter + (position + 2 × (velocity + wind)) / 64; no wind on y); then the
    /// position moves by the velocity and the wind, the y velocity takes the gravity, and when the line's start lay at
    /// y = -31 or below (screen down) the drip turns to a splash with its counter 0.</item>
    /// <item>Splashing: a ring of eight lines at y = -40 around the drip's x and z, radius counter / 64, joining the
    /// points at angles k × 512 (sine on x, cosine on z, products shifted right by 12), in colour (level / 128,
    /// level / 128, level / 64); then the counter grows by 32 and the level falls by 384, and at radius 10 the drip is
    /// free.</item>
    /// </list>
    /// Shifts are arithmetic and positions 16-bit, as the routine stores them.
    /// </summary>
    [FieldTaskHandler("slot43.drips", 0x8e0a22e3ef248522ul)]
    internal bool DripHandler(FieldWorld world, int record)
    {
        for (int e = 0; e < DripEmitterCount; e++)
        {
            ReleaseDrip(world, e);
            var emitter = DripEmitters[e];
            foreach (var drip in emitter.Drips)
            {
                if (drip.State == 0) continue;
                if (drip.State == 1) { StepFallingDrip(emitter, drip); continue; }
                StepSplash(emitter, drip);
            }
        }
        return true;
    }

    private void StepFallingDrip(DripEmitter emitter, Drip drip)
    {
        short x0 = (short)(emitter.X + (drip.X >> 6)), y0 = (short)(emitter.Y + (drip.Y >> 6)), z0 = (short)(emitter.Z + (drip.Z >> 6));
        short x1 = (short)(emitter.X + ((drip.X + ((drip.VelocityX + emitter.WindX) << 1)) >> 6));
        short y1 = (short)(emitter.Y + ((drip.Y + (drip.VelocityY << 1)) >> 6));
        short z1 = (short)(emitter.Z + ((drip.Z + ((drip.VelocityZ + emitter.WindZ) << 1)) >> 6));
        Draws.Add(new TaskWorldLine(x0, y0, z0, x1, y1, z1, new ScreenColor(0x40, 0x40, 0x80), ScreenBlend.Add));
        drip.X = (short)(drip.X + drip.VelocityX + emitter.WindX);
        drip.Y = (short)(drip.Y + drip.VelocityY);
        drip.VelocityY = (short)(drip.VelocityY + drip.Gravity);
        drip.Z = (short)(drip.Z + drip.VelocityZ + emitter.WindZ);
        if (y0 < -31) return;
        drip.State = 2; drip.Gravity = 0;
    }

    private void StepSplash(DripEmitter emitter, Drip drip)
    {
        int radius = drip.Gravity >> 6;
        short cx = (short)(emitter.X + (drip.X >> 6)), cz = (short)(emitter.Z + (drip.Z >> 6));
        var colour = new ScreenColor((byte)((ushort)drip.Level >> 7), (byte)((ushort)drip.Level >> 7), (byte)((ushort)drip.Level >> 6));
        int dx = radius * Sine(0) >> 12, dz = radius * Cosine(0) >> 12;
        for (int k = 1; k <= 8; k++)
        {
            int angle = (k & 7) * 512;
            int nx = radius * Sine(angle) >> 12, nz = radius * Cosine(angle) >> 12;
            Draws.Add(new TaskWorldLine((short)(cx + dx), -40, (short)(cz + dz), (short)(cx + nx), -40, (short)(cz + nz), colour, ScreenBlend.Add));
            dx = nx; dz = nz;
        }
        drip.Gravity = (short)(drip.Gravity + 32);
        drip.Level = (short)(drip.Level - 384);
        if (drip.Gravity >> 6 >= 10) drip.State = 0;
    }
}

/// <summary>
/// A flat ring a task handler draws around a point of the field this frame: the point in script units, which the field
/// scene projects with its camera; the radii in screen pixels (they do not scale with depth); and the inner and outer
/// colours. The retail handler builds it as 16 gouraud-shaded semi-transparent quads (GP0 0x3A), sector k joining
/// angles k × 256 and (k + 1) × 256 (in 4096ths of a turn; x offset <c>(cos · r) &gt;&gt; 12</c>, y offset
/// <c>(sin · r) &gt;&gt; 12</c>, so positive angles turn down the screen), inner corners first, each preceded by a draw
/// mode primitive 0xE1000220 (the picture plus the ring, dithered), all linked at the head of ordering-table entry
/// <c>depth / 16 + 1</c> of the projected point's depth.
/// </summary>
public sealed record TaskScreenRing(short X, short Y, short Z, short InnerRadius, short OuterRadius, ScreenColor Inner, ScreenColor Outer) : TaskDraw;

public sealed partial class FieldOverlay
{
    // ---- slot 51's task 11: glowing rings on actors ----------------------------------------------------------------------

    /// <summary>One of the three 16-byte glow entries (slot 51 at 0x80151CA8): in use (+0), the actor (+4) and the offset from it in script units (+8, +0x0A, +0x0C).</summary>
    public sealed class ActorGlow
    {
        public int Active, Actor;
        public short X, Y, Z;
    }

    public readonly ActorGlow[] ActorGlows = [new(), new(), new()];

    /// <summary>
    /// Slot 51's actor_glow(task, actor, x, y, z), 0x4eb29998ebe1a568 (2 sites: task 11, actor 120, offsets (2 or 0, -26,
    /// 0)): starts the task unless it runs (when a record is free, freeing the three entries). A negative actor frees the
    /// entry in use for actor -actor. Otherwise, unless an entry in use already holds the actor, the first free entry
    /// takes the actor and offset; none free: nothing.
    /// </summary>
    public void AddActorGlow(int task, int actor, int x, int y, int z)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in ActorGlows) entry.Active = 0;
        if (actor < 0)
        {
            var stopping = Array.Find(ActorGlows, entry => entry.Active != 0 && entry.Actor == -actor);
            if (stopping is not null) stopping.Active = 0;
            return;
        }
        if (Array.Exists(ActorGlows, entry => entry.Active != 0 && entry.Actor == actor)) return;
        var free = Array.Find(ActorGlows, entry => entry.Active == 0);
        if (free is null) return;
        free.Active = 1; free.Actor = actor; free.X = (short)x; free.Y = (short)y; free.Z = (short)z;
    }

    /// <summary>
    /// The actor glow handler (0x27fc4726cfc69ef2; slot 51 task 11 and slot 57 task 18). For each entry in use, at the
    /// actor's position (whole script units, toward zero) plus the entry's offset, two <see cref="TaskScreenRing"/>s:
    /// radius 0 to 4 from white (255, 255, 255) to the pulse colour, and 4 to 8 from the pulse colour to black. The pulse
    /// colour runs from (32, 64, 32) to (64, 128, 64) by s = sin(phase), as the GTE's interpolation computes it:
    /// <c>((c₁ · (4096 - s) &gt;&gt; 12) · 4096 + c₂ · s) &gt;&gt; 12</c> per channel. The phase (record +0x0A) then grows
    /// by 128 within 0..2047, so the glow breathes over 16 frames. With no entry in use the task ends.
    /// </summary>
    [FieldTaskHandler("actor.glow_rings", 0x27fc4726cfc69ef2ul)]
    internal bool ActorGlowHandler(FieldWorld world, int record)
    {
        int s = Sine(RecordWords[record, 5]);
        var pulse = new ScreenColor(Pulse(32, 64, s), Pulse(64, 128, s), Pulse(32, 64, s));
        bool any = false;
        foreach (var entry in ActorGlows)
        {
            if (entry.Active == 0) continue;
            any = true;
            var at = world.Actor(entry.Actor).Position;
            short x = (short)(entry.X + at.X / 256), y = (short)(entry.Y + at.Y / 256), z = (short)(entry.Z + at.Z / 256);
            Draws.Add(new TaskScreenRing(x, y, z, 0, 4, new ScreenColor(255, 255, 255), pulse));
            Draws.Add(new TaskScreenRing(x, y, z, 4, 8, pulse, new ScreenColor(0, 0, 0)));
        }
        RecordWords[record, 5] = (short)((RecordWords[record, 5] + 128) & 0x7FF);
        if (any) return true;
        Tasks[record] = 0;
        return false;

        static byte Pulse(int from, int to, int s) => (byte)((((from * (4096 - s)) >> 12 << 12) + to * s) >> 12);
    }
}
