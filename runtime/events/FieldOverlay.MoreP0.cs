// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// More partition-0 launcher state (see <c>FieldOverlay.TailP0.cs</c>). Each routine was read from its code (the
/// user's allowed last resort) and is written independently.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- slots 10 and 14: a random colour grid (C 0xf73f1413d176b797) ------------------------------------------------

    /// <summary>
    /// One 12-byte cell of the colour grid: byte +0 (16), a speed byte +1 (16..31), an angle +2 (0..4095), and two
    /// colours (+4..+6 and +8..+10), each channel a multiple of 4 below 128 with one random channel zeroed.
    /// </summary>
    public sealed class ColourCell
    {
        public byte Kind, Speed;
        public short Angle;
        public byte RedA, GreenA, BlueA, RedB, GreenB, BlueB;
    }

    /// <summary>
    /// The colour grid: <c>ColourGrid[c, r]</c> is the cell at +60c + 12r of the globals, five columns of five rows; column
    /// 4 is a copy of column 0, so the grid wraps.
    /// </summary>
    public readonly ColourCell[,] ColourGrid = NewColourGrid();

    private static ColourCell[,] NewColourGrid()
    {
        var grid = new ColourCell[5, 5];
        for (int c = 0; c < 5; c++) for (int r = 0; r < 5; r++) grid[c, r] = new ColourCell();
        return grid;
    }

    /// <summary>
    /// colour_grid_toggle(task), 46 sites in slots 10 and 14: a running task stops. Otherwise the first free record
    /// starts it (none free: nothing), and for each row 0..4 and column 0..3 the cell gets, in this order of rand()
    /// calls: angle rand % 4096, speed rand % 16 + 16, then +8, +10, +4, +6 each (rand % 128) rounded down to a multiple
    /// of 4 (+9 and +5 zero); then rand % 3 zeroes one of +8/+9/+10 and another rand % 3 one of +4/+5/+6. Row 4's
    /// colours are all zero. Each row's column 0 is then copied to its column 4. rand() is
    /// <see cref="FieldWorld.NextRandom"/> over 0..32767, not the retail sequence.
    /// </summary>
    public void ToggleColourGrid(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        int Rand() => world.NextRandom(0x8000);
        byte Channel() => (byte)(Rand() % 128 & 0xFC);
        for (int r = 0; r < 5; r++)
        {
            for (int c = 0; c < 4; c++)
            {
                var cell = ColourGrid[c, r];
                cell.Kind = 16;
                cell.Angle = (short)(Rand() % 4096);
                cell.Speed = (byte)(Rand() % 16 + 16);
                cell.RedB = Channel(); cell.GreenB = 0; cell.BlueB = Channel();
                cell.RedA = Channel(); cell.GreenA = 0; cell.BlueA = Channel();
                switch (Rand() % 3) { case 0: cell.RedB = 0; break; case 1: cell.GreenB = 0; break; default: cell.BlueB = 0; break; }
                switch (Rand() % 3) { case 0: cell.RedA = 0; break; case 1: cell.GreenA = 0; break; default: cell.BlueA = 0; break; }
                if (r == 4) { cell.RedA = cell.GreenA = cell.BlueA = 0; cell.RedB = cell.GreenB = cell.BlueB = 0; }
            }
            var first = ColourGrid[0, r]; var copy = ColourGrid[4, r];
            copy.Kind = first.Kind; copy.Speed = first.Speed; copy.Angle = first.Angle;
            copy.RedA = first.RedA; copy.GreenA = first.GreenA; copy.BlueA = first.BlueA;
            copy.RedB = first.RedB; copy.GreenB = first.GreenB; copy.BlueB = first.BlueB;
        }
    }

    // ---- slot 7 and eight more: a list of three values (C 0x178b255ed025c0b4) -----------------------------------------

    /// <summary>Three 4-byte entries (value, a cleared halfword); -1 marks a free entry.</summary>
    public readonly (short Value, short Count)[] ValueList = new (short, short)[3];

    /// <summary>
    /// list_add(task, value), 10 sites in 9 slots: when the task is not running and a record is free it starts and
    /// marks the three entries free; then (running or not) the first free entry takes the value with its count 0.
    /// </summary>
    public void AddToValueList(int task, int value)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            for (int i = 0; i < ValueList.Length; i++) ValueList[i].Value = -1;
        int free = Array.FindIndex(ValueList, entry => entry.Value == -1);
        if (free >= 0) ValueList[free] = ((short)value, 0);
    }

    // ---- slot 3 and seven more: colour fades (C 0xca3a03352cb49d49) ---------------------------------------------------

    /// <summary>
    /// One of the five 22-byte fade entries: per channel the step (+0..+4) and the current value × 128 (+6..+10), the
    /// target bytes (+12..+14), the frames (+16), a counter (+18) and the actor (+20; -2 is free, -1 the field colour).
    /// </summary>
    public sealed class ScaledColourFade
    {
        public short StepRed, StepGreen, StepBlue, Red, Green, Blue;
        public byte TargetRed, TargetGreen, TargetBlue;
        public short Frames, Counter, Actor;
    }

    /// <summary>Whether the fade task was started (a global halfword) and the five entries.</summary>
    public short ScaledFadeStarted;
    public readonly ScaledColourFade[] ScaledColourFades = [new(), new(), new(), new(), new()];

    /// <summary>
    /// colour_fade(task, actor, red, green, blue, frames), 21 sites in 8 slots. The first call starts the task in the
    /// first free record and marks the five entries free (no free record: neither, and the next call tries again). The
    /// first free entry then fades from the actor's model colour (motion player +0x1D..+0x1F), or for actor -1 from
    /// the field colour (G+0x818 block +0x29..+0x2B), toward the target in <paramref name="frames"/> frames: each
    /// channel keeps its value × 128 and a step ((target × 128) - value × 128) / frames, truncated. No free entry, or
    /// frames 0, uses a stale pointer or divides by zero in retail and is rejected.
    /// </summary>
    public void StartScaledColourFade(FieldWorld world, int task, int actor, int red, int green, int blue, int frames)
    {
        if (ScaledFadeStarted == 0 && StartTask(task) >= 0)
        {
            foreach (var fade in ScaledColourFades) fade.Actor = -2;
            ScaledFadeStarted = 1;
        }
        var entry = Array.Find(ScaledColourFades, fade => fade.Actor == -2)
            ?? throw new InvalidOperationException("colour_fade with no free fade entry writes through a stale pointer");
        if (frames == 0) throw new InvalidOperationException("colour_fade over 0 frames divides by zero");
        byte r = world.FieldRed, g = world.FieldGreen, b = world.FieldBlue;
        if (actor != -1)
        {
            var body = world.Actor(EventActor.WithId(actor));
            (r, g, b) = (body.ModelRed, body.ModelGreen, body.ModelBlue);
        }
        entry.TargetRed = (byte)red; entry.TargetGreen = (byte)green; entry.TargetBlue = (byte)blue;
        entry.Red = (short)(r << 7); entry.Green = (short)(g << 7); entry.Blue = (short)(b << 7);
        entry.StepRed = (short)(((red << 7) - entry.Red) / frames);
        entry.StepGreen = (short)(((green << 7) - entry.Green) / frames);
        entry.StepBlue = (short)(((blue << 7) - entry.Blue) / frames);
        entry.Frames = (short)frames; entry.Counter = 0; entry.Actor = (short)actor;
    }

    // ---- slot 31: picking an actor from a table (C 0xb64ec238ceddce6b) ------------------------------------------------

    /// <summary>
    /// The actor slot 31's pick routine chose last (a global halfword); -1 is none. The global lies past the slot's
    /// valid data, so its value at load is not established; it is taken as none.
    /// </summary>
    public short PickedActor = -1;

    /// <summary>The slot image offset of the 36-byte table slot 31's pick routine copies from its globals.</summary>
    public const int PickTable = 0x571C;

    /// <summary>
    /// The slot 31 pick routine(n), 16 sites: the previously picked actor (if any) gets model bytes +0x04..+0x06 = 128;
    /// then the picked actor becomes byte n - 46 of the slot's table. An n outside the table reads the routine's stack
    /// in retail and is rejected.
    /// </summary>
    public void PickActor(FieldWorld world, EventSlot slot, int n)
    {
        int index = (short)n - 46;
        if (index < 0 || index >= 36 || PickTable + 36 > slot.ValidLength)
            throw new InvalidOperationException($"pick {n} lies outside slot {slot.Index}'s table");
        if (PickedActor != -1)
        {
            var body = world.Actor(EventActor.WithId(PickedActor));
            body.ShadeRed = 128; body.ShadeGreen = 128; body.ShadeBlue = 128;
        }
        PickedActor = slot.Image.Span[PickTable + index];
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
}
