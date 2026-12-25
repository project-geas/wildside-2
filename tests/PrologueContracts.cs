// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Scenes.Field;
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Plays each prologue (Ashley's slot 70, Brad's slot 24, Lilka's slot 1) from New Game as the game starts it, pressing
/// Cross on every message window a second after it waits and confirming the default names, until the player first has
/// control. A fault anywhere on the way (an unresolved native, a task handler with no behaviour, …) fails the check with
/// its slot, frame and message. Arguments: <c>--install-root=</c>; <c>--prologue=ashley|brad|lilka</c> plays one.
/// </summary>
public partial class PrologueContracts : Node
{
    private static readonly InputEventAction Cross = new() { Action = "ps_cross", Pressed = true }, StartButton = new() { Action = "ps_start", Pressed = true };

    /// <summary>The most game frames a prologue may take to give control (ten minutes).</summary>
    private const long FrameLimit = 60L * 600;

    private string _capture = "";

    public override void _Ready() => CallDeferred(MethodName.Run);

    private async void Run()
    {
        var content = GetNode<RetailContent>("/root/RetailContent");
        if (!content.Installed) { GD.PrintErr("PROLOGUE_CONTRACTS_FAILED: " + content.Failure); GetTree().Quit(1); return; }
        string only = "";
        foreach (string argument in OS.GetCmdlineUserArgs())
        {
            if (argument.StartsWith("--prologue=", StringComparison.Ordinal)) only = argument["--prologue=".Length..].ToLowerInvariant();
            else if (argument.StartsWith("--capture=", StringComparison.Ordinal)) _capture = argument["--capture=".Length..];
        }
        var failures = new List<string>();
        foreach (var character in new[] { Protagonist.Ashley, Protagonist.Brad, Protagonist.Lilka })
        {
            if (only.Length > 0 && !string.Equals(only, character.ToString(), StringComparison.OrdinalIgnoreCase)) continue;
            string? failure = await Play(content, character);
            if (failure != null) failures.Add(failure);
        }
        if (failures.Count > 0)
        {
            foreach (var failure in failures) GD.PrintErr("PROLOGUE_FAILED: " + failure);
            GetTree().Quit(1);
            return;
        }
        GD.Print("PROLOGUE_CONTRACTS_OK: every prologue plays from New Game to the player's control without a fault");
        GetTree().Quit(0);
    }

    /// <summary>Plays <paramref name="character"/>'s prologue; null when it reaches control, otherwise what stopped it.</summary>
    private async System.Threading.Tasks.Task<string?> Play(RetailContent content, Protagonist character)
    {
        var start = content.Prologues[(int)character];
        var scene = new FieldScene();
        AddChild(scene);
        try
        {
            var host = scene.Host;
            host.Manual = true;
            host.OutputSize = new Vector2I(640, 480);
            scene.Begin(start);
            host.PadOverride = FieldPad.None;
            long awaiting = -1, naming = -1;
            int roomFrames = 0, roomAge = 0, still = 0, roomStill = 0, roomDistance = 0, roomDistanceRoom = -1;
            bool restCaptured = false, roomCaptured = false, roomMoved = false;
            short restPitch = 0, restYaw = 0, restDistance = 0;
            int restX = 0, restY = 0, restZ = 0;
            bool nameCaptured = false;
            bool chaseCaptured = false;
            string prefix = character.ToString().ToLowerInvariant();
            var slots = new List<int>();
            bool trace = OS.GetCmdlineUserArgs().Contains("--trace-leader");
            for (long i = 0; i < FrameLimit; i++)
            {
                host.Frame();
                scene.Driver.Advance();
                if (host.Slot is { } slot && (slots.Count == 0 || slots[^1] != slot.Index)) slots.Add(slot.Index);
                if (trace && (host.Frames % 30 == 0 || host.LeaderStep != null) && scene.Room.Room is { } traced && host.Slot?.Index == 25)
                    GD.Print($"PROLOGUE_TRACE: frame {host.Frames} slot {host.Slot?.Index} field {traced.Index} leader ({host.World.Leader.Position.X >> 8}, {host.World.Leader.Position.Y >> 8}, {host.World.Leader.Position.Z >> 8}) facing {host.Movement.Facing} control {host.HasControl}; solids {string.Join(" ", System.Linq.Enumerable.Select(scene.Room.Room?.Collision?.Solids ?? [], b => $"({b.X},{b.Z} {b.Base}..{b.Top})"))}; step {host.LeaderStep}; dash mode {host.World.Dash.Mode} dir {host.World.Dash.Direction} len {host.World.Dash.Length} speed {host.World.Dash.Speed} blocked {host.Movement.Blocked} oops {host.Movement.Oops} flags971 {host.World.Flags[971]} flags1015 {host.World.Flags[1015]} air {host.World.LeaderState.Air} yaw {host.World.Camera.YawApplied}/{host.World.Camera.YawTarget}; {host.ControlBlockers}");
                if (_capture.Length > 0 && scene.Room.Room is { } room)
                {
                    // The camera's own state, and whether it has come to rest: the applied values stop
                    // changing when the camera has arrived. Each count is its own, so a new room starts
                    // them again.
                    var camp = host.World.Camera;
                    bool atRest = camp.PitchApplied == restPitch && camp.YawApplied == restYaw && camp.DistanceApplied == restDistance
                        && camp.FocusApplied.X == restX && camp.FocusApplied.Y == restY && camp.FocusApplied.Z == restZ;
                    restPitch = camp.PitchApplied; restYaw = camp.YawApplied; restDistance = camp.DistanceApplied;
                    restX = camp.FocusApplied.X; restY = camp.FocusApplied.Y; restZ = camp.FocusApplied.Z;
                    if (room.Index != roomDistanceRoom)
                    {
                        // A new room: the camera's distance as the room was entered, and the counts again.
                        roomDistanceRoom = room.Index; roomDistance = camp.DistanceApplied; roomMoved = false;
                        roomStill = 0; still = 0; roomAge = 0; roomFrames = 0;
                        roomCaptured = false; restCaptured = false;
                    }
                    else
                    {
                        still = atRest ? still + 1 : 0;
                        roomStill = atRest ? roomStill + 1 : 0;
                        if (camp.DistanceApplied != roomDistance) roomMoved = true;
                        roomFrames++;
                        roomAge++;
                    }
                    // The room's own picture as the footage holds it: the place card (the game's own,
                    // started as the room is entered) covers the room's middle until it has wiped away,
                    // the dialogue box is drawn over the room's lower half after that, and the camera
                    // eases from the previous room's into this one over a hundred frames or so. The
                    // footage's room holds none of the three, so the room is taken at the first frame
                    // where the card has gone, the box has not begun to open and the camera stands at
                    // its target (the retail's own cam_is_settled).
                    if (host.World.Overlay.NameCard.Phase >= 2 && host.Messages.Phase == MessagePhase.Closed
                        && roomStill >= 30 && host.World.Camera.Moving() == 0 && roomMoved && !roomCaptured)
                    {
                        roomCaptured = true;
                        await Save(host, $"{prefix}_slot{host.Slot?.Index}_field{room.Index}");
                        // The room's own picture as the footage holds it, without the line up that follows: the
                        // Brad prologue's opening (the longplay 1849.5 s) is the room before its line up is
                        // drawn over it.
                        await Save(host, $"{prefix}_slot{host.Slot?.Index}_field{room.Index}_open");
                    }
                    // The Brad prologue's chase (field 58): the room 600 frames into the first visit of it, the
                    // footage's own moment (longplay 1781 s), where Brad stands in the canyon and the camera has
                    // come to rest.
                    if (room.Index == 58 && roomFrames == 600 && host.Slot?.Index == 24 && !chaseCaptured)
                    {
                        chaseCaptured = true;
                        await Save(host, $"{prefix}_slot{host.Slot?.Index}_field{room.Index}_f600");
                    }
                    // The room once more, when it has come to rest with its line up. The camp is the case
                    // that needs it: its camera eases from the truck's into the camp's over 190 frames, so
                    // the picture 120 frames into the room is still fading in with the camera in motion,
                    // while the footage's camp is the still picture the camera comes to rest at (253.3 s).
                    if (!restCaptured && still >= 5 && roomAge >= 120 && host.Messages.Phase == MessagePhase.Open)
                    {
                        restCaptured = true;
                        await Save(host, $"{prefix}_slot{host.Slot?.Index}_field{room.Index}_rest");
                    }
                }
                if (host.Fault != null)
                    return $"{character} (slot {start.Slot}): fault at frame {host.Frames} in slot {host.Slot?.Index} after slots {string.Join(" ", slots)}: {host.Fault.Message}";
                if (host.HasControl)
                {
                    if (_capture.Length > 0) await Save(host, $"{prefix}_control_slot{host.Slot?.Index}_field{scene.Room.Room?.Index}");
                    GD.Print($"PROLOGUE_{character.ToString().ToUpperInvariant()}: control at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}, after slots {string.Join(" ", slots)}; leader at ({host.World.Leader.Position.X >> 8}, {host.World.Leader.Position.Y >> 8}, {host.World.Leader.Position.Z >> 8}) facing {host.Movement.Facing}");
                    return null;
                }
                if (host.Messages.AwaitingButton) { if (awaiting < 0) awaiting = host.Frames; else if (host.Frames - awaiting >= 60) { host.Messages.Press(Cross); awaiting = -1; } }
                else awaiting = -1;
                if (scene.NameEntry.Shown && scene.NameEntry.Entry != null)
                {
                    if (naming < 0) naming = host.Frames;
                    else if (host.Frames - naming == 20 && _capture.Length > 0 && !nameCaptured) { nameCaptured = true; await Save(host, $"{prefix}_name_entry"); }
                    else if (host.Frames - naming == 30) scene.NameEntry.Press(StartButton);
                    else if (host.Frames - naming == 60) { scene.NameEntry.Press(Cross); naming = -1; }
                }
            }
            return $"{character} (slot {start.Slot}): no control after {FrameLimit} frames (slot {host.Slot?.Index}, frame {host.Frames}, slots {string.Join(" ", slots)})";
        }
        catch (Exception error)
        {
            return $"{character} (slot {start.Slot}): {error.GetType().Name}: {error.Message}";
        }
        finally
        {
            RemoveChild(scene);
            scene.QueueFree();
        }
    }

    private async System.Threading.Tasks.Task Save(FieldHost host, string name)
    {
        System.IO.Directory.CreateDirectory(_capture);
        for (int i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = host.Picture();
        if (host.Screen.UseHdr2D)
        {
            image.Convert(Image.Format.Rgbaf);
            for (int y = 0; y < image.GetHeight(); y++)
                for (int x = 0; x < image.GetWidth(); x++) image.SetPixel(x, y, image.GetPixel(x, y).LinearToSrgb());
        }
        image.Convert(Image.Format.Rgba8);
        string path = System.IO.Path.Combine(_capture, name + ".png");
        image.SavePng(path);
        GD.Print($"PROLOGUE_CAPTURE_OK: {path} at frame {host.Frames}");
    }
}
