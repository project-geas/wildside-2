// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-R2 overlay state and task handlers (fingerprints ≡ 2 mod 5). Each launcher and handler was established by
/// reading its code (the user's allowed last resort, local disassembly of the slot routine only) and is written
/// independently. Where a launcher's handler lies in another partition, the launcher owns the state it fills here and
/// the handler reads it; overlay addresses are given for cross-reference.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- falling particles (slots 2, 24 and 85) -------------------------------------------------------------------------

    /// <summary>
    /// The 256 particles the falling-particle handlers (slot 2 task 1, slot 24 task 2, slot 85 task 2) animate, four
    /// halfwords each (slot 2: 0x801548A0): x (+0), z (+2), y (+4) and a state (+6, 0 free). The handlers spawn a particle
    /// in a free entry near the camera's focus, let it fall 20 per frame and change its state to 2 once y passes
    /// <see cref="ParticleGround"/>; that reading is the handler's, recorded here for the handler's binding.
    /// </summary>
    public readonly short[,] Particles = new short[ParticleCount, 4];
    public const int ParticleCount = 256;

    /// <summary>The particle launcher's second argument (slot 2: 0x8015489C): the height at which a falling particle changes state.</summary>
    public int ParticleGround;

    /// <summary>The particle launcher's third argument (slot 2: 0x80154898): the handlers test it for zero after a particle lands.</summary>
    public int ParticleLanding;

    /// <summary>
    /// The falling-particle launcher (0x20feaa3cf58da5d7; 24 sites in slots 2, 24 and 85): stores
    /// <paramref name="ground"/> in <see cref="ParticleGround"/> and <paramref name="landing"/> in
    /// <see cref="ParticleLanding"/> whatever happens. A negative <paramref name="task"/> stops the record running
    /// -task. Otherwise, unless the task already runs, it starts in the first free record (none: nothing) and every
    /// particle's four halfwords clear.
    /// </summary>
    public void StartParticles(int task, int ground, int landing)
    {
        ParticleGround = ground;
        ParticleLanding = landing;
        if (task < 0) { StopTask(-task); return; }
        if (FindTask(task) >= 0 || StartTask(task) < 0) return;
        Array.Clear(Particles);
    }

    // ---- slot 47's actor movers ------------------------------------------------------------------------------------------

    /// <summary>
    /// One of slot 47's 15 mover entries (20 bytes each at 0x801563D0), as its launcher fills it: the actor id (+0x00,
    /// 0 free), a direction 0..3 (+0x02), halfwords +0x04, +0x06 (a count that starts at -40), +0x08, +0x0A and +0x0C,
    /// and +0x0E (1). The task 16 handler (another partition's) moves the actor's model by the direction.
    /// </summary>
    public sealed class Slot47Mover
    {
        public short Actor, Direction, Word04, Word06, Word08, Word0A, Word0C, Word0E;
    }

    public const int Slot47MoverCount = 15;
    public readonly Slot47Mover[] Slot47Movers = CreateSlot47Movers();

    /// <summary>The overlay word at 0x80156500, which the mover launcher clears when it starts its task.</summary>
    public int Slot47MoverWord;

    private static Slot47Mover[] CreateSlot47Movers()
    {
        var movers = new Slot47Mover[Slot47MoverCount];
        for (int i = 0; i < movers.Length; i++) movers[i] = new Slot47Mover();
        return movers;
    }

    /// <summary>
    /// The slot 47 mover launcher (0x1b28b5d302e10871; 15 sites, task 16): unless the task runs it starts in the first
    /// free record, and then (only then) every entry's actor clears and <see cref="Slot47MoverWord"/> = 0. The first
    /// entry whose actor is 0 takes the actor, the direction and <paramref name="word08"/>, with +0x04, +0x0A and +0x0C
    /// = 0, +0x06 = -40 and +0x0E = 1; the looked-up actor's <see cref="FieldActor.Word4A"/> becomes 5 and its
    /// <see cref="FieldActor.Byte49"/> 0. No free entry: nothing more.
    /// </summary>
    public void StartSlot47Mover(FieldWorld world, int task, int actor, int direction, int word08)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
        {
            foreach (var mover in Slot47Movers) mover.Actor = 0;
            Slot47MoverWord = 0;
        }
        var free = Array.Find(Slot47Movers, mover => mover.Actor == 0);
        if (free is null) return;
        free.Actor = (short)actor; free.Direction = (short)direction; free.Word04 = 0; free.Word06 = -40;
        free.Word08 = (short)word08; free.Word0A = 0; free.Word0C = 0; free.Word0E = 1;
        var entry = world.Actor(actor);
        entry.Word4A = 5;
        entry.Byte49 = 0;
    }

    // ---- slot 66's task 13 table -----------------------------------------------------------------------------------------

    /// <summary>Slot 66's task 13 globals (0x80155280, 0x80155284, 0x80155288), which its launcher sets by the story mark.</summary>
    public int Slot66Mode, Slot66Word, Slot66Size;

    /// <summary>Slot 66's task 13 table (0x80155200): 16 pairs of words, each (scale / 16 · i, 0xA000) when the launcher fills it.</summary>
    public readonly (int Offset, int Word)[] Slot66Table = new (int, int)[16];

    /// <summary>
    /// The slot 66 launcher (0xaa7e025b12f8c834; 12 sites, task 13): stops the task when it runs. Otherwise it starts it
    /// in the first free record (none: nothing) and, by scenario 0's second progress halfword (G+0x18, signed): 1296
    /// sets mode 0, size 64 and a scale of 4096; 1299 mode 1, size 64, scale 4096; 1302 mode 2, size 96, scale 8192;
    /// <see cref="Slot66Word"/> = 0 in every case. Then entry i of <see cref="Slot66Table"/> = ((scale / 16) · i,
    /// 0xA000). Any other mark leaves the scale register as the caller had it, which is not established, so it faults.
    /// </summary>
    public void ToggleSlot66Table(FieldWorld world, int task)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = 0; return; }
        if (StartTask(task) < 0) return;
        int scale;
        switch ((short)world.ScenarioProgress[0].Second)
        {
            case 1296: Slot66Mode = 0; Slot66Size = 64; scale = 4096; break;
            case 1299: Slot66Mode = 1; Slot66Size = 64; scale = 4096; break;
            case 1302: Slot66Mode = 2; Slot66Size = 96; scale = 8192; break;
            case var mark: throw new InvalidOperationException($"slot 66's task 13 launcher runs on story mark {mark}, which leaves its scale unset");
        }
        Slot66Word = 0;
        for (int i = 0; i < Slot66Table.Length; i++) Slot66Table[i] = (scale / 16 * i, 0xA000);
    }

    // ---- slot 3's camera glide -----------------------------------------------------------------------------------------

    /// <summary>
    /// The glide's step per frame (0x80157578, +4, +8: the camera focus target's x, y and z, in field units) and its
    /// mode (+0x0C, s16): 0 follows the actor, otherwise the glide ends after its frames.
    /// </summary>
    public int GlideStepX, GlideStepY, GlideStepZ;
    public short GlideMode;

    /// <summary>
    /// The slot 3 glide launcher (0x4eb01062b9cca4d3; 9 sites, task 12): stops the task when it runs. Otherwise it starts
    /// it in the first free record; the record's +0x0A = <paramref name="frames"/>, +0x0C = 0 and +0x0E =
    /// <paramref name="actor"/> (with no free record retail writes them past the table, which is not modelled);
    /// <see cref="GlideMode"/> = <paramref name="mode"/> and the step is (the actor's position - the focus target) /
    /// frames per axis, toward zero, with frames taken as 16 bits. Actor -1 is the leader here.
    /// </summary>
    public void ToggleGlide(FieldWorld world, int task, int actor, int frames, int mode)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = 0; return; }
        record = StartTask(task);
        var at = actor == -1 ? world.Leader.Position : world.Actor(actor).Position;
        if (record >= 0)
        {
            RecordWords[record, 5] = (short)frames; RecordWords[record, 6] = 0; RecordWords[record, 7] = (short)actor;
        }
        GlideMode = (short)mode;
        var focus = world.Camera.FocusTarget;
        GlideStepX = (at.X - focus.X) / (short)frames;
        GlideStepY = (at.Y - focus.Y) / (short)frames;
        GlideStepZ = (at.Z - focus.Z) / (short)frames;
    }

    /// <summary>
    /// The glide handler (slot 3 task 12). It looks the record's actor (+0x0E) up in the table, so -1 names entry 0 here.
    /// In mode 0 the step is computed again from that actor every frame and added to the focus target, and the task
    /// never ends: the focus closes 1/frames of the distance per frame. Otherwise, while the count (+0x0C) is below the
    /// frames (+0x0A), the step is added and the count grows; at the end the task ends and var[0] = 0.
    /// </summary>
    [FieldTaskHandler("camera.glide", 0x13fa8788a478e865ul)]
    internal bool GlideHandler(FieldWorld world, int record)
    {
        var at = world.Actor(RecordWords[record, 7]).Position;
        var focus = world.Camera.FocusTarget;
        if (GlideMode == 0)
        {
            short frames = RecordWords[record, 5];
            GlideStepX = (at.X - focus.X) / frames;
            GlideStepY = (at.Y - focus.Y) / frames;
            GlideStepZ = (at.Z - focus.Z) / frames;
        }
        else if (RecordWords[record, 6] >= RecordWords[record, 5])
        {
            Tasks[record] = 0;
            world.Variables[0] = 0;
            return false;
        }
        else RecordWords[record, 6]++;
        focus.Set(focus.X + GlideStepX, focus.Y + GlideStepY, focus.Z + GlideStepZ);
        return true;
    }

    // ---- slot 3's level ramp ---------------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 3's task 14 globals (0x801574B8): the record the launcher started (+0x00, s16), a level (+0x04; 0x1FE00 is
    /// 255 in 1/512ths), its step per frame (+0x08) and a frame count (+0x0C, s16). The handler is another partition's.
    /// </summary>
    public short RampRecord, RampHold;
    public int RampLevel, RampStep;

    /// <summary>
    /// The slot 3 ramp launcher (0x7e313eb3fd6c696e; 8 sites, task 14): stops the task when it runs. Otherwise it starts
    /// it in the first free record (storing the record's index in <see cref="RampRecord"/>); with no free record retail
    /// writes the record words past the table, which is not modelled. <see cref="RampLevel"/> = 0x1FE00 when
    /// <paramref name="rising"/> is 0, else 0; <see cref="RampStep"/> = 0x1FE00 / (s16)<paramref name="frames"/>
    /// (frames 0, which a script passes, gives the hardware's quotient -1). A hold of -1 (as 16 bits) stores
    /// <see cref="RampHold"/> = frames and record +0x04 = 0; another stores the hold and +0x04 = frames - hold. Then
    /// +0x06 = frames and +0x08 = rising.
    /// </summary>
    public void ToggleRamp(int task, int rising, int frames, int hold)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = 0; return; }
        record = StartTask(task);
        if (record >= 0) RampRecord = (short)record;
        RampLevel = rising == 0 ? 0x1FE00 : 0;
        RampStep = (short)frames == 0 ? -1 : 0x1FE00 / (short)frames;
        int start;
        if ((short)hold == -1) { RampHold = (short)frames; start = 0; }
        else { RampHold = (short)hold; start = frames - hold; }
        if (record < 0) return;
        RecordWords[record, 2] = (short)start; RecordWords[record, 3] = (short)frames; RecordWords[record, 4] = (short)rising;
    }
}

