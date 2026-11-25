// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Linq;
using Godot;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;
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
            await Save(host, "control_walk");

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

            // Touch: walking down the entrance's corridor enters record 1's area; its program turns Ashley back.
            leader.Position.Set(288 << 8, -16 << 8, 96 << 8);
            Walk(host, FieldPad.None, 1);
            host.PadOverride = new FieldPad(8, false, false);
            for (int i = 0; i < 60 * 3 && host.LastTouch == null; i++) host.Frame();
            host.PadOverride = null;
            Expect(host.LastTouch == 1, $"walking down the corridor enters record 1's area (touched {host.LastTouch}, leader z {leader.Position.Z >> 8})");
            GD.Print($"CONTROL_TOUCH: record 1's area entered at z {leader.Position.Z >> 8}");
            for (int i = 0; i < 60 * 3 && host.Messages.Phase != MessagePhase.Open; i++) host.Frame();
            Expect(host.Fault == null && host.Messages.Phase == MessagePhase.Open, "record 1's program opens Ashley's refusal");
            AnswerWindows(host);
            Expect(host.Fault == null, $"record 1's program runs to its end ({host.Fault?.Message ?? "no fault"})");
            GD.Print($"CONTROL_CONTRACTS_OK: {_checks} checks; field 7 under the pad: walking, the dash, the walls, a Musketeer's talk and the corridor's touch area");
            GetTree().Quit(0);
        }
        catch (Exception error)
        {
            GD.PrintErr("CONTROL_CONTRACTS_FAILED: " + error);
            GetTree().Quit(1);
        }
    }

    /// <summary>Game frames (two 60 Hz frames each) with the pad held.</summary>
    internal static void Walk(FieldHost host, FieldPad pad, int gameFrames)
    {
        host.PadOverride = pad;
        for (int i = 0; i < 2 * gameFrames; i++)
        {
            host.Frame();
            if (host.Fault != null) throw new InvalidOperationException($"the field faulted: {host.Fault.Message}");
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

    private async System.Threading.Tasks.Task Save(FieldHost host, string name)
    {
        if (_capture.Length == 0) return;
        System.IO.Directory.CreateDirectory(_capture);
        for (int i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = host.Screen.GetTexture().GetImage();
        image.Convert(Image.Format.Rgba8);
        string path = System.IO.Path.Combine(_capture, name + ".png");
        image.SavePng(path);
        GD.Print($"CONTROL_CAPTURE_OK: {path} at frame {host.Frames}");
    }
}
