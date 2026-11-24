// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Task launchers and handlers of the fourth native partition: the camera chase, the model colour fades, the actor
/// turns, the actor sequences, the level task and the scanline tint. Each behaviour was established by reading the
/// launcher's and the handler's code (the user's allowed last resort) and is written independently; offsets name the
/// record or overlay global each member stands for, for cross-reference.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- camera.chase_actor ---------------------------------------------------------------------------------------------

    /// <summary>The camera chase: the actor (record +0x0E), its frames (+0x0A), frames done (+0x0C) and the eased mode's angle step (+0x04).</summary>
    public short ChaseActor, ChaseFrames, ChaseDone, ChaseRate;
    /// <summary>
    /// Overlay globals of the chase: +0x00..+0x08 the per-frame step (modes 0 and 1) or the end point (mode 2), field
    /// units; +0x0C..+0x14 the start point (mode 2); +0x18..+0x1C the offset from the actor in script units; +0x1E the mode.
    /// </summary>
    public readonly FieldPoint ChaseStep = new(), ChaseStart = new();
    public short ChaseX, ChaseY, ChaseZ, ChaseMode;

    /// <summary>
    /// cam_chase_actor(task, actor, frames, mode, dx, dy, dz), 81 reached sites in 21 slots. A running task is stopped.
    /// Otherwise the task starts in the first free record, and the camera's focus target is moved toward the actor's
    /// position plus the offset (script units): mode 2 eases along a quarter sine from the current focus target to that
    /// point; any other mode keeps a per-frame step of (point - focus target) / frames. Actor -1 is the leader; any other
    /// value is an id.
    /// </summary>
    /// <remarks>With no free record the retail routine writes the record's fields over its own globals; here nothing
    /// starts. A frame count of 0 divides by zero in retail and is rejected.</remarks>
    public void ChaseCamera(FieldWorld world, int task, int actor, int frames, int mode, int x, int y, int z)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        if ((short)frames == 0) throw new InvalidOperationException("cam_chase_actor with 0 frames divides by zero");
        if (StartTask(task) < 0) return;
        var point = ChasePoint(world, actor);
        var focus = world.Camera.FocusTarget;
        ChaseFrames = (short)frames; ChaseDone = 0; ChaseActor = (short)actor;
        ChaseMode = (short)mode;
        int ex = point.X + ((short)x << 8), ey = point.Y + ((short)y << 8), ez = point.Z + ((short)z << 8);
        if ((short)mode == 2)
        {
            ChaseRate = (short)(1024 / (short)frames);
            ChaseStep.Set(ex, ey, ez);
            ChaseStart.CopyFrom(focus);
            return;
        }
        ChaseStep.Set((ex - focus.X) / (short)frames, (ey - focus.Y) / (short)frames, (ez - focus.Z) / (short)frames);
        ChaseX = (short)x; ChaseY = (short)y; ChaseZ = (short)z;
    }

    private static FieldPoint ChasePoint(FieldWorld world, int actor) =>
        world.Actor(actor == -1 ? EventActor.Leader : EventActor.WithId(actor)).Position;

    /// <summary>
    /// The cam_chase_actor handler. Mode 0 recomputes the step toward the actor every frame and adds it to the focus
    /// target, never ending (the camera follows until the task is stopped). Mode 1 adds the launch step for its frames.
    /// Mode 2 sets the focus target to <c>(start * (4096 - s) + end * s) / 4096</c> with s the sine of
    /// <c>rate * done</c> (4096ths of a turn), so the last frame stops short of the end. Modes 1 and 2 then end the task
    /// with var[0] = 0. Other modes do nothing. Only the target moves; the camera eases the applied focus after it.
    /// Sine is computed exactly and rounded, as the other camera tasks do; the retail sine table is not reproduced.
    /// </summary>
    [FieldTaskHandler("camera.chase_actor", 0x770563fba5a59b5eul)]
    internal bool CameraChaseHandler(FieldWorld world, int record)
    {
        var focus = world.Camera.FocusTarget;
        switch (ChaseMode)
        {
            case 0:
            {
                var point = ChasePoint(world, ChaseActor);
                ChaseStep.Set((point.X + (ChaseX << 8) - focus.X) / ChaseFrames, (point.Y + (ChaseY << 8) - focus.Y) / ChaseFrames,
                    (point.Z + (ChaseZ << 8) - focus.Z) / ChaseFrames);
                focus.Set(focus.X + ChaseStep.X, focus.Y + ChaseStep.Y, focus.Z + ChaseStep.Z);
                return true;
            }
            case 1:
                if (ChaseDone >= ChaseFrames) break;
                focus.Set(focus.X + ChaseStep.X, focus.Y + ChaseStep.Y, focus.Z + ChaseStep.Z);
                ChaseDone++;
                return true;
            case 2:
            {
                if (ChaseDone >= ChaseFrames) break;
                short angle = (short)((ushort)ChaseRate * (ushort)ChaseDone);
                int s = (int)Math.Round(Math.Sin(angle * Math.PI / 2048) * 4096), rest = 4096 - s;
                focus.Set(unchecked(ChaseStart.X * rest + ChaseStep.X * s) / 4096, unchecked(ChaseStart.Y * rest + ChaseStep.Y * s) / 4096,
                    unchecked(ChaseStart.Z * rest + ChaseStep.Z * s) / 4096);
                ChaseDone++;
                return true;
            }
            default:
                return true;
        }
        world.Variables[0] = 0;
        return false;
    }

    // ---- actor.colour_fade ----------------------------------------------------------------------------------------------

    /// <summary>One model colour fade (a 16-byte overlay entry): the actor id (+0, -1 free), the step (+4), the position (+6, 0..4096) and the colours (+8, +12).</summary>
    public sealed class ColourFade
    {
        public int Actor = -1;
        public short Step, Position;
        public ScreenColor From, To;
    }

    /// <summary>The fade entries; a slot links 6 or 32 of them (two codings of the launcher), and uses that many.</summary>
    public readonly ColourFade[] ColourFades = MakeFades();
    public const int ColourFadeCapacity = 32;

    private static ColourFade[] MakeFades()
    {
        var fades = new ColourFade[ColourFadeCapacity];
        for (int i = 0; i < fades.Length; i++) fades[i] = new ColourFade();
        return fades;
    }

    /// <summary>
    /// actor_colour_fade(task, actor, colours, step): starts the task unless it runs, freeing the first
    /// <paramref name="entries"/> fades when it starts; then the first free one of them fades <paramref name="actor"/>'s
    /// model colour from the first three bytes at <paramref name="colours"/> (a script address, expression 0x15, in
    /// <paramref name="slot"/>) to the next three, by <paramref name="step"/> 4096ths per frame. None free: nothing.
    /// </summary>
    public void FadeColour(EventSlot slot, int entries, int task, int actor, int colours, int step)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            for (int i = 0; i < entries; i++) ColourFades[i].Actor = -1;
        int offset = EventSlot.OffsetOf((ushort)colours);
        if (offset < EventSlot.ScriptStart || offset + 6 > slot.ValidLength)
            throw new InvalidOperationException($"fade colours at {colours:X4} lie outside slot {slot.Index}'s valid image");
        var bytes = slot.Image.Span[offset..];
        for (int i = 0; i < entries; i++)
        {
            var fade = ColourFades[i];
            if (fade.Actor != -1) continue;
            fade.Actor = actor; fade.Step = (short)step; fade.Position = 0;
            fade.From = new ScreenColor(bytes[0], bytes[1], bytes[2]);
            fade.To = new ScreenColor(bytes[3], bytes[4], bytes[5]);
            return;
        }
    }

    /// <summary>
    /// The 32-entry actor_colour_fade handler. For each fade: the actor's <see cref="FieldActor.BodyRed"/>, green and blue
    /// become <c>((4096 - p) * from + p * to) / 4096</c> clamped to 0..255, and <see cref="FieldActor.BodyCode"/> 0x21;
    /// then a fade at 4096 is freed, otherwise p grows by the step (clamped to 0..4096). On the first frame with no fade
    /// left after this the task ends with var[0] = 0.
    /// </summary>
    [FieldTaskHandler("actor.colour_fade", 0x1293f8425c0a9b70ul)]
    internal bool ColourFadeHandler(FieldWorld world, int record)
    {
        int active = 0;
        foreach (var fade in ColourFades)
        {
            if (fade.Actor == -1) continue;
            var body = world.Actor(fade.Actor);
            int p = fade.Position, rest = 4096 - p;
            body.BodyRed = Channel(fade.From.Red, fade.To.Red);
            body.BodyGreen = Channel(fade.From.Green, fade.To.Green);
            body.BodyBlue = Channel(fade.From.Blue, fade.To.Blue);
            body.BodyCode = 0x21;
            if (fade.Position == 4096) { fade.Actor = -1; continue; }
            fade.Position = (short)Math.Clamp((int)(short)(fade.Position + fade.Step), 0, 4096);
            active++;

            byte Channel(byte from, byte to) => (byte)Math.Clamp((rest * from + p * to) / 4096, 0, 255);
        }
        if (active > 0) return true;
        world.Variables[0] = 0;
        return false;
    }

    // ---- actor.turn ---------------------------------------------------------------------------------------------------

    /// <summary>A turn in a task record: the actor (+4), the axis (+6), the step per frame (+8), the frames (+10) and frames done (+12).</summary>
    public readonly record struct ActorTurn(short Actor, short Axis, short Step, short Frames, short Done);
    public readonly ActorTurn[] Turns = new ActorTurn[TaskCount];

    /// <summary>
    /// actor_turn(task, actor, axis, angle, frames), 33 reached sites in 10 slots: starts the task in the first free
    /// record (it never looks for a running one) and stores the turn of the actor's model rotation on
    /// <paramref name="axis"/> (0 x, 1 y, 2 z, the low byte) toward <paramref name="angle"/>: of the two differences
    /// <c>angle - r</c> and <c>angle - 4095 - r</c> (16 bits each), the one smaller in size, divided by the frames.
    /// Another axis stores no step. The retail routine writes past the records when none is free; here nothing starts.
    /// </summary>
    public void TurnActor(FieldWorld world, int task, int actor, int axis, int angle, int frames)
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
        Turns[record] = new ActorTurn((short)actor, kind, step, (short)frames, 0);
    }

    // ---- actor.sequence -----------------------------------------------------------------------------------------------

    /// <summary>The actor sequence globals: the mode (+0), two counters the launcher clears (+2, +4), the actor (+6) and the data (+8, a script address).</summary>
    public short SequenceMode, SequenceCounterA, SequenceCounterB, SequenceActor;
    public int SequenceData;

    /// <summary>
    /// actor_sequence(task, actor, mode, data), 42 reached sites in 36 slots: toggles the task; starting stores the mode
    /// and the actor, clears the two counters, and for modes 1 to 4 (the four the handler runs) stores the data
    /// address. Script context: every site passes a constant actor and mode 1 to 4 with a script address
    /// (expression 0x15), for example slot 7's (19, 197, 1, …).
    /// </summary>
    public void SequenceActorTask(int task, int actor, int mode, int data)
    {
        if (ToggleTask(task) < 0) return;
        SequenceMode = (short)mode; SequenceCounterA = 0; SequenceCounterB = 0; SequenceActor = (short)actor;
        if (SequenceMode is >= 1 and <= 4) SequenceData = data;
    }

    // ---- task.level ---------------------------------------------------------------------------------------------------

    /// <summary>The level task's globals: the direction it was started with (16 bits) and the level, 4096 or 0.</summary>
    public short LevelDirection, Level;

    /// <summary>
    /// task_level(task, direction), 27 reached sites in 19 slots: toggles the task; starting stores the direction and
    /// the level 4096 for a non-zero direction (0 otherwise), and sets completion bit 1. The slot's own handler runs
    /// the effect (each slot links a different one).
    /// </summary>
    public void StartLevelTask(int task, int direction)
    {
        if (ToggleTask(task) < 0) return;
        LevelDirection = (short)direction;
        Level = (short)((short)direction != 0 ? 4096 : 0);
        SetBit(1);
    }

    // ---- display.scanline_tint ----------------------------------------------------------------------------------------

    /// <summary>
    /// An overlay global word that effect_level sets and the slot's effect handler reads (slot 7: the scanline tint;
    /// other slots link other handlers that read their own copy). Scripts set 0..4096.
    /// </summary>
    public int EffectLevel;

    /// <summary>
    /// The slot 7 scanline tint handler, drawn every frame until the task is stopped: a full-screen 320 × 224 rectangle
    /// of green <c>(level * 128) &gt;&gt; 12</c> blended by addition, then 112 one-pixel lines from x 0 to 320 on every
    /// even line 0..222 of green <c>(level * 64) &gt;&gt; 12</c> blended by subtraction. The colour is written as
    /// <c>(v &gt;&gt; 12) &lt;&lt; 8</c>, so a value past 255 carries into blue. The drawing order is the order the
    /// primitives sit in the ordering table: each is put at the head of the same list, so the last linked draws first.
    /// </summary>
    [FieldTaskHandler("display.scanline_tint", 0xd7097c498a793627ul)]
    internal bool ScanlineTintHandler(FieldWorld world, int record)
    {
        var drawing = world.TaskPrimitives;
        drawing.Add(new TaskPrimitive(TaskPrimitiveKind.Rectangle, 0, 0, 320, 224, Colour(EffectLevel << 7), ScreenBlend.Add));
        var line = Colour(EffectLevel << 6);
        for (short y = 222; y >= 0; y -= 2) drawing.Add(new TaskPrimitive(TaskPrimitiveKind.Line, 0, y, 320, y, line, ScreenBlend.Subtract));
        return true;

        static ScreenColor Colour(int scaled)
        {
            int word = (scaled >> 12) << 8;
            return new ScreenColor((byte)word, (byte)(word >> 8), (byte)(word >> 16));
        }
    }
}