public sealed partial class FieldOverlay
{
    // ---- an actor-anchored effect (slots 17 and 61) ----------------------------------------------------------------------

    /// <summary>
    /// The anchored effect's globals (slot 17: 0x80159BAC, 0x80159BB0 and halfwords from 0x80159BB8): a counter the
    /// launcher clears, the actor the handler looks up, and an offset (script units) the handler adds to the actor's
    /// position in whole units before it projects the point. The handlers (slot 17 task 8, slot 61 task 20) are another
    /// partition's.
    /// </summary>
    public int AnchorCounter, AnchorActor;
    public short AnchorX, AnchorY, AnchorZ;

    /// <summary>
    /// The anchored effect launcher (0x5fe8750e9ad0f7b4; 8 sites in slots 17 and 61): stops the task when it runs.
    /// Otherwise, when a record is free, it starts the task and sets <see cref="AnchorCounter"/> = 0, the actor and the
    /// offset; with no free record nothing changes.
    /// </summary>
    public void ToggleAnchor(int task, int actor, int x, int y, int z)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = 0; return; }
        if (StartTask(task) < 0) return;
        AnchorCounter = 0; AnchorActor = actor;
        AnchorX = (short)x; AnchorY = (short)y; AnchorZ = (short)z;
    }

    // ---- slot 58's spinners ----------------------------------------------------------------------------------------------

    /// <summary>
    /// One of slot 58's four spinner entries (12 bytes at 0x801560E0): in use (+0x00), the actor (+0x02), an angle
    /// (+0x04), a phase (+0x06), a count (+0x08) and the signed step the launcher chooses (+0x0A). The task 3 handler,
    /// another partition's, turns the actor by them.
    /// </summary>
    public sealed class Spinner
    {
        public short Live, Actor, Angle, Phase, Count, Step;
    }

    public readonly Spinner[] Spinners = [new(), new(), new(), new()];

    /// <summary>
    /// The slot 58 spinner launcher (0x2771c8f2ae0603a0; 8 sites, task 3, actors 75..78): unless the task runs, it starts
    /// in the first free record (none: no start) and the four entries are freed either way. The first free entry then
    /// takes the actor with angle, phase and count 0 and a step of +<paramref name="speed"/> or -speed: with A = the
    /// actor's x below the leader's and B = its z below the leader's (whole units, positions divided by 256 toward
    /// zero), the step is +speed when <paramref name="crosswise"/> is 0 and A equals B, or when crosswise is not 0 and A
    /// differs from B; otherwise -speed. No free entry: nothing.
    /// </summary>
    public void StartSpinner(FieldWorld world, int task, int actor, int speed, int crosswise)
    {
        var entry = world.Actor(actor);
        if (FindTask(task) < 0)
        {
            StartTask(task);
            foreach (var spinner in Spinners) spinner.Live = 0;
        }
        var free = Array.Find(Spinners, spinner => spinner.Live == 0);
        if (free is null) return;
        free.Live = 1; free.Actor = (short)actor; free.Angle = 0; free.Phase = 0; free.Count = 0;
        var leader = world.Leader.Position;
        bool west = entry.Position.X / 256 < leader.X / 256, north = entry.Position.Z / 256 < leader.Z / 256;
        free.Step = (short)((crosswise == 0) == (west == north) ? speed : -speed);
    }

    // ---- slot 26's groups ------------------------------------------------------------------------------------------------

    /// <summary>
    /// The slot 26 group release (0xd81c05327eeac4d9; 7 sites): every one of the two <see cref="Slot26Groups"/> whose
    /// value equals <paramref name="value"/> (as 16 bits) gets value -1 and its seven marks cleared; the count of groups
    /// in use is not changed. The routine returns 0.
    /// </summary>
    public int ReleaseSlot26Group(int value)
    {
        foreach (var group in Slot26Groups)
        {
            if (group.Value != (short)value) continue;
            group.Value = -1;
            Array.Clear(group.Marks);
        }
        return 0;
    }

    // ---- slot 31's sixteen bars ------------------------------------------------------------------------------------------

    /// <summary>One of slot 31's 16 entries (12 bytes at 0x80157698): six halfwords the launcher fills by its mode.</summary>
    public sealed class Slot31Entry
    {
        public short Word0, Word2, Word4, Word6, Word8, WordA;
    }

    public readonly Slot31Entry[] Slot31Entries = CreateSlot31Entries();

    /// <summary>Slot 31's task 14 mode (0x80157A84) and the halfword after it (0x80157A86), which the launcher clears.</summary>
    public short Slot31Mode, Slot31Word;

    private static Slot31Entry[] CreateSlot31Entries()
    {
        var entries = new Slot31Entry[16];
        for (int i = 0; i < entries.Length; i++) entries[i] = new Slot31Entry();
        return entries;
    }

    /// <summary>
    /// The slot 31 launcher (0x99c5410820798747; 6 sites, task 14, modes 0 and 2): stops the task when it runs and does
    /// nothing else. Otherwise it starts the task in the first free record with +0x0A, +0x0C and +0x0E = 0 (with no free
    /// record retail writes them past the table, which is not modelled), stores the mode, clears
    /// <see cref="Slot31Word"/>, and fills the 16 entries by the mode: 0 gives entry i (255, 256 · i, 255 / 15, 0, 0, 7);
    /// 1 sets <see cref="FieldWorld.ServiceByte7C"/> to 51 and, like 2, gives (0, 0, 0, 0, 0, 9 + i / 8); any other
    /// mode leaves them.
    /// </summary>
    public void ToggleSlot31(FieldWorld world, int task, int mode)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = 0; return; }
        record = StartTask(task);
        if (record >= 0) { RecordWords[record, 5] = 0; RecordWords[record, 6] = 0; RecordWords[record, 7] = 0; }
        Slot31Mode = (short)mode;
        Slot31Word = 0;
        switch (Slot31Mode)
        {
            case 0:
                for (int i = 0; i < Slot31Entries.Length; i++)
                {
                    var entry = Slot31Entries[i];
                    entry.Word0 = 255; entry.Word2 = (short)(i << 8); entry.Word4 = (short)(entry.Word0 / 15);
                    entry.Word6 = 0; entry.Word8 = 0; entry.WordA = 7;
                }
                break;
            case 1:
            case 2:
                if (Slot31Mode == 1) world.ServiceByte7C = 51;
                for (int i = 0; i < Slot31Entries.Length; i++)
                {
                    var entry = Slot31Entries[i];
                    entry.Word0 = entry.Word2 = entry.Word4 = entry.Word6 = entry.Word8 = 0;
                    entry.WordA = (short)((i >> 3) + 9);
                }
                break;
        }
    }

    // ---- slot 40's actor task --------------------------------------------------------------------------------------------

    /// <summary>Slot 40's task 16 globals: the actor (0x80154CAA) and a count that starts at 16 (0x80154CA8).</summary>
    public short Slot40Actor, Slot40Count;

    /// <summary>
    /// The slot 40 launcher (0x522d8e73bbfd8fbe; 6 sites, task 16, actor 88): stops the task when it runs. Otherwise it
    /// starts it in the first free record, with record +0x04 = 0 (no free record: no start); either way the actor's
    /// <see cref="FieldActor.Byte48"/> clears, <see cref="Slot40Actor"/> takes the actor and <see cref="Slot40Count"/> 16.
    /// </summary>
    public void ToggleSlot40Actor(FieldWorld world, int task, int actor)
    {
        var entry = world.Actor(actor);
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = 0; return; }
        record = StartTask(task);
        entry.Byte48 = 0;
        Slot40Actor = (short)actor; Slot40Count = 16;
        if (record >= 0) RecordWords[record, 2] = 0;
    }

    // ---- slot 2 and 27 data channels -------------------------------------------------------------------------------------

    /// <summary>
    /// One of the four channels (16 bytes each; slot 2: 0x80154818) the channel launcher fills for the task 13 handler
    /// of slot 2 and task 22 of slot 27 (another partition's): three words (+0x00, +0x04, +0x08) that all take a script
    /// data address, bytes +0x0C and +0x0D, and +0x0E, 1 while the channel is in use.
    /// </summary>
    public sealed class DataChannel
    {
        public int Word0, Word4, Word8;
        public byte Byte12, Byte13;
        public short Live;
    }

    public readonly DataChannel[] DataChannels = [new(), new(), new(), new()];

    /// <summary>
    /// The channel launcher (0x491056a578e596f3; 4 sites in slots 2 and 27): unless the task runs, it starts in the first
    /// free record and then (only then) every channel's +0x0E clears. Channel <paramref name="channel"/> (any number:
    /// retail indexes past the four without a check, which faults here) then, for a non-zero script data address
    /// (expression 0x15, kept as its u16 value), takes it in its three words with +0x0C and +0x0D = 0 and +0x0E = 1;
    /// address 0 only clears its +0x0E.
    /// </summary>
    public void SetDataChannel(int task, int channel, int address)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var each in DataChannels) each.Live = 0;
        if (channel < 0 || channel >= DataChannels.Length)
            throw new InvalidOperationException($"data channel {channel} lies outside the four");
        var target = DataChannels[channel];
        if (address == 0) { target.Live = 0; return; }
        target.Live = 1; target.Word8 = target.Word4 = target.Word0 = address; target.Byte13 = 0; target.Byte12 = 0;
    }

    // ---- slot 17's actor task ----------------------------------------------------------------------------------------------

    /// <summary>Slot 17's task 6 globals (0x80159DD8, 0x80159DDC, 0x80159DE0): the actor, a word the launcher clears and the actor's height in whole units.</summary>
    public int Slot17Actor, Slot17Word, Slot17Height;

    /// <summary>
    /// The slot 17 launcher (0x920ccea43aff25cc; 4 sites, task 6, actor 104): when the task runs its record's id becomes
    /// -task (the handler then runs as task |id|, the same handler, and sees the negative id). Otherwise, when a record
    /// is free, it starts the task, stores the actor, clears <see cref="Slot17Word"/>, stores the actor's y divided by
    /// 256 toward zero, and clears <see cref="FieldActor.MotionWord20"/> of the actor's motion player.
    /// </summary>
    public void StartSlot17Actor(FieldWorld world, int task, int actor)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = (short)-task; return; }
        if (StartTask(task) < 0) return;
        Slot17Actor = actor; Slot17Word = 0;
        Slot17Height = world.Actor(actor).Position.Y / 256;
        world.Actor(Slot17Actor).MotionWord20 = 0;
    }

    // ---- slot 28's three actors and emitters -------------------------------------------------------------------------------

    /// <summary>Slot 28's three actor entries (84 bytes apart from 0x80151C84): the actor id (+0), a halfword (+2) and a byte (+6).</summary>
    public readonly (short Actor, short Word2, byte Byte6)[] Slot28Actors = new (short, short, byte)[3];

    /// <summary>Slot 28's three emitter blocks (1,460 bytes apart from 0x80152B38): halfwords +0, +4, +6 and +8, bytes +0x0A and +0x0B.</summary>
    public readonly (short Word0, short Word4, short Word6, short Word8, byte Byte10, byte Byte11)[] Slot28Emitters = new (short, short, short, short, byte, byte)[3];

    /// <summary>
    /// The slot 28 launcher (0x46b18bf99ec6de4a; 4 sites, task 2): stops the task when it
    /// runs. Otherwise, when a record is free, it starts the task; the actor entries become actors 50, 53 and 56 with
    /// +2 and +6 cleared, and the emitters (106, 122, 2), (423, 335, 64) and (435, 271, 16) as (+0, +4, n) with +6 = 10,
    /// +8 = n, +0x0A = n and +0x0B = 0. With no free record nothing changes.
    /// </summary>
    public void ToggleSlot28(int task)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot28Actors[0] = (50, 0, 0); Slot28Actors[1] = (53, 0, 0); Slot28Actors[2] = (56, 0, 0);
        Slot28Emitters[0] = (106, 122, 10, 2, 2, 0);
        Slot28Emitters[1] = (423, 335, 10, 64, 64, 0);
        Slot28Emitters[2] = (435, 271, 10, 16, 16, 0);
    }

    // ---- slot 34's contact word ----------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 34's overlay word at 0x8015371C: the slot's task 3 handler (another partition's) stores the id byte of an
    /// actor there, or 0. Routine 0x41cac2798d81f677 (4 sites) returns it.
    /// </summary>
    public int Slot34Contact;

    // ---- slot 43's table -----------------------------------------------------------------------------------------------

    /// <summary>Slot 43's 20 entries (18 bytes each at 0x80156E88): the halfword at +0 of each, which its launcher clears.</summary>
    public readonly short[] Slot43Entries = new short[20];

    /// <summary>
    /// The slot 43 launcher (0x75b01d00851a5060; 4 sites, task 12): stops the task when it runs. Otherwise, when a record
    /// is free, it starts the task, clears the 20 entries' first halfword and stores the value in record +0x04.
    /// </summary>
    public void ToggleSlot43(int task, int value)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = 0; return; }
        record = StartTask(task);
        if (record < 0) return;
        Array.Clear(Slot43Entries);
        RecordWords[record, 2] = (short)value;
    }

    // ---- slot 73's table -----------------------------------------------------------------------------------------------

    /// <summary>Slot 73's 32 entries (12 bytes each at 0x8014ACD0, their first halfword) and the word at 0x8014B2D0.</summary>
    public readonly short[] Slot73Task5Entries = new short[32];
    public int Slot73Task5Value;

    /// <summary>
    /// The slot 73 launcher (0x8e5fb97d1f9e3f35; 4 sites, task 5): stops the task when it runs. Otherwise, when a record
    /// is free, it starts the task, clears the 32 entries' first halfword and stores the value in <see cref="Slot73Task5Value"/>.
    /// </summary>
    public void ToggleSlot73Task5(int task, int value)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = 0; return; }
        if (StartTask(task) < 0) return;
        Array.Clear(Slot73Task5Entries);
        Slot73Task5Value = value;
    }
}

