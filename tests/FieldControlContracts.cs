// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Formats;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Scenes.Field;
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Player control in the Withered Ruins entrance (field 7, slot 23), driven with the pad: Ashley's prologue runs from
/// CHARACTER SELECT to where the player takes control (windows answered after a second's read, the default name kept),
/// then the leader walks and dashes at the footage's speeds with the camera on it, stops at the room's walls (its
/// collision, <see cref="RoomCollision"/>), talks to a Musketeer with Cross and walks into the entrance's way back, whose
/// program turns Ashley round. Arguments: <c>--install-root=</c>; <c>--capture=DIR</c> (on a rendering display) saves
/// the entrance as control starts, after a walk, and the Musketeer's window.
/// </summary>
public partial class FieldControlContracts : Node
{
    private string _capture = "";
    private int _checks;

    public override void _Ready()
    {
        foreach (string argument in OS.GetCmdlineUserArgs())
            if (argument.StartsWith("--capture=", StringComparison.Ordinal)) _capture = argument["--capture=".Length..];
        CallDeferred(MethodName.Run);
    }

    private void Expect(bool condition, string what)
    {
        _checks++;
        if (!condition) throw new InvalidOperationException(what);
    }

    private static readonly InputEventAction Cross = new() { Action = "ps_cross", Pressed = true }, StartButton = new() { Action = "ps_start", Pressed = true };