public sealed partial class FieldOverlay
{
    // ---- camera.shift -------------------------------------------------------------------------------------------------

    /// <summary>The camera shift's per-frame step (overlay globals, field units) and, per task record, its frames (+0x0A) and frames done (+0x0C).</summary>
    public readonly FieldPoint ShiftStep = new();
    public readonly short[] ShiftFrames = new short[TaskCount], ShiftDone = new short[TaskCount];

    /// <summary>
    /// cam_shift(task, dx, dy, dz, frames), 20 reached sites in 5 slots: a running task is stopped; otherwise the task
    /// starts in the first free record and the step becomes <c>(d &lt;&lt; 8) / frames</c> per axis (d taken as 16
    /// bits), so the focus target moves by (dx, dy, dz) script units over the frames. The step is stored even when no
    /// record is free (retail then also writes the record's fields over its globals, which is not reproduced).
    /// </summary>
    public void ShiftCamera(int task, int x, int y, int z, int frames)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if ((short)frames == 0) throw new InvalidOperationException("cam_shift with 0 frames divides by zero");
        if (record >= 0) { ShiftFrames[record] = (short)frames; ShiftDone[record] = 0; }
        ShiftStep.Set(((short)x << 8) / (short)frames, ((short)y << 8) / (short)frames, ((short)z << 8) / (short)frames);
    }

    /// <summary>
    /// The cam_shift handler (two codings): while frames done are below the frames, the step is added to the focus
    /// target and the count grows; on the frame after, the task ends with var[1] = 0.
    /// </summary>
    [FieldTaskHandler("camera.shift", 0x38fa61ad40bb2568ul, 0xb5e6ee0f369bb630ul)]
    internal bool CameraShiftHandler(FieldWorld world, int record)
    {
        if (ShiftDone[record] < ShiftFrames[record])
        {
            var focus = world.Camera.FocusTarget;
            focus.Set(focus.X + ShiftStep.X, focus.Y + ShiftStep.Y, focus.Z + ShiftStep.Z);
            ShiftDone[record]++;
            return true;
        }
        world.Variables[1] = 0;
        return false;
    }

    // ---- actor.hop ----------------------------------------------------------------------------------------------------

    /// <summary>One of the five 16-byte hop entries: in use (+0), actor (+2), count (+4), step (+6), phase (+8), speed (+10) and the actor's height at the start (+12).</summary>
    public sealed class Hop
    {
        public bool Used;
        public short Actor, Count, Step, Phase, Speed;
        public int BaseY;
    }

    public const int HopCount = 5;
    public readonly Hop[] Hops = [new(), new(), new(), new(), new()];

    /// <summary>
    /// actor_hop(task, actor, height, count, frames), 25 reached sites in 8 slots: starts the task unless it runs
    /// (freeing the five hops when it starts), then the first free hop takes the actor: speed <c>-height &lt;&lt; 8</c>
    /// (upward), step 2048 / frames, phase 0, and the actor's current y; the actor's arc mark (flags +0x50 bit 0x200) is
    /// set. None free: nothing. Script context: slot 6 hops actor 42 by 12 or 16 with counts 1 to 3 over 8 or 10 frames.
    /// The slot's handler moves the actor.
    /// </summary>
    public void HopActor(FieldWorld world, int task, int actor, int height, int count, int frames)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in Hops) entry.Used = false;
        var hop = Array.Find(Hops, entry => !entry.Used);
        if (hop is null) return;
        if (frames == 0) throw new InvalidOperationException("actor_hop with 0 frames divides by zero");
        var body = world.Actor(actor);
        hop.Used = true; hop.Actor = (short)actor; hop.Count = (short)count; hop.Phase = 0;
        hop.Speed = (short)(-height << 8); hop.BaseY = body.Position.Y; hop.Step = (short)(2048 / frames);
        body.Flags50 |= 0x200;
    }

    // ---- task.circle_tables -------------------------------------------------------------------------------------------

    /// <summary>The circle task's counter (an overlay global cleared at start) and its tables of sine and cosine at 33 steps of 128 (a quarter turn is 1024).</summary>
    public int CircleCounter;
    public readonly int[] CircleSines = new int[CircleSteps], CircleCosines = new int[CircleSteps];
    public const int CircleSteps = 33;

    /// <summary>
    /// task_circle_tables(task), 19 reached sites in slot 17: toggles the task; starting clears the counter and fills the
    /// tables with the sine and cosine of i × 128 for i 0..32 (a full turn of 4096). Sine and cosine are computed exactly
    /// and rounded; the retail table is not reproduced. The slot's handler draws with them.
    /// </summary>
    public void StartCircleTables(int task)
    {
        if (ToggleTask(task) < 0) return;
        CircleCounter = 0;
        for (int i = 0; i < CircleSteps; i++)
        {
            CircleSines[i] = (int)Math.Round(Math.Sin(i * 128 * Math.PI / 2048) * 4096);
            CircleCosines[i] = (int)Math.Round(Math.Cos(i * 128 * Math.PI / 2048) * 4096);
        }
    }

    // ---- effect.ring --------------------------------------------------------------------------------------------------

    /// <summary>
    /// One of the six 32-byte ring entries: its state (+0, 0 free; the handler grows the ring in state 1 and fades it in
    /// state 2), the four half-words the launcher copies from the script (+4..+0x0A; the handler grows the fourth), +0x0C
    /// set to 16, +0x0E (grown to 128 in state 1) and +0x1C (grown to 4096 in state 2).
    /// </summary>
    public sealed class Ring
    {
        public int State;
        public short X, Y, Z, Size, Spread, Alpha, Fade;
    }

    /// <summary>The ring task's started flag (an overlay global byte) and its entries.</summary>
    public bool RingsStarted;
    public readonly Ring[] Rings = [new(), new(), new(), new(), new(), new()];

    /// <summary>
    /// effect_ring(task, data), 26 reached sites in slot 54: unless the started flag is set, starts the task (when a record
    /// is free: sets the flag and frees the six rings); then the first free ring takes state 1 and the four half-words
    /// at <paramref name="data"/> (a script address, expression 0x15, in <paramref name="slot"/>). None free: nothing.
    /// </summary>
    public void StartRing(EventSlot slot, int task, int data)
    {
        if (!RingsStarted && StartTask(task) >= 0)
        {
            RingsStarted = true;
            foreach (var entry in Rings) entry.State = 0;
        }
        var ring = Array.Find(Rings, entry => entry.State == 0);
        if (ring is null) return;
        int offset = EventSlot.OffsetOf((ushort)data);
        if (offset < EventSlot.ScriptStart || offset + 8 > slot.ValidLength)
            throw new InvalidOperationException($"ring data at {data:X4} lies outside slot {slot.Index}'s valid image");
        var bytes = slot.Image.Span[offset..];
        ring.State = 1;
        ring.X = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(bytes);
        ring.Y = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(bytes[2..]);
        ring.Z = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(bytes[4..]);
        ring.Size = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(bytes[6..]);
        ring.Spread = 16; ring.Alpha = 0; ring.Fade = 0;
    }
}

