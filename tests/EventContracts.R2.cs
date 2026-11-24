// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Linq;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Tests;

/// <summary>Synthetic checks of the partition-R2 native behaviours and task handlers, with test values written here, no disc bytes.</summary>
public partial class EventContracts
{
    /// <summary>A world whose actor table is entry 0 followed by <paramref name="actors"/>.</summary>
    private static FieldWorld R2World(params FieldActor[] actors)
    {
        var world = new FieldWorld();
        world.Actors.Add(new FieldActor());
        world.Actors.AddRange(actors);
        return world;
    }

    /// <summary>A synthetic slot <paramref name="index"/> whose valid image reaches 0x15000 bytes, with <paramref name="data"/> at <paramref name="address"/>.</summary>
    private static EventSlot R2Slot(int index, uint address, params short[] data)
    {
        var image = new byte[EventSlot.Size];
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x08), EventSlot.Base + EventSlot.ScriptStart);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x0C), (uint)(0x15000 - EventSlot.ScriptStart));
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x40), EventSlot.Base + 0x60);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x4C), EventSlot.Base + 0x62);
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x60), EventSlot.AddressOf(0x100));
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x62), EventSlot.AddressOf(0x100));
        for (int i = 0; i < data.Length; i++) BinaryPrimitives.WriteInt16LittleEndian(image.AsSpan((int)(address - EventSlot.Base) + 2 * i), data[i]);
        return new EventSlot(index, image);
    }

    private void R2Checks()
    {
        // Falling particles: the arguments are stored whatever happens; a negative id stops; a start clears the particles.
        var overlay = new FieldOverlay();
        overlay.Particles[5, 3] = 1;
        overlay.StartParticles(2, -32, 1);
        Expect(overlay.Tasks[0] == 2 && overlay.Particles[5, 3] == 0 && overlay is { ParticleGround: -32, ParticleLanding: 1 }, "the particle launcher starts and clears");
        overlay.Particles[5, 3] = 1;
        overlay.StartParticles(2, 0, 0);
        Expect(overlay.Tasks[1] == 0 && overlay.Particles[5, 3] == 1 && overlay.ParticleGround == 0, "a running particle task is not started twice");
        overlay.StartParticles(-2, 7, 1);
        Expect(overlay.Tasks[0] == 0 && overlay.ParticleGround == 7, "a negative id stops the task");

        // The camera glide: mode 1 moves the focus target by (actor - focus) / frames for its frames, then var[0] = 0.
        var world = R2World(new FieldActor { Id = 48 });
        world.Actor(48).Position.Set(700, 0, -70);
        world.Camera.FocusTarget.Set(0, 0, 0);
        world.Variables[0] = 5;
        world.Overlay.ToggleGlide(world, 12, 48, 7, 1);
        Expect(world.Overlay is { GlideStepX: 100, GlideStepZ: -10, GlideMode: 1 } && world.Overlay.RecordWords[0, 7] == 48, "the glide's step is the distance over the frames");
        int frames = 0;
        while (world.Overlay.GlideHandler(world, 0)) frames++;
        Expect(frames == 7 && world.Camera.FocusTarget is { X: 700, Z: -70 } && world.Variables[0] == 0 && world.Overlay.Tasks[0] == 0,
            $"a glide of 7 frames reaches the actor and ends with var[0] = 0 (frames {frames})");
        world.Overlay.ToggleGlide(world, 12, 48, 2, 0);
        world.Overlay.GlideHandler(world, 0);
        Expect(world.Camera.FocusTarget.X == 700, "mode 0 follows the actor");
        world.Overlay.ToggleGlide(world, 12, 48, 2, 0);
        Expect(world.Overlay.Tasks[0] == 0, "a second call stops the glide");

        // The ramp: frames 0 divides by zero as the hardware does.
        overlay = new FieldOverlay();
        overlay.ToggleRamp(14, 0, 0, -1);
        Expect(overlay is { RampStep: -1, RampLevel: 0x1FE00, RampHold: 0 }, "a ramp of 0 frames has the hardware quotient -1");
        overlay.ToggleRamp(14, 0, 0, -1);
        overlay.ToggleRamp(14, 1, 60, 40);
        Expect(overlay is { RampStep: 0x1FE00 / 60, RampLevel: 0, RampHold: 40 } && overlay.RecordWords[0, 2] == 20 && overlay.RecordWords[0, 4] == 1,
            "a held ramp starts frames - hold into its count");

        // The spark fountain: three sparks and a ring at each of the four sources on the first frame.
        world = R2World();
        world.Overlay.StartSparks(13);
        var slot = R2Slot(4, 0x801590C8, 100, 200, -100, 200, 100, -200, -100, -200);
        world.Overlay.RunSparks(world, slot);
        var dots = world.Overlay.Draws.OfType<TaskFieldDot>().ToArray();
        var lines = world.Overlay.Draws.OfType<TaskWorldLine>().ToArray();
        Expect(world.Overlay.Tasks[0] == 13 && dots.Length == 3 && lines.Length == 32, $"the fountain spawns three sparks and four rings ({dots.Length} dots, {lines.Length} lines)");
        Expect(world.Overlay.Sparks[0] is { Level: 81, Fade: 255 } && dots[0].Colour == new ScreenColor(48, 48, 80),
            "a spark is drawn at level 80 and its level then gains 1 (the fade byte of a division by zero)");
        Expect(lines[0] is { From.Point: { X: 102, Y: -32, Z: 200 }, To.Point.Y: -32 } && world.Overlay.SparkRingSources[0].Rings[0] is { Radius: 640, Level: 47 },
            "a ring grows to 640 and its first corner lies radius / 256 from its source");
        try { world.Overlay.RunSparks(world, R2Slot(5, 0x801590C8)); Expect(false, "a slot without a source table faults"); }
        catch (InvalidOperationException) { Expect(true, "a slot without a source table faults"); }

        // Slot 4's fountain story routine.
        world = R2World(new FieldActor { Id = 71, Word1E = 3 }, new FieldActor { Id = 72, Word1E = 3 }, new FieldActor { Id = 89, Word1E = 3 });
        world.ScenarioProgress[world.Scenario].Second = 210;
        world.Flags[309] = 1;
        world.Slot4Fountain([71, 72, 89]);
        Expect(world.Overlay.Tasks[0] == 13 && world.Actors.Skip(1).All(actor => actor.Word1E == 0), "mark 210 starts the fountain and clears the three actors");

        // Slot 58 spinners: the step's sign by the sides of the leader.
        world = R2World(new FieldActor { Id = 75 });
        world.Actor(75).Position.Set(0, 0, 0);
        world.Leader.Position.Set(512, 0, 512);
        world.Overlay.StartSpinner(world, 3, 75, -1, 0);
        world.Overlay.StartSpinner(world, 3, 75, -1, 1);
        Expect(world.Overlay.Spinners[0].Step == -1 && world.Overlay.Spinners[1].Step == 1 && world.Overlay.Tasks[1] == 0, "the spinner's step follows the leader's side");

        // Slot 31 entries, slot 26 release, slot 59 test.
        overlay = new FieldOverlay();
        overlay.ToggleSlot31(new FieldWorld(), 14, 0);
        Expect(overlay.Slot31Bars[3] is { Word0: 255, Word2: 768, Word4: 17, WordA: 7 }, "slot 31's mode 0 fills its entries");
        overlay.Slot26Groups[1].Value = 9; overlay.Slot26Groups[1].Marks[2] = 1;
        Expect(overlay.ReleaseSlot26Group(9) == 0 && overlay.Slot26Groups[1] is { Value: -1 } && overlay.Slot26Groups[1].Marks[2] == 0, "a slot 26 group is released");
        world = new FieldWorld { FieldBlock78Word00 = 1, FieldBlock78Word02 = 14 };
        Expect(world.FieldBlock78Is14() == 1, "slot 59's test");

        // Slot 49's party reset: the first scenario still led is returned; none resets the parties.
        world = new FieldWorld();
        world.PartyMembers[12] = 4;
        Expect(world.ResetSlot49Party(0) == 2 && world.PartyLeaders[0] == -1, "the party reset returns the first scenario still led");
        world.PartyMembers[12] = -1;
        world.Flags[1089] = 1;
        Expect(world.ResetSlot49Party(2) == -1 && world.PartyMembers[0] == 0 && world.PartyLeaders[0] == 0 && world.ScenarioProgress[0].Second == 833 && world.Flags[1089] == 0,
            "with no scenario led the parties reset to character 0");

        // Slot 28's box test and the leader words.
        world = R2World(new FieldActor { Id = 50, BoxSizeX = 20, BoxSizeZ = 8 });
        world.Actor(50).Position.Set(100 << 8, 0, 100 << 8);
        world.Leader.Position.Set(109 << 8, 0, 103 << 8);
        Expect(world.LeaderInBox(50) == 1, "a leader within half the box is inside");
        world.Leader.Position.Set(110 << 8, 0, 103 << 8);
        Expect(world.LeaderInBox(50) == 0, "the box's half-width is exclusive");
        world.LeaderWord16 = 5;
        world.MarkWithLeaderWords(115, 1251, 1, 2, 3, -1);
        Expect(world.LeaderWords28[3] == 5 && world.GameWords81C[2] == 3 && world.ScenarioProgress[world.Scenario] is { First: 115, Second: 1251 }, "the leader words and the mark");

        // The data channels, slot 17's negative id, slot 86's toggle.
        overlay = new FieldOverlay();
        overlay.SetDataChannel(13, 1, 0x6946);
        Expect(overlay.Tasks[0] == 13 && overlay.DataChannels[1] is { Live: 1, Word0: 0x6946, Word8: 0x6946 }, "a data channel takes its address");
        overlay.SetDataChannel(13, 1, 0);
        Expect(overlay.DataChannels[1].Live == 0 && overlay.Tasks[1] == 0, "address 0 frees the channel");
        world = R2World(new FieldActor { Id = 104, MotionWord20 = 3 });
        world.Actor(104).Position.Set(0, -700, 0);
        world.Overlay.StartSlot17Actor(world, 6, 104);
        Expect(world.Overlay.Slot17Height == -2 && world.Actor(104).MotionWord20 == 0, "slot 17's launcher stores the height toward zero");
        world.Overlay.StartSlot17Actor(world, 6, 104);
        Expect(world.Overlay.Tasks[0] == -6, "a second call negates the running id");
        world = new FieldWorld { FieldMode = 0x841 };
        world.ToggleSlot86(11);
        Expect(world.Slot86Word4 == 2 && world.Overlay.Tasks[0] == 11, "slot 86's toggle starts");
        world.ToggleSlot86(11);
        Expect(world.FieldMode == 0x41 && world.Slot86Word4 == 0 && world.Overlay.Tasks[0] == 0, "slot 86's toggle stops and clears bit 0x800");

        // Slot 97's object ramp, mode 1: 193 frames of 2048, then the task ends.
        overlay = new FieldOverlay();
        overlay.ToggleSlot97Mode(9, 1);
        frames = 0;
        while (overlay.Slot97ObjectRampHandler(new FieldWorld(), 0)) frames++;
        Expect(frames == 193 && overlay.EffectMeshes[0].Z == 193 * 2048 && overlay.Tasks[0] == 0, $"slot 97's mode 1 runs 193 frames ({frames})");
        overlay.ToggleSlot97Mode(9, 0);
        overlay.EffectRecordState[2] = 1;
        for (int i = 0; i < 122 + 64 + 1; i++) overlay.Slot97ObjectRampHandler(new FieldWorld(), 0);
        Expect(overlay.RecordWords[0, 2] == 1 && overlay.EffectMeshes[2].Red == 256 - 128 && overlay.EffectRecordState[1] == 1 && overlay.EffectRecordState[2] == 0,
            "mode 0's first phase darkens object 2 and swaps it for object 1");

        // Toggles: slot 38 writes its words when it stops too; slot 105 negates a running id; slot 81's stop.
        overlay = new FieldOverlay();
        overlay.ToggleSlot38Words(21, 47, 0, 1, -1);
        overlay.ToggleSlot38Words(21, 5, 6, 7, 8);
        Expect(overlay.Tasks[0] == 0 && overlay.Slot38Word0 == 5 && overlay.Slot38Word14 == 8, "slot 38's words are stored when the toggle stops");
        overlay.StartSlot105(4); overlay.StartSlot105(4);
        Expect(overlay.Tasks[0] == -4, "slot 105's launcher negates a running id");
        world = new FieldWorld();
        world.Overlay.Slot81Counter = 3; world.Flags[1242] = 1;
        world.Overlay.StopSlot81(world, 4);
        Expect(world.Overlay.Slot81Counter == 3 && world.Flags[1242] == 1, "slot 81's stop does nothing when the task is not running");
        world.Overlay.StartTask(4);
        world.Overlay.StopSlot81(world, 4);
        Expect(world.Overlay.Tasks[0] == 0 && world.Overlay.Slot81Counter == 0 && world.Flags[1242] == 0, "slot 81's stop clears its counter and flag 1242");
        // The six-entry colour fade: actor 0 is the field colour, the task ends with no var[0] write.
        world = R2World(new FieldActor { Id = 9 });
        world.Overlay.Tasks[0] = 15;
        world.Overlay.ScriptColourFades[0].Actor = 0; world.Overlay.ScriptColourFades[0].Step = 4096;
        world.Overlay.ScriptColourFades[0].From = new ScreenColor(0, 0, 0); world.Overlay.ScriptColourFades[0].To = new ScreenColor(200, 100, 50);
        world.Variables[0] = 7;
        Expect(world.Overlay.ModelColourFadeSixHandler(world, 0) && world.FieldRed == 0, "the fade's first frame shows its start colour");
        Expect(!world.Overlay.ModelColourFadeSixHandler(world, 0) && world.FieldRed == 200 && world.FieldBlue == 50 && world.Overlay.ScriptColourFades[0].Actor == -1,
            "the fade reaches its end colour on the field colour and frees itself");
        Expect(world.Overlay.Tasks[0] == 0 && world.Variables[0] == 7, "with no fade left the task ends, var[0] untouched");

        // The flash: 25 frames, 128 rising to 255, then the entry is freed and var[0] = 0.
        world = R2World(new FieldActor { Id = 9 });
        world.Overlay.AddToValueList(3, 9);
        world.Variables[0] = 7;
        world.Overlay.FlashHandler(world, 0);
        Expect(world.Actor(9).ModelRed == 128 && world.Actor(9).MotionWord20 == 4096, "the flash starts at 128 and 4096");
        frames = 1;
        while (world.Overlay.FlashHandler(world, 0)) frames++;
        Expect(frames == 24 && world.Actor(9) is { MotionWord20: 0, MotionWord22: 12288 } && world.Variables[0] == 0, $"the flash runs 24 frames and ends on the 25th ({frames})");

        world.Leader.Position.Set(239 << 8, 0, 471 << 8);
        Expect(world.LeaderInSlot33Area() == 1, "slot 33's area includes x 239, z 471");
        world.Leader.Position.Set(239 << 8, 0, 472 << 8);
        Expect(world.LeaderInSlot33Area() == 0, "slot 33's area ends at z 471");
    }
}
