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
        Expect(overlay.Tasks[0] == 2 && overlay.ScriptColourFades[0] is { Actor: 7, From: { Red: 255 }, To: { Blue: 255 } }, "a fade takes its colours from the script");
        overlay.ColourFadeHandler(world, 0); overlay.ColourFadeHandler(world, 0);
        Expect(world.Actors[1] is { ShadeRed: 127, ShadeBlue: 127, ShadeCode: 0x21 }, "the colour blends by the position");
        Expect(!overlay.ColourFadeHandler(world, 0) && world.Actors[1].ShadeBlue == 255 && overlay.ScriptColourFades[0].Actor == -1, "at 4096 the fade ends");

        // actor.turn: the shorter of two differences per frame.
        world = new FieldWorld(); overlay = world.Overlay;
        world.Actors.AddRange([new FieldActor { Id = 1 }, new FieldActor { Id = 4, RotationX = 100 }]);
        overlay.TurnActorModel(world, 3, 4, 0, 3840, 2);
        Expect(overlay.RecordWords[0, FieldOverlay.TurnActorWord] == 4 && overlay.RecordWords[0, FieldOverlay.TurnStepWord] == -177
            && overlay.RecordWords[0, FieldOverlay.TurnFramesWord] == 2, "a turn goes the way below 0: " + overlay.RecordWords[0, FieldOverlay.TurnStepWord]);

        // task.level, actor.sequence, effect level and the scanline tint.
        world = new FieldWorld(); overlay = world.Overlay;
        overlay.StartLevelTask(6, 1);
        Expect(overlay is { LevelDirection: 1, Level: 4096 } && overlay.Bit(1) == 1, "the level task starts at 4096 and sets bit 1");
        overlay.SequenceActorTask(9, 19, 5, 0x6000);
        Expect(overlay.SequenceData == 0 && overlay.SequenceMode == 5, "mode 5 stores no data");
        overlay.EffectLevel = 4096;
        overlay.ScanlineTintHandler(world, 0);
        Expect(world.Overlay.Draws.OfType<TaskPrimitive>().ToList().Count == 113 && world.Overlay.Draws.OfType<TaskPrimitive>().ToList()[0] is { Kind: TaskPrimitiveKind.Rectangle, Colour.Green: 128, Blend: ScreenBlend.Add }
            && world.Overlay.Draws.OfType<TaskPrimitive>().ToList()[1] is { Kind: TaskPrimitiveKind.Line, Y0: 222, Colour.Green: 64, Blend: ScreenBlend.Subtract }, "the tint draws a rectangle and 112 lines");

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
        overlay.StartCircleTables(5);
        Expect(overlay.CircleSines[8] == 4096 && overlay.CircleCosines[16] == -4096, "the circle tables hold sine and cosine at steps of 128");
        overlay.StartEffectRing(DataSlot(1, 2, 3, 4), 6, 0x6000);
        Expect(overlay.RingsStarted && overlay.Rings[0] is { State: 1, X: 1, Size: 4, Spread: 16 }, "a ring copies its four half-words");

        // The plain setters.
        world = new FieldWorld();
        world.Actors.AddRange([new FieldActor { Id = 1 }, new FieldActor { Id = 60 }]);
        world.Flags[110] = 1;
        world.ScenarioProgress[world.Scenario].Second = 200;
        world.Actors[1].Word1E = 5;
        world.ClearStoryWord1E();
        Expect(world.Actors[1].Word1E == 0, "the slot 4 routine clears actor 60 for mark 200");
        world.Flags[111] = 1; world.Actors[1].Word1E = 5;
        world.ClearStoryWord1E();
        Expect(world.Actors[1].Word1E == 5 && world.Actors[0].Word1E == 0, "flag 111 names actor 85 (here the first entry)");
        // Slot 29's lever, slot 19's swinging pair and slot 53's body fade.
        world = new FieldWorld(); overlay = world.Overlay;
        world.Actors.AddRange([new FieldActor { Id = 1 }, new FieldActor { Id = 131 }, new FieldActor { Id = 93 }, new FieldActor { Id = 94, Word1E = 3 }]);
        world.Flags[144] = 1;
        overlay.TurnLever(6, 131);
        bool turning = true; int frames = 0;
        while (turning) { turning = overlay.LeverTurnHandler(world, 0); frames++; }
        Expect(frames == 8 && world.Actors[1].RotationZ == -512, "a lever turns an eighth of a turn down when its flag is set");
        overlay.SwingPair(2, 93, 94, 1);
        for (int i = 0; i < 9; i++) overlay.PairSwingHandler(world, 1);
        Expect(world.Actors[2].RotationY == -1152 && world.Actors[3].RotationY == 1152 && !overlay.PairSwingHandler(world, 1) && world.Actors[3].Word1E == 0,
            "a pair swings nine frames apart, then the task ends and clears +0x1E");
        overlay.FadeBody(18, 93, 1);
        int record = overlay.FindTask(18);
        overlay.BodyFadeHandler(world, record);
        Expect(world.ServiceByte7C == 31 && world.Actors[2] is { ShadeRed: 5, ShadeCode: 0x21 }, "a body fade in starts dark");
        while (overlay.BodyFadeHandler(world, record)) { }
        Expect(world.Actors[2] is { ShadeRed: 255, ShadeCode: 0x21 }, "and ends at full colour");
        world.OrderMask = 0b100;
        world.TestOrderBit(2);
        Expect(world.Variables[62] == 1, "order_bit reads its bit");
        // actor.sprite: a chain of two descriptors drawn at an actor; the leader placed at an actor.
        world = new FieldWorld(); overlay = world.Overlay;
        world.Actors.AddRange([new FieldActor { Id = 1 }, new FieldActor { Id = 4, ModelRed = 9 }]);
        world.Actors[1].Position.Set(-300, 512, 0);
        var sprites = new short[28];
        unchecked
        {
            sprites[0] = (short)0x601C; sprites[1] = (short)0x8014; sprites[2] = -160; sprites[3] = -242; sprites[4] = 256; sprites[5] = 256;
            sprites[6] = 320; sprites[7] = 256; sprites[8] = 0; sprites[9] = 480; sprites[12] = 255; sprites[13] = 255;
            sprites[16] = 96;
        }
        slot = DataSlot(sprites);
        overlay.AttachSprite(slot, 1, 4, 0, 0x6000);
        overlay.AttachSprite(slot, 1, 4, 0, 0x6000);
        Expect(overlay.SpriteMarkers[0].Parts.Length == 2 && !overlay.SpriteMarkers[1].Used && overlay.SpriteMarkers[0].Parts[1].X == 96,
            "a sprite chain follows its links and an actor holds one entry");
        Expect(overlay.SpriteMarkers[0].Parts[0] is { TexturePage: 0xB5, Clut: 480 << 6 }, "the page bits and CLUT word are the routine's");
        overlay.SpriteHandler(world, 0);
        Expect(world.Overlay.Draws.OfType<TaskActorSprite>().ToList().Count == 1 && world.Overlay.Draws.OfType<TaskActorSprite>().ToList()[0] is { X: -1, Y: 2, Colour.Red: 9 }, "the handler anchors the chain at the actor");
        overlay.AttachSprite(slot, 1, -4, 0, 0);
        Expect(!overlay.SpriteHandler(world, 0), "a negative actor frees its entry and the task ends");
        world.PlaceLeaderAt(4, 1, 0, -1);
        Expect(world.Leader.Position is { X: -44, Y: 512, Z: -256 }, "the leader is placed at an actor plus an offset");
        // Slot 22's drift handler reads partition 1's drift launchers.
        world = new FieldWorld(); overlay = world.Overlay;
        world.Actors.AddRange([new FieldActor { Id = 1 }, new FieldActor { Id = 22 }, new FieldActor { Id = 23 }, new FieldActor { Id = 24 }]);
        overlay.SetDrift(1, 0, -1);
        overlay.ToggleDrift(6, 1, 100);
        overlay.DriftHandler(world, 0);
        Expect(overlay is { DriftPhase: 0, DriftRate: 412 } && world.ServiceByte7C == 38 && world.Actors[2].Position is { X: 256, Z: -256 },
            "a beat restarts the phase, steps the rate and moves the three actors");
        overlay.DriftHandler(world, 0);
        Expect(overlay.DriftPhase == 412 && world.Actors[3].Position.X == 512, "between beats the phase grows by the rate");
        // Slot 35's burst: a shaking circle of 24 objects.
        world = new FieldWorld(); overlay = world.Overlay;
        world.Actors.AddRange([new FieldActor { Id = 1 }, new FieldActor { Id = 117 }]);
        world.Actors[1].Position.Set(2560, 4096, 0);
        overlay.StartBurst(world, 22, 117);
        Expect(overlay.Tasks[0] == 22 && overlay.BurstStarted == 1 && overlay.BurstGroups[0].Particles[0] is { X: 640, Y: 0, Red: 128 }, "a burst takes the actor's point 16 above it");
        overlay.Slot35BurstHandler(world, 0);
        Expect(world.DisplayX == -2 && world.Overlay.Draws.OfType<TaskObject>().ToList().Count == 24 && world.Overlay.Draws.OfType<TaskObject>().ToList()[0] is { Resource: 501, X: 10 }, "it shakes and draws 24 objects");
        int burstFrames = 1;
        while (overlay.Slot35BurstHandler(world, 0)) burstFrames++;
        Expect(burstFrames == 19 && world.DisplayX == 0 && overlay.BurstStarted == 0, "11 shaking frames, a turn, 6 more and a reset, then the task ends: " + burstFrames);
        // The leader's touched entry.
        world = new FieldWorld();
        world.Actors.AddRange([new FieldActor { Id = 1 }, new FieldActor { Id = 2, ObjectWord0C = -7 }]);
        Expect(world.LeaderTouchedWord() == 0, "no touched entry reads 0");
        world.LeaderWord20 = 2;
        Expect(world.LeaderTouchedWord() == -7, "a touched entry reads its object's +0x0C");
    }
}