public sealed partial class FieldOverlay
{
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
    /// <see cref="FieldActor.Entry1E"/> is cleared.
    /// </summary>
    [FieldTaskHandler("actor.pair_swing", 0x0b845680a4d300b5ul)]
    internal bool PairSwingHandler(FieldWorld world, int record)
    {
        var first = world.Actor(SwingFirst);
        var second = world.Actor(SwingSecond);
        if (SwingDone >= 9)
        {
            first.Entry1E = 0;
            second.Entry1E = 0;
            return false;
        }
        int turn = SwingDirection != 0 ? -128 : 128;
        first.RotationY = (short)(first.RotationY + turn);
        second.RotationY = (short)(second.RotationY - turn);
        SwingDone++;
        return true;
    }

    // ---- actor.body_fade (slot 53) ------------------------------------------------------------------------------------

    /// <summary>A body fade in a task record: the actor (+4), the position (+6, 0..4096) and the mode (+8, 0 out, other in).</summary>
    public readonly short[] BodyFadeActor = new short[TaskCount], BodyFadePosition = new short[TaskCount], BodyFadeMode = new short[TaskCount];

    /// <summary>
    /// actor_body_fade(task, actor, mode), 8 reached sites in slot 53: starts the task in the first free record and
    /// stores the fade there (with none free retail writes near address 0; here nothing starts).
    /// </summary>
    public void FadeBody(int task, int actor, int mode)
    {
        int record = StartTask(task);
        if (record < 0) return;
        BodyFadeActor[record] = (short)actor; BodyFadePosition[record] = 0; BodyFadeMode[record] = (short)mode;
    }