    private async void Run()
    {
        try
        {
            var content = GetNode<RetailContent>("/root/RetailContent");
            if (!content.Installed) throw new InvalidOperationException(content.Failure);
            var scene = new FieldScene();
            AddChild(scene);
            var host = scene.Host;
            host.Manual = true;
            host.OutputSize = new Vector2I(640, 480);  // the pixel checks compare the original 640 by 480 picture
            scene.Begin(content.Prologues[(int)Protagonist.Ashley]);
            ToControl(scene);
            var world = host.World;
            var leader = world.Leader;
            var room = scene.Room.Room!;
            Expect(host.Slot.Index == 23 && room.Index == 7, $"control starts in slot 23 on field 7 (slot {host.Slot.Index}, field {room.Index})");
            GD.Print($"CONTROL_START: frame {host.Frames}, leader at ({leader.Position.X >> 8}, {leader.Position.Y >> 8}, {leader.Position.Z >> 8}), camera pitch {world.Camera.PitchApplied} yaw {world.Camera.YawApplied} distance {world.Camera.DistanceApplied}");
            Expect(world.Camera.PitchApplied == 512 && world.Camera.YawApplied == 0 && world.Camera.DistanceApplied == 512,
                "the ruins are seen from pitch 512, yaw 0, distance 512, as in the footage");
            Expect(scene.Actors.Shown(leader), "the leader is shown");
            // The four Musketeers of the entrance stand at their markers.
            var musketeers = world.Actors.Where(a => a.Id is >= 60 and <= 63).ToList();
            Expect(musketeers.Count == 4 && musketeers.All(scene.Actors.Shown), $"the entrance's four Musketeers (records 60–63) stand at their markers ({musketeers.Count})");
            await Save(host, "control_start");

            // Walking: 4 units a game frame, with the camera on the leader (after the turn's frame, which goes halfway).
            leader.Position.Set(288 << 8, -8 << 8, 224 << 8);
            Walk(host, new FieldPad(4, false, false), 1);
            int x0 = leader.Position.X, z0 = leader.Position.Z;
            Walk(host, new FieldPad(4, false, false), 10);
            int walked = (leader.Position.X - x0) >> 8;
            GD.Print($"CONTROL_WALK: 10 game frames right moved {walked} units (footage: 9 px a frame of 686 columns, half the dash); z {(leader.Position.Z - z0) >> 8}");
            Expect(walked == 40 && leader.Position.Z == z0, $"walking right moves 4 units a game frame ({walked} in 10)");
            Expect(world.Camera.FocusApplied.X == leader.Position.X && world.Camera.FocusApplied.Z == leader.Position.Z, "the camera's focus is the leader");
            Expect(leader.Facing is { Kind: ActorFacingKind.Direction, Direction: 4 }, $"the leader faces right ({leader.Facing})");
            // The sprites stand where the camera's picture puts them, with the camera as it stands now: the room is
            // drawn from that camera, so a sprite placed with the camera of the frame before would stand a whole game
            // frame's walk behind the room, and the Musketeers of the entrance, who stand still, jumped as the leader
            // walked.
            var guardActor = musketeers[0];
            for (int step = 0; step < 4; step++)
            {
                FieldControlContracts.Walk(host, new FieldPad(4, false, false), 1);
                var leaderSprite = scene.Actors.SpriteOf(leader);
                var leaderPoint = scene.Camera.Project(leader.Position.X, leader.Position.Y, leader.Position.Z);
                Expect(leaderSprite is { } sprite && leaderPoint is { } point && sprite.Position.IsEqualApprox(point),
                    $"the leader's sprite stands where the camera puts him ({leaderSprite?.Position} against {leaderPoint})");
                var musketeerSprite = scene.Actors.SpriteOf(guardActor);
                var musketeerPoint = scene.Camera.Project(guardActor.Position.X, guardActor.Position.Y, guardActor.Position.Z);
                Expect(musketeerSprite is { } guard && musketeerPoint is { } guardPoint && guard.Position.IsEqualApprox(guardPoint),
                    $"the Musketeer's sprite stands where the camera puts him ({musketeerSprite?.Position} against {musketeerPoint})");
            }
            await Save(host, "control_walk");
            // The leader's sprite shows the pose of its facing: the set's picture n is the direction 16 - n, so the
            // east faces the picture 12 and the west the picture 4 (the footage: Ashley faces right at longplay 284 s).
            FieldControlContracts.Walk(host, new FieldPad(4, false, false), 3);
            FieldControlContracts.Walk(host, FieldPad.None, 3);
            Expect(scene.Actors.Showing(leader) is var (right, rightMirror) && right == 12 && !rightMirror,
                $"the leader facing east shows the picture 12 (the east pose): {scene.Actors.Showing(leader)}");
            FieldControlContracts.Walk(host, new FieldPad(12, false, false), 3);
            FieldControlContracts.Walk(host, FieldPad.None, 3);
            Expect(scene.Actors.Showing(leader) is var (left, leftMirror) && left == 4 && !leftMirror,
                $"the leader facing west shows the picture 4 (the west pose): {scene.Actors.Showing(leader)}");
            FieldControlContracts.Walk(host, new FieldPad(0, false, false), 3);
            FieldControlContracts.Walk(host, FieldPad.None, 3);
            Expect(scene.Actors.Showing(leader) is var (up, upMirror) && up == 0 && !upMirror,
                $"the leader facing north shows the picture 0 (the back): {scene.Actors.Showing(leader)}");
            // A moving NPC switches from its standing group (base + 0..4) to its walking group (base + 5..9, retail
            // 0x8005D2E4 / 0x800EB808), and returns to standing once it stops.
            int savedGuardX = guardActor.Position.X;
            var savedGuardFacing = guardActor.Facing;
            guardActor.Facing = new ActorFacing(ActorFacingKind.Direction, 8);
            Walk(host, FieldPad.None, 2);
            Expect(scene.Actors.Showing(guardActor) is var (standSeq, _) && standSeq == 103,
                $"the standing Musketeer facing south shows sequence 103 (99 + 4): {scene.Actors.Showing(guardActor)}");
            guardActor.Position.X += 4 << 8;
            Walk(host, FieldPad.None, 1);
            Expect(scene.Actors.Showing(guardActor) is var (walkSeq, _) && walkSeq == 108,
                $"the walking Musketeer facing south switches to sequence 108 (99 + 5 + 4): {scene.Actors.Showing(guardActor)}");
            Walk(host, FieldPad.None, 2);
            Expect(scene.Actors.Showing(guardActor) is var (stoppedSeq, _) && stoppedSeq == 103,
                $"the stopped Musketeer returns to sequence 103: {scene.Actors.Showing(guardActor)}");
            guardActor.Position.X = savedGuardX;
            guardActor.Facing = savedGuardFacing;


            // The dash: from walking it gains a unit every three frames up to 8.
            var speeds = new int[16];
            for (int i = 0; i < speeds.Length; i++) { int before = leader.Position.X; Walk(host, new FieldPad(12, true, false), 1); speeds[i] = before - leader.Position.X; }
            GD.Print($"CONTROL_DASH: speeds (24.8) {string.Join(", ", speeds)}; dash record mode {world.Dash.Mode} speed {world.Dash.Speed}");
            Expect(speeds[^1] == LeaderMovement.DashSpeed && speeds.Zip(speeds.Skip(1)).All(p => p.Second >= p.First) && world.Dash.Mode == 1,
                "the dash accelerates to 8 units a frame and holds the dash record's mode 1");
            Walk(host, FieldPad.None, 1);
            Expect(world.Dash.Mode == 0 && host.Movement.Speed == 0, "releasing the pad stops the leader and ends the dash");

            // Walls: walking left along z 256 stops at the room's west wall, on the ground all the way.
            leader.Position.Set(288 << 8, 0, 256 << 8);
            int lastX = int.MaxValue, frames = 0;
            while (leader.Position.X != lastX && frames++ < 200)
            {
                lastX = leader.Position.X;
                Walk(host, new FieldPad(12, false, false), 1);
                Expect(room.Collision!.Ground(leader.Position.X >> 8, leader.Position.Y >> 8, leader.Position.Z >> 8, RoomCollision.MoveReach) != null, "the leader stays on the ground");
            }
            GD.Print($"CONTROL_WALL: walking left along z 256 stops at x {leader.Position.X >> 8} ({host.Movement.Blocked}); the room's floor ends at x 128");
            Expect(host.Movement.Blocked == LeaderBlock.Wall && (leader.Position.X >> 8) is > 128 and <= 148, "the west wall stops the leader within its probe's 16 units of the floor's edge");
            // And right along z 256 to the east wall, the room's mirror image.
            leader.Position.Set(288 << 8, 0, 256 << 8);
            Walk(host, new FieldPad(4, false, false), 1);
            frames = 0; lastX = int.MinValue;
            while (leader.Position.X != lastX && frames++ < 200) { lastX = leader.Position.X; Walk(host, new FieldPad(4, false, false), 1); }
            GD.Print($"CONTROL_WALL: walking right along z 256 stops at x {leader.Position.X >> 8} ({host.Movement.Blocked}); the floor ends at x 448");
            Expect(host.Movement.Blocked == LeaderBlock.Wall && (leader.Position.X >> 8) is >= 428 and < 448, "the east wall stops the leader within its probe's 16 units of the floor's edge");

            // Talk: facing Musketeer 60 (at its marker) within reach, Cross starts its program, whose window opens.
            var musketeer = musketeers.First(a => a.Id == 60);
            leader.Position.Set(musketeer.Position.X - (24 << 8), musketeer.Position.Y, musketeer.Position.Z);
            Walk(host, new FieldPad(4, false, false), 1);
            leader.Position.Set(musketeer.Position.X - (24 << 8), musketeer.Position.Y, musketeer.Position.Z);
            Walk(host, new FieldPad(-1, false, true), 1);
            Expect(host.LastTalk is (60, _), $"Cross facing Musketeer 60 talks to it ({host.LastTalk})");
            for (int i = 0; i < 60 * 3 && host.Messages.Phase != MessagePhase.Open; i++) host.Frame();
            Expect(host.Fault == null && host.Messages.Phase == MessagePhase.Open && !host.HasControl,
                $"the Musketeer's window opens and the player has no control while it runs (fault {host.Fault?.Message ?? "none"})");
            GD.Print($"CONTROL_TALK: Musketeer 60's program (entry {host.Slot.Records[60].Entry}) opens its window at frame {host.Frames}");
            await Save(host, "control_talk");
            AnswerWindows(host);
            Expect(host.HasControl, "control returns when the conversation has ended");
            // The Compass: the entrance's north (header +0x12, 2048) at camera yaw 0 puts the needle on the screen's bottom
            // edge, centred; the setting No hides it.
            host.Frame();
            Expect(host.Compass.Visible && host.Compass.Pivot == new Vector2(160 + host.World.ScreenLocation.X, 112 + 96 + host.World.ScreenLocation.Y),
                $"the Compass shows north at the bottom edge ({host.Compass.Visible}, {host.Compass.Pivot}, yaw {host.World.Camera.YawApplied})");
            host.World.Settings[FieldWorld.CompassSetting] = 1;
            host.Frame();
            Expect(!host.Compass.Visible, "Compass No hides the needle");
            host.World.Settings[FieldWorld.CompassSetting] = 0;

            // Touch: walking down the entrance's corridor enters record 1's area; its program turns Ashley back.
            leader.Position.Set(288 << 8, -16 << 8, 96 << 8);
            Walk(host, FieldPad.None, 1);
            host.PadOverride = new FieldPad(8, false, false);
            for (int i = 0; i < 60 * 3 && host.LastTouch == null; i++) host.Frame();
            host.PadOverride = null;
            Expect(host.LastTouch == 1, $"walking down the corridor enters record 1's area (touched {host.LastTouch}, leader z {leader.Position.Z >> 8})");
            GD.Print($"CONTROL_TOUCH: record 1's area entered at z {leader.Position.Z >> 8}");
            int touchedZ = leader.Position.Z;
            var refusal = Converse(host);
            Expect(refusal.Count == 1 && Plain(refusal[0].Message).Contains("I came here to", StringComparison.Ordinal) && Plain(refusal[0].Message).Contains("I refuse to abandon", StringComparison.Ordinal),
                $"record 1's program shows Ashley's refusal ({string.Join(" || ", refusal.Select(r => Plain(r.Message)))})");
            // Then its step list (+0x02373: direction 0 for 12 ticks) walks her back up the corridor under the movement
            // rules, the first frame turning her round (LeaderMovement). A script's list moves the leader at the speed her
            // actor record holds: this program sets it to 512 (two units a tick, slot 23's 0x19 at +0x00D49), the speed
            // the footage's town of Meria has the leader walk out of the bakery at (longplay 5641 to 5644.5 s).
            int backZ = (leader.Position.Z - touchedZ) >> 8;
            GD.Print($"CONTROL_TOUCH: the refusal, then Ashley walks {backZ} units back into the room; control at frame {host.Frames}");
            Expect(host.HasControl && backZ == 11 * 2 && leader.Facing is { Kind: ActorFacingKind.Direction, Direction: 0 },
                $"record 1 walks Ashley 12 game frames back up the corridor at the two units a tick her record holds, facing the room ({backZ} units, {leader.Facing})");
            await Scenes(host);
            await Widescreen(host);
            // Leader cycling (Start) and tool cycling (L2/R2): switch active leader among party members and cycle owned tools.
            {
                int sc = world.Scenario;
                int savedLeader = world.PartyLeaders[sc];
                sbyte savedM1 = world.PartyMembers[sc * FieldWorld.PartySize + 1];
                world.PartyMembers[sc * FieldWorld.PartySize] = 0;
                world.PartyMembers[sc * FieldWorld.PartySize + 1] = 1;
                world.PartyLeaders[sc] = 0;
                host.CycleLeader();
                Expect(world.PartyLeaders[sc] == 1, "CycleLeader switches from Ashley (0) to Brad (1)");
                host.CycleLeader();
                Expect(world.PartyLeaders[sc] == 0, "CycleLeader wraps back to Ashley (0)");
                world.Characters[0].SetTool(0, 0);
                world.Characters[0].SetTool(1, 1);
                world.Characters[0].ByteA1 = 0;
                host.CycleTool(1);
                Expect(world.Characters[0].CurrentTool == 1, "CycleTool(+1) advances to second owned tool");
                host.CycleTool(-1);
                Expect(world.Characters[0].CurrentTool == 0, "CycleTool(-1) returns to first owned tool");
                world.PartyLeaders[sc] = savedLeader;
                world.PartyMembers[sc * FieldWorld.PartySize + 1] = savedM1;
            }
            GD.Print($"CONTROL_CONTRACTS_OK: {_checks} checks; field 7 under the pad: walking, the dash, the walls, the corridor's touch area with its refusal, "
                + "every talk (Musketeers 60, 61 with both answers, 63's three lines, the Health Official's rest) and the ledge lesson");
            GetTree().Quit(0);
        }
        catch (Exception error)
        {
            GD.PrintErr("CONTROL_CONTRACTS_FAILED: " + error);
            GetTree().Quit(1);
        }
    }

