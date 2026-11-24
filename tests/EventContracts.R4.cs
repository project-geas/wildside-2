// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Linq;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Tests;

/// <summary>Synthetic checks of the partition R4 natives, task handlers and the room-model decoder, with test values written here, no disc bytes.</summary>
public partial class EventContracts
{
    private static FieldWorld R4World()
    {
        var world = new FieldWorld();
        world.Actors.Add(new FieldActor { Id = 0 });
        var actor = new FieldActor { Id = 7, BoxOffsetX = 1, BoxOffsetY = -2, BoxOffsetZ = 3 };
        actor.Position.Set(10 * 256, -3 * 256, 700);
        world.Actors.Add(actor);
        return world;
    }

    /// <summary>A model section of two models: the first with vertex y values -40, 10, -72, 0; the second with none.</summary>
    private static byte[] R4ModelSection()
    {
        var section = new byte[8 + 2 * 24 + 4 * 8];
        BinaryPrimitives.WriteInt32LittleEndian(section, 8);
        BinaryPrimitives.WriteInt32LittleEndian(section.AsSpan(4), 32);
        // Model 0 at 8: one object, vertices 48 bytes after its header (8 + 4 + 48 = 60 is past model 1), 4 of them.
        BinaryPrimitives.WriteInt32LittleEndian(section.AsSpan(8), 1);
        BinaryPrimitives.WriteInt32LittleEndian(section.AsSpan(12), 44);
        BinaryPrimitives.WriteInt32LittleEndian(section.AsSpan(16), 4);
        BinaryPrimitives.WriteInt32LittleEndian(section.AsSpan(32), 1);
        BinaryPrimitives.WriteInt32LittleEndian(section.AsSpan(36), 0);
        BinaryPrimitives.WriteInt32LittleEndian(section.AsSpan(40), 0);
        short[] ys = [-40, 10, -72, 0];
        for (int i = 0; i < 4; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(section.AsSpan(56 + 8 * i), (short)(i * 3));
            BinaryPrimitives.WriteInt16LittleEndian(section.AsSpan(58 + 8 * i), ys[i]);
        }
        return section;
    }