public sealed partial class FieldActor
{
    /// <summary>Motion player +0x20 (s16): slot 17's task 6 launcher clears it. Its meaning is not established.</summary>
    public short MotionWord20;
}

public sealed partial class FieldWorld
{
    /// <summary>
    /// Slot 49's party reset (0xf4bcac857bb86c0f; 4 sites): scenario <paramref name="scenario"/>'s first party place and
    /// its leader byte become -1. Then the first scenario whose first party place is not -1 is returned. When all four
    /// are -1, every party place and leader becomes -1, scenario 0's second progress halfword (G+0x18) 833, its first
    /// party place and leader 0, flag 1089 clears, and the routine returns -1. The bytes are stored directly (no
    /// change of <see cref="PartyRevision"/>).
    /// </summary>
    public int ResetSlot49Party(int scenario)
    {
        PartyMembers[scenario * PartySize] = -1;
        PartyLeaders[scenario] = -1;
        for (int s = 0; s < Scenarios; s++)
            if (PartyMembers[s * PartySize] != -1) return s;
        Array.Fill(PartyMembers, (sbyte)-1);
        Array.Fill(PartyLeaders, -1);
        ScenarioProgress[0].Second = 833;
        PartyMembers[0] = 0;
        PartyLeaders[0] = 0;
        Flags[1089] = 0;
        return -1;
    }
}