    /// <summary>The plain text of a message's pages (names and codes left out), page by page.</summary>
    internal static string Plain(FieldMessage message) => string.Join(" | ", message.Text.Pages.Select(page =>
        string.Join(" / ", page.Lines.Select(line => string.Concat(line.Runs.OfType<MessageGlyphs>().Select(run => run.Text))))))
        + (message.Text.Options.Length > 0 ? " [" + string.Join(" / ", message.Text.Options.Select(line => string.Concat(line.Runs.OfType<MessageGlyphs>().Select(run => run.Text)))) + "]" : "");

    /// <summary>
    /// Runs the field until the player has control again (or 60 s), answering each page after a second and each choice
    /// with the next of <paramref name="choices"/>; returns the messages shown with the 60 Hz frame each opened.
    /// </summary>
    internal static List<(long Frame, FieldMessage Message)> Converse(FieldHost host, params int[] choices)
    {
        var shown = new List<(long, FieldMessage)>();
        host.PadOverride = FieldPad.None;
        long awaiting = -1;
        int next = 0;
        FieldMessage? last = null;
        for (int i = 0; i < 60 * 60 && (i < 4 || !host.HasControl); i++)
        {
            host.Frame();
            if (host.Fault != null) throw new InvalidOperationException($"the field faulted: {host.Fault.Message}");
            if (host.Battle is { } battle) throw new InvalidOperationException($"BATTLE_STOP: {battle.Description}");
            if (host.Messages.Message is { } message && !ReferenceEquals(message, last)) { shown.Add((host.Frames, message)); last = message; }
            bool choosing = host.Messages.Choice >= 0;
            if (!choosing && !host.Messages.AwaitingButton) { awaiting = -1; continue; }
            if (awaiting < 0) { awaiting = host.Frames; continue; }
            if (host.Frames - awaiting < 60) continue;
            if (choosing) for (int k = 0; k < choices[next]; k++) host.Messages.Press(Down);
            if (choosing) next++;
            host.Messages.Press(Cross);
            awaiting = -1;
        }
        host.PadOverride = null;
        return shown;
    }

