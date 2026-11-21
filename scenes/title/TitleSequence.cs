// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Text;
using System.Text.Json;
using Godot;
using Wol.Engine.Ui;
using Wol.Games.Wild2.Installation;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Scenes.Title;

/// <summary>
/// The title sequence: disc 1's opening movie, then the title screen with PUSH START BUTTON, then the start menu
/// (NEW GAME, CONTINUE and an added SETTINGS). Everything shown comes from the installed disc: the movie plays from its
/// raw sectors through the engine's STR player, and the title picture, its PUSH START BUTTON sprite and the menu's
/// letters are decoded from OPENING.EXE (<see cref="TitleArt"/>). The title is the PlayStation's 640 by 480 screen.
/// </summary>
/// <remarks>
/// Not yet compared with retail footage: where PUSH START BUTTON sits and how fast it blinks, and the menu's place,
/// size and colours. They are marked below.
/// </remarks>
public partial class TitleSequence : Control
{
    public const string OpeningMovie = "STR/WA2OP1.STR";
    public static readonly string[] MenuItems = { "NEW GAME", "CONTINUE", "SETTINGS" };
    // Unverified against retail: PUSH START BUTTON centred between the logo and the copyright, blinking each 32 frames.
    private const int PushStartTop = 352, BlinkFrames = 32;
    // Unverified against retail: the menu in the same place, its letters drawn twice their size.
    private const int MenuTop = 318, MenuScale = 2, MenuSpacing = 26;
    private static readonly Color Unselected = new(0.1f, 0.1f, 0.1f), Selected = new(0.12f, 0.3f, 0.95f);

    private enum Stage { Opening, PressStart, Menu }
    private Stage _stage;
    private RetailContent _content = null!;
    private SubViewport _screen = null!;
    private VideoStreamPlayer _movie = null!;
    private Node2D _title = null!;
    private Sprite2D _pushStart = null!;
    private Control _menu = null!;
    private Label[] _items = Array.Empty<Label>();
    private Label _notice = null!;
    private SettingsDialog _settings = null!;
    private int _frame, _noticeFrames;

    /// <summary>The screen currently presented (opening, press_start, menu), for the checks.</summary>
    public string Screen => _stage switch { Stage.Opening => "opening", Stage.PressStart => "press_start", _ => "menu" };
    public int SelectedItem { get; private set; }
    public bool PushStartShown => _pushStart.Visible;
    public bool SettingsOpen => _settings.Visible;
    public string Notice => _notice.Visible ? _notice.Text : "";
    public VideoStreamPlayer Movie => _movie;
    public SettingsDialog Settings => _settings;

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
        _movie = new VideoStreamPlayer { Stream = stream, Expand = true };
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
            Position = new Vector2((TitleArt.Width - width) / 2, PushStartTop),
        };
        _title.AddChild(_pushStart);

        _menu = new Control { Visible = false, Size = new Vector2(640, 480) };
        _title.AddChild(_menu);
        var font = MenuFont(art);
        _items = new Label[MenuItems.Length];
        for (int i = 0; i < MenuItems.Length; i++)
        {
            _items[i] = new Label { Text = MenuItems[i], Scale = new Vector2(MenuScale, MenuScale), TextureFilter = TextureFilterEnum.Nearest };
            _items[i].AddThemeFontOverride("font", font);
            _items[i].AddThemeFontSizeOverride("font_size", TitleArt.GlyphHeight);
            _menu.AddChild(_items[i]);
            _items[i].Position = new Vector2((640 - MenuItems[i].Length * TitleArt.GlyphWidth * MenuScale) / 2, MenuTop + i * MenuSpacing);
        }
        _notice = new Label
        {
            Visible = false, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            AnchorRight = 1, AnchorBottom = 1,
        };
        // The title is white: the notice is dark with a light outline so it reads over the picture and the movie.
        _notice.AddThemeColorOverride("font_color", Colors.Black);
        _notice.AddThemeColorOverride("font_outline_color", Colors.White);
        _notice.AddThemeConstantOverride("outline_size", 6);
        AddChild(_notice);
        _settings = new SettingsDialog { Name = "Settings", Visible = false };
        AddChild(_settings);

        _movie.Play();
        var shown = _movie.GetVideoTexture();
        if (shown != null)
        {
            _movie.Size = new Vector2(shown.GetWidth() * 2, shown.GetHeight() * 2);
            _movie.Position = new Vector2((640 - shown.GetWidth() * 2) / 2, (480 - shown.GetHeight() * 2) / 2);
        }
    }

    /// <summary>The title font's printable ASCII as an engine bitmap font over its decoded sheet.</summary>
    private static BitmapFontAsset MenuFont(TitleArt art)
    {
        var json = new StringBuilder("{\"schema\":1,\"size\":12,\"ascent\":10,\"descent\":2,\"glyphs\":{");
        for (char code = ' '; code <= '~'; code++)
        {
            var (gx, gy) = TitleArt.Glyph(code);
            json.Append(code == ' ' ? "" : ",").Append($"\"{(int)code}\":{{\"advance\":{TitleArt.GlyphWidth},\"rect\":[{gx},{gy},{TitleArt.GlyphWidth},{TitleArt.GlyphHeight}]}}");
        }
        json.Append("}}");
        using var definition = JsonDocument.Parse(json.ToString());
        return BitmapFontAsset.Load(definition.RootElement, RetailContent.ImageOf(art.Font));
    }

    public override void _Process(double delta)
    {
        _frame++;
        if (_stage == Stage.PressStart) _pushStart.Visible = _frame / BlinkFrames % 2 == 0;
        if (_noticeFrames > 0 && --_noticeFrames == 0) _notice.Visible = false;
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
                _pushStart.Visible = false;
                _menu.Visible = true;
                Select(0);
                break;
            case Stage.Menu when input.IsActionPressed("ps_up"):
                Handled();
                Select((SelectedItem + MenuItems.Length - 1) % MenuItems.Length);
                break;
            case Stage.Menu when input.IsActionPressed("ps_down"):
                Handled();
                Select((SelectedItem + 1) % MenuItems.Length);
                break;
            case Stage.Menu when input.IsActionPressed("ps_circle"):
                Handled();
                ShowPressStart();
                break;
            case Stage.Menu when input.IsActionPressed("ps_cross") || input.IsActionPressed("ps_start"):
                Handled();
                Choose();
                break;
        }
    }

    private void Handled() => GetViewport().SetInputAsHandled();

    private void Select(int item)
    {
        SelectedItem = item;
        for (int i = 0; i < _items.Length; i++) _items[i].Modulate = i == item ? Selected : Unselected;
    }

    private void Choose()
    {
        switch (MenuItems[SelectedItem])
        {
            case "SETTINGS":
                _settings.PopupCentered();
                break;
            default:
                // New Game and Continue are the next roadmap steps.
                _notice.Text = MenuItems[SelectedItem] + " is not implemented yet.";
                _notice.Visible = true;
                _noticeFrames = 120;
                break;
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
    }
}