    private void R4Checks()
    {
        // The room-model decoder: the table, a model's vertices and the room's section table.
        var models = new RoomModels(R4ModelSection());
        var vertices = models.Vertices(0);
        Expect(models.Count == 2 && vertices.Length == 4 && vertices[2] == new RoomModelVertex(6, -72, 0, 0) && models.Vertices(1).Length == 0,
            "the room models decode their table and vertices");
        var room = new byte[4 * 24 + R4ModelSection().Length];
        for (int section = 0; section < 24; section++)
            BinaryPrimitives.WriteUInt32LittleEndian(room.AsSpan(4 * section), RoomModels.RoomBase + (uint)(section <= 17 ? 96 : 96 + R4ModelSection().Length));
        R4ModelSection().CopyTo(room, 96);
        Expect(RoomModels.FromRoom(room).Vertices(0)[3].Y == 0, "a room's models are section 17 of its table");

        // C0073: needs the room's models; takes the vertical extent and the actor's boxed origin.
        var world = R4World(); var overlay = world.Overlay;
        bool faulted = false;
        try { overlay.StartModelEffect(world, 16, 7, 0, 1, 2, 3); } catch (InvalidOperationException) { faulted = true; }
        Expect(faulted, "the model effect faults without the room's models");
        world.RoomModels = models;
        overlay.StartModelEffect(world, 16, 7, 0, 1, 2, 3);
        Expect(overlay.Tasks[0] == 16 && overlay.Slot65Model is { Actor: 7, Top: -104, Bottom: 10, Height: 82, PointZ: 3, OriginX: 11 * 256, OriginY: -5 * 256 }
            && overlay.Slot65Model.Grains.All(grain => grain.A is >= 16 and < 96 && grain.B is >= 12 and < 44 && grain.C == 0),
            "the model effect takes the extent, the origin and its grains");
        overlay.StartModelEffect(world, 16, 7, 0, 1, 2, 3);
        Expect(overlay.Tasks[1] == 16, "and starts again without looking for a running record");

        // C0396: the order reset clears only byte 7 of the order.
        world = R4World(); world.RecordOrder(3); world.Order[7] = 9;
        world.ResetOrder();
        Expect(world.OrderMask == 0 && world.OrderCount == 0 && world.Order[7] == 0 && world.Order[0] == 3, "the order reset keeps bytes 0..6");

        // The slot 35 light: toggled, its points copied even with no record free.
        world = R4World(); overlay = world.Overlay;
        overlay.StartSlot35Light(11, [176, -48, 48, 0, 176, -48, 112, 0]);
        Expect(overlay.Tasks[0] == 11 && overlay.Slot35LightPoints[6] == 112 && overlay.Slot35LightWord14 == -1, "the light starts with its points");
        overlay.StartSlot35Light(11, [1, 1, 1, 1, 1, 1, 1, 1]);
        Expect(overlay.Tasks[0] == 0 && overlay.Slot35LightPoints[0] == 176, "a second call stops it and keeps the points");

        // C0177: one start, the particles at the actor in 1/64 units.
        world = R4World(); overlay = world.Overlay;
        overlay.StartSlot28Burst(world, 5, 7);
        overlay.StartSlot28Burst(world, 5, 7);
        Expect(overlay.Tasks[0] == 5 && overlay.Tasks[1] == 0 && overlay.Slot28BurstStarted == 1
            && overlay.Slot28Burst.All(p => p is { X: 10 << 6, Y: -3 << 6, Z: 2 << 6, Red: 128, Radius: 0, RadiusStep: >= 128 and < 384, Climb: <= -64 and > -192 })
            && overlay.Slot28BurstShake.SequenceEqual(new short[] { -2, 2, -2, 2 }), "the slot 28 burst starts once and places its particles");

        // The slot 52 turn: eight steps of 64, then the task ends and var[0] is cleared.
        world = R4World(); overlay = world.Overlay; world.Variables[0] = 4;
        overlay.StartSlot52Turn(2, 7, 1);
        int frames = 0;
        while (overlay.Slot52TurnHandler(world, 0)) frames++;
        Expect(frames == 8 && world.Actor(7).RotationX == 512 && overlay.Tasks[0] == 0 && world.Variables[0] == 0, "the slot 52 turn runs eight frames");

        // C0571 and C0556.
        world = R4World(); overlay = world.Overlay;
        overlay.Slot19Entries12[5] = 3;
        overlay.StartSlot19Entries(15);
        Expect(overlay.Tasks[0] == 15 && overlay.Slot19Entries12[5] == 0, "the slot 19 task frees its entries");
        overlay.StartSlot24Task(18);
        Expect(overlay.Tasks[1] == 18 && overlay.RecordWords[1, 1] == 1, "the slot 24 task marks its record");

        // Slot 28's emitter: one start, entries from the pool while it has room; the box contact test.
        world = R4World(); overlay = world.Overlay;
        var pattern = new FieldOverlay.EmitterPattern(20, Enumerable.Range(0, 60).Select(i => (sbyte)(i % 3 - 1)).ToArray());
        overlay.StartSlot28Emitter(world, 4, 7, 0, pattern);
        overlay.StartSlot28Emitter(world, 4, 7, 0, pattern);
        overlay.StartSlot28Emitter(world, 4, 7, 0, pattern);
        Expect(overlay.Tasks[0] == 4 && overlay.Tasks[1] == 0 && overlay.Slot28PoolUsed == 40 && overlay.EntryBytes12.SequenceEqual(new byte[] { 1, 1, 0 })
            && overlay.Slot28Particles[20] is { X: 9, Y: -3, Z: 3, Word8: 20, Byte16: 128 } && overlay.Slot28Emitters[1].First == 20,
            "the emitter hands out pool particles until the pool of 50 has no room");
        var near = new FieldActor { BoxSizeX = 16, BoxSizeZ = 16 }; near.Position.Set(12 * 256, 0, 0);
        var far = new FieldActor { BoxSizeX = 16, BoxSizeZ = 16 }; far.Position.Set(0, 0, 20 * 256 + 255);
        Expect(near.Touches(new FieldActor(), 8) && !far.Touches(new FieldActor(), 8), "boxes meet within half their sizes plus the margin");

        // Small routines: the hit request from the field level, the leader shift, point A, saved boxes, resets.
        world = R4World(); world.FieldState00 = 0xFF; world.FieldState01 = 0xFF;
        world.RequestFieldHit();
        Expect(world is { HitRequest: 1, HitByte1: 0, HitAmount: 10 }, "a negative field level asks for a hit of level 0");
        world.FieldState00 = 12; world.FieldState01 = 0; world.RequestFieldHit();
        Expect(world.HitByte1 == 0, "and a pending request is kept");
        world.Leader.Position.X = 210 * 256; world.ShiftLeaderX(); world.ShiftLeaderX();
        Expect(world.Leader.Position.X == 202 * 256, "the leader moves 8 units once it is past x 208");
        world.RenderAnchorX[0] = 50; world.RenderAnchorZ[0] = 300;
        Expect(world.PlaceRenderPointA(0, -300, 700, 0, -200) == -1 && world is { RenderPointAZ: 700, Render15136: 2 }
            && world.PlaceRenderPointA(-1, 7, 0, 0, -200) == 100 && world is { RenderPointAX: 50, RenderPointAY: 7, RenderPointAZ: 100 }, "point A is given or follows anchor 0");
        overlay = world.Overlay;
        var boxed = world.Actors[1]; boxed.Id = 42; boxed.BoxSizeX = 5; boxed.BoxSizeZ = 6;
        overlay.SaveSlot33Box(world);
        Expect(boxed.BoxSizeX == 0 && overlay.Slot33SavedBoxZ == 6, "slot 33 saves actor 42's box and clears it");
        overlay.RestoreSlot33Box(world);
        Expect(boxed is { BoxSizeX: 5, BoxSizeZ: 6 }, "and restores it");
        overlay.ResetSlot46();
        Expect(overlay.Slot46Marks[8] == -1 && overlay.Slot46Marks[9] == 0, "slot 46's reset marks nine entries");
        overlay.StartSlot69Task(8);
        Expect(overlay.Tasks[0] == 8 && overlay.RecordWords[0, 7] == 444, "slot 69's task is seeded");
        overlay.StartSlot97Task(10);
        Expect(overlay.Tasks[1] == 10 && overlay.Slot97Word2090 == 480, "slot 97's task sets its halfword");
        world.DisplayX = 3; overlay.ToggleSlot31Shake(world, 16); overlay.ToggleSlot31Shake(world, 16);
        Expect(overlay.Tasks[2] == 0 && world.DisplayX == 0, "stopping slot 31's shake recentres the display");

        // Slot 57's start, slot 30's glide and the field state +0x54 block.
        overlay = new FieldOverlay();
        overlay.StartSlot57(); overlay.Slot57Entries[0].Word1C = 1; overlay.StartSlot57();
        Expect(overlay.Slot57State == 2 && overlay.Slot57Entries[0].Word1C == 1 && overlay.Slot57Entries[2].Word1E == 1024 && overlay.Slot57Word8C == 160,
            "slot 57 initialises its entries only the first time");
        overlay.SetSlot30Glide(76, 10, -2, 100, 40, 1000);
        Expect(overlay is { Slot30GlideX: 2560, Slot30GlideZ: 25600, Slot30GlideCurrentZ: 25600, Slot30GlideSpeed: 1000, Slot30GlideFrames: 20 },
            "the glide's frame count is the z distance over the speed's whole part");
        overlay.SetSlot30Glide(76, 0, 0, 0, 0, 3);
        Expect(overlay.Slot30GlideSpeed == 256, "a glide speed below 257 becomes 256");
        world = R4World(); world.Leader.Position.Y = -40 * 256 - 3;
        world.LatchFieldState54(8); world.FieldState56 = 1; world.LatchFieldState54(8);
        Expect(world is { FieldState54: 1, FieldState56: 1, FieldState58: -3072, FieldState5A: -40 }, "the +0x54 block is filled once");

        // The particle field launchers: slot 39's copy negates a running id, slot 61's stops it.
        overlay = new FieldOverlay();
        overlay.Slot39Field.Entries[47] = 5;
        overlay.StartParticleField(overlay.Slot39Field, true, 9, 86, 1, 2, 3);
        Expect(overlay.Tasks[0] == 9 && overlay.Slot39Field is { Word: 86, C: 3 } && overlay.Slot39Field.Entries[47] == 0, "a particle field starts with its parameters");
        overlay.StartParticleField(overlay.Slot39Field, true, 9, 86, 1, 2, 3);
        overlay.StartParticleField(overlay.Slot61Field, false, 23, 20, 0, 0, 0);
        overlay.StartParticleField(overlay.Slot61Field, false, 23, 20, 0, 0, 0);
        Expect(overlay.Tasks[0] == -9 && overlay.Tasks[1] == 0, "a running field is negated in slot 39 and stopped in slot 61");
        overlay.StartSlot45Task(17, [1, 2, 3, 4, 5, 6, 7, 8]);
        Expect(overlay.Tasks[1] == 17 && overlay.RecordWords[1, 2] == 32 && overlay.Slot45Data[7] == 8 && overlay.Slot45Words[0] == 12544, "slot 45's task copies its data");

        // The colour_fade handler: two frames of steps, the target on the third, then the task ends.
        world = R4World(); overlay = world.Overlay;
        world.Actor(7).ModelRed = 0;
        overlay.StartScaledColourFade(world, 6, 7, 128, 64, 0, 2);
        var frames2 = new System.Collections.Generic.List<byte>();
        while (overlay.ScaledColourFadeHandler(world, 0)) frames2.Add(world.Actor(7).ModelRed);
        Expect(frames2.SequenceEqual(new byte[] { 0, 64 }) && world.Actor(7) is { ModelRed: 128, ModelGreen: 64 } && overlay.ScaledFadeStarted == 0,
            "the scaled colour fade steps from the start, lands on the target and ends");

        // The waver: one copy of the shown picture, then every frame a shifted picture with a growing strength.
        world = R4World(); overlay = world.Overlay; world.HandlerPhase = 1;
        overlay.StartSlot124Task(world, 17, 320, 256);
        overlay.WaverHandler(world, 0); overlay.WaverHandler(world, 0);
        var copies = overlay.Draws.OfType<PictureCopy>().ToList();
        var pictures = overlay.Draws.OfType<ShiftedPicture>().ToList();
        Expect(copies.Count == 1 && copies[0] == new PictureCopy(224, 320, 256) && pictures.Count == 2 && overlay.Slot124Word2 == 192
            && pictures[0].Offsets.All(offset => offset == 0) && pictures[1].Offsets.All(offset => offset == 0),
            "the waver copies the picture once and shifts nothing while its width is 1");
    }
}
