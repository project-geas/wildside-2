// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;

using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Slot-specific routines that change world state rather than the slot's overlay. Each was established by reading the
/// routine's code (the user's allowed last resort) and is written independently.
/// </summary>
public sealed partial class FieldWorld
{
    /// <summary>
    /// Slot 4's fountain story routine (0xa84be545ebcebdc9, 18 sites): by the current scenario's second progress
    /// halfword (signed). 204: when flag 736 is set, <see cref="FieldActor.Word1E"/> of actor 63 clears. 210: the spark
    /// fountain starts (<see cref="FieldOverlay.StartSparks"/>, task 13); then, when flag 545 is set and flag 242 is not,
    /// or else when flag 309 is set, <see cref="FieldActor.Word1E"/> of the three actors <paramref name="actors"/> (the
    /// slot's own data) clears. Any other mark does nothing. The routine's value is what its last call left and is not
    /// meaningful.
    /// </summary>
    public void Slot4Fountain(short[] actors)
    {
        switch ((short)ScenarioProgress[Scenario].Second)
        {
            case 204:
                if (Flags[736] != 0) Actor(63).Word1E = 0;
                break;
            case 210:
                Overlay.StartSparks(13);
                if ((Flags[545] != 0 && Flags[242] == 0) || Flags[309] != 0)
                    foreach (short actor in actors) Actor(actor).Word1E = 0;
                break;
        }
    }

    /// <summary>
    /// Slot 53's routine 0xc59db175222c6215 (1 site): var[0] = 0 unless the leader stands (whole field units, toward
    /// zero) with x in 129..159 and z in 385..415; there var[0] = 2 for x up to 144 and 1 beyond.
    /// </summary>
    public void LeaderInSlot53Zone()
    {
        int x = Leader.Position.X / 256, z = Leader.Position.Z / 256;
        bool inside = Math.Abs(x - 144) < 16 && Math.Abs(z - 400) < 16;
        Variables[0] = !inside ? 0 : x < 145 ? 2 : 1;
    }

    /// <summary>
    /// Slot 36's routine 0x399559b147aaad4a (4 sites, no arguments): by the current scenario's second mark
    /// (<see cref="ScenarioMark.Second"/>, signed): 487 moves actors 55 and 56 by 8 along z and, while story flag 801 is
    /// clear, actor 53 by 64 along y; 489 moves actor 59 by 8 along z and, while flag 800 is clear, actor 57 by 64 along
    /// y (script units, shifted left by 8 onto the positions); any other mark does nothing.
    /// </summary>
    public void PlaceSlot36Actors()
    {
        switch ((short)ScenarioProgress[Scenario].Second)
        {
            case 487:
                Actor(55).Position.Z += 8 << 8;
                Actor(56).Position.Z += 8 << 8;
                if (Flags[801] == 0) Actor(53).Position.Y += 64 << 8;
                break;
            case 489:
                Actor(59).Position.Z += 8 << 8;
                if (Flags[800] == 0) Actor(57).Position.Y += 64 << 8;
                break;
        }
    }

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

    /// <summary>
    /// Slot 86's task 11 globals (0x80151518, 0x8015151C, 0x80151520) and two halfwords of the block at 0x80151860 (+8,
    /// +0x0A); the handler is bound elsewhere.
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

    /// <summary>Slot 33's area test (0x0fc3803457522cd1; 2 sites): 1 when the leader stands at x below 240 and z from 425 to 471 (whole units, toward zero), otherwise 0.</summary>
    public int LeaderInSlot33Area()
    {
        int x = Leader.Position.X / 256, z = Leader.Position.Z / 256;
        return (uint)(z - 425) < 47 && x < 240 ? 1 : 0;
    }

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

    /// <summary>The slot 36 check: when the current scenario's second progress half-word is 494, the slot 36 effect starts with task 11 and actor 60.</summary>
    public void CheckSlot36Effect()
    {
        if ((short)ScenarioProgress[Scenario].Second == 494) Overlay.StartSlot36Effect(this, 11, 60);
    }

    /// <summary>
    /// The slot 32 field block routine: +0x64 and +0x6C become 1 and +0x66 takes <see cref="LeaderByte15"/>: the leader
    /// falls out of the room in its facing (<see cref="LeaderState"/>; the crouch count +0x6A is left as it is).
    /// </summary>
    public void SetSlot32FieldBlock()
    {
        LeaderState.Air = LeaderMovement.Airborne; LeaderState.FallOut = 1; LeaderState.FallFrames = 0;
        LeaderState.AirDirection = LeaderByte15;
    }
}