    private static readonly InputEventAction Down = new() { Action = "ps_down", Pressed = true };

    /// <summary>Places the leader 24 units below actor <paramref name="id"/> on the screen (−z), facing it, and presses Cross.</summary>
    private void TalkTo(FieldHost host, int id)
    {
        var world = host.World;
        var actor = world.Actors.First(a => a.Id == id && !ReferenceEquals(a, world.Leader));
        var leader = world.Leader;
        leader.Position.Set(actor.Position.X, actor.Position.Y, actor.Position.Z - (24 << 8));
        Walk(host, new FieldPad(0, false, false), 1);
        leader.Position.Set(actor.Position.X, actor.Position.Y, actor.Position.Z - (24 << 8));
        Walk(host, new FieldPad(-1, false, true), 1);
        Expect(host.LastTalk is var (record, _) && record == id, $"Cross facing actor {id} talks to it ({host.LastTalk})");
    }

    /// <summary>Talks to actor <paramref name="id"/>, answers its windows, and checks the messages' openings.</summary>
    private List<(long Frame, FieldMessage Message)> Talk(FieldHost host, int id, int[] choices, params string[] openings)
    {
        TalkTo(host, id);
        var shown = Converse(host, choices);
        var texts = shown.Select(entry => Plain(entry.Message)).ToList();
        foreach (var (frame, message) in shown) GD.Print($"SCENE_TALK {id}: frame {frame}: {Plain(message)}");
        Expect(host.HasControl && texts.Count == openings.Length && texts.Zip(openings).All(pair => pair.First.Contains(pair.Second, StringComparison.Ordinal)),
            $"talking to {id} shows [{string.Join(" | ", openings)}], not [{string.Join(" || ", texts)}], and gives control back");
        return shown;
    }

