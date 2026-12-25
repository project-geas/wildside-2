// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using System.Linq;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Scenes.Field;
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

    private TitleSequence NewTitle()
    {
        // Under the root, as the game's scene manager places it, so the field it hands off to lands there too.
        var title = GD.Load<PackedScene>("res://scenes/title/title.tscn").Instantiate<TitleSequence>();
        GetTree().Root.AddChild(title);
        return title;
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

    /// <summary>The brightest channel value (0..255) in the window's picture (what the player sees, not the field's own
    /// picture: a field that renders but is not shown fails).</summary>
    private int Brightest()
    {
        var image = GetViewport().GetTexture().GetImage();
        image.Convert(Image.Format.Rgba8);
        var data = image.GetData();
        int brightest = 0;
        for (int i = 0; i < data.Length; i += 4) brightest = Math.Max(brightest, Math.Max(data[i], Math.Max(data[i + 1], data[i + 2])));
        return brightest;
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
        // Company logos (SCEA, Contrail, Media.Vision) from SCUS_944.84 before the title screen.
        yield return 30;
        Expect(_title.Screen == "logos" && _title.LogoIndex == 0, "SCEA company logo comes first");
        Capture("0_logo_scea");
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 30;
        Expect(_title.Screen == "logos" && _title.LogoIndex == 1, "Cross advances to Contrail logo");
        Capture("0_logo_contrail");
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 30;
        Expect(_title.Screen == "logos" && _title.LogoIndex == 2, "Cross advances to Media.Vision logo");
        Capture("0_logo_mediavision");
        Press("ps_start"); yield return 1; Release("ps_start"); yield return 2;
        Expect(_title.Screen == "press_start" && !_title.Movie.IsPlaying(), "Start skips logos to the title screen, without the movie");
        Expect(_title.Sound.Failure.Length == 0 && _title.ThemePlaying, $"the retail driver plays the title theme (TIT.BIN) on the title screen {_title.Sound.Failure}");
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
        // The checks use cards of their own, never the player's: an empty one here (its blocks, none of them
        // holding a game).
        var emptyCard = new Wol.Games.Wild2.Runtime.MemoryCard(ProjectSettings.GlobalizePath("user://checks/card-empty"));
        if (System.IO.Directory.Exists(emptyCard.Directory)) System.IO.Directory.Delete(emptyCard.Directory, recursive: true);
        _title.Menu.Card = emptyCard;
        Press("ps_start"); yield return 1; Release("ps_start"); yield return 2;
        var menu = _title.Menu;
        Expect(_title.Screen == "menu" && menu.Selected == StartMenu.Item.Load && menu.Message.Length == 0,
            "Start opens the menu on Load, with the message window empty (the footage menu at 59.0 s)");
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
        Expect(!_title.ThemePlaying, "the title theme stops for the movie");
        Capture("6_opening");
        Press("ps_start"); yield return 1; Release("ps_start"); yield return 2;
        Expect(_title.Screen == "character_select" && !_title.Movie.IsPlaying() && _title.Select.Current == CharacterSelect.Phase.Waiting,
            "Start skips the movie to CHARACTER SELECT, which waits on black");
        Expect(!_title.ThemePlaying && _title.Sound.Ticks > 0 && _title.Sound.Failure.Length == 0, "the title theme stays stopped, the driver ticking");
        foreach (var step in ChooseEach()) yield return step;
        GD.Print("TITLE_CONTRACTS_OK: title first, 30-frame PUSH START BUTTON blink, start menu movement and wrap, settings window, " +
            "new game question, movie and skip, title theme on the retail driver, character select ring, choice of Ashley, Brad and Lilka and their prologue starts");
        SetProcess(false);
        GetTree().Quit(0);
    }

    /// <summary>
    /// CHARACTER SELECT: the pictures and starts decode; it waits 60 frames and fades in over 32 on Ashley, with Brad
    /// to the left and Lilka to the right; input waits for the fade; Right brings Lilka forward in 12 frames and input
    /// is ignored while the ring turns; Left brings Ashley back and then Brad; Cross on Brad starts his prologue
    /// (slot 24) after 64 frames, and the field takes the title's place with slot 24 loaded. Then fresh titles open the
    /// screen (as after a prologue) to choose Ashley, which lands in the field host with slot 70 loaded on Ashley's
    /// prologue (scenario 0 led by her, the default names), and Lilka (slot 1), and on the two characters left once
    /// Ashley's prologue has started.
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
        FieldScene? field = null;
        _title.NewGameStarted += start => reported = start;
        _title.FieldStarted += scene => field = scene;
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return CharacterSelect.ConfirmFrames / 2;
        Expect(select.Current == CharacterSelect.Phase.Confirming && reported == null, "Cross chooses: the card comes forward and the screen fades");
        Capture("12_select_confirming");
        yield return CharacterSelect.ConfirmFrames / 2 + 2;
        Expect(reported is { Character: Protagonist.Brad, Slot: 24 }, "after 64 frames Brad's prologue starts in slot 24");
        Expect(field != null && field.GetParent() == this && (!IsInstanceValid(_title) || _title.IsQueuedForDeletion()),
            "the field takes the title's place");
        Expect(field!.Host.Slot?.Index == 24, $"the field host loads Brad's slot 24: {field.Host.Slot?.Index}");
        field.QueueFree();

        foreach (var (turn, expected, slot) in new[] { ("", Protagonist.Ashley, 70), ("ps_right", Protagonist.Lilka, 1) })
        {
            var title = NewTitle();
            PrologueStart? chosen = null;
            FieldScene? landed = null;
            title.NewGameStarted += start => chosen = start;
            title.FieldStarted += scene => landed = scene;
            yield return 1;
            title.OpenCharacterSelect(starts);
            yield return CharacterSelect.WaitFrames + CharacterSelect.FadeInFrames + 2;
            if (turn.Length > 0) { Press(turn); yield return 1; Release(turn); yield return CharacterSelect.TurnFrames + 2; }
            Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 24;
            Capture($"14_confirming_{expected}");
            yield return CharacterSelect.ConfirmFrames - 24 + 2;
            Expect(chosen is { } start && start.Character == expected && start.Slot == slot && start.Flag == 1002 + (int)expected,
                $"choosing {expected} starts slot {slot}: {chosen}");
            Expect(landed != null && landed.Host.Slot?.Index == slot, $"choosing {expected} lands in the field host with slot {slot} loaded");
            if (expected == Protagonist.Ashley)
            {
                var world = landed!.Host.World;
                Expect(world.Scenario == 0 && world.PartyLeaders[0] == 0 && world.Flags[1002] == 1
                    && Wol.Games.Wild2.Events.FieldWorld.NameText(world.CharacterNames[0]) == System.Text.Encoding.ASCII.GetString(content.DefaultNames.CharacterNames[0]),
                    "Ashley's field begins her prologue: scenario 0 led by Ashley, flag 1002 set, the default names");
                yield return 30;
                Expect(landed.Host.Fault == null, $"slot 70 runs in the field host: {landed.Host.Fault?.Message}");
                Capture("15_field_ashley");
                // The prologue runs on its own clock as in the game (the field check reaches the first window at frame
                // 1476): the picture must show something by then, not stay black.
                for (int wait = 0; wait < 1500 && landed.Host.Fault == null; wait += 100) yield return 100;
                GD.Print($"TITLE_FIELD_SHOWN: brightest {Brightest()} in the window at field frame {landed.Host.Frames}");
                Capture("16_field_ashley_later");
                Expect(landed.Host.Fault == null, $"slot 70 keeps running in the field host: {landed.Host.Fault?.Message}");
                Expect(Brightest() >= 40, $"Ashley's prologue shows a picture after 1500 frames (brightest {Brightest()}, frame {landed.Host.Frames}, slot {landed.Host.Slot?.Index})");
            }
            landed!.QueueFree();
        }
        _title = NewTitle();
        select = _title.Select;
        yield return 1;

        var remaining = PrologueStart.Remaining(starts, flag => flag == starts[0].Flag);
        Expect(remaining.Count == 2 && remaining[0].Character == Protagonist.Brad && remaining[1].Character == Protagonist.Lilka,
            "once Ashley's prologue has started, Brad and Lilka remain");
        _title.OpenCharacterSelect(remaining);
        yield return CharacterSelect.WaitFrames + CharacterSelect.FadeInFrames + 2;
        Expect(select.Front.Character == Protagonist.Brad, "the remaining characters' select opens on Brad");
        Capture("13_select_remaining");
        _title.QueueFree();

        // Load: the card is empty at first, so the Load menu's blocks window stands as the footage holds
        // it at 62.95-66.6 s -- slot 1's fifteen blocks empty, slot 2's fifteen the crossed ones, "MEMORY CARD
        // not inserted" over slot 2's row and "Checking MEMORY CARD" under the rows. That picture is the
        // checkpoint's. A saved game (a new game's world in Brad's prologue, saved in slot 24's field 58) is
        // written afterwards, and the menu's own "load a game" path is exercised with it: the window shows the
        // save's books and its summary, Cross asks "OK to load game?", Yes shows "Loading", and the field takes
        // the title's place with the saved slot loaded.
        var card = new Wol.Games.Wild2.Runtime.MemoryCard(ProjectSettings.GlobalizePath("user://checks/card-one"));
        if (System.IO.Directory.Exists(card.Directory)) System.IO.Directory.Delete(card.Directory, recursive: true);
        var loading = NewTitle();
        FieldScene? loaded = null;
        loading.FieldStarted += scene => loaded = scene;
        yield return 2;
        loading.Menu.Card = card;
        Press("ps_start"); yield return 1; Release("ps_start"); yield return 2; // skip logos to press_start
        Press("ps_start"); yield return 1; Release("ps_start"); yield return 2; // open StartMenu (on Load)
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 2;
        Expect(loading.Menu.At == StartMenu.Stage.Checking && loading.Menu.Message[0] == content.MenuText.Checking, "Load checks the card first");
        // The footage holds this window at 64.37-70.55 s -- the card being checked, the slots listed and
        // "Checking MEMORY CARD" under the rows -- and the card it holds is empty, so its books are not
        // drawn yet. That is the picture to take.
        yield return 4;
        Capture("17_load_blocks");
        yield return 36;
        Expect(loading.Menu.At == StartMenu.Stage.Blocks && loading.Menu.Block == 0,
            $"then shows its blocks on the empty card ({loading.Menu.At}, block {loading.Menu.Block + 1}, {string.Join(" / ", loading.Menu.Message)})");
        // The footage holds this window too, from 66.75 s: the fifteen empty blocks and "No games found".
        Capture("18_load_blocks_empty");
        // The saved game (a new game's world in Brad's prologue, saved in slot 24's field 58), written now:
        // the menu's own loading path is exercised with it.
        var saved = new Wol.Games.Wild2.Events.FieldWorld();
        saved.BeginNewGame(content.NewGame, content.Growth, content.ItemStats, content.Arms);
        saved.ResetNames(content.DefaultNames);
        saved.BeginPrologue(starts[1]);
        saved.Gella = 1234;
        saved.Leader.Position.Set(864 << 8, -128 << 8, 1000 << 8);
        card.Write(0, Wol.Games.Wild2.Runtime.SavedGame.Of(saved, 24, 58));
        // MEMORY CARD Management: Delete removes the saved game and Cancel delete restores it.
        Press("ps_circle"); yield return 1; Release("ps_circle"); yield return 2; // back to the items
        Press("ps_right"); yield return 1; Release("ps_right"); yield return 2; // NewGame
        Press("ps_right"); yield return 1; Release("ps_right"); yield return 2; // MemoryCard
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 2;
        Expect(loading.Menu.At == StartMenu.Stage.Manage && loading.Menu.ManageSelected == StartMenu.ManageItem.Delete,
            "MEMORY CARD Management opens on Delete");
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 2;
        Expect(loading.Menu.At == StartMenu.Stage.Checking, "Delete checks the card first");
        yield return 40;
        Expect(loading.Menu.At == StartMenu.Stage.Blocks && loading.Menu.Block == 0, "Delete selects the saved block");
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 2;
        Expect(loading.Menu.Confirming, "Cross asks to delete");
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 2;
        Expect(loading.Menu.At == StartMenu.Stage.Working && loading.Menu.Message[0] == content.MenuText.Deleting, "Yes deletes");
        yield return 70;
        Expect(card.Read(0) == null && loading.Menu.Message[0] == content.MenuText.DeleteCompleted, "block 1 is deleted");
        Press("ps_circle"); yield return 1; Release("ps_circle"); yield return 2; // back to Manage
        Press("ps_right"); yield return 1; Release("ps_right"); yield return 2; // Cancel delete
        Expect(loading.Menu.ManageSelected == StartMenu.ManageItem.CancelDelete, "Right selects Cancel delete");
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 2;
        Expect(loading.Menu.Confirming, "Cross asks to restore last deleted game");
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 2;
        Expect(card.Read(0) != null && loading.Menu.Message[0] == content.MenuText.RestoreCompleted, "Cancel delete restores block 1");
        Press("ps_circle"); yield return 1; Release("ps_circle"); yield return 2; // back to Items
        Press("ps_left"); yield return 1; Release("ps_left"); yield return 2; // NewGame
        Press("ps_left"); yield return 1; Release("ps_left"); yield return 2; // Load
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 2;
        Expect(loading.Menu.At == StartMenu.Stage.Checking && loading.Menu.Message[0] == content.MenuText.Checking, "Load checks the card first");
        yield return 40;
        Expect(loading.Menu.At == StartMenu.Stage.Blocks && loading.Menu.Block == 0 && loading.Menu.Message.Length == 0,
            $"then shows its blocks on the saved game, summarised ({loading.Menu.At}, block {loading.Menu.Block + 1}, {string.Join(" / ", loading.Menu.Message)})");
        Capture("19_load_blocks_saved");
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 2;
        Expect(loading.Menu.Confirming, "Cross asks to load");
        Capture("18_load_question");
        Press("ps_cross"); yield return 1; Release("ps_cross"); yield return 2;
        Expect(loading.Menu.At == StartMenu.Stage.Working && loading.Menu.Message[0] == content.MenuText.Loading, "Yes loads");
        yield return 70;
        Expect(loaded != null && loaded.Host.Slot?.Index == 24 && loaded.Host.World.Gella == 1234 && loaded.Host.World.Flags[starts[1].Flag] == 1,
            $"the saved game goes on in the field with slot 24 and its state ({loaded?.Host.Slot?.Index}, {loaded?.Host.World.Gella} Gella)");
        loaded!.QueueFree();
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