public sealed partial class FieldWorld
{
    /// <summary>
    /// Halfwords +0x00 and +0x02 of the block the field state (G+0x818) points to at +0x78 (the block that holds
    /// <see cref="FieldPending"/>). Slot 59's routine 0x01dc055435226586 tests them; who writes them is not established.
    /// </summary>
    public short FieldBlock78Word00, FieldBlock78Word02;

    /// <summary>Slot 59's test (0x01dc055435226586, 16 sites): 1 when <see cref="FieldBlock78Word02"/> is 14 and <see cref="FieldBlock78Word00"/> is not 0, otherwise 0.</summary>
    public int FieldBlock78Is14() => FieldBlock78Word02 == 14 && FieldBlock78Word00 != 0 ? 1 : 0;

    /// <summary>
    /// Halfwords +0x28, +0x2A, +0x2C and +0x2E of the leader's record (the block G+0x810 points to) and the four
    /// halfwords at G+0x81C..+0x822, which routine 0x310b6da4bf38a1f6 writes with the same values, and +0x16 of the
    /// leader's record, which it copies for -1. Their meanings are not established.
    /// </summary>
    public readonly short[] LeaderWords28 = new short[4], GameWords81C = new short[4];
    public short LeaderWord16;

    /// <summary>
    /// Routine 0x310b6da4bf38a1f6 (3 sites in slots 4 and 96) with (first, second, a, b, c, d): the leader's +0x28,
    /// +0x2A, +0x2C and G+0x81C, +0x81E, +0x820 take a, b and c; +0x2E and G+0x822 take d &amp; 0x7F, or for d = -1 the
    /// leader's +0x16; then <see cref="MarkScenario"/>(first, second). Its value is an address and not meaningful.
    /// </summary>
    public void MarkWithLeaderWords(int first, int second, int a, int b, int c, int d)
    {
        short last = d == -1 ? LeaderWord16 : (short)(d & 0x7F);
        LeaderWords28[0] = GameWords81C[0] = (short)a;
        LeaderWords28[1] = GameWords81C[1] = (short)b;
        LeaderWords28[2] = GameWords81C[2] = (short)c;
        LeaderWords28[3] = GameWords81C[3] = last;
        MarkScenario(first, second);
    }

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
    /// Slot 86's task 11 globals (0x80151518, 0x8015151C, 0x80151520) and two halfwords of the block at 0x80151860 (+8,
    /// +0x0A); the handler is another partition's.
    /// </summary>
    public int Slot86Word0, Slot86Word4, Slot86Word8;
    public short Slot86Block8, Slot86BlockA;

