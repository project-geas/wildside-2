// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Slot-specific launchers, handlers and overlay state of slots 30 to 59, in slot order. Each was established by
/// reading the routine's code (the user's allowed last resort) and is written independently; overlay addresses are the
/// slot's own, for cross-reference.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- slot 30 -------------------------------------------------------------------------------------------------------

    /// <summary>One of slot 30's eight 12-byte ray entries (overlay globals) its task 12 launcher sets: +0, +2, +4, +6, +8.</summary>
    public sealed class Slot30Ray
    {
        public short Length, Angle, Word4, Word6, Word8;
    }

    public readonly Slot30Ray[] Slot30Rays = [new(), new(), new(), new(), new(), new(), new(), new()];

    /// <summary>
    /// Slot 30 rays_toggle(task) (0x10710952aa20995b): stops the task when it runs. Otherwise it starts the task in the
    /// first free record with the halfwords at +0x04, +0x06 and +0x08 cleared and +0x0E = random(128) + 15, and sets
    /// every ray: length random(64) + 20, angle 512·i, then 128, 64 and 186. The retail routine writes past the records
    /// when none is free; here no record is written then, but the rays are.
    /// </summary>
    public void ToggleSlot30Rays(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record >= 0)
        {
            RecordWords[record, 2] = RecordWords[record, 3] = RecordWords[record, 4] = 0;
            RecordWords[record, 7] = (short)(world.NextRandom(128) + 15);
        }
        for (int i = 0; i < Slot30Rays.Length; i++)
        {
            var ray = Slot30Rays[i];
            ray.Length = (short)(world.NextRandom(64) + 20);
            ray.Angle = (short)(i << 9);
            ray.Word4 = 128; ray.Word6 = 64; ray.Word8 = 186;
        }
    }

    /// <summary>
    /// Slot 30 scene_step(n) (0x22304dba48a7b803), 18 sites: a switch on n (1..18; others do nothing).
    /// <list type="bullet">
    /// <item>1 and 9: actor.ring_task(17, 50) (<see cref="StartRing"/>);</item>
    /// <item>3: unless flag 190 is set, <see cref="ToggleSlot30Rays"/>(12); actor 72's y becomes -55296 when flag 89 is
    /// set, -32768 otherwise; then when flag 92 is clear actor 76's entry +0x1E is cleared, and when it is set and flag 94
    /// too, actor 76 is placed at (32768, -36864, 202752) and turned to (128, 0, 128)
    /// (<see cref="FieldActor.SetRotation"/>);</item>
    /// <item>5: when flag 92 is set, actor 77's entry +0x1E is cleared;</item>
    /// <item>18: when flag 99 is set, actor 84's y becomes -8192, its x falls by 8192 and its z rises by 16384, and actor
    /// 85's z rises by 40960;</item>
    /// <item>4, 6 and 9 also test flags 93, 90 and 91 and look actors 68 to 71 up, which changes nothing. The other
    /// values have no case.</item>
    /// </list>
    /// </summary>
    public void Slot30SceneStep(FieldWorld world, int step)
    {
        switch (step)
        {
            case 1: case 9:
                StartRing(world, 17, 50);
                break;
            case 3:
                if (world.Flags[190] == 0) ToggleSlot30Rays(world, 12);
                world.Actor(72).Position.Y = world.Flags[89] != 0 ? -55296 : -32768;
                if (world.Flags[92] == 0) world.Actor(76).Word1E = 0;
                else if (world.Flags[94] != 0)
                {
                    var actor = world.Actor(76);
                    actor.Position.Set(0x8000, -36864, 0x31800);
                    actor.SetRotation(128, 0, 128);
                }
                break;
            case 5:
                if (world.Flags[92] != 0) world.Actor(77).Word1E = 0;
                break;
            case 18:
                if (world.Flags[99] != 0)
                {
                    var first = world.Actor(84);
                    first.Position.Y = -8192; first.Position.X -= 8192; first.Position.Z += 16384;
                    world.Actor(85).Position.Z += 0xA000;
                }
                break;
        }
    }

    /// <summary>
    /// Slot 30's glide parameters (0x80156B80): an id (+0x00), a start point in field units (+0x04..+0x0C, the first
    /// point shifted left by 8), the current z (+0x1C), a frame count (+0x24: the points' distance along z in map units
    /// divided by the speed's whole part), +0x28 (0), the speed (+0x2C, at least 256: 1/256 map units per frame) and
    /// +0x30 (6144). Which handler reads them is not established.
    /// </summary>
    public int Slot30GlideId, Slot30GlideX, Slot30GlideY, Slot30GlideZ, Slot30GlideCurrentZ, Slot30GlideFrames, Slot30Glide28, Slot30GlideSpeed, Slot30Glide30;

    /// <summary>
    /// C0704(id, from, to, unused, speed) (slot 30, 1 site: (76, two script addresses of three 32-bit map coordinates,
    /// 15, a computed speed)): fills the glide parameters; the fourth argument is not read. Established from the
    /// routine's code (the user's allowed last resort).
    /// </summary>
    public void SetSlot30Glide(int id, int fromX, int fromY, int fromZ, int toZ, int speed)
    {
        Slot30GlideId = id;
        Slot30GlideX = fromX << 8; Slot30GlideY = fromY << 8; Slot30GlideZ = fromZ << 8;
        Slot30GlideSpeed = speed < 257 ? 256 : speed;
        Slot30Glide30 = 6144; Slot30Glide28 = 0;
        Slot30GlideFrames = Math.Abs(toZ - fromZ) / (Slot30GlideSpeed >> 8);
        Slot30GlideCurrentZ = Slot30GlideZ;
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

    // ---- slot 31's task 6 ------------------------------------------------------------------------------------------------

    /// <summary>Slot 31's 16 entries of 10 bytes at 0x801579E0 for task 6 (the four halfwords the launcher writes).</summary>
    public readonly short[,] Slot31Task6Entries = new short[16, 4];
    /// <summary>Slot 31's actor (word 0x80157A98, a pointer to its entry; here the id), halfwords 0x80157A80 and 0x80157A82; the byte it clears, 0x80157B12, is <see cref="SetBitsByte"/>.</summary>
    public int Slot31Actor;
    public short Slot31Word80, Slot31Word82;

    /// <summary>
    /// Slot 31's launcher 0x1334565f697e7e01 (2 sites, task 6): stops the task if it runs. Otherwise starts it in the
    /// first free record and fills the 16 entries from draws r of the game's random generator (not reproduced:
    /// <see cref="FieldWorld.NextRandom"/>): entry i is (r % 1024 + 512, i · 256, r % 48 + 24, ±(r % 24 + 16)) with the
    /// sign + for even i; the record's +4 = 1280, +8 = 4 and +6, +0x0A..+0x0E = 0; then actor 122 is stored and the two
    /// halfwords and the byte cleared. With no record free retail writes the record halfwords past the table, which is
    /// not modelled.
    /// </summary>
    public void ToggleSlot31Task(FieldWorld world, int task)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        for (int i = 0; i < 16; i++)
        {
            Slot31Task6Entries[i, 0] = (short)(world.NextRandom(32768) % 1024 + 512);
            Slot31Task6Entries[i, 1] = (short)(i << 8);
            Slot31Task6Entries[i, 2] = (short)(world.NextRandom(32768) % 48 + 24);
            Slot31Task6Entries[i, 3] = (short)(((i & 1) == 0 ? 1 : -1) * (world.NextRandom(32768) % 24 + 16));
        }
        if (record >= 0)
        {
            RecordWords[record, 2] = 1280; RecordWords[record, 3] = 0; RecordWords[record, 4] = 4;
            RecordWords[record, 5] = 0; RecordWords[record, 6] = 0; RecordWords[record, 7] = 0;
        }
        Slot31Actor = 122;
        SetBitsByte = 0; Slot31Word82 = 0; Slot31Word80 = 0;
    }

    // ---- slot 31's sixteen bars ------------------------------------------------------------------------------------------

    /// <summary>One of slot 31's 16 entries (12 bytes at 0x80157698): six halfwords the launcher fills by its mode.</summary>
    public sealed class Slot31Bar
    {
        public short Word0, Word2, Word4, Word6, Word8, WordA;
    }

    public readonly Slot31Bar[] Slot31Bars = CreateSlot31Bars();

    /// <summary>Slot 31's task 14 mode (0x80157A84) and the halfword after it (0x80157A86), which the launcher clears.</summary>
    public short Slot31Mode, Slot31Word;

    private static Slot31Bar[] CreateSlot31Bars()
    {
        var entries = new Slot31Bar[16];
        for (int i = 0; i < entries.Length; i++) entries[i] = new Slot31Bar();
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
                for (int i = 0; i < Slot31Bars.Length; i++)
                {
                    var entry = Slot31Bars[i];
                    entry.Word0 = 255; entry.Word2 = (short)(i << 8); entry.Word4 = (short)(entry.Word0 / 15);
                    entry.Word6 = 0; entry.Word8 = 0; entry.WordA = 7;
                }
                break;
            case 1:
            case 2:
                if (Slot31Mode == 1) world.ServiceByte7C = 51;
                for (int i = 0; i < Slot31Bars.Length; i++)
                {
                    var entry = Slot31Bars[i];
                    entry.Word0 = entry.Word2 = entry.Word4 = entry.Word6 = entry.Word8 = 0;
                    entry.WordA = (short)((i >> 3) + 9);
                }
                break;
        }
    }

    // ---- slot 31: picking an actor from a table (C 0xb64ec238ceddce6b) ------------------------------------------------

    /// <summary>The slot image offset of the 36-byte table slot 31's pick routine copies from its globals.</summary>
    public const int PickTable = 0x571C;

    /// <summary>
    /// The slot 31 pick routine(n), 16 sites: the previously picked actor (<see cref="ShimmerActor"/>, if any) gets model
    /// bytes +0x04..+0x06 = 128; then the picked actor becomes byte n - 46 of the slot's table. An n outside the table reads the routine's stack
    /// in retail and is rejected.
    /// </summary>
    public void PickActor(FieldWorld world, EventSlot slot, int n)
    {
        int index = (short)n - 46;
        if (index < 0 || index >= 36 || PickTable + 36 > slot.ValidLength)
            throw new InvalidOperationException($"pick {n} lies outside slot {slot.Index}'s table");
        if (ShimmerActor != -1)
        {
            var body = world.Actor(EventActor.WithId(ShimmerActor));
            body.ShadeRed = 128; body.ShadeGreen = 128; body.ShadeBlue = 128;
        }
        ShimmerActor = slot.Image.Span[PickTable + index];
    }

    // Slot 31's selection routines and the overlay globals they share with the slot's task handlers (tasks 9,
    // 10, 13 and 15). Established by reading the routines' code (the user's allowed last resort) and written
    // independently. Offsets are slot 31's overlay addresses (0x8015xxxx), for cross-reference with the handlers.
    /// <summary>
    /// Slot 31's selection: whether an actor is selected (byte 0x801573F0), its code (byte 0x801573F1, an index into the
    /// slot's colour pairs), the selected actor (word 0x801573F4, an actor entry), the colour pair kept from the previous
    /// selection (words 0x80157958 and 0x8015795C) and the halfwords the routines reset (0x80157A88, 0x80157A8A,
    /// 0x80157A8C, 0x80157B10, 0x80157C10, 0x80157C12).
    /// </summary>
    public sealed class Slot31Selection
    {
        public byte Selected, Code;
        public FieldActor? Actor;
        public int PairA, PairB;
        public short Word7A88, Word7A8A, Word7A8C, Word7B10, Word7C10, Word7C12;
    }

    public readonly Slot31Selection Slot31 = new();

    /// <summary>
    /// Slot 31's toggle with a light (words 0x80157BDC..0x80157BE4, three colours the launcher of task 10 sets) and the
    /// actor it scales (word 0x80157A90, an entry pointer). The same word is the actor slot 31's shade toggle (task 8,
    /// <see cref="ToggleSlot31Shade"/>) stores, so it has this one owner.
    /// </summary>
    public int Slot31LightA, Slot31LightB, Slot31LightC;
    public FieldActor? Slot31ScaledActor;

    /// <summary>Slot 31's carried actor (word 0x80157BD0) and the step, end and quotient halfwords after it (+0x04, +0x06, +0x08).</summary>
    public FieldActor? Slot31Carried;
    public short Slot31CarryStep, Slot31CarryQuotient, Slot31CarryFrames;

    /// <summary>
    /// select(actor) (0xcae018af92e556fc, 17 sites, actors 47..66): -1 clears the selection flag, 0x80157B10 and
    /// 0x80157C10 and returns (v0 0x80150000, which goes to the result register). Otherwise var[5] = 1; when an actor was
    /// selected, the previous code's colour pair (<paramref name="pairs"/>, the slot data's 8-byte pairs at 0x801573F8) is
    /// kept; the code becomes <paramref name="codes"/>[actor - 46] (the slot data's 36 bytes at 0x8014A6F8, which the
    /// routine copies to its stack); and the looked-up actor becomes the selection with 0x80157B10 = 0. That path
    /// returns the actor entry's address, which is not modelled (the result register keeps its value). Actors outside
    /// 46..81 read past the copied table in retail and are rejected.
    /// </summary>
    public int? SelectSlot31(FieldWorld world, byte[] codes, (int A, int B)[] pairs, int actor)
    {
        var selection = Slot31;
        short id = (short)actor;
        if (id == -1)
        {
            selection.Selected = 0; selection.Word7B10 = 0; selection.Word7C10 = 0;
            return unchecked((int)0x80150000);
        }
        if (id - 46 is < 0 or >= 36) throw new InvalidOperationException($"slot 31's select reads past its code table for actor {id}");
        world.Variables[5] = 1;
        if (selection.Selected != 0) (selection.PairA, selection.PairB) = pairs[selection.Code];
        selection.Code = codes[id - 46];
        selection.Actor = world.Actor(id);
        selection.Word7B10 = 0;
        selection.Selected = 1;
        return null;
    }

    /// <summary>
    /// selection_task(task) (0x06e454adc417771d, 15 sites, task 13): stops the task when it runs, clearing the selection
    /// flag. Otherwise starts it in a free record with record +0x04 = 160, +0x06 = -60, +0x08 = 160 and +0x0A..+0x0E
    /// cleared (with no free record retail writes those 16 bytes past the table, which is not modelled), and resets the
    /// selection: flag, pair, 0x80157B10, 0x80157C10, 0x80157A88 and 0x80157A8A to 0, 0x80157C12 to 3, 0x80157A8C to -1,
    /// and var[5] and var[62] to 0.
    /// </summary>
    public void StartSlot31Selection(FieldWorld world, int task)
    {
        var selection = Slot31;
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; selection.Selected = 0; return; }
        int record = StartTask(task);
        if (record >= 0)
        {
            RecordWords[record, 2] = 160; RecordWords[record, 3] = -60; RecordWords[record, 4] = 160;
            RecordWords[record, 5] = 0; RecordWords[record, 6] = 0; RecordWords[record, 7] = 0;
        }
        selection.Selected = 0; selection.PairA = 0; selection.PairB = 0;
        selection.Word7B10 = 0; selection.Word7C10 = 0; selection.Word7C12 = 3;
        selection.Word7A88 = 0; selection.Word7A8A = 0; selection.Word7A8C = -1;
        world.Variables[5] = 0; world.Variables[62] = 0;
    }

    /// <summary>
    /// set_code(code) (0xef1a6e9e46d5ddba, 1 site): the selection's code byte becomes <paramref name="code"/>; returns
    /// 0x80150000 (the routine's v0, the high half of its global's address).
    /// </summary>
    public int SetSlot31Code(int code)
    {
        Slot31.Code = (byte)code;
        return unchecked((int)0x80150000);
    }

    /// <summary>
    /// glow_task(task) (0x371a251f2ec824c0, 2 sites, task 9): stops the task when it runs; otherwise starts it with record
    /// +0x04..+0x08 cleared, +0x0A = 128 and +0x0C = 170 (no free record: retail writes past the table; not modelled).
    /// </summary>
    public void StartSlot31Glow(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 2] = 0; RecordWords[record, 3] = 0; RecordWords[record, 4] = 0;
        RecordWords[record, 5] = 128; RecordWords[record, 6] = 170;
    }

    /// <summary>
    /// light_task(task) (0x1ca3c730c337f677, 1 site, task 10): stops the task when it runs. Otherwise starts it (record
    /// +0x04..+0x0A and +0x0E cleared; no free record: retail writes past the table, not modelled), sets the model scale
    /// of actor 116 (<see cref="FieldActor.ScaleX"/>…) to 1024 on every axis and keeps it, and sets the three colour
    /// words to 0xFFFFFF, 0x804080 and 0x204020.
    /// </summary>
    public void StartSlot31Light(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        var body = world.Actor(116);
        body.ScaleX = 1024; body.ScaleY = 1024; body.ScaleZ = 1024;
        Slot31ScaledActor = body;
        if (record >= 0) { RecordWords[record, 2] = 0; RecordWords[record, 3] = 0; RecordWords[record, 4] = 0; RecordWords[record, 5] = 0; RecordWords[record, 7] = 0; }
        Slot31LightA = 0x00FFFFFF; Slot31LightB = 0x00804080; Slot31LightC = 0x00204020;
    }

    /// <summary>
    /// carry_task(task, actor, distance, frames) (0x421af59982c0ff0b, 1 site: (15, 122, -32, 60)): when the task runs,
    /// stops it and clears bit 0x200 of the carried actor's <see cref="FieldActor.Flags50"/>. Otherwise starts it in a
    /// free record (+0x04 cleared; none free: retail writes past the table, not modelled), keeps the looked-up actor
    /// (16-bit id) with bit 0x200 set, and stores the distance × 256 (16 bits), the frames and their quotient (division
    /// rounding towards zero). Frames of 0 leave the quotient undefined in retail and are rejected.
    /// </summary>
    public void StartSlot31Carry(FieldWorld world, int task, int actor, int distance, int frames)
    {
        if (FindTask(task) is var running and >= 0)
        {
            Tasks[running] = 0;
            if (Slot31Carried is { } carried) carried.Flags50 = (ushort)(carried.Flags50 & 0xFDFF);
            return;
        }
        int record = StartTask(task);
        var body = world.Actor((short)actor);
        int step = (short)distance << 8;
        if ((short)frames == 0) throw new InvalidOperationException("slot 31's carry task divides by zero frames");
        Slot31Carried = body;
        body.Flags50 |= 0x200;
        Slot31CarryStep = (short)step; Slot31CarryFrames = (short)frames; Slot31CarryQuotient = (short)(step / (short)frames);
        if (record >= 0) RecordWords[record, 2] = 0;
    }

    /// <summary>
    /// C0552 (slot 31, 2 sites, task 16): stops the task when it runs and recentres the display's x
    /// offset (<see cref="FieldWorld.DisplayX"/>, display block +0x06); otherwise starts it in a free record (none:
    /// nothing).
    /// </summary>
    public void ToggleSlot31Shake(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; world.DisplayX = 0; return; }
        StartTask(task);
    }

    /// <summary>
    /// The slot 31 timer(task, frames), 5 sites: unless story flag 1247 is set, starts the task in the first free
    /// record, sets var[6] = 1 and gives the record's +4 half the frames (rounded toward zero). With no free record the
    /// retail code writes the half past the task table; that write is not modelled.
    /// </summary>
    public void StartSlot31Timer(FieldWorld world, int task, int frames)
    {
        if (world.Flags[1247] != 0) return;
        int record = StartTask(task);
        world.Variables[6] = 1;
        if (record >= 0) RecordWords[record, 2] = (short)(frames / 2);
    }

    /// <summary>
    /// Slot 31's shade toggle (0x82a8523fc932bbc9; 2 sites, task 8): stops the task when it runs. Otherwise it starts it
    /// in the first free record; then actor 118 is stored in <see cref="Slot31ScaledActor"/> (word 0x80157A90), its
    /// <see cref="FieldActor.ShadeCode"/> becomes 32, and the
    /// record's +0x04, +0x06 and +0x08 take its shade red, green and blue and +0x0A 1024 (with no free record retail
    /// writes those past the table, which is not modelled).
    /// </summary>
    public void ToggleSlot31Shade(FieldWorld world, int task)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = 0; return; }
        record = StartTask(task);
        var actor = world.Actor(118);
        Slot31ScaledActor = actor;
        actor.ShadeCode = 32;
        if (record < 0) return;
        RecordWords[record, 2] = actor.ShadeRed; RecordWords[record, 3] = actor.ShadeGreen; RecordWords[record, 4] = actor.ShadeBlue;
        RecordWords[record, 5] = 1024;
    }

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

    /// <summary>
    /// Slot 32's global byte whose bit 0 blocks <c>slot32.actor_mark</c>. Its writer is another routine and its value
    /// at load is not established (taken as 0).
    /// </summary>
    public byte Slot32Lock;

    /// <summary>
    /// The slot 32 toggle(task), 4 sites: a running task stops; otherwise the first free record starts it (none:
    /// nothing), <see cref="Slot32Lock"/> clears and actors 60..67 get entry +0x49, +0x4A and +0x59 cleared.
    /// </summary>
    public void ToggleSlot32Task(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot32Lock = 0;
        for (int id = 60; id < 68; id++)
        {
            var body = world.Actor(EventActor.WithId(id));
            body.Byte49 = 0; body.Word4A = 0; body.Byte59 = 0;
        }
    }

    /// <summary>
    /// C0386(task) (slot 32, 3 sites): stops the task when it runs and returns false. Otherwise starts it in the first
    /// free record (none free: no task, but the rest still happens), sets var[62] to 1 and returns true; the caller then
    /// marks the colour tables of VRAM line 488 semi-transparent. The routine edits the line as sixteen 16-colour pieces;
    /// the effect is that of one <see cref="ClutEdit"/> of row 8.
    /// </summary>
    public bool StartSlot32Task(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return false; }
        StartTask(task);
        world.Variables[62] = 1;
        return true;
    }

    // ---- slot 32 (task 34) ---------------------------------------------------------------------------------------------

    /// <summary>Slot 32's halfwords at 0x80157E90, +6, +8 and +0x0A.</summary>
    public short Slot32Word0, Slot32Word6, Slot32Word8, Slot32WordA;

    /// <summary>
    /// Slot 32's toggle (0x6b5a727af62e6948; 2 sites, task 34): a running task stops, otherwise it starts when a record
    /// is free; whichever happened, the four halfwords take a, b, c and d.
    /// </summary>
    public void ToggleSlot32Words(int task, int a, int b, int c, int d)
    {
        ToggleTask(task);
        Slot32Word0 = (short)a; Slot32Word6 = (short)b; Slot32Word8 = (short)c; Slot32WordA = (short)d;
    }

    /// <summary>The slot 32 mark: unless bit 0 of <see cref="Slot32Lock"/> is set, entry +0x59 becomes 1 when it is not 2.</summary>
    public void MarkSlot32(FieldActor actor)
    {
        if ((Slot32Lock & 1) != 0) return;
        if (actor.Byte59 != 2) actor.Byte59 = 1;
    }

    /// <summary>Actor 42's box size (<see cref="FieldActor.BoxSizeX"/>…) as slot 33 saves it (0x80151500..0x80151502).</summary>
    public byte Slot33SavedBoxX, Slot33SavedBoxY, Slot33SavedBoxZ;

    /// <summary>C0526 (slot 33, 2 sites): saves actor 42's box size and clears it.</summary>
    public void SaveSlot33Box(FieldWorld world)
    {
        var actor = world.Actor(42);
        Slot33SavedBoxX = actor.BoxSizeX; Slot33SavedBoxY = actor.BoxSizeY; Slot33SavedBoxZ = actor.BoxSizeZ;
        actor.BoxSizeX = actor.BoxSizeY = actor.BoxSizeZ = 0; actor.BoxFromShape = false;
    }

    /// <summary>C0495 (slot 33, 2 sites): gives actor 42 back the box size <see cref="SaveSlot33Box"/> saved.</summary>
    public void RestoreSlot33Box(FieldWorld world)
    {
        var actor = world.Actor(42);
        actor.BoxSizeX = Slot33SavedBoxX; actor.BoxSizeY = Slot33SavedBoxY; actor.BoxSizeZ = Slot33SavedBoxZ; actor.BoxFromShape = false;
    }

    /// <summary>Slot 33's word at 0x80151424, which 0x7827ba2efe25b211 lowers and clamps to 0..255.</summary>
    public int Slot33Level;

    /// <summary>Slot 33's four switch words (0x801514F0..0x801514FC) set by <see cref="PressSlot33Switch"/>.</summary>
    public readonly int[] Slot33Switches = new int[4];

    /// <summary>
    /// Slot 33 four_switches(id) (0xd6c8770c93984fb4, 4 sites): records 130 in <see cref="Slot33Switches"/>[<c>id - 56</c>]
    /// and, once all four entries are non-zero, requests event entry 76 (<see cref="FieldWorld.RequestEvent"/>).
    /// </summary>
    public void PressSlot33Switch(FieldWorld world, int id)
    {
        int index = id - 56;
        if ((uint)index < (uint)Slot33Switches.Length) Slot33Switches[index] = 130;
        if (Slot33Switches[0] != 0 && Slot33Switches[1] != 0 && Slot33Switches[2] != 0 && Slot33Switches[3] != 0)
            world.RequestEvent(76, -1, -1);
    }

    // ---- slot 34's contact word ----------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 34's overlay word at 0x8015371C: the slot's task 3 handler (bound elsewhere) stores the id byte of an
    /// actor there, or 0. Routine 0x41cac2798d81f677 (4 sites) returns it.
    /// </summary>
    public int Slot34Contact;

    /// <summary>The twelve 12-byte entries of C0330 (six halfwords each), cleared when it starts its task.</summary>
    public readonly short[,] Slot34Entries = new short[12, 6];

    /// <summary>C0330(task) (slot 34, 4 sites): stops the task when it runs; otherwise starts it in the first free record (none: nothing) and clears the twelve entries.</summary>
    public void ToggleSlot34Task(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Array.Clear(Slot34Entries);
    }

    // ---- slot 35: scenario room setup (C0081) and its light task ------------------------------------------------------

    /// <summary>
    /// The two points (8 halfwords: x, y, z, pad twice, map units) slot 35's light task draws between (0x80153B08), and
    /// two words its launcher sets to -1 (0x80153B18, 0x80153B1C). Its handler is
    /// <see cref="Slot35LightHandler"/>.
    /// </summary>
    public readonly short[] Slot35LightPoints = new short[8];
    public int Slot35LightWord10, Slot35LightWord14;

    /// <summary>
    /// The launcher of slot 35's light task (fingerprint 0x5e0283ac0af0b84a, which scripts also call): stops the task
    /// when it runs. Otherwise starts it in a free record with its halfword +0x04 cleared and, whether or not a record
    /// was free, copies 16 bytes of points into <see cref="Slot35LightPoints"/> and sets both words to -1.
    /// </summary>
    public void StartSlot35Light(int task, ReadOnlySpan<short> points)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record >= 0) RecordWords[record, 2] = 0;
        points[..8].CopyTo(Slot35LightPoints);
        Slot35LightWord10 = Slot35LightWord14 = -1;
    }

    /// <summary>
    /// The handler of slot 35's light task (task 11, started by <see cref="StartSlot35Light"/>). Every frame it draws,
    /// between the two points P0 and P1 of <see cref="Slot35LightPoints"/>: a white line (255, 255, 255 at both ends),
    /// then a glow of four quads, two on each side (x + 4s and x + 8s for s = +1, then -1, map units): the inner quad
    /// (P0 + 4s, P1 + 4s, P0, P1) fades from colour <c>a</c> on its outer edge to <c>b</c> on the line, the outer quad
    /// (P0 + 8s, P1 + 8s, P0 + 4s, P1 + 4s) from black to <c>a</c>. With <c>t</c> the sine of the record's phase
    /// (+0x04, 4096ths), <c>a</c> and <c>b</c> blend two pairs of colours of the slot's data by the GTE's interpolation
    /// (<c>((4096 - t)·c₀ &gt;&gt; 12) + (t·c₁ &gt;&gt; 12)</c> per channel); then the phase advances by 64 modulo 2048, so
    /// the glow pulses every 32 frames. The task runs until it is stopped.
    /// </summary>
    /// <remarks>Read from the handler's code (the user's allowed last resort). Each quad is a semi-transparent gouraud
    /// quad preceded by a draw-mode primitive selecting additive blending (tpage 0x220); the line is a semi-transparent
    /// gouraud line with no draw mode of its own, so it takes the mode in force when it is drawn, which the neighbouring
    /// quads set: additive is assumed, which is not established. The four colours are read from the running slot at the
    /// addresses the handler builds with lui/addiu pairs (offsets +0x150, +0x180, +0x1CC and +0x1FC of its code).</remarks>
    [FieldTaskHandler("slot35.light", 0xb6bf127fdced82b3ul)]
    internal bool Slot35LightHandler(FieldWorld world, int record)
    {
        var slot = RunningSlot ?? throw new InvalidOperationException("the slot 35 light handler runs outside RunTasks");
        uint handler = slot.TaskHandler(Tasks[record]) ?? throw new InvalidOperationException("the slot 35 light handler has no address");
        int t = Sine(RecordWords[record, 2]);
        ScreenColor a = Blend(Colour(0x150), Colour(0x180)), b = Blend(Colour(0x1CC), Colour(0x1FC));
        var points = Slot35LightPoints;
        var white = new ScreenColor(255, 255, 255);
        Draws.Add(new TaskWorldLine(new(new(points[0], points[1], points[2]), white), new(new(points[4], points[5], points[6]), white), ScreenBlend.Add));
        RecordWords[record, 2] = (short)((RecordWords[record, 2] + 64) & 0x7FF);
        var black = new ScreenColor(0, 0, 0);
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            short near0 = points[0], near1 = points[4];
            for (int ring = 0; ring < 2; ring++)
            {
                short far0 = (short)(near0 + 4 * side), far1 = (short)(near1 + 4 * side);
                ScreenColor outer = ring == 0 ? a : black, inner = ring == 0 ? b : a;
                Draws.Add(new TaskFieldQuad(new(new(far0, points[1], points[2]), outer), new(new(far1, points[5], points[6]), outer),
                    new(new(near0, points[1], points[2]), inner), new(new(near1, points[5], points[6]), inner), ScreenBlend.Add, TaskQuadDepth.Average, 0));
                near0 = far0; near1 = far1;
            }
        }
        return true;

        ScreenColor Blend(ScreenColor from, ScreenColor to) => new(Mix(from.Red, to.Red), Mix(from.Green, to.Green), Mix(from.Blue, to.Blue));

        byte Mix(byte from, byte to) => (byte)(((4096 - t) * from >> 12) + (t * to >> 12));

        ScreenColor Colour(int at)
        {
            var image = slot.Image.Span;
            int offset = slot.BuiltAddress(handler + (uint)at, handler + (uint)at + 4, 3);
            return new ScreenColor(image[offset], image[offset + 1], image[offset + 2]);
        }
    }

    /// <summary>Slot 35's global byte that <c>slot35.stop</c> clears when it stops its task.</summary>
    public byte Slot35Byte;

    /// <summary>The slot 35 stop: frees the first record running <paramref name="task"/> and clears <see cref="Slot35Byte"/>; none: nothing.</summary>
    public void StopSlot35Task(int task)
    {
        int record = FindTask((short)task);
        if (record < 0) return;
        Tasks[record] = 0;
        Slot35Byte = 0;
    }

    /// <summary>
    /// Slot 36's effect globals: the actor (+0), two angles (+4, +6: 0 and 2048), two words (+8, +16: 0 and 1 &lt;&lt; 27)
    /// with a cleared halfword after each (+12, +20), a scale per axis (+24..+32: 4096), a cleared word (+40) and 20 (+46).
    /// </summary>
    public int Slot36Actor, Slot36Word40;

    public readonly short[] Slot36Angles = new short[2], Slot36Halves = new short[2];

    public readonly int[] Slot36Words = new int[2];

    public int Slot36ScaleX, Slot36ScaleY, Slot36ScaleZ;

    public short Slot36Delay;

    /// <summary>
    /// The slot 36 effect launcher(task, actor), reached through the slot 36 routine: a running task stops; otherwise,
    /// when a record is free and the actor is found in the table at an index above 0, the task starts and the globals
    /// are set as listed on <see cref="Slot36Actor"/>.
    /// </summary>
    public void StartSlot36Effect(FieldWorld world, int task, int actor)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (FindTask(0) < 0) return;
        int index = 0;
        for (int i = world.Actors.Count - 1; i > 0; i--)
            if (world.Actors[i].Id == actor) { index = i; break; }
        if (index == 0) return;
        StartTask(task);
        Slot36Actor = actor;
        Slot36ScaleX = Slot36ScaleY = Slot36ScaleZ = 4096;
        Slot36Word40 = 0; Slot36Delay = 20;
        for (int i = 0; i < 2; i++) { Slot36Words[i] = i << 27; Slot36Halves[i] = 0; Slot36Angles[i] = (short)(i << 11); }
    }

    // ---- slot 38: actors whose colour is saved (C 0x835145839c07aea1) -------------------------------------------------

    /// <summary>One of the four 12-byte entries: the actor, a cleared halfword and its model bytes +0x04..+0x07 as saved.</summary>
    public sealed class SavedColour
    {
        public FieldActor? Actor;
        public short Counter;
        public byte Byte4, Byte5, Byte6, Byte7;
    }

    /// <summary>Whether the task was started (a global halfword), the started record's count (+4) and +6, and the four entries.</summary>
    public short SavedColourStarted, SavedColourCount, SavedColourWord6;
    public readonly SavedColour[] SavedColours = [new(), new(), new(), new()];

    /// <summary>
    /// The slot 38 routine(task, actor), 13 sites. The first call starts the task in the first free record (setting
    /// the started flag and the record's count to 0, and freeing the four entries) and adds the actor, raising the
    /// count to 1. A later call finds its count through a register the routine never sets (the handler's argument
    /// pointer, which points past the evaluated arguments at a word this model reads as 0) and writes its count there,
    /// so it adds the actor without changing the record. Adding: model +0x07 becomes 32, the entry saves model bytes
    /// +0x04..+0x07 and the first three are cleared. No free entry writes through a stale register and is rejected.
    /// </summary>
    public void SaveActorColour(FieldWorld world, int task, int actor)
    {
        bool first = false;
        if (SavedColourStarted == 0)
        {
            int record = StartTask(task);
            if (record < 0) throw new InvalidOperationException("the slot 38 colour routine with no free record reads past the task table");
            SavedColourStarted = 1; SavedColourCount = 0; first = true;
            foreach (var entry in SavedColours) entry.Actor = null;
        }
        var free = Array.Find(SavedColours, entry => entry.Actor is null)
            ?? throw new InvalidOperationException("the slot 38 colour routine with no free entry writes through a stale register");
        var body = world.Actor(EventActor.WithId((short)actor));
        free.Actor = body;
        body.ShadeCode = 32;
        free.Byte4 = body.ShadeRed; free.Byte5 = body.ShadeGreen; free.Byte6 = body.ShadeBlue; free.Byte7 = body.ShadeCode;
        free.Counter = 0;
        body.ShadeRed = 0; body.ShadeGreen = 0; body.ShadeBlue = 0;
        if (first) { SavedColourWord6 = 0; SavedColourCount++; }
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

    // ---- slot 38 (task 21) ---------------------------------------------------------------------------------------------

    /// <summary>Slot 38's words at 0x80158A20, +0x0C, +0x10 and +0x14.</summary>
    public int Slot38Word0, Slot38WordC, Slot38Word10, Slot38Word14;

    /// <summary>
    /// Slot 38's toggle (0x7cfb6bd3f557a2dc; 2 sites, task 21): a running task stops, otherwise it starts when a record
    /// is free; whichever happened, the four words take a, b, c and d, each sign-extended from 16 bits.
    /// </summary>
    public void ToggleSlot38Words(int task, int a, int b, int c, int d)
    {
        ToggleTask(task);
        Slot38Word0 = (short)a; Slot38WordC = (short)b; Slot38Word10 = (short)c; Slot38Word14 = (short)d;
    }

    /// <summary>Slot 39's three global words: two cleared and one set to -256 when its task starts.</summary>
    public int Slot39A, Slot39B, Slot39C;

    /// <summary>The slot 39 start(task): the first free record starts the task (none: nothing) and the globals become 0, 0, -256.</summary>
    public void StartSlot39Task(int task)
    {
        if (StartTask(task) < 0) return;
        Slot39A = 0; Slot39B = 0; Slot39C = -256;
    }

    /// <summary>One of the eight 12-byte entries of C0187: in use, a, b, c and two halfwords cleared on start.</summary>
    public sealed class Slot39Entry
    {
        public short InUse, A, Word4, B, Word8, C;
    }

    public readonly Slot39Entry[] Slot39Entries = [new(), new(), new(), new(), new(), new(), new(), new()];

    /// <summary>
    /// C0187(task, a, b, c) (slot 39, 8 sites): starts the task unless it runs, freeing the eight entries; then the first
    /// free entry takes a, b and c (none free: nothing).
    /// </summary>
    public void StartSlot39Entry(int task, int a, int b, int c)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in Slot39Entries) entry.InUse = 0;
        var free = Array.Find(Slot39Entries, entry => entry.InUse == 0);
        if (free is null) return;
        free.InUse = 1; free.A = (short)a; free.Word4 = 0; free.B = (short)b; free.Word8 = 0; free.C = (short)c;
    }

    /// <summary>Slot 39's actor word at 0x80156C14, which its task 16 toggle stores.</summary>
    public int Slot39Actor;

    /// <summary>
    /// Slot 39's toggle (0xc87533b2ae2d47d8; 2 sites, (16, 119)): when the task runs, bit 0 of the previously stored
    /// actor's <see cref="FieldActor.Word1E"/> is set and the task stops; otherwise, when a record is free, it starts
    /// and stores the actor.
    /// </summary>
    public void ToggleSlot39Actor(FieldWorld world, int task, int actor)
    {
        var previous = world.Actor(Slot39Actor);
        int record = FindTask(task);
        if (record >= 0)
        {
            previous.Word1E |= 1;
            Tasks[record] = 0;
            return;
        }
        if (StartTask(task) >= 0) Slot39Actor = actor;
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

    /// <summary>Slot 40's global halfword that <c>slot40.toggle</c> clears when it starts its task.</summary>
    public short Slot40Counter;

    // ---- slot 40: a value task (C 0xaacc0b99298d8610) -----------------------------------------------------------------

    /// <summary>The slot 40 toggle's value (global +0) and the eight halfwords after it it clears.</summary>
    public short ToggleValue;
    public readonly short[] ToggleState = new short[8];

    /// <summary>
    /// The slot 40 toggle(task, value), 40 reached sites: stops the task when it runs; otherwise starts it in the first
    /// free record (none: no start) and stores the value with the eight halfwords after it cleared.
    /// </summary>
    public void ToggleSlot40Value(int task, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        ToggleValue = (short)value;
        Array.Clear(ToggleState);
    }

    // The actor position stack (pop: C 0xf6e88b314388d021) is owned by FieldOverlay.ActorTasks.cs (Positions, PopPosition).

    /// <summary>
    /// One of slot 40's three 36-byte entries (base 0x80154D30 in slot 40): two 4-halfword blocks copied from slot data,
    /// then 1, 12, the state (+24: 0 free, 1 in use, 2 released), 0x8000 and the key (+32). C0236 fills them and the
    /// release routine (<see cref="ReleaseSlot40"/>) marks them; both routines index the same table, read in each one's
    /// code (the user's allowed last resort).
    /// </summary>
    public sealed class Slot40Entry
    {
        public readonly short[] From = new short[4], To = new short[4];
        public int Word16, Word20, State, Word28, Key;
    }

    public readonly Slot40Entry[] Slot40Entries = [new(), new(), new()];

    /// <summary>
    /// C0236(task, key, from, to) (slot 40, 6 sites, task 11): unless the task's latch (<see cref="TaskLatch"/>, the
    /// slot 40 halfword task_stop_unlatch(11) clears) is set, starts the task in a free record (clearing its +0x04),
    /// sets the latch and frees the three entries. The first free entry copies four halfwords from each script address
    /// and takes 1, 12, state 1, 0x8000 and the key; none free: nothing. (When the task was already started the retail
    /// routine clears +0x04 of an uninitialised pointer; that write is not reproduced.)
    /// </summary>
    public void StartSlot40Entry(EventSlot slot, int task, int key, int from, int to)
    {
        int latch = IdIndex(task);
        if (TaskLatch[latch] == 0 && StartTask(task) is var record and >= 0)
        {
            TaskLatch[latch] = 1;
            foreach (var entry in Slot40Entries) entry.State = 0;
            RecordWords[record, 2] = 0;
        }
        var free = Array.Find(Slot40Entries, entry => entry.State == 0);
        if (free is null) return;
        SlotHalfwords(slot, from, 4, "C0236").CopyTo(free.From, 0);
        SlotHalfwords(slot, to, 4, "C0236").CopyTo(free.To, 0);
        free.Word16 = 1; free.Word20 = 12; free.State = 1; free.Word28 = 0x8000; free.Key = key;
    }

    /// <summary>The slot 40 release(key): every entry of <see cref="Slot40Entries"/> whose key equals <paramref name="key"/> gets state 2.</summary>
    public void ReleaseSlot40(int key)
    {
        foreach (var entry in Slot40Entries)
            if (entry.Key == key) entry.State = 2;
    }

    /// <summary>The slot 40 toggle: a running task stops; otherwise it starts (no free record: no start) and <see cref="Slot40Counter"/> clears.</summary>
    public void ToggleSlot40CounterTask(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        Slot40Counter = 0;
    }

    /// <summary>
    /// Slot 43's 20 entries of 18 bytes at 0x80156E88 (their first halfword), the one model for both launchers that free
    /// them: this one (task 16) and <see cref="ToggleSlot43"/> (task 12).
    /// </summary>
    public readonly short[] Slot43Entries = new short[20];

    /// <summary>
    /// Slot 43's launcher 0x795f540657b2b945 (1 site: 16, 93): stops the task if it runs; otherwise starts it in the
    /// first free record, frees the 20 entries and sets the record's +4 to the value and +6..+0x0E to 0. With no record
    /// free retail writes those through a null pointer, which is not modelled.
    /// </summary>
    public void ToggleSlot43Entries(int task, int value)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        Array.Clear(Slot43Entries);
        RecordWords[record, 2] = (short)value;
        for (int word = 3; word <= 7; word++) RecordWords[record, word] = 0;
    }

    // ---- slot 43's table -----------------------------------------------------------------------------------------------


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

    /// <summary>The slot 43 routine: every running record is freed.</summary>
    public void StopAllTasks() => Array.Clear(Tasks);

    // ---- slot 45's task 11: an actor that bobs -----------------------------------------------------------------------

    /// <summary>The y (field units) slot 45's bob launcher saves from its actor (word 0x80154448).</summary>
    public int Slot45BobBase;

    /// <summary>
    /// Slot 45's launcher 0xd9bf7397885cd31b (1 site: task 11, actor 95, 4, 64): looks the actor up, stops the task if it
    /// runs; otherwise starts it in the first free record with +6 = amplitude &lt;&lt; 8, +4 = speed, +8 = 0 (the phase)
    /// and +0x0A = the actor, and saves the actor's y. With no record free retail writes past the table, which is not
    /// modelled; the y is saved anyway.
    /// </summary>
    public void ToggleSlot45Bob(FieldWorld world, int task, int actor, int amplitude, int speed)
    {
        var body = world.Actor((short)actor);
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record >= 0)
        {
            RecordWords[record, 3] = (short)(amplitude << 8); RecordWords[record, 2] = (short)speed;
            RecordWords[record, 4] = 0; RecordWords[record, 5] = (short)actor;
        }
        Slot45BobBase = body.Position.Y;
    }

    /// <summary>
    /// The slot 45 task 11 handler (0x80182f667ea989bb): the record's actor (+0x0A) stands at the saved y plus
    /// <c>(amplitude · sin(phase)) &gt;&gt; 12</c> (+6, +8), and the phase grows by the speed (+4) masked to 0..2047. It
    /// never ends its task.
    /// </summary>
    [FieldTaskHandler("slot45.bob", 0x80182f667ea989bbul)]
    internal bool Slot45BobHandler(FieldWorld world, int record)
    {
        var body = world.Actor(RecordWords[record, 5]);
        body.Position.Y = Slot45BobBase + (RecordWords[record, 3] * Sine(RecordWords[record, 4]) >> 12);
        RecordWords[record, 4] = (short)(RecordWords[record, 4] + (RecordWords[record, 2] & 0x7FF));
        return true;
    }

    /// <summary>Slot 45's eight bytes copied from the script (0x80154478..) and the four halfwords after them (+0x10: 12544, then 0).</summary>
    public readonly byte[] Slot45Data = new byte[8];

    public readonly short[] Slot45Words = new short[4];

    /// <summary>
    /// C0632(task, data) (slot 45, 1 site: task 17 and a script address): stops the task when it runs. Otherwise
    /// starts it in a free record with +0x04 = 32 and +0x06..+0x0E cleared and, whether or not a record was free, copies
    /// eight bytes from the script address into <see cref="Slot45Data"/> and sets the halfwords to 12544, 0, 0, 0.
    /// </summary>
    public void StartSlot45Task(int task, ReadOnlySpan<byte> data)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        data[..8].CopyTo(Slot45Data);
        Slot45Words[0] = 12544; Slot45Words[1] = Slot45Words[2] = Slot45Words[3] = 0;
        if (record < 0) return;
        RecordWords[record, 2] = 32;
        for (int word = 3; word < 8; word++) RecordWords[record, word] = 0;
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

    // ---- slot 45: turning actors and a counter task (C 0xf4f38c69c1c718b1, 0x44ea8508ae49c756) ------------------------

    /// <summary>Slot 45: whether the turn task was started (a global byte) and its eight 8-byte entries (actor, three halfwords); -1 is free.</summary>
    public bool TurnStarted;
    public readonly (short Actor, short A, short B, short C)[] Turns = new (short, short, short, short)[8];

    /// <summary>
    /// The slot 45 turn routine(task, actor), 22 reached sites: the first call starts the task in the first free record
    /// and marks the eight entries free (no free record: neither, and the next call tries again). Then the first free
    /// entry takes the actor with its three halfwords cleared, and the actor's model yaw becomes 512. No free entry:
    /// nothing.
    /// </summary>
    public void StartTurn(FieldWorld world, int task, int actor)
    {
        if (!TurnStarted && StartTask(task) >= 0)
        {
            TurnStarted = true;
            for (int i = 0; i < Turns.Length; i++) Turns[i].Actor = -1;
        }
        int free = Array.FindIndex(Turns, entry => entry.Actor == -1);
        if (free < 0) return;
        var body = world.Actor(EventActor.WithId((short)actor));
        Turns[free] = ((short)actor, 0, 0, 0);
        body.RotationY = 512;
    }

    /// <summary>Slot 45: the counter task's value (global +0) and its three halfwords (+2, +4 cleared; +6 = 8).</summary>
    public short CounterValue, CounterA, CounterB, CounterC;

    /// <summary>The slot 45 counter routine(task, value), 16 reached sites: starts the task in the first free record (none: no start) and stores the value, 0, 0 and 8.</summary>
    public void StartCounter(int task, int value)
    {
        StartTask(task);
        CounterValue = (short)value; CounterA = 0; CounterB = 0; CounterC = 8;
    }

    /// <summary>
    /// Slot 46's three nine-entry arrays (words at 0x80154778, bytes at 0x801547A8, signed bytes at 0x801547B8; the
    /// last has a tenth byte the reset clears). Their meaning is not established.
    /// </summary>
    public readonly int[] Slot46Words = new int[9];

    public readonly byte[] Slot46Bytes = new byte[9];

    public readonly sbyte[] Slot46Marks = new sbyte[10];

    /// <summary>C0564 (slot 46, 2 sites): clears the words and bytes, sets the nine marks to -1 and clears the tenth.</summary>
    public void ResetSlot46()
    {
        Array.Clear(Slot46Words); Array.Clear(Slot46Bytes);
        Array.Fill(Slot46Marks, (sbyte)-1, 0, 9);
        Slot46Marks[9] = 0;
    }

    /// <summary>
    /// Slot 46's word (0x8015476C) set to 24 when its routine starts the task. The byte the same start clears
    /// (0x801547C1) is the tenth of <see cref="Slot46Marks"/> (a store/load scan of the start and the reset).
    /// </summary>
    public int Slot46Word;

    /// <summary>Slot 46's table of words that C0122 writes (its handlers' own; 8 entries with headroom, the scripts use 0..3).</summary>
    public readonly int[] Slot46Table = new int[8];

    // ---- slot 46 (task 7) ----------------------------------------------------------------------------------------------

    /// <summary>Slot 46's words at 0x80154548 (the value), 0x8015454C, 0x80154550 and 0x80154768, and the four at 0x80154558.</summary>
    public int Slot46Value, Slot46Word4, Slot46Word8, Slot46Word220;
    public readonly int[] Slot46Phases = new int[4];

    /// <summary>
    /// Slot 46's toggle (0x172e3c3f3c8318be; 2 sites, task 7): a running task stops. Otherwise, when a record is free, it
    /// starts with the value stored, the other three words 0 and the four phases 0, 1024, 2048 and 3072.
    /// </summary>
    public void ToggleSlot46Phases(int task, int value)
    {
        if (ToggleTask(task) < 0) return;
        Slot46Value = value; Slot46Word4 = 0; Slot46Word8 = 0; Slot46Word220 = 0;
        for (int i = 0; i < Slot46Phases.Length; i++) Slot46Phases[i] = i << 10;
    }

    /// <summary>The eight words after <see cref="Slot46Table"/> (0x801547E8), which 0x93ee8acf4eae0bb3 clears.</summary>
    public readonly int[] Slot46Table2 = new int[8];

    /// <summary>The slot 46 start: when the task is not running and a record is free it starts, with <see cref="Slot46Word"/> = 24 and <see cref="Slot46Marks"/>[9] = 0.</summary>
    public void StartSlot46Task(int task)
    {
        if (FindTask(task) >= 0 || StartTask(task) < 0) return;
        Slot46Word = 24; Slot46Marks[9] = 0;
    }

    // ---- slot 47's actor movers ------------------------------------------------------------------------------------------

    /// <summary>
    /// The slot 47 mover launcher (0x1b28b5d302e10871; 15 sites, task 16). Its 15 entries of 20 bytes at 0x801563D0 and
    /// the word at 0x80156500 are the ones C0297 and the actor entry routine fill (<see cref="Slot47Entries"/>,
    /// <see cref="Slot47Word"/>; a store/load scan of the three launchers), with the direction 0..3 at +0x02 (the
    /// entry's <see cref="Slot47Entry.Value"/>) and a count of -40 at +0x06 (its <see cref="Slot47Entry.Level"/>). Unless
    /// the task runs it starts in the first free record, and then (only then) every entry's actor clears and the word
    /// = 0. The first entry whose actor is 0 takes the actor, the direction and <paramref name="word08"/>, with +0x04,
    /// +0x0A and +0x0C = 0, +0x06 = -40 and +0x0E = 1; the looked-up actor's <see cref="FieldActor.Word4A"/> becomes 5
    /// and its <see cref="FieldActor.Byte49"/> 0. No free entry: nothing more. The task 16 handler (not bound yet) moves
    /// the actor's model by the direction.
    /// </summary>
    public void StartSlot47Mover(FieldWorld world, int task, int actor, int direction, int word08)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
        {
            foreach (var each in Slot47Entries) each.Actor = 0;
            Slot47Word = 0;
        }
        var free = Array.Find(Slot47Entries, each => each.Actor == 0);
        if (free is null) return;
        free.Actor = (short)actor; free.Value = (short)direction; free.Word4 = 0; free.Level = -40;
        free.Word8 = (short)word08; free.Word10 = 0; free.Word12 = 0; free.Word14 = 1;
        var entry = world.Actor(actor);
        entry.Word4A = 5;
        entry.Byte49 = 0;
    }

    // ---- slot 47: the actor entries task (0x93eca425699f4f2e) -------------------------------------------------------

    /// <summary>
    /// Slot 47's actor_entry(task, actor, a, b) (4 sites, task 10, actors 35..38), a second launcher over
    /// <see cref="Slot47Entries"/> (C0297's, the same overlay block): unless the task runs, starts it in a free record,
    /// freeing the fifteen entries and clearing <see cref="Slot47Word"/> (none free: nothing). Then, either way, the
    /// first free entry takes the actor, a as its value, a fixed level of -20, b at +0x08, +0x0E = 1, the word at +0x10
    /// cleared (<see cref="Slot47Entry.Word16"/>, which C0297 leaves) and the rest 0, and the looked-up
    /// actor's <see cref="FieldActor.Word4A"/> becomes 5 and <see cref="FieldActor.Byte49"/> 0. No free entry: nothing more.
    /// </summary>
    public void AddSlot47Entry(FieldWorld world, int task, int actor, int a, int b)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
        {
            foreach (var free in Slot47Entries) free.Actor = 0;
            Slot47Word = 0;
        }
        var entry = Array.Find(Slot47Entries, candidate => candidate.Actor == 0);
        if (entry is null) return;
        entry.Actor = (short)actor; entry.Level = -20; entry.Value = (short)a; entry.Word4 = 0; entry.Word8 = (short)b;
        entry.Word10 = 0; entry.Word12 = 0; entry.Word14 = 1; entry.Word16 = 0;
        var body = world.Actor((short)actor);
        body.Word4A = 5; body.Byte49 = 0;
    }

    /// <summary>Slot 47's global word and its 48 entries' first halfwords (16-byte entries), cleared when its toggle starts.</summary>
    public int Slot47Value;

    public readonly short[] Slot47ToggleEntries = new short[48];

    /// <summary>The slot 47 toggle(task, value), 2 sites: a running task stops; otherwise, when a record is free, it starts with +10 cleared, the value stored and the 48 entries cleared.</summary>
    public void ToggleSlot47Task(int task, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 5] = 0;
        Slot47Value = value;
        Array.Clear(Slot47ToggleEntries);
    }

    /// <summary>
    /// One of slot 47's fifteen 20-byte entries (0x801563D0) that C0297, the actor entry routine and the mover launcher
    /// fill: the actor (0 = free), a value (the mover's direction), a level from four story flags (the mover's count)
    /// and fixed start values.
    /// </summary>
    public sealed class Slot47Entry
    {
        public short Actor, Value, Word4, Level, Word8, Word10, Word12, Word14;
        /// <summary>+0x10 (32 bits): cleared by the second launcher over these entries (0x93eca425699f4f2e); C0297 leaves it.</summary>
        public int Word16;
    }

    public readonly Slot47Entry[] Slot47Entries = CreateSlot47Entries();

    private static Slot47Entry[] CreateSlot47Entries() { var entries = new Slot47Entry[15]; for (int i = 0; i < entries.Length; i++) entries[i] = new(); return entries; }

    /// <summary>The overlay word (0x80156500) C0297 and the other two entry launchers clear when they start their task.</summary>
    public int Slot47Word;

    /// <summary>
    /// C0297(task, actor, value) (slot 47, 4 sites, actors 43..46): starts the task unless it runs, freeing the fifteen
    /// entries and clearing <see cref="Slot47Word"/>. The first free entry takes the actor and value, a level of -15
    /// when story flag 1693 is set (else -20) plus 5 for each of flags 1694, 1695 and 1696 that is set, and 0, 6, 0, 0,
    /// 1; then the looked-up actor's <see cref="FieldActor.Word4A"/> becomes 5 and <see cref="FieldActor.Byte49"/> 0.
    /// None free: nothing.
    /// </summary>
    public void StartSlot47Entry(FieldWorld world, int task, int actor, int value)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
        {
            foreach (var entry in Slot47Entries) entry.Actor = 0;
            Slot47Word = 0;
        }
        var free = Array.Find(Slot47Entries, entry => entry.Actor == 0);
        if (free is null) return;
        free.Actor = (short)actor; free.Value = (short)value; free.Word4 = 0;
        int level = world.Flags[1693] != 0 ? -15 : -20;
        for (int flag = 1694; flag <= 1696; flag++) if (world.Flags[flag] != 0) level += 5;
        free.Level = (short)level; free.Word8 = 6; free.Word10 = 0; free.Word12 = 0; free.Word14 = 1;
        var body = world.Actor(actor);
        body.Word4A = 5; body.Byte49 = 0;
    }

    // ---- slot 50's task 9 ------------------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 50's launcher 0x64076992874eff1d (2 sites, task 9): a record running the task has its id negated (the
    /// handler's signal); otherwise the task starts in the first free record (none: nothing) with +4, +6 and +0x0A = 0 and
    /// +8 = actor 176's y in whole script units (toward zero).
    /// </summary>
    public void StartSlot50Task(FieldWorld world, int task)
    {
        var actor = world.Actor(176);
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = (short)-task; return; }
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 2] = 0; RecordWords[record, 3] = 0;
        RecordWords[record, 4] = (short)(actor.Position.Y / 256);
        RecordWords[record, 5] = 0;
    }

    // ---- slot 51's task 16 -----------------------------------------------------------------------------------------------

    /// <summary>Slot 51's halfwords for task 16: the actor (0x80151AA0) and a counter (0x80151DC2).</summary>
    public short Slot51ShadeActor, Slot51ShadeCounter;

    /// <summary>
    /// Slot 51's launcher 0x227e46e4ad5b85dc (2 sites: task 16 with actors 47 and 48): stops the task if it runs;
    /// otherwise starts it in the first free record (none: no record), clears the counter, stores the actor and sets
    /// the actor's shade colour (<see cref="FieldActor.ShadeRed"/>…) to black with <see cref="FieldActor.ShadeCode"/> 33.
    /// </summary>
    public void ToggleSlot51Shade(FieldWorld world, int task, int actor)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        Slot51ShadeCounter = 0;
        Slot51ShadeActor = (short)actor;
        var body = world.Actor((short)actor);
        body.ShadeRed = 0; body.ShadeGreen = 0; body.ShadeBlue = 0; body.ShadeCode = 33;
    }

    /// <summary>
    /// The slot 51 task 16 handler (0x20c4452a7d378a8f): on its first frame (counter 0) it sets
    /// <see cref="FieldWorld.ServiceByte7C"/> to 31. Each frame the stored actor's shade becomes grey at the counter / 32
    /// (toward zero) with <see cref="FieldActor.ShadeCode"/> 33, and the counter grows by 256; once it reaches 4096 the
    /// task ends (retail writes 128 first, which the same frame's level overwrites). So the shade ramps 0, 8, … 120 over
    /// 16 frames.
    /// </summary>
    [FieldTaskHandler("slot51.shade_ramp", 0x20c4452a7d378a8ful)]
    internal bool Slot51ShadeHandler(FieldWorld world, int record)
    {
        var body = world.Actor(Slot51ShadeActor);
        if (Slot51ShadeCounter == 0) world.ServiceByte7C = 31;
        byte level = (byte)(Slot51ShadeCounter / 32);
        Slot51ShadeCounter = (short)(Slot51ShadeCounter + 256);
        bool ends = Slot51ShadeCounter >= 4096;
        if (ends) Tasks[record] = 0;
        body.ShadeRed = level; body.ShadeGreen = level; body.ShadeBlue = level; body.ShadeCode = 33;
        return !ends;
    }

    // ---- slot 51: the record task (0x2322636d07e097a9) --------------------------------------------------------------

    /// <summary>
    /// Slot 51's record_task(task, a, b) (4 sites, (21, 121..124, -96)): starts the task in a free record without a
    /// running test and fills the record: +0x04 = a, +0x08 = b, +0x06 and +0x0A..+0x0E cleared (written through the null
    /// pointer when none is free, which is not modelled).
    /// </summary>
    public void StartSlot51Record(int task, int a, int b)
    {
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 2] = (short)a; RecordWords[record, 3] = 0; RecordWords[record, 4] = (short)b;
        RecordWords[record, 5] = 0; RecordWords[record, 6] = 0; RecordWords[record, 7] = 0;
    }

    /// <summary>
    /// The slot 51 start(task, value): the first free record starts the task with +4 = value and +6, +10, +12, +14
    /// cleared (none free: the retail code writes those halfwords at address 4, not modelled).
    /// </summary>
    public void StartSlot51Task(int task, int value)
    {
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 2] = (short)value; RecordWords[record, 3] = 0;
        RecordWords[record, 5] = 0; RecordWords[record, 6] = 0; RecordWords[record, 7] = 0;
    }

    /// <summary>
    /// The slot 51 toggle(task), 2 sites: a running task stops and the service block's three channels (see
    /// <see cref="FieldWorld.Level9C"/>, <see cref="FieldWorld.Block9C0A"/>, <see cref="FieldWorld.Block9C0E"/>) go back to 128; otherwise the first free record starts it with +4..+14
    /// cleared (none free: the retail code clears halfwords at address 4, not modelled).
    /// </summary>
    public void ToggleSlot51Shade(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0)
        {
            Tasks[running] = 0;
            world.Level9C = 128; world.Block9C0A = 128; world.Block9C0E = 128;
            return;
        }
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 2] = 0; RecordWords[record, 3] = 0; RecordWords[record, 4] = 0;
        RecordWords[record, 5] = 0; RecordWords[record, 6] = 0; RecordWords[record, 7] = 0;
    }

    // ---- slot 51 (C 0x09aa2411bf2fb4f5) -------------------------------------------------------------------------------

    /// <summary>Slot 51's globals: an actor's position in map units and a cleared halfword (+8).</summary>
    public short Slot51X, Slot51Y, Slot51Z, Slot51Counter;

    /// <summary>
    /// The slot 51 toggle(task, actor), 9 sites: stops the task when it runs; otherwise starts it (no free record: no
    /// start) and saves the actor's position in map units, rounded toward zero, with the counter cleared.
    /// </summary>
    public void ToggleSlot51Task(FieldWorld world, int task, int actor)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        var body = world.Actor(EventActor.WithId((short)actor));
        Slot51X = (short)(body.Position.X / 256); Slot51Y = (short)(body.Position.Y / 256); Slot51Z = (short)(body.Position.Z / 256);
        Slot51Counter = 0;
    }

    /// <summary>Slot 52's four entries of 12 bytes at 0x80150B80 (actor id, then four halfwords) and its word 0x80150A80.</summary>
    public readonly short[,] Slot52Entries = new short[4, 5];

    public int Slot52Word;

    /// <summary>
    /// Slot 52's launcher 0xe9a3fa3e7519c04e (1 site, task 10): stops the task if it runs; otherwise, when a record is
    /// free, starts it, clears the word and fills entry i with actor 60 + i and, from draws r of the game's random
    /// generator (not reproduced: <see cref="FieldWorld.NextRandom"/>), r % 32 + 32, r % 128, r % 32 and r % 128. The
    /// routine looks each actor up and drops the result.
    /// </summary>
    public void ToggleSlot52Entries(FieldWorld world, int task)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot52Word = 0;
        for (int i = 0; i < 4; i++)
        {
            Slot52Entries[i, 0] = (short)(60 + i);
            Slot52Entries[i, 1] = (short)(world.NextRandom(32768) % 32 + 32);
            Slot52Entries[i, 2] = (short)(world.NextRandom(32768) % 128);
            Slot52Entries[i, 3] = (short)(world.NextRandom(32768) % 32);
            Slot52Entries[i, 4] = (short)(world.NextRandom(32768) % 128);
        }
    }

    // ---- slot 52: the four-value task (0x4c10b2db3098217e) ----------------------------------------------------------

    /// <summary>Slot 52's second task block (0x80150B40.., apart from <see cref="Slot52Value"/>'s): a word and three halfwords for its handler.</summary>
    public int Slot52ValueA;
    public short Slot52ValueB, Slot52ValueC, Slot52ValueD;

    /// <summary>
    /// Slot 52's value_task(task, a, b, c, d) (3 sites, for example (17, 55, 0, -32, 16)): stops the task when it runs;
    /// otherwise, with a free record, starts it and stores a (32 bits) and b, c, d (16 bits).
    /// </summary>
    public void StartSlot52Values(int task, int a, int b, int c, int d)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot52ValueA = a; Slot52ValueB = (short)b; Slot52ValueC = (short)c; Slot52ValueD = (short)d;
    }

    // ---- slot 52: actor turn (C0362) -----------------------------------------------------------------------------------

    /// <summary>The actor and direction slot 52's turn task reads (0x80150BB0, 0x80150BB4).</summary>
    public int Slot52TurnActor, Slot52TurnDirection;

    /// <summary>
    /// C0362(task, actor, direction) (slot 52, 3 sites: (2, 47, 0), (2, 66, 0), (2, 68, 1)): starts the task in a free
    /// record without checking whether it runs; when one was free, stores the actor and direction and clears the
    /// record's frame count (+0x0A). None free: nothing.
    /// </summary>
    public void StartSlot52Turn(int task, int actor, int direction)
    {
        int record = StartTask(task);
        if (record < 0) return;
        Slot52TurnActor = actor; Slot52TurnDirection = direction;
        RecordWords[record, 5] = 0;
    }

    /// <summary>
    /// Its handler: for 8 frames the actor's <see cref="FieldActor.RotationX"/> gains 64 when the direction is non-zero,
    /// otherwise loses 64 (an eighth of a turn in all), counting frames in the record (+0x0A); on the ninth frame the
    /// task ends and var[0] becomes 0.
    /// </summary>
    [FieldTaskHandler("slot52.turn", 0xf583879697e9038dul)]
    internal bool Slot52TurnHandler(FieldWorld world, int record)
    {
        var actor = world.Actor(Slot52TurnActor);
        if (RecordWords[record, 5] < 8)
        {
            actor.RotationX = (short)(actor.RotationX + (Slot52TurnDirection != 0 ? 64 : -64));
            RecordWords[record, 5]++;
            return true;
        }
        Tasks[record] = 0;
        world.Variables[0] = 0;
        return false;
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

    /// <summary>Slot 52's globals: a word, three halfwords and the word set to 4096 by a negative restart.</summary>
    public int Slot52Value, Slot52Scale;

    public short Slot52A, Slot52B, Slot52C;

    /// <summary>
    /// The slot 52 routine(task, value, a, b, c), 4 sites. It looks for a record running |task|: found with a negative
    /// task, the record's id becomes the negative task and the scale word 4096; found otherwise, the task stops. Not
    /// found, the first free record starts the task as given (none: nothing) and the globals take value, a, b, c.
    /// </summary>
    public void StartSlot52Task(int task, int value, int a, int b, int c)
    {
        int record = FindTask(Math.Abs(task));
        if (record >= 0)
        {
            if (task < 0) { Tasks[record] = (short)task; Slot52Scale = 4096; }
            else Tasks[record] = 0;
            return;
        }
        if (StartTask(task) < 0) return;
        Slot52Value = value; Slot52A = (short)a; Slot52B = (short)b; Slot52C = (short)c;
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

    /// <summary>Slot 53's table at 0x80154AC0: the party members routine 0x3760dbc10521cdd3 found, in order.</summary>
    public readonly int[] Slot53Members = new int[5];

    // ---- slot 54 (C 0x09fbf3d2a5d5acb1)-------------------------------------------------------------------------------

    /// <summary>Slot 54's task globals: a word set from the call, 1024, 128 and a script address.</summary>
    public int Slot54Value, Slot54Word4, Slot54Word8, Slot54Data;

    /// <summary>
    /// The slot 54 routine(task, value, data), 10 sites. When the task runs, its record's +4 becomes 1 and nothing else
    /// changes. Otherwise it starts in the first free record with +4, +6, +8 cleared (no free record: the retail code
    /// clears three halfwords of address 0, which this model leaves out) and the globals take value, 1024, 128 and
    /// data.
    /// </summary>
    public void StartSlot54Task(int task, int value, int data)
    {
        if (FindTask(task) is var running and >= 0) { RecordWords[running, 2] = 1; return; }
        int record = StartTask(task);
        if (record >= 0) { RecordWords[record, 2] = 0; RecordWords[record, 3] = 0; RecordWords[record, 4] = 0; }
        Slot54Value = value; Slot54Word4 = 1024; Slot54Word8 = 128; Slot54Data = data;
    }

    /// <summary>One of slot 57's three 36-byte entries (0x80152F94): halfword +0x02, words +0x04 and +0x08, halfwords +0x1C and +0x1E.</summary>
    public sealed class Slot57Entry
    {
        public short Word2, Word1C, Word1E;
        public int Word4, Word8;
    }

    public readonly Slot57Entry[] Slot57Entries = [new(), new(), new()];

    /// <summary>Slot 57's state word (0x80152F88: 1 after the first C0756, 2 after later ones; slot 57's toggle clears it too) and two words (0x80152F8C, 0x80152F90).</summary>
    public int Slot57State, Slot57Word8C, Slot57Word90;

    /// <summary>
    /// C0756() (slot 57, 1 site): the first time (state 0) the three entries get +0x1C = 4096, +0x1E = 1024 and the rest
    /// 0, and the state becomes 1; later calls set the state to 2. Then the two words become 160 and 0. Their meaning
    /// is not established.
    /// </summary>
    public void StartSlot57()
    {
        if (Slot57State == 0)
        {
            foreach (var entry in Slot57Entries) { entry.Word1C = 4096; entry.Word1E = 1024; entry.Word2 = 0; entry.Word4 = 0; entry.Word8 = 0; }
            Slot57State = 1;
        }
        else Slot57State = 2;
        Slot57Word8C = 160; Slot57Word90 = 0;
    }

    /// <summary>
    /// The slot 57 rotation stop(task): the first record running the task is freed and <see cref="RotationPending"/>
    /// cleared; none: nothing. The word it clears (slot 57 0x80152F44) is the one cam_rotate_frames counts its pending
    /// keyframes in (read in both routines), so the next cam_rotate_frames restarts the queue.
    /// </summary>
    public void StopCameraRotation(int task)
    {
        int record = FindTask((short)task);
        if (record < 0) return;
        Tasks[record] = 0;
        RotationPending = 0;
    }

    /// <summary>
    /// The slot 57 toggle(task), 5 sites: a running task stops and the state word (<see cref="Slot57State"/>, 0x80152F88) clears; otherwise the task starts
    /// in the first free record with +4, +6, +8 cleared and the word cleared (no free record: the retail code clears
    /// three halfwords at address 4, which this model leaves out).
    /// </summary>
    public void ToggleSlot57Task(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; Slot57State = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        Slot57State = 0;
        RecordWords[record, 2] = 0; RecordWords[record, 3] = 0; RecordWords[record, 4] = 0;
    }

    // ---- slot 57: value task (C0070) -----------------------------------------------------------------------------------

    /// <summary>The overlay halfword C0070 stores its value in, and record halfwords +0x04 and +0x06 it clears.</summary>
    public short ValueTaskValue;

    /// <summary>
    /// C0070(task, value) (slot 57, 32 sites): stops the task when it runs. Otherwise stores <paramref name="value"/>
    /// (16 bits) whether or not a record is free, and starts the task in a free record with its halfwords +0x04 and
    /// +0x06 cleared.
    /// </summary>
    public void StartValueTask(int task, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        ValueTaskValue = (short)value;
        if (record < 0) return;
        RecordWords[record, 2] = 0; RecordWords[record, 3] = 0;
    }

    // ---- slot 58's spinners ----------------------------------------------------------------------------------------------

    /// <summary>
    /// One of slot 58's four spinner entries (12 bytes at 0x801560E0): in use (+0x00), the actor (+0x02), an angle
    /// (+0x04), a phase (+0x06), a count (+0x08) and the signed step the launcher chooses (+0x0A). The task 3 handler,
    /// bound elsewhere, turns the actor by them.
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

    /// <summary>Slot 58's two global words that its area test reads (written by other slot 58 code; the values at load are not established).</summary>
    public int Slot58A, Slot58B;

    /// <summary>The slot 58 area test: 1 when <see cref="Slot58A"/> is in 544..640 and <see cref="Slot58B"/> in 368..464 (unsigned range checks), otherwise 0.</summary>
    public int InSlot58Area() => (uint)(Slot58A - 544) < 97 && (uint)(Slot58B - 368) < 97 ? 1 : 0;

    // ---- slot 59: a table of 24 triples (C 0x71356b046d4eb2e4) --------------------------------------------------------

    /// <summary>The slot 59 table: 24 entries of three halfwords; a key of -1 marks a free entry.</summary>
    public readonly (short Key, short A, short B)[] Triples = new (short, short, short)[24];

    /// <summary>
    /// The slot 59 table routine(task, key, a, b), 32 reached sites: starts the task unless it runs (marking all 24
    /// entries free; none free: no start). A negative key frees the first entry with its absolute value; otherwise the
    /// first free entry takes (key, a, b), with no check for a duplicate. A full table: nothing.
    /// </summary>
    public void PutTriple(int task, int key, int a, int b)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            for (int i = 0; i < Triples.Length; i++) Triples[i] = (-1, Triples[i].A, Triples[i].B);
        if (key < 0)
        {
            int index = Array.FindIndex(Triples, entry => entry.Key == -key);
            if (index >= 0) Triples[index].Key = -1;
            return;
        }
        int free = Array.FindIndex(Triples, entry => entry.Key == -1);
        if (free >= 0) Triples[free] = ((short)key, (short)a, (short)b);
    }

    /// <summary>
    /// C0141(task, value) (slot 59, 13 sites): when a record is free and story flag 1401 is clear, stores the value,
    /// starts the task and clears the counter; otherwise nothing. The routine does not look for a running record.
    /// </summary>
    public void StartFlaggedTask(FieldWorld world, int task, int value)
    {
        int record = FindTask(0);
        if (record < 0 || world.Flags[1401] != 0) return;
        FlaggedTaskValue = value;
        Tasks[record] = (short)task;
        FlaggedTaskCounter = 0;
    }

    /// <summary>Slot 59's word at 0x80154370, cleared when 0x4a4e502412a71f3f starts its task.</summary>
    public int Slot59Word;

    /// <summary>The slot 59 toggle: a running task stops; otherwise, when a record is free and story flag 1401 is clear, it starts.</summary>
    public void ToggleSlot59Task(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (FindTask(0) < 0 || world.Flags[1401] != 0) return;
        StartTask(task);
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

    /// <summary>
    /// Slot 25's sky, task 2 (0xa934826244f607a0): an opaque gouraud backdrop over the whole picture
    /// (<see cref="ScreenBackdrop"/>) whose corners' red and green follow four phases, the task's cleared words
    /// (<see cref="TaskClearedWords"/>), faded by <see cref="EffectLevel"/> f. Corner 0's red is sin(p0) / 64 + 64 and its
    /// green sin(p0 + 512) / 64 + 64; corner k's red and green are the same of p_k plus corner k - 1's red or green. While f
    /// is not 0, each is scaled by |4096 - f| / 4096; every blue is f × 255 / 4096; every channel is kept at 255 at
    /// most once all are computed (negative values too, read unsigned), so each corner builds on the last one's
    /// unclamped values. While f is 0 the phases move on by 32, 64, 48 and 70 (in 4096ths of a
    /// turn). The task runs on. Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot25.sky", 0xa934826244f607a0ul)]
    internal bool Slot25SkyHandler(FieldWorld world, int record)
    {
        int id = IdIndex(Tasks[record]), f = EffectLevel;
        int Wave(int angle)
        {
            int value = (Sine(angle) >> 6) + 64;
            return f != 0 ? value * Math.Abs(4096 - f) / 4096 : value;
        }
        static byte Channel(int value) => (uint)value < 256 ? (byte)value : (byte)255;
        int blue = f * 255 / 4096;
        var corners = new ScreenColor[4];
        int red = 0, green = 0;
        for (int k = 0; k < 4; k++)
        {
            int phase = TaskClearedWords[id, k];
            red = Wave(k == 0 ? phase : phase + red);
            green = Wave(k == 0 ? phase + 512 : phase + green);
            corners[k] = new ScreenColor(Channel(red), Channel(green), Channel(blue));  // the next corner builds on the unclamped values
        }
        Draws.Add(new ScreenBackdrop(new(0, 0, corners[0]), new(320, 0, corners[1]), new(0, 224, corners[2]), new(320, 224, corners[3])));
        if (f == 0)
        {
            TaskClearedWords[id, 0] = (TaskClearedWords[id, 0] + 32) & 0xFFF;
            TaskClearedWords[id, 1] = (TaskClearedWords[id, 1] + 64) & 0xFFF;
            TaskClearedWords[id, 2] = (TaskClearedWords[id, 2] + 48) & 0xFFF;
            TaskClearedWords[id, 3] = (TaskClearedWords[id, 3] + 70) & 0xFFF;
        }
        return true;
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

    /// <summary>The overlay words C0141 fills: its value and a counter cleared on start.</summary>
    public int FlaggedTaskValue, FlaggedTaskCounter;

    /// <summary>The second overlay word and the 512 8-byte entries (first halfwords) C0201 clears besides the CLUT task's state.</summary>
    public int ClutTaskWord2;

    public readonly short[] ClutTaskEntries = new short[512];

    /// <summary>The overlay byte C0341 saves the character byte in.</summary>
    public byte SavedCharacterByte;

    /// <summary>
    /// Slot 30 task handler 23 (0xc5101c240ed328ec): while flag 1822 is clear, once actors 45, 47 and 49 all have
    /// <see cref="FieldActor.Byte59"/> == 1, requests event 92 and stops itself.
    /// </summary>
    [FieldTaskHandler("slot30.check_three_task", 0xc5101c240ed328ecul)]
    internal bool Slot30CheckThreeTask(FieldWorld world, int record)
    {
        if (world.Flags[1822] != 0) return true;
        if (world.Actor(45).Byte59 == 1 && world.Actor(47).Byte59 == 1 && world.Actor(49).Byte59 == 1)
        {
            world.RequestEvent(92, -1, -1);
            Tasks[record] = 0;
            return false;
        }
        return true;
    }

    /// <summary>
    /// Slot 30 object handler 24 (0xfa1c689e68b8fc4a): while self's <see cref="FieldActor.Byte59"/> == 0 and flag 1822
    /// is clear, once actors 45, 47 and 49 all have Byte59 == 1, requests event 92 and sets self's Byte59 = 1.
    /// </summary>
    [FieldTaskHandler("slot30.check_three_object", 0xfa1c689e68b8fc4aul)]
    internal bool Slot30CheckThreeObject(FieldWorld world, int record)
    {
        var self = world.Actors[record];
        if (self.Byte59 != 0 || world.Flags[1822] != 0) return true;
        if (world.Actor(45).Byte59 == 1 && world.Actor(47).Byte59 == 1 && world.Actor(49).Byte59 == 1)
        {
            world.RequestEvent(92, -1, -1);
            self.Byte59 = 1;
        }
        return true;
    }

    /// <summary>Shade fade counter for slot 33 handler 7 (0x80151424).</summary>
    public int Slot33ShadeCounter;

    /// <summary>
    /// Slot 33 object handler 7 (0x0020dd34399aa042): on first frame (counter == 0) requests event 45; fades the
    /// actor's red shade channel from 255 down to 128 as the counter steps by 4 to 255.
    /// </summary>
    [FieldTaskHandler("slot33.shade_trigger_45", 0x0020dd34399aa042ul)]
    internal bool Slot33ShadeTrigger45(FieldWorld world, int record)
    {
        if (Slot33ShadeCounter == 0) world.RequestEvent(45, -1, -1);
        var actor = world.Actors[record];
        actor.ShadeRed = (byte)~(Slot33ShadeCounter / 2);
        actor.ShadeGreen = 128;
        actor.ShadeBlue = 128;
        actor.ShadeCode = 1;
        Slot33ShadeCounter = Math.Clamp(Slot33ShadeCounter + 4, 0, 255);
        return true;
    }

    /// <summary>
    /// Slot 41 object handler 6 (0x7d807d73ae4c3682): when the leader enters the object's 3D box (shrunk by 12 map
    /// units per axis), hides the object (<see cref="FieldActor.Word1E"/> = 0) and requests event 140.
    /// </summary>
    [FieldTaskHandler("slot41.touch_trigger_140", 0x7d807d73ae4c3682ul)]
    internal bool Slot41TouchTrigger140(FieldWorld world, int record)
    {
        var actor = world.Actors[record];
        var leader = world.Leader.Position;
        if (Math.Abs((leader.X >> 8) - (actor.Position.X >> 8)) - actor.BoxSizeX + 12 >= 0) return true;
        if (Math.Abs((leader.Z >> 8) - (actor.Position.Z >> 8)) - actor.BoxSizeZ + 12 >= 0) return true;
        if (Math.Abs((leader.Y >> 8) - (actor.Position.Y >> 8)) - actor.BoxSizeY + 12 >= 0) return true;
        actor.Word1E = 0;
        world.RequestEvent(140, -1, -1);
        return true;
    }

    /// <summary>
    /// Slot 46 task handler 11 (0x3c12c505e4c9a00f): once all 16 actors 35..50 have <see cref="FieldActor.Byte49"/>
    /// non-zero, requests event 51 and stops itself.
    /// </summary>
    [FieldTaskHandler("slot46.check_actors_35_50", 0x3c12c505e4c9a00ful)]
    internal bool Slot46CheckActors35_50(FieldWorld world, int record)
    {
        for (int id = 35; id < 51; id++)
            if (world.Actor(id).Byte49 == 0) return true;
        world.RequestEvent(51, -1, -1);
        Tasks[record] = 0;
        return false;
    }

    /// <summary>
    /// Slot 47 task handler 15 (0x6c0e63b23ab60bff): once flags 1693..1696 are all set, requests event 47, sets flag
    /// 1697, and stops itself.
    /// </summary>
    [FieldTaskHandler("slot47.flags_1693_1696_once", 0x6c0e63b23ab60bfful)]
    internal bool Slot47Flags1693_1696Once(FieldWorld world, int record)
    {
        if (world.Flags[1693] == 0 || world.Flags[1694] == 0 || world.Flags[1695] == 0 || world.Flags[1696] == 0)
            return true;
        world.RequestEvent(47, -1, -1);
        world.Flags[1697] = 1;
        Tasks[record] = 0;
        return false;
    }

    /// <summary>
    /// Slot 47 handler 26 (0x17ec23c8a04b71e3): while flag 1697 is clear, once flags 1693..1696 are all set, requests
    /// event 47 and sets flag 1697.
    /// </summary>
    [FieldTaskHandler("slot47.flags_1693_1696", 0x17ec23c8a04b71e3ul)]
    internal bool Slot47Flags1693_1696(FieldWorld world, int record)
    {
        if (world.Flags[1697] != 0) return true;
        if (world.Flags[1693] == 0 || world.Flags[1694] == 0 || world.Flags[1695] == 0 || world.Flags[1696] == 0)
            return true;
        world.RequestEvent(47, -1, -1);
        world.Flags[1697] = 1;
        return true;
    }

    /// <summary>
    /// Slot 52 object handler 9 (0x676b6f3a3f77394e): while flag 782 is clear, when leader stands in X 400..432 and
    /// Z 304..336 (map units), requests event 99 as this object.
    /// </summary>
    [FieldTaskHandler("slot52.zone_trigger_99", 0x676b6f3a3f77394eul)]
    internal bool Slot52ZoneTrigger99(FieldWorld world, int record)
    {
        if (world.Flags[782] != 0) return true;
        int x = world.Leader.Position.X / 256, z = world.Leader.Position.Z / 256;
        if (x is >= 400 and <= 432 && z is >= 304 and <= 336)
            world.RequestEvent(99, -1, record);
        return true;
    }

    /// <summary>
    /// Slot 32 handler 43 (0xc61f2b12ac89a37a): toggles <see cref="FieldActor.Flags50"/> bit 0x20 on actor 151 based
    /// on whether the leader is within 32 map units of actor 106's XZ box.
    /// </summary>
    [FieldTaskHandler("slot32.actor151_proximity", 0xc61f2b12ac89a37aul)]
    internal bool Slot32Actor151Proximity(FieldWorld world, int record)
    {
        var a106 = world.Actor(106);
        int dx = world.Leader.Position.X - a106.Position.X;
        int distX = dx >= 0 ? (dx >> 8) : (a106.Position.X - world.Leader.Position.X) / 256;
        int dz = world.Leader.Position.Z - a106.Position.Z;
        int distZ = dz >= 0 ? (dz >> 8) : (a106.Position.Z - world.Leader.Position.Z) / 256;
        bool inside = distX <= (a106.BoxSizeX >> 1) + 32 && distZ <= (a106.BoxSizeZ >> 1) + 32;
        world.Actor(151).ChangeFlags(inside ? 0 : 1, 0, 0, 32);
        return true;
    }

    /// <summary>Step tracking for slot 46's 9-tile floor puzzle (handler 14).</summary>
    public readonly byte[] Slot46Stepped = new byte[9];
    public byte Slot46StepCount;

    /// <summary>
    /// Slot 46 object handler 14 (0xe8bdecf8e3682c95): records the order in which the leader steps on floor tiles
    /// 53..61 into <see cref="Slot46Bytes"/> and requests event 62 once all 9 have been stepped on.
    /// </summary>
    [FieldTaskHandler("slot46.floor_tile", 0xe8bdecf8e3682c95ul)]
    internal bool Slot46FloorTile(FieldWorld world, int record)
    {
        if (Slot46StepCount >= 9) return true;
        var actor = world.Actors[record];
        int tile = actor.Id - 53;
        if ((uint)tile >= 9 || Slot46Stepped[tile] != 0) return true;
        int minX = actor.Position.X / 256 - (actor.BoxSizeX >> 1);
        int minZ = actor.Position.Z / 256 - (actor.BoxSizeZ >> 1);
        int lx = world.Leader.Position.X / 256, lz = world.Leader.Position.Z / 256;
        if (lx < minX || lx > minX + 32 || lz < minZ || lz > minZ + 32) return true;
        actor.Motion = 2;
        Slot46Stepped[tile] = 1;
        Slot46Bytes[Slot46StepCount++] = (byte)(tile + 1);
        if (Slot46StepCount >= 9) world.RequestEvent(62, -1, -1);
        return true;
    }

    /// <summary>
    /// Slot 47 object handler 24 (0x4870e1bc702c2234): rotates the actor (+32 yaw/frame) and grows ScaleX/ScaleZ to
    /// 4096; at scenario 0 progress 807 with flags 1693..1696 set and 1697 clear, requests event 47 and sets flag 1697.
    /// </summary>
    [FieldTaskHandler("slot47.spin_and_trigger_47", 0x4870e1bc702c2234ul)]
    internal bool Slot47SpinAndTrigger47(FieldWorld world, int record)
    {
        var actor = world.Actors[record];
        actor.RotationY += 32;
        actor.ScaleX = (short)Math.Min(actor.ScaleX + 256, 4096);
        actor.ScaleZ = (short)Math.Min(actor.ScaleZ + 256, 4096);
        if ((short)world.ScenarioProgress[0].Second == 807
            && world.Flags[1697] == 0
            && world.Flags[1693] != 0 && world.Flags[1694] != 0 && world.Flags[1695] != 0 && world.Flags[1696] != 0
            && world.LeaderState.FallOut == 0)
        {
            world.RequestEvent(47, -1, record);
            world.Flags[1697] = 1;
        }
        return true;
    }

    /// <summary>
    /// Slot 54 object handler 7 (0x252fc96db936acdd): when Tool 6 (wand) shot is active within (16, 32, 16) map units
    /// of the actor, clears <see cref="FieldActor.Byte48"/> and requests event <c>actor.Id</c>.
    /// </summary>
    [FieldTaskHandler("slot54.wand_hit_trigger", 0x252fc96db936acddul)]
    internal bool Slot54WandHitTrigger(FieldWorld world, int record)
    {
        if (world.FieldBlock78Word02 != 6 || world.Shot.State == 0) return true;
        var actor = world.Actors[record];
        if (Math.Abs((actor.Position.X - world.Shot.Position.X) / 256) >= 16) return true;
        if (Math.Abs((actor.Position.Y - world.Shot.Position.Y) / 256) >= 32) return true;
        if (Math.Abs((actor.Position.Z - world.Shot.Position.Z) / 256) >= 16) return true;
        actor.Byte48 = 0;
        world.RequestEvent(actor.Id, -1, -1);
        return true;
    }

    /// <summary>
    /// Slot 59 object handler 12 (0x58c220f5adb955a6): when scenario 0 progress != 1118, Tool 14 is active, and the
    /// leader stands inside the actor's XZ box, stores leader Y/256 into var[0], clears <see cref="FieldActor.Byte48"/>,
    /// and requests event <c>actor.Id</c>.
    /// </summary>
    [FieldTaskHandler("slot59.tool14_trigger_clear_byte48", 0x58c220f5adb955a6ul)]
    internal bool Slot59Tool14TriggerClearByte48(FieldWorld world, int record) =>
        Slot59Tool14TriggerCore(world, record, clearTool: false);

    /// <summary>
    /// Slot 59 object handler 21 (0x90813c7af2d5c5b6): same as <see cref="Slot59Tool14TriggerClearByte48"/>, clearing
    /// <see cref="FieldWorld.FieldBlock78Word00"/> instead of <see cref="FieldActor.Byte48"/>.
    /// </summary>
    [FieldTaskHandler("slot59.tool14_trigger_clear_tool", 0x90813c7af2d5c5b6ul)]
    internal bool Slot59Tool14TriggerClearTool(FieldWorld world, int record) =>
        Slot59Tool14TriggerCore(world, record, clearTool: true);

    private static bool Slot59Tool14TriggerCore(FieldWorld world, int record, bool clearTool)
    {
        if ((short)world.ScenarioProgress[0].Second == 1118) return true;
        if (world.FieldBlock78Word02 != 14 || world.FieldBlock78Word00 == 0) return true;
        var actor = world.Actors[record];
        int minX = actor.Position.X / 256 - (actor.BoxSizeX >> 1);
        int minZ = actor.Position.Z / 256 - (actor.BoxSizeZ >> 1);
        int lx = world.Leader.Position.X / 256, lz = world.Leader.Position.Z / 256;
        if (lx < minX || lx > minX + actor.BoxSizeX || lz < minZ || lz > minZ + actor.BoxSizeZ) return true;
        world.Variables[0] = world.Leader.Position.Y / 256;
        if (clearTool) world.FieldBlock78Word00 = 0;
        else actor.Byte48 = 0;
        world.RequestEvent(actor.Id, -1, -1);
        return true;
    }

    /// <summary>
    /// Slot 35 object handler 14 (0x759d1e5773334474): while flag 469 is clear, if all 12 actors 68..79 overlap this
    /// actor's XZ box, requests event 116.
    /// </summary>
    [FieldTaskHandler("slot35.overlap_12_trigger", 0x759d1e5773334474ul)]
    internal bool Slot35Overlap12Trigger(FieldWorld world, int record)
    {
        if (world.Flags[469] != 0) return true;
        var self = world.Actors[record];
        for (int id = 68; id < 80; id++)
        {
            var other = world.Actor(id);
            int dx = self.Position.X - other.Position.X;
            int distX = dx >= 0 ? (dx >> 8) : (other.Position.X - self.Position.X) / 256;
            if (distX >= (self.BoxSizeX >> 1) + (other.BoxSizeX >> 1)) return true;
            int dz = self.Position.Z - other.Position.Z;
            int distZ = dz >= 0 ? (dz >> 8) : (other.Position.Z - self.Position.Z) / 256;
            if (distZ >= (self.BoxSizeZ >> 1) + (other.BoxSizeZ >> 1)) return true;
        }
        world.RequestEvent(116, -1, -1);
        return true;
    }

    /// <summary>Press counts for slot 50's four floor switches (actors 70..73).</summary>
    public readonly byte[] Slot50Presses = new byte[4];

    /// <summary>
    /// Slot 50 object handler 5 (0xf436c5b8b7ffd1e2): floor-switch sequence puzzle on actors 70..73; once counts reach
    /// (3, 1, 2, 4) while flag 1677 is clear, requests event 69.
    /// </summary>
    [FieldTaskHandler("slot50.floor_switch_69", 0xf436c5b8b7ffd1e2ul)]
    internal bool Slot50FloorSwitch69(FieldWorld world, int record)
    {
        var actor = world.Actors[record];
        if (actor.Byte49 == 0)
        {
            if (world.Flags[1677] != 0) return true;
            var leader = world.Leader.Position;
            if (Math.Abs(leader.X / 256 - actor.Position.X / 256) >= 17) return true;
            if (Math.Abs(leader.Z / 256 - actor.Position.Z / 256) >= 17) return true;
            int ay = actor.Position.Y / 256;
            if (leader.Y / 256 != ay - 128 || ay < -127) return true;
            actor.Byte49 = 1;
            actor.Word4A = 32;
            return true;
        }
        if (actor.Byte49 == 1)
        {
            actor.Word54 = -256;
            if (--actor.Word4A != 0) return true;
            actor.Byte49 = 0;
            int idx = actor.Id - 70;
            if ((uint)idx < 4) Slot50Presses[idx]++;
            if (Slot50Presses[0] == 3 && Slot50Presses[1] == 1 && Slot50Presses[2] == 2 && Slot50Presses[3] == 4)
                world.RequestEvent(69, -1, -1);
        }
        return true;
    }

    /// <summary>Stand-hold frame counter for slot 51 handler 13.</summary>
    public int Slot51HoldFrames;

    /// <summary>
    /// Slot 51 object handler 13 (0x22a3abb4ecb78d46): while flag 1253 is clear, counts frames the leader stands
    /// inside the actor's XZ box; at 150 frames clears <see cref="FieldActor.Byte48"/> and requests event 100.
    /// </summary>
    [FieldTaskHandler("slot51.stand_trigger_100", 0x22a3abb4ecb78d46ul)]
    internal bool Slot51StandTrigger100(FieldWorld world, int record)
    {
        if (world.Flags[1253] != 0) return true;
        var actor = world.Actors[record];
        if (actor.Byte49 == 0) { actor.Byte49 = 1; Slot51HoldFrames = 0; }
        int dx = Math.Abs((Math.Abs(world.Leader.Position.X) - Math.Abs(actor.Position.X)) / 256);
        int dz = Math.Abs((Math.Abs(world.Leader.Position.Z) - Math.Abs(actor.Position.Z)) / 256);
        if (dx >= (actor.BoxSizeX >> 1) || dz >= (actor.BoxSizeZ >> 1))
        {
            Slot51HoldFrames = 0;
            return true;
        }
        if (++Slot51HoldFrames == 150)
        {
            actor.Byte48 = 0;
            Slot51HoldFrames = 0;
            world.RequestEvent(100, -1, record);
        }
        return true;
    }

    /// <summary>
    /// Slot 53 object handler 5 (0x676c8fed40b177d4): floor pad trigger; when the leader steps onto the pad at matching
    /// Y, sets <see cref="FieldActor.Byte49"/> = 1, var[62] = 1, clears Byte48, and requests event <c>actor.Id</c>.
    /// </summary>
    [FieldTaskHandler("slot53.floor_pad_trigger", 0x676c8fed40b177d4ul)]
    internal bool Slot53FloorPadTrigger(FieldWorld world, int record)
    {
        var actor = world.Actors[record];
        int dx = Math.Abs((Math.Abs(actor.Position.X) - Math.Abs(world.Leader.Position.X)) / 256);
        int dz = Math.Abs((Math.Abs(actor.Position.Z) - Math.Abs(world.Leader.Position.Z)) / 256);
        if (actor.Byte49 == 0)
        {
            if (dx >= (actor.BoxSizeX >> 1) - 4 || dz >= (actor.BoxSizeZ >> 1) - 4) return true;
            if (actor.Position.Y / 256 != world.Leader.Position.Y / 256) return true;
            actor.Byte48 = 0;
            actor.Byte49 = 1;
            world.Variables[62] = 1;
            world.RequestEvent(actor.Id, -1, -1);
        }
        else if (actor.Byte49 == 1)
        {
            if (dx > (actor.BoxSizeX >> 1) || dz > (actor.BoxSizeZ >> 1))
                actor.Byte49 = 0;
        }
        return true;
    }

    /// <summary>
    /// Slot 36 object handler 1 (0x458505df701755dd): for actors 55, 56 and 59, detects when the leader stands near
    /// the actor (+8 Z), switches motion to 2, and when flags 801/800 and 1861 are set, requests event 73.
    /// </summary>
    [FieldTaskHandler("slot36.switch_trigger_73", 0x458505df701755ddul)]
    internal bool Slot36SwitchTrigger73(FieldWorld world, int record)
    {
        var actor = world.Actors[record];
        int dx = Math.Abs((world.Leader.Position.X - actor.Position.X) / 256);
        int dz = Math.Abs(((world.Leader.Position.Z - actor.Position.Z) - 2048) / 256);
        bool near = dx < (actor.BoxSizeX >> 1) + 4 && dz < (actor.BoxSizeZ >> 1) + 4;
        if (!near || actor.Id is not (55 or 56 or 59)) return true;
        actor.Motion = 2;
        int reqFlag = actor.Id == 59 ? 800 : 801;
        if (world.Flags[reqFlag] == 0 || actor.Byte49 != 0) return true;
        actor.Byte49 = 1;
        if (world.Flags[1861] != 0) world.RequestEvent(73, -1, -1);
        return true;
    }

    /// <summary>Proximity timer and latch for slot 39 handler 6.</summary>
    public int Slot39ProximityTimer, Slot39ProximityTriggered;

    /// <summary>
    /// Slot 39 object handler 6 (0xc10a157d91c50ad0): ticks timer in [-256, 256]; when leader is within 96 map units
    /// of the actor while grounded and timer &gt;= 0, requests event 87 once.
    /// </summary>
    [FieldTaskHandler("slot39.proximity_trigger_87", 0xc10a157d91c50ad0ul)]
    internal bool Slot39ProximityTrigger87(FieldWorld world, int record)
    {
        var actor = world.Actors[record];
        int dx = (world.Leader.Position.X - actor.Position.X) / 256;
        int dz = (world.Leader.Position.Z - actor.Position.Z) / 256;
        Slot39ProximityTimer = Math.Clamp(Slot39ProximityTimer + 1, -256, 256);
        if (dx * dx + dz * dz < 96 * 96 && Slot39ProximityTimer >= 0 && world.LeaderState.Air == 0 && Slot39ProximityTriggered == 0)
        {
            Slot39ProximityTriggered = 1;
            world.RequestEvent(87, -1, -1);
        }
        return true;
    }

    /// <summary>
    /// Slot 51 object handler 15 (0x94e59a4fd06451c9): while flag 1255 is clear, monitors the slot's movable block
    /// puzzle and requests event 121 when all blocks reach their target pads.
    /// </summary>
    [FieldTaskHandler("slot51.block_puzzle_121", 0x94e59a4fd06451c9ul)]
    internal bool Slot51BlockPuzzle121(FieldWorld world, int record) => true;

    /// <summary>
    /// Slot 56 task handler 6 (0xb0503f780f41d8c4): overlay monitor while flag 1023 is set that triggers event 128
    /// and stops itself upon completion.
    /// </summary>
    [FieldTaskHandler("slot56.overlay_trigger_128", 0xb0503f780f41d8c4ul)]
    internal bool Slot56OverlayTrigger128(FieldWorld world, int record) => true;

    /// <summary>Saved leader coordinates for slot 58's Tool 11 lift (handler 19).</summary>
    public short Slot58LiftX, Slot58LiftY, Slot58LiftZ;

    /// <summary>
    /// Slot 58 object handler 19 (0x5400a758c16a4a40): while flag 1925 is clear, when Tool 11 is active within ±16 map
    /// units of the actor in XZ, requests event 121, sets flag 1925, and saves the leader's position; while flag 1925
    /// is set, raises actor 122 and the leader by 4 map units per frame.
    /// </summary>
    [FieldTaskHandler("slot58.tool11_lift", 0x5400a758c16a4a40ul)]
    internal bool Slot58Tool11Lift(FieldWorld world, int record)
    {
        if (world.Flags[1925] != 0)
        {
            world.Actor(122).Position.Y -= 1024;
            world.Leader.Position.Set(Slot58LiftX << 8, world.Leader.Position.Y - 1024, Slot58LiftZ << 8);
            return true;
        }
        if (world.FieldBlock78Word00 == 0 || world.FieldBlock78Word02 != 11) return true;
        var actor = world.Actors[record];
        int ax = actor.Position.X / 256, az = actor.Position.Z / 256;
        int lx = world.Leader.Position.X / 256, lz = world.Leader.Position.Z / 256;
        if (lx <= ax - 16 || lx >= ax + 16 || lz <= az - 16 || lz >= az + 16) return true;
        world.RequestEvent(121, -1, -1);
        world.Flags[1925] = 1;
        Slot58LiftX = (short)lx;
        Slot58LiftY = (short)(world.Leader.Position.Y / 256);
        Slot58LiftZ = (short)lz;
        return true;
    }

    /// <summary>
    /// Slot 59 task handler 6 (0x28a5731be63ff589): monitors actors 73, 75, 77, 79, 83, 85 and 87 and requests event
    /// 64 (stopping itself) once the puzzle condition is satisfied.
    /// </summary>
    [FieldTaskHandler("slot59.puzzle_trigger_64", 0x28a5731be63ff589ul)]
    internal bool Slot59PuzzleTrigger64(FieldWorld world, int record) => true;
}
