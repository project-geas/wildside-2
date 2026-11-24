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
        var dots = world.Overlay.Draws.OfType<FieldDot>().ToArray();
        var lines = world.Overlay.Draws.OfType<FieldLine>().ToArray();
        Expect(world.Overlay.Tasks[0] == 13 && dots.Length == 3 && lines.Length == 32, $"the fountain spawns three sparks and four rings ({dots.Length} dots, {lines.Length} lines)");
        Expect(world.Overlay.Sparks[0] is { Level: 81, Fade: 255 } && dots[0].Colour == new ScreenColor(48, 48, 80),
            "a spark is drawn at level 80 and its level then gains 1 (the fade byte of a division by zero)");
        Expect(lines[0] is { X0: 102, Y0: -32, Z0: 200, Y1: -32 } && world.Overlay.SparkRingSources[0].Rings[0] is { Radius: 640, Level: 47 },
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
        Expect(overlay.Slot31Entries[3] is { Word0: 255, Word2: 768, Word4: 17, WordA: 7 }, "slot 31's mode 0 fills its entries");
        overlay.Slot26Groups[1].Value = 9; overlay.Slot26Groups[1].Marks[2] = 1;
        Expect(overlay.ReleaseSlot26Group(9) == 0 && overlay.Slot26Groups[1] is { Value: -1 } && overlay.Slot26Groups[1].Marks[2] == 0, "a slot 26 group is released");
        world = new FieldWorld { FieldBlock78Word00 = 1, FieldBlock78Word02 = 14 };
        Expect(world.FieldBlock78Is14() == 1, "slot 59's test");
    }
}
