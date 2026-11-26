// SPDX-License-Identifier: AGPL-3.0-only
using System.Linq;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Tests;

/// <summary>Synthetic checks of the partition-R3 native behaviours and task handlers, with test values written here, no disc bytes.</summary>
public partial class EventContracts
{
    private static FieldWorld R3World()
    {
        var world = new FieldWorld();
        world.Actors.Add(new FieldActor { Id = 0 });
        var a = new FieldActor { Id = 7, BoxSizeX = 4, BoxSizeY = 2, BoxSizeZ = 6 };
        a.Position.Set(10 << 8, 0, 20 << 8);
        world.Actors.Add(a);
        world.Actors.Add(new FieldActor { Id = 9, RotationY = -5 });
        return world;
    }

    private void R3Checks()
    {
        // The slot 62 actor chain: a key's chain is walked through Next; clear flags reset the level and size the box.
        var world = R3World(); var overlay = world.Overlay;
        FieldOverlay.ActorChainLink Link(short key, short actor, short next, short flag) => new() { Key = key, Actor = actor, Next = next, Flag = flag, Level = 7, Word0C = 7 };
        var table = new[] { Link(931, 7, -1, 100), Link(932, 9, 2, 101), Link(932, 7, -1, 102) };
        world.Flags[101] = 1;
        overlay.StartActorChain(world, table, 3, 932);
        Expect(overlay.Tasks[0] == 3 && overlay.ActorChainHead == 1 && overlay.ActorChain![1].Level == 4096 && overlay.ActorChain[2] is { Level: 0, Word0C: 0 }
            && world.Actor(7).BoxSizeY == 48 && overlay.ActorChain[0].Level == 7 && table[2].Level == 7,
            "the chain launcher walks the key's chain in the overlay's copy of the table");
        overlay.StartActorChain(world, table, 3, 932);
        Expect(overlay.Tasks[0] == 0, "a second call stops the chain task");
        overlay.StartActorChain(world, table, 3, 999);
        Expect(overlay.Tasks[0] == 0 && overlay.ActorChainHead == -1, "an unknown key starts nothing and leaves the head at -1");

        // The yaw copy writes the block's +0x0A and answers the yaw zero-extended.
        world = R3World();
        var blocks = R2Slot(27, EventSlot.Base + (uint)EventSlot.OffsetOf(0x91A8), 1, 2, 3, 4, 5, 6, 7);
        Expect(world.Overlay.CopyYawToBlock(world, blocks, 9, 0x91A8) == 0xFFFB && world.Overlay.ScriptHalf(blocks, 0x91A8 + 0x0A) == -5
            && world.Overlay.ScriptHalf(blocks, 0x91A8 + 0x08) == 5 && blocks.Image.Span[EventSlot.OffsetOf(0x91A8) + 0x0A] == 6,
            "the yaw copy writes the actor's yaw into the block's +0x0A in the overlay's script data, leaving the rest and the loaded image");

        // Actor placement from another actor or the leader.
        world = R3World();
        world.Leader.Position.Set(1000, 2000, 3000);
        Expect(world.PlaceActorFrom(-1, 9, 1, -2, 3) == 768 && world.Actor(9).Position is { X: 1256, Y: 1488, Z: 3768 }, "an actor is placed from the leader");
        world.PlaceActorFrom(7, -1, 0, 0, 0);
        Expect(world.Leader.Position is { X: 10 << 8, Y: 0, Z: 20 << 8 }, "and the leader from an actor");

        // The leader's quarter around an actor.
        world = R3World();
        world.Leader.Position.Set(30 << 8, 0, 21 << 8);
        Expect(world.LeaderQuarter(7) == 0, "east of the actor is 0");
        world.Leader.Position.Set(10 << 8, 0, 0);
        Expect(world.LeaderQuarter(7) == 3, "south of it (lower z) is 3");

        // The box test: inside answers 1 and var[0] = 1; outside the bank's address and var[0] = 0.
        world = R3World();
        world.Leader.Position.Set((10 << 8) + (1 << 8) + 255, 25 << 8, 20 << 8);
        Expect(world.LeaderInActorBox(7, 0, 0, 0) == 1 && world.Variables[0] == 1, "the leader within half the box is inside");
        world.Leader.Position.Set(12 << 8, 0, 20 << 8);
        Expect(world.LeaderInActorBox(7, 0, 0, 0) == FieldWorld.VariablesAddress && world.Variables[0] == 0, "at half the box on x it is outside");

        // Render point A.
        world = R3World(); world.RenderAnchorX[1] = 300; world.RenderAnchorZ[1] = 400;
        Expect(world.PlaceRenderPointA(-1, -60, 0, 1, 200) == 600 && world is { RenderPointAX: 300, RenderPointAY: -60, RenderPointAZ: 600, Render15136: 2 },
            "x = -1 puts point A at model 1's anchor, 200 further in z");
        Expect(world.PlaceRenderPointA(-200, -50, 350, 1, 200) == -1 && world is { RenderPointAX: -200, RenderPointAZ: 350 }, "otherwise at the given point");

        // Spokes, sparkles, the hinge, the level pair.
        world = R3World(); overlay = world.Overlay;
        overlay.StartSpokes(world, 13, 55, 0xF058);
        Expect(overlay.Tasks[0] == 13 && overlay.Spokes is { Count: 55, Data: 0xF058 } && overlay.Spokes.Spokes[2].A[3] == 1364
            && overlay.Spokes.Spokes[5].B[0] == 30 && overlay.Spokes.Spokes.All(s => s.A[2] is 0 or 32), "the spoke effect lays out six spokes");
        overlay.StartSpokes(world, 13, 55, 0xF058);
        Expect(overlay.Tasks[1] == 13, "it starts again in the next record without a running test");
        world = R3World(); overlay = world.Overlay;
        overlay.StartSparkles(world, 3, 9, 255, 0, 0);
        Expect(overlay.Tasks[0] == 3 && overlay.Sparkles is { Actor: 9, Red: 255, Green: 0 } && overlay.Sparkles.Sparkles.All(s => s.Turn is >= 32 and < 36),
            "the sparkle effect stores its colour and sizes 32..35");
        overlay.StartSparkles(world, 3, 9, 255, 0, 0);
        Expect(overlay.Tasks[0] == 0, "and toggles");
        world = R3World(); world.Actors.Add(new FieldActor { Id = 73, RotationX = 5 }); world.Actors.Add(new FieldActor { Id = 74, RotationX = 6 });
        overlay = world.Overlay; overlay.HingeWord = 9;
        overlay.StartHinge(world, 28);
        Expect(world.Actor(73).RotationX == 0 && world.Actor(74).RotationX == 0 && overlay.HingeWord == 0 && overlay.Tasks[0] == 28, "the hinge starts flat");
        overlay.StartLevelPair(2, 0);
        Expect(overlay.Tasks[1] == 2 && overlay.RecordWords[1, 2] == 255 && overlay.RecordWords[1, 3] == 255 && overlay.RecordWords[1, 4] == 0, "mode 0 starts the pair at 255");

        // The two-word CLUT task clears both words and var[0].
        world = R3World(); overlay = world.Overlay; overlay.ClutTaskWord = 3; overlay.ClutTaskWord4 = 4; world.Variables[0] = 1;
        Expect(overlay.StartClutTaskTwoWords(world, 15, 0, 4) == 0 && overlay is { ClutTaskWord: 0, ClutTaskWord4: 0 } && world.Variables[0] == 0,
            "the two-word CLUT task clears both words");

        // Small slot routines: a flag bit, actor 21's word, the once task, the signed stop, the entry pool, the restart.
        world = R3World();
        Expect(world.SetActorFlagBit(7, 2) == 4 && world.Actor(7).Flags == 4, "the flag bit is set and its mask returned");
        world.Actors.Add(new FieldActor { Id = 21, Word1E = 3 });
        Expect(world.ClearActor21() == 7 && world.Actor(21).Word1E == 0, "actor 21's +0x1E is cleared and index 1's id returned");
        overlay = world.Overlay;
        overlay.StartSlot65Once(world, 21); overlay.StartSlot65Once(world, 21);
        Expect(overlay.Tasks[0] == 21 && overlay.Tasks[1] == 0 && overlay.Slot65Record == 0, "the once task starts once");
        overlay.StartSlot17Value(5, 98); overlay.StartSlot17Value(5, 98);
        Expect(overlay.Tasks[1] == -5 && overlay.Slot17TaskValue == 98, "a running value task takes the negative id");
        overlay.AddSlot47Entry(world, 10, 7, 3, 10); overlay.AddSlot47Entry(world, 10, 9, 1, 8);
        Expect(overlay.Tasks[2] == 10 && overlay.Slot47Entries[1] is { Actor: 9, Value: 1, Level: -20, Word8: 8, Word14: 1 } && world.Actor(9).Word4A == 5,
            "the entry launcher adds to the running task's entries");
        Expect(overlay.RestartSlot84(99) == 0, "the restart answers 0 for a task that does not run");
        overlay.StartSlot51Record(7, 121, -96);
        Expect(overlay.RestartSlot84(7) == FieldOverlay.Slot84Records + 16 * 3 && overlay.RecordWords[3, 2] == 0 && overlay.Slot84Word2 == 64,
            "and the running record's address otherwise, clearing it");

        // The ring handler: two dotted rings, then the twelve curtain sides; the identity rotation at angle 0.
        var identity = FieldOverlay.Rotation(0, 0, 0);
        Expect(identity.SequenceEqual(new short[] { 4096, 0, 0, 0, 4096, 0, 0, 0, 4096 }), "the rotation of no angles is the identity");
        var quarter = FieldOverlay.Rotation(0, 1024, 0);
        Expect(quarter[2] == 4096 && quarter[6] == -4096 && quarter[0] == 0, "a quarter turn about y maps z to x");
        world = R3World(); overlay = world.Overlay;
        overlay.StartRing(world, 3, 7);
        overlay.RingHandler(world, 0);
        var loops = overlay.Draws.OfType<TaskDottedLoop>().ToArray();
        var sides = overlay.Draws.OfType<TaskFieldQuad>().ToArray();
        Expect(loops.Length == 2 && sides.Length == 12 && overlay.Ring.Spin[0] == 32 && overlay.Ring.Phase[0] >> 16 == -128
            && overlay.Ring.Word2C == -110, "the ring handler draws two loops and twelve sides and advances its angles");
        Expect(sides[0].V2.Point == new TaskPoint(10 + 32, 0, 20) && sides[0].V0.Point == new TaskPoint(10 + 32, -20, 20)
            && sides[11].V3.Point == sides[0].V2.Point && sides[0].V2.Colour == new ScreenColor(79, 30, 0) && sides[0].Blend == ScreenBlend.Add,
            "the curtain stands 32 map units out and 20 high, its feet lit from the wave angle");
        Expect(loops[0].Points[0].Y == -24 && loops[0].SegmentColours[0] == new ScreenColor(128, 96, 0) && loops[0].SegmentColours[8] == new ScreenColor(0, 0, 0),
            "the ring's points are 24 above the actor and its segments fade from orange");
        world = R3World(); world.Actors[1].Position.Set(-(50 << 8), 0, 0); overlay = world.Overlay;
        overlay.StartRing(world, 3, 7); overlay.RingHandler(world, 0);
        Expect(overlay.Draws.OfType<TaskFieldQuad>().First().V2.Point.Y == -1, "a point with a negative x packs y as -1, as the retail word does");

        // The move handler interpolates, frees an entry at the end and ends the task when none moves.
        world = R3World(); overlay = world.Overlay;
        overlay.StartMove(world, 4, 7, 100, 0, 0, 2048, 1);
        Expect(overlay.MoveHandler(world, 0) && world.Actor(7).Position.X == 10 << 8, "the first frame places the actor at its start");
        Expect(overlay.MoveHandler(world, 0) && world.Actor(7).Position.X == 55 << 8 && overlay.Moves[0].Active == 0, "the second at half way, and the entry ends");
        world.Variables[0] = 3;
        Expect(!overlay.MoveHandler(world, 0) && world.Variables[0] == 0, "with no entry left var[0] clears and the task ends");

        // Slot 31's selection.
        world = R3World(); overlay = world.Overlay;
        var codes = new byte[36];
        (int, int)[] pairs = [(1, 2), (3, 4), (5, 6), (7, 8), (9, 10), (11, 12)];
        Expect(overlay.SelectSlot31(world, codes, pairs, 52) is null && overlay.Slot31 is { Selected: 1, Code: 0, PairA: 0 } && world.Variables[5] == 1,
            "selecting an actor sets its code and var[5]");
        codes[60 - 46] = 3;
        overlay.SelectSlot31(world, codes, pairs, 60);
        Expect(overlay.Slot31 is { Code: 3, PairA: 1, PairB: 2 }, "a second selection keeps the previous code's colour pair");
        Expect(overlay.SelectSlot31(world, codes, pairs, -1) == unchecked((int)0x80150000) && overlay.Slot31.Selected == 0, "-1 clears the selection");
        overlay.StartSlot31Selection(world, 13);
        Expect(overlay.Tasks[0] == 13 && overlay.RecordWords[0, 3] == -60 && overlay.Slot31 is { Word7A8C: -1, Word7C12: 3, PairA: 0 }, "the selection task starts reset");
        world.Actors.Add(new FieldActor { Id = 122 });
        overlay.StartSlot31Carry(world, 15, 122, -32, 60);
        Expect(world.Actor(122).Flags50 == 0x200 && overlay.Slot31CarryStep == -8192 && overlay.Slot31CarryQuotient == -136, "the carry task marks the actor and divides its step");
        overlay.StartSlot31Carry(world, 15, 122, -32, 60);
        Expect(world.Actor(122).Flags50 == 0, "and stopping it clears the mark");

        // Field-state latch, yaw wrap, the counted toggle, the camera snapshot and the focus slide.
        world = R3World(); world.Leader.Position.Set(0, -(3 << 8) - 1, 0);
        Expect(world.LatchFieldState54(4) == -3072 && world is { FieldState54: 1, FieldState56: 4, FieldState5A: -3 } && world.LatchFieldState54(9) == 1
            && world.FieldState56 == 4, "the latch is taken once");
        world.Actor(9).RotationY = -4097 - 5;
        Expect(world.WrapActorYaw(9) == 4090, "the yaw wraps into 0..4095");
        overlay = world.Overlay;
        overlay.ToggleWithValueCounted(8, 20);
        Expect(overlay.Tasks[0] == 8 && overlay.TaskValue[8] == 20 && overlay.TaskCount2[8] == 0, "the counted toggle stores its value");
        world.Camera.PitchTarget = 3; world.Camera.DistanceTarget = 512;
        overlay.StartSlot97Camera(world, 11, 4);
        Expect(overlay is { Slot97Pitch: 48, Slot97Distance: 8192, Slot97Value: 4 }, "the camera task keeps the camera values times 16");
        world.Camera.FocusTarget.X = 0x6F000;
        overlay.FocusSlideHandler(world, 0);
        Expect(world.Camera.FocusTarget.X == 0x10000 && world.Camera.FocusApplied.X == 0x10000, "the focus slide wraps past 0x6FFFF");
    }
}
