// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-R2 single-slot task toggles and the overlay globals they fill. Each launcher was established by reading
/// its code (the user's allowed last resort) and is written independently; addresses are the slot's own, for
/// cross-reference. Where the handler is another partition's it reads these members.
/// </summary>
public sealed partial class FieldOverlay
{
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

    // ---- slot 66 (task 11) ----------------------------------------------------------------------------------------------

    /// <summary>Slot 66's halfword at 0x8015528C.</summary>
    public short Slot66Offset;

    /// <summary>Slot 66's toggle (0xf323e28b1213836f; 2 sites, task 11 with -96 or -64): a running task stops; otherwise, when a record is free, it starts and stores the value.</summary>
    public void ToggleSlot66Offset(int task, int value)
    {
        if (ToggleTask(task) < 0) return;
        Slot66Offset = (short)value;
    }

    // ---- slot 70 (task 18) ----------------------------------------------------------------------------------------------

    /// <summary>Slot 70's word at 0x8014FE70 and the first halfword of its 256 entries of 12 bytes at 0x8014F270.</summary>
    public int Slot70Value;
    public readonly short[] Slot70Entries = new short[256];

    /// <summary>Slot 70's toggle (0xf83fa9e431b7e472; 2 sites, task 18): a running task stops; otherwise, when a record is free, it starts, stores the value and frees the 256 entries.</summary>
    public void ToggleSlot70Entries(int task, int value)
    {
        if (ToggleTask(task) < 0) return;
        Slot70Value = value;
        Array.Clear(Slot70Entries);
    }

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

    // ---- slot 105 (task 4) ----------------------------------------------------------------------------------------------

    /// <summary>The first halfword of slot 105's 32 entries of 12 bytes at 0x8014BC38.</summary>
    public readonly short[] Slot105Entries = new short[32];

    /// <summary>
    /// Slot 105's launcher (0xff58e51e21bd78ee; 2 sites, task 4): when the task runs its record's id becomes -task (the
    /// handler then sees the negative id); otherwise, when a record is free, it starts and the 32 entries are freed.
    /// </summary>
    public void StartSlot105(int task)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = (short)-task; return; }
        if (StartTask(task) < 0) return;
        Array.Clear(Slot105Entries);
    }

    // ---- slot 108 (tasks 3 and 4) ---------------------------------------------------------------------------------------

    /// <summary>Slot 108's words at 0x80149C64 (the value) and the three after it.</summary>
    public int Slot108Value, Slot108Word4, Slot108Word8, Slot108WordC;

    /// <summary>Slot 108's task 3 toggle (0xc4dccab28e5a356a; 2 sites): a running task stops; otherwise, when a record is free, it starts with the value and three words 0.</summary>
    public void ToggleSlot108Value(int task, int value)
    {
        if (ToggleTask(task) < 0) return;
        Slot108Value = value; Slot108Word4 = 0; Slot108Word8 = 0; Slot108WordC = 0;
    }

    /// <summary>Slot 108's words at 0x80149C50..0x80149C60: three values, a word cleared on start and a fourth value.</summary>
    public int Slot108A, Slot108B, Slot108C, Slot108Count, Slot108D;

    /// <summary>
    /// Slot 108's task 4 toggle (0xbf4197a43cb5a3b1; 2 sites): a running task stops; otherwise, when a record is free, it
    /// starts with a, b and c, the count 0, and d.
    /// </summary>
    public void ToggleSlot108Words(int task, int a, int b, int c, int d)
    {
        if (ToggleTask(task) < 0) return;
        Slot108A = a; Slot108B = b; Slot108C = c; Slot108Count = 0; Slot108D = d;
    }

    // ---- slot 113 (task 5) ----------------------------------------------------------------------------------------------

    /// <summary>The first halfword of slot 113's 48 entries of 8 bytes at 0x801533D0.</summary>
    public readonly short[] Slot113Entries = new short[48];

    /// <summary>
    /// Slot 113's toggle (0x3f67051bf9659447; 2 sites, task 5): a running task stops; otherwise, when a record is free,
    /// it starts with +0x04 = 0 and +0x06 = 2, and the 48 entries are freed.
    /// </summary>
    public void ToggleSlot113Entries(int task)
    {
        int record = ToggleTask(task);
        if (record < 0) return;
        RecordWords[record, 2] = 0; RecordWords[record, 3] = 2;
        Array.Clear(Slot113Entries);
    }

    // ---- slot 114 and 116 -------------------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 114's words at 0x8014E60C and 0x8014E610. The second is the one counter every slot 114 launcher stores
    /// (<see cref="StartSlot114"/>, <see cref="StartCounted"/> and start_28672).
    /// </summary>
    public int Slot114WordA, Slot114WordB;

    /// <summary>
    /// Slot 114's start (0x5513314c03833e1b; 2 sites, tasks 13 and 6): starts the task in the first free record (no check
    /// that it runs) and then clears both words and the record's +0x04; with no free record nothing.
    /// </summary>
    public void StartSlot114(int task)
    {
        int record = StartTask(task);
        if (record < 0) return;
        Slot114WordA = 0; Slot114WordB = 0;
        RecordWords[record, 2] = 0;
    }

    /// <summary>Slot 116's words at 0x8014AA48 and 0x8014AA4C.</summary>
    public int Slot116WordA, Slot116WordB;

    /// <summary>Slot 116's toggle (0xc6a6d830c888bedf; 2 sites, tasks 2 and 4): a running task stops; otherwise, when a record is free, it starts and both words clear.</summary>
    public void ToggleSlot116(int task)
    {
        if (ToggleTask(task) < 0) return;
        Slot116WordA = 0; Slot116WordB = 0;
    }
}