    /// <summary>
    /// The actor_body_fade handler. On its first frame it sets <see cref="FieldWorld.Engine7C"/> to 31. Each frame the
    /// position grows by 91; at 4096 or past it the task ends at 4096, and the actor's <see cref="FieldActor.BodyCode"/>
    /// is cleared (mode other than 0) or its <see cref="FieldActor.Entry1E"/> (mode 0). Then the body colour's three
    /// channels become <c>p * 255 / 4096</c> (fading in) or <c>(4096 - p) * 255 / 4096</c> (mode 0, fading out) and
    /// the code gains 0x21.
    /// </summary>
    [FieldTaskHandler("actor.body_fade", 0xe7d9c6eae5e90533ul)]
    internal bool BodyFadeHandler(FieldWorld world, int record)
    {
        bool running = true;
        if (BodyFadePosition[record] == 0) world.Engine7C = 31;
        var body = world.Actor(BodyFadeActor[record]);
        BodyFadePosition[record] = (short)(BodyFadePosition[record] + 91);
        if (BodyFadePosition[record] >= 4096)
        {
            running = false;
            BodyFadePosition[record] = 4096;
            if (BodyFadeMode[record] != 0) body.BodyCode = 0;
            else body.Entry1E = 0;
        }
        int p = BodyFadePosition[record];
        byte level = (byte)((BodyFadeMode[record] != 0 ? p : 4096 - p) * 255 / 4096);
        body.BodyRed = level; body.BodyGreen = level; body.BodyBlue = level;
        body.BodyCode |= 0x21;
        return running;
    }