    /// <summary>
    /// The slot 86 toggle (0x2aab68935ce7bb35; 3 sites, task 11). A running task stops; then bit 0x800 of
    /// <see cref="FieldMode"/> clears, the camera's <see cref="FieldCamera.ByteB7"/> clears and the three globals become
    /// 0. Otherwise, when a record is free, the task starts with record +0x04 = 0, the block's +8 and +0x0A clear and the
    /// globals become 1, 2 and 2; with no free record nothing changes.
    /// </summary>
    public void ToggleSlot86(int task)
    {
        int record = Overlay.FindTask(task);
        if (record >= 0)
        {
            Overlay.Tasks[record] = 0;
            FieldMode &= ~0x800u;
            Camera.ByteB7 = 0;
            Slot86Word0 = Slot86Word4 = Slot86Word8 = 0;
            return;
        }
        record = Overlay.StartTask(task);
        if (record < 0) return;
        Slot86Block8 = 0; Slot86BlockA = 0;
        Slot86Word0 = 1; Slot86Word4 = 2; Slot86Word8 = 2;
        Overlay.RecordWords[record, 2] = 0;
    }
}

public sealed partial class FieldCamera
{
    /// <summary>+0xB7 (byte): slot 86's toggle clears it when it stops its task. Its meaning is not established.</summary>
    public byte ByteB7;
}

