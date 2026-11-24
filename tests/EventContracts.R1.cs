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

        // Ambient sounds: two choices at the data; a request every third frame; the task ends with the last entry.
        world = TailWorld(0); overlay = world.Overlay;
        var sounds = DataSlot(0x0B02, 0x000B);   // count 2, choices 11 and 11
        overlay.RunningSlot = sounds;
        overlay.AddAmbientSound(sounds, 17, 0x6000, 2, 5);
        Expect(overlay.Tasks[0] == 17 && overlay.AmbientSoundCount == 1 && overlay.AmbientSounds[0] is { Choices: 2, Interval: 2, FramesLeft: 5 },
            "ambient_sound starts the task and fills the first entry");
        frames = 0;
        while (overlay.AmbientSoundHandler(world, 0)) frames++;
        Expect(frames == 5 && world.ServiceByte7C == 11 && overlay.AmbientSoundCount == 0, "the entry requests its sounds for its frames, then the task ends");

        // actor_lift: a relative rise over four frames.
        world = TailWorld(0, 42); overlay = world.Overlay;
        world.Actor(42).Position.Y = 1000;
        overlay.StartLift(world, 16, 42, -64, 4, 0);
        frames = 0;
        while (overlay.LiftHandler(world, 0)) frames++;
        Expect(frames == 5 && world.Actor(42).Position.Y == 1000 - 64 * 256 && overlay.Tasks[0] == 16, "the lift blends y to the end over frames + 1 steps");

        // Slot 85 lightning: the launcher's channels and a flash.
        world = TailWorld(0); overlay = world.Overlay;
        world.Level9C = 7;
        overlay.ToggleLightning(world, 7);
        Expect(world.Level9C == 128 && overlay.RecordWords[0, 2] is >= 128 and < 384 && overlay.LightningFlashes is >= 2 and <= 4, "the lightning starts with a wait and a burst");
        overlay.RecordWords[0, 2] = 0;
        overlay.LightningHandler(world, 0);
        Expect(world.ServiceByte7C1 == 46 && world.Level9C == 255 && overlay.RecordWords[0, 6] == 64, "after the wait the thunder sounds and the first flash lights");
        overlay.ToggleLightning(world, 7);
        Expect(overlay.Tasks[0] == 0 && world.Block9C0E == 128, "stopping the lightning puts the channels back");

        // Slot 117 motion blend and slot 61 marks.
        world = TailWorld(0, 5, 7, 8); overlay = world.Overlay;
        overlay.ToggleMotionBlend(world, 14, 5, 2);
        Expect(world.Actor(5).MotionWord20 == 8192, "a non-zero mode starts the blend at 8192");
        overlay.MotionBlendHandler(world, 0);
        Expect(world.Actor(5).MotionWord20 == 7680 && world.Actor(7).MotionWord20 == -512 && world.Actor(8).MotionWord22 == 8192, "mode 2 lowers the actor and actors 7 and 8");
        world.Actor(5).Position.Set(-300, 600, 256);
        overlay.MarkSlot61(world, 24, 5, 3);
        Expect(overlay.Slot61Marks[0] is { Actor: 5, Value: 3, X: -1, Y: 2, Z: 1 }, "a mark keeps the actor's position in whole units, toward zero");

        // Slot 5's inverted flags, the scenario party and slot 14's room setup.
        var body = new FieldActor { Flags = 0xFFFF_FFFF, Flags50 = 0x00F0 };
        body.ChangeFlagsInverted(1, 1, 2, 0x10);
        Expect(body.Flags == ~0x0001_0002u && body.Flags50 == 0x00E8, "a non-zero second argument clears high | low << 16 and the word, after setting bit 8");
        body.ChangeFlagsInverted(0, 64, 0, 0);
        Expect((body.Flags & 64) != 0, "a zero second argument sets the flags");
        world = TailWorld(0, 45, 46, 53, 54); overlay = world.Overlay;
        world.Scenario = 1;
        world.SetScenarioParty([0, 1, 2, -1, -1, -1]);
        Expect(world.PartyMembers[6] == 0 && world.PartyMembers[8] == 2 && world.PartyMembers[9] == -1 && world.PartyMembers[0] == -1, "set_party fills the current scenario's list");
        world.ScenarioProgress[1].Second = 532; world.Flags[244] = 1; world.Actor(53).BoxSizeX = 4;
        world.Slot14RoomSetup();
        Expect(world.Actor(53).BoxSizeX == 0 && world.Actor(45).Position.Z == -2048 && world.Actor(46).Position.Z == -2048, "room 532 clears boxes and moves actors 45 and 46");

        // Effect move and ramp.
        world = TailWorld(0); overlay = world.Overlay;
        overlay.RunningSlot = DataSlot(0, 0, 0, 0, 0, 0, 0, 0);
        overlay.LoadEffectMesh(0, 1, 0, data, data, data, 0x100, 0, 0, 100, 0, 0);
        overlay.MoveEffectMesh(0, 4, 0, 0, 2, 0);
        overlay.RampEffectMesh(0, 0, 0, 0, 4);
        Expect(overlay.EffectRecordState[0] == 0x19 && overlay.EffectMeshes[0] is { ToX: 0x500, RampRed: -1600, RampFrames: 4 }, "the move and the ramp set their fields and flags");
        for (int frame = 0; frame < 4; frame++) overlay.EffectMeshHandler(world, 0);
        Expect(overlay.EffectMeshes[0] is { MoveCounter: 0, X: 0x500, Red: 25 } && (overlay.EffectRecordState[0] & 0x10) == 0,
            "past its frames the move lands on its end; the ramp darkens by 25 a frame");

        // Slot 26's entries, slot 38's grow toggle and slot 28's start.
        world = TailWorld(0, 91, 47); overlay = world.Overlay;
        world.Actor(91).Position.Y = 777;
        overlay.AddSlot26(world, 23, 91, 3, 48);
        Expect(overlay.Tasks[0] == 23 && overlay.Slot26Task == 23 && overlay.Slot26Entries[0] is { Actor: 91, Word2: 48, Word4: 768, Y: 777 } && overlay.Slot26Entries[1].Actor == -1,
            "slot 26's routine starts its task and fills the first entry");
        overlay.AddSlot26(world, -2, 48, 8, 64);
        Expect(overlay.Tasks[0] == 0 && overlay.Slot26Task == 23, "task -2 stops the stored task and keeps the id");
        world.Variables[63] = 5;
        overlay.ToggleSlot38Grow(world, 17, 47, 0);
        Expect(overlay.Tasks[0] == 17 && world.Actor(47).ScaleY == 2048 && overlay.RecordWords[0, 2] == 22 && world.Variables[63] == 0, "mode 0 halves the model and seeds the record");
        overlay.StartSlot28(12, 50);
        Expect(overlay.Tasks[1] == 12 && overlay.RecordWords[1, 7] == 12 && overlay.Slot28Marks.All(mark => mark == -1) && overlay.Slot28Actor == 50,
            "slot 28's start takes a record with the id at +0x0E and resets the marks");

        // Slot 28's burst handler over R4's burst state: 42 frames, shaking, then the end.
        world = TailWorld(0, 41); overlay = world.Overlay;
        overlay.StartSlot28Burst(world, 5, 41);
        frames = 0;
        while (overlay.Slot28BurstHandler(world, 0)) frames++;
        Expect(frames == 41 && overlay.Slot28BurstStarted == 0 && world.DisplayX == 0 && overlay.Draws.Count == 24 * 42 && overlay.RecordWords[0, 2] == 1,
            "the burst shakes through both phases, draws 24 objects a frame and ends after 41 counted frames");
    }
}