public sealed partial class FieldWorld
{
    /// <summary>Slot 33's area test (0x0fc3803457522cd1; 2 sites): 1 when the leader stands at x below 240 and z from 425 to 471 (whole units, toward zero), otherwise 0.</summary>
    public int LeaderInSlot33Area()
    {
        int x = Leader.Position.X / 256, z = Leader.Position.Z / 256;
        return (uint)(z - 425) < 47 && x < 240 ? 1 : 0;
    }

    /// <summary>Halfwords +0x04, +0x06 and +0x0C of the field state's +0x78 block, which slot 24's routine clears with <see cref="FieldBlock78Word00"/> and +0x02.</summary>
    public short FieldBlock78Word04, FieldBlock78Word06, FieldBlock78Word0C;

    /// <summary>Slot 24's clear (0x89eaa117f95d502d; 1 site): halfwords +0x0C, +0x04, +0x06, +0x02 and +0x00 of the field state's +0x78 block become 0.</summary>
    public void ClearFieldBlock78()
    {
        FieldBlock78Word0C = 0; FieldBlock78Word04 = 0; FieldBlock78Word06 = 0; FieldBlock78Word02 = 0; FieldBlock78Word00 = 0;
    }

    /// <summary>
    /// Slot 39's routine 0xaed1c9294c4014ed (1 site): var[0] and var[1] take character 1's <see cref="FieldCharacter.Words"/>
    /// 1 and 4 (G+0x114 and G+0x11A, +0x98 and +0x9E of its record), and both halfwords become -1.
    /// </summary>
    public void TakeCharacterWords()
    {
        var character = Characters[1];
        Variables[0] = character.Words[1];
        Variables[1] = character.Words[4];
        character.Words[1] = -1; character.Words[4] = -1;
    }
}

public sealed partial class FieldOverlay
{
    /// <summary>The eight words after <see cref="Slot46Table"/> (0x801547E8), which 0x93ee8acf4eae0bb3 clears.</summary>
    public readonly int[] Slot46Table2 = new int[8];

    /// <summary>Slot 33's word at 0x80151424, which 0x7827ba2efe25b211 lowers and clamps to 0..255.</summary>
    public int Slot33Level;

    /// <summary>Slot 59's word at 0x80154370, cleared when 0x4a4e502412a71f3f starts its task.</summary>
    public int Slot59Word;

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

    /// <summary>Slot 53's table at 0x80154AC0: the party members routine 0x3760dbc10521cdd3 found, in order.</summary>
    public readonly int[] Slot53Members = new int[5];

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
}

public sealed partial class FieldWorld
{
    /// <summary>
    /// Slot 53's routine 0x3760dbc10521cdd3 (1 site): for each of scenario 0's five first party places that holds a
    /// member (not negative), in order, var[25 + k] takes the word at <paramref name="table"/>[member] (script data)
    /// and <see cref="FieldOverlay.Slot53Members"/>[k] the member; returns k, the number found.
    /// </summary>
    public int Slot53PartyWords(ReadOnlySpan<byte> table)
    {
        int found = 0;
        for (int place = 0; place < 5; place++)
        {
            int member = PartyMembers[place];
            if (member < 0) continue;
            Variables[25 + found] = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(table[(member * 4)..]);
            Overlay.Slot53Members[found] = member;
            found++;
        }
        return found;
    }

    /// <summary>
    /// Slot 51's routine 0x85dec0a0aa849d4c (1 site): var[i] = the id of the actor table entry the leader's
    /// <see cref="LeaderWord20"/> names (1-based), or 0 when it is 0. A negative or too large entry faults.
    /// </summary>
    public void LeaderTouchedIdToVar(int index)
    {
        if (LeaderWord20 == 0) { Variables[index] = 0; return; }
        if (LeaderWord20 < 0 || LeaderWord20 > Actors.Count) throw new InvalidOperationException($"the leader's +0x20 names entry {LeaderWord20} of {Actors.Count}");
        Variables[index] = Actors[LeaderWord20 - 1].Id;
    }
}
