// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Engine.Ui;
using Wol.Games.Wild2.Installation;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Scenes.Field;
using Wol.Games.Wild2.Sound;
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Scenes.Title;

/// <summary>
/// The title sequence: the title screen with PUSH START BUTTON, then the start menu (<see cref="StartMenu"/>), whose New
/// Game plays disc 1's opening movie and then CHARACTER SELECT (<see cref="CharacterSelect"/>). The chosen character's
/// <see cref="PrologueStart"/> is the sequence's result (<see cref="NewGameStarted"/>, <see cref="Started"/>), and the
/// title hands over to the field (<see cref="FieldScene.Begin"/>: <c>FieldWorld.BeginPrologue</c>, the default names and
/// <c>FieldHost.Load</c> of the prologue's slot), which takes the title's place (<see cref="FieldStarted"/>). Everything shown comes from the installed disc:
/// the movie plays from its raw sectors through the engine's STR player, the title picture and its PUSH START BUTTON
/// sprite are decoded from OPENING.EXE (<see cref="TitleArt"/>) and the character select's pictures from UTIL.OVR
/// (<see cref="CharacterSelectArt"/>). The title is the PlayStation's 640 by 480 screen.
/// </summary>
/// <remarks>
/// The company logos (Sony Computer Entertainment America, Contrail, Media.Vision from <c>SCUS_944.84</c>), the title,
/// PUSH START BUTTON, the start menu and the character select match retail footage. Start skips the logos to the title
/// screen and skips the movie to the character select.
/// </remarks>
public partial class TitleSequence : Control
{
    public const string OpeningMovie = "STR/WA2OP1.STR";
    /// <summary>The name of the added Settings item, which retail lacks.</summary>
    public const string SettingsItem = "Settings";
    // Measured on retail footage: PUSH START BUTTON centred with its top on line 362, drawn 4/3 its stored width, 30
    // frames shown and 30 hidden.
    private const int PushStartTop = 362, BlinkFrames = 30, AttractDelayFrames = 900;
    private const int LogoFadeFrames = 24, LogoHoldFrames = 150, LogoGapFrames = 12,
        LogoTotalFrames = LogoFadeFrames * 2 + LogoHoldFrames + LogoGapFrames;
    private const float PushStartStretch = 4f / 3f;

    private enum Stage { Logos, Attract, Opening, PressStart, Menu, CharacterSelect, Started }
    private Stage _stage;
    private RetailContent _content = null!;
    private SubViewport _screen = null!;
    private VideoStreamPlayer _movie = null!;
    private Sprite2D _logo = null!;
    private Texture2D[] _logos = Array.Empty<Texture2D>();
    private int _logoIndex, _logoFrame;
    private Node2D _title = null!;
    private Sprite2D _pushStart = null!;
    private StartMenu _menu = null!;
    private CharacterSelect _select = null!;
    private SettingsDialog _settings = null!;
    private SoundDriver _sound = null!;
    private int _theme = -1, _themeBank = -1;
    private int _frame;

    /// <summary>Raised when the character select's choice is made, with the prologue it starts.</summary>
    public event Action<PrologueStart>? NewGameStarted;
    /// <summary>Raised when the field has taken the title's place, with the field scene that runs the new game.</summary>
    public event Action<FieldScene>? FieldStarted;
    /// <summary>The prologue the character select chose, once it has.</summary>
    public PrologueStart? Started { get; private set; }

    /// <summary>The screen currently presented (logos, opening, press_start, menu, character_select, started), for the checks.</summary>
    public string Screen => _stage switch
    {
        Stage.Logos => "logos", Stage.Attract => "attract", Stage.Opening => "opening", Stage.PressStart => "press_start", Stage.Menu => "menu",
        Stage.CharacterSelect => "character_select", _ => "started",
    };
    public int LogoIndex => _logoIndex;
    public bool PushStartShown => _pushStart.Visible;
    public bool SettingsOpen => _settings.Visible;
    public StartMenu Menu => _menu;
    public CharacterSelect Select => _select;
    public VideoStreamPlayer Movie => _movie;
    public SettingsDialog Settings => _settings;
    /// <summary>The title's sound, for the checks: the retail driver, which plays the title theme on the title screen
    /// and its menu.</summary>
    public SoundDriver Sound => _sound;
    /// <summary>Whether the title theme plays.</summary>
    public bool ThemePlaying => _sound.Playing(_theme);
    // Where the title's bank goes: OPENING.EXE, which plays the title, is not read, so the bank takes the place of the
    // game's resident music bank (header at 0x801FD200, samples at SPU 0x1010; see FieldSound).
    private const long ThemeHeader = 0x801FD200, EffectsHeader = 0x80137A80;
    private const int ThemeSamples = 0x1010;
    private int _effectsBank = -1;

