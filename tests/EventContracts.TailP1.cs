// SPDX-License-Identifier: AGPL-3.0-only
using System.Linq;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Tests;

/// <summary>Checks of the partition-1 natives and task handlers on synthetic state.</summary>
public partial class EventContracts
{
    private static FieldWorld TailWorld(params byte[] ids)
    {
        var world = new FieldWorld();
        foreach (byte id in ids) world.Actors.Add(new FieldActor { Id = id });
        return world;
    }

    private void TailP1Checks()
    {
        // task_start_arg / toggle_arg / start_value / toggle_value / stop_unlatch.
        var world = TailWorld(0);
        var overlay = world.Overlay;
        overlay.StartWithArgument(26, 97);
        overlay.StartWithArgument(26, 5);
        Expect(overlay.Tasks[0] == 26 && overlay.Tasks[1] == 26 && overlay.RecordWords[0, 2] == 97 && overlay.RecordWords[1, 2] == 5,
            "task_start_arg starts a second copy and writes each record's +0x04");
        overlay.ToggleWithArgument(26, 1);
        Expect(overlay.Tasks[0] == 0 && overlay.Tasks[1] == 26, "task_toggle_arg stops the first record running the id");
        overlay.StartWithValue(2, 180);
        Expect(overlay.TaskValue[2] == 180 && overlay.TaskCount2[2] == 0, "task_start_value stores the value and clears the counter");
        overlay.ToggleWithValue(-3, 7);
        Expect(overlay.FindTask(-3) >= 0 && overlay.TaskValue[3] == 7, "a negative id keeps its words under |id|");
        overlay.TaskLatch[3] = 1;
        overlay.StopAndUnlatch(-3);
        Expect(overlay.FindTask(-3) < 0 && overlay.TaskLatch[3] == 0, "task_stop_unlatch frees the record and the latch");

        // The slot-59 turn handler.
        world = TailWorld(0, 180); overlay = world.Overlay;
        overlay.StartWithValue(2, 180);
        world.Variables[0] = 9;
        int frames = 0;
        while (overlay.TurnEighthHandler(world, 0)) frames++;
        Expect(frames == 15 && world.Actor(180).RotationZ == 512 && world.Variables[0] == 0, "the turn adds 32 for 16 frames and clears var[0]");

        // actor_fade and its handler.
        world = TailWorld(0, 56, 9); overlay = world.Overlay;
        world.Actor(56).CompanionId = 9; world.Actor(56).Word1E = 3;
        overlay.FadeActor(10, 56);
        Expect(overlay.Tasks[0] == 10 && overlay.Fades[0] is { Active: 1, Actor: 56, Level: 0 }, "actor_fade starts the task and fills an entry");
        overlay.FadeHandler(world, 0);
        Expect(world.Actor(56) is { ShadeRed: 120, ShadeCode: 0x21 } && world.Actor(9).ModelBlue == 120, "a fade frame darkens both actors by 8");
        frames = 1;
        while (overlay.FadeHandler(world, 0)) frames++;
        Expect(frames == 15 && world.Actor(56) is { ShadeGreen: 0, Word1E: 0 } && world.Variables[0] == 0, "the fade reaches 0 on its 16th frame and ends the task");

        // burst.
        world = TailWorld(0, 84); overlay = world.Overlay;
        world.Actor(84).Position.Set(10 << 8, -5 << 8, 300);
        overlay.StartBurst(world, 4, 84, 0, -24, 0);
        var burst = overlay.Bursts[0];
        Expect(burst is { Life: 20, Speed: 4096 } && burst.Sprites[1] is { X: 10, Y: -29, Z: 1, Angle: 128 } && burst.Sprites[31].Angle == 3968,
            "a burst puts 32 sprites at the actor plus the offset around a full circle");
        overlay.BurstHandler(world, 0);
        Expect(overlay.Draws.Count == 32 && overlay.Draws[1] is TaskObject { Resource: 501, X: 10, Y: -29, Z: 1, Colour.Red: 128 },
            "a live burst draws its 32 sprites where they were");
        Expect(burst.Sprites[0] is { X: 13, Y: -30, Z: 1 } && burst.Speed == 3584 && burst.Life == 19, "a frame moves each sprite up one unit and out three");
        frames = 1;
        while (overlay.BurstHandler(world, 0)) frames++;
        Expect(frames == 20 && burst.Life == 0, "a burst lives 20 frames; the task ends on the next");

        // pulse.
        world = TailWorld(0); overlay = world.Overlay;
        overlay.TogglePulse(world, 24);
        overlay.PulseHandler(world, 0);
        Expect(world.Level9C == 128 && overlay.PulsePhase == 96, "the pulse starts at 128");
        overlay.PulsePhase = 1024; overlay.PulseHandler(world, 0);
        Expect(world.Level9C == 255, "a quarter turn reaches 255");
        overlay.TogglePulse(world, 24);
        Expect(world.Level9C == 128 && overlay.Tasks.All(task => task == 0), "stopping the pulse puts the level back to 128");

        // palette task.
        world = TailWorld(0, 77); overlay = world.Overlay;
        world.Variables[1] = 4; world.Actor(77).Word4A = 5;
        Expect(overlay.TogglePaletteTask(world, 2) && world.Variables[1] == 0 && world.Actor(77).Word4A == 0, "the palette task starts and the edit is due");
        Expect(!overlay.TogglePaletteTask(world, 2) && overlay.FindTask(2) < 0, "a second call stops it without an edit");
        world.Flags[94] = 1;
        Expect(!overlay.TogglePaletteTask(world, 2) && overlay.FindTask(2) < 0, "story flag 94 blocks the task and the edit");

        // ring and slot-80 effect launchers.
        world = TailWorld(0); overlay = world.Overlay;
        overlay.ToggleRings(17, 48, 255, 0, 0);
        Expect(overlay is { RingActor: 48, RingRed: 255, RingFrame: 0 } && overlay.FindTask(17) == 0, "ring_toggle starts with its colour");
        overlay.AddEffectActor(world, 5, 25); overlay.AddEffectActor(world, 5, 26);
        Expect(overlay.EffectStarted == 1 && overlay.EffectCount == 2 && overlay.EffectActors[1] == 26 && overlay.FindTask(5) == 1,
            "effect_add starts its task once and lists each actor");

        // drift toggle.
        overlay.ToggleDrift(6, 1, 20);
        Expect(overlay is { DriftRate: 512, DriftStep: -20, DriftPhase: 4096 } && overlay.DriftActors[2] == 24, "a fast drift starts at rate 512 with a negative step");

        // Latched and record-word launchers.
        world = TailWorld(0); overlay = world.Overlay;
        overlay.StartWithWord6(9, 1);
        Expect(overlay.Tasks[0] == 9 && overlay.RecordWords[0, 3] == 1 && overlay.RecordWords[0, 2] == 0, "task_start_word6 writes +0x06 and clears +0x04");
        overlay.StartLatched(2, 99, 100, 1);
        overlay.StartLatched(2, 5, 6, 7);
        Expect(overlay.TaskLatch[2] == 1 && overlay.TaskValue[2] == 99 && overlay.TaskValue2[2] == 100 && overlay.RecordWords[1, 2] == 1
            && overlay.Tasks.Count(task => task == 2) == 1, "task_start_latched starts once and ignores calls while latched");
        world.Variables[9] = 3; overlay.Slot81Counter = 5;
        overlay.StartLatchedClear(world, 4);
        Expect(overlay.TaskLatch[4] == 1 && world.Variables[9] == 0 && overlay.Slot81Counter == 0 && overlay.FindTask(4) == 2,
            "task_start_latched_clear latches and clears var[9] and slot 81's counter");

        // Cleared-word toggles and the armed start.
        world = TailWorld(0); overlay = world.Overlay;
        overlay.StartWithArgument(5, 9); overlay.Tasks[0] = 0;
        overlay.ToggleCleared(9, 2);
        Expect(overlay.Tasks[0] == 9 && overlay.RecordWords[0, 2] == 0, "task_toggle_cleared starts the task with cleared record words");
        overlay.ToggleCleared(9, 2);
        Expect(overlay.FindTask(9) < 0, "and stops it on the next call");
        overlay.StartArmed(6, 178);
        Expect(overlay.TaskValue[6] == 178 && overlay.TaskValue2[6] == 1 && overlay.TaskCount2[6] == 0, "task_start_armed stores the value and arms the task");
    }
}
