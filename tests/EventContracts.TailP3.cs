// SPDX-License-Identifier: AGPL-3.0-only
using System.Linq;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Tests;

/// <summary>Checks of the fourth native partition's launchers and handlers on synthetic state.</summary>
public partial class EventContracts
{
    private void TailP3Checks()
    {
        // camera.chase_actor: mode 1 steps for its frames, mode 2 eases, a second call stops.
        var world = new FieldWorld();
        var overlay = world.Overlay;
        world.Actors.AddRange([new FieldActor { Id = 1 }, new FieldActor { Id = 5 }]);
        world.Actors[1].Position.Set(4096, 0, 0);
        world.Variables[0] = 9;
        overlay.ChaseCamera(world, 3, 5, 4, 1, 0, -2, 0);
        Expect(overlay.Tasks[0] == 3 && overlay.ChaseStep is { X: 1024, Y: -128 }, "chase mode 1 keeps (point - focus) / frames");
        for (int i = 0; i < 4; i++) overlay.CameraChaseHandler(world, 0);
        Expect(world.Camera.FocusTarget is { X: 4096, Y: -512 } && world.Camera.FocusApplied.X == 0, "it moves the focus target only");
        Expect(!overlay.CameraChaseHandler(world, 0) && world.Variables[0] == 0, "after its frames the task ends with var[0] = 0");
        overlay.Tasks[0] = 0;
        world.Camera.Focus(0, 0, 0, 0);
        overlay.ChaseCamera(world, 3, 5, 2, 2, 0, 0, 0);
        overlay.CameraChaseHandler(world, 0);
        Expect(world.Camera.FocusTarget.X == 0, "mode 2 starts at sine 0");
        overlay.CameraChaseHandler(world, 0);
        Expect(world.Camera.FocusTarget.X == 2896, "then sine of 512: " + world.Camera.FocusTarget.X);
        Expect(!overlay.CameraChaseHandler(world, 0), "and ends short of the end");
        overlay.Tasks[0] = 0;
        overlay.ChaseCamera(world, 3, 5, 2, 0, 0, 0, 0);
        overlay.ChaseCamera(world, 3, 5, 2, 0, 0, 0, 0);
        Expect(overlay.Tasks.All(task => task == 0), "a second call stops the chase");

        // actor.colour_fade: from one colour to another, then the task ends.
        world = new FieldWorld(); overlay = world.Overlay;
        world.Actors.AddRange([new FieldActor { Id = 1 }, new FieldActor { Id = 7 }]);
        var slot = DataSlot(0x00FF, 0x0000, unchecked((short)0xFF00));
        overlay.FadeColour(slot, FieldOverlay.ColourFadeCapacity, 2, 7, 0x6000, 2048);
        Expect(overlay.Tasks[0] == 2 && overlay.ColourFades[0] is { Actor: 7, From: { Red: 255 }, To: { Blue: 255 } }, "a fade takes its colours from the script");
        overlay.ColourFadeHandler(world, 0); overlay.ColourFadeHandler(world, 0);
        Expect(world.Actors[1] is { BodyRed: 127, BodyBlue: 127, BodyCode: 0x21 }, "the colour blends by the position");
        Expect(!overlay.ColourFadeHandler(world, 0) && world.Actors[1].BodyBlue == 255 && overlay.ColourFades[0].Actor == -1, "at 4096 the fade ends");

        // actor.turn: the shorter of two differences per frame.
        world = new FieldWorld(); overlay = world.Overlay;
        world.Actors.AddRange([new FieldActor { Id = 1 }, new FieldActor { Id = 4, RotationX = 100 }]);
        overlay.TurnActor(world, 3, 4, 0, 3840, 2);
        Expect(overlay.Turns[0] is { Actor: 4, Axis: 0, Step: -177, Frames: 2 }, "a turn goes the way below 0: " + overlay.Turns[0]);

        // task.level, actor.sequence, effect level and the scanline tint.
        world = new FieldWorld(); overlay = world.Overlay;
        overlay.StartLevelTask(6, 1);
        Expect(overlay is { LevelDirection: 1, Level: 4096 } && overlay.Bit(1) == 1, "the level task starts at 4096 and sets bit 1");
        overlay.SequenceActorTask(9, 19, 5, 0x6000);
        Expect(overlay.SequenceData == 0 && overlay.SequenceMode == 5, "mode 5 stores no data");
        overlay.EffectLevel = 4096;
        overlay.ScanlineTintHandler(world, 0);
        Expect(world.TaskPrimitives.Count == 113 && world.TaskPrimitives[0] is { Kind: TaskPrimitiveKind.Rectangle, Colour.Green: 128, Blend: ScreenBlend.Add }
            && world.TaskPrimitives[1] is { Kind: TaskPrimitiveKind.Line, Y0: 222, Colour.Green: 64, Blend: ScreenBlend.Subtract }, "the tint draws a rectangle and 112 lines");

        // camera.shift: a relative move over frames, then var[1] = 0.
        world = new FieldWorld(); overlay = world.Overlay;
        world.Variables[1] = 4;
        overlay.ShiftCamera(2, 4, 0, -2, 2);
        overlay.CameraShiftHandler(world, 0); overlay.CameraShiftHandler(world, 0);
        Expect(world.Camera.FocusTarget is { X: 1024, Z: -512 }, "a shift moves the focus target by its offset");
        Expect(!overlay.CameraShiftHandler(world, 0) && world.Variables[1] == 0, "and ends with var[1] = 0");

        // actor.hop, the circle tables and the rings.
        world = new FieldWorld(); overlay = world.Overlay;
        world.Actors.AddRange([new FieldActor { Id = 1 }, new FieldActor { Id = 42 }]);
        world.Actors[1].Position.Set(0, 300, 0);
        overlay.HopActor(world, 4, 42, 12, 3, 8);
        Expect(overlay.Hops[0] is { Used: true, Actor: 42, Speed: -3072, Step: 256, BaseY: 300 } && world.Actors[1].Flags50 == 0x200, "a hop takes the actor");
        overlay.StartCircleTables(5);
        Expect(overlay.CircleSines[8] == 4096 && overlay.CircleCosines[16] == -4096, "the circle tables hold sine and cosine at steps of 128");
        overlay.StartRing(DataSlot(1, 2, 3, 4), 6, 0x6000);
        Expect(overlay.RingsStarted && overlay.Rings[0] is { State: 1, X: 1, Size: 4, Spread: 16 }, "a ring copies its four half-words");

        // The plain setters.
        world = new FieldWorld();
        world.Actors.AddRange([new FieldActor { Id = 1 }, new FieldActor { Id = 60 }]);
        world.Flags[110] = 1;
        world.ScenarioProgress[world.Scenario].Second = 200;
        world.Actors[1].Entry1E = 5;
        world.ClearStoryEntry1E();
        Expect(world.Actors[1].Entry1E == 0, "the slot 4 routine clears actor 60 for mark 200");
        world.Flags[111] = 1; world.Actors[1].Entry1E = 5;
        world.ClearStoryEntry1E();
        Expect(world.Actors[1].Entry1E == 5 && world.Actors[0].Entry1E == 0, "flag 111 names actor 85 (here the first entry)");
        // Slot 29's lever, slot 19's swinging pair and slot 53's body fade.
        world = new FieldWorld(); overlay = world.Overlay;
        world.Actors.AddRange([new FieldActor { Id = 1 }, new FieldActor { Id = 131 }, new FieldActor { Id = 93 }, new FieldActor { Id = 94, Entry1E = 3 }]);
        world.Flags[144] = 1;
        overlay.TurnLever(6, 131);
        bool turning = true; int frames = 0;
        while (turning) { turning = overlay.LeverTurnHandler(world, 0); frames++; }
        Expect(frames == 8 && world.Actors[1].RotationZ == -512, "a lever turns an eighth of a turn down when its flag is set");
        overlay.SwingPair(2, 93, 94, 1);
        for (int i = 0; i < 9; i++) overlay.PairSwingHandler(world, 1);
        Expect(world.Actors[2].RotationY == -1152 && world.Actors[3].RotationY == 1152 && !overlay.PairSwingHandler(world, 1) && world.Actors[3].Entry1E == 0,
            "a pair swings nine frames apart, then the task ends and clears +0x1E");
        overlay.FadeBody(18, 93, 1);
        int record = overlay.FindTask(18);
        overlay.BodyFadeHandler(world, record);
        Expect(world.Engine7C == 31 && world.Actors[2] is { BodyRed: 5, BodyCode: 0x21 }, "a body fade in starts dark");
        while (overlay.BodyFadeHandler(world, record)) { }
        Expect(world.Actors[2] is { BodyRed: 255, BodyCode: 0x21 }, "and ends at full colour");
        overlay.PuzzleMask = 0b100;
        overlay.TestPuzzleBit(world, 2);
        Expect(world.Variables[62] == 1, "puzzle_bit reads its bit");
    }
}