    public override void _Ready()
    {
        _content = GetNode<RetailContent>("/root/RetailContent");
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(new ColorRect { Color = Colors.Black, AnchorRight = 1, AnchorBottom = 1 });
        // Laid out on the PlayStation's 640 by 480 screen and rendered at the window's resolution (FitScreen): the 4:3
        // art is letterboxed, but not drawn at 640 by 480 and stretched.
        _screen = new SubViewport
        {
            Size = new Vector2I(640, 480), RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Disable3D = true,
            Size2DOverride = new Vector2I(640, 480), Size2DOverrideStretch = true,
        };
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
        stream.File = _content.MovieFile(OpeningMovie);
        _movie = new VideoStreamPlayer { Stream = stream, Expand = true, Visible = false };
        _screen.AddChild(_movie);
        _movie.Finished += OnMovieFinished;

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
        _menu.PlaySound = PlayMenuEffect;
        _menu.Card = Wol.Games.Wild2.Runtime.MemoryCard.InSlot1();
        _menu.Pictures = _content.SystemPictures;
        _menu.LoadChosen += game => { _stage = Stage.Started; HandOff(field => field.Resume(game)); };
        _menu.SettingsChosen += () => _settings.PopupCentered();
        _menu.Closed += ShowPressStart;
        _select = new CharacterSelect { Visible = false, PlaySound = PlayMenuEffect };
        _select.Setup(_content.CharacterSelect);
        _screen.AddChild(_select);
        _select.Chosen += start =>
        {
            _stage = Stage.Started;
            Started = start;
            NewGameStarted?.Invoke(start);
            HandOff(field => field.Begin(start));
        };
        _logo = new Sprite2D { Centered = false, Visible = false };
        _screen.AddChild(_logo);
        var logoArt = _content.Logos;
        _logos = new Texture2D[logoArt.Logos.Count];
        for (int i = 0; i < _logos.Length; i++) _logos[i] = ImageTexture.CreateFromImage(RetailContent.ImageOf(logoArt.Logos[i]));

        _settings = new SettingsDialog { Name = "Settings", Visible = false };
        AddChild(_settings);
        _sound = new SoundDriver { Name = "Sound" };
        AddChild(_sound);
        _sound.Boot(_content.Executable);

        ShowLogos();
    }

    /// <summary>
    /// The game leaves the title: a <see cref="FieldScene"/> takes the title's place in the tree (and as the current
    /// scene when the title is it) and <paramref name="start"/> starts it (a new game's prologue, or a loaded game); the
    /// title is freed.
    /// </summary>
    private void HandOff(Action<FieldScene> start)
    {
        var field = new FieldScene { Name = "Field" };
        GetParent().AddChild(field);
        if (GetTree().CurrentScene == this) GetTree().CurrentScene = field;
        start(field);
        FieldStarted?.Invoke(field);
        QueueFree();
    }

    /// <summary>The picture rendered at the size its 4:3 place in the window has, times the player's render scale.</summary>
    private void FitScreen()
    {
        var window = GetWindow().Size;
        float renderScale = GetNodeOrNull<Wol.Engine.Display.DisplaySettings>("/root/DisplaySettings")?.RenderScale ?? 1f;
        float scale = Math.Min(window.X / 640f, window.Y / 480f) * renderScale;
        var size = new Vector2I(Math.Max(1, (int)(640 * scale)), Math.Max(1, (int)(480 * scale)));
        if (_screen.Size != size) _screen.Size = size;
    }

    public override void _Process(double delta)
    {
        FitScreen();
        _frame++;
        if (_stage == Stage.Logos) StepLogo();
        else if (_stage == Stage.PressStart)
        {
            _pushStart.Visible = _frame / BlinkFrames % 2 == 0;
            if (_frame >= AttractDelayFrames) PlayMovie(Stage.Attract);
        }
        _menu.Tick();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (_settings.Visible) return;
        switch (_stage)
        {
            case Stage.Logos when input.IsActionPressed("ps_start"):
                Handled();
                ShowPressStart();
                break;
            case Stage.Logos when input.IsActionPressed("ps_cross"):
                Handled();
                NextLogo();
                break;
            case Stage.Attract when input.IsActionPressed("ps_start") || input.IsActionPressed("ps_cross") || input.IsActionPressed("ps_circle"):
                Handled();
                _movie.Stop();
                ShowPressStart();
                break;
            case Stage.Opening when input.IsActionPressed("ps_start"):
                Handled();
                _movie.Stop();
                ShowCharacterSelect();
                break;
            case Stage.PressStart when input.IsActionPressed("ps_start") || input.IsActionPressed("ps_cross"):
                Handled();
                _stage = Stage.Menu;
                _title.Visible = false;
                _menu.Open();
                break;
            case Stage.Menu when _menu.Press(input):
            case Stage.CharacterSelect when _select.Press(input):
                Handled();
                break;
        }
    }

    private void Handled() => GetViewport().SetInputAsHandled();

    /// <summary>The lines of the video mode the opening movie plays in, which fill the screen's height.</summary>
    private const int MovieModeLines = 224;