    /// <summary>
    /// Every scene the player starts in field 7 by talking, and the ledge lesson. The texts and their order are the ones
    /// the footage shows (Musketeer 60 at 279.5 s, 61 with the choice at 287–301 s, 63 twice at 350–357 s); the Health
    /// Official (62) does not appear in the first 20 minutes of the longplay.
    /// </summary>
    private async System.Threading.Tasks.Task Scenes(FieldHost host)
    {
        var world = host.World;
        Talk(host, 60, [], "Lately, we've been moved");
        // Musketeer 61: the choice's two answers.
        Talk(host, 61, [0], "Why does our troop", "1. Well, they do know about ruins.", "Now you're talking!");
        Talk(host, 61, [1], "Why does our troop", "1. Well, they do know about ruins.", "Forget it! Forget it!");
        // The Health Official rests the party (party.rest) under a screen flash.
        var ashley = world.Characters[0];
        // The prologue has not set her stats yet: the footage's first battle shows 80 HP (534 s).
        ashley.MaxHp = 80; ashley.Hp = 1;
        bool flashed = false;
        host.Framed += Flash;
        void Flash() => flashed |= host.FadeRunning;
        Talk(host, 62, [], "It's important to carry out", "Don't overdo it.");
        host.Framed -= Flash;
        Expect(ashley.Hp == ashley.MaxHp && ashley.MaxHp > 1 && flashed, $"the Health Official's rest restores Ashley's HP ({ashley.Hp}/{ashley.MaxHp}) under a flash ({flashed})");
        GD.Print($"SCENE_REST: the Health Official's rest: Ashley's HP {ashley.Hp}/{ashley.MaxHp}, the screen flashed");
        // Musketeer 63 steps through his news with var[32], then repeats the last.
        world.Variables[32] = 0;
        Talk(host, 63, [], "This information just in");
        Talk(host, 63, [], "The suspects are originally");
        Talk(host, 63, [], "Hasn't the number of monsters");
        Talk(host, 63, [], "Hasn't the number of monsters");
        Expect(world.Variables[32] == 2, $"Musketeer 63's var[32] stops at 2 ({world.Variables[32]})");
        await Ledge(host);
    }

