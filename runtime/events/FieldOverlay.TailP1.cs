// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-1 task launchers and handlers: the state each one keeps in the slot's own image, as typed members next to
/// the code that reads it. Every behaviour was established by reading the routine's code (the user's allowed last
/// resort; local disassembly of the installed slots) and is written independently. Fingerprints are those of
/// <see cref="EventSlot.NativeFingerprint"/>.
/// </summary>
/// <remarks>
/// <para><b>Per-task words.</b> Many slots pair a small launcher with the handler of the task it starts and pass one
/// or two overlay words between them. Each pair links its own words, so a launcher fingerprint shared by several pairs
/// writes different memory in each; the task id is what selects the pair, so those words are kept per task id here
/// (<see cref="TaskValue"/>, <see cref="TaskCount2"/>, <see cref="TaskLatch"/>). Where two launchers of one slot share
/// a word (slot 17's tasks 18 and 19 both write one value word), keeping it per id differs from retail only while both
/// tasks run at once. These words have no other owner: the slot-specific launchers that latch a task the shared
/// task_stop_unlatch clears (slot 19's angle routine, slot 40's C0236, both called with the unlatching id) use
/// <see cref="TaskLatch"/> too, and a word a slot-specific routine shares with one launcher of another id (slot 81's
/// counter) is that slot's named word instead.</para>
/// </remarks>
public sealed partial class FieldOverlay
{
    /// <summary>The largest task id a handler table holds (the retail tables have at most 45 entries).</summary>
    public const int TaskIdLimit = 64;

    /// <summary>The value word a value launcher stores for the handler of task |id|.</summary>
    public readonly int[] TaskValue = new int[TaskIdLimit];
    /// <summary>A second value word a launcher stores for the handler of task |id|.</summary>
    public readonly int[] TaskValue2 = new int[TaskIdLimit];
    /// <summary>The frame counter word a value launcher clears for the handler of task |id|.</summary>
    public readonly int[] TaskCount2 = new int[TaskIdLimit];
    /// <summary>The "started" word a latching launcher sets for task |id| and the unlatching stop clears.</summary>
    public readonly short[] TaskLatch = new short[TaskIdLimit];

    private static int IdIndex(int id)
    {
        int index = Math.Abs(id);
        if (index >= TaskIdLimit) throw new InvalidOperationException($"task id {id} is outside the {TaskIdLimit} ids a handler table can hold.");
        return index;
    }

    /// <summary>
    /// The PlayStation sine service (service-table entry 0x04) in 4096ths, for an angle in 4096ths of a turn. The
    /// retail table's exact rounding is not reproduced: the sine is computed and rounded. It is the one sine of the event
    /// code: every handler, launcher and the camera's eased move use it (and <see cref="Cosine"/>).
    /// </summary>
    public static int Sine(int angle) => (int)Math.Round(Math.Sin((angle & 4095) * Math.PI / 2048) * 4096);
    /// <summary>The cosine service (entry 0x08); see <see cref="Sine"/>.</summary>
    public static int Cosine(int angle) => (int)Math.Round(Math.Cos((angle & 4095) * Math.PI / 2048) * 4096);

    // ---- generic launchers ---------------------------------------------------------------------------------------------

    /// <summary>
    /// task_start_arg(id, argument) (0x9c787e19fc08685f, 39 slots): starts the id in the first free record (no check
    /// that it already runs) and stores the argument in the record's +0x04. With no free record the retail routine still
    /// writes the argument, through a null record pointer; here nothing happens. Script context: every slot calls it
    /// from one subroutine that pushes var[63..65], sets var[65] = id, var[64] = argument, var[63] = 1, starts the task
    /// and waits while var[63] is set (slot 7 +0x0C77); its handlers (for example slot 7's task 26) clear var[63].
    /// </summary>
    public void StartWithArgument(int id, int argument)
    {
        int record = StartTask(id);
        if (record >= 0) RecordWords[record, 2] = (short)argument;
    }