    // ---- small overlay state --------------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 65's pressed mask (an overlay half-word): another routine sets bit n when it records n into a sequence of
    /// seven and clears it with the sequence; puzzle_bit tests it.
    /// </summary>
    public short PuzzleMask;

    /// <summary>puzzle_bit(n): var[62] = bit n of <see cref="PuzzleMask"/> (1 or 0).</summary>
    public void TestPuzzleBit(FieldWorld world, int bit) => world.Variables[62] = (PuzzleMask >> (bit & 31)) & 1;

    /// <summary>
    /// The first byte of each of slot 28's three 12-byte entries and the second byte of each of slot 43's fourteen
    /// 22-byte entries, which the two clearing routines zero. What the entries are is not established.
    /// </summary>
    public readonly byte[] EntryBytes12 = new byte[3], EntryBytes22 = new byte[14];
}

/// <summary>The kind of a <see cref="TaskPrimitive"/>.</summary>
public enum TaskPrimitiveKind : byte
{
    /// <summary>A flat rectangle at (X0, Y0) of size X1 × Y1.</summary>
    Rectangle,
    /// <summary>A flat one-pixel line from (X0, Y0) to (X1, Y1).</summary>
    Line,
}

/// <summary>
/// One flat 2D primitive a task handler draws over the field this frame, in screen pixels of the 320 × 224 field
/// picture, with its colour and semi-transparency rule (null: opaque).
/// </summary>
public readonly record struct TaskPrimitive(TaskPrimitiveKind Kind, short X0, short Y0, short X1, short Y1, ScreenColor Colour, ScreenBlend? Blend);

