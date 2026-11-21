// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Scenes.Title;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Drives the title sequence with pad input: Start skips the opening movie; PUSH START BUTTON blinks; Start opens the
/// menu; Up and Down move through NEW GAME, CONTINUE and SETTINGS and wrap; SETTINGS opens the settings window; NEW GAME
/// shows its notice; Circle returns to PUSH START BUTTON. Arguments: <c>--install-root=</c>; <c>--capture=DIR</c>
/// saves each screen (on a rendering display). Run with <c>--fixed-fps 60</c>.
/// </summary>
public partial class TitleContracts : Node
{
    private TitleSequence _title = null!;
    private IEnumerator<int>? _steps;
    private int _wait;
    private string _capture = "";

    public override void _Ready()
    {
        foreach (string argument in OS.GetCmdlineUserArgs())
            if (argument.StartsWith("--capture=", StringComparison.Ordinal)) _capture = argument["--capture=".Length..];
        var content = GetNode<RetailContent>("/root/RetailContent");
        if (!content.Installed) { Fail(content.Failure); return; }
        _title = GD.Load<PackedScene>("res://scenes/title/title.tscn").Instantiate<TitleSequence>();
        AddChild(_title);
        _steps = Steps().GetEnumerator();
    }

    private void Fail(string message)
    {
        GD.PrintErr("TITLE_CONTRACTS_FAILED: " + message);
        SetProcess(false);
        GetTree().Quit(1);
    }

    private static void Press(string action) => Input.ParseInputEvent(new InputEventAction { Action = action, Pressed = true });
    private static void Release(string action) => Input.ParseInputEvent(new InputEventAction { Action = action, Pressed = false });

    private void Expect(bool condition, string what)
    {
        if (!condition) throw new InvalidOperationException(what);
    }

    private void Capture(string name)
    {
        if (_capture.Length == 0) return;
        System.IO.Directory.CreateDirectory(_capture);
        GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_capture, name + ".png"));
    }

    /// <summary>Each yield waits that many frames; a button press is held one frame.</summary>
    private IEnumerable<int> Steps()
    {
        yield return 90;
        Expect(_title.Screen == "opening" && _title.Movie.IsPlaying(), "the opening movie plays first");
        Capture("1_opening");
        Press("ps_start"); yield return 1; Release("ps_start"); yield return 2;
        Expect(_title.Screen == "press_start" && !_title.Movie.IsPlaying(), "Start skips the movie to PUSH START BUTTON");
        Capture("2_press_start");
        bool shown = false, hidden = false;
        for (int i = 0; i < 80; i++) { shown |= _title.PushStartShown; hidden |= !_title.PushStartShown; yield return 1; }
        Expect(shown && hidden, "PUSH START BUTTON blinks");
        Press("ps_start"); yield return 1; Release("ps_start"); yield return 2;
        Expect(_title.Screen == "menu" && _title.SelectedItem == 0 && !_title.PushStartShown, "Start opens the menu on NEW GAME");
        Capture("3_menu");
        foreach (var (action, expected) in new[] { ("ps_down", 1), ("ps_down", 2), ("ps_down", 0), ("ps_up", 2) })
        {
            Press(action); yield return 1; Release(action); yield return 2;
            Expect(_title.SelectedItem == expected, $"{action} selects item {expected}, not {_title.SelectedItem}");
        }
        Capture("4_menu_settings");
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 10;
        Expect(_title.SettingsOpen, "SETTINGS opens the settings window");
        Capture("5_settings");
        _title.Settings.Hide(); yield return 2;
        Expect(!_title.SettingsOpen && _title.Screen == "menu", "closing settings returns to the menu");
        Press("ps_down"); yield return 1; Release("ps_down"); yield return 2;
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 2;
        Expect(_title.Notice.StartsWith("NEW GAME", StringComparison.Ordinal), "NEW GAME shows its notice");
        Press("ps_circle"); yield return 1; Release("ps_circle"); yield return 2;
        Expect(_title.Screen == "press_start", "Circle returns to PUSH START BUTTON");
        GD.Print("TITLE_CONTRACTS_OK: movie skip, blinking PUSH START BUTTON, menu movement and wrap, settings window, NEW GAME notice and return");
        SetProcess(false);
        GetTree().Quit(0);
    }

    public override void _Process(double delta)
    {
        if (_steps == null || --_wait > 0) return;
        try
        {
            if (_steps.MoveNext()) _wait = _steps.Current;
        }
        catch (Exception error) { Fail(error.Message); }
    }
}