    /// <summary>
    /// task_toggle_arg(id, argument) (0x5103b58c6241cde9): stops the id if it runs; otherwise starts it in the first
    /// free record with the argument in +0x04 (no free record: as <see cref="StartWithArgument"/>).
    /// </summary>
    public void ToggleWithArgument(int id, int argument)
    {
        int running = FindTask(id);
        if (running >= 0) { Tasks[running] = 0; return; }
        StartWithArgument(id, argument);
    }

    /// <summary>
    /// task_start_value(id, value) (0xc1c67c30bfdd83f0): starts the id in the first free record (no check that it runs);
    /// when a record was free, the task's value word becomes <paramref name="value"/> and its counter 0.
    /// </summary>
    public void StartWithValue(int id, int value)
    {
        if (StartTask(id) < 0) return;
        TaskValue[IdIndex(id)] = value;
        TaskCount2[IdIndex(id)] = 0;
    }

    /// <summary>
    /// task_toggle_value(id, value) (0x05aae2d7fdb72d2c): stops the id if it runs; otherwise starts it in the first free
    /// record and, when one was free, stores the value word.
    /// </summary>
    public void ToggleWithValue(int id, int value)
    {
        int running = FindTask(id);
        if (running >= 0) { Tasks[running] = 0; return; }
        if (StartTask(id) >= 0) TaskValue[IdIndex(id)] = value;
    }

    /// <summary>
    /// task_stop_unlatch(id) (0xa7216d4111d6d693): when the id runs, frees its record and clears its latch word, which a
    /// sibling launcher sets when it starts the task (slot 19 +0x8014C7D0 starts task 7 only while the word is 0 and
    /// then sets it). A task that does not run is left alone.
    /// </summary>
    public void StopAndUnlatch(int id)
    {
        int running = FindTask(id);
        if (running < 0) return;
        Tasks[running] = 0;
        TaskLatch[IdIndex(id)] = 0;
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
    [FieldTaskHandler("actor.fade", 0xcb665ad2c3f70decul)]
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

    // ---- slot 22's drift (0x1240ec35be5efeb1, 0x3d27937cc578377b) -----------------------------------------------------

    /// <summary>
    /// Slot 22's drift state (overlay globals): a velocity in script units per frame, the three actors it moves, a step
    /// added to the rate at each beat, the phase (beats at 4096) and the rate the phase grows by.
    /// </summary>
    public short DriftX, DriftY, DriftZ, DriftStep, DriftPhase, DriftRate;
    public readonly short[] DriftActors = new short[3];

    /// <summary>drift_velocity(x, y, z) (0x1240ec35be5efeb1, 35 sites in slot 22): the drift velocity.</summary>
    public void SetDrift(int x, int y, int z) { DriftX = (short)x; DriftY = (short)y; DriftZ = (short)z; }

    /// <summary>
    /// drift_toggle(task, fast, step) (0x3d27937cc578377b, 12 sites in slot 22): stops the task if it runs. Otherwise
    /// starts it (when a record is free) and, whether or not one was, sets the actors to 22, 23 and 24, the phase to 4096
    /// and the step and rate: rate 64 and step <paramref name="step"/>, or with <paramref name="fast"/> rate 512 and step
    /// -<paramref name="step"/>. Its handler (task 6, fingerprint 0x5e942c833fe51139) moves the three actors.
    /// </summary>
    public void ToggleDrift(int task, int fast, int step)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        DriftActors[0] = 22; DriftActors[1] = 23; DriftActors[2] = 24;
        DriftStep = 40; DriftPhase = 4096; DriftRate = 64;
        if (fast != 0) { DriftRate = 512; DriftStep = (short)-step; }
        else DriftStep = (short)step;
    }

    // ---- slot 27's burst (0x05e039728dd90ec2, handler 0xd1d2fbf0ad3ea6eb) ----------------------------------------------

