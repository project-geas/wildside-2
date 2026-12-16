// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The actor tasks: launchers, their overlay state and the per-frame handlers that move, turn, fade and mark actors
/// (jumps along arcs, hops, moves, turns, sequences, lifts, rings, walks, markers and the position stack). Each was
/// established by reading the launcher's and the handler's code (the user's allowed last resort) and is written
/// independently.
/// </summary>
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
public sealed partial class FieldOverlay
{
    /// <summary>One of the four 36-byte jump entries (overlay globals): actor 0 is free. Positions in script units.</summary>
    public sealed class Jump
    {
        public short Actor, Step, Position;
        public bool Falling;
        public int Speed, Change, Height;
        public short FromX, FromY, FromZ, ToX, ToY, ToZ;
    }

    public const int JumpCount = 4;
    public readonly Jump[] Jumps = [new(), new(), new(), new()];

    /// <summary>Actor flag word +0x50 bits: the arc mark is set during a jump, only on actors with the guard bit.</summary>
    private const ushort ArcGuard = 0x4000, ArcMark = 0x200;

    /// <summary>
    /// actor_arc_move(task, actor, step, height, from, to), 75 reached sites: starts the task unless it runs (clearing
    /// the four jumps), then puts the actor into the first free jump (none free: no jump). <paramref name="from"/> and
    /// <paramref name="to"/> are script addresses (expression 0x15) of three halfwords in <paramref name="slot"/>.
    /// </summary>
    /// <remarks>A from x of -1 or -2 means the actor's x; a from y or z of -1, or a from x of -2, means the actor's y or
    /// z; where a from component is -1 the to component is an offset from the actor. The vertical speed starts at
    /// height * 256 and changes by (height * 256) / (2048 / step) per frame. A step above 2048 or of 0 divides by zero
    /// in retail and is rejected. The actor's arc mark (flags +0x50 bit 0x200) is set when it has bit 0x4000.</remarks>
    public void ArcMove(FieldWorld world, EventSlot slot, int task, int actor, int step, int height, int from, int to)
    {
        if ((short)step == 0 || 2048 / (short)step == 0) throw new InvalidOperationException($"actor_arc_move step {step} divides by zero");
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in Jumps) entry.Actor = 0;
        var jump = Array.Find(Jumps, entry => entry.Actor == 0);
        if (jump is null) return;
        var (fx, fy, fz) = Point(slot, from);
        var (tx, ty, tz) = Point(slot, to);
        var body = world.Actor(actor);
        short ax = (short)(body.Position.X / 256), ay = (short)(body.Position.Y / 256), az = (short)(body.Position.Z / 256);
        jump.Actor = (short)actor; jump.Step = (short)step; jump.Position = 0; jump.Falling = false;
        jump.Speed = height << 8; jump.Change = (height << 8) / (2048 / jump.Step); jump.Height = 0;
        jump.FromX = fx is -1 or -2 ? ax : fx;
        jump.FromY = fy == -1 || fx == -2 ? ay : fy;
        jump.FromZ = fz == -1 || fx == -2 ? az : fz;
        jump.ToX = fx == -1 ? (short)(tx + ax) : tx;
        jump.ToY = fy == -1 ? (short)(ty + ay) : ty;
        jump.ToZ = fz == -1 ? (short)(tz + az) : tz;
        if ((body.Flags50 & ArcGuard) != 0) body.Flags50 |= ArcMark;
    }


    /// <summary>
    /// The actor_arc_move handler. For each jump: the actor is put at ((4096 - t) * from + t * to) / 4096 script units,
    /// plus on y the accumulated height, which first takes the speed (up, negative y; down once falling) while the speed
    /// takes the change; then t grows by the step. At t = 2048 the jump turns to falling with speed 0; past 4096 the
    /// actor's arc mark clears and the jump is free. The task ends, with var[0] = 0, on the first frame that starts
    /// with no jump.
    /// </summary>
    [FieldTaskHandler("actor.arc_move", 0x7bdb4afb0398ec58ul)]
    internal bool ArcHandler(FieldWorld world, int record)
    {
        int active = 0;
        foreach (var jump in Jumps)
        {
            if (jump.Actor == 0) continue;
            active++;
            var body = world.Actor(jump.Actor);
            int t = jump.Position, rest = 4096 - t;
            jump.Height = jump.Falling ? jump.Height + jump.Speed : jump.Height - jump.Speed;
            jump.Speed = jump.Falling ? jump.Speed + jump.Change : jump.Speed - jump.Change;
            body.Position.Set((rest * jump.FromX + t * jump.ToX) / 4096 << 8, ((rest * jump.FromY + t * jump.ToY) / 4096 << 8) + jump.Height,
                (rest * jump.FromZ + t * jump.ToZ) / 4096 << 8);
            jump.Position = (short)(jump.Position + jump.Step);
            if (jump.Position >= 2048 && !jump.Falling) { jump.Position = 2048; jump.Speed = 0; jump.Falling = true; }
            if (jump.Position > 4096)
            {
                if ((body.Flags50 & ArcGuard) != 0) body.Flags50 = (ushort)(body.Flags50 & ~ArcMark);
                jump.Actor = 0;
            }
        }
        if (active > 0) return true;
        world.Variables[0] = 0;
        return false;
    }
}

public sealed partial class FieldOverlay
{
    // ---- animation end (39 slots) --------------------------------------------------------------------------------------

    /// <summary>
    /// The animation-end handler: the actor whose id is the record's parameter (+0x04, <see cref="RecordWords"/>) is watched
    /// until its model's frame byte (<see cref="FieldActor.AnimationByte21"/>) equals its frame count less one
    /// (<see cref="FieldActor.AnimationByte22"/>), compared as bytes against an int; then var[63] = 0 and the task ends.
    /// So a script that sets var[63] and starts the task can wait for the animation's last frame. Its launcher is
    /// task_start_arg (<see cref="StartSeeded"/> with the argument), which every slot calls from one subroutine that sets var[63] and
    /// waits while it is set.
    /// </summary>
    [FieldTaskHandler("actor.animation_end", 0xd60433e40f7e558bul)]
    internal bool AnimationEndHandler(FieldWorld world, int record)
    {
        var actor = world.Actor(RecordWords[record, 2]);
        if (actor.AnimationByte21 != actor.AnimationByte22 - 1) return true;
        world.Variables[63] = 0;
        Tasks[record] = 0;
        return false;
    }

    // ---- actor fade (7 slots) ------------------------------------------------------------------------------------------

    /// <summary>
    /// The fade handler, started by task_start_param(id, actor) (slot 20 +0x707A and seventeen more sites): the record's
    /// +0x06 grows by 91 a frame; at 4096 or more it is held at 4096, the task ends and the actor's
    /// <see cref="FieldActor.Word1E"/> is cleared. Every frame, the end frame included, the actor's three
    /// <see cref="FieldActor.ShadeRed"/> bytes become (4096 - progress) * 255 / 4096 (toward zero) and bits 0x21 are set
    /// in <see cref="FieldActor.ShadeCode"/>. So the actor fades from 255 to 0 over 46 frames.
    /// </summary>
    [FieldTaskHandler("actor.fade", 0xcbb0663ce75a148cul)]
    internal bool ActorFadeHandler(FieldWorld world, int record)
    {
        var actor = world.Actor(RecordWords[record, 2]);
        RecordWords[record, 3] = (short)(RecordWords[record, 3] + 91);
        bool done = RecordWords[record, 3] >= 4096;
        if (done) { Tasks[record] = 0; actor.Word1E = 0; RecordWords[record, 3] = 4096; }
        byte level = (byte)((4096 - RecordWords[record, 3]) * 255 / 4096);
        actor.ShadeRed = actor.ShadeGreen = actor.ShadeBlue = level;
        actor.ShadeCode |= 0x21;
        return !done;
    }

    // ---- actor hops (8 slots) ------------------------------------------------------------------------------------------

    /// <summary>One of the five 16-byte hop entries (overlay globals).</summary>
    public sealed class Hop
    {
        public bool Active;
        public short Actor, Count, Step, Angle, Amplitude;
        public int BaseY;
    }

    public readonly Hop[] Hops = [new(), new(), new(), new(), new()];