    /// <summary>
    /// The ledge lesson (entry 137), where the footage shows it (longplay 494.5–507 s): field 13's middle platform, 32
    /// units above the floor round it. Field 7 has no edge the player reaches in the footage (its upper ring has railings;
    /// the drops the room's collision offers are on the braziers' pedestals, which the leader should not climb), so the
    /// lesson is driven where retail first teaches it; the watch (task 13) the ruins' entry 0 started runs on. Footage:
    /// the frame after the leader stops at the edge the camera closes in (pitch 512, a yaw from the leader's facing,
    /// distance 384), the next the box appears with its first line; the leader stays at the edge while the narration is
    /// up; 4 game frames after its last page the camera is back, the leader turns and walks away from the edge for 16
    /// game frames and stands 8 turned back towards it, then the player has control.
    /// </summary>
    private async System.Threading.Tasks.Task Ledge(FieldHost host)
    {
        var world = host.World;
        var leader = world.Leader;
        // Field 13, where the footage's lesson happens: entry 14 (a way into it, record 14's area) walks the leader out
        // and enters it at (96, 0, 144); the leader is then put on its middle platform (y -32) beside the fallen
        // Musketeer's place (record 68 at (240, -32, 128)), as in the footage.
        int loaded = -1;
        host.FieldLoaded += field => loaded = field;
        world.RequestEvent(14, -1, -1);
        host.PadOverride = FieldPad.None;
        for (int i = 0; i < 60 * 10 && (loaded != 13 || !host.HasControl); i++)
        {
            host.Frame();
            if (host.Fault != null) throw new InvalidOperationException($"the field faulted: {host.Fault.Message}");
            if (host.Battle is { } battle) throw new InvalidOperationException($"BATTLE_STOP: {battle.Description}");
        }
        host.PadOverride = null;
        Expect(loaded == 13 && host.HasControl && world.Overlay.FindTask(13) >= 0 && world.Flags[1015] == 0,
            $"entry 14 leads into field 13 (loaded {loaded}), where the watch runs and the player has control ({host.HasControl}, watch {world.Overlay.FindTask(13)})");
        leader.Position.Set(240 << 8, -32 << 8, 128 << 8);
        Walk(host, FieldPad.None, 1);
        host.PadOverride = new FieldPad(8, false, false);
        long stopped = -1, oops = -1, started = -1, camera = -1, page = -1;
        int lastZ0 = leader.Position.Z;
        (int X, int Y, int Z) edge = default;
        for (int i = 0; i < 600 && page < 0; i++)
        {
            host.Frame();
            if (host.Fault != null) throw new InvalidOperationException($"the field faulted: {host.Fault.Message}");
            if (host.Battle is { } battle) throw new InvalidOperationException($"BATTLE_STOP: {battle.Description}");
            if (host.Frames % 2 != 0) continue;
            if (stopped < 0 && leader.Position.Z == lastZ0 && host.HasControl) { stopped = host.Frames; edge = (leader.Position.X, leader.Position.Y, leader.Position.Z); }
            lastZ0 = leader.Position.Z;
            if (oops < 0 && world.LeaderState.Oops != 0) oops = host.Frames;
            if (started < 0 && host.Runtime.Status(137) != FlowStatus.Idle) started = host.Frames;
            if (camera < 0 && world.Camera.DistanceApplied == 384) camera = host.Frames;
            if (page < 0 && host.Messages.PageShown == 0) page = host.Frames;
        }
        host.PadOverride = null;
        await Save(host, "control_ledge");
        GD.Print($"SCENE_LEDGE: the leader stops at ({edge.X >> 8}, {edge.Y >> 8}, {edge.Z >> 8}) facing {world.LeaderState.OopsFacing} at frame {stopped}, oops at {oops}; "
            + $"entry 137 at {started}, camera {world.Camera.PitchApplied}/{world.Camera.YawApplied}/{world.Camera.DistanceApplied} at {camera}, the box with its first line at {page}");
        Expect(stopped > 0 && oops == stopped && world.LeaderState.OopsFacing == 8, "the leader stops at the edge in the oops state, facing its walk (field word +0x5E)");
        Expect(started == oops + 2 && camera == started, "the next game frame the lesson starts and the camera closes in");
        Expect(page == camera + FieldMessage.InstantDelay && host.Messages.Window == new Rect2I(20, 163, 280, 69),
            $"one game frame later the box appears at the screen's bottom with its first line (page at {page}, window {host.Messages.Window})");
        Expect(world.Camera.PitchApplied == 512 && world.Camera.YawApplied == ((2560 - 256 * world.LeaderState.OopsFacing) & 4095) && world.Camera.DistanceApplied == 384, "the lesson's camera: pitch 512, distance 384, the yaw +0x03EEC computes from the facing");
        // Answer the narration; the leader pushes at the edge without leaving it.
        host.PadOverride = FieldPad.None;
        long awaiting = -1, closed = -1, back = -1, walking = -1, walked = -1, control = -1;
        int texts = 0, moves = 0, lastX = edge.X;
        int lastZ = edge.Z;
        for (int i = 0; i < 60 * 30 && control < 0; i++)
        {
            host.Frame();
            if (host.Fault != null) throw new InvalidOperationException($"the field faulted: {host.Fault.Message}");
            if (host.Battle is { } battle) throw new InvalidOperationException($"BATTLE_STOP: {battle.Description}");
            if (host.Messages.AwaitingButton)
            {
                if (awaiting < 0) awaiting = host.Frames;
                else if (host.Frames - awaiting >= 60) { host.Messages.Press(Cross); awaiting = -1; texts++; if (host.Messages.Phase != MessagePhase.Open) closed = host.Frames; }
                continue;
            }
            awaiting = -1;
            if (closed < 0) Expect(leader.Position.X == edge.X && leader.Position.Z == edge.Z, "the leader stays at the edge while the narration is up");
            if (closed < 0 || host.Frames % 2 != 0) continue;
            if (back < 0 && world.Camera.DistanceApplied == 512) back = host.Frames;
            if (leader.Position.X != lastX || leader.Position.Z != lastZ) { moves++; if (walking < 0) walking = host.Frames; walked = host.Frames; }
            lastX = leader.Position.X; lastZ = leader.Position.Z;
            if (host.HasControl) control = host.Frames;
        }
        host.PadOverride = null;
        GD.Print($"SCENE_LEDGE: {texts} pages; the box goes at {closed}, the camera is back at {back}, the leader walks away {walking}–{walked} to "
            + $"({leader.Position.X >> 8}, {leader.Position.Y >> 8}, {leader.Position.Z >> 8}) and faces {leader.Facing}; control at {control}; flag 1015 {world.Flags[1015]}");
        Expect(texts == 3 && back == closed + 8 && world.Camera.PitchApplied == 512 && world.Camera.YawApplied == 0, $"three pages, and the camera is back 4 game frames after the box goes ({back - closed})");
        // 16 ticks of the list; the first turns her round (LeaderMovement: a half turn goes halfway, sideways or not at all where that is blocked), as the footage's Ashley turns before she walks.
        Expect(moves is 15 or 16 && walked - walking == 2 * (moves - 1) && leader.Position.Z - edge.Z > 40, $"the leader turns, then walks away from the edge for the rest of 16 game frames ({moves})");
        Expect(control - walked >= 2 * 8 && leader.Facing is { Kind: ActorFacingKind.Direction, Direction: 8 }, "then stands turned back towards it until the player has control");
        Expect(world.Flags[1015] == 1 && world.Overlay.FindTask(13) < 0, "flag 1015 is set and the watch has ended");
        // A second oops is not taught again.
        leader.Position.Set(240 << 8, -32 << 8, 128 << 8);
        host.PadOverride = new FieldPad(8, false, false);
        for (int i = 0; i < 120; i++) host.Frame();
        host.PadOverride = null;
        Expect(world.LeaderState.Oops != 0 && host.Runtime.Status(137) is FlowStatus.Complete or FlowStatus.Cancelled && host.HasControl, "a second oops does not start the lesson");
        GD.Print("SCENE_LEDGE_OK: the lesson's timing, its camera and the leader's input match the footage; a second oops is not taught again");
    }

