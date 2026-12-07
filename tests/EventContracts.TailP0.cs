// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Synthetic checks of the partition-0 native behaviours (fingerprints 0 mod 5), on state built here with test values
/// and no disc bytes.
/// </summary>
public partial class EventContracts
{
    /// <summary>A world whose actor table is entry 0 (id 0) followed by <paramref name="actors"/>.</summary>
    private static FieldWorld ActorWorld(params FieldActor[] actors)
    {
        var world = new FieldWorld();
        world.Actors.Add(new FieldActor { Id = 0 });
        world.Actors.AddRange(actors);
        return world;
    }

    private void TailP0Checks()
    {
        // Direction to variables.
        var world = ActorWorld();
        world.Variables[3] = 9; world.Variables[4] = 9;
        world.DirectionToVariables(3);
        Expect(world.Variables[3] == -1 && world.Variables[4] == 0, "direction 3 is a step of -x");
        world.DirectionToVariables(7);
        Expect(world.Variables[3] == -1 && world.Variables[4] == 0, "an unknown direction leaves var[3] and var[4]");
        var slot = DataSlot(10, 20, 30, 2, 2, 512);
        Expect(new FieldOverlay().DataHalfOf(slot, 0x6000, 3) == 2, "a data halfword is read at the script address");

        // The slot 86 row: two of sixteen actors placed along +x.
        var rows = new FieldActor[16];
        for (int i = 0; i < 16; i++) rows[i] = new FieldActor { Id = (byte)(164 + i), Word1E = 0xFF, ShadeCode = 2 };
        world = ActorWorld(rows);
        world.Overlay.PlaceActorRow(world, slot, 5, 0x6000);
        Expect(world.Overlay.Tasks[0] == 5, "the row launcher starts its task");
        Expect(rows[1].Position is { X: (10 + 32) << 8, Y: 20 << 8, Z: 30 << 8 } && rows[1].RotationY == 512 && rows[1].Word1E == 0xFE && rows[1].ShadeCode == 0x23,
            "a placed actor stands 32 units further per row, turned, with +0x1E bit 0 cleared and model bits 0x21 set");
        Expect(rows[2].Word1E == 0 && world.Overlay.Rows[2].Active == 0 && world.Overlay.Rows[1].Active == 1 && world.Overlay.RowCount == 0,
            "an actor past the count gets +0x1E = 0 and its row stays inactive");
        Expect(world.Overlay.Rows[15].Delay == 80 && world.Overlay.Rows[0].Particles[63].A == 512 && world.Overlay.Rows[0].Particles[0].B is >= 128 and < 384,
            "every row gets delay 20 + 4i; a used row's particles start at 512 and 128 + rand % 256");

        // Hops.
        var hopper = new FieldActor { Id = 44 };
        hopper.Position.Set(0, 0x300, 0);
        world = ActorWorld(hopper);
        world.Overlay.StartCountedHop(world, 14, 44, 16, 1, 8);
        var hop = world.Overlay.Hops[0];
        Expect(world.Overlay.Tasks[0] == 14 && world.Overlay.HopCount == 1 && hop.Step == 256 && hop.Amplitude == -4096 && hop.BaseY == 0x300 && hop.Count == 1 && (hopper.Flags50 & 0x200) != 0,
            "a hop starts its task and records step 2048 / step, speed -(height << 8), the start y and the arc mark");
        world.Overlay.StartCountedHop(world, 14, 44, 16, 1, 8);
        Expect(world.Overlay.Tasks[1] == 0 && world.Overlay.HopCount == 2, "a second hop does not start the task again");
        try { world.Overlay.StartCountedHop(world, 14, 44, 1, 1, 0); Expect(false, "a hop with step 0 faults"); }
        catch (InvalidOperationException) { Expect(true, "a hop with step 0 faults"); }

        // The slot 40 value toggle.
        world = ActorWorld();
        world.Overlay.ToggleState[3] = 9;
        world.Overlay.ToggleSlot40Value(19, 30);
        Expect(world.Overlay.Tasks[0] == 19 && world.Overlay.ToggleValue == 30 && world.Overlay.ToggleState[3] == 0, "the toggle starts with its value and clears its state");
        world.Overlay.ToggleSlot40Value(19, 31);
        Expect(world.Overlay.Tasks[0] == 0 && world.Overlay.ToggleValue == 30, "a second call stops it and keeps the value");

        // The position stack.
        var mover = new FieldActor { Id = 36 };
        mover.Position.Set(-300, 512, 1000);
        world = ActorWorld(mover);
        world.Overlay.PushPosition(mover);
        mover.Position.Set(0, 0, 0);
        world.Overlay.PopPosition(mover);
        Expect(mover.Position is { X: -256, Y: 512, Z: 768 } && world.Overlay.PositionCount == 0, "a popped position comes back in whole map units, rounded toward zero");
        try { world.Overlay.PopPosition(mover); Expect(false, "popping an empty stack faults"); }
        catch (InvalidOperationException) { Expect(true, "popping an empty stack faults"); }

        // Actor moves.
        mover.Position.Set(256 * 10, 256 * 2, -256 * 3);
        world.Overlay.StartMove(world, 22, 36, 0, 128, -64, 64, 0);
        var move = world.Overlay.Moves[0];
        Expect(world.Overlay.Tasks[0] == 22 && move is { Active: 1, Actor: 36, Speed: 64, FromX: 10, ToX: 10, ToY: 130, ToZ: -67 }, "a relative move ends at the start plus the offsets");
        world.Overlay.StartMove(world, 22, 36, 1, 1, 1, 1, 1);
        Expect(world.Overlay.Moves[1].Active == 0, "an actor already moving is not added twice");
        world.Overlay.StartMove(world, 22, -36, 0, 0, 0, 0, 0);
        Expect(move.Active == 0, "a negative actor stops its move");
        world.Overlay.StartMove(world, 22, 36, 5, 6, 7, 1, 1);
        Expect(move is { Active: 1, ToX: 5, ToY: 6, ToZ: 7 }, "an absolute move ends at the given point");

        // The slot 59 table.
        world = ActorWorld();
        world.Overlay.PutTriple(17, 222, 256, 2);
        world.Overlay.PutTriple(17, 223, 1, 1);
        Expect(world.Overlay.Tasks[0] == 17 && world.Overlay.Triples[0] == (222, 256, 2) && world.Overlay.Triples[1].Key == 223 && world.Overlay.Triples[2].Key == -1,
            "the table starts its task once and fills free entries in order");
        world.Overlay.PutTriple(17, -222, 0, 0);
        Expect(world.Overlay.Triples[0].Key == -1, "a negative key frees its entry");

        // Slot 45 turns and counter.
        var turner = new FieldActor { Id = 35 };
        world = ActorWorld(turner);
        world.Overlay.StartTurn(world, 20, 35);
        Expect(world.Overlay.TurnStarted && world.Overlay.Turns[0].Actor == 35 && world.Overlay.Turns[1].Actor == -1 && turner.RotationY == 512, "a turn takes the first free entry and sets yaw 512");
        world.Overlay.StartCounter(19, 43);
        Expect(world.Overlay.Tasks[1] == 19 && world.Overlay is { CounterValue: 43, CounterC: 8 }, "the counter starts with its value and 8");

        // Slot 27 yaw task.
        turner.RotationY = -100;
        world.Overlay.StartYawTask(world, 2, 35);
        Expect(world.Overlay.Tasks[2] == 2 && world.Overlay is { YawActor: 35, YawSixteen: 16, YawStart: -100 }, "the yaw task stores the actor's yaw");
        world.Overlay.YawActor = 0;
        world.Overlay.StartYawTask(world, 2, 35);
        Expect(world.Overlay.YawActor == 0, "a running yaw task is left alone");

        // Leader position, list, fades.
        world.Leader.Position.Set(-511, 256, 300);
        world.Overlay.SaveLeaderPosition(world);
        Expect(world.Overlay is { LeaderMarkX: -1, LeaderMarkY: 1, LeaderMarkZ: 1 }, "the leader's position is saved in map units");
        world.Overlay.AddToValueList(6, 35);
        world.Overlay.AddToValueList(6, 36);
        Expect(world.Overlay.ValueList[0] == (35, 0) && world.Overlay.ValueList[1].Value == 36 && world.Overlay.ValueList[2].Value == -1, "the list fills its free entries");
        var tinted = new FieldActor { Id = 50, ModelRed = 128, ModelGreen = 0, ModelBlue = 64 };
        world = ActorWorld(tinted);
        world.Overlay.StartScaledColourFade(world, 15, 50, 0, 128, 64, 8);
        var fade = world.Overlay.ScaledColourFades[0];
        Expect(fade is { Red: 128 << 7, StepRed: -(128 << 7) / 8, StepGreen: (128 << 7) / 8, StepBlue: 0, Frames: 8, Actor: 50 } && world.Overlay.ScaledColourFades[1].Actor == -2,
            "a fade starts at the model colour × 128 and steps toward the target");
        world.FieldRed = 10;
        world.Overlay.StartScaledColourFade(world, 15, -1, 10, 0, 0, 3);
        Expect(world.Overlay.ScaledColourFades[1] is { Red: 10 << 7, StepRed: 0, Actor: -1 }, "actor -1 fades the field colour");

        // Slot 31 pick table, read from a synthetic image.
        var image = new byte[EventSlot.Size];
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x08), EventSlot.Base + EventSlot.ScriptStart);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x0C), (uint)(0x6000 - EventSlot.ScriptStart));
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x40), EventSlot.Base + 0x60);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x4C), EventSlot.Base + 0x62);
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x60), EventSlot.AddressOf(0x100));
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x62), EventSlot.AddressOf(0x100));
        image[FieldOverlay.PickTable + 3] = 51;
        var pickSlot = new EventSlot(31, image);
        var picked = new FieldActor { Id = 51 };
        world = ActorWorld(picked);
        world.Overlay.PickActor(world, pickSlot, 49);
        Expect(world.Overlay.ShimmerActor == 51, "the pick takes table byte n - 46");
        world.Overlay.PickActor(world, pickSlot, 46);
        Expect(world.Overlay.ShimmerActor == 0 && picked is { ShadeRed: 128, ShadeGreen: 128, ShadeBlue: 128 }, "the previous pick gets its model bytes back to 128");

        // Slot 38 saved colours.
        var glowing = new FieldActor { Id = 90, ShadeRed = 7, ShadeGreen = 8, ShadeBlue = 9 };
        world = ActorWorld(glowing, new FieldActor { Id = 120 });
        world.Overlay.SaveActorColour(world, 3, 90);
        world.Overlay.SaveActorColour(world, 3, 120);
        Expect(world.Overlay.SavedColours[0] is { Byte4: 7, Byte5: 8, Byte6: 9, Byte7: 32 } && glowing is { ShadeRed: 0, ShadeCode: 32 }
               && world.Overlay.SavedColourCount == 1 && world.Overlay.SavedColours[1].Actor is not null,
            "the colour routine saves the model bytes after setting +0x07 to 32; only the first call counts");

        // Slot 54, 62, 59, 51, 26.
        world = ActorWorld(new FieldActor { Id = 17, Byte49 = 5, Word4A = 6 });
        world.Overlay.StartSlot54Task(16, 10, 0x5758);
        Expect(world.Overlay is { Slot54Value: 10, Slot54Word4: 1024, Slot54Word8: 128, Slot54Data: 0x5758 }, "slot 54 starts with its globals");
        world.Overlay.StartSlot54Task(16, 99, 0);
        Expect(world.Overlay.RecordWords[0, 2] == 1 && world.Overlay.Slot54Value == 10, "a running slot 54 task only gets +4 = 1");
        world.Overlay.ToggleSlot62Task(world, 6, 17);
        Expect(world.Overlay.Tasks[1] == 6 && world.Actors[1] is { Byte49: 0, Word4A: 0 }, "the slot 62 toggle clears the actor's +0x49 and +0x4A");
        var jumper = new FieldActor { Id = 222, Flags50 = 0x4000 };
        jumper.Position.Set(256 * 3, 0, 256 * 4);
        world = ActorWorld(jumper);
        world.Overlay.StartPointJump(world, 4, 222, 80, -32, 400);
        Expect(world.Overlay is { PointJumpStep: 195, PointJumpFrames: 192, PointJumpFromX: 3, PointJumpFromZ: 4, PointJumpToY: -32 } && (jumper.Flags50 & 0x200) != 0,
            "the slot 59 jump stores its start, end and step 195");
        world.Overlay.ToggleSlot51Task(world, 14, 222);
        Expect(world.Overlay is { Slot51X: 3, Slot51Z: 4 } && world.Overlay.Tasks[1] == 14, "the slot 51 toggle saves the actor's position");
        world.Overlay.AddSlot26Group(20, 48);
        world.Overlay.AddSlot26Group(20, 50);
        world.Overlay.AddSlot26Group(20, 49);
        Expect(world.Overlay.Slot26Count == 2 && world.Overlay.Slot26Groups[1].Value == 50 && world.Overlay.Tasks[2] == 20, "slot 26 fills two groups at most");

        // Toggles with record parameters.
        world = ActorWorld();
        world.Overlay.StartSlot31Timer(world, 23, 31);
        Expect(world.Variables[6] == 1 && world.Overlay.RecordWords[0, 2] == 15, "the slot 31 timer gives its record half the frames");
        world.Flags[1247] = 1;
        world.Overlay.StartSlot31Timer(world, 24, 31);
        Expect(world.Overlay.Tasks[1] == 0, "story flag 1247 blocks the timer");
        world.Overlay.ToggleSeeded(2, 0, 256);
        Expect(world.Overlay.RecordWords[1, 3] == 256, "the slot 113 toggle starts with +6 = 256");

        // Slot 52 negative restart.
        world = ActorWorld();
        world.Overlay.StartSlot52Task(14, 81, 1, 2, 3);
        world.Overlay.StartSlot52Task(-14, 0, 0, 0, 0);
        Expect(world.Overlay.Tasks[0] == -14 && world.Overlay.Slot52Scale == 4096 && world.Overlay.Slot52C == 3, "a negative task restarts the record with a negative id");

        // Camera save and restore.
        world.Camera.PitchTarget = 100; world.Camera.YawTarget = 200; world.Camera.DistanceTarget = 300;
        world.Camera.FocusTarget.Set(-257, 512, 1024);
        world.Overlay.SaveCamera(world.Camera);
        world.Camera.PitchTarget = 0; world.Camera.FocusTarget.Set(0, 0, 0);
        world.Overlay.RestoreCamera(world.Camera);
        Expect(world.Camera is { PitchTarget: 100, PitchApplied: 100, YawApplied: 200, DistanceApplied: 300 } && world.Camera.FocusTarget is { X: -256, Y: 512, Z: 1024 }
               && world.Camera.FocusApplied.X == 0, "a restore applies the angles at once and sets the focus target only");

        // Actor marks.
        var marked = new FieldActor { Id = 127, Flags50 = 0x4000 };
        marked.MarkFlag40(0);
        Expect((marked.Flags50 & 0x40) != 0, "flag 0x40 is set when the second argument is 0");
        marked.MarkFlag40(1);
        Expect((marked.Flags50 & 0x40) == 0, "and cleared otherwise");
        marked.MarkArc(1);
        Expect((marked.Flags50 & 0x200) != 0, "the arc mark is set on a guarded actor");
        new FieldActor().MarkArc(1);
        marked.MarkSlot43(127);
        Expect(marked is { Byte59: 1, Byte49: 3 }, "the slot 43 mark sets +0x59 and +0x49 by id");
        marked.Byte49 = 9; marked.MarkSlot43(128);
        Expect(marked.Byte49 == 9, "an actor already marked is left");
        marked.Flags = 0;
        marked.ChangeFlagsSwapped(0, 0x40, 1, 0x10);
        Expect(marked.Flags == 0x10040 && (marked.Flags50 & 0x10) != 0, "the slot 14 set ors high << 16 | low");
        marked.ChangeFlagsSwapped(1, 1, 0x40, 0x10);
        Expect(marked.Flags == 0 && (marked.Flags50 & 0x10) == 0, "the slot 14 clear takes the halves the other way round");
        world = ActorWorld();
        var locked = new FieldActor { Byte59 = 2 };
        world.Overlay.MarkSlot32(locked);
        Expect(locked.Byte59 == 2, "the slot 32 mark leaves 2");
        world.Overlay.Slot32Lock = 1; locked.Byte59 = 0;
        world.Overlay.MarkSlot32(locked);
        Expect(locked.Byte59 == 0, "the slot 32 lock blocks the mark");

        // Small task routines.
        world.Overlay.Slot35Byte = 5; world.Overlay.Tasks[3] = 4;
        world.Overlay.StopSlot35Task(4);
        Expect(world.Overlay.Tasks[3] == 0 && world.Overlay.Slot35Byte == 0, "the slot 35 stop clears its byte");
        world.Overlay.Slot40Counter = 5;
        world.Overlay.ToggleSlot40CounterTask(13);
        Expect(world.Overlay.Slot40Counter == 0 && world.Overlay.Tasks[0] == 13, "the slot 40 toggle starts and clears its counter");
        world.Overlay.Slot40Entries[1].Key = 7;
        world.Overlay.ReleaseSlot40(7);
        Expect(world.Overlay.Slot40Entries[1].State == 2 && world.Overlay.Slot40Entries[0].State == 0, "the slot 40 release marks matching entries");
        world.Flags[1401] = 1;
        world.Overlay.ToggleSlot59Task(world, 6);
        Expect(world.Overlay.FindTask(6) < 0, "story flag 1401 blocks the slot 59 toggle");
        world.Overlay.StartSlot46Task(12);
        Expect(world.Overlay.Slot46Word == 24, "the slot 46 start sets 24");

        // World routines.
        world.Scenario = 1;
        world.ScenarioProgress[1].Second = 494;
        world.Actors.Add(new FieldActor { Id = 60 });
        world.CheckSlot36Effect();
        Expect(world.Overlay.FindTask(11) >= 0 && world.Overlay.Slot36Angles[1] == 2048 && world.Overlay.Slot36Words[1] == 1 << 27, "the slot 36 effect starts at progress 494");
        var left = new FieldActor();
        left.Position.Set(-10, 0, 0);
        world.LeftOfLeaderToVariable(left);
        Expect(world.Variables[0] == 1, "an actor left of the leader gives var[0] = 1");
        world.Leader.Facing = new ActorFacing(ActorFacingKind.Direction, 13);
        world.SetSlot32FieldBlock();
        Expect(world.LeaderState is { Air: 1, AirDirection: 13, FallOut: 1 }, "the slot 32 field block takes the leader's facing");
        world.PlaceLeader(112, -16, 128);
        Expect(world.FieldStateCC == 2 && world.Leader.Position is { X: 112 << 8, Y: -16 << 8, Z: 128 << 8 }, "the slot 1 placement moves the leader");
        var near = new FieldActor { Id = 83 };
        near.Position.Set(0, 0, 100);
        world.Actors.Add(near);
        world.Leader.Position.Z = 50;
        Expect(world.Overlay.StartSlot19AngleTask(world, 7, 1) == 1 && world.Overlay.Slot19Angle == 2048, "the slot 19 routine returns whether the leader is below actor 83 in z");

        // The colour grid.
        world = ActorWorld();
        world.Overlay.ToggleColourGrid(world, 21);
        var cell = world.Overlay.ColourGrid[2, 1];
        Expect(world.Overlay.Tasks[0] == 21 && cell.Kind == 16 && cell.Speed is >= 16 and < 32 && cell.Angle is >= 0 and < 4096
               && (cell.RedA & 3) == 0 && cell.RedA < 128 && (cell.RedA == 0 || cell.GreenA == 0 || cell.BlueA == 0),
            "a grid cell gets kind 16, a speed of 16..31, an angle and multiples of 4 below 128 with a channel zeroed");
        Expect(world.Overlay.ColourGrid[1, 4] is { RedA: 0, BlueB: 0 } && world.Overlay.ColourGrid[4, 3].Angle == world.Overlay.ColourGrid[0, 3].Angle,
            "row 4 is dark and column 4 copies column 0");
        world.Overlay.ToggleColourGrid(world, 21);
        Expect(world.Overlay.Tasks[0] == 0, "a second call stops the grid task");

        // Name card start, record toggles and small starts.
        world = ActorWorld();
        world.Overlay.StartNameCard(world, 4, 6);
        Expect(world.Overlay.NameCard is { Top: 88, X: 32, Right: 1, Picture: 6 }, "the name card launcher fills its block");
        world.Overlay.ToggleSlot93Task(world, 2, 0);
        Expect(world.Variables[18] == 180 && world.Overlay.Tasks[1] == 2, "the slot 93 toggle with value 0 sets var[18] = 180");
        world.Overlay.ToggleSlot97Task(20, 7, 32);
        Expect(world.Overlay.RecordWords[2, 2] == 7 && world.Overlay.RecordWords[2, 3] == 128, "the slot 97 toggle stores a and 4096 / frames");
        world.Overlay.ToggleSeeded(9, 384);
        Expect(world.Overlay.RecordWords[3, 2] == 384, "an inline toggle sets its record halfword");
        world.Overlay.StartSlot39Task(7);
        Expect(world.Overlay.Slot39C == -256, "the slot 39 start sets -256");
        world.Overlay.ToggleSlot88Task(5, 14, 1);
        Expect(world.Overlay is { Slot88A: 14, Slot88B: 1, Slot88C: 0 }, "the slot 88 toggle stores its words");
        world.ArmHitRequest();
        Expect(world is { HitRequest: 1, HitAmount: 10 }, "the slot 39 routine arms a hit request with 10");
        world.Overlay.Slot58A = 600; world.Overlay.Slot58B = 400;
        Expect(world.Overlay.InSlot58Area() == 1, "the slot 58 area test accepts a point inside");
        world.Overlay.Slot58B = 465;
        Expect(world.Overlay.InSlot58Area() == 0, "and rejects one outside");
    }
}
