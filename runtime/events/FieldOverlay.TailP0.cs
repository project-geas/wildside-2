// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Overlay state and task launchers of the partition-0 native routines (<c>natives/EventCompiler.TailP0.cs</c>). Each
/// was established by reading the routine's code (the user's allowed last resort) and is written independently. The
/// state is the overlay globals the routine fills for the task handler its task id selects; where the handler belongs
/// to another fingerprint group, the members are named for what the launcher stores, and their offsets in the global
/// block are given for cross-reference.
/// </summary>
public sealed partial class FieldOverlay
{
    /// <summary>The s16 at <paramref name="index"/> halfwords into the data a script address (expression 0x15) names in <paramref name="slot"/>.</summary>
    internal static short DataHalfOf(EventSlot slot, int address, int index)
    {
        int offset = EventSlot.OffsetOf((ushort)address) + 2 * index;
        if (offset < EventSlot.ScriptStart || offset + 2 > slot.ValidLength)
            throw new InvalidOperationException($"data at {address:X4}+{2 * index} lies outside slot {slot.Index}'s valid image");
        return BinaryPrimitives.ReadInt16LittleEndian(slot.Image.Span[offset..]);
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
            var actor = world.Actor(EventActor.WithId(164 + i));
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

    // ---- slot 2 and ten more: hops in place (C 0x99b7a770e504c429) ---------------------------------------------------

    /// <summary>One of the five hop entries (16 bytes each): the actor, a running flag, a mode, the step, the phase, the vertical speed and the start height.</summary>
    public sealed class Hop
    {
        public FieldActor? Actor;
        public byte Running, Mode;
        public short Step, Phase, Speed;
        public int StartY;
    }

    /// <summary>The number of hops started since the task last started (a global halfword).</summary>
    public short HopCount;
    public readonly Hop[] Hops = [new(), new(), new(), new(), new()];

    /// <summary>
    /// actor_hop(task, actor, height, mode, step), 47 reached sites in 11 slots. With no hop started yet it starts the
    /// task in the first free record (none: no start) and clears the five entries. Then, while fewer than five are
    /// started, the next entry takes the actor, running 1, the mode, the step 2048 / step, phase 0, speed
    /// -(height × 256) truncated to 16 bits and the actor's y; the count grows and the actor's flags +0x50 get bit
    /// 0x200. A step of 0 divides by zero in retail and is rejected.
    /// </summary>
    public void StartHop(FieldWorld world, int task, int actor, int height, int mode, int step)
    {
        if ((short)step == 0) throw new InvalidOperationException("actor_hop with step 0 divides by zero");
        if (HopCount == 0 && StartTask(task) >= 0)
            foreach (var hop in Hops) { hop.Actor = null; hop.Running = 0; }
        if (HopCount >= Hops.Length) return;
        var body = world.Actor(EventActor.WithId((short)actor));
        var entry = Hops[HopCount];
        entry.Actor = body; entry.Mode = (byte)mode; entry.Running = 1; entry.Phase = 0;
        entry.Speed = (short)-((short)height << 8);
        entry.StartY = body.Position.Y;
        entry.Step = (short)(2048 / (short)step);
        HopCount++;
        body.Flags50 |= 0x200;
    }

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

    // ---- slot 7 and six more: a stack of actor positions (C 0xf6e88b314388d021) ---------------------------------------

    /// <summary>The saved positions, in whole map units (x, y, z halfwords, 8-byte entries), bottom first.</summary>
    public readonly List<(short X, short Y, short Z)> SavedPositions = new();

    /// <summary>The push routine of the pair (another fingerprint): the actor's position in map units, rounded toward zero.</summary>
    public void PushPosition(FieldActor actor) =>
        SavedPositions.Add(((short)(actor.Position.X / 256), (short)(actor.Position.Y / 256), (short)(actor.Position.Z / 256)));

    /// <summary>
    /// actor_pop_position(actor), 38 reached sites: the top saved position goes back to the actor and is removed. The
    /// routine has no bound; popping an empty stack reads before it in retail and is rejected.
    /// </summary>
    public void PopPosition(FieldActor actor)
    {
        if (SavedPositions.Count == 0) throw new InvalidOperationException("actor_pop_position on an empty position stack");
        var (x, y, z) = SavedPositions[^1];
        SavedPositions.RemoveAt(SavedPositions.Count - 1);
        actor.Position.Set(x << 8, y << 8, z << 8);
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
        var body = world.Actor(EventActor.WithId(actor));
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

    // ---- slot 27: following an actor's yaw (C 0x4e0788b5d2f211ea) -----------------------------------------------------

    /// <summary>Slot 27: the actor (a global word), a halfword set to 16, a word cleared and the actor's yaw when the task started.</summary>
    public int YawActor, YawSixteen, YawZero, YawStart;

    /// <summary>
    /// The slot 27 routine(task, actor), 18 reached sites: when the task is not running and a record is free, starts
    /// it and stores the actor, 16, 0 and the actor's model yaw. Otherwise nothing.
    /// </summary>
    public void StartYawTask(FieldWorld world, int task, int actor)
    {
        var body = world.Actor(EventActor.WithId(actor));
        if (FindTask(task) >= 0 || StartTask(task) < 0) return;
        YawActor = actor; YawSixteen = 16; YawZero = 0; YawStart = body.RotationY;
    }

    // ---- slot 15 and nine more: the leader's saved position (C 0xfa6c38f9517d5fc4) ------------------------------------

    /// <summary>The leader's position saved by leader_save_position, in whole map units (three global halfwords).</summary>
    public short LeaderSavedX, LeaderSavedY, LeaderSavedZ;

    /// <summary>leader_save_position(), 11 reached sites in 10 slots: the leader's position in map units, rounded toward zero.</summary>
    public void SaveLeaderPosition(FieldWorld world)
    {
        var p = world.Leader.Position;
        LeaderSavedX = (short)(p.X / 256); LeaderSavedY = (short)(p.Y / 256); LeaderSavedZ = (short)(p.Z / 256);
    }

    // ---- an empty routine and task handler (C 0x4be1343fa7a2ff4c) -----------------------------------------------------

    /// <summary>
    /// A routine whose code is a bare return (slot 26 and others). As a task handler it keeps its record running and
    /// does nothing each frame (11 handler table entries).
    /// </summary>
    [FieldTaskHandler("overlay.idle", 0x4be1343fa7a2ff4cul)]
    internal bool IdleHandler(FieldWorld world, int record) => true;
}