    /// <summary>Game frames (two 60 Hz frames each) with the pad held.</summary>
    internal static void Walk(FieldHost host, FieldPad pad, int gameFrames)
    {
        host.PadOverride = pad;
        for (int i = 0; i < 2 * gameFrames; i++)
        {
            host.Frame();
            if (host.Fault != null) throw new InvalidOperationException($"the field faulted: {host.Fault.Message}");
            if (host.Battle is { } battle) throw new InvalidOperationException($"BATTLE_STOP: {battle.Description}");
        }
        host.PadOverride = null;
    }

    /// <summary>Answers each window after a second until the player has control again (or 30 s).</summary>
    internal static void AnswerWindows(FieldHost host)
    {
        host.PadOverride = FieldPad.None;
        long awaiting = -1;
        for (int i = 0; i < 60 * 30 && !host.HasControl && host.Fault == null; i++)
        {
            host.Frame();
            if (host.Messages.AwaitingButton) { if (awaiting < 0) awaiting = host.Frames; else if (host.Frames - awaiting >= 60) { host.Messages.Press(Cross); awaiting = -1; } }
            else awaiting = -1;
        }
        host.PadOverride = null;
    }

    /// <summary>The prologue from CHARACTER SELECT to the first frame the player has control, every window answered.</summary>
    internal static void ToControl(FieldScene scene)
    {
        var host = scene.Host;
        host.PadOverride = FieldPad.None;
        long awaiting = -1, naming = -1;
        for (long i = 0; i < 60L * 300; i++)
        {
            host.Frame();
            scene.Driver.Advance();  // the sound driver keeps time with the game, as the scene ticks it
            if (host.Fault != null) throw new InvalidOperationException($"the prologue faulted at frame {host.Frames} in slot {host.Slot.Index}: {host.Fault.Message}");
            if (host.Slot.Index == 23 && host.HasControl) { host.PadOverride = null; return; }
            if (host.Messages.AwaitingButton) { if (awaiting < 0) awaiting = host.Frames; else if (host.Frames - awaiting >= 60) { host.Messages.Press(Cross); awaiting = -1; } }
            else awaiting = -1;
            if (scene.NameEntry.Shown && scene.NameEntry.Entry != null)
            {
                if (naming < 0) naming = host.Frames;
                else if (host.Frames - naming == 30) scene.NameEntry.Press(StartButton);
                else if (host.Frames - naming == 60) { scene.NameEntry.Press(Cross); naming = -1; }
            }
        }
        throw new InvalidOperationException($"the player never took control (slot {host.Slot.Index}, frame {host.Frames})");
    }

