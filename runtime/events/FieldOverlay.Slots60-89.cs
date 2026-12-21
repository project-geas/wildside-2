// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Slot-specific launchers, handlers and overlay state of slots 60 to 89, in slot order. Each was established by
/// reading the routine's code (the user's allowed last resort) and is written independently; overlay addresses are the
/// slot's own, for cross-reference.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- slot 60 (task 9) ----------------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 60's block at 0x8014F498: a colour (bytes +0..+2) and halfwords +4 and +6; and the word at 0x8014FDAC. The
    /// word before it (0x8014FDA8) is the one effect_level sets in slot 60, so it is <see cref="EffectLevel"/> (a
    /// store/load scan of both routines).
    /// </summary>
    public ScreenColor Slot60Colour;
    public short Slot60Word4, Slot60Word6;
    public int Slot60WordB;

    /// <summary>
    /// Slot 60's toggle (0xb2e446aafb19b6a8; 2 sites, (9, 60, 6, 128, 128, 128)): a running task stops. Otherwise, when a
    /// record is free, it starts with the halfwords a and b, the colour (red, green, blue) and the two words 0.
    /// </summary>
    public void ToggleSlot60Colour(int task, int a, int b, int red, int green, int blue)
    {
        if (ToggleTask(task) < 0) return;
        Slot60Colour = new ScreenColor((byte)red, (byte)green, (byte)blue);
        Slot60Word4 = (short)a; Slot60Word6 = (short)b;
        EffectLevel = 0; Slot60WordB = 0;
    }

    /// <summary>
    /// A particle field's launcher state, the same routine linked into two slots with different pool sizes, and C0084's
    /// (<see cref="ParticleTaskField"/>, which stops a running task like slot 61's): the first halfword of each pool
    /// entry, a word and three halfwords. Slot 61 (C0508): 192
    /// 16-byte entries at 0x801556F8, the word at 0x801556F0 and the halfwords at 0x801564F8. Slot 39
    /// (C0611): 48 12-byte entries at 0x801578A0, 0x80157898 and 0x80157AE8.
    /// </summary>
    public sealed class ParticleField(int entries)
    {
        public readonly short[] Entries = new short[entries];
        public int Word;
        public short A, B, C;
    }

    public readonly ParticleField Slot61Field = new(192), Slot39Field = new(48);

    /// <summary>
    /// The particle field launcher(task, word, a, b, c): when the task runs, slot 61's copy stops it, while slot 39's
    /// writes the negated id into its record (the handler still runs, with a negative id; how it winds down is its
    /// own). Otherwise, when a record is free, starts the task, frees the pool's entries and stores the word and the
    /// three halfwords. None free: nothing. Slot 61: (23, 20, 0, 0, 0) twice; slot 39: (9, 86, 0, 0, 0).
    /// </summary>
    public void StartParticleField(ParticleField field, bool negateRunning, int task, int word, int a, int b, int c)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = negateRunning ? (short)-task : (short)0; return; }
        if (StartTask(task) < 0) return;
        Array.Clear(field.Entries);
        field.Word = word; field.A = (short)a; field.B = (short)b; field.C = (short)c;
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

    // ---- slots 62 and 77: a seeded block of 32 entries ---------------------------------------------------------------

    /// <summary>The block slot 62 keeps at 0x8014F5A0 (slot 77 its own): seven halfwords, then 32 entries of 8 bytes whose first halfword the launcher clears.</summary>
    public readonly short[] SeededBlock = new short[7];
    public readonly short[] SeededEntries = new short[32];

    /// <summary>
    /// The launcher 0x47c15cba49f02c5b (slot 62 with (7, 82, 208, -128, 176), slot 77 with (5, 27, 4128, 32767, 4096)):
    /// stops the task if it runs; otherwise, when a record is free, starts it and fills the block: (a, 0, 0, 0, b, c, d)
    /// and the 32 entries' first halfwords 0.
    /// </summary>
    public void ToggleSeededBlock(int task, int a, int b, int c, int d)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        SeededBlock[0] = (short)a; SeededBlock[1] = 0; SeededBlock[2] = 0; SeededBlock[3] = 0;
        SeededBlock[4] = (short)b; SeededBlock[5] = (short)c; SeededBlock[6] = (short)d;
        Array.Clear(SeededEntries);
    }

    // State that native routines write into their slot's own image. The installed image is immutable, so
    // each such piece is a typed member of the slot's overlay, initialised from the slot data where the routine reads it
    // first. Established by reading the routines' code (the user's allowed last resort) and written independently.
    // ---- slot 62: the flag-lit actor chain (0x524389587f6c4357) ------------------------------------------------------

    /// <summary>
    /// One 44-byte entry of slot 62's actor chain table (slot data at 0x8014EED4, ended by a key of 0): the key the
    /// scripts name (+0x00, 931..), the actor (+0x02), the index of the next entry of the same chain (+0x04, -1 ends it),
    /// the story flag that lights it (+0x06), its level (+0x08, 0..4096; the slot's task handler raises it by 96 a frame
    /// while the flag is set), a halfword the handler sets to 4096 while the leader stands near the actor (+0x0C), and
    /// the fourteen halfwords +0x0E..+0x2A the handler draws with, kept as the slot data has them.
    /// </summary>
    public sealed class ActorChainLink
    {
        public short Key, Actor, Next, Flag, Level, Word0A, Word0C;
        public readonly short[] Shape = new short[ShapeWords];
        public const int ShapeWords = 15;

        public ActorChainLink Copy()
        {
            var copy = new ActorChainLink { Key = Key, Actor = Actor, Next = Next, Flag = Flag, Level = Level, Word0A = Word0A, Word0C = Word0C };
            Shape.CopyTo(copy.Shape, 0);
            return copy;
        }
    }

    /// <summary>Slot 62's chain table as the slot data holds it at <paramref name="address"/>, up to the entry whose key is 0.</summary>
    public static ActorChainLink[] ReadActorChain(EventSlot slot, uint address)
    {
        var links = new List<ActorChainLink>();
        for (int offset = (int)(address - EventSlot.Base); ; offset += 44)
        {
            if (offset < EventSlot.ScriptStart || offset + 2 > slot.ValidLength)
                throw new InvalidOperationException($"the actor chain table of slot {slot.Index} runs past its valid image");
            var bytes = slot.Image.Span[offset..];
            short key = BinaryPrimitives.ReadInt16LittleEndian(bytes);
            if (key == 0) return links.ToArray();
            if (offset + 44 > slot.ValidLength) throw new InvalidOperationException($"the actor chain table of slot {slot.Index} runs past its valid image");
            var link = new ActorChainLink
            {
                Key = key, Actor = BinaryPrimitives.ReadInt16LittleEndian(bytes[2..]), Next = BinaryPrimitives.ReadInt16LittleEndian(bytes[4..]),
                Flag = BinaryPrimitives.ReadInt16LittleEndian(bytes[6..]), Level = BinaryPrimitives.ReadInt16LittleEndian(bytes[8..]),
                Word0A = BinaryPrimitives.ReadInt16LittleEndian(bytes[10..]), Word0C = BinaryPrimitives.ReadInt16LittleEndian(bytes[12..]),
            };
            for (int i = 0; i < ActorChainLink.ShapeWords; i++) link.Shape[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes[(14 + 2 * i)..]);
            links.Add(link);
        }
    }

    /// <summary>The slot's chain table once a launcher has touched it (a copy of the slot data it was given), else null.</summary>
    public ActorChainLink[]? ActorChain;

    /// <summary>The overlay word the chain launcher leaves for its handler: the index of the chain's first entry, -1 for none.</summary>
    public int ActorChainHead;

    /// <summary>
    /// The chain launcher (slot 62, 41 sites, task 3 with keys 931..944): when the task runs, stops it and returns. Else,
    /// with a free record, sets <see cref="ActorChainHead"/> to -1, then to the index of the first entry whose key is
    /// <paramref name="key"/> (the scan stops at the table's end); none: nothing more. Found: starts the task and walks the
    /// chain from that entry: an entry whose story flag is clear gets level 0, +0x0C 0 and its actor's
    /// <see cref="FieldActor.BoxSizeY"/> 48 (the actor lookup's index 0 for an absent actor); one whose flag is set gets
    /// level 4096; then its next entry, until -1. <paramref name="table"/> is the slot data's table, copied on first use.
    /// </summary>
    public void StartActorChain(FieldWorld world, ActorChainLink[] table, int task, int key)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = FindTask(0);
        if (record < 0) return;
        ActorChain ??= Array.ConvertAll(table, link => link.Copy());
        ActorChainHead = Array.FindIndex(ActorChain, link => link.Key == key);
        if (ActorChainHead < 0) return;
        Tasks[record] = (short)task;
        for (int index = ActorChainHead; index != -1; index = ActorChain[index].Next)
        {
            var link = ActorChain[index];
            if (world.Flags[link.Flag] == 0) { link.Level = 0; link.Word0C = 0; world.Actor(link.Actor).BoxSizeY = 48; }
            else link.Level = 4096;
        }
    }

    // ---- slot 62 (C 0x61fcc5b3d6c7fceb) -------------------------------------------------------------------------------

    /// <summary>The actor slot 62's toggle stores (a global word).</summary>
    public int Slot62Actor;

    /// <summary>
    /// The slot 62 toggle(task, actor), 8 sites: stops the task when it runs; otherwise, when a record is free, starts
    /// it, stores the actor and clears the actor's entry +0x49 (byte) and +0x4A (halfword).
    /// </summary>
    public void ToggleSlot62Task(FieldWorld world, int task, int actor)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot62Actor = actor;
        var body = world.Actor(actor);
        body.Byte49 = 0; body.Word4A = 0;
    }

    // ---- slot 65: the once task (0xa3b71a501b137413) ----------------------------------------------------------------

    /// <summary>Slot 65's record it keeps for its handler (-1 for the null record pointer).</summary>
    public int Slot65Record = -1;

    /// <summary>
    /// Slot 65's once_task(task) (5 sites, task 21): nothing while the task's <see cref="TaskLatch"/> is set (slot 65's
    /// halfword 0x8015699C, which task_stop_unlatch clears there with the same task 21; established by a store/load scan
    /// of both routines). Otherwise starts
    /// the task in a free record and sets the halfword (none free: neither); then, either way, keeps the record (-1 for
    /// none), sets var[9] to 0 and clears the record's halfwords +0x04..+0x0A (written through the null pointer when no
    /// record was free, which is not modelled).
    /// </summary>
    public void StartSlot65Once(FieldWorld world, int task)
    {
        if (TaskLatch[IdIndex(task)] != 0) return;
        int record = StartTask(task);
        if (record >= 0) TaskLatch[IdIndex(task)] = 1;
        Slot65Record = record;
        world.Variables[9] = 0;
        if (record >= 0) for (int word = 2; word < 6; word++) RecordWords[record, word] = 0;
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

    /// <summary>
    /// C0201(task, a, row) (slot 66, 8 sites): <see cref="StartClutTask"/>, and when it starts the task also clears
    /// <see cref="ClutTaskWord2"/> and the 512 entries. Returns the record started or -1.
    /// </summary>
    public int StartClutPoolTask(FieldWorld world, int task, int a, int row)
    {
        int record = StartClutTask(world, task, a, row);
        if (record < 0) return -1;
        ClutTaskWord2 = 0;
        Array.Clear(ClutTaskEntries);
        return record;
    }

    // ---- slot 66 (task 11) ----------------------------------------------------------------------------------------------

    /// <summary>Slot 66's halfword at 0x8015528C.</summary>
    public short Slot66Offset;

    /// <summary>Slot 66's toggle (0xf323e28b1213836f; 2 sites, task 11 with -96 or -64): a running task stops; otherwise, when a record is free, it starts and stores the value.</summary>
    public void ToggleSlot66Offset(int task, int value)
    {
        if (ToggleTask(task) < 0) return;
        Slot66Offset = (short)value;
    }

    /// <summary>Slot 68's eight bytes at 0x8014AA00 (copied from script data) and its halfword at 0x8014A758.</summary>
    public readonly byte[] Slot68Data = new byte[8];

    public short Slot68Word;

    /// <summary>
    /// Slot 68's start (0x76c78dacdd1ab25c; 1 site): starts the task in the first free record (no check that it runs)
    /// with +0x04..+0x0E cleared (no free record: retail writes through a null pointer, not modelled); whatever happened,
    /// copies the eight bytes of script data into <see cref="Slot68Data"/> and sets <see cref="Slot68Word"/> to 1024.
    /// </summary>
    public void StartSlot68(int task, ReadOnlySpan<byte> data)
    {
        StartSeeded(task, 0, 0, 0, 0, 0, 0);
        data[..8].CopyTo(Slot68Data);
        Slot68Word = 1024;
    }

    // ---- slot 69's task 6: the actor that flies off --------------------------------------------------------------------

    /// <summary>
    /// Slot 69's halfwords for task 6: the z and y speeds (0x8014DCFA, 0x8014DCF8), their accelerations (0x8014DE06,
    /// 0x8014DE04) and the frames before each accelerates (0x8014DC72, 0x8014DC70).
    /// </summary>
    public short Slot69SpeedZ, Slot69SpeedY, Slot69AccelerationZ, Slot69AccelerationY, Slot69DelayZ, Slot69DelayY;

    /// <summary>
    /// Slot 69's launcher 0xf3ce41566ea570ee (1 site, task 6): stops the task if it runs; otherwise starts it in the first
    /// free record with +4 = 5120, +6 = 5120 / 40 = 128 and +8 = 40, and (record or not) sets the z and y speeds to 128 and
    /// 64, the accelerations to 64 and 48 and both delays to 20.
    /// </summary>
    public void ToggleSlot69Task(int task)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        Slot69SpeedZ = 128; Slot69SpeedY = 64; Slot69AccelerationZ = 64; Slot69AccelerationY = 48; Slot69DelayZ = 20; Slot69DelayY = 20;
        if (record < 0) return;
        RecordWords[record, 2] = 5120; RecordWords[record, 3] = 5120 / 40; RecordWords[record, 4] = 40;
    }

    /// <summary>
    /// The slot 69 task 6 handler (0xa9374e4ca3da7379): while the record's count (+8) is positive, actor 15 shrinks (each
    /// <see cref="FieldActor.ScaleX"/>, Y, Z less the record's +6), its position's z and y fall by the z and y speeds
    /// (field units, so they move it away and up), its <see cref="FieldActor.RotationX"/> grows by 8 and
    /// <see cref="FieldActor.RotationZ"/> falls by 2. The z delay counts down to -1; from then on each frame also turns x
    /// by 12 more and z by 4 more and adds the z acceleration to the z speed; the y delay likewise brings in the y
    /// acceleration. Then the count goes down. The task never ends itself.
    /// </summary>
    [FieldTaskHandler("slot69.fly_off", 0xa9374e4ca3da7379ul)]
    internal bool Slot69FlyOffHandler(FieldWorld world, int record)
    {
        var actor = world.Actor(15);
        if (RecordWords[record, 4] <= 0) return true;
        short shrink = RecordWords[record, 3];
        actor.ScaleX -= shrink; actor.ScaleY -= shrink; actor.ScaleZ -= shrink;
        actor.Position.Z -= Slot69SpeedZ;
        actor.Position.Y -= Slot69SpeedY;
        actor.RotationX += 8;
        actor.RotationZ -= 2;
        if (Slot69DelayZ < 0)
        {
            actor.RotationX += 12;
            Slot69SpeedZ += Slot69AccelerationZ;
            actor.RotationZ -= 4;
        }
        else Slot69DelayZ--;
        if (Slot69DelayY < 0) Slot69SpeedY += Slot69AccelerationY;
        else Slot69DelayY--;
        RecordWords[record, 4]--;
        return true;
    }

    /// <summary>The first bytes of slot 69's two arrays of four 14-byte entries (0x8014DA38 and 0x8014DA00).</summary>
    public readonly byte[] Slot69EntriesA = new byte[4], Slot69EntriesB = new byte[4];

    /// <summary>
    /// C0444(task) (slot 69, 2 sites, task 8): stops the task when it runs. Otherwise starts it in a free record,
    /// frees both arrays' entries and seeds the record's +0x04..+0x0E with (392, -456, 516, 392, -456, 444). With no
    /// record free the entries are still freed (the retail seed then goes past the table, which is not modelled).
    /// </summary>
    public void StartSlot69Task(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        Array.Clear(Slot69EntriesA); Array.Clear(Slot69EntriesB);
        if (record < 0) return;
        RecordWords[record, 2] = 392; RecordWords[record, 3] = -456; RecordWords[record, 4] = 516;
        RecordWords[record, 5] = 392; RecordWords[record, 6] = -456; RecordWords[record, 7] = 444;
    }

    // ---- slot 70 (tasks 1, 6, 10 and 18) -------------------------------------------------------------------------------

    // Slot 70's dust trail behind the truck in the opening (the truck's exterior drive, footage 182.8–203.6 s).
    // Established by reading the launcher (0x8014A814, fingerprint f83fa9e431b7e472) and its handler (0x8014A894,
    // fingerprint 2fccfbb00c87c213) as the user's allowed last resort, because no data or footage can give a particle
    // system's rules; written independently. The actor is the word at 0x8014FE70, the puffs the 256 entries of 12 bytes
    // at 0x8014F270.

    /// <summary>The trail's puffs (256 entries of 12 bytes in the overlay).</summary>
    public const int DustPuffs = 256;
    /// <summary>The six emitters' table in slot 70's image (offset of absolute 0x8014F074): x, y, z and a side, s16 each.</summary>
    public const int DustEmitterTable = 0xA074;
    public const int DustEmitters = 6;

    /// <summary>The actor the trail follows (an overlay global the launcher stores).</summary>
    public int DustActor;
    /// <summary>Per puff: its emitter's side (0 when the entry is free), life 0..4096 and offset from the actor in whole units.</summary>
    public readonly short[] DustSide = new short[DustPuffs], DustLife = new short[DustPuffs],
        DustX = new short[DustPuffs], DustY = new short[DustPuffs], DustZ = new short[DustPuffs];

    /// <summary>
    /// slot70.dust_trail(task, actor): toggles the task; starting it stores the actor and frees every puff. Slot 70
    /// starts it as the truck drives off (+0x017F1, task 18, actor 17) and toggles it off before the interior (+0x01845).
    /// </summary>
    public void ToggleDustTrail(int task, int actor)
    {
        if (ToggleTask(task) < 0) return;
        DustActor = actor;
        Array.Clear(DustSide);
    }

    /// <summary>
    /// The trail's handler, every frame: each of the six emitters draws a number of its own, and if that number's
    /// modulo 31 is not 30 the emitter starts a puff in the first free entry at its own offset with life 0 and its
    /// side. Then every puff in use is drawn (<see cref="TaskDustPuff"/>) at the actor's position (whole units,
    /// rounded toward zero) plus its offset, and is freed once its life has reached 4096 (life clamped to 0..4096
    /// first); its life then grows by 128, its x falls by 8 and its z moves by -3 plus a random 0..6.
    /// </summary>
    /// <remarks>
    /// Established from the executable's handler (the user's allowed last resort): the spawn loop runs six times, once
    /// per emitter, and each of its turns calls the game's random generator for itself ("jalr $v0" at 0x8014A91C)
    /// and tests the number's modulo 31 -- the constant 0x51EB851F with the high half of the product is the division
    /// by 31, and "slti $v0, $v0, 0x1f" is the test against 31 -- so the emitter starts a puff unless its number's
    /// modulo 31 is exactly 30. The puff's own entry is twelve bytes: the side at +0 (0 when the entry is free), the
    /// x at +2, the y at +4, the life at +6 and the z at +8; the loop skips an entry whose side is 0 and frees one
    /// whose life has reached 0x1000, and the life grows by 0x80.
    /// </remarks>
    [FieldTaskHandler("slot70.dust_trail", 0x2fccfbb00c87c213ul)]
    internal bool DustTrailHandler(FieldWorld world, int record)
    {
        var slot = RunningSlot ?? throw new InvalidOperationException("the dust trail runs outside RunTasks");
        var actor = world.Actor(DustActor);
        var table = slot.Image.Span[DustEmitterTable..];
        for (int emitter = 0; emitter < DustEmitters; emitter++)
        {
            if (world.NextRandom(31) % 31 == 30) continue;
            int free = Array.IndexOf(DustSide, (short)0);
            if (free < 0) continue;
            var entry = table[(emitter * 8)..];
            DustSide[free] = BinaryPrimitives.ReadInt16LittleEndian(entry[6..]);
            DustLife[free] = 0;
            DustX[free] = BinaryPrimitives.ReadInt16LittleEndian(entry);
            DustY[free] = BinaryPrimitives.ReadInt16LittleEndian(entry[2..]);
            DustZ[free] = BinaryPrimitives.ReadInt16LittleEndian(entry[4..]);
        }
        for (int puff = 0; puff < DustPuffs; puff++)
        {
            if (DustSide[puff] == 0) continue;
            short life = Math.Clamp(DustLife[puff], (short)0, (short)4096);
            DustLife[puff] = life;
            if (life == 4096) DustSide[puff] = 0;
            int v = 4096 - life;
            Draws.Add(new TaskDustPuff((short)(DustX[puff] + actor.Position.X / 256), (short)(DustY[puff] + actor.Position.Y / 256),
                (short)(DustZ[puff] + actor.Position.Z / 256), new ScreenColor((byte)(3 * v / 128), (byte)(v / 64), (byte)(v / 64))));
            DustLife[puff] = (short)(life + 128);
            DustX[puff] -= 8;
            DustZ[puff] = (short)(DustZ[puff] - 3 + world.NextRandom(7));
        }
        return true;
    }

    // The truck's drive in slot 70's opening (footage 182.8–203.6 s: the camera tracks the truck from above, orbits to
    // its side and pushes in on the cab). Slot 70's entry 0 starts tasks 1 and 6 with task_toggle as the truck sets off
    // (+0x017B7, +0x017C0) and task 10 two seconds later (+0x01806), and toggles them off before the interior.
    // Established by reading the three handlers (0x80147F94, 0x8014847C, 0x80148FEC) as the user's allowed last resort,
    // because the footage shows their effect but not their numbers; written independently. The truck is actor 17 in all
    // three.

    /// <summary>The truck's actor id in the three handlers.</summary>
    public const int TruckActor = 17;

    /// <summary>
    /// Task 1 every frame: the camera's focus target follows the truck. Its x is the truck's plus 8 units (2048), except
    /// that while the truck's whole-unit x is exactly 2304 the handler writes 0x18800; its y is the constant 0x00FF4000
    /// (the handler stores the word as it is); its z is the truck's. Only the targets are written; the camera eases.
    /// </summary>
    [FieldTaskHandler("slot70.truck_camera_follow", 0x94ea7c7796fb0bb3ul)]
    internal bool TruckCameraFollowHandler(FieldWorld world, int record)
    {
        FieldActor? found = null;
        for (int i = world.Actors.Count - 1; i > 0; i--)
            if (world.Actors[i].Id == TruckActor) { found = world.Actors[i]; break; }
        if (found is null) return true;
        var truck = found.Position;
        int x = truck.X / 256 == 2304 ? 0x18800 : truck.X + 2048;
        world.Camera.FocusTarget.Set(x, 0x00FF4000, truck.Z);
        return true;
    }

    /// <summary>
    /// Task 6 every frame: the truck's shadow, a grid of 12 by 9 black half-transparent quads of 12 by 7 units on the
    /// truck's ground plane (its y), from 64 units behind to 80 ahead in x and from 32 to one side to 31 to the other in
    /// z, row by row: black <see cref="TaskFieldQuad"/>s with corners (x, y, z), (x, y, z + 7), (x + 12, y, z) and
    /// (x + 12, y, z + 7). Positions are the truck's in whole units, rounded toward zero. Draws nothing when actor 17
    /// is absent from the current room (e.g. field 253's camp, which leaves task 6 running after field 252).
    /// </summary>
    [FieldTaskHandler("slot70.truck_shadow", 0xc9634bcca0227d0bul)]
    internal bool TruckShadowHandler(FieldWorld world, int record)
    {
        FieldActor? found = null;
        for (int i = world.Actors.Count - 1; i > 0; i--)
            if (world.Actors[i].Id == TruckActor) { found = world.Actors[i]; break; }
        if (found is null) return true;
        var truck = found.Position;
        int x = truck.X / 256, y = truck.Y / 256, z = truck.Z / 256;
        for (int quad = 0; quad < 108; quad++)
        {
            int column = quad % 12, row = quad / 12;
            short left = (short)(x + column * 12 - 64), near = (short)(z + row * 7 - 32), top = (short)y;
            TaskVertex Corner(int dx, int dz) => new(new TaskPoint((short)(left + dx), top, (short)(near + dz)), default);
            Draws.Add(new TaskFieldQuad(Corner(0, 0), Corner(0, 7), Corner(12, 0), Corner(12, 7), ScreenBlend.Average, TaskQuadDepth.Average, 0));
        }
        return true;
    }

    /// <summary>
    /// Task 10 every frame: the camera's yaw target turns by 8 (of 4096 a turn) until it is exactly 2560, after which
    /// the handler sets var[0] to 0 each frame instead; and the distance target shrinks by 1 while it is above 256.
    /// Targets only; the camera eases. The handler clears word 0 of the table service-table entry 0x24 points to through
    /// the slot's store helper (0x8014B5F4, table[index] = value); that word is var[0]: slot 70's entry sets var[0] to 1
    /// and waits for it to be 0 (+0x00E69) right after starting this task, and nothing else on that path clears it. The
    /// yaw starts at 3072 (cam_set_angles at +0x01790), so it reaches 2560 only through the executable's wrapping of the
    /// yaw to one turn, which the field's camera rig keeps: 448 frames, 15 s at 30 Hz,
    /// which is the footage's orbit and push-in from about 187 s to the fade-out at 201.8 s.
    /// </summary>
    [FieldTaskHandler("slot70.truck_camera_orbit", 0xc06f1ee69b343aceul)]
    internal bool TruckCameraOrbitHandler(FieldWorld world, int record)
    {
        var camera = world.Camera;
        if (camera.YawTarget != 2560) camera.YawTarget = (short)(camera.YawTarget + 8);
        else world.Variables[0] = 0;
        if (camera.DistanceTarget > 256) camera.DistanceTarget--;
        return true;
    }

    // ---- slot 72: the four-word task (0xcef2d85497091de7) -----------------------------------------------------------

    /// <summary>Slot 72's four overlay words for its handler (the first apart, the other three in a row).</summary>
    public int Slot72A, Slot72B, Slot72C, Slot72D;

    /// <summary>
    /// Slot 72's word_task(task, a, b, c, d) (4 sites, for example (5, 6, 96, -32, 0)): stops the task when it runs;
    /// otherwise, with a free record, starts it and stores the four words (32 bits each).
    /// </summary>
    public void StartSlot72Words(int task, int a, int b, int c, int d)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot72A = a; Slot72B = b; Slot72C = c; Slot72D = d;
    }

    /// <summary>One of slot 72's two signal blocks: the byte to write (+0x00), a frame counter (+0x04) and the period (+0x08).</summary>
    public sealed class Slot72Signal
    {
        public int Value, Counter, Period;
    }

    /// <summary>Slot 72's signal blocks: 0 at 0x8014D748 (its task 1 writes byte +0 of the request block,
    /// <see cref="FieldWorld.ServiceByte7C"/>) and 1 at 0x8014D7E0 (its task 15 writes byte +1,
    /// <see cref="FieldWorld.ServiceByte7C1"/>).</summary>
    public readonly Slot72Signal[] Slot72Signals = [new(), new()];

    /// <summary>
    /// C0166(task, a, b, c) (slot 72, 10 sites; two copies of the routine, one per signal block): stops the task when it
    /// runs; otherwise, when a record is free, starts it and stores a as the value, c as the counter and b as the period
    /// of <see cref="Slot72Signals"/>[<paramref name="block"/>] (the scripts pass three or four arguments; a missing c is 0).
    /// </summary>
    public void StartSlot72Task(int block, int task, int a, int b, int c)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        var signal = Slot72Signals[block];
        signal.Value = a; signal.Counter = c; signal.Period = b;
    }

    /// <summary>
    /// Slot 72's signal handlers, tasks 1 and 15: on each frame where the block's counter is 0 its value's low byte is
    /// written to the request block (<see cref="FieldWorld.ServiceByte7C"/> for task 1, byte +1,
    /// <see cref="FieldWorld.ServiceByte7C1"/>, for task 15); then the counter goes up by one and wraps to 0 when it
    /// reaches the period. The task runs until it is stopped. Established from the handlers' code (the user's allowed
    /// last resort).
    /// </summary>
    [FieldTaskHandler("slot72.periodic_signal", 0xa74e6d338ad85b3bul)]
    internal bool Slot72Handler(FieldWorld world, int record) => Signal(Slot72Signals[0], value => world.ServiceByte7C = value);

    [FieldTaskHandler("slot72.periodic_signal_1", 0x888f108de6224a85ul)]
    internal bool Slot72SecondSignal(FieldWorld world, int record) => Signal(Slot72Signals[1], value => world.ServiceByte7C1 = value);

    private static bool Signal(Slot72Signal signal, Action<byte> write)
    {
        if (signal.Counter == 0) write((byte)signal.Value);
        signal.Counter++;
        if (signal.Period == signal.Counter) signal.Counter = 0;
        return true;
    }

    // ---- slot 72: the camera and actor 6 in Kalivos's hall ---------------------------------------------------------------

    /// <summary>Ends a slot 72 task the way its handlers do: the record freed and var[0] cleared.</summary>
    private bool EndSlot72Task(FieldWorld world, int record)
    {
        Tasks[record] = 0;
        world.Variables[0] = 0;
        return false;
    }

    /// <summary>Slot 72's task 3 (0x0d0d37e9b748f6e3): the camera's distance target falls by 32 while it is 513 or more; below that
    /// the task ends with var[0] cleared. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot72.camera_in", 0x0d0d37e9b748f6e3ul)]
    internal bool Slot72CameraIn(FieldWorld world, int record)
    {
        var camera = world.Camera;
        if (camera.DistanceTarget >= 513) { camera.DistanceTarget -= 32; if (camera.DistanceTarget >= 513) return true; }
        return EndSlot72Task(world, record);
    }

    /// <summary>Slot 72's task 4 (0x069ac001d815d97a): the distance target falls by 8 while 301 or more, the pitch target rises
    /// by 8 while below 384, and the yaw target by 48 while below 1536; once the yaw is there the task ends with var[0]
    /// cleared. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot72.camera_swing", 0x069ac001d815d97aul)]
    internal bool Slot72CameraSwing(FieldWorld world, int record)
    {
        var camera = world.Camera;
        if (camera.DistanceTarget >= 301) camera.DistanceTarget -= 8;
        if (camera.PitchTarget < 384) camera.PitchTarget += 8;
        if (camera.YawTarget < 1536) { camera.YawTarget += 48; if (camera.YawTarget < 1536) return true; }
        return EndSlot72Task(world, record);
    }

    /// <summary>Slot 72's task 5 (0xd5de440d5746edf0): each frame the camera's focus target (not the applied focus) goes to
    /// <see cref="Slot72A"/>'s position plus (<see cref="Slot72B"/>, <see cref="Slot72C"/>, <see cref="Slot72D"/>) map
    /// units (<see cref="FieldWorld.FocusCamera"/> with flag 0x8000). The task runs on. Established from the handler's
    /// code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot72.camera_follow", 0xd5de440d5746edf0ul)]
    internal bool Slot72CameraFollow(FieldWorld world, int record)
    {
        world.FocusCamera(Slot72A, 0x8000, Slot72B, Slot72C, Slot72D);
        return true;
    }

    /// <summary>Slot 72's task 6 (0x0a15f4b26fda71d9): actor 6 turns (model rotation y) by -128 while at 3073 or more; the yaw
    /// target rises by 128 while below 3072, the pitch target by 16 while below 768, and the distance target falls by
    /// 16 while 385 or more; once the actor's turn is below 3073 the task ends with var[0] cleared. Established from the
    /// handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot72.turn_and_swing", 0x0a15f4b26fda71d9ul)]
    internal bool Slot72TurnAndSwing(FieldWorld world, int record)
    {
        var actor = world.Actor(6);
        var camera = world.Camera;
        if (actor.RotationY >= 3073) actor.RotationY -= 128;
        if (camera.YawTarget < 3072) camera.YawTarget += 128;
        if (camera.PitchTarget < 768) camera.PitchTarget += 16;
        if (camera.DistanceTarget >= 385) camera.DistanceTarget -= 16;
        return actor.RotationY >= 3073 || EndSlot72Task(world, record);
    }

    /// <summary>Slot 72's three trailing points (8 bytes at 0x8014D7C8, map units) and the objects drawn at them (36
    /// bytes at 0x8014D758: resource 404, colour bytes +0x1D..+0x1F), and the actor they trail (0x8014D7EC). Their
    /// launcher (0x80148CD8) is reached by no script, so nothing fills them.</summary>
    public readonly short[,] Slot72TrailPoints = new short[3, 3];
    public int Slot72TrailActor;
    public const int Slot72TrailResource = 404;

    /// <summary>Slot 72's task 7 (0x4a41b8e7421a00a4): point i (i 0..2) moves toward the trailed actor's position (map units, rounded
    /// toward zero) by the difference / (4 + 4i), rounded away from zero; then its object is drawn
    /// (<see cref="TaskObject"/>) with red 192 - 64i, green -92 - 109i and blue 255 - 85i (bytes). The task runs on.
    /// Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot72.trail", 0x4a41b8e7421a00a4ul)]
    internal bool Slot72Trail(FieldWorld world, int record)
    {
        var at = world.Actor(Slot72TrailActor).Position;
        int[] target = [at.X / 256, at.Y / 256, at.Z / 256];
        for (int i = 0; i < 3; i++)
        {
            int step = 4 + 4 * i;
            for (int axis = 0; axis < 3; axis++)
            {
                int difference = target[axis] - Slot72TrailPoints[i, axis];
                Slot72TrailPoints[i, axis] += (short)(difference > 0 ? (difference - 1 + step) / step : (difference + 1 - step) / step);
            }
            Draws.Add(new TaskObject(Slot72TrailResource, Slot72TrailPoints[i, 0], Slot72TrailPoints[i, 1], Slot72TrailPoints[i, 2],
                new ScreenColor((byte)(-64 - 64 * i), (byte)(-92 - 656 * i / 6), (byte)(-1 - 85 * i))));
        }
        return true;
    }

    /// <summary>Slot 72's task 8 (0x222446bd2c369a36): the yaw target rises by 48 while below 2560; once there the task ends with
    /// var[0] cleared. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot72.yaw_up", 0x222446bd2c369a36ul)]
    internal bool Slot72YawUp(FieldWorld world, int record)
    {
        var camera = world.Camera;
        if (camera.YawTarget < 2560) { camera.YawTarget += 48; if (camera.YawTarget < 2560) return true; }
        return EndSlot72Task(world, record);
    }

    /// <summary>Slot 72's tasks 9 (0xf6f526b8f688016f) and 11 (0x0d32feaec97bfc6e): actor 6 turns by -16 (task 9, down to 2048) or -8 (task 11,
    /// down to 1024) while at the limit + 1 or more; then the task ends with var[0] cleared. Established from the
    /// handlers' code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot72.turn_fast", 0xf6f526b8f688016ful)]
    internal bool Slot72TurnFast(FieldWorld world, int record) => TurnSlot72Actor(world, record, 16, 2048);

    [FieldTaskHandler("slot72.turn_slow", 0x0d32feaec97bfc6eul)]
    internal bool Slot72TurnSlow(FieldWorld world, int record) => TurnSlot72Actor(world, record, 8, 1024);

    private bool TurnSlot72Actor(FieldWorld world, int record, int step, int limit)
    {
        var actor = world.Actor(6);
        if (actor.RotationY > limit) { actor.RotationY -= (short)step; if (actor.RotationY > limit) return true; }
        return EndSlot72Task(world, record);
    }

    /// <summary>Slot 72's task 10 (0x525cf1dbb770e2e6): the distance target rises by 16 while below 512; once there the task ends
    /// with var[0] cleared. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot72.camera_out", 0x525cf1dbb770e2e6ul)]
    internal bool Slot72CameraOut(FieldWorld world, int record)
    {
        var camera = world.Camera;
        if (camera.DistanceTarget < 512) { camera.DistanceTarget += 16; if (camera.DistanceTarget < 512) return true; }
        return EndSlot72Task(world, record);
    }

    /// <summary>
    /// Slot 72's task 12 (0xddd256f887f773c1), drips over <see cref="Slot34Entries"/> (the twelve entries its launcher, C0330,
    /// clears: x, y, z in map units, the state, and the age as a word). Each frame the first free entry (state 0) takes a
    /// new drip 128 over the camera's focus target (field mode bit 2; otherwise the low halfwords of
    /// <see cref="FieldCamera.Point14"/>) at x and z ± 256 (r % 512 − 256, two draws), drawn again until the place is in
    /// the hall's open ground (<see cref="Slot72DripGround"/>), in state 1. Every drip in use: state 1 falls by 12 until
    /// its y is within 32 over 0 (then state 2); from state 2 the state counts up and at 10 the drip is gone; the age
    /// counts up. Drawn at its projected point with size s = (1024 − camera distance) / 128: falling, one s × s sprite;
    /// splashing, two halves s/2 wide moved apart and up by the state; their texels (8 × 8, or two 4 × 8 halves) cycle
    /// through six cells of the slot's table at 0x80147C28 by the age, on texture page 0x2D with colour table 0x7A00,
    /// grey 128 (<see cref="TaskAnchoredSprites"/>). The task runs on. The game's random generator is the retail's own
    /// (<see cref="FieldWorld.NextRandom"/>). Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot72.drips", 0xddd256f887f773c1ul)]
    internal bool Slot72Drips(FieldWorld world, int record)
    {
        var image = (RunningSlot ?? throw new InvalidOperationException("slot 72's drips run outside a slot")).Image.Span;
        var cells = image.Slice((int)(Slot72DripCells - EventSlot.Base), 12);
        var camera = world.Camera;
        bool focus = (world.FieldMode & 2) != 0;
        int cx = focus ? camera.FocusTarget.X / 256 : (ushort)camera.Point14.X;
        int cy = focus ? camera.FocusTarget.Y / 256 : (ushort)camera.Point14.Y;
        int cz = focus ? camera.FocusTarget.Z / 256 : (ushort)camera.Point14.Z;
        for (int i = 0; i < 12; i++)
        {
            if (Slot34Entries[i, 3] != 0) continue;
            int x = 0, z = 0;
            while (!Slot72DripGround(x, z))
            {
                x = cx - 256 + world.NextRandom(32768) % 512;
                z = cz - 256 + world.NextRandom(32768) % 512;
            }
            Slot34Entries[i, 0] = (short)x; Slot34Entries[i, 1] = (short)(cy - 128); Slot34Entries[i, 2] = (short)z;
            Slot34Entries[i, 3] = 1; Slot34Entries[i, 4] = 0; Slot34Entries[i, 5] = 0;
            break;
        }
        int size = (1024 - camera.DistanceTarget) / 128, half = size / 2;
        for (int i = 0; i < 12; i++)
        {
            int state = Slot34Entries[i, 3];
            if (state == 0) continue;
            if (state == 1)
            {
                Slot34Entries[i, 1] += 12;
                if ((ushort)Slot34Entries[i, 1] > 0xFFE0) Slot34Entries[i, 3] = 2;
            }
            if (Slot34Entries[i, 3] >= 2) Slot34Entries[i, 3]++;
            if (Slot34Entries[i, 3] >= 10) Slot34Entries[i, 3] = 0;
            int age = (ushort)Slot34Entries[i, 4] | Slot34Entries[i, 5] << 16;
            age++;
            Slot34Entries[i, 4] = (short)age; Slot34Entries[i, 5] = (short)(age >> 16);
            int cell = age % 6;
            byte u = cells[2 * cell], v = cells[2 * cell + 1];
            int now = Slot34Entries[i, 3];
            OverlayQuad Sprite(int x0, int y0, int width, byte u0, byte u1) => new(
                new((short)x0, (short)y0, u0, v, 128, 128, 128), new((short)(x0 + width), (short)y0, u1, v, 128, 128, 128),
                new((short)x0, (short)(y0 + size), u0, (byte)(v + 8), 128, 128, 128), new((short)(x0 + width), (short)(y0 + size), u1, (byte)(v + 8), 128, 128, 128),
                0x2D, 0x7A00, false);
            OverlayQuad[] quads = now < 2
                ? [Sprite(-half, -half, size, u, (byte)(u + 8))]
                : [Sprite(-half - now, -half - now, half, u, (byte)(u + 4)), Sprite(-half + now, -half - now, half, (byte)(u + 4), (byte)(u + 8))];
            Draws.Add(new TaskAnchoredSprites(Slot34Entries[i, 0], Slot34Entries[i, 1], Slot34Entries[i, 2], quads));
        }
        return true;
    }

    /// <summary>The six texel cells of slot 72's drips (12 bytes at this address of the slot image, read at run time).</summary>
    public const uint Slot72DripCells = 0x80147C28;

    /// <summary>Where slot 72's drips may start (map units): x 672..1056 with z 1216..1344; x 544..672 with z 192..1344;
    /// or x 32..1568 with z 64..192.</summary>
    public static bool Slot72DripGround(int x, int z)
    {
        bool strip = x is >= 32 and <= 1568 && z is >= 64 and < 193;
        if (x is >= 672 and <= 1056 && z >= 1216) return z < 1345 || strip;
        if (x is >= 544 and <= 672 && z >= 192) return z < 1345 || strip;
        return strip;
    }

    /// <summary>
    /// Slot 72's task 16 (0x62e48896cba31641): a 12 × 12 grid of 9-unit floor tiles centred on actor 6 (corners from its position
    /// − 56 map units), each a textured quad (<see cref="TaskTexturedFieldQuad"/>) grey 64 with texels 8 × 7 from
    /// (80 + 8 × column, 160 + 8 × row) on texture page 0x4D with colour table 0x7A08. The task runs on. Established from
    /// the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot72.floor_grid", 0x62e48896cba31641ul)]
    internal bool Slot72FloorGrid(FieldWorld world, int record)
    {
        var at = world.Actor(6).Position;
        int ax = at.X / 256, ay = at.Y / 256, az = at.Z / 256;
        var grey = new ScreenColor(64, 64, 64);
        for (int tile = 0; tile < 144; tile++)
        {
            int column = tile % 12, row = tile / 12;
            short x = (short)(ax + 9 * column - 56), z = (short)(az + 9 * row - 56), y = (short)ay;
            byte u = (byte)(8 * column + 80), v = (byte)(8 * row - 96);
            Draws.Add(new TaskTexturedFieldQuad(
                new(new(x, y, z), u, v), new(new(x, y, (short)(z + 9)), (byte)(u + 8), v),
                new(new((short)(x + 9), y, z), u, (byte)(v + 7)), new(new((short)(x + 9), y, (short)(z + 9)), (byte)(u + 8), (byte)(v + 7)),
                grey, 0x4D, 0x7A08));
        }
        return true;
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

    // ---- slot 74's task 12: points from the script ----------------------------------------------------------------------

    /// <summary>Slot 74's count (0x80151A38), actor point (0x8014FDD0..) and its 28 entries of four halfwords (0x80151958).</summary>
    public short Slot74Count, Slot74ActorX, Slot74ActorY, Slot74ActorZ;
    public readonly short[,] Slot74Points = new short[28, 4];

    /// <summary>
    /// Slot 74's launcher 0x0ef66b23bf1147c2 (2 sites: task 12 and a script address): stops the task if it runs.
    /// Otherwise starts it in the first free record, sets the count to 28, stores actor 1's position in whole script
    /// units (toward zero), and copies 28 entries of four halfwords from the script address, each entry's fourth then
    /// becoming <c>((third &lt;&lt; 8) - focus z) / 256</c> (the camera's focus target, toward zero); the record's
    /// halfwords +4..+0x0E become 0. With no record free retail writes those through a null pointer, which is not
    /// modelled.
    /// </summary>
    public void ToggleSlot74Points(FieldWorld world, int task, ReadOnlySpan<short> points)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        Slot74Count = 28;
        var at = world.Actor(1).Position;
        Slot74ActorX = (short)(at.X / 256); Slot74ActorY = (short)(at.Y / 256); Slot74ActorZ = (short)(at.Z / 256);
        for (int i = 0; i < Slot74Count; i++)
        {
            for (int k = 0; k < 4; k++) Slot74Points[i, k] = points[4 * i + k];
            Slot74Points[i, 3] = (short)(((Slot74Points[i, 2] << 8) - world.Camera.FocusTarget.Z) / 256);
        }
        if (record < 0) return;
        for (int word = 2; word <= 7; word++) RecordWords[record, word] = 0;
    }

    /// <summary>One of the three 44-byte entries of C0235: a point from slot data, in use, 4096, 3840, 256, two zero words, two grey colours (0x80808080) and a zero word.</summary>
    public sealed class Slot74Entry
    {
        public short X, Y, Z, Word20;
        public sbyte InUse;
        public int Word12, Word16, Word24, Word28, Word40;
        public uint ColourA, ColourB;
    }

    public readonly Slot74Entry[] Slot74Entries = [new(), new(), new()];

    /// <summary>The overlay halfword C0235 sets once it has started its task.</summary>
    public short Slot74Started;

    /// <summary>
    /// C0235(task, point) (slot 74, 6 sites): unless <see cref="Slot74Started"/> is set, starts the task in a free record,
    /// sets it and frees the three entries. The first free entry takes the three halfwords at the script address and
    /// its fixed start values; none free: nothing.
    /// </summary>
    public void StartSlot74Entry(EventSlot slot, int task, int point)
    {
        if (Slot74Started == 0 && StartTask(task) >= 0)
        {
            Slot74Started = 1;
            foreach (var entry in Slot74Entries) entry.InUse = 0;
        }
        var free = Array.Find(Slot74Entries, entry => entry.InUse == 0);
        if (free is null) return;
        var p = SlotHalfwords(slot, point, 3, "C0235");
        free.InUse = 1; free.X = p[0]; free.Y = p[1]; free.Z = p[2];
        free.Word12 = 4096; free.Word16 = 3840; free.Word20 = 256; free.Word24 = 0; free.Word28 = 0;
        free.ColourA = free.ColourB = 0x80808080; free.Word40 = 0;
    }

    // ---- slot 76: the saved leader -------------------------------------------------------------------------------------

    /// <summary>
    /// The leader's byte +0x15 saved with the overlay's leader point (<see cref="LeaderMarkX"/>…), as a sign-extended
    /// halfword: slot 76 keeps both at 0x8014D748 (x, y, z, this).
    /// </summary>
    public short LeaderMarkByte;

    /// <summary>
    /// Slot 76's save 0xce273910ca2b58af (1 site, 0x8014943C): saves the leader's position in map units (rounded toward
    /// zero) into <see cref="LeaderMarkX"/>… and <see cref="FieldWorld.LeaderByte15"/> into <see cref="LeaderMarkByte"/>.
    /// </summary>
    public void SaveSlot76Leader(FieldWorld world)
    {
        var p = world.Leader.Position;
        LeaderMarkX = (short)(p.X / 256);
        LeaderMarkY = (short)(p.Y / 256);
        LeaderMarkZ = (short)(p.Z / 256);
        LeaderMarkByte = world.LeaderByte15;
    }

    /// <summary>
    /// Slot 76's restore 0x4bde9ee66b9706ec (1 site): the leader's position becomes the saved point shifted left by 8, its
    /// byte +0x15 (<see cref="FieldWorld.LeaderByte15"/>) the saved byte, and the field state's halfwords +0 and +2 (see
    /// <see cref="FieldWorld.FieldState00"/>) both the saved halfword.
    /// </summary>
    public void RestoreSlot76Leader(FieldWorld world)
    {
        world.Leader.Position.Set(LeaderMarkX << 8, LeaderMarkY << 8, LeaderMarkZ << 8);
        // The byte +0x15 is the leader's facing: the saved byte is put back as the facing it names.
        world.Leader.Facing = LeaderMarkByte == -1 ? ActorFacing.Clear : new ActorFacing(ActorFacingKind.Direction, LeaderMarkByte & 15);
        world.FieldState00 = (byte)LeaderMarkByte; world.FieldState01 = (byte)(LeaderMarkByte >> 8);
        world.FieldState02 = LeaderMarkByte;
    }

    // ---- slot 80's actor effect list (0x953fe4c81773a5df) --------------------------------------------------------------

    /// <summary>
    /// Slot 80's six effect entries (8 bytes at 0x8014CC98: an actor id and three halfwords) with a started flag and a
    /// count (halfwords 0x8014C9F0 and 0x8014C9F2, which slot 80's stop clears and its order check reads). Its handler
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

    /// <summary>
    /// The slot 80 stop: clears the effect list's started flag and count (halfwords 0x8014C9F0 and 0x8014C9F2, the
    /// <see cref="EffectStarted"/> and <see cref="EffectCount"/> that effect_add keeps and the order check reads; a
    /// store/load scan of the three routines) and stops the task.
    /// </summary>
    public void StopSlot80Task(int task)
    {
        EffectStarted = 0; EffectCount = 0;
        StopTask(task);
    }

    // ---- slot 81: the latched task's record -----------------------------------------------------------------------------

    /// <summary>
    /// Slot 81's pointer to the record <see cref="StartLatchedClear"/> started (word 0x8014C728), here the record index;
    /// -1 when that launcher found no free record (retail stores a null pointer). It is kept while the latch is set.
    /// </summary>
    public int Slot81Record = -1;

    /// <summary>
    /// Slot 81's routine 0x7b42d9cd57d5d3d0 (8 sites, no arguments): through <see cref="Slot81Record"/>, the record's
    /// +0x0A becomes var[9] / 16 (toward zero) and its +0x04 becomes 2. A null pointer (no record) writes low memory in
    /// retail, which is not modelled.
    /// </summary>
    public void SetSlot81Record(FieldWorld world)
    {
        if (Slot81Record < 0) return;
        RecordWords[Slot81Record, 5] = (short)(world.Variables[9] / 16);
        RecordWords[Slot81Record, 2] = 2;
    }

    /// <summary>
    /// Slot 81's halfword 0x8014C72C: its toggle (0x8fc157a63f788f05) clears it when it starts the task, and so does
    /// task_start_latched_clear (<see cref="StartLatchedClear"/>); both store to the same address.
    /// </summary>
    public short Slot81Counter;

    // ---- slot 81 (stop) -------------------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 81's stop (0xab4e5e8949ef6eaf; 2 sites, task 4): when the task runs it stops, its latch and
    /// <see cref="Slot81Counter"/> clear and flag 1242 clears; otherwise nothing. The latch is slot 81's halfword
    /// 0x8014C498, the word task_start_latched_clear sets there for the same task 4, so it is <see cref="TaskLatch"/>
    /// (a store/load scan of both routines).
    /// </summary>
    public void StopSlot81(FieldWorld world, int task)
    {
        int record = FindTask(task);
        if (record < 0) return;
        Tasks[record] = 0;
        TaskLatch[IdIndex(task)] = 0; Slot81Counter = 0;
        world.Flags[1242] = 0;
    }

    /// <summary>The slot 81 toggle: a running task stops; otherwise, when a record is free, it starts and <see cref="Slot81Counter"/> clears.</summary>
    public void ToggleSlot81Task(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) >= 0) Slot81Counter = 0;
    }

    // ---- slot 84: the restart (0x087f2f12fc7c55c5) ------------------------------------------------------------------


    /// <summary>Where slot 84's task records lie in its image; the restart returns a record's address.</summary>
    public const int Slot84Records = unchecked((int)0x8014DC80);

    /// <summary>
    /// Slot 84's restart(task) (4 sites, task 7): when the task runs, clears its record's halfwords +0x04..+0x0E and sets
    /// the globals to 0, 64, 0 and 0. Returns the running record's address, or 0 when it does not run (the routine's v0,
    /// which goes to the result register).
    /// </summary>
    public int RestartSlot84(int task)
    {
        int record = FindTask(task);
        if (record < 0) return 0;
        for (int word = 2; word < 8; word++) RecordWords[record, word] = 0;
        Slot84Word0 = 0; Slot84Word2 = 64; Slot84Word4 = 0; Slot84Word58 = 0;
        return Slot84Records + 16 * record;
    }

    // ---- slot 84 (task 7) -----------------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 84's halfwords at 0x8014DE80, +2, +4 and 0x8014DED8, just past its task records (0x8014DC80): the one model
    /// for both the start (<see cref="StartSlot84"/>) and the restart (<see cref="RestartSlot84"/>), which reset them to
    /// 0, 64, 0 and 0.
    /// </summary>
    public short Slot84Word0, Slot84Word2, Slot84Word4, Slot84Word58;

    /// <summary>
    /// Slot 84's start (0x7cd40f3df64add59; 2 sites, task 7): starts the task in the first free record (no check that it
    /// runs) with +0x04..+0x0E cleared; then, whatever happened, the halfwords become 0, 64, 0 and 0.
    /// </summary>
    public void StartSlot84(int task)
    {
        int record = StartTask(task);
        if (record >= 0) for (int i = 2; i < 8; i++) RecordWords[record, i] = 0;
        Slot84Word0 = 0; Slot84Word2 = 64; Slot84Word4 = 0; Slot84Word58 = 0;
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

    // ---- slot 86: a row of actors 164..179 (C 0x1a3e4bab63a1bf91) ---------------------------------------------------

    /// <summary>One of the sixteen rows the slot 86 launcher prepares: its flag, delay, four counters and 64 particles.</summary>
    public sealed class ActorRow
    {
        /// <summary>Global +14 + 2i: 1 when the row was used, 0 when it was left out.</summary>
        public short Active;
        /// <summary>Global +46 + 2i: 20 + 4i.</summary>
        public short Delay;
        /// <summary>Globals +78..+84 + 520i: four halfwords cleared for a used row.</summary>
        public readonly short[] Counters = new short[4];
        /// <summary>Globals +86 + 520i + 8j: per particle, 512, 128 + rand % 256, 0, 0.</summary>
        public readonly (short A, short B, short C, short D)[] Particles = new (short, short, short, short)[64];
    }

    /// <summary>The slot 86 row state: rows still to place (global +0), the step (+2, +4), the origin (+6..+10), the yaw (+12).</summary>
    public short RowCount, RowStepX, RowStepZ, RowX, RowY, RowZ, RowYaw;
    public readonly ActorRow[] Rows = [.. new ActorRow[16].Select(_ => new ActorRow())];

    /// <summary>
    /// The slot 86 row launcher(task, data), 50 reached sites: starts the task in the first free record (none: no
    /// start), reads six halfwords at <paramref name="data"/> (x, y, z, direction, count, yaw) and places up to
    /// <c>count</c> of the actors 164..179: actor 164 + i stands at (x + sx * 32i, y, z + sz * 32i) in map units, where
    /// (sx, sz) is the direction's unit step (0: +z, 1: -z, 2: +x, 3: -x; any other keeps the previous step), turned
    /// to the yaw, with entry +0x1E bit 0 cleared, model +0x04..+0x06 cleared and model +0x07 bits 0x21 set. Actors past
    /// the count get entry +0x1E = 0. Every row gets its delay, and a used row its cleared counters and particles.
    /// </summary>
    public void PlaceActorRow(FieldWorld world, EventSlot slot, int task, int data)
    {
        StartTask(task);
        RowCount = DataHalfOf(slot, data, 4);
        RowX = DataHalfOf(slot, data, 0); RowY = DataHalfOf(slot, data, 1); RowZ = DataHalfOf(slot, data, 2);
        RowYaw = DataHalfOf(slot, data, 5);
        switch (DataHalfOf(slot, data, 3))
        {
            case 0: RowStepX = 0; RowStepZ = 1; break;
            case 1: RowStepX = 0; RowStepZ = -1; break;
            case 2: RowStepX = 1; RowStepZ = 0; break;
            case 3: RowStepX = -1; RowStepZ = 0; break;
        }
        for (int i = 0; i < Rows.Length; i++)
        {
            var row = Rows[i];
            var actor = world.Actor(164 + i);
            if (RowCount > 0)
            {
                row.Active = 1;
                Array.Clear(row.Counters);
                for (int j = 0; j < row.Particles.Length; j++)
                    row.Particles[j] = (512, (short)(world.NextRandom(0x8000) % 256 + 128), 0, 0);
                actor.Word1E = (short)(actor.Word1E & ~1);
                actor.Position.Set((RowX + RowStepX * (i * 32)) << 8, RowY << 8, (RowZ + RowStepZ * (i * 32)) << 8);
                actor.ShadeRed = 0; actor.ShadeGreen = 0; actor.ShadeBlue = 0;
                actor.ShadeCode |= 0x21;
                actor.RotationY = RowYaw;
                RowCount--;
            }
            else
            {
                row.Active = 0;
                actor.Word1E = 0;
            }
            row.Delay = (short)(i * 4 + 20);
        }
    }

    /// <summary>Slot 88's three global words.</summary>
    public int Slot88A, Slot88B, Slot88C;

    /// <summary>The slot 88 toggle(task, a, b): a running task stops; otherwise, when a record is free, it starts with the words a, b, 0.</summary>
    public void ToggleSlot88Task(int task, int a, int b)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot88A = a; Slot88B = b; Slot88C = 0;
    }

    // ---- slot 88 (task 6) -----------------------------------------------------------------------------------------------

    /// <summary>Slot 88's halfwords at 0x8014D788, +2, +4 and the word at +8.</summary>
    public short Slot88Word0, Slot88Word2, Slot88Word4;
    public int Slot88Word8;

    /// <summary>Slot 88's toggle (0x002cfa2cc9587f80; 2 sites, (6, 96, -80, 144)): a running task stops; otherwise, when a record is free, it starts with the three halfwords and the word 0.</summary>
    public void ToggleSlot88Point(int task, int a, int b, int c)
    {
        if (ToggleTask(task) < 0) return;
        Slot88Word0 = (short)a; Slot88Word2 = (short)b; Slot88Word4 = (short)c; Slot88Word8 = 0;
    }

    /// <summary>The slot whose tasks <see cref="RunTasks"/> is running: handlers that read the slot's data use its image.</summary>
    public EventSlot? RunningSlot { get; internal set; }

    private const int MaximumSequenceControls = 0x10000;

    /// <summary>
    /// Slot 66 handler 11 (0xe3c785a338dec053): scans actors 208..233; for the first present actor whose record
    /// <see cref="EventRecord.StateFlag"/> is clear and whose Y/256 != 0, sets that flag and requests event <c>id</c>.
    /// </summary>
    [FieldTaskHandler("slot66.actors_208_233_trigger", 0xe3c785a338dec053ul)]
    internal bool Slot66Actors208_233Trigger(FieldWorld world, int record)
    {
        if (RunningSlot is not { } slot) return true;
        for (int id = 208; id < 234; id++)
        {
            var actor = world.Actors.Find(a => a.Id == id);
            if (actor is null || id >= slot.Records.Length) continue;
            int flag = slot.Records[id].StateFlag;
            if (flag < 0 || world.Flags[flag] != 0) continue;
            if (actor.Position.Y / 256 == 0) continue;
            world.Flags[flag] = 1;
            world.RequestEvent(id, -1, -1);
            break;
        }
        return true;
    }

    /// <summary>
    /// Slot 65 object handler 20 (0x2159e3ec37c2e070): floor pad trigger; when the leader steps onto the pad at
    /// <c>actor.Y/256 - 32</c>, sets <see cref="FieldActor.Byte49"/> = 1, var[62] = 1, clears Byte48, and requests
    /// event <c>actor.Id</c>.
    /// </summary>
    [FieldTaskHandler("slot65.floor_pad_trigger", 0x2159e3ec37c2e070ul)]
    internal bool Slot65FloorPadTrigger(FieldWorld world, int record)
    {
        var actor = world.Actors[record];
        int dx = Math.Abs((Math.Abs(actor.Position.X) - Math.Abs(world.Leader.Position.X)) / 256);
        int dz = Math.Abs((Math.Abs(actor.Position.Z) - Math.Abs(world.Leader.Position.Z)) / 256);
        if (actor.Byte49 == 0)
        {
            if (dx >= (actor.BoxSizeX >> 1) || dz >= (actor.BoxSizeZ >> 1)) return true;
            if (actor.Position.Y / 256 - 32 != world.Leader.Position.Y / 256) return true;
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
    /// Slot 65 task handler 9 (0x277cb24c49048d54): checks blocks 242..244 against targets (176,240), (208,272),
    /// (240,304) and actors 245..253 for four Byte59==1 and zero Byte59==2; when both hold, sets flag 1491, requests
    /// event 223, and stops itself.
    /// </summary>
    [FieldTaskHandler("slot65.block_and_switch_puzzle", 0x277cb24c49048d54ul)]
    internal bool Slot65BlockAndSwitchPuzzle(FieldWorld world, int record)
    {
        ReadOnlySpan<(short X, short Z)> targets = [(176, 240), (208, 272), (240, 304)];
        int placed = 0;
        for (int i = 0; i < 3; i++)
        {
            var block = world.Actor(242 + i);
            int bx = block.Position.X / 256, bz = block.Position.Z / 256;
            for (int t = 0; t < 3; t++)
                if (bx == targets[t].X && bz == targets[t].Z) { placed++; break; }
        }
        RecordWords[record, 2] = (short)(placed == 3 ? 1 : 0);
        int ones = 0, twos = 0;
        for (int i = 0; i < 9; i++)
        {
            byte b = world.Actor(245 + i).Byte59;
            if (b == 1) ones++;
            else if (b == 2) twos++;
        }
        RecordWords[record, 4] = (short)(twos == 0 && ones == 4 ? 1 : 0);
        if (RecordWords[record, 2] != 0 && RecordWords[record, 4] != 0)
        {
            world.Flags[1491] = 1;
            world.RequestEvent(223, -1, -1);
            Tasks[record] = 0;
            return false;
        }
        return true;
    }

    /// <summary>Hit latches for slot 65's three bomb targets (actors 108..110, flags 1483..1485).</summary>
    public readonly byte[] Slot65TargetHit = new byte[3];

    /// <summary>
    /// Slot 65 task handler 25 (0x2c509a9827562f7b): watches tool shots against targets 108..110, requesting events
    /// 123..125; stops itself once flags 1483, 1484 and 1485 are all set.
    /// </summary>
    [FieldTaskHandler("slot65.bomb_targets", 0x2c509a9827562f7bul)]
    internal bool Slot65BombTargets(FieldWorld world, int record)
    {
        if (world.Shot.State == 2)
        {
            for (int i = 0; i < 3; i++)
            {
                if (Slot65TargetHit[i] != 0 || world.Flags[1483 + i] != 0) continue;
                var target = world.Actor(108 + i);
                if (Math.Abs((target.Position.X - world.Shot.Position.X) / 256) < 32
                    && Math.Abs((target.Position.Z - world.Shot.Position.Z) / 256) < 32)
                {
                    Slot65TargetHit[i] = 1;
                    world.RequestEvent(123 + i, -1, -1);
                }
            }
        }
        if (world.Flags[1483] != 0 && world.Flags[1484] != 0 && world.Flags[1485] != 0)
        {
            Tasks[record] = 0;
            return false;
        }
        return true;
    }

    /// <summary>
    /// Slot 84 task handler 4 (0x06e7dc443551a61e): for scenario progress 1394/1395/1396 (flags 1738/1739/1740 clear),
    /// checks whether actors [32..33], [34..36], or [37..41] all have <see cref="FieldActor.Byte59"/> == 2; if so,
    /// requests event 31 and stops itself.
    /// </summary>
    [FieldTaskHandler("slot84.actor_group_trigger_31", 0x06e7dc443551a61eul)]
    internal bool Slot84ActorGroupTrigger31(FieldWorld world, int record)
    {
        int progress = (short)world.ScenarioProgress[world.Scenario].Second;
        (int flag, int first, int count) = progress switch
        {
            1394 => (1738, 32, 2),
            1395 => (1739, 34, 3),
            1396 => (1740, 37, 5),
            _ => (-1, 0, 0),
        };
        if (flag < 0 || world.Flags[flag] != 0) return true;
        for (int i = 0; i < count; i++)
            if (world.Actor(first + i).Byte59 != 2) return true;
        world.RequestEvent(31, -1, -1);
        Tasks[record] = 0;
        return false;
    }
}
