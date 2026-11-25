// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Scenes.Field;
using Wol.Games.Wild2.Scenes.Startup;
using Wol.Games.Wild2.Scenes.Title;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// The game's own way into Ashley's prologue: the title opens through the engine's scene manager as the startup scene
/// opens it, Ashley is chosen, and after 1600 frames of her prologue the window (not the field's own picture) must show
/// it. Run on a display (gamescope); arguments: <c>--install-root=</c>, <c>--capture=DIR</c>.
/// </summary>
public partial class GameStartContracts : Node
{
    private string _capture = "";
    private int _frame, _fieldFrame = -1;
    private TitleSequence? _title;
    private FieldScene? _field;

    public override void _Ready()
    {
        foreach (string argument in OS.GetCmdlineUserArgs())
            if (argument.StartsWith("--capture=", StringComparison.Ordinal)) _capture = argument["--capture=".Length..];
        if (!GetNode<RetailContent>("/root/RetailContent").Installed) { Finish(false, "not installed"); return; }
        // The check stays beside the scenes: the scene manager replaces the current scene, which this node is at start.
        GetTree().CurrentScene = null;
        _ = GetNode<Wol.Engine.SceneManager>("/root/SceneManager").ChangeScene(Startup.TitleScene);
    }

    public override void _Process(double delta)
    {
        _frame++;
        if (_title == null && GetTree().CurrentScene is TitleSequence title)
        {
            _title = title;
            _title.FieldStarted += field =>
            {
                _field = field; _fieldFrame = _frame;
                field.Host.FieldLoaded += loaded => GD.Print($"GAME_START: field {loaded} loaded at field frame {field.Host.Frames}");
            };
            _title.OpenCharacterSelect(GetNode<RetailContent>("/root/RetailContent").Prologues);
            GD.Print($"GAME_START: the title is the scene manager's scene at frame {_frame}");
            return;
        }
        if (_title != null && _field == null && _frame % 60 == 30)
        {
            Input.ParseInputEvent(new InputEventAction { Action = "ps_cross", Pressed = true });
            CallDeferred(MethodName.ReleaseCross);
        }
        if (_field != null && (_frame - _fieldFrame) % 100 == 0 && _frame - _fieldFrame <= 1600)
            GD.Print($"GAME_START: +{_frame - _fieldFrame}: room {_field.Room.Room?.Index.ToString() ?? "none"}, slot {_field.Host.Slot?.Index}, host frames {_field.Host.Frames}, fault {_field.Host.Fault?.Message ?? "none"}");
        if (_field != null && _capture.Length > 0 && (_frame - _fieldFrame) is 300 or 700 or 1100)
        {
            var shot = GetViewport().GetTexture().GetImage();
            shot.Convert(Image.Format.Rgba8);
            System.IO.Directory.CreateDirectory(_capture);
            shot.SavePng(System.IO.Path.Combine(_capture, $"game_start_{_frame - _fieldFrame}.png"));
            var room = _field.Room.Room;
            var cam = _field.Host.World.Camera;
            GD.Print($"GAME_START: frame {_frame - _fieldFrame}: field {room?.Index}, mesh {room?.Mesh?.Primitives.Count}, camera pitch {cam.PitchApplied} yaw {cam.YawApplied} distance {cam.DistanceApplied} focus ({cam.FocusApplied.X >> 8},{cam.FocusApplied.Y >> 8},{cam.FocusApplied.Z >> 8}), " +
                $"actors {_field.Host.World.Actors.Count}, leader ({_field.Host.World.Leader.Position.X >> 8},{_field.Host.World.Leader.Position.Y >> 8},{_field.Host.World.Leader.Position.Z >> 8}), transition {_field.Host.TransitionLevel}, fade {_field.Host.FadeCommand?.Blend} {_field.Host.FadeColour}");
        }
        if (_field != null && _frame - _fieldFrame == 1600)
        {
            var image = GetViewport().GetTexture().GetImage();
            image.Convert(Image.Format.Rgba8);
            var data = image.GetData();
            int brightest = 0;
            for (int i = 0; i < data.Length; i += 4) brightest = Math.Max(brightest, Math.Max(data[i], Math.Max(data[i + 1], data[i + 2])));
            if (_capture.Length > 0) { System.IO.Directory.CreateDirectory(_capture); image.SavePng(System.IO.Path.Combine(_capture, "game_start_ashley.png")); }
            GD.Print($"GAME_START: field slot {_field.Host.Slot?.Index}, frame {_field.Host.Frames}, fault {_field.Host.Fault?.Message ?? "none"}, " +
                $"scene {GetTree().CurrentScene?.Name}, field rect {_field.GetGlobalRect()}, brightest {brightest}");
            if (_field.Host.Fault != null) GD.Print("GAME_START_FAULT: " + _field.Host.Fault);
            Finish(brightest >= 40 && _field.Host.Fault == null, $"the window shows Ashley's prologue (brightest {brightest})");
        }
        if (_frame > 60 * 120) Finish(false, "the prologue never started");
    }

    private void ReleaseCross() => Input.ParseInputEvent(new InputEventAction { Action = "ps_cross", Pressed = false });

    private void Finish(bool ok, string what)
    {
        GD.Print(ok ? "GAME_START_OK: " + what : "GAME_START_FAILED: " + what);
        SetProcess(false);
        GetTree().Quit(ok ? 0 : 1);
    }
}
