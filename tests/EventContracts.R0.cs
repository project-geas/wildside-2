// SPDX-License-Identifier: AGPL-3.0-only
using System.Linq;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Tests;

/// <summary>Synthetic checks of the partition-0 native behaviours and task handlers, with test values written here, no disc bytes.</summary>
public partial class EventContracts
{
    private static FieldWorld R0World()
    {
        var world = new FieldWorld();
        world.Actors.Add(new FieldActor { Id = 0 });
        var a = new FieldActor { Id = 15 };
        a.Position.Set(10 * 256, -3 * 256, 700 * 256);
        world.Actors.Add(a);
        world.Actors.Add(new FieldActor { Id = 36, Word1E = 9 });
        return world;
    }

    private void R0Checks()
    {
        // Slot 81: the record pointer the latched launcher keeps.
        var world = R0World(); var overlay = world.Overlay;
        overlay.StartLatchedClear(world, 4);
        world.Variables[9] = -33;
        overlay.SetSlot81Record(world);
        Expect(overlay.Slot81Record == 0 && overlay.RecordWords[0, 5] == -2 && overlay.RecordWords[0, 2] == 2,
            "slot 81's routine writes var[9] / 16 (toward zero) and 2 into the latched record");

        // Slot 3's toggle: globals filled, a second call stops it.
        world = R0World(); overlay = world.Overlay;
        overlay.Slot3Words[2] = 7;
        overlay.ToggleSlot3Task(18);
        Expect(overlay.Tasks[0] == 18 && overlay.Slot3Words.All(w => w == 0) && overlay.Slot3Halves.SequenceEqual(new short[] { 0, 500, 1500, 1000 }),
            "slot 3's toggle starts task 18 and sets its globals");
        overlay.ToggleSlot3Task(18);
        Expect(overlay.Tasks[0] == 0, "and stops it on the second call");

        // Render point B: an explicit point returns -1; x = -1 takes model 0's anchor.
        world = R0World();
        world.RenderAnchorX[0] = 300; world.RenderAnchorZ[0] = -2;
        Expect(world.PlaceRenderPointB(0, -300, -200, 0) == -1 && world is { RenderPointBX: 0, RenderPointBY: -300, RenderPointBZ: -200, Render15136: 2 },
            "render point B takes the arguments");
        Expect(world.PlaceRenderPointB(-1, 5, 0, 0) == 0xFFFE && world is { RenderPointBX: 300, RenderPointBY: 5, RenderPointBZ: -2 },
            "x = -1 takes the anchor and returns its z as an unsigned halfword");

        // Slot 4: the split and the record.
        world = R0World(); overlay = world.Overlay;
        overlay.ToggleSlot4Task(14, 1, 60, 10);
        Expect(overlay.Slot4Record == 0 && overlay.Slot4Word4 == 0 && overlay.Slot4Word8 == 0x1FE00 / 60 && overlay.Slot4WordC == 10
            && overlay.RecordWords[0, 2] == 50 && overlay.RecordWords[0, 3] == 60 && overlay.RecordWords[0, 4] == 1, "slot 4's toggle splits the total");

        // Slot 69: the actor flies off.
        world = R0World(); overlay = world.Overlay;
        overlay.ToggleSlot69Task(6);
        var flier = world.Actor(15);
        for (int frame = 0; frame < 22; frame++) overlay.Slot69FlyOffHandler(world, 0);
        Expect(flier.ScaleX == 4096 - 22 * 128 && flier.Position.Z == 700 * 256 - 22 * 128 && overlay.Slot69DelayZ == -1
            && flier.RotationX == 22 * 8 + 12, "slot 69's actor shrinks, moves and accelerates after its delay");

        // Slot 76: restore.
        world = R0World(); overlay = world.Overlay;
        overlay.LeaderMarkX = 1; overlay.LeaderMarkY = -2; overlay.LeaderMarkZ = 3; overlay.LeaderMarkByte = 12;
        overlay.RestoreSlot76Leader(world);
        Expect(world.Leader.Position.X == 256 && world.Leader.Position.Y == -512 && world.LeaderByte15 == 12 && world.FieldState00 == 0x0C
            && world.FieldState01 == 0x00 && world.FieldState02 == 12, "slot 76's restore writes the leader and the field state");

        // Slot 76: the shell sits on a sphere of radius 16 around the actor.
        world = R0World(); overlay = world.Overlay;
        overlay.ToggleShell(world, 8, 15, 0, -24, 0, 48, 4);
        Expect(overlay.Tasks[0] == 8 && overlay.ShellPoints.Take(48).All(p => p.X == 10 && p.Y == -27 && p.Z == 700
            && System.Math.Abs(p.SphereX - p.X) <= 16 && System.Math.Abs(p.SphereY - p.Y) <= 17 && System.Math.Abs(p.SphereZ - p.Z) <= 16), "the shell's points circle the actor");

        // Slot 53, slot 35.
        world = R0World(); world.Leader.Position.Set(140 * 256, 0, 400 * 256);
        world.LeaderInSlot53Zone();
        Expect(world.Variables[0] == 2, "slot 53's zone gives 2 for x up to 144");
        world.Leader.Position.Set(170 * 256, 0, 400 * 256); world.LeaderInSlot53Zone();
        Expect(world.Variables[0] == 0, "and 0 outside it");
        Expect(world.ClearActor36Word1E() == 0 && world.Actor(36).Word1E == 0, "slot 35's routine clears actor 36's word");

        // Slot 43's drips: one released per frame; a drip that reaches y -31 splashes as eight lines.
        world = R0World(); overlay = world.Overlay;
        overlay.AddDripEmitter(world, 14, 100, -200, 50, 0, 0);
        Expect(overlay.Tasks[0] == 14 && overlay.DripEmitters[0].Drips.Count(d => d.State == 1) == 1, "an emitter starts with one drip");
        var drip = overlay.DripEmitters[0].Drips[0];
        drip.Y = 180 * 64;
        overlay.DripHandler(world, 0);
        Expect(drip.State == 2 && overlay.Draws.OfType<TaskWorldLine>().Count() == 2, "a drip at y -20 draws its line and splashes");
        overlay.Draws.Clear();
        overlay.DripHandler(world, 0);
        Expect(overlay.Draws.OfType<TaskWorldLine>().Count(line => line.From.Point.Y == -40) == 8 && drip.Gravity == 32, "the splash draws a ring of eight lines");

        // The camera path: three keys, quadratic through them, ends at the middle key's time.
        world = R0World(); overlay = world.Overlay;
        overlay.StartCameraPath(5, new short[] { 3, 0, 0, 0, 0, 256, 512, 100, 0, 0, 1024, 256, 512, 200, 0, 0, 2048, 256, 512, 1024 });
        Expect(overlay.CameraPathEnd == 2048 && overlay.CameraPathTimes[2] == 4096 && overlay.CameraPathValues[0, 1] == 100 << 8, "the path keys are timed over 4096");
        overlay.CameraPathProgress = 1024;
        overlay.CameraPathHandler(world, 0);
        Expect(world.Camera.FocusTarget.X == 50 << 8 && world.Camera.YawApplied == 512 && overlay.CameraPathProgress == 2048, "half way to the middle key");
        world.Variables[0] = 9;
        Expect(!overlay.CameraPathHandler(world, 0) && world.Camera.FocusApplied.X == 100 << 8 && world.Variables[0] == 0, "at the end the task stops and clears var[0]");

        // Slot 51's glow rings: two rings per entry, the phase steps by 128, no entry ends the task.
        world = R0World(); overlay = world.Overlay;
        overlay.AddActorGlow(11, 15, 2, -26, 0);
        Expect(overlay.ActorGlowHandler(world, 0) && overlay.Draws.OfType<TaskScreenRing>().Count() == 2 && overlay.RecordWords[0, 5] == 128
            && overlay.Draws.OfType<TaskScreenRing>().First() is { X: 12, Y: -29, Z: 700, InnerRadius: 0, OuterRadius: 4 }, "the glow draws two rings at the actor");
        var white = overlay.Draws.OfType<TaskScreenRing>().First();
        Expect(white.Inner == new ScreenColor(255, 255, 255) && white.Outer == new ScreenColor(32, 64, 32), "at phase 0 the pulse colour is the first colour");
        overlay.AddActorGlow(11, -15, 0, 0, 0);
        overlay.Draws.Clear();
        Expect(!overlay.ActorGlowHandler(world, 0) && overlay.Tasks[0] == 0, "with no entry the glow task ends");

        // Slot 51's shade ramps over 16 frames; slot 45's actor bobs around its saved y.
        world = R0World(); overlay = world.Overlay;
        overlay.ToggleSlot51Shade(world, 16, 15);
        int frames = 0;
        while (overlay.Slot51ShadeHandler(world, 0)) frames++;
        Expect(frames == 15 && world.Actor(15).ShadeRed == 120 && world.ServiceByte7C == 31 && overlay.Tasks[0] == 0, "the shade ramps to 120 in 16 frames");
        world = R0World(); overlay = world.Overlay;
        overlay.ToggleSlot45Bob(world, 11, 15, 4, 1024);
        overlay.Slot45BobHandler(world, 0);
        overlay.Slot45BobHandler(world, 0);
        Expect(world.Actor(15).Position.Y == -3 * 256 + 1024 && overlay.RecordWords[0, 4] == 2048, "the bob reaches its amplitude a quarter turn on");
    }
}
