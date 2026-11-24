// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-R1 slot-specific task launchers and their handlers (fingerprints that are 1 mod 5), with the overlay
/// state they share. Each was established by reading the routines' code in the installed slots (the user's allowed last
/// resort) and is written independently.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- slots 3, 4, 26 and 41: ambient sounds (launcher 0x36a04ac0a707547b, handler 0xd36270c3fdb09a5c) ---------------

    /// <summary>One of the four 16-byte ambient sound entries: active (+0, signed byte), the choices (+4, a script address
    /// whose bytes are sound numbers) and their count (+8), the interval (+10), the frames left (+12) and the timer (+14).</summary>
    public sealed class AmbientSound
    {
        public sbyte Active, Choices;
        public int Sounds;
        public short Interval, FramesLeft, Timer;
    }

    public readonly AmbientSound[] AmbientSounds = [new(), new(), new(), new()];
    /// <summary>The overlay word counting the ambient entries in use.</summary>
    public int AmbientSoundCount;

    /// <summary>
    /// ambient_sound(task, data, interval, frames) (0x36a04ac0a707547b), 5 sites in slots 3, 4 and 26: when no entry is
    /// in use, starts the task in the first free record (no check that it runs; none free: no task) and clears the four
    /// entries' active bytes; then, while fewer than five are in use, fills the next entry: active, the choices at
    /// data + 1 and their count (the byte at data), the interval and the frames, the timer 0. The retail routine accepts
    /// a fifth entry, which lies past the four the handler reads; that faults here.
    /// </summary>
    public void AddAmbientSound(EventSlot slot, int task, int data, int interval, int frames)
    {
        if (AmbientSoundCount == 0 && StartTask(task) >= 0)
            foreach (var entry in AmbientSounds) entry.Active = 0;
        if (AmbientSoundCount >= 5) return;
        if (AmbientSoundCount >= AmbientSounds.Length) throw new InvalidOperationException("a fifth ambient sound lies past the four entries");
        var sound = AmbientSounds[AmbientSoundCount];
        sound.Sounds = data + 1;
        sound.Choices = (sbyte)DataByteOf(slot, data, 0);
        sound.Active = 1;
        sound.Interval = (short)interval; sound.FramesLeft = (short)frames; sound.Timer = 0;
        AmbientSoundCount++;
    }

    /// <summary>The byte at <paramref name="index"/> bytes into the data a script address (expression 0x15) names in <paramref name="slot"/>.</summary>
    internal static byte DataByteOf(EventSlot slot, int address, int index)
    {
        int offset = EventSlot.OffsetOf((ushort)address) + index;
        if (offset < EventSlot.ScriptStart || offset >= slot.ValidLength)
            throw new InvalidOperationException($"data at {address:X4}+{index} lies outside slot {slot.Index}'s valid image");
        return slot.Image.Span[offset];
    }

    /// <summary>
    /// The ambient sound handler (slots 3, 4, 26 and 41). For each active entry: with no frames left it becomes inactive
    /// and the count falls, and when the count reaches 0 the task ends; otherwise, when the timer has reached the
    /// interval, a random one of its choices (random(count)) is requested (<see cref="FieldWorld.ServiceByte7C"/>) and the
    /// timer restarts, else the timer counts; then the frames left fall by one.
    /// </summary>
    [FieldTaskHandler("ambient.sounds", 0xd36270c3fdb09a5cul)]
    internal bool AmbientSoundHandler(FieldWorld world, int record)
    {
        var slot = RunningSlot ?? throw new InvalidOperationException("the ambient sound handler runs outside RunTasks");
        bool running = true;
        foreach (var sound in AmbientSounds)
        {
            if (sound.Active == 0) continue;
            if (sound.FramesLeft <= 0)
            {
                sound.Active = 0;
                if (--AmbientSoundCount == 0) running = false;
                continue;
            }
            if (sound.Timer < sound.Interval) sound.Timer++;
            else
            {
                if (sound.Choices == 0) throw new InvalidOperationException("an ambient sound with no choices divides by zero");
                world.ServiceByte7C = DataByteOf(slot, sound.Sounds, world.NextRandom(0x8000) % sound.Choices);
                sound.Timer = 0;
            }
            sound.FramesLeft--;
        }
        return running;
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

    // ---- slot 85: lightning (launcher 0x85ac18766dfe3841, handler 0x36636a319656e657) -----------------------------------

    /// <summary>The lightning's overlay globals: the flashes of this burst, the flash being drawn and the frames a flash lasts.</summary>
    public short LightningFlashes, LightningFlash, LightningLength;

    /// <summary>The record words of the lightning task: the wait (+4), the flashes (+6), the flash frame (+8), a 16-frame cycle (+10) and the thunder timer (+12).</summary>
    public const int LightningWaitWord = 2, LightningFlashesWord = 3, LightningFrameWord = 4, LightningCycleWord = 5, LightningThunderWord = 6;

    /// <summary>
    /// lightning_toggle(task) (0x85ac18766dfe3841), 8 sites in slot 85: the service block's three channels
    /// (<see cref="FieldWorld.Level9C"/>, <see cref="FieldWorld.Block9C0A"/>, <see cref="FieldWorld.Block9C0E"/>) become
    /// 128 either way. A running task stops. Otherwise the task starts in the first free record and a burst is drawn: a
    /// wait of random(256) + 128 frames, random(3) + 2 flashes (also <see cref="LightningFlashes"/>), the first flash,
    /// flashes of random(4) + 2 frames; the record's cycle, timer and +0x0E 0 (its flash frame is left as it was). With no free record the retail
    /// routine writes the record words through a null pointer, which is not modelled.
    /// </summary>
    public void ToggleLightning(FieldWorld world, int task)
    {
        world.Level9C = 128; world.Block9C0A = 128; world.Block9C0E = 128;
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        short wait = (short)(world.NextRandom(256) + 128);
        LightningFlash = 0;
        LightningFlashes = (short)(world.NextRandom(3) + 2);
        LightningLength = (short)(world.NextRandom(4) + 2);
        if (record < 0) return;
        RecordWords[record, LightningWaitWord] = wait;
        RecordWords[record, LightningFlashesWord] = LightningFlashes;
        RecordWords[record, LightningCycleWord] = 0; RecordWords[record, LightningThunderWord] = 0; RecordWords[record, 7] = 0;
    }

    /// <summary>
    /// The lightning handler (slot 85): the cycle counts down from 16 and the thunder timer to 0. While the wait lasts it
    /// counts down. Then, when the thunder timer is 0, sound 46 is requested (byte +1 of the request block,
    /// <see cref="FieldWorld.ServiceByte7C1"/>) and the timer becomes 64. While flashes remain, the current flash holds
    /// the three channels at 255 for its frames, then puts them back to 128 and moves to the next; after the last a new
    /// burst is drawn as by <see cref="ToggleLightning"/>. The task never ends itself.
    /// </summary>
    [FieldTaskHandler("slot85.lightning", 0x36636a319656e657ul)]
    internal bool LightningHandler(FieldWorld world, int record)
    {
        short cycle = RecordWords[record, LightningCycleWord];
        RecordWords[record, LightningCycleWord] = cycle == 0 ? (short)16 : (short)(cycle - 1);
        if (RecordWords[record, LightningThunderWord] != 0) RecordWords[record, LightningThunderWord]--;
        if (RecordWords[record, LightningWaitWord] > 0) { RecordWords[record, LightningWaitWord]--; return true; }
        if (RecordWords[record, LightningThunderWord] == 0)
        {
            world.ServiceByte7C1 = 46;
            RecordWords[record, LightningThunderWord] = 64;
        }
        if (LightningFlash < LightningFlashes)
        {
            if (RecordWords[record, LightningFrameWord] < LightningLength)
            {
                world.Level9C = 255; world.Block9C0A = 255; world.Block9C0E = 255;
                RecordWords[record, LightningFrameWord]++;
            }
            else
            {
                world.Level9C = 128; world.Block9C0A = 128; world.Block9C0E = 128;
                LightningFlash++;
                RecordWords[record, LightningFrameWord] = 0;
            }
            return true;
        }
        RecordWords[record, LightningWaitWord] = (short)(world.NextRandom(256) + 128);
        LightningFlashes = (short)(world.NextRandom(3) + 2);
        RecordWords[record, LightningFlashesWord] = LightningFlashes;
        LightningLength = (short)(world.NextRandom(4) + 2);
        LightningFlash = 0;
        return true;
    }

    // ---- slot 28: burst handler (0x089bdbf25e3eab32) over R4's Slot28Burst --------------------------------------------

    /// <summary>
    /// The handler of slot 28's burst (<see cref="StartSlot28Burst"/>), with the record's phase (+4), count (+6) and
    /// frames (+8). Phase 0: for 11 frames the display's x offset gains the low byte of shake halfword count &amp; 1, then
    /// phase 1 starts with the shake halfwords -1, 1, -1, 1; phase 1: 6 frames of that shake, then every frame the
    /// display offset is put back to 0, 0. Every frame each of the 24 particles is drawn as object resource 501 on a
    /// circle (x and z gain radius/64 times the cosine and sine of 170 × its index), its radius grows by its step and it
    /// climbs. Then, once the frames have passed 40, the task ends and the started halfword clears; otherwise they count.
    /// </summary>
    [FieldTaskHandler("slot28.burst", 0x089bdbf25e3eab32ul)]
    internal bool Slot28BurstHandler(FieldWorld world, int record)
    {
        short phase = RecordWords[record, 2], count = RecordWords[record, 3];
        if (phase == 0 && count >= 11)
        {
            RecordWords[record, 2] = 1; RecordWords[record, 3] = 0;
            Slot28BurstShake[0] = -1; Slot28BurstShake[1] = 1; Slot28BurstShake[2] = -1; Slot28BurstShake[3] = 1;
        }
        else if (phase == 1 && count >= 6) { world.DisplayX = 0; world.DisplayY = 0; }
        else if (phase is 0 or 1)
        {
            world.DisplayX = (sbyte)(world.DisplayX + (sbyte)Slot28BurstShake[count & 1]);
            RecordWords[record, 3]++;
        }
        for (int i = 0; i < Slot28Burst.Length; i++)
        {
            var particle = Slot28Burst[i];
            int angle = i * 170, radius = particle.Radius >> 6;
            Draws.Add(new TaskObject(Slot35BurstResource, (short)((particle.X >> 6) + (radius * Cosine(angle) >> 12)), (short)(particle.Y >> 6),
                (short)((particle.Z >> 6) + (radius * Sine(angle) >> 12)), new ScreenColor(particle.Red, particle.Green, particle.Blue)));
            particle.Radius = (short)(particle.Radius + particle.RadiusStep);
            particle.Y += particle.Climb;
        }
        if (RecordWords[record, 4] >= 41) { Slot28BurstStarted = 0; return false; }
        RecordWords[record, 4]++;
        return true;
    }

    // ---- slot 117: motion blend (launcher 0x05194bfa32cdfa24, handler 0xa8804dba4d3c7cb5) -------------------------------

    /// <summary>The record words of the motion blend task: the actor (+4) and the mode (+6).</summary>
    public const int BlendActorWord = 2, BlendModeWord = 3;

    /// <summary>
    /// motion_blend_toggle(task, actor, mode) (0x05194bfa32cdfa24), 8 sites in slot 117: a running task stops; otherwise
    /// the first free record starts it with the actor and the mode, and the actor's motion player +0x20
    /// (<see cref="FieldActor.MotionWord20"/>) becomes 8192 for a non-zero mode, 0 otherwise. No free record: nothing.
    /// </summary>
    public void ToggleMotionBlend(FieldWorld world, int task, int actor, int mode)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, BlendActorWord] = (short)actor; RecordWords[record, BlendModeWord] = (short)mode;
        world.Actor((short)actor).MotionWord20 = (short)((short)mode != 0 ? 8192 : 0);
    }

    /// <summary>
    /// The motion blend handler (slot 117). Mode 0 raises the actor's <see cref="FieldActor.MotionWord20"/> by 512 while it
    /// is below 8192; mode 1 lowers it by 512 while it is above 0; mode 2 lowers it on the actor and on actors 7 and 8
    /// while the actor's is above 0. When the value has arrived the task ends. Every frame the motion player +0x22
    /// (<see cref="FieldActor.MotionWord22"/>) of the last actor written (actor 8 in mode 2) becomes 8192.
    /// </summary>
    [FieldTaskHandler("slot117.motion_blend", 0xa8804dba4d3c7cb5ul)]
    internal bool MotionBlendHandler(FieldWorld world, int record)
    {
        var actor = world.Actor(RecordWords[record, BlendActorWord]);
        bool running = true;
        switch (RecordWords[record, BlendModeWord])
        {
            case 0:
                if (actor.MotionWord20 < 8192) actor.MotionWord20 += 512; else running = false;
                break;
            case 1:
                if (actor.MotionWord20 > 0) actor.MotionWord20 -= 512; else running = false;
                break;
            case 2:
                if (actor.MotionWord20 > 0)
                {
                    actor.MotionWord20 -= 512;
                    world.Actor(7).MotionWord20 -= 512;
                    actor = world.Actor(8);
                    actor.MotionWord20 -= 512;
                }
                else running = false;
                break;
        }
        actor.MotionWord22 = 8192;
        return running;
    }

    // ---- slot 61: marks (0xb909e8576b832445) ---------------------------------------------------------------------------

    /// <summary>One of slot 61's eight 20-byte mark entries: the actor (+0), three cleared halfwords (+2..+6), a value (+8) and the actor's position in whole units (+12..+16).</summary>
    public sealed class Slot61Mark
    {
        public short Actor, Word2, Word4, Word6, Value, X, Y, Z;
    }

    public readonly Slot61Mark[] Slot61Marks = [new(), new(), new(), new(), new(), new(), new(), new()];

    /// <summary>
    /// Slot 61 mark(task, actor, value) (0xb909e8576b832445), 8 sites: unless the task runs, it starts in the first free
    /// record and every entry is freed (none free: neither). Then the first free entry takes the actor, the value and
    /// the actor's position divided by 256 (toward zero), with +2..+6 cleared.
    /// </summary>
    public void MarkSlot61(FieldWorld world, int task, int actor, int value)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in Slot61Marks) entry.Actor = 0;
        var mark = Array.Find(Slot61Marks, entry => entry.Actor == 0);
        if (mark is null) return;
        var position = world.Actor(actor).Position;
        mark.Actor = (short)actor; mark.Word2 = 0; mark.Word4 = 0; mark.Word6 = 0; mark.Value = (short)value;
        mark.X = (short)(position.X / 256); mark.Y = (short)(position.Y / 256); mark.Z = (short)(position.Z / 256);
    }

    /// <summary>One of slot 61's two 30-byte pair entries: the actor (+0), three cleared halfwords (+2..+6), two values (+8, +10) and the actor's position in whole units (+12..+16).</summary>
    public sealed class Slot61Pair
    {
        public short Actor, Word2, Word4, Word6, A, B, X, Y, Z;
    }

    public readonly Slot61Pair[] Slot61Pairs = [new(), new()];

    /// <summary>
    /// Slot 61 pair(task, actor, a, b) (0x404967a919a9a733), 3 sites: unless the task runs, it starts in the first free
    /// record and both entries are freed (none free: neither). Then the first free entry takes the actor, a, b and the
    /// actor's position divided by 256 (toward zero), with +2..+6 cleared.
    /// </summary>
    public void PairSlot61(FieldWorld world, int task, int actor, int a, int b)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in Slot61Pairs) entry.Actor = 0;
        var pair = Array.Find(Slot61Pairs, entry => entry.Actor == 0);
        if (pair is null) return;
        var position = world.Actor(actor).Position;
        pair.Actor = (short)actor; pair.Word2 = 0; pair.Word4 = 0; pair.Word6 = 0; pair.A = (short)a; pair.B = (short)b;
        pair.X = (short)(position.X / 256); pair.Y = (short)(position.Y / 256); pair.Z = (short)(position.Z / 256);
    }

    // ---- slot 52: task 15 values (0x6aef71ccff7a3568) ------------------------------------------------------------------

    /// <summary>
    /// Slot 52's task 15 globals at 0x80150B50: a phase (+0) and four values (+4..+16). The phase step after them (+20,
    /// 0x80150B64) is the word effect_level sets in slot 52, so it is <see cref="EffectLevel"/> (a store/load scan of
    /// both routines).
    /// </summary>
    public int Slot52Phase;
    public readonly int[] Slot52Values = new int[4];

    /// <summary>
    /// Slot 52 toggle(task, a, b, c, d) (0x6aef71ccff7a3568), 8 sites: a running task stops; otherwise the first free
    /// record starts it with the phase 0, the four values and the step (<see cref="EffectLevel"/>) 4 (none free: nothing).
    /// </summary>
    public void ToggleSlot52(int task, int a, int b, int c, int d)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot52Phase = 0; Slot52Values[0] = a; Slot52Values[1] = b; Slot52Values[2] = c; Slot52Values[3] = d; EffectLevel = 4;
    }

    // ---- slots 15 and 33: swirl (0x33b4a07b639303da) -------------------------------------------------------------------

    /// <summary>The swirl's overlay globals: a counter (+0), the centre (+4..+8), a word (+12), a radius-like 2048 (+16), eight angles (+20..) and eight spins (+52..).</summary>
    public int SwirlCounter, SwirlWord12, SwirlSize;
    public short SwirlX, SwirlY, SwirlZ;
    public readonly int[] SwirlAngles = new int[8], SwirlSpins = new int[8];

    /// <summary>
    /// swirl_toggle(task, x, y, z) (0x33b4a07b639303da), 6 sites in slots 15 and 33: a running task stops; otherwise the
    /// first free record starts it (none free: nothing) with the counter 0, the centre, +12 = 0, +16 = 2048, eight angles
    /// a, a + 512, … from a = random(4096), and spins of 32 and -32 alternately (even entries 32).
    /// </summary>
    public void ToggleSwirl(FieldWorld world, int task, int x, int y, int z)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        SwirlCounter = 0; SwirlX = (short)x; SwirlY = (short)y; SwirlZ = (short)z; SwirlWord12 = 0; SwirlSize = 2048;
        int angle = world.NextRandom(4096);
        for (int i = 0; i < 8; i++) { SwirlAngles[i] = angle + 512 * i; SwirlSpins[i] = (i & 1) != 0 ? -32 : 32; }
    }

    /// <summary>Two more overlay words slot 66's actor swirl stores.</summary>
    public int SwirlExtraA, SwirlExtraB;

    /// <summary>
    /// actor_swirl(task, actor, dx, dy, dz, e, f) (0x088d4b779de31f8a), 3 sites in slot 66: the swirl of
    /// <see cref="ToggleSwirl"/> centred on the actor: a running task stops; otherwise, when a record is free, it starts
    /// with the counter 0, the centre at the actor's position / 256 (toward zero) plus the offset (16 bits), +12 = 0,
    /// +16 = 2048, the eight angles from random(4096) and the alternating spins, and the words e and f. No free record:
    /// nothing.
    /// </summary>
    public void ToggleActorSwirl(FieldWorld world, int task, int actor, int dx, int dy, int dz, int e, int f)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        var position = world.Actor(actor).Position;
        SwirlCounter = 0;
        SwirlX = (short)(position.X / 256 + dx); SwirlY = (short)(position.Y / 256 + dy); SwirlZ = (short)(position.Z / 256 + dz);
        SwirlWord12 = 0; SwirlSize = 2048;
        int angle = world.NextRandom(4096);
        for (int i = 0; i < 8; i++) { SwirlAngles[i] = angle + 512 * i; SwirlSpins[i] = (i & 1) != 0 ? -32 : 32; }
        SwirlExtraA = e; SwirlExtraB = f;
    }

    // ---- slots 55 and 77: tint (0x15d37444aba41d2e) --------------------------------------------------------------------

    /// <summary>The tint's overlay globals: three colour bytes (+0..+2) and two halfwords (+4, +6).</summary>
    public byte TintRed, TintGreen, TintBlue;
    public short TintWord4, TintWord6;

    /// <summary>
    /// tint_toggle(task, a, b, red, green, blue) (0x15d37444aba41d2e), 5 sites in slots 55 and 77: a running task stops;
    /// otherwise the first free record starts it (none free: nothing) with the colour and the two halfwords a and b.
    /// </summary>
    public void ToggleTint(int task, int a, int b, int red, int green, int blue)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        TintRed = (byte)red; TintGreen = (byte)green; TintBlue = (byte)blue; TintWord4 = (short)a; TintWord6 = (short)b;
    }

    // ---- slot 113: actor task (0x45f1062b06866187) ---------------------------------------------------------------------

    /// <summary>
    /// Slot 113 actor_task(task, actor, value) (0x45f1062b06866187), 5 sites: the first free record starts the task (no
    /// check that it runs; none free: nothing) with the actor (+4), the value (+6), 0 (+8), the actor's x and z divided by
    /// 256 toward zero (+10, +14; the actor looked up by |actor|) and random(2) + 1 (+12).
    /// </summary>
    public void StartSlot113Task(FieldWorld world, int task, int actor, int value)
    {
        int record = StartTask(task);
        if (record < 0) return;
        var position = world.Actor(Math.Abs(actor)).Position;
        RecordWords[record, 5] = (short)(position.X / 256);
        RecordWords[record, 7] = (short)(position.Z / 256);
        RecordWords[record, 6] = (short)(world.NextRandom(2) + 1);
        RecordWords[record, 2] = (short)actor; RecordWords[record, 3] = (short)value; RecordWords[record, 4] = 0;
    }

    // ---- small toggles -------------------------------------------------------------------------------------------------

    /// <summary>Slot 32's copy of the leader's position (overlay globals, three words) its toggle takes when it starts.</summary>
    public int Slot32LeaderX, Slot32LeaderY, Slot32LeaderZ;

    /// <summary>
    /// Slot 32 toggle(task) (0x982a448eedfe6c26), 4 sites: a running task stops; otherwise the first free record starts it
    /// with +4..+10 cleared, and the leader's position is copied (none free: the retail routine clears halfwords past
    /// the records, not modelled; the position is still copied).
    /// </summary>
    public void ToggleSlot32(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record >= 0) for (int word = 2; word <= 5; word++) RecordWords[record, word] = 0;
        var leader = world.Leader.Position;
        Slot32LeaderX = leader.X; Slot32LeaderY = leader.Y; Slot32LeaderZ = leader.Z;
    }

    /// <summary>Four overlay words a clearing toggle clears for the handler of task |id| (slots 25 and 50).</summary>
    public readonly int[,] TaskClearedWords = new int[TaskIdLimit, 4];

    /// <summary>
    /// toggle_clear4(task) (0x4ed35365e1720e55), 3 sites in slots 25 and 50: a running task stops; otherwise the first
    /// free record starts it and its handler's four overlay words are cleared (none free: nothing).
    /// </summary>
    public void ToggleClearing(int task)
    {
        if (ToggleTask(task) < 0) return;
        for (int i = 0; i < 4; i++) TaskClearedWords[IdIndex(task), i] = 0;
    }

    /// <summary>One of the 192 particles of the sphere burst (20 bytes): active (+0), +2, the centre (+4..+8) and the point (+12..+16), in script units.</summary>
    public sealed class SphereParticle
    {
        public short Active, Word2, CentreX, CentreY, CentreZ, X, Y, Z;
    }

    public readonly SphereParticle[] SphereParticles = CreateSphereParticles();
    private static SphereParticle[] CreateSphereParticles()
    {
        var particles = new SphereParticle[192];
        for (int i = 0; i < particles.Length; i++) particles[i] = new SphereParticle();
        return particles;
    }

    /// <summary>The sphere burst's actor (an overlay word) and offset (three halfwords).</summary>
    public int SphereActor;
    public short SphereOffsetX, SphereOffsetY, SphereOffsetZ;

    /// <summary>
    /// sphere_burst(task, actor, dx, dy, dz) (0x0c89c51c0d21afa6), 5 sites in slots 21, 37, 60 and 85: a running task
    /// stops; otherwise, when a record is free, it starts the task, stores the actor and the offset, and sets every one
    /// of the 192 particles active with +2 = 0, its centre at the actor's position / 256 (toward zero) plus the offset
    /// (16 bits), and its point on a sphere of radius 48 around the centre: with a = random(4096) and b = random(4096),
    /// y = (cy·4096 - 48·sin a) / 4096, r = 48·cos a / 4096, x = (cx·4096 + r·cos b) / 4096 and
    /// z = (cz·4096 - r·sin b) / 4096 (arithmetic shifts). No free record: nothing.
    /// </summary>
    public void StartSphereBurst(FieldWorld world, int task, int actor, int dx, int dy, int dz)
    {
        var position = world.Actor(actor).Position;
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        SphereOffsetX = (short)dx; SphereOffsetY = (short)dy; SphereOffsetZ = (short)dz;
        SphereActor = actor;
        foreach (var particle in SphereParticles)
        {
            particle.Active = 1; particle.Word2 = 0;
            particle.CentreX = (short)(SphereOffsetX + position.X / 256);
            particle.CentreY = (short)(SphereOffsetY + position.Y / 256);
            particle.CentreZ = (short)(SphereOffsetZ + position.Z / 256);
            int a = world.NextRandom(0x8000) % 4096;
            particle.Y = (short)(((particle.CentreY << 12) - 48 * Sine(a)) >> 12);
            int radius = 48 * Cosine(a) >> 12;
            int b = world.NextRandom(0x8000) % 4096;
            particle.X = (short)(((particle.CentreX << 12) + Cosine(b) * radius) >> 12);
            particle.Z = (short)(((particle.CentreZ << 12) - Sine(b) * radius) >> 12);
        }
    }

    /// <summary>Slot 53's overlay halfwords its toggle sets: the value and two levels.</summary>
    public short Slot53Value, Slot53Level, Slot53Level2;

    /// <summary>
    /// Slot 53 toggle(task, value) (0x1b205a2faf7beb89), 1 site: a running task stops; otherwise the task starts in the
    /// first free record (if any) with +4..+10 cleared, and the value and both levels (2048) are stored (with no free
    /// record the retail routine clears halfwords at address 4, not modelled).
    /// </summary>
    public void ToggleSlot53(int task, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        Slot53Value = (short)value; Slot53Level = 2048; Slot53Level2 = 2048;
        if (record >= 0) for (int word = 2; word <= 5; word++) RecordWords[record, word] = 0;
    }

    /// <summary>Slot 45's two overlay halfwords its toggle clears.</summary>
    public short Slot45Word0, Slot45Word1;

    /// <summary>Slot 45 toggle(task) (0x04fd4fa9f4b1501e), 3 sites: a running task stops; otherwise the task starts in the first free record (if any) and both halfwords are cleared.</summary>
    public void ToggleSlot45(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        Slot45Word0 = 0; Slot45Word1 = 0;
    }

    /// <summary>Slot 65's three overlay bytes its toggle clears.</summary>
    public readonly byte[] Slot65Bytes = new byte[3];

    /// <summary>Slot 65 toggle(task) (0xabaebe7156b2e82a), 3 sites: a running task stops; otherwise the task starts in the first free record (if any) and the three bytes are cleared.</summary>
    public void ToggleSlot65(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        Array.Clear(Slot65Bytes);
    }

    /// <summary>Slot 28's overlay globals: an actor halfword (+0) and eight marks (+10 + 8k).</summary>
    public short Slot28Actor;
    public readonly short[] Slot28Marks = new short[8];

    /// <summary>
    /// Slot 28 start(task, actor, unused) (0x4dd9e413c24f4756), 3 sites: the record running the task, or else the first
    /// free one (which then takes the id at +0 and +14), gets +4..+12 cleared; the eight marks become -1 and the actor is
    /// stored. With no record the retail routine clears halfwords at address 4, not modelled. Task -2 reads a register
    /// the routine never set (no retail site passes it); it faults here.
    /// </summary>
    public void StartSlot28(int task, int actor)
    {
        if (task == -2) throw new InvalidOperationException("slot 28's start with task -2 reads an unset register");
        int record = FindTask(task);
        if (record < 0 && (record = StartTask(task)) >= 0) RecordWords[record, 7] = (short)task;
        Array.Fill(Slot28Marks, (short)-1);
        Slot28Actor = (short)actor;
        if (record < 0) return;
        for (int word = 2; word <= 6; word++) RecordWords[record, word] = 0;
    }

    /// <summary>Slot 38's overlay globals of its grow toggle: the actor (16 bits), the mode and a cleared halfword.</summary>
    public short Slot38Actor, Slot38Mode, Slot38Word;

    /// <summary>
    /// Slot 38 grow_toggle(task, actor, mode) (0x41fbff3cad1cf97d), 4 sites: a running task stops. Otherwise the task
    /// starts in the first free record (if any), the actor and mode are stored, the halfword cleared and the actor's
    /// entry +0x4A (<see cref="FieldActor.Word4A"/>) cleared; for mode 0 (16 bits) its model scale becomes 2048 on each
    /// axis and the record's +4, +6, +8 become 22, 0, 0. Then var[63] = 0.
    /// </summary>
    public void ToggleSlot38Grow(FieldWorld world, int task, int actor, int mode)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        Slot38Actor = (short)actor; Slot38Mode = (short)mode;
        var body = world.Actor((short)actor);
        Slot38Word = 0;
        body.Word4A = 0;
        if ((short)mode == 0)
        {
            body.ScaleX = 2048; body.ScaleY = 2048; body.ScaleZ = 2048;
            if (record >= 0) { RecordWords[record, 2] = 22; RecordWords[record, 3] = 0; RecordWords[record, 4] = 0; }
        }
        world.Variables[63] = 0;
    }

    /// <summary>One of slot 26's two 12-byte entries: the actor (+0, -1 free), b (+2), a·256 (+4), 0 (+6) and the actor's y (+8).</summary>
    public sealed class Slot26Entry
    {
        public short Actor, Word2, Word4, Word6;
        public int Y;
    }

    public readonly Slot26Entry[] Slot26Entries = [new(), new()];
    /// <summary>The task id slot 26's routine started (an overlay halfword; never cleared by it).</summary>
    public short Slot26Task;

    /// <summary>
    /// Slot 26 add(task, actor, a, b) (0xe29386f35745521c), 3 sites. Task -2 stops the record running the stored id and
    /// returns when there is one. Otherwise (and for -2 when none runs), when no id is stored the first free record
    /// starts the task, the id is stored and both entries are freed (none free: neither); then the first free entry, if
    /// any, takes the actor, b, a·256 (16 bits), 0 and the actor's y.
    /// </summary>
    public void AddSlot26(FieldWorld world, int task, int actor, int a, int b)
    {
        if (task == -2 && FindTask(Slot26Task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (Slot26Task == 0 && StartTask(task) >= 0)
        {
            Slot26Task = (short)task;
            foreach (var free in Slot26Entries) free.Actor = -1;
        }
        var entry = Array.Find(Slot26Entries, candidate => candidate.Actor == -1);
        if (entry is null) return;
        entry.Actor = (short)actor; entry.Word2 = (short)b; entry.Word4 = (short)(a << 8); entry.Word6 = 0;
        entry.Y = world.Actor((short)actor).Position.Y;
    }
}

/// <summary>Partition-R1 members of the actor table entries' blocks.</summary>
public sealed partial class FieldActor
{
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
}

public sealed partial class FieldWorld
{
    /// <summary>Byte +1 of the request block <see cref="ServiceByte7C"/> is byte +0 of: slot 85's lightning writes 46 (thunder, by its moment) into it.</summary>
    public byte ServiceByte7C1;

    /// <summary>
    /// G+0x380 and G+0x386 (s16): two game-state halfwords slot 92's take_pair hands to var[0] and var[1] and then sets to
    /// -1. What writes them is in the executable and is not established; their value at a new game is taken as 0.
    /// </summary>
    public short GameWord380, GameWord386;

    /// <summary>Slot 92 take_pair() (0x90b27202f5fdc6d4): var[0] = <see cref="GameWord380"/>, var[1] = <see cref="GameWord386"/>, then both become -1.</summary>
    public void TakeGamePair()
    {
        Variables[0] = GameWord380; Variables[1] = GameWord386;
        GameWord380 = -1; GameWord386 = -1;
    }

    /// <summary>
    /// Slot 7 set_party(a, b, c, d, e, f) (0x68bf5afb88869f65), 5 sites in slots 7, 39, 40 and 69: the six places of the
    /// current scenario's member list (<see cref="PartyMembers"/>) take the low bytes of the six arguments (-1 empty).
    /// </summary>
    public void SetScenarioParty(int[] members)
    {
        if (Scenario < 0 || Scenario >= Scenarios) throw new IndexOutOfRangeException($"scenario {Scenario} is outside 0..{Scenarios - 1}.");
        for (int i = 0; i < PartySize; i++) PartyMembers[Scenario * PartySize + i] = (sbyte)members[i];
    }

    /// <summary>
    /// Slot 14 room_setup() (0x230a2b89c7810319), 6 sites: by the current scenario's second progress half-word
    /// (<see cref="ScenarioProgress"/>, signed): at 530, when flag 250 is set, actors 47 and 57 get entry +0x1E = 0; at
    /// 532, when flag 244 is set, actors 53 and 54 lose their box size (<see cref="FieldActor.BoxSizeX"/>…), and then
    /// either way actors 45 and 46 move by -8 script units in z.
    /// </summary>
    public void Slot14RoomSetup()
    {
        if (Scenario < 0 || Scenario >= ScenarioProgress.Length) throw new IndexOutOfRangeException($"scenario {Scenario} is outside 0..{ScenarioProgress.Length - 1}.");
        switch ((short)ScenarioProgress[Scenario].Second)
        {
            case 530:
                if (Flags[250] == 0) return;
                Actor(47).Word1E = 0; Actor(57).Word1E = 0;
                break;
            case 532:
                if (Flags[244] != 0)
                    foreach (int id in (ReadOnlySpan<int>)[53, 54]) { var actor = Actor(id); actor.BoxSizeY = 0; actor.BoxSizeX = 0; actor.BoxSizeZ = 0; }
                Actor(45).Position.Z += -8 << 8;
                Actor(46).Position.Z += -8 << 8;
                break;
        }
    }
}