public sealed partial class FieldWorld
{
    /// <summary>
    /// The primitives the task handlers drew this frame, in drawing order. The field scene clears it before
    /// <see cref="FieldOverlay.RunTasks"/> and draws it over the field after.
    /// </summary>
    public readonly List<TaskPrimitive> TaskPrimitives = new();
}

public sealed partial class FieldActor
{
    /// <summary>
    /// Model +0x04..+0x06: a colour the model colour fades write, and +0x07, which they set to 0x21. What the colour
    /// does on the model is not established.
    /// </summary>
    public byte BodyRed, BodyGreen, BodyBlue, BodyCode;

    /// <summary>
    /// Model +0x18, +0x1A, +0x1C (s16), written by actor_model_offset. Their meaning is not established; scripts write
    /// small signed values (-128..64) on one axis at a time, as for an offset.
    /// </summary>
    public short ModelOffsetX, ModelOffsetY, ModelOffsetZ;

    /// <summary>Entry +0x1E (s16): cleared for one actor by the slot 4 story routine; its meaning is not established.</summary>
    public short Entry1E;

    /// <summary>Entry +0x49 (byte, cleared) and +0x4A (s16) as actor_entry_4a writes them; their meaning is not established.</summary>
    public byte Entry49;
    public short Entry4A;

