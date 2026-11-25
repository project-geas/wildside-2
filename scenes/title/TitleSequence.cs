// SPDX-License-Identifier: AGPL-3.0-only
using Godot;
using Wol.Engine.Ui;
using Wol.Games.Wild2.Installation;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Sound;
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Scenes.Title;

/// <summary>
/// The title sequence: the title screen with PUSH START BUTTON, then the start menu (<see cref="StartMenu"/>), whose New
/// Game plays disc 1's opening movie. Everything shown comes from the installed disc: the movie plays from its raw
/// sectors through the engine's STR player, and the title picture and its PUSH START BUTTON sprite are decoded from
/// OPENING.EXE (<see cref="TitleArt"/>). The title is the PlayStation's 640 by 480 screen.
/// </summary>
/// <remarks>
/// The title, PUSH START BUTTON and the start menu match retail footage. Still to come: the company logos before the
/// title, and the character select that follows the movie; until then the movie returns to the title.
/// </remarks>
public partial class TitleSequence : Control
{
    public const string OpeningMovie = "STR/WA2OP1.STR";
    /// <summary>The name of the added Settings item, which retail lacks.</summary>
    public const string SettingsItem = "Settings";
    // Measured on retail footage: PUSH START BUTTON centred with its top on line 362, drawn 4/3 its stored width, 30
    // frames shown and 30 hidden.
    private const int PushStartTop = 362, BlinkFrames = 30;
    private const float PushStartStretch = 4f / 3f;

    private enum Stage { Opening, PressStart, Menu }
    private Stage _stage;
    private RetailContent _content = null!;
    private SubViewport _screen = null!;
    private VideoStreamPlayer _movie = null!;
    private Node2D _title = null!;
    private Sprite2D _pushStart = null!;
    private StartMenu _menu = null!;
    private SettingsDialog _settings = null!;
    private SoundDriver _sound = null!;
    private int _theme = -1, _themeBank = -1;
    private int _frame;

    /// <summary>The screen currently presented (opening, press_start, menu), for the checks.</summary>
    public string Screen => _stage switch { Stage.Opening => "opening", Stage.PressStart => "press_start", _ => "menu" };
    public bool PushStartShown => _pushStart.Visible;
    public bool SettingsOpen => _settings.Visible;
    public StartMenu Menu => _menu;
    public VideoStreamPlayer Movie => _movie;
    public SettingsDialog Settings => _settings;
    /// <summary>The title's sound, for the checks: the retail driver, which plays the title theme on the title screen
    /// and its menu.</summary>
    public SoundDriver Sound => _sound;
    /// <summary>Whether the title theme plays.</summary>
    public bool ThemePlaying => _sound.Playing(_theme);
    // Where the title's bank goes: OPENING.EXE, which plays the title, is not read, so the bank takes the place of the
    // game's resident music bank (header at 0x801FD200, samples at SPU 0x1010; see FieldSound).
    private const long ThemeHeader = 0x801FD200;
    private const int ThemeSamples = 0x1010;

