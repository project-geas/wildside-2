// SPDX-License-Identifier: AGPL-3.0-only
using System.Linq;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Tests;

/// <summary>Checks of the partition-R1 natives and task handlers on synthetic state.</summary>
public partial class EventContracts
{
    private void R1Checks()
    {
        // actor.turn's handler: the step for the frames, then var[0] = 0 and the end.
        var world = TailWorld(0, 9);
        var overlay = world.Overlay;
        overlay.TurnActorModel(world, 5, 9, 1, 100, 4);
        world.Variables[0] = 3;
        int frames = 0;
        while (overlay.ActorTurnHandler(world, 0)) frames++;
        Expect(frames == 4 && world.Actor(9).RotationY == 100 && world.Variables[0] == 0, "the turn handler steps 25 for 4 frames, then clears var[0]");

        // camera.sequence mode 3: 181 held frames, then a 64-step blend that ends the task.
        world = TailWorld(0, 30); overlay = world.Overlay;
        world.Actor(30).Position.Set(1 << 8, 2 << 8, 3 << 8);
        overlay.RunningSlot = DataSlot(10, 20, 30, 0, 100, 200, 300, 0, 900, 0, 700, 0, 64, 0);
        overlay.SequenceActorTask(19, 30, 3, 0x6000);
        frames = 0;
        while (overlay.CameraSequenceHandler(world, 0)) frames++;
        Expect(frames == 181 + 63 && world.Camera is { PitchTarget: 900, YawTarget: 200 + 512, DistanceTarget: 700 },
            "mode 3 holds 181 frames, then blends pitch and distance to their ends and turns the yaw by 4096/8");
        Expect(world.Camera.PitchApplied == 900, "the sequence's angles are applied at once (ease 0)");

        // slot 30's scene step 3 and the rays launcher.
        world = TailWorld(0, 72, 76); overlay = world.Overlay;
        world.Flags[89] = 1; world.Flags[92] = 1; world.Flags[94] = 1;
        overlay.Slot30SceneStep(world, 3);
        Expect(overlay.Tasks[0] == 12 && overlay.RecordWords[0, 7] is >= 15 and < 143 && overlay.Slot30Rays[3] is { Angle: 1536, Word8: 186 },
            "scene step 3 starts task 12 with its rays");
        Expect(world.Actor(72).Position.Y == -55296 && world.Actor(76).Position is { X: 32768, Y: -36864, Z: 202752 } && world.Actor(76).RotationX == 128,
            "scene step 3 places actors 72 and 76");
        overlay.ToggleSlot30Rays(world, 12);
        Expect(overlay.Tasks[0] == 0, "the rays launcher stops a running task");

        // The effect mesh renderer: one quad of record 1 in entry 512 + 1, offset by the position less var[17], var[18].
        world = TailWorld(0); overlay = world.Overlay;
        const uint data = EventSlot.Base + 0x1000;
        overlay.RunningSlot = DataSlot(
            -5, 6, 7, 0, 8, -9, 10, 0, 11, 12, 13, 0, 14, 15, 16, 0,   // four vertices at +0
            0, 1, 2, 3,                                                // indices at +32
            0x0105, 0x2003, 0x4030, 0);                                // attributes at +40: page 5, y 1, row 3, u0 32, v0 48, u1 64
        overlay.ResetEffects();
        overlay.LoadEffectMesh(1, 1, 1, data, data + 32, data + 40, 0x1400, -0x300, 0x200, 10, 20, 30);
        overlay.EffectMeshes[1].Mode = 0x81;
        world.Variables[17] = 4; world.Variables[18] = 1;
        Expect(overlay.EffectMeshHandler(world, 0) && overlay.Draws.Count == 1, "the renderer draws one quad and runs on");
        var quad = (EffectMeshQuad)overlay.Draws[0];
        Expect(quad is { OffsetX: 16, OffsetY: -4, OrderingEntry: 513, TexturePage: 0xB5, Clut: 403 << 6, SemiTransparent: true, RawTexture: false }
               && quad.A == new EffectMeshCorner(-5, 6, 9, 0x20, 0x30) && quad.D == new EffectMeshCorner(14, 15, 18, 0x40, 0)
               && quad.Rotation[4] == 4096 && quad.Colour == new ScreenColor(10, 20, 30),
            "a quad carries its corners raised by z/256, its texture attributes and the effect transform");
        overlay.Draws.Clear();
        overlay.EffectRecordState[1] = 1 | 4;
        var wave = overlay.EffectMeshes[1];
        wave.WaveColumns = 2; wave.WaveRows = 2; wave.WaveAmplitude = 1; wave.WavePhase = 1024 - 32;
        overlay.EffectMeshHandler(world, 0);
        Expect(overlay.Draws.Single() is EffectMeshQuad { OrderingEntry: 512, A.Y: 7, C.Y: 13 },
            "a wave in y lifts each row by the sine of its phase and draws in entry 512");
    }
}
