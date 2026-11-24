// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Tests;

/// <summary>Synthetic checks of the partition-2 native behaviours and task handlers, with test values written here, no disc bytes.</summary>
public partial class EventContracts
{
    /// <summary>A stage whose ground is at a fixed height and that counts its probes; any other member is not expected.</summary>
    public class GroundStage : DispatchProxy
    {
        public int Height;
        public int Probes;
        public (int X, int Y, int Z, int Mode) Last;

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name != nameof(IFieldStage.GroundHeight)) throw new InvalidOperationException($"unexpected stage call {method.Name}");
            Probes++;
            Last = ((int)args![0]!, (int)args[1]!, (int)args[2]!, (int)args[3]!);
            return Height;
        }
    }

    private void TailP2Checks()
    {
        // The position stack: whole units rounded toward zero, six deep, faults past either end.
        var overlay = new FieldOverlay();
        var actor = new FieldActor();
        actor.Position.Set(-300, 513, 1024);
        overlay.PushPosition(actor);
        Expect(overlay.PositionCount == 1 && overlay.Positions[0] == (-1, 2, 4), "a push stores the position divided by 256 toward zero");
        actor.Position.Set(0, 0, 0);
        overlay.PopPosition(actor);
        Expect(actor.Position is { X: -256, Y: 512, Z: 1024 } && overlay.PositionCount == 0, "a pop restores the stored position shifted by 8");
        for (int i = 0; i < FieldOverlay.PositionCapacity; i++) overlay.PushPosition(actor);
        try { overlay.PushPosition(actor); Expect(false, "a seventh push faults"); }
        catch (InvalidOperationException) { Expect(true, "a seventh push faults"); }
        overlay = new FieldOverlay();
        try { overlay.PopPosition(actor); Expect(false, "a pop from empty faults"); }
        catch (InvalidOperationException) { Expect(true, "a pop from empty faults"); }

        // Parameter launchers.
        overlay.Tasks[0] = 3;
        Expect(overlay.StartTaskWithParameter(3, 75) == 1 && overlay.RecordWords[1, 2] == 75 && overlay.RecordWords[1, 3] == 0,
            "task_start_param starts a second record even when the id runs");
        overlay.RecordWords[2, 2] = 9;
        overlay.ToggleTaskClearing(8);
        Expect(overlay.Tasks[2] == 8 && overlay.RecordWords[2, 2] == 0, "task_toggle_clear starts with a cleared parameter");
        overlay.ToggleTaskClearing(8);
        Expect(overlay.Tasks[2] == 0, "task_toggle_clear stops a running task");

        // The turn task: nine steps of -128, then it ends and clears +0x1E.
        var world = new FieldWorld();
        world.Actors.Add(new FieldActor());
        var turner = new FieldActor { Id = 103, RotationY = 1000, Word1E = 7 };
        world.Actors.Add(turner);
        world.Overlay.StartTurn(1, 103, 1);
        int frames = 0;
        while (world.Overlay.TurnHandler(world, 0)) frames++;
        Expect(frames == 9 && turner.RotationY == 1000 - 9 * 128 && turner.Word1E == 0 && world.Overlay.Tasks[0] == 0,
            $"a turn is nine steps of 128 and then ends (frames {frames}, rotation {turner.RotationY})");
        world.Overlay.StartTurn(1, 103, 0);
        world.Overlay.TurnHandler(world, 0);
        Expect(turner.RotationY == 1000 - 8 * 128, "direction 0 turns the other way");

        // Actor sequences: the actor's own entry, else a free one; -1 keeps a channel.
        overlay = new FieldOverlay();
        overlay.StartActorSequence(6, 60, 0x306B, 0x336B, 0x386B);
        Expect(overlay.Tasks[0] == 6 && overlay.Sequences[0].Actor == 60 && overlay.Sequences[0].Channels[2] is { Start: 0x386B, Cursor: 0x386B, Mark: 0x386B },
            "actor_sequence starts its task and fills a free entry");
        overlay.Sequences[0].Channels[1].Counter = 4;
        overlay.StartActorSequence(6, 60, -1, 0, -1);
        Expect(overlay.Sequences[0].Channels[0].Start == 0x306B && overlay.Sequences[0].Channels[1] is { Start: 0, Counter: 0 } && overlay.Sequences[1].Actor == 0,
            "a second call on the same actor changes only the channels it gives");
        overlay.StartActorSequence(6, 300, 1, 1, 1);
        Expect(overlay.Sequences[1].Actor == 44, "an id above 255 takes a new entry as its low byte");

        // Jumps clear.
        overlay.Jumps[2].Actor = 5;
        overlay.ClearJumps();
        Expect(overlay.Jumps.All(jump => jump.Actor == 0), "actor_arc_clear frees every jump");

        // The name card: reveal by 3, hold 31 frames, hide by 6, end.
        world = new FieldWorld();
        world.Flags[FieldOverlay.NameCardFlag] = 1;
        world.Overlay.StartNameCard(world, 7, 6);
        Expect(world.Overlay.Tasks[0] == 0, "flag 1017 keeps the name card from starting");
        world.Flags[FieldOverlay.NameCardFlag] = 0;
        world.Overlay.StartNameCard(world, 7, 6);
        var card = world.Overlay.NameCard;
        Expect(world.Overlay.Tasks[0] == 7 && card is { Right: 1, Top: 88, X: 32, Picture: 6 }, "the name card starts with its layout");
        world.Overlay.NameCardHandler(world, 0);
        var quads = world.Overlay.Draws.OfType<OverlayQuad>().ToList();
        Expect(quads.Count == 2 && quads[1].TexturePage == 0x2B && quads[1].Clut == (486 << 6) && !quads[1].Gouraud
               && quads[1].A == new OverlayVertex(32, 88, 0, 0, 0x80, 0x80, 0x80) && quads[1].D == new OverlayVertex(33, 136, 1, 48, 0x80, 0x80, 0x80),
            "the strip is drawn from its columns on page 11, palette row 486");
        Expect(quads[0].Gouraud && quads[0].B == new OverlayVertex(57, 88, 25, 0, 0, 0, 0) && quads[0].A.Red == 0x80, "revealing, the edge fades to black on the right");
        int frame = 1;
        while (world.Overlay.NameCardHandler(world, 0)) frame++;
        // 75 reveal frames (1 → 226), 31 hold, 1 switch, 37 hide (30 → 252), 1 end.
        Expect(frame + 1 == 75 + 31 + 1 + 37 + 1 && world.Overlay.Tasks[0] == 0 && card.Phase == 2, $"the name card runs {frame} frames and ends");
        var hiding = world.Overlay.Draws.OfType<OverlayQuad>().ToList()[^2];
        Expect(hiding.A is { Red: 0, X: 32 + 252 - 24 } && hiding.B.Red == 0x80, "hiding, the edge fades in from black on the left");

        // The animation-end, fade and hop handlers.
        world = new FieldWorld();
        world.Actors.Add(new FieldActor());
        var dancer = new FieldActor { Id = 24, AnimationByte21 = 3, AnimationByte22 = 5 };
        world.Actors.Add(dancer);
        world.Variables[63] = 1;
        int watched = world.Overlay.StartTaskWithParameter(26, 24);
        Expect(world.Overlay.AnimationEndHandler(world, watched) && world.Variables[63] == 1, "the animation-end task waits before the last frame");
        dancer.AnimationByte21 = 4;
        Expect(!world.Overlay.AnimationEndHandler(world, watched) && world.Variables[63] == 0 && world.Overlay.Tasks[watched] == 0, "on the last frame it clears var[63] and ends");

        dancer.Word1E = 5;
        int fading = world.Overlay.StartTaskWithParameter(4, 24);
        world.Overlay.ActorFadeHandler(world, fading);
        Expect(dancer.ShadeRed == (4096 - 91) * 255 / 4096 && dancer.ShadeCode == 0x21, "a fade lowers the colour by 91/4096 a frame");
        int fadeFrames = 1;
        while (world.Overlay.ActorFadeHandler(world, fading)) fadeFrames++;
        Expect(fadeFrames + 1 == 46 && dancer is { ShadeRed: 0, ShadeBlue: 0, Word1E: 0 } && world.Overlay.Tasks[fading] == 0, $"a fade takes 46 frames ({fadeFrames + 1})");

        dancer.Position.Set(0, 1000, 0);
        world.Overlay.StartHop(world, 24, 24, 10, 2, 4);
        var hop = world.Overlay.Hops[0];
        Expect(hop is { Active: true, Step: 512, Amplitude: -2560, BaseY: 1000 } && (dancer.Flags50 & 0x200) != 0, "a hop starts with its step, amplitude and base");
        var heights2 = new List<int>();
        int hopFrames = 0;
        while (world.Overlay.HopHandler(world, 0)) { heights2.Add(dancer.Position.Y); hopFrames++; }
        Expect(heights2.Take(5).SequenceEqual([1000, 1000 - 1810, 1000 - 2560, 1000 - 1810, 1000 - 1810]) && dancer.Position.Y == 1000 && (dancer.Flags50 & 0x200) == 0
               && world.Variables[0] == 0 && hopFrames == 9, $"two hops rise and fall on a sine and end: {string.Join(",", heights2)}");

        // Fireballs: a delay, a flight of 43 frames from one point to the other, a hit test on the leader.
        world = new FieldWorld();
        world.Leader.Position.Set(400 << 8, 0, 80 << 8);
        world.Overlay.AddFireball(world, 11, 400, 0, 208, 400, 0, 80);
        var ball = world.Overlay.Fireballs[0];
        Expect(world.Overlay.Tasks[0] == 11 && ball is { Active: true, Fall: -1536, Gravity: 73 } && ball.Life is >= 10 and <= 28 && ball.Life % 2 == 0
               && ball.Delay == ball.Life, "a fireball waits out its life before setting off");
        for (int i = 0; i < ball.Life; i++) world.Overlay.FireballHandler(world, 0);
        Expect(world.Overlay.Draws.OfType<FieldGlow>().ToList().Count == 0 && ball.Delay == 0, "nothing is drawn during the delay");
        world.Overlay.FireballHandler(world, 0);
        Expect(world.Overlay.FireballLaunched == 1 && world.Overlay.Draws.OfType<FieldGlow>().ToList()[0] == new FieldGlow(400, -6, (4000 * 208 + 96 * 80) / 4096),
            $"the first frame moves 96/4096 of the way and rises 6 ({world.Overlay.Draws.OfType<FieldGlow>().ToList()[0]})");
        int flight = 1;
        while (ball.Progress != 4096) { world.Overlay.FireballHandler(world, 0); flight++; }
        Expect(flight == 43 && world.Overlay.Draws.OfType<FieldGlow>().ToList()[^1] == new FieldGlow(400, 0, 80) && world.HitRequest == 1 && world.HitAmount == 100,
            $"it lands on the second point after 43 frames and scorches the leader standing there ({flight}, {world.Overlay.Draws.OfType<FieldGlow>().ToList()[^1]})");

        // The order puzzle: seven pieces in order give 1, one out of place gives -1.
        world = new FieldWorld();
        for (int piece = 0; piece < 7; piece++) world.RecordOrder(piece);
        Expect(world.Variables[62] == 1 && world.OrderMask == 0x7F && world.OrderCount == 7, "seven pieces in order solve the puzzle");
        world = new FieldWorld();
        foreach (int piece in new[] { 0, 1, 3, 2, 4, 5, 6 }) world.RecordOrder(piece);
        Expect(world.Variables[62] == -1, "a piece out of place fails it");
        world.RecordOrder(1);
        try { world.RecordOrder(1); Expect(false, "a ninth piece faults"); }
        catch (InvalidOperationException) { Expect(true, "a ninth piece faults"); }

        // The palette mask toggle: starting resets the shimmer and asks for the mask; stopping does not.
        overlay = new FieldOverlay { ShimmerActor = 7, ShimmerPhase = 300 };
        Expect(overlay.TogglePalettePulse(18) && overlay.Tasks[0] == 18 && overlay is { ShimmerActor: -1, ShimmerPhase: 0 }, "the first call starts the task and resets the shimmer");
        Expect(!overlay.TogglePalettePulse(18) && overlay.Tasks[0] == 0, "the second call stops it without a mask");
        Expect(FieldOverlay.PulsePalettes == new ClutEdit(0, 480, 256, 5, ClutOperation.KeepSemiTransparent), "the mask covers rows 480..484");

        // Settling in a box: the leader and actors 192..195 strictly inside the box are put on the ground.
        world = new FieldWorld();
        world.Actors.Add(new FieldActor());
        var box = new FieldActor { Id = 103, BoxSizeX = 20, BoxSizeZ = 10 };
        box.Position.Set(100 << 8, 0, 50 << 8);
        world.Actors.Add(box);
        var inside = new FieldActor { Id = 192 };
        inside.Position.Set(95 << 8, 40 << 8, 49 << 8);
        var edge = new FieldActor { Id = 193 };
        edge.Position.Set(90 << 8, 40 << 8, 50 << 8);
        world.Actors.Add(inside); world.Actors.Add(edge);
        world.Leader.Position.Set(105 << 8, -7 << 8, 54 << 8);
        var proxy = DispatchProxy.Create<IFieldStage, GroundStage>();
        var ground = (GroundStage)(object)proxy;
        ground.Height = -12;
        EventCompiler.SettleInBox(proxy, world, 103);
        Expect(world.Leader.Position.Y == -12 << 8 && inside.Position.Y == -12 << 8 && edge.Position.Y == 40 << 8,
            "only points strictly inside the box are settled");
        // Entry 0 stands in for the missing ids 194 and 195, outside the box at the origin.
        Expect(ground.Probes == 2 && ground.Last == (95, 40 - 256, 49, 8), $"the probe starts 256 units above the point with mode 8 ({ground.Last})");
    }
}
