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
    }
}