    /// <summary>Entry +0x24, +0x25, +0x26: a second colour that actor_set_tint_24 writes, next to the tint at +0x27.</summary>
    public byte Tint24Red, Tint24Green, Tint24Blue;
}

public sealed partial class FieldWorld
{
    /// <summary>
    /// The word at G+0xAC + 124 × n for n 0..5 (a 124-byte stride, as the character records): character_mark sets
    /// bit 28 + b of it. Its meaning is not established.
    /// </summary>
    public readonly uint[] CharacterMarks = new uint[6];

    /// <summary>
    /// The engine block service-table entry 0x98 points to: a busy byte (+0), a signed byte (+1) and a half-word (+2),
    /// which engine_request_98 sets to 1, -1 and 10 when the byte is clear. What the engine does with it is not
    /// established.
    /// </summary>
    public byte Request98Busy;
    public sbyte Request98Value;
    public short Request98Count;

    /// <summary>Byte 0 of the engine block service-table entry 0x7C points to, which the body fade sets to 31 on its first frame; its meaning is not established.</summary>
    public byte Engine7C;

    /// <summary>
    /// The half-words at G+0x96 + 124 × n + 2 × k (n 0..5, k 0..10: the character records' 124-byte stride, up to
    /// <see cref="CharacterMarks"/>), which character_word reads. Their meaning is not established.
    /// </summary>
    public readonly short[,] CharacterWords = new short[6, 11];

    /// <summary>
    /// Slot 4's story routine: when flag 110 is set it clears <see cref="FieldActor.Entry1E"/> of one actor: 85 when
    /// flag 111 is set; otherwise by the current scenario's second mark (<see cref="ScenarioMark.Second"/>, as 16 bits):
    /// 200 actor 60, 197 actor 86, 204 actor 63 when flag 598 is set; any other case clears nothing.
    /// </summary>
    public void ClearStoryEntry1E()
    {
        if (Flags[110] == 0) return;
        int actor;
        if (Flags[111] != 0) actor = 85;
        else
        {
            switch ((short)ScenarioProgress[Scenario].Second)
            {
                case 200: actor = 60; break;
                case 197: actor = 86; break;
                case 204 when Flags[598] != 0: actor = 63; break;
                default: return;
            }
        }
        Actor(actor).Entry1E = 0;
    }
}
