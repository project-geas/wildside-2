// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The small partition-0 routines with a decision in them, as methods of the state they change, so that the natives
/// in <c>natives/EventCompiler.TailP0.cs</c> only decode their arguments. Each was read from the routine's code (the
/// user's allowed last resort) and is written independently; the native's doc comment gives the routine.
/// </summary>
public sealed partial class FieldActor
{
    /// <summary>Flags +0x50 bit 0x40: set when <paramref name="clear"/> is 0, cleared otherwise (fingerprint 0xa959ca86a0e0de9b).</summary>
    public void MarkFlag40(int clear) => Flags50 = clear != 0 ? (ushort)(Flags50 & ~0x40) : (ushort)(Flags50 | 0x40);

    /// <summary>Flags +0x50 bit 0x200, only on an actor with bit 0x4000: set when <paramref name="set"/> is non-zero, cleared otherwise (slot 62).</summary>
    public void MarkArc(int set)
    {
        if ((Flags50 & 0x4000) == 0) return;
        Flags50 = set != 0 ? (ushort)(Flags50 | 0x200) : (ushort)(Flags50 & ~0x200);
    }

    /// <summary>
    /// The slot 14 flag variant: a non-zero low byte of <paramref name="clear"/> clears <c>low &lt;&lt; 16 | (s16)high</c>
    /// from flags +0x4C, otherwise <c>high &lt;&lt; 16 | (s16)low</c> is set (the halves swap between the two ways, as in
    /// the code); flags +0x50 change by <paramref name="word50"/> the same way.
    /// </summary>
    public void ChangeFlagsSwapped(int clear, int low, int high, int word50)
    {
        if ((clear & 0xFF) != 0)
        {
            Flags &= ~((uint)(low << 16) | (uint)(int)(short)high);
            Flags50 = (ushort)(Flags50 & ~word50);
        }
        else
        {
            Flags |= (uint)(high << 16) | (uint)(int)(short)low;
            Flags50 = (ushort)(Flags50 | word50);
        }
    }

    /// <summary>
    /// The slot 43 mark: when entry +0x59 is 0 it becomes 1, +0x4A clears and +0x49 takes 3, 0, 2 or 1 for actor ids
    /// 127, 128, 129, 130 (any other id leaves it).
    /// </summary>
    public void MarkSlot43(int id)
    {
        if (Entry59 != 0) return;
        Entry59 = 1; Entry4A = 0;
        switch (id)
        {
            case 127: Entry49 = 3; break;
            case 128: Entry49 = 0; break;
            case 129: Entry49 = 2; break;
            case 130: Entry49 = 1; break;
        }
    }
}

public sealed partial class FieldOverlay
{
    /// <summary>The slot 32 mark: unless bit 0 of <see cref="Slot32Lock"/> is set, entry +0x59 becomes 1 when it is not 2.</summary>
    public void MarkSlot32(FieldActor actor)
    {
        if ((Slot32Lock & 1) != 0) return;
        if (actor.Entry59 != 2) actor.Entry59 = 1;
    }

    /// <summary>The slot 35 stop: frees the first record running <paramref name="task"/> and clears <see cref="Slot35Byte"/>; none: nothing.</summary>
    public void StopSlot35Task(int task)
    {
        int record = FindTask((short)task);
        if (record < 0) return;
        Tasks[record] = 0;
        Slot35Byte = 0;
    }

    /// <summary>The slot 40 toggle: a running task stops; otherwise it starts (no free record: no start) and <see cref="Slot40Counter"/> clears.</summary>
    public void ToggleSlot40Task(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        Slot40Counter = 0;
    }

    /// <summary>The slot 40 release: every entry of <see cref="Slot40Entries"/> whose key equals <paramref name="key"/> gets state 2.</summary>
    public void ReleaseSlot40(int key)
    {
        for (int i = 0; i < Slot40Entries.Length; i++)
            if (Slot40Entries[i].Key == key) Slot40Entries[i].State = 2;
    }

    /// <summary>The slot 33 start: the first free record starts the task (none: nothing) with +4 cleared.</summary>
    public void StartSlot33Task(int task)
    {
        int record = StartTask(task);
        if (record >= 0) RecordHalf4[record] = 0;
    }

    /// <summary>The slot 46 start: when the task is not running and a record is free it starts, with <see cref="Slot46Word"/> = 24 and <see cref="Slot46Byte"/> = 0.</summary>
    public void StartSlot46Task(int task)
    {
        if (FindTask(task) >= 0 || StartTask(task) < 0) return;
        Slot46Word = 24; Slot46Byte = 0;
    }

    /// <summary>The slot 59 toggle: a running task stops; otherwise, when a record is free and story flag 1401 is clear, it starts.</summary>
    public void ToggleSlot59Task(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (FindTask(0) < 0 || world.Flags[1401] != 0) return;
        StartTask(task);
    }

    /// <summary>The slot 80 stop: clears <see cref="Slot80A"/> and <see cref="Slot80B"/> and stops the task.</summary>
    public void StopSlot80Task(int task)
    {
        Slot80A = 0; Slot80B = 0;
        StopTask(task);
    }

    /// <summary>The slot 81 toggle: a running task stops; otherwise, when a record is free, it starts and <see cref="Slot81Counter"/> clears.</summary>
    public void ToggleSlot81Task(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) >= 0) Slot81Counter = 0;
    }
}

public sealed partial class FieldWorld
{
    /// <summary>The slot 36 check: when the current scenario's second progress half-word is 494, the slot 36 effect starts with task 11 and actor 60.</summary>
    public void CheckSlot36Effect()
    {
        if ((short)ScenarioProgress[Scenario].Second == 494) Overlay.StartSlot36Effect(this, 11, 60);
    }

    /// <summary>The slot 22 test: var[0] = 1 when the actor's x is below the leader's, otherwise 0.</summary>
    public void LeftOfLeaderToVariable(FieldActor actor) => Variables[0] = actor.Position.X < Leader.Position.X ? 1 : 0;

    /// <summary>The slot 32 field block routine: +0x64 and +0x6C become 1 and +0x66 takes <see cref="LeaderRecord15"/>.</summary>
    public void SetSlot32FieldBlock()
    {
        FieldBlock64 = 1; FieldBlock6C = 1;
        FieldBlock66 = LeaderRecord15;
    }

    /// <summary>The slot 1 placement: <see cref="FieldBlockCC"/> = 2 and the leader stands at (x, y, z) map units.</summary>
    public void PlaceLeader(int x, int y, int z)
    {
        FieldBlockCC = 2;
        Leader.Position.Set(x << 8, y << 8, z << 8);
    }
}