    public override void _Ready()
    {
        _content = GetNode<RetailContent>("/root/RetailContent");
        SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(new ColorRect { Color = Colors.Black, AnchorRight = 1, AnchorBottom = 1 });
        _screen = new SubViewport { Size = new Vector2I(640, 480), RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Disable3D = true };
        AddChild(_screen);
        _screen.AddChild(new ColorRect { Color = Colors.Black, Size = new Vector2(640, 480) });
        var frame = new AspectRatioContainer { Ratio = 4f / 3f, StretchMode = AspectRatioContainer.StretchModeEnum.Fit, AnchorRight = 1, AnchorBottom = 1 };
        AddChild(frame);
        var view = new TextureRect
        {
            Texture = _screen.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, TextureFilter = TextureFilterEnum.Linear,
        };
        frame.AddChild(view);

        // The movie fills the 320-pixel screen's width, doubled for the 640-pixel title screen, centred in height.
        var stream = (VideoStream)ClassDB.Instantiate("VideoStreamSTR");
        stream.File = System.IO.Path.Combine(new RetailInstallation(_content.GlobalRoot).DiscPath(RetailDiscs.First), OpeningMovie);
        _movie = new VideoStreamPlayer { Stream = stream, Expand = true, Visible = false };
        _screen.AddChild(_movie);
        _movie.Finished += ShowPressStart;

        var art = _content.Title;
        var picture = ImageTexture.CreateFromImage(RetailContent.ImageOf(art.Screen));
        _title = new Node2D { Visible = false };
        _screen.AddChild(_title);
        _title.AddChild(new Sprite2D { Texture = picture, Centered = false, RegionEnabled = true, RegionRect = new Rect2(0, 0, TitleArt.Width, TitleArt.ShownLines) });
        var (x, y, width, height) = art.PushStart;
        _pushStart = new Sprite2D
        {
            Texture = picture, Centered = false, RegionEnabled = true, RegionRect = new Rect2(x, y, width, height),
            Scale = new Vector2(PushStartStretch, 1), Position = new Vector2((TitleArt.Width - width * PushStartStretch) / 2, PushStartTop),
        };
        _title.AddChild(_pushStart);

        _menu = new StartMenu { Visible = false };
        _menu.Setup(art, _content.MenuSkin, _content.MenuText, SettingsItem);
        _screen.AddChild(_menu);
        _menu.NewGameConfirmed += PlayOpening;
        _menu.SettingsChosen += () => _settings.PopupCentered();
        _menu.Closed += ShowPressStart;
        _settings = new SettingsDialog { Name = "Settings", Visible = false };
        AddChild(_settings);
        _sound = new SoundDriver { Name = "Sound" };
        AddChild(_sound);
        _sound.Boot(_content.Executable);

        ShowPressStart();
    }

    public override void _Process(double delta)
    {
        _frame++;
        if (_stage == Stage.PressStart) _pushStart.Visible = _frame / BlinkFrames % 2 == 0;
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (_settings.Visible) return;
        switch (_stage)
        {
            case Stage.Opening when input.IsActionPressed("ps_start"):
                Handled();
                _movie.Stop();
                ShowPressStart();
                break;
            case Stage.PressStart when input.IsActionPressed("ps_start") || input.IsActionPressed("ps_cross"):
                Handled();
                _stage = Stage.Menu;
                _title.Visible = false;
                _menu.Open();
                break;
            case Stage.Menu when _menu.Press(input):
                Handled();
                break;
        }
    }

    private void Handled() => GetViewport().SetInputAsHandled();

    private void PlayOpening()
    {
        _stage = Stage.Opening;
        _title.Visible = false;
        _menu.Visible = false;
        _sound.StopSequence(_theme);
        _theme = -1;
        _movie.Visible = true;
        _movie.Play();
        var shown = _movie.GetVideoTexture();
        if (shown != null)
        {
            _movie.Size = new Vector2(shown.GetWidth() * 2, shown.GetHeight() * 2);
            _movie.Position = new Vector2((640 - shown.GetWidth() * 2) / 2, (480 - shown.GetHeight() * 2) / 2);
        }
    }

    private void ShowPressStart()
    {
        _stage = Stage.PressStart;
        _frame = 0;
        _movie.Visible = false;
        _title.Visible = true;
        _menu.Visible = false;
        _pushStart.Visible = true;
        PlayTheme();
    }

    /// <summary>
    /// The title theme: TIT.BIN's one sequence on its music bank, played by the retail driver (<see cref="SoundDriver"/>;
    /// OPENING.EXE links the same driver, byte for byte apart from its addresses). It has no loop marks (it slows from 97
    /// to 46 beats per minute and ends), so it plays once; it goes on through the menu and does not restart while it is
    /// still playing.
    /// </summary>
    private void PlayTheme()
    {
        var sound = _content.TitleSound;
        if (sound.Sequences.Count == 0 || sound.MusicBank == null || _sound.Playing(_theme)) return;
        if (_themeBank < 0) _themeBank = _sound.LoadBank(sound.MusicBank, ThemeHeader, ThemeSamples);
        _sound.StopSequence(_theme);
        _theme = _sound.PlaySequence(_themeBank, sound.Sequences[0]);
    }
}
