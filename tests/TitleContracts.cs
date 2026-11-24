// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Scenes.Title;
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Drives the title sequence with pad input: the title comes first and PUSH START BUTTON blinks 30 frames on, 30 off;
/// Start opens the start menu on Load with its message; Left and Right move through Load, New Game, MEMORY CARD
/// Management and Settings and wrap; Settings opens the settings window; New Game asks its question, where No returns
/// to the menu; Circle returns to PUSH START BUTTON; Yes plays the opening movie, which Start skips to CHARACTER SELECT
/// (<see cref="ChooseEach"/>).
/// Arguments: <c>--install-root=</c>; <c>--capture=DIR</c> saves each screen (on a rendering display). Run with
/// <c>--fixed-fps 60</c>.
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
        // The window renders 2D in HDR: its picture is linear, so it is turned back into sRGB before saving.
        var image = GetViewport().GetTexture().GetImage();
        if (GetViewport().UseHdr2D)
        {
            image.Convert(Image.Format.Rgbaf);
            for (int y = 0; y < image.GetHeight(); y++)
                for (int x = 0; x < image.GetWidth(); x++) image.SetPixel(x, y, image.GetPixel(x, y).LinearToSrgb());
        }
        image.Convert(Image.Format.Rgba8);
        image.SavePng(System.IO.Path.Combine(_capture, name + ".png"));
    }

    /// <summary>Each yield waits that many frames; a button press is held one frame.</summary>
    private IEnumerable<int> Steps()
    {
        yield return 2;
        Expect(_title.Screen == "press_start" && !_title.Movie.IsPlaying(), "the title comes first, without the movie");
        Capture("1_press_start");
        var runs = new List<int>();
        bool last = _title.PushStartShown;
        int run = 0;
        for (int i = 0; i < 150; i++)
        {
            yield return 1;
            if (_title.PushStartShown == last) { run++; continue; }
            runs.Add(run + 1); last = _title.PushStartShown; run = 0;
        }
        Expect(runs.Count >= 3 && runs.GetRange(1, runs.Count - 1).TrueForAll(length => length == 30),
            "PUSH START BUTTON blinks 30 frames on and 30 off: " + string.Join(",", runs));
        Press("ps_start"); yield return 1; Release("ps_start"); yield return 2;
        var menu = _title.Menu;
        Expect(_title.Screen == "menu" && menu.Selected == StartMenu.Item.Load && menu.Message.Length > 0,
            "Start opens the menu on Load, with its message");
        Capture("2_menu_load");
        foreach (var (action, expected) in new[] { ("ps_right", StartMenu.Item.NewGame), ("ps_right", StartMenu.Item.MemoryCard),
                     ("ps_right", StartMenu.Item.Settings), ("ps_right", StartMenu.Item.Load), ("ps_left", StartMenu.Item.Settings) })
        {
            Press(action); yield return 1; Release(action); yield return 2;
            Expect(menu.Selected == expected, $"{action} selects {expected}, not {menu.Selected}");
        }
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 10;
        Expect(_title.SettingsOpen, "Settings opens the settings window");
        Capture("3_settings");
        _title.Settings.Hide(); yield return 2;
        Expect(!_title.SettingsOpen && _title.Screen == "menu", "closing settings returns to the menu");
        Press("ps_left"); yield return 1; Release("ps_left"); yield return 2;
        Press("ps_left"); yield return 1; Release("ps_left"); yield return 2;
        Expect(menu.Selected == StartMenu.Item.NewGame && menu.Message.Length == 0, "New Game is selected, with no message");
        Capture("4_menu_new_game");
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 2;
        Expect(menu.Confirming && menu.ConfirmChoice == 0, "New Game asks its question, on Yes");
        Capture("5_confirm");
        Press("ps_down"); yield return 1; Release("ps_down"); yield return 2;
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 2;
        Expect(!menu.Confirming && _title.Screen == "menu", "No returns to the menu");
        Press("ps_circle"); yield return 1; Release("ps_circle"); yield return 2;
        Expect(_title.Screen == "press_start", "Circle returns to PUSH START BUTTON");
        Press("ps_start"); yield return 1; Release("ps_start"); yield return 2;
        Press("ps_right"); yield return 1; Release("ps_right"); yield return 2;
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 2;
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 90;
        Expect(_title.Screen == "opening" && _title.Movie.IsPlaying(), "Yes plays the opening movie");
        Capture("6_opening");
        Press("ps_start"); yield return 1; Release("ps_start"); yield return 2;
        Expect(_title.Screen == "character_select" && !_title.Movie.IsPlaying() && _title.Select.Current == CharacterSelect.Phase.Waiting,
            "Start skips the movie to CHARACTER SELECT, which waits on black");
        foreach (var step in ChooseEach()) yield return step;
        GD.Print("TITLE_CONTRACTS_OK: title first, 30-frame PUSH START BUTTON blink, start menu movement and wrap, settings window, " +
            "new game question, movie and skip, character select ring, choice of Ashley, Brad and Lilka and their prologue starts");
        SetProcess(false);
        GetTree().Quit(0);
    }

    /// <summary>
    /// CHARACTER SELECT: the pictures and starts decode; it waits 60 frames and fades in over 32 on Ashley, with Brad
    /// to the left and Lilka to the right; input waits for the fade; Right brings Lilka forward in 12 frames and input
    /// is ignored while the ring turns; Left brings Ashley back and then Brad; Cross on Brad starts his prologue
    /// (slot 24) after 64 frames. Then the screen is reopened (as after a prologue) to choose Ashley (slot 70) and
    /// Lilka (slot 1), and on the two characters left once Ashley's prologue has started.
    /// </summary>
    private IEnumerable<int> ChooseEach()
    {
        var content = GetNode<RetailContent>("/root/RetailContent");
        var art = content.CharacterSelect;
        Expect(art.Background.Width == 320 && art.Background.Height == 224 && art.Cards.Count == 3
            && art.Cards[0].Width == 110 && art.Cards[0].Height == 160, "the character select pictures decode at 320x224 and 110x160");
        var starts = content.Prologues;
        Expect(starts.Count == 3 && starts[0].Slot == 70 && starts[1].Slot == 24 && starts[2].Slot == 1,
            "the prologue starts name slots 70, 24 and 1: " + string.Join(",", starts));
        var select = _title.Select;
        yield return CharacterSelect.WaitFrames - 4;
        Expect(select.Current == CharacterSelect.Phase.Waiting, "the screen waits on black " + CharacterSelect.WaitFrames + " frames");
        yield return 4 + CharacterSelect.FadeInFrames / 2;
        Expect(select.Current == CharacterSelect.Phase.FadingIn, "then fades in");
        Capture("7_select_fading_in");
        Press("ps_right"); yield return 1; Release("ps_right");
        yield return CharacterSelect.FadeInFrames / 2 + 2;
        Expect(select.Current == CharacterSelect.Phase.Choosing && select.Front.Character == Protagonist.Ashley,
            "input waits for the fade; Ashley is in front");
        Capture("8_select_ashley");
        Press("ps_right"); yield return 1; Release("ps_right"); yield return 6;
        Expect(select.Current == CharacterSelect.Phase.Turning, "Right turns the ring");
        Capture("9_select_turning");
        Press("ps_left"); yield return 1; Release("ps_left");
        yield return CharacterSelect.TurnFrames;
        Expect(select.Current == CharacterSelect.Phase.Choosing && select.Front.Character == Protagonist.Lilka,
            "after 12 frames Lilka is in front; input while turning is ignored");
        Capture("10_select_lilka");
        foreach (var expected in new[] { Protagonist.Ashley, Protagonist.Brad })
        {
            Press("ps_left"); yield return 1; Release("ps_left"); yield return CharacterSelect.TurnFrames + 2;
            Expect(select.Front.Character == expected, $"Left brings {expected} forward, not {select.Front.Character}");
        }
        Capture("11_select_brad");
        PrologueStart? reported = null;
        _title.NewGameStarted += start => reported = start;
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return CharacterSelect.ConfirmFrames / 2;
        Expect(select.Current == CharacterSelect.Phase.Confirming && reported == null, "Cross chooses: the card comes forward and the screen fades");
        Capture("12_select_confirming");
        yield return CharacterSelect.ConfirmFrames / 2 + 2;
        Expect(_title.Screen == "started" && reported == _title.Started && reported is { Character: Protagonist.Brad, Slot: 24 },
            "after 64 frames Brad's prologue starts in slot 24");

        foreach (var (turn, expected, slot) in new[] { ("", Protagonist.Ashley, 70), ("ps_right", Protagonist.Lilka, 1) })
        {
            _title.OpenCharacterSelect(starts);
            yield return CharacterSelect.WaitFrames + CharacterSelect.FadeInFrames + 2;
            if (turn.Length > 0) { Press(turn); yield return 1; Release(turn); yield return CharacterSelect.TurnFrames + 2; }
            Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 24;
            Capture($"14_confirming_{expected}");
            yield return CharacterSelect.ConfirmFrames - 24 + 2;
            Expect(_title.Started is { } chosen && chosen.Character == expected && chosen.Slot == slot && chosen.Flag == 1002 + (int)expected,
                $"choosing {expected} starts slot {slot}: {_title.Started}");
        }

        var remaining = PrologueStart.Remaining(starts, flag => flag == starts[0].Flag);
        Expect(remaining.Count == 2 && remaining[0].Character == Protagonist.Brad && remaining[1].Character == Protagonist.Lilka,
            "once Ashley's prologue has started, Brad and Lilka remain");
        _title.OpenCharacterSelect(remaining);
        yield return CharacterSelect.WaitFrames + CharacterSelect.FadeInFrames + 2;
        Expect(select.Front.Character == Protagonist.Brad, "the remaining characters' select opens on Brad");
        Capture("13_select_remaining");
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