    /// <summary>
    /// The field at a 16:9 output: the 3D picture fills it, and the original 640 by 480 layout (sprites, windows) stands
    /// in a centred 4:3 area at 1.5 times its size; the picture of that area is still the 640 by 480 picture.
    /// </summary>
    private async System.Threading.Tasks.Task Widescreen(FieldHost host)
    {
        host.OutputSize = new Vector2I(1280, 720);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);  // the host lays the output out every display frame
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Expect(host.Screen.Size == new Vector2I(1280, 720) && host.ViewSize == new Vector2(1280, 720)
            && Mathf.IsEqualApprox(host.LayoutScale, 1.5f) && host.LayoutOrigin.IsEqualApprox(new Vector2(160, 0)),
            $"a 1280 by 720 output renders the field at its size with the layout 1.5 times in a centred 4:3 area ({host.Screen.Size}, {host.ViewSize}, {host.LayoutScale}, {host.LayoutOrigin})");
        if (_capture.Length > 0)
        {
            // Rendered frames come only on a display (a headless run renders nothing).
            for (int i = 0; i < 4; i++) { host.Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); }
            Expect(host.Picture().GetSize() == new Vector2I(640, 480), "the layout's picture is still 640 by 480");
            var image = host.Screen.GetTexture().GetImage();
            image.Convert(Image.Format.Rgba8);
            System.IO.Directory.CreateDirectory(_capture);
            image.SavePng(System.IO.Path.Combine(_capture, "control_widescreen.png"));
        }
        GD.Print("CONTROL_WIDESCREEN: the field fills a 1280 by 720 output, its layout 1.5 times in the centre");
        host.OutputSize = new Vector2I(640, 480);
    }

    private async System.Threading.Tasks.Task Save(FieldHost host, string name)
    {
        if (_capture.Length == 0) return;
        System.IO.Directory.CreateDirectory(_capture);
        for (int i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = host.Picture();
        image.Convert(Image.Format.Rgba8);
        string path = System.IO.Path.Combine(_capture, name + ".png");
        image.SavePng(path);
        GD.Print($"CONTROL_CAPTURE_OK: {path} at frame {host.Frames}");
    }
}
