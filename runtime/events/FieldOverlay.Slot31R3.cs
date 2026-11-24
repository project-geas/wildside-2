// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition R3: slot 31's selection routines and the overlay globals they share with the slot's task handlers (tasks 9,
/// 10, 13 and 15). Established by reading the routines' code (the user's allowed last resort) and written
/// independently. Offsets are slot 31's overlay addresses (0x8015xxxx), for cross-reference with the handlers.
/// </summary>
public sealed partial class FieldOverlay
{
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
}