    private void PlayOpening() => PlayMovie(Stage.Opening);

    private void PlayMovie(Stage target)
    {
        _stage = target;
        _title.Visible = false;
        _menu.Visible = false;
        _sound.StopSequence(_theme);
        _theme = -1;
        _movie.Visible = true;
        _movie.Play();
        // Retail shows the 320 by 176 movie in the PlayStation's 320 by 224 video mode: it spans the screen's width and
        // 224 lines fill its height, so each movie line stands 480/224 of our lines tall (footage: lines 53 to 426 of
        // 480, letterboxed with the full width filled).
        var shown = _movie.GetVideoTexture();
        if (shown != null)
        {
            var size = new Vector2(640, shown.GetHeight() * 480f / MovieModeLines);
            _movie.Size = size;
            _movie.Position = new Vector2(0, (480 - size.Y) / 2);
        }
    }

    private void OnMovieFinished()
    {
        if (_stage == Stage.Attract) ShowPressStart();
        else if (_stage == Stage.Opening) ShowCharacterSelect();
    }

    /// <summary>
    /// After the movie: CHARACTER SELECT on every character. A new game has started no prologue; the field returns
    /// here with <see cref="OpenCharacterSelect"/> and the characters still to play.
    /// </summary>
    private void ShowCharacterSelect() => OpenCharacterSelect(_content.Prologues);

    /// <summary>Opens CHARACTER SELECT on <paramref name="choices"/> (see <see cref="PrologueStart.Remaining"/>).</summary>
    public void OpenCharacterSelect(IReadOnlyList<PrologueStart> choices)
    {
        _stage = Stage.CharacterSelect;
        Started = null;
        _logo.Visible = false;
        _movie.Visible = false;
        _title.Visible = false;
        _menu.Visible = false;
        _select.Open(choices);
    }

    private void ShowLogos()
    {
        if (_logos.Length == 0) { ShowPressStart(); return; }
        _stage = Stage.Logos;
        _logoIndex = 0;
        _logoFrame = 0;
        _logo.Texture = _logos[0];
        _logo.Modulate = new Color(0, 0, 0, 1);
        _logo.Visible = true;
        _movie.Visible = false;
        _title.Visible = false;
        _menu.Visible = false;
        _select.Visible = false;
    }

    private void StepLogo()
    {
        _logoFrame++;
        if (_logoFrame >= LogoTotalFrames) { NextLogo(); return; }
        float bright = _logoFrame < LogoFadeFrames ? (float)_logoFrame / LogoFadeFrames
            : _logoFrame < LogoFadeFrames + LogoHoldFrames ? 1f
            : _logoFrame < LogoFadeFrames * 2 + LogoHoldFrames ? 1f - (float)(_logoFrame - LogoFadeFrames - LogoHoldFrames) / LogoFadeFrames
            : 0f;
        _logo.Modulate = new Color(bright, bright, bright, 1);
    }

    private void NextLogo()
    {
        _logoIndex++;
        if (_logoIndex >= _logos.Length) { ShowPressStart(); return; }
        _logoFrame = 0;
        _logo.Texture = _logos[_logoIndex];
        _logo.Modulate = new Color(0, 0, 0, 1);
    }

    private void ShowPressStart()
    {
        _stage = Stage.PressStart;
        _frame = 0;
        _logo.Visible = false;
        _movie.Visible = false;
        _title.Visible = true;
        _menu.Visible = false;
        _select.Visible = false;
        _pushStart.Visible = true;
        PlayTheme();
    }

    /// <summary>
    /// The title theme: TIT.BIN's one sequence on its music bank, played by the retail driver (<see cref="SoundDriver"/>;
    /// OPENING.EXE links the same driver, byte for byte apart from its addresses). It has no loop marks (it slows from 97
    /// to 46 beats per minute and ends), so it plays once; it goes on through the menu and does not restart while it is
    /// still playing.
    /// </summary>
    private void PlayMenuEffect(int effect)
    {
        if (_effectsBank < 0)
        {
            var resident = _content.ResidentSound;
            if (resident.Banks.Count == 0) return;
            int offset = ThemeSamples + (_content.TitleSound.MusicBank?.Samples.Length ?? 0);
            _effectsBank = _sound.LoadBank(resident.Banks[0], EffectsHeader, offset);
            _sound.BankVolume(_effectsBank, 0x7F);
        }
        _sound.PlayEffect(_effectsBank, effect);
    }

    private void PlayTheme()
    {
        var sound = _content.TitleSound;
        if (sound.Sequences.Count == 0 || sound.MusicBank == null || _sound.Playing(_theme)) return;
        if (_themeBank < 0) _themeBank = _sound.LoadBank(sound.MusicBank, ThemeHeader, ThemeSamples);
        _sound.StopSequence(_theme);
        _theme = _sound.PlaySequence(_themeBank, sound.Sequences[0]);
    }
}