public sealed partial class FieldOverlay
{
    /// <summary>Slot 97's task 9 mode (0x80151CC0, s16).</summary>
    public short Slot97Mode;

    /// <summary>
    /// The slot 97 launcher (0x1d15db3bc4d01351; 3 sites, task 9, modes 0 and 1): stops the task when it runs. Otherwise
    /// it starts it in the first free record and stores the mode; for mode 0 or 1 the record's +0x04, +0x06 and +0x08
    /// clear. With no free record retail writes those past the table, which is not modelled; the mode is still stored.
    /// </summary>
    public void ToggleSlot97Mode(int task, int mode)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = 0; return; }
        record = StartTask(task);
        Slot97Mode = (short)mode;
        if (record >= 0 && Slot97Mode is 0 or 1) { RecordWords[record, 2] = 0; RecordWords[record, 3] = 0; RecordWords[record, 4] = 0; }
    }

    /// <summary>Words +0x14 and +0x18 of each 80-byte object entry (next to <see cref="ObjectFlags"/>); slot 97's task 9 handler moves them.</summary>
    public readonly int[] ObjectWord14 = new int[ObjectCount], ObjectWord18 = new int[ObjectCount];

    /// <summary>Bytes +0x47, +0x48 and +0x49 of each object entry, which slot 97's task 9 handler ramps together.</summary>
    public readonly byte[,] ObjectBytes47 = new byte[ObjectCount, 3];

    /// <summary>
    /// Slot 97's task 9 handler (0xd014206b80c8c72b), by <see cref="Slot97Mode"/>, over its record's phase (+0x04) and
    /// counters (+0x06, +0x08). Mode 0: phase 0 waits until +0x08 passes 120, then for 64 frames lowers object 2's
    /// three bytes +0x47..+0x49 by 2, then shows object 1, hides object 2 and goes to phase 1 with both counters 0; phase
    /// 1 waits until +0x08 passes 60, then for 64 frames raises object 1's three bytes by 1 and adds 1024 to object 0's
    /// +0x18 while that is below -38400, then goes to phase 2; phase 2 adds 128 to object 1's +0x14 and 32 to object 0's
    /// for 449 frames, then goes to phase 3, which does nothing. Mode 1: object 0's +0x18 grows by 2048 for 193 frames,
    /// then the task ends. Any other mode does nothing.
    /// </summary>
    [FieldTaskHandler("slot97.object_ramp", 0xd014206b80c8c72bul)]
    internal bool Slot97ObjectRampHandler(FieldWorld world, int record)
    {
        if (Slot97Mode == 1)
        {
            if (RecordWords[record, 3] >= 193) { Tasks[record] = 0; return false; }
            ObjectWord18[0] += 2048;
            RecordWords[record, 3]++;
            return true;
        }
        if (Slot97Mode != 0) return true;
        switch (RecordWords[record, 2])
        {
            case 0:
                if (RecordWords[record, 4] < 121) { RecordWords[record, 4]++; return true; }
                if (RecordWords[record, 3] >= 64)
                {
                    RecordWords[record, 2]++; RecordWords[record, 4] = 0; RecordWords[record, 3] = 0;
                    ShowObject(1, true); ShowObject(2, false);
                    return true;
                }
                for (int i = 0; i < 3; i++) ObjectBytes47[2, i] -= 2;
                RecordWords[record, 3]++;
                return true;
            case 1:
                if (RecordWords[record, 4] < 61) { RecordWords[record, 4]++; return true; }
                if (RecordWords[record, 3] >= 64) { RecordWords[record, 2]++; RecordWords[record, 3] = 0; RecordWords[record, 4] = 0; return true; }
                for (int i = 0; i < 3; i++) ObjectBytes47[1, i] += 1;
                RecordWords[record, 3]++;
                if (ObjectWord18[0] < -38400) ObjectWord18[0] += 1024;
                return true;
            case 2:
                if (RecordWords[record, 3] >= 449) { RecordWords[record, 2]++; RecordWords[record, 3] = 0; return true; }
                ObjectWord14[1] += 128; ObjectWord14[0] += 32;
                RecordWords[record, 3]++;
                return true;
            default:
                return true;
        }
    }
}