    /// <summary>One sprite of a burst: its position in script units and its direction in 4096ths of a turn.</summary>
    public sealed class BurstSprite
    {
        public short X, Y, Z, Angle;
    }

    /// <summary>
    /// One of slot 27's two bursts (1,480 bytes each): frames left, the spreading speed (in 4096ths of 3 units per
    /// frame) and 32 sprites. Each sprite is an object the field's object service builds from resource
    /// <see cref="BurstResource"/> with colour 128, 128, 128, which the handler draws (<see cref="TaskObject"/>) at the
    /// sprite's position each frame the burst is live.
    /// </summary>
    public sealed class Burst
    {
        public int Life, Speed;
        public readonly BurstSprite[] Sprites = new BurstSprite[BurstSprites];
        public Burst() { for (int i = 0; i < BurstSprites; i++) Sprites[i] = new BurstSprite(); }
    }

    public const int BurstSprites = 32, BurstResource = 501, BurstLife = 20;
    private static readonly ScreenColor BurstColour = new(128, 128, 128);
    public readonly Burst[] Bursts = [new(), new()];

    /// <summary>
    /// burst(task, actor, dx, dy, dz) (0x05e039728dd90ec2, 17 sites in slot 27): starts the task unless it runs (clearing
    /// both bursts when a record was free), then fills the first idle burst: 20 frames, speed 4096, and 32 sprites at the
    /// actor's position in whole units plus the offset, pointing at 0, 128, 256, … (a full circle). None idle: nothing.
    /// Script context: slot 27 calls it for actors 84..114 and 136 with offset (0, -24, 0).
    /// </summary>
    public void StartBurst(FieldWorld world, int task, int actor, int x, int y, int z)
    {
        var body = world.Actor(actor);
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var each in Bursts) each.Life = 0;
        var burst = Array.Find(Bursts, each => each.Life == 0);
        if (burst is null) return;
        burst.Life = BurstLife; burst.Speed = 4096;
        for (int i = 0; i < BurstSprites; i++)
        {
            var sprite = burst.Sprites[i];
            sprite.X = (short)(body.Position.X / 256 + x);
            sprite.Y = (short)(body.Position.Y / 256 + y);
            sprite.Z = (short)(body.Position.Z / 256 + z);
            sprite.Angle = (short)(i << 7);
        }
    }

    /// <summary>
    /// The burst handler. For each live burst (each sprite drawn first as a <see cref="TaskObject"/>, at the position it
    /// has): every sprite moves outward along
    /// its angle by cos·3·speed / 4096 on x and -sin·3·speed / 4096 on z (24.12 fixed point, rounded toward zero) and one
    /// unit up; the speed falls by 512 (it turns negative after eight frames, so the ring closes again) and the burst
    /// loses a frame. The task ends on the first frame that starts with no live burst; it leaves var[0] alone.
    /// </summary>
    [FieldTaskHandler("display.burst", 0xd1d2fbf0ad3ea6ebul)]
    internal bool BurstHandler(FieldWorld world, int record)
    {
        int live = 0;
        foreach (var burst in Bursts)
        {
            if (burst.Life == 0) continue;
            int spread = burst.Speed * 3;
            foreach (var sprite in burst.Sprites)
            {
                Draws.Add(new TaskObject(BurstResource, sprite.X, sprite.Y, sprite.Z, BurstColour));
                sprite.X = (short)(((sprite.X << 12) + Cosine(sprite.Angle) * spread / 4096) / 4096);
                sprite.Z = (short)(((sprite.Z << 12) - Sine(sprite.Angle) * spread / 4096) / 4096);
                sprite.Y = (short)(sprite.Y - 1);
            }
            burst.Speed -= 512;
            burst.Life = Math.Max(burst.Life - 1, 0);
            live++;
        }
        return live > 0;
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

    // ---- ring effect launcher (0x6884db449835afc6) ---------------------------------------------------------------------

    /// <summary>
    /// The ring effect of slots 56..59 (overlay globals): the actor it is centred on, its colour, a frame counter and four
    /// rings (an active flag and a size each). Its handler (fingerprint 0x4a096bbbb4de5bb9) draws the rings as additive
    /// gouraud quadrilaterals.
    /// </summary>
    public int RingActor, RingRed, RingGreen, RingBlue, RingFrame;
    public readonly short[] RingActive = new short[4];

    /// <summary>
    /// ring_toggle(task, actor, red, green, blue) (0x6884db449835afc6, 12 sites): stops the task if it runs; otherwise,
    /// when a record is free, starts it with the actor and colour, the frame counter at 0 and every ring inactive.
    /// Script context: slots 56..59 call it with (48, red), (117, yellow), (54, green) and (182, blue).
    /// </summary>
    public void ToggleRings(int task, int actor, int red, int green, int blue)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        RingActor = actor; RingRed = red; RingGreen = green; RingBlue = blue; RingFrame = 0;
        Array.Clear(RingActive);
    }

    // ---- pulse (0xb5fcc2c6cf63c873, handler 0xfdc6e3b8b17e4d86) --------------------------------------------------------

    /// <summary>The pulse task's phase in 4096ths of a turn (an overlay halfword).</summary>
    public short PulsePhase;

    /// <summary>
    /// pulse_toggle(task) (0xb5fcc2c6cf63c873, slots 10, 17 and 49): stops the task if it runs and puts
    /// <see cref="FieldWorld.Level9C"/> back to 128; otherwise starts it (when a record is free) with the phase at 0. In
    /// slot 17 the same launcher starts another handler (task 11), whose word the phase is.
    /// </summary>
    public void TogglePulse(FieldWorld world, int task)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; world.Level9C = 128; return; }
        if (StartTask(task) >= 0) PulsePhase = 0;
    }

    /// <summary>
    /// The pulse handler (slots 10 and 49): <see cref="FieldWorld.Level9C"/> = 128 + 127·|sin(phase)| / 4096 (rounded
    /// toward zero), then the phase grows by 96. It runs until it is stopped.
    /// </summary>
    [FieldTaskHandler("display.pulse", 0xfdc6e3b8b17e4d86ul)]
    internal bool PulseHandler(FieldWorld world, int record)
    {
        world.Level9C = (short)(Math.Abs(Sine(PulsePhase)) * 127 / 4096 + 128);
        PulsePhase = (short)(PulsePhase + 96);
        return true;
    }

    // ---- slot 80's actor effect list (0x953fe4c81773a5df) --------------------------------------------------------------

    /// <summary>
    /// Slot 80's six effect entries (8 bytes: an actor id and three halfwords) with a started flag and a count. Its handler
    /// (task 5, fingerprint 0x8fde2a4907a4e8ff) draws a GPU effect at each listed actor.
    /// </summary>
    public readonly short[] EffectActors = new short[6], EffectWord2 = new short[6], EffectWord4 = new short[6], EffectWord6 = new short[6];
    public short EffectStarted, EffectCount;

    /// <summary>
    /// effect_add(task, actor) (0x953fe4c81773a5df, 12 sites in slot 80): unless started, starts the task (when a record
    /// is free), marks it started, clears the six entries and the count and sets var[0] = 0. Then puts the actor in the
    /// first free entry with its three words 0 and counts it (none free: nothing). Script context: actors 25..30, task 5.
    /// </summary>
    public void AddEffectActor(FieldWorld world, int task, int actor)
    {
        if (EffectStarted == 0 && StartTask(task) >= 0)
        {
            EffectStarted = 1;
            Array.Clear(EffectActors);
            EffectCount = 0;
            world.Variables[0] = 0;
        }
        int entry = Array.IndexOf(EffectActors, (short)0);
        if (entry < 0) return;
        EffectActors[entry] = (short)actor;
        EffectWord2[entry] = EffectWord4[entry] = EffectWord6[entry] = 0;
        EffectCount++;
    }

    // ---- slot 30's translucent palette task (0x80c961a6eb274ebb) -------------------------------------------------------

    /// <summary>
    /// palette_task_toggle(task) (0x80c961a6eb274ebb, 11 sites in slot 30): stops the task if it runs. Otherwise, unless
    /// story flag 94 is set: starts it in the first free record (none: the record words are not written), sets var[0] and
    /// var[1] to 0, clears actor 77's <see cref="FieldActor.Byte49"/> and <see cref="FieldActor.Word4A"/> and the record's
    /// +0x04 and +0x06; and in every case where the flag is clear, sets the semi-transparency bit of the 16 colours of
    /// the palette at VRAM (16, 485). Returns whether the palette edit is due. Its handler is task 2 (fingerprint
    /// 0x5e34a162ea443973).
    /// </summary>
    public bool TogglePaletteTask(FieldWorld world, int task)
    {
        var actor = world.Actor(77);
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return false; }
        if (world.Flags[94] != 0) return false;
        int record = StartTask(task);
        if (record >= 0)
        {
            world.Variables[0] = 0; world.Variables[1] = 0;
            actor.Byte49 = 0; actor.Word4A = 0;
            RecordWords[record, 2] = 0; RecordWords[record, 3] = 0;
        }
        return true;
    }

    /// <summary>The edit slot 30's palette task launcher makes: bit 15 on all 16 colours of the palette at VRAM (16, 485).</summary>
    public static readonly ClutEdit TranslucentPalette = new(16, 485, 16, 1, ClutOperation.SetSemiTransparent);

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

    // ---- more record and latch launchers -------------------------------------------------------------------------------

    /// <summary>
    /// task_start_word6(id, value) (0xa520028090b41edc, slots 3 and 4): starts the id in the first free record with
    /// halfword +0x06 = <paramref name="value"/> and +0x04 = 0; none free: nothing. Script context: task 9 with 0 or 1.
    /// </summary>
    public void StartWithWord6(int id, int value)
    {
        int record = StartTask(id);
        if (record < 0) return;
        RecordWords[record, 3] = (short)value;
        RecordWords[record, 2] = 0;
    }

    /// <summary>
    /// task_start_latched(id, a, b, c) (0x8379ad9ae27fdfab, slots 26, 80, 83 and 118): only while the task's latch is
    /// clear: starts it in the first free record (and, if one was free, sets the latch); stores a and b (16 bits) as the
    /// task's value words and, in the record, c at +0x04 and 0 at +0x06. Script context: (2, 99, 100, 1), (2, 32, 33, 1).
    /// </summary>
    public void StartLatched(int id, int a, int b, int c)
    {
        int index = IdIndex(id);
        if (TaskLatch[index] != 0) return;
        int record = StartTask(id);
        if (record >= 0) TaskLatch[index] = 1;
        TaskValue[index] = (short)a; TaskValue2[index] = (short)b;
        if (record < 0) return;
        RecordWords[record, 2] = (short)c; RecordWords[record, 3] = 0;
    }

    /// <summary>
    /// task_start_latched_clear(id) (0xc4688c550ef369f4, slot 81, task 4): only while the task's latch is clear: starts
    /// it in the first free record (if one was free, sets the latch), clears <see cref="Slot81Counter"/> and var[9], and
    /// clears record halfwords +0x04..+0x0A. The routine also keeps a pointer to the record for its handler. The
    /// counter is slot 81's halfword 0x8014C72C, which the slot 81 toggle (0x8fc157a63f788f05, called there with task 7)
    /// clears too, so it is that slot's word rather than one of the per-task words.
    /// </summary>
    public void StartLatchedClear(FieldWorld world, int id)
    {
        int index = IdIndex(id);
        if (TaskLatch[index] != 0) return;
        int record = StartTask(id);
        if (record >= 0) TaskLatch[index] = 1;
        Slot81Counter = 0;
        world.Variables[9] = 0;
        if (record < 0) return;
        for (int word = 2; word <= 5; word++) RecordWords[record, word] = 0;
    }

    /// <summary>
    /// task_start_counted(id) (0x1d3326f2503e25b1, six launchers in slot 114 for tasks 2, 3, 8, 11, 12 and 14): starts
    /// the id in the first free record (no check that it runs) and, when one was free, clears the task's counter word.
    /// </summary>
    public void StartCounted(int id)
    {
        if (StartTask(id) >= 0) TaskCount2[IdIndex(id)] = 0;
    }

    /// <summary>
    /// task_toggle_values(id, a, b) (0xc39d567f03be85a0, slot 88, task 7): stops the id if it runs; otherwise starts it
    /// and, when a record was free, stores a and b as the task's value words. Script context: a is a script address
    /// (expression 0x15) and b is 0 or 1.
    /// </summary>
    public void ToggleWithValues(int id, int a, int b)
    {
        int running = FindTask(id);
        if (running >= 0) { Tasks[running] = 0; return; }
        if (StartTask(id) < 0) return;
        TaskValue[IdIndex(id)] = a; TaskValue2[IdIndex(id)] = b;
    }

    // ---- slot 66's actor entries (0x618bf649eed26543) ------------------------------------------------------------------

    /// <summary>Slot 66's three entries (8 bytes: actor id, a halfword and a value) read by its task 15's handler.</summary>
    public readonly short[] Slot66Actors = new short[3], Slot66Word2 = new short[3], Slot66Values = new short[3];

    /// <summary>
    /// slot66_add(task, actor, value) (0x618bf649eed26543): starts the task unless it runs (clearing the three entries'
    /// actors when a record was free), then puts the actor in the first free entry with +2 = 0 and the value (none free:
    /// nothing). Script context: task 15 with actors var[0..2] and values ±32 and ±64.
    /// </summary>
    public void AddSlot66Actor(int task, int actor, int value)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0) Array.Clear(Slot66Actors);
        int entry = Array.IndexOf(Slot66Actors, (short)0);
        if (entry < 0) return;
        Slot66Actors[entry] = (short)actor; Slot66Word2[entry] = 0; Slot66Values[entry] = (short)value;
    }

    /// <summary>
    /// task_toggle_cleared(id, words) (0x4669f92d7b49b6bd with 4 words, slot 65 task 9; 0x1cdb05dcac22addc with 2
    /// words, slots 26 and 45): stops the id if it runs; otherwise starts it in the first free record and clears that
    /// many record halfwords from +0x04. With no free record the retail routines still clear them through a null
    /// record pointer; here nothing happens.
    /// </summary>
    public void ToggleCleared(int id, int words)
    {
        int running = FindTask(id);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(id);
        if (record < 0) return;
        for (int word = 2; word < 2 + words; word++) RecordWords[record, word] = 0;
    }

    /// <summary>
    /// task_start_armed(id, value) (0x019dd1e95c0c6cfe, slot 50 task 6 with actors 178..182): starts the id in the first
    /// free record (no check that it runs) and, when one was free, stores the value, clears the counter and sets the
    /// second value word to 1.
    /// </summary>
    public void StartArmed(int id, int value)
    {
        if (StartTask(id) < 0) return;
        int index = IdIndex(id);
        TaskValue[index] = value; TaskCount2[index] = 0; TaskValue2[index] = 1;
    }

    /// <summary>Slot 73's 96 effect entries (12 bytes each); the launcher clears each entry's first halfword (its active word).</summary>
    public readonly short[] Slot73Active = new short[96];

    /// <summary>
    /// slot73_toggle(task, mode) (0x8c5e1898bb7aeae4, task 4 with mode 0 or 1): stops the task if it runs; otherwise,
    /// when a record is free, starts it, clears the 96 entries' active words and stores the mode as the task's value.
    /// Its handler is fingerprint 0xbb29b793a5ba5d18.
    /// </summary>
    public void ToggleSlot73(int task, int mode)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Array.Clear(Slot73Active);
        TaskValue[IdIndex(task)] = mode;
    }
}