    /// <summary>
    /// The hop launcher's behaviour (its fingerprint, 0x7c03ad199a587c84 in slot 6, is bound elsewhere; this
    /// is the state it leaves): starts the task unless it runs (freeing the five entries), then the first free entry
    /// takes the actor, the count, an amplitude of -height &lt;&lt; 8 (up is negative y), a step of 2048 / frames, angle 0
    /// and the actor's y as base; the actor's flag 0x200 of <see cref="FieldActor.Flags50"/> is set. None free: no hop.
    /// </summary>
    public void StartHop(FieldWorld world, int task, int actor, int height, int count, int frames)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in Hops) entry.Active = false;
        var hop = Array.Find(Hops, entry => !entry.Active);
        if (hop is null) return;
        if (frames == 0) throw new InvalidOperationException("a hop of 0 frames divides by zero");
        var body = world.Actor(actor);
        hop.Active = true; hop.Actor = (short)actor; hop.Count = (short)count; hop.Amplitude = (short)(-height << 8);
        hop.Angle = 0; hop.Step = (short)(2048 / frames); hop.BaseY = body.Position.Y;
        body.Flags50 |= 0x200;
    }

    /// <summary>
    /// The hop handler. For each active entry: while its angle is below 2048 (no bit of 0xF800 set) the actor's y is
    /// base + (amplitude * sin(angle)) &gt;&gt; 12, with <see cref="Sine"/>, and the angle grows by the step; once the angle has passed half a turn the count falls by one, and
    /// either the angle restarts at 0 for another hop, or (count 0) the entry is freed, the actor's flag 0x200 is
    /// toggled and its y returns to the base. When a frame finds no hop still going, the task ends with var[0] = 0.
    /// </summary>
    [FieldTaskHandler("actor.hop", 0x17be78bd22b7282bul)]
    internal bool HopHandler(FieldWorld world, int record)
    {
        int going = 0;
        foreach (var hop in Hops)
        {
            if (!hop.Active) continue;
            var body = world.Actor(hop.Actor);
            if ((hop.Angle & 0xF800) != 0)
            {
                hop.Count--;
                if (hop.Count > 0) { hop.Angle = 0; going++; continue; }
                hop.Active = false;
                body.Flags50 ^= 0x200;
                body.Position.Y = hop.BaseY;
                continue;
            }
            going++;
            int sine = Sine(hop.Angle);
            body.Position.Y = hop.BaseY + ((hop.Amplitude * sine) >> 12);
            hop.Angle = (short)(hop.Angle + hop.Step);
        }
        if (going > 0) return true;
        Tasks[record] = 0;
        world.Variables[0] = 0;
        return false;
    }

    /// <summary>
    /// The handler of actor.turn (<see cref="TurnActorModel"/>), 13 slots. While the frames done
    /// (<see cref="TurnDoneWord"/>) are fewer than the frames (<see cref="TurnFramesWord"/>), the step is added (16 bits)
    /// to the model rotation of the actor on the axis (0 x, 1 y, 2 z; another axis turns nothing) and one frame is
    /// counted. When they are not fewer, the task ends and var[0] becomes 0.
    /// </summary>
    [FieldTaskHandler("actor.turn", 0x72ab76beacae24f6ul)]
    internal bool ActorTurnHandler(FieldWorld world, int record)
    {
        if (RecordWords[record, TurnDoneWord] >= RecordWords[record, TurnFramesWord])
        {
            world.Variables[0] = 0;
            return false;
        }
        var body = world.Actor(RecordWords[record, TurnActorWord]);
        short step = RecordWords[record, TurnStepWord];
        switch (RecordWords[record, TurnAxisWord])
        {
            case 0: body.RotationX += step; break;
            case 1: body.RotationY += step; break;
            case 2: body.RotationZ += step; break;
        }
        RecordWords[record, TurnDoneWord]++;
        return true;
    }

    /// <summary>
    /// The actor move handler (fingerprint 0xaaa9dab0d4e00815, 14 slots; launcher <see cref="StartMove"/>). Each frame,
    /// for each active <see cref="Moves"/> entry, the looked-up actor's position becomes
    /// <c>((4096 - c) × start + c × end) / 4096</c> map units per axis (32-bit products, rounding towards zero) shifted
    /// left by 8, with c the entry's counter; then the counter grows by the speed (16 bits). A counter of 4096 or more
    /// frees the entry (after that frame's position, so the last placed position is short of the end unless a step lands
    /// on it); the counter is clamped to 0..4096. When no entry was active at the start of the frame, var[0] becomes 0 and
    /// the task ends.
    /// </summary>
    [FieldTaskHandler("actor.move", 0xaaa9dab0d4e00815ul)]
    internal bool MoveHandler(FieldWorld world, int record)
    {
        int active = 0;
        foreach (var move in Moves)
        {
            if (move.Active == 0) continue;
            var body = world.Actor(move.Actor);
            int c = move.Counter;
            body.Position.Set(Lerp(move.FromX, move.ToX, c) << 8, Lerp(move.FromY, move.ToY, c) << 8, Lerp(move.FromZ, move.ToZ, c) << 8);
            move.Counter = (short)(move.Counter + move.Speed);
            if (move.Counter >= 4096) move.Active = 2;
            move.Counter = (short)System.Math.Clamp((int)move.Counter, 0, 4096);
            if (move.Active == 2) move.Active = 0;
            active++;
        }
        if (active != 0) return true;
        world.Variables[0] = 0;
        return false;

        static int Lerp(int from, int to, int c) => unchecked((4096 - c) * from + c * to) / 4096;
    }

    // The actor ring effect's handler over <see cref="Ring"/> block. Established by reading the
    // handler and the executable's matrix services it calls (the user's allowed last resort) and written independently.
    /// <summary>
    /// The overlay word the ring's curtain grows (+128 a frame up to 4096); its radius is the word / 128 map units.
    /// 4096 is the slot data's value in each of the 35 ring slots checked, and nothing else in those slots lowers it (an
    /// actor routine of slot 19 copies it into a model's scale), so the curtain stands at its full radius of 32.
    /// </summary>
    public int RingCurtainGrowth = 4096;

    /// <summary>
    /// The actor ring handler (fingerprint 0x42b5bc002ce1d3e4, 39 table entries in 39 slots; launched by
    /// <see cref="StartRing"/>). Each frame, around the ring actor (the actor lookup's entry):
    /// <list type="number">
    /// <item>Two tilted rings, k = 0 and 1: the high half of <see cref="ActorRing.Phase"/>[k] (a yaw) loses 128; its low
    /// half becomes sin(spin) / 6 × radius / 16 and <see cref="ActorRing.Height"/>[k] cos(spin) / 6 × radius / 16 (each
    /// division rounding towards zero; they are tilts about x and z); the spin then gains 32. Those three angles make a
    /// rotation (<see cref="Rotation"/>), whose columns are scaled by ScaleX, ScaleY, ScaleZ / 4096. Twelve points
    /// <c>v = (cos(341 i) × 24 &gt;&gt; 12, 0 or -1, -(sin(341 i) × 24 &gt;&gt; 12))</c> are rotated (the GTE's MVMVA with a
    /// 12-bit shift; the middle component is the high half of the stored x word: -1 when x is negative) and placed at
    /// the actor's position in map units (rounded towards zero), 24 higher. The ring draws as a
    /// <see cref="TaskDottedLoop"/> with segment i coloured (max(0, 128 - 16 i), max(0, 96 - 16 i), 0), blend
    /// <see cref="ScreenBlend.AddQuarter"/>.</item>
    /// <item>A curtain: <see cref="ActorRing.Word2C"/> loses 110 and <see cref="RingCurtainGrowth"/> grows (the radius
    /// uses the value before). Point i (angle 341 i) is the actor's position plus (cos × r / 16, 0, -sin × r / 16) with
    /// r = growth / 128, in map units; its height is <see cref="ActorRing.Word2E"/> + 6 sin(old +0x2C + 2100 i) / 4096.
    /// Each of the twelve sides is a <see cref="TaskFieldQuad"/> from the top of point i to the top of the next and their
    /// feet; the tops are black, the feet coloured from the new +0x2C angle h: foot i (cos h / 256 + 64, sin h / 256 + 32,
    /// 0), foot i + 1 (sin h / 256 + 64, cos h / 256 + 32, 0), blend <see cref="ScreenBlend.Add"/>, depth bias -16.</item>
    /// </list>
    /// Every stored point packs y into the high half of a word whose low half is x, ORed with x as a full word, so a
    /// point with a negative x has y = -1; the draws keep that. The task runs until it is stopped.
    /// </summary>
    [FieldTaskHandler("actor.ring", 0x42b5bc002ce1d3e4ul)]
    internal bool RingHandler(FieldWorld world, int record)
    {
        var ring = Ring;
        var body = world.Actor(ring.Actor);
        int ax = body.Position.X / 256, ay = body.Position.Y / 256, az = body.Position.Z / 256;
        for (int k = 0; k < 2; k++)
        {
            int phase = ring.Phase[k];
            short yaw = (short)((phase >> 16) - 128);
            short tiltX = (short)(unchecked(Sine(ring.Spin[k]) / 6 * ring.Radius) / 16);
            ring.Height[k] = (short)(unchecked(Cosine(ring.Spin[k]) / 6 * ring.Radius) / 16);
            ring.Phase[k] = yaw << 16 | (ushort)tiltX;
            ring.Spin[k] = (short)(ring.Spin[k] + 32);
            var m = Rotation(tiltX, yaw, ring.Height[k]);
            int[] scale = [ring.ScaleX, ring.ScaleY, ring.ScaleZ];
            for (int row = 0; row < 3; row++)
                for (int column = 0; column < 3; column++)
                    m[row * 3 + column] = (short)(unchecked(m[row * 3 + column] * scale[column]) >> 12);
            var points = new TaskPoint[12];
            var colours = new ScreenColor[12];
            for (int i = 0; i < 12; i++)
            {
                int vx = Cosine(341 * i) * 24 >> 12;
                int vy = vx < 0 ? -1 : 0;
                int vz = -(Sine(341 * i) * 24 >> 12);
                long mac1 = ((long)m[0] * vx + (long)m[1] * vy + (long)m[2] * vz) >> 12;
                long mac2 = ((long)m[3] * vx + (long)m[4] * vy + (long)m[5] * vz) >> 12;
                long mac3 = ((long)m[6] * vx + (long)m[7] * vy + (long)m[8] * vz) >> 12;
                int x = ax + (int)mac1;
                points[i] = new TaskPoint((short)x, x < 0 ? (short)-1 : (short)(ay + (int)mac2 - 24), (short)((ushort)mac3 + az));
                colours[i] = new ScreenColor((byte)System.Math.Max(0, 128 - 16 * i), (byte)System.Math.Max(0, 96 - 16 * i), 0);
            }
            Draws.Add(new TaskDottedLoop(points, colours, ScreenBlend.AddQuarter));
        }

        int wave = ring.Word2C;
        ring.Word2C = (short)(wave - 110);
        int radius = RingCurtainGrowth << 5 >> 12;
        RingCurtainGrowth = System.Math.Clamp(RingCurtainGrowth + 128, 0, 4096);
        var feet = new TaskPoint[12];
        var tops = new TaskPoint[12];
        for (int i = 0; i < 12; i++)
        {
            int x = (body.Position.X + (Cosine(341 * i) * radius >> 4)) / 256;
            int z = (body.Position.Z - (Sine(341 * i) * radius >> 4)) / 256;
            int height = ring.Word2E + 6 * Sine(wave + 2100 * i) / 4096;
            short y = x < 0 ? (short)-1 : (short)ay;
            feet[i] = new TaskPoint((short)x, y, (short)z);
            tops[i] = new TaskPoint((short)x, x < 0 ? (short)-1 : (short)(y - height), (short)z);
        }
        int h = ring.Word2C;
        var footA = new ScreenColor((byte)(Cosine(h) / 256 + 64), (byte)(Sine(h) / 256 + 32), 0);
        var footB = new ScreenColor((byte)(Sine(h) / 256 + 64), (byte)(Cosine(h) / 256 + 32), 0);
        var black = new ScreenColor(0, 0, 0);
        for (int i = 0; i < 12; i++)
        {
            int j = i == 11 ? 0 : i + 1;
            Draws.Add(new TaskFieldQuad(new(tops[i], black), new(tops[j], black), new(feet[i], footA), new(feet[j], footB), ScreenBlend.Add,
                TaskQuadDepth.LastVertex, -16));
        }
        return true;
    }

    /// <summary>
    /// The executable's rotation-matrix service (service-table entry 0x28) for angles (x, y, z) in 4096ths of a turn: a
    /// row-major 3 × 3 matrix in 4096ths, each product shifted right by 12 as the service does. With s and c the sine
    /// and cosine of each angle: row 0 (cz cy, -sz cy, sy); row 1 (sz cx - (cz (-sy)) sx, cz cx + (sz (-sy)) sx,
    /// -(cy sx)); row 2 (sz sx + (cz (-sy)) cx, cz sx - (sz (-sy)) cx, cy cx). The service reads its own sine table;
    /// <see cref="Sine"/> stands in for it.
    /// </summary>
    public static short[] Rotation(int x, int y, int z)
    {
        int sx = Sine(x), cx = Cosine(x), sy = Sine(y), cy = Cosine(y), sz = Sine(z), cz = Cosine(z);
        int a = cz * -sy >> 12, b = sz * -sy >> 12;
        return
        [
            (short)(cz * cy >> 12), (short)(-(sz * cy) >> 12), (short)sy,
            (short)((sz * cx >> 12) - (a * sx >> 12)), (short)((cz * cx >> 12) + (b * sx >> 12)), (short)(-(cy * sx) >> 12),
            (short)((sz * sx >> 12) + (a * cx >> 12)), (short)((cz * sx >> 12) - (b * cx >> 12)), (short)(cy * cx >> 12),
        ];
    }

    // ---- slots 35 and 38: actor lift (launcher 0x422bff12b7eeee91, handler 0x214e03a121377fc9) -------------------------

    /// <summary>The lift's overlay globals: the actor (+0), its start and end y (+4, +8), the frames (+12), the counter (+14) and the step (+16).</summary>
    public FieldActor? LiftActor;
    public int LiftFrom, LiftTo;
    public short LiftFrames, LiftCounter, LiftStep;

    /// <summary>
    /// actor_lift(task, actor, height, frames, absolute) (0x422bff12b7eeee91), 6 sites in slots 35 and 38: starts the task
    /// in the first free record (no check that it runs; none free: no task, the globals are still set), takes the actor,
    /// its y as the start, as the end height·256 (absolute) or the start plus height·256 (height 16 bits), the frames
    /// (16 bits), the counter 0 and the step 4096 / frames.
    /// </summary>
    public void StartLift(FieldWorld world, int task, int actor, int height, int frames, int absolute)
    {
        StartTask(task);
        var body = world.Actor((short)actor);
        if ((short)frames == 0) throw new InvalidOperationException("actor_lift with 0 frames divides by zero");
        LiftActor = body; LiftFrames = (short)frames; LiftCounter = 0; LiftStep = (short)(4096 / (short)frames);
        LiftFrom = body.Position.Y;
        LiftTo = absolute != 0 ? (short)height << 8 : body.Position.Y + ((short)height << 8);
    }

    /// <summary>
    /// The lift handler (slots 35 and 38): while the counter is not past the frames, the actor's y becomes the blend
    /// ((4096 - t)·start + t·end) / 4096 (32-bit products, toward zero) with t = step·counter (16 bits), and the counter
    /// counts; past them the task ends.
    /// </summary>
    [FieldTaskHandler("actor.lift", 0x214e03a121377fc9ul)]
    internal bool LiftHandler(FieldWorld world, int record)
    {
        if (LiftFrames < LiftCounter) return false;
        var actor = LiftActor ?? throw new InvalidOperationException("the lift handler runs before its launcher");
        int t = (short)(LiftStep * LiftCounter);
        actor.Position.Y = unchecked((4096 - t) * LiftFrom + t * LiftTo) / 4096;
        LiftCounter++;
        return true;
    }

    // ---- slot 59: a jump toward a point (C 0x10bc7b11e57af3bb) --------------------------------------------------------

    /// <summary>
    /// Slot 59's jump globals: the actor (+0), +2, the frames 192 (+4), +6, +8, 8 (+10), the speed -2048 (+12), the
    /// step 4096 / (4096 / 192) = 195 (+16), +20, the start in map units (+24..+28) and the end (+32..+36).
    /// </summary>
    public short PointJumpActor, PointJump2, PointJumpFrames, PointJump6, PointJump8, PointJump10;
    public int PointJumpSpeed, PointJumpStep, PointJump20;
    public short PointJumpFromX, PointJumpFromY, PointJumpFromZ, PointJumpToX, PointJumpToY, PointJumpToZ;

    /// <summary>
    /// The slot 59 jump(task, actor, x, y, z), 15 sites: stops the task when it runs; otherwise, when a record is free,
    /// starts it and fills the globals (the routine also takes the square root of the horizontal distance and then
    /// discards it). The actor's flags +0x50 get bit 0x200 when they have bit 0x4000.
    /// </summary>
    public void StartPointJump(FieldWorld world, int task, int actor, int x, int y, int z)
    {
        var body = world.Actor(actor);
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        PointJumpActor = (short)actor; PointJump6 = 0; PointJump8 = 0; PointJump20 = 0; PointJump2 = 0;
        PointJump10 = 8; PointJumpFrames = 192; PointJumpSpeed = -2048; PointJumpStep = 4096 / (4096 / 192);
        PointJumpFromX = (short)(body.Position.X / 256); PointJumpFromY = (short)(body.Position.Y / 256); PointJumpFromZ = (short)(body.Position.Z / 256);
        PointJumpToX = (short)x; PointJumpToY = (short)y; PointJumpToZ = (short)z;
        if ((body.Flags50 & 0x4000) != 0) body.Flags50 |= 0x200;
    }

    // ---- slot 2 and ten more: hops in place (C 0x99b7a770e504c429) ---------------------------------------------------

    // The hop entries (Hops, Hop) are owned by FieldOverlay.ActorTasks.cs; the layout is the same 16-byte entry
    // (+0 actor, +4 running, +5 count, +6 step, +8 angle, +10 amplitude, +12 base y).

    /// <summary>The number of hops this launcher has started since the task last started (a global halfword).</summary>
    public short HopCount;

    /// <summary>
    /// actor_hop_counted(task, actor, height, count, frames), 47 reached sites in 11 slots: the counted variant of
    /// <see cref="StartHop"/>. With no hop started yet it starts the task in the first free record (none: no start) and
    /// frees the five entries. Then, while fewer than five are started, entry <see cref="HopCount"/> takes the actor, the
    /// count, the step 2048 / frames, angle 0, amplitude -(height × 256) truncated to 16 bits and the actor's y; the
    /// counter grows and the actor's flags +0x50 get bit 0x200. Frames 0 divides by zero in retail and is rejected.
    /// </summary>
    public void StartCountedHop(FieldWorld world, int task, int actor, int height, int count, int frames)
    {
        if ((short)frames == 0) throw new InvalidOperationException("actor_hop with 0 frames divides by zero");
        if (HopCount == 0 && StartTask(task) >= 0)
            foreach (var hop in Hops) hop.Active = false;
        if (HopCount >= Hops.Length) return;
        var body = world.Actor((short)actor);
        var entry = Hops[HopCount];
        entry.Active = true; entry.Actor = (short)actor; entry.Count = (byte)count; entry.Angle = 0;
        entry.Amplitude = (short)-((short)height << 8);
        entry.BaseY = body.Position.Y;
        entry.Step = (short)(2048 / (short)frames);
        HopCount++;
        body.Flags50 |= 0x200;
    }

    // ---- slot 10 and thirteen more: actor moves (C 0xa700b4aa82008a1e) ------------------------------------------------

    /// <summary>One of the four 40-byte move entries: the actor id, a counter, the speed, the start and the end in map units.</summary>
    public sealed class ActorMove
    {
        public short Active, Actor, Counter, Speed;
        public int FromX, FromY, FromZ, ToX, ToY, ToZ;
    }

    public readonly ActorMove[] Moves = [new(), new(), new(), new()];

    /// <summary>
    /// actor_move(task, actor, x, y, z, speed, absolute), 33 reached sites in 14 slots. Starts the task unless it runs
    /// (clearing the four entries; none free: no start). A negative actor stops the entry that moves its absolute
    /// value. Otherwise, unless an entry already moves the actor, the first free entry takes it: counter 0, the speed,
    /// the start at the actor's position in map units (rounded toward zero) and the end at (x, y, z), or at the start
    /// plus (x, y, z) when <paramref name="absolute"/> is 0. All four busy: nothing.
    /// </summary>
    public void StartMove(FieldWorld world, int task, int actor, int x, int y, int z, int speed, int absolute)
    {
        var body = world.Actor(actor);
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var move in Moves) move.Active = 0;
        if (actor < 0)
        {
            foreach (var move in Moves)
                if (move.Active != 0 && move.Actor == -actor) { move.Active = 0; return; }
            return;
        }
        foreach (var move in Moves)
            if (move.Active != 0 && move.Actor == actor) return;
        var free = Array.Find(Moves, move => move.Active == 0);
        if (free is null) return;
        free.Active = 1; free.Actor = (short)actor; free.Counter = 0; free.Speed = (short)speed;
        free.FromX = body.Position.X / 256; free.FromY = body.Position.Y / 256; free.FromZ = body.Position.Z / 256;
        if (absolute != 0) { free.ToX = x; free.ToY = y; free.ToZ = z; }
        else { free.ToX = free.FromX + x; free.ToY = free.FromY + y; free.ToZ = free.FromZ + z; }
    }

    // ---- actor fade (0xaeb3f82217c854db, handler 0xcb665ad2c3f70dec) ---------------------------------------------------

    /// <summary>One of the ten fade entries (8 bytes): active flag, actor id and level (0..4096).</summary>
    public sealed class FadeEntry
    {
        public short Active, Actor, Level;
    }

    public const int FadeCount = 10;
    public readonly FadeEntry[] Fades = [new(), new(), new(), new(), new(), new(), new(), new(), new(), new()];

    /// <summary>
    /// actor_fade(task, actor), 61 sites in slots 30, 56 and 84: starts the task unless it runs (clearing every entry's
    /// active flag when a record was free), then puts the actor in the first inactive entry at level 0 (none: no fade).
    /// Script context: slot 30 fades its actors 56..80 one after another with task 10, slot 84 actors 14 and 15.
    /// </summary>
    public void FadeActor(int task, int actor)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in Fades) entry.Active = 0;
        var free = Array.Find(Fades, entry => entry.Active == 0);
        if (free is null) return;
        free.Active = 1; free.Actor = (short)actor; free.Level = 0;
    }

    /// <summary>
    /// The fade handler (slots 30 and 84). For each active entry: the level rises by 256 (clamped to 0..4096); at 4096
    /// the entry ends and the actor's <see cref="FieldActor.Word1E"/> is cleared. Then, every frame, the actor's
    /// <see cref="FieldActor.ShadeCode"/> becomes 0x21 and its shade colour (4096 - level) / 32 on each channel, and the
    /// companion actor's (<see cref="FieldActor.CompanionId"/>) model colour (<see cref="FieldActor.ModelRed"/>…) the
    /// same: both fade from 128 to 0 over 16 frames. When no entry was still active, var[0] = 0 and the task ends.
    /// </summary>
    [FieldTaskHandler("actor.fade_list", 0xcb665ad2c3f70decul)]
    internal bool FadeHandler(FieldWorld world, int record)
    {
        int running = 0;
        foreach (var entry in Fades)
        {
            if (entry.Active == 0) continue;
            var actor = world.Actor(entry.Actor);
            entry.Level = (short)Math.Clamp((int)(short)(entry.Level + 256), 0, 4096);
            if (entry.Level == 4096) { entry.Active = 0; actor.Word1E = 0; }
            else running++;
            byte shade = (byte)((4096 - entry.Level) >> 5);
            actor.ShadeCode = 0x21;
            actor.ShadeRed = actor.ShadeGreen = actor.ShadeBlue = shade;
            var companion = world.Actor(actor.CompanionId);
            companion.ModelRed = companion.ModelGreen = companion.ModelBlue = shade;
        }
        if (running > 0) return true;
        world.Variables[0] = 0;
        return false;
    }

    // ---- slot 59's turn (handler 0xabadd15ca8ba7438 of task_start_value) -----------------------------------------------

    /// <summary>
    /// Slot 59's task 2, started by task_start_value(2, actor) for actors 179, 180 and 181: each frame the actor's
    /// <see cref="FieldActor.RotationZ"/> grows by 32 (only for those three ids; another id only counts), and after 16
    /// frames (512 in all, an eighth of a turn) the task ends with var[0] = 0.
    /// </summary>
    [FieldTaskHandler("actor.turn_eighth", 0xabadd15ca8ba7438ul)]
    internal bool TurnEighthHandler(FieldWorld world, int record)
    {
        int index = IdIndex(Tasks[record]);
        int id = TaskValue[index];
        var actor = world.Actor(id);
        if (id is 179 or 180 or 181) actor.RotationZ = (short)(actor.RotationZ + 32);
        if (++TaskCount2[index] != 16) return true;
        world.Variables[0] = 0;
        return false;
    }

    // ---- leader mark ---------------------------------------------------------------------------------------------------

    /// <summary>
    /// A saved leader point in whole units (three overlay halfwords): leader_save_position (0xfa6c38f9517d5fc4,
    /// <see cref="SaveLeaderPosition"/>) stores the leader's position rounded toward zero, and leader_restore_mark
    /// (0xedcec58e105a631d) puts the leader back there. Both routines address the same halfwords in each of the eight
    /// slots that link both.
    /// </summary>
    public short LeaderMarkX, LeaderMarkY, LeaderMarkZ;

    /// <summary>leader_save_position(), 11 reached sites in 10 slots: <see cref="LeaderMarkX"/>… = the leader's position in map units, rounded toward zero.</summary>
    public void SaveLeaderPosition(FieldWorld world)
    {
        var p = world.Leader.Position;
        LeaderMarkX = (short)(p.X / 256); LeaderMarkY = (short)(p.Y / 256); LeaderMarkZ = (short)(p.Z / 256);
    }

    // ---- actor turn (slot 26, slot 118) --------------------------------------------------------------------------------

    /// <summary>The actor id the turn task turns (an overlay halfword).</summary>
    public short TurnActor;

    /// <summary>
    /// actor_turn_start(task, actor, direction): <see cref="StartSeeded"/>(task, direction, 0) and stores the
    /// actor for <see cref="TurnHandler"/>, whether or not a record was free. 28 sites in slots 26 and 118, every one
    /// with direction 1.
    /// </summary>
    public void StartTurn(int task, int actor, int direction)
    {
        StartSeeded(task, (short)direction, 0);
        TurnActor = (short)actor;
    }

    /// <summary>
    /// The turn handler: while the record's count (+0x06) is below 9, the actor's
    /// <see cref="FieldActor.RotationY"/> moves by 128 (direction 0 in +0x04) or -128 (direction 1) and the count grows; at 9 the
    /// task ends and the actor's <see cref="FieldActor.Word1E"/> is cleared. So a turn is 9 frames of an eighth of a
    /// turn's 128/4096 steps, 1,152 in all. Another direction reads stale stack in retail and is rejected.
    /// </summary>
    [FieldTaskHandler("actor.turn_steps", 0xc7995b7520a3d61cul)]
    internal bool TurnHandler(FieldWorld world, int record)
    {
        var actor = world.Actor(TurnActor);
        if (RecordWords[record, 3] >= 9) { actor.Word1E = 0; Tasks[record] = 0; return false; }
        int step = RecordWords[record, 2] switch
        {
            0 => 1,
            1 => -1,
            var other => throw new InvalidOperationException($"the turn task's direction {other} is not 0 or 1"),
        };
        actor.RotationY = (short)(actor.RotationY + step * 128);
        RecordWords[record, 3]++;
        return true;
    }

    // ---- actor position stack ------------------------------------------------------------------------------------------

    /// <summary>The six-entry actor position stack, in whole field units; <see cref="PositionCount"/> entries are used.</summary>
    public readonly (short X, short Y, short Z)[] Positions = new (short, short, short)[PositionCapacity];
    public int PositionCount;

    /// <summary>
    /// The stack's room: in the slots read (7 and 49) the array is 0x30 bytes, 8 per entry, before the next overlay
    /// global. Retail does not check it; a push past it or a pop from empty would overwrite or read other globals, and
    /// faults here.
    /// </summary>
    public const int PositionCapacity = 6;

    /// <summary>
    /// actor_push_position(actor): pushes the actor's position divided by 256 (rounded toward zero) as three halfwords.
    /// </summary>
    public void PushPosition(FieldActor actor)
    {
        if (PositionCount >= PositionCapacity) throw new InvalidOperationException($"the actor position stack is full ({PositionCapacity})");
        Positions[PositionCount++] = ((short)(actor.Position.X / 256), (short)(actor.Position.Y / 256), (short)(actor.Position.Z / 256));
    }

    /// <summary>
    /// actor_pop_position(actor), the push's counterpart (fingerprint 0xf6e88b314388d021):
    /// pops the top entry into the actor's position, each value shifted left by 8.
    /// </summary>
    public void PopPosition(FieldActor actor)
    {
        if (PositionCount <= 0) throw new InvalidOperationException("the actor position stack is empty");
        var (x, y, z) = Positions[--PositionCount];
        actor.Position.Set(x << 8, y << 8, z << 8);
    }

    // ---- jumps ---------------------------------------------------------------------------------------------------------

    /// <summary>actor_arc_clear(): frees all four <see cref="Jumps"/> (their actor to 0); the task and the actors' marks stay.</summary>
    public void ClearJumps()
    {
        foreach (var jump in Jumps) jump.Actor = 0;
    }

    // ---- actor sequences (the launcher of the handler with fingerprint 0xbdf6350e425fd797) ------------------------------

    /// <summary>
    /// One of three channels of an <see cref="ActorSequence"/>: three words the launcher sets to the same script value
    /// and a byte it clears. The words are read as a sequence's start, cursor and loop mark, and the byte as its counter,
    /// by analogy with <see cref="ShakeChannel"/>, whose launcher fills its channels the same way; the handler that
    /// reads them is bound elsewhere.
    /// </summary>
    public sealed class SequenceChannel
    {
        public int Start, Cursor, Mark;
        public byte Counter;
    }

    /// <summary>One of four 40-byte entries: the actor (byte +0x27; 0 is free) and its three channels.</summary>
    public sealed class ActorSequence
    {
        public byte Actor;
        public readonly SequenceChannel[] Channels = [new(), new(), new()];
    }

    public readonly ActorSequence[] Sequences = [new(), new(), new(), new()];

    /// <summary>Diagnostic: how many times the actor sequence handler has run (a stall dump reads it).</summary>
    public static int ActorSequenceHandlerCalls;

    /// <summary>Diagnostic: the last actor sequence channel state (a stall dump reads it).</summary>
    public static string? ActorSequenceLast;

    /// <summary>Diagnostic: the last few 125 (repeat) hits of the actor sequence (a stall dump reads it).</summary>
    public static readonly List<string> ActorSequenceRepeat125 = [];

    /// <summary>
    /// actor_sequence(task, actor, a, b, c), 56 sites in 11 slots: starts the task unless it runs (freeing all four
    /// entries when it starts); then the entry of <paramref name="actor"/>, or else the first free entry (taking the
    /// actor; none free: nothing), gets each of a, b and c that is not -1 in its channel, with the counter cleared.
    /// The values are script addresses (expression 0x15) or 0, kept raw. The actor is compared as a byte against the
    /// whole argument, so an id above 255 never finds its entry.
    /// </summary>
    public void StartActorSequence(int task, int actor, int a, int b, int c)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in Sequences) entry.Actor = 0;
        var target = Array.Find(Sequences, entry => entry.Actor == actor);
        if (target is null)
        {
            target = Array.Find(Sequences, entry => entry.Actor == 0);
            if (target is null) return;
            target.Actor = (byte)actor;
        }
        Set(target.Channels[0], a); Set(target.Channels[1], b); Set(target.Channels[2], c);

        static void Set(SequenceChannel channel, int value)
        {
            if (value == -1) return;
            channel.Start = channel.Cursor = channel.Mark = value;
            channel.Counter = 0;
        }
    }

    // ---- actor.turn ---------------------------------------------------------------------------------------------------

    /// <summary>A turn's record words (<see cref="RecordWords"/>): the actor (+4), the axis (+6), the step per frame (+8), the frames (+10) and frames done (+12).</summary>
    public const int TurnActorWord = 2, TurnAxisWord = 3, TurnStepWord = 4, TurnFramesWord = 5, TurnDoneWord = 6;

    /// <summary>
    /// actor_turn(task, actor, axis, angle, frames), 33 reached sites in 10 slots: starts the task in the first free
    /// record (it never looks for a running one) and stores the turn of the actor's model rotation on
    /// <paramref name="axis"/> (0 x, 1 y, 2 z, the low byte) toward <paramref name="angle"/>: of the two differences
    /// <c>angle - r</c> and <c>angle - 4095 - r</c> (16 bits each), the one smaller in size, divided by the frames.
    /// Another axis stores no step. The retail routine writes past the records when none is free; here nothing starts.
    /// </summary>
    public void TurnActorModel(FieldWorld world, int task, int actor, int axis, int angle, int frames)
    {
        var body = world.Actor((short)actor);
        int record = StartTask(task);
        if (record < 0) return;
        short kind = (short)(axis & 0xFF), step = 0;
        if (kind is 0 or 1 or 2)
        {
            if ((short)frames == 0) throw new InvalidOperationException("actor_turn with 0 frames divides by zero");
            int current = (ushort)(kind == 0 ? body.RotationX : kind == 1 ? body.RotationY : body.RotationZ);
            short direct = (short)(angle - current), other = (short)(angle - 4095 - current);
            step = (short)((Math.Abs((int)direct) < Math.Abs((int)other) ? direct : other) / (short)frames);
        }
        RecordWords[record, TurnActorWord] = (short)actor; RecordWords[record, TurnAxisWord] = kind; RecordWords[record, TurnStepWord] = step;
        RecordWords[record, TurnFramesWord] = (short)frames; RecordWords[record, TurnDoneWord] = 0;
    }

    // ---- actor.lever_turn (slot 29) -----------------------------------------------------------------------------------

    /// <summary>The lever turn's globals: the actor (16 bits) and the frames done.</summary>
    public short LeverActor, LeverDone;

    /// <summary>
    /// actor_lever_turn(task, actor), 10 reached sites in slot 29 (actors 130..133): starts the task in the first free
    /// record (it never looks for a running one) and, when one is free, stores the actor and clears the count.
    /// </summary>
    public void TurnLever(int task, int actor)
    {
        if (StartTask(task) < 0) return;
        LeverActor = (short)actor; LeverDone = 0;
    }

    /// <summary>
    /// The actor_lever_turn handler: the actor's model z rotation turns by 64 a frame, down when story flag
    /// <c>143 + (actor - 130)</c> is set and up otherwise; the task ends after 8 frames (an eighth of a turn). The
    /// routine picks the flag through a table of ten (actors 130..139); another actor reads an unset register in
    /// retail and is rejected here.
    /// </summary>
    [FieldTaskHandler("actor.lever_turn", 0x814902edbd54c381ul)]
    internal bool LeverTurnHandler(FieldWorld world, int record)
    {
        var body = world.Actor(LeverActor);
        int index = LeverActor - 130;
        if (index is < 0 or > 9) throw new InvalidOperationException($"actor_lever_turn has no flag for actor {LeverActor}");
        body.RotationZ = (short)(body.RotationZ + (world.Flags[143 + index] != 0 ? -64 : 64));
        LeverDone++;
        return LeverDone != 8;
    }

    // ---- actor.pair_swing (slot 19) -----------------------------------------------------------------------------------

    /// <summary>The pair swing's globals: the two actors, the frames done and the direction.</summary>
    public short SwingFirst, SwingSecond, SwingDone, SwingDirection;

    /// <summary>
    /// actor_pair_swing(task, first, second, direction), 8 reached sites in slot 19 (pairs such as 93 and 94): a running
    /// task is stopped; otherwise the task starts in the first free record and the globals are stored (even with no
    /// record free).
    /// </summary>
    public void SwingPair(int task, int first, int second, int direction)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        SwingFirst = (short)first; SwingSecond = (short)second; SwingDone = 0; SwingDirection = (short)direction;
    }

    /// <summary>
    /// The actor_pair_swing handler: for 9 frames the two actors' model y rotations turn 128 a frame in opposite ways
    /// (a non-zero direction turns the first down and the second up); on the tenth the task ends and both actors'
    /// <see cref="FieldActor.Word1E"/> is cleared.
    /// </summary>
    [FieldTaskHandler("actor.pair_swing", 0x0b845680a4d300b5ul)]
    internal bool PairSwingHandler(FieldWorld world, int record)
    {
        var first = world.Actor(SwingFirst);
        var second = world.Actor(SwingSecond);
        if (SwingDone >= 9)
        {
            first.Word1E = 0;
            second.Word1E = 0;
            return false;
        }
        int turn = SwingDirection != 0 ? -128 : 128;
        first.RotationY = (short)(first.RotationY + turn);
        second.RotationY = (short)(second.RotationY - turn);
        SwingDone++;
        return true;
    }

    // ---- actor.body_fade (slot 53) ------------------------------------------------------------------------------------

    /// <summary>A body fade's record words (<see cref="RecordWords"/>): the actor (+4), the position (+6, 0..4096) and the mode (+8, 0 out, other in).</summary>
    private const int BodyFadeActor = 2, BodyFadePosition = 3, BodyFadeMode = 4;

    /// <summary>
    /// actor_body_fade(task, actor, mode), 8 reached sites in slot 53: starts the task in the first free record and
    /// stores the fade there (with none free retail writes near address 0; here nothing starts).
    /// </summary>
    public void FadeBody(int task, int actor, int mode)
    {
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, BodyFadeActor] = (short)actor; RecordWords[record, BodyFadePosition] = 0; RecordWords[record, BodyFadeMode] = (short)mode;
    }

    /// <summary>
    /// The actor_body_fade handler. On its first frame it sets <see cref="FieldWorld.ServiceByte7C"/> to 31. Each frame the
    /// position grows by 91; at 4096 or past it the task ends at 4096, and the actor's <see cref="FieldActor.ShadeCode"/>
    /// is cleared (mode other than 0) or its <see cref="FieldActor.Word1E"/> (mode 0). Then the body colour's three
    /// channels become <c>p * 255 / 4096</c> (fading in) or <c>(4096 - p) * 255 / 4096</c> (mode 0, fading out) and
    /// the code gains 0x21.
    /// </summary>
    [FieldTaskHandler("actor.body_fade", 0xe7d9c6eae5e90533ul)]
    internal bool BodyFadeHandler(FieldWorld world, int record)
    {
        bool running = true;
        if (RecordWords[record, BodyFadePosition] == 0) world.ServiceByte7C = 31;
        var body = world.Actor(RecordWords[record, BodyFadeActor]);
        RecordWords[record, BodyFadePosition] = (short)(RecordWords[record, BodyFadePosition] + 91);
        if (RecordWords[record, BodyFadePosition] >= 4096)
        {
            running = false;
            RecordWords[record, BodyFadePosition] = 4096;
            if (RecordWords[record, BodyFadeMode] != 0) body.ShadeCode = 0;
            else body.Word1E = 0;
        }
        int p = RecordWords[record, BodyFadePosition];
        byte level = (byte)((RecordWords[record, BodyFadeMode] != 0 ? p : 4096 - p) * 255 / 4096);
        body.ShadeRed = level; body.ShadeGreen = level; body.ShadeBlue = level;
        body.ShadeCode |= 0x21;
        return running;
    }

    // ---- actor.sprite -------------------------------------------------------------------------------------------------

    /// <summary>One of the three 16-byte sprite entries: in use (+0), the actor id (+4), the drawing layer (+8) and the sprite chain (+12, decoded).</summary>
    public sealed class SpriteMarker
    {
        public bool Used;
        public int Actor, Layer;
        public SpritePart[] Parts = [];
    }

    public readonly SpriteMarker[] SpriteMarkers = [new(), new(), new()];

    private const int MaximumSpriteParts = 256;

    /// <summary>
    /// actor_sprite(task, actor, layer, sprites), 16 reached sites in 5 slots: starts the task unless it runs (freeing
    /// the three entries when it starts). A negative <paramref name="actor"/> frees the entry of actor -actor. Otherwise,
    /// unless an entry already holds the actor, the first free entry takes it with the layer and the chain of 28-byte
    /// sprite descriptors at <paramref name="sprites"/> (a script address, expression 0x15, in <paramref name="slot"/>;
    /// each descriptor links the next by its absolute address, 0 ending the chain). None free: nothing.
    /// </summary>
    public void AttachSprite(EventSlot slot, int task, int actor, int layer, int sprites)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in SpriteMarkers) entry.Used = false;
        if (actor < 0)
        {
            var held = Array.Find(SpriteMarkers, entry => entry.Used && entry.Actor == -actor);
            if (held is not null) held.Used = false;
            return;
        }
        if (Array.Exists(SpriteMarkers, entry => entry.Used && entry.Actor == actor)) return;
        var free = Array.Find(SpriteMarkers, entry => !entry.Used);
        if (free is null) return;
        free.Used = true; free.Actor = actor; free.Layer = layer;
        free.Parts = SpriteChain(slot, EventSlot.OffsetOf((ushort)sprites));
    }

    private static SpritePart[] SpriteChain(EventSlot slot, int offset)
    {
        var parts = new List<SpritePart>();
        var image = slot.Image.Span;
        while (true)
        {
            if (offset < EventSlot.ScriptStart || offset + 28 > slot.ValidLength)
                throw new InvalidOperationException($"a sprite descriptor at +0x{offset:X5} lies outside slot {slot.Index}'s valid image");
            if (parts.Count == MaximumSpriteParts) throw new InvalidOperationException($"the sprite chain in slot {slot.Index} does not end");
            var d = image[offset..];
            var h = new short[8];
            for (int i = 0; i < h.Length; i++) h[i] = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(d[(4 + 2 * i)..]);
            parts.Add(new SpritePart(h[0], h[1], h[2], h[3], h[4], h[5], h[6], h[7], d[20], d[22], d[24], d[26]));
            uint next = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(d);
            if (next == 0) return parts.ToArray();
            offset = (int)(next - EventSlot.Base);
        }
    }

    /// <summary>
    /// The actor_sprite handler: every frame each entry in use draws its chain at its actor (a
    /// <see cref="TaskActorSprite"/> anchored at the actor's position in script units, the routine's position / 256
    /// rounded toward zero, tinted by the actor's <see cref="FieldActor.ModelRed"/>, green and blue). The routine
    /// projects the anchor through the camera's rotation and translation (the camera block from +0x64) with the GTE;
    /// the field scene does that projection. On the first frame with no entry in use the task ends.
    /// </summary>
    [FieldTaskHandler("actor.sprite", 0x608a0446efdf7c31ul)]
    internal bool SpriteHandler(FieldWorld world, int record)
    {
        int drawn = 0;
        foreach (var entry in SpriteMarkers)
        {
            if (!entry.Used) continue;
            var body = world.Actor(entry.Actor);
            Draws.Add(new TaskActorSprite(body.Position.X / 256, body.Position.Y / 256, body.Position.Z / 256, entry.Layer,
                new ScreenColor(body.ModelRed, body.ModelGreen, body.ModelBlue), entry.Parts));
            drawn++;
        }
        return drawn > 0;
    }

    // ---- actor.save_box_sizes (slot 29) -------------------------------------------------------------------------------

    /// <summary>The box sizes of actors 54 and 55 (entry +0x27..+0x29) that box_size_save keeps in overlay globals for its handler.</summary>
    public (byte X, byte Y, byte Z) SavedBoxSize54, SavedBoxSize55;

    /// <summary>
    /// box_size_save(task), 10 reached sites in slot 29: toggles the task; starting copies the box sizes
    /// (<see cref="FieldActor.BoxSizeX"/>…) of actors 54 and 55 into <see cref="SavedBoxSize54"/> and
    /// <see cref="SavedBoxSize55"/>, which the slot's handler reads.
    /// </summary>
    public void SaveBoxSizes(FieldWorld world, int task)
    {
        if (ToggleTask(task) < 0) return;
        var first = world.Actor(54);
        SavedBoxSize54 = (first.BoxSizeX, first.BoxSizeY, first.BoxSizeZ);
        var second = world.Actor(55);
        SavedBoxSize55 = (second.BoxSizeX, second.BoxSizeY, second.BoxSizeZ);
    }

    // ---- actor.ring_task (C0016) ---------------------------------------------------------------------------------------

    /// <summary>
    /// The parameter block of the actor ring effect (overlay globals): the actor it circles, two spin angles (+0x04),
    /// two 32-bit phases whose high halves are angles (+0x08, +0x10), two heights (+0x0C, +0x14), a scale per axis
    /// (+0x18..+0x20, 4096 = 1.0), a radius (+0x28) and a halfword at +0x2E. Its handler (fingerprint 0x42b5bc002ce1d3e4)
    /// draws twelve points on a ring around the actor every frame: it adds 32 to each spin, takes 128 from each phase's
    /// angle and places the points from the sine and cosine of the spins times the radius.
    /// </summary>
    public sealed class ActorRing
    {
        public int Actor;
        public readonly short[] Spin = new short[2], Height = new short[2];
        public readonly int[] Phase = new int[2];
        public int ScaleX, ScaleY, ScaleZ, Radius;
        public short Word2E;
        /// <summary>+0x2C: the curtain's wave angle, which the handler (<see cref="RingHandler"/>) lowers by 110 a frame; the launcher leaves it.</summary>
        public short Word2C;
    }

    public readonly ActorRing Ring = new();

    /// <summary>
    /// actor_effect_task(task, actor) (C0016, 213 sites): stops the task when it runs. Otherwise, when a record is free
    /// and the actor is in the table (<see cref="FieldWorld.ActorIndex"/> not 0), starts it and resets
    /// <see cref="Ring"/>: spins 0 and 2048, phases 0 and 2048 &lt;&lt; 16, heights 0, scale 4096 on every axis,
    /// radius 0 and +0x2E = 20. A free record with no such actor stays free.
    /// </summary>
    public void StartRing(FieldWorld world, int task, int actor)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = FindTask(0);
        if (record < 0 || world.ActorIndex(actor) == 0) return;
        Tasks[record] = (short)task;
        Ring.Actor = actor;
        Ring.ScaleX = Ring.ScaleY = Ring.ScaleZ = 4096;
        Ring.Radius = 0;
        Ring.Word2E = 20;
        for (int i = 0; i < 2; i++) { Ring.Phase[i] = i << 27; Ring.Height[i] = 0; Ring.Spin[i] = (short)(i << 11); }
    }

    // ---- slot 114: actor walk pool (C0074) -----------------------------------------------------------------------------

    /// <summary>
    /// One of the six 40-byte walk entries of C0074 (overlay globals): active (+0x00), actor (+0x02), a halfword cleared
    /// on start (+0x04), a speed-like value (+0x06), the start point (+0x08..+0x10) and the end point (+0x18..+0x20), in
    /// map units (field units / 256). Read by the task's handler (fingerprint 0xa8f863b6b48e97ad).
    /// </summary>
    public sealed class Walk
    {
        public short Active, Actor, Word4, Speed;
        public int FromX, FromY, FromZ, ToX, ToY, ToZ;
    }

    public readonly Walk[] Walks = [new(), new(), new(), new(), new(), new()];

    /// <summary>
    /// C0074(task, actor, x, y, z, speed, absolute) (slot 114, 29 sites): starts the task unless it runs, clearing the six
    /// entries. A negative actor stops the active entry of actor -actor. Otherwise, unless the actor already has an
    /// active entry, the first inactive entry starts from the actor's position (map units, rounded towards zero) to
    /// (x, y, z) when <paramref name="absolute"/> is non-zero, else to the start plus (x, y, z). The actor is found with
    /// the actor lookup (index 0 when absent); none free: nothing.
    /// </summary>
    public void StartWalk(FieldWorld world, int task, int actor, int x, int y, int z, int speed, int absolute)
    {
        var body = world.Actor(actor);
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in Walks) entry.Active = 0;
        if (actor < 0)
        {
            var stopping = Array.Find(Walks, entry => entry.Active != 0 && entry.Actor == -actor);
            if (stopping is not null) stopping.Active = 0;
            return;
        }
        if (Array.Exists(Walks, entry => entry.Active != 0 && entry.Actor == actor)) return;
        var walk = Array.Find(Walks, entry => entry.Active == 0);
        if (walk is null) return;
        walk.Active = 1; walk.Actor = (short)actor; walk.Word4 = 0; walk.Speed = (short)speed;
        walk.FromX = body.Position.X / 256; walk.FromY = body.Position.Y / 256; walk.FromZ = body.Position.Z / 256;
        if (absolute != 0) { walk.ToX = x; walk.ToY = y; walk.ToZ = z; }
        else { walk.ToX = walk.FromX + x; walk.ToY = walk.FromY + y; walk.ToZ = walk.FromZ + z; }
    }

    // ---- slot 21: actor turn (C0098) -----------------------------------------------------------------------------------

    /// <summary>
    /// The parameters of C0098's task (overlay globals): the actor (+0x00), a halfword cleared on start (+0x02), a step
    /// (+0x04), the actor's rotation when it started (+0x08..+0x0C) and the rotation to reach (+0x10..+0x14).
    /// </summary>
    public short Slot21TurnActor, Slot21TurnWord2, Slot21TurnStep, Slot21TurnFromX, Slot21TurnFromY, Slot21TurnFromZ, Slot21TurnToX, Slot21TurnToY, Slot21TurnToZ;

    /// <summary>
    /// C0098(task, actor, x, y, z, step) (slot 21, 21 sites, for example (5, 27, 0, 2048, 0, 128)): stops the task when
    /// it runs. Otherwise, when a record is free, starts it and stores the actor, the looked-up actor's current rotation
    /// (<see cref="FieldActor.RotationX"/>…) and the rotation (x, y, z) and step given.
    /// </summary>
    public void StartSlot21Turn(FieldWorld world, int task, int actor, int x, int y, int z, int step)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        var body = world.Actor(actor);
        Slot21TurnActor = (short)actor; Slot21TurnWord2 = 0; Slot21TurnStep = (short)step;
        Slot21TurnFromX = body.RotationX; Slot21TurnFromY = body.RotationY; Slot21TurnFromZ = body.RotationZ;
        Slot21TurnToX = (short)x; Slot21TurnToY = (short)y; Slot21TurnToZ = (short)z;
    }

    // ---- slot 16: actor markers (C0158) --------------------------------------------------------------------------------

    /// <summary>One of the three 16-byte markers of C0158: active, actor and an offset in map units.</summary>
    public sealed class Marker
    {
        public int Active, Actor;
        public short X, Y, Z;
    }

    public readonly Marker[] Markers = [new(), new(), new()];

    /// <summary>
    /// C0158(task, actor, x, y, z) (slot 16, 10 sites, for example (25, 1, 0, -16, 0)): starts the task unless it runs,
    /// clearing its record's +0x0A and the three markers. A negative actor clears the active marker of actor -actor.
    /// Otherwise, unless the actor already has an active marker, the first inactive one takes the actor and offset; none
    /// free: nothing.
    /// </summary>
    public void StartMarker(int task, int actor, int x, int y, int z)
    {
        if (FindTask(task) < 0 && StartTask(task) is var record and >= 0)
        {
            RecordWords[record, 5] = 0;
            foreach (var entry in Markers) entry.Active = 0;
        }
        if (actor < 0)
        {
            var stopping = Array.Find(Markers, entry => entry.Active != 0 && entry.Actor == -actor);
            if (stopping is not null) stopping.Active = 0;
            return;
        }
        if (Array.Exists(Markers, entry => entry.Active != 0 && entry.Actor == actor)) return;
        var marker = Array.Find(Markers, entry => entry.Active == 0);
        if (marker is null) return;
        marker.Active = 1; marker.Actor = actor; marker.X = (short)x; marker.Y = (short)y; marker.Z = (short)z;
    }

    // ---- slot 21: actor object (C0164) ---------------------------------------------------------------------------------

    /// <summary>
    /// The parameters of C0164's task: the actor, its position when it started (map units, +0x28..+0x2C), a halfword
    /// cleared (+0x2E), three colour bytes set to 128 (+0x21..+0x23), and the resource the object at +0x04 is initialised
    /// from (service-table entry 0x50 with 505, 4, 0, 0, 0: <see cref="ObjectResource"/>, <see cref="ObjectVariant"/>).
    /// </summary>
    public int ObjectActor;
    public short ObjectX, ObjectY, ObjectZ, ObjectWord2E;
    public byte ObjectRed, ObjectGreen, ObjectBlue;
    public int ObjectResource, ObjectVariant;

    /// <summary>
    /// C0164(task, actor) (slot 21, 10 sites): stops the task when it runs. Otherwise, when a record is free, starts it,
    /// stores the actor and its position (rounded towards zero), sets the colour to 128, 128, 128 and initialises the
    /// task's object from resource 505, variant 4.
    /// </summary>
    public void StartActorObject(FieldWorld world, int task, int actor)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        var body = world.Actor(actor);
        ObjectActor = actor;
        ObjectX = (short)(body.Position.X / 256); ObjectY = (short)(body.Position.Y / 256); ObjectZ = (short)(body.Position.Z / 256);
        ObjectWord2E = 0;
        ObjectRed = ObjectGreen = ObjectBlue = 128;
        ObjectResource = 505; ObjectVariant = 4;
    }

    /// <summary>
    /// The handler of actor_sequence (fingerprint 0xbdf6350e425fd797, 13 slots), over
    /// <see cref="Sequences"/>. For each entry in order: an entry with an actor runs its three channels, which move the
    /// actor's x, y and z. A channel with a start reads bytes of the slot's data from its cursor until one is a value
    /// (any byte but 124..127), which is added to the axis shifted left by 8 (map units); 124 sets cursor and mark to the
    /// start; 125 n repeats from the mark until the counter equals n, then clears the counter, steps over both bytes and
    /// marks the next; 126 ends the channel (start 0) and sets var[0] to 0; 127 goes back to the start and counts. An
    /// entry whose three channels have ended is freed. Whenever no entry with an actor has been seen yet in the walk, the
    /// task ends and var[0] becomes 0 (so a free first entry ends the task even when a later one still runs, as in
    /// retail). Established from the handler's code (the user's allowed last resort); the control bytes are those of the
    /// pattern shake (<see cref="ShakePatternHandler"/>). A sequence that never reaches a value faults after 65,536
    /// control bytes.
    /// </summary>
    [FieldTaskHandler("actor.sequence", 0xbdf6350e425fd797ul)]
    internal bool ActorSequenceHandler(FieldWorld world, int record)
    {
        ActorSequenceHandlerCalls++;
        var slot = RunningSlot ?? throw new InvalidOperationException("the actor sequence handler runs outside RunTasks");
        var bytes = slot.Image.Span[..slot.ValidLength];
        int active = 0;
        foreach (var entry in Sequences)
        {
            if (entry.Actor != 0)
            {
                active++;
                var position = world.Actor(entry.Actor).Position;
                sbyte? dx0 = Step(entry.Channels[0], bytes);
                ActorSequenceLast = $"actor {entry.Actor} ch0 s{entry.Channels[0].Start}/c{entry.Channels[0].Cursor}/m{entry.Channels[0].Mark}/n{entry.Channels[0].Counter} dx {dx0}";
                if (dx0 is { } dx) position.X += dx << 8;
                if (Step(entry.Channels[1], bytes) is { } dy) position.Y += dy << 8;
                if (Step(entry.Channels[2], bytes) is { } dz) position.Z += dz << 8;
                if (Array.TrueForAll(entry.Channels, channel => channel.Start == 0)) entry.Actor = 0;
            }
            if (active == 0) { Tasks[record] = 0; world.Variables[0] = 0; }
        }
        return Tasks[record] != 0;

        sbyte? Step(SequenceChannel channel, ReadOnlySpan<byte> data)
        {
            for (int control = 0; control < MaximumSequenceControls; control++)
            {
                if (channel.Start == 0) return null;
                sbyte value = (sbyte)data[Offset(channel.Cursor, data.Length)];
                switch (value)
                {
                    case 124: channel.Cursor = channel.Mark = channel.Start; continue;
                    case 125:
                        ActorSequenceRepeat125.Add($"c{channel.Cursor} n{channel.Counter} next {(sbyte)data[Offset(channel.Cursor, data.Length) + 1]}");
                        if (ActorSequenceRepeat125.Count > 12) ActorSequenceRepeat125.RemoveAt(0);
                        if ((sbyte)data[Offset(channel.Cursor, data.Length) + 1] == (sbyte)channel.Counter) { channel.Counter = 0; channel.Cursor += 2; channel.Mark = channel.Cursor; }
                        else { channel.Counter++; channel.Cursor = channel.Mark; }
                        continue;
                    case 126: channel.Start = 0; world.Variables[0] = 0; return null;
                    case 127: channel.Cursor = channel.Start; channel.Counter++; continue;
                    default: channel.Cursor++; return value;
                }
            }
            throw new InvalidOperationException($"the actor sequence at {channel.Start:X4} reaches no value");

            int Offset(int address, int length)
            {
                int offset = EventSlot.OffsetOf((ushort)address);
                if (offset < EventSlot.ScriptStart || offset >= length)
                    throw new InvalidOperationException($"an actor sequence byte at {address:X4} lies outside slot {slot.Index}'s valid image");
                return offset;
            }
        }
    }
}
