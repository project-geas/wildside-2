// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;
using Wol.Games.Wild2.Installation;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes.Title;

/// <summary>
/// The title sequence: the opening movie from disc 1, then the title screen. The movie plays from the installed raw
/// sectors through the engine's STR player on the PlayStation's 320 by 240 screen; Start skips it.
/// </summary>
public partial class TitleSequence : Control
{
    public const string OpeningMovie = "STR/WA2OP1.STR";

    private enum Stage { Opening, Title }
    private Stage _stage;
    private SubViewport _screen = null!;
    private VideoStreamPlayer _movie = null!;
    private Label _notice = null!;

    /// <summary>The screen currently presented (opening, title), for the checks.</summary>
    public string Screen => _stage == Stage.Opening ? "opening" : "title";
    public VideoStreamPlayer Movie => _movie;

    public override void _Ready()
    {
        var content = GetNode<RetailContent>("/root/RetailContent");
        SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(new ColorRect { Color = Colors.Black, AnchorRight = 1, AnchorBottom = 1 });
        _screen = new SubViewport { Size = new Vector2I(320, 240), RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Disable3D = true };
        AddChild(_screen);
        _screen.AddChild(new ColorRect { Color = Colors.Black, Size = new Vector2(320, 240) });
        var frame = new AspectRatioContainer { Ratio = 4f / 3f, StretchMode = AspectRatioContainer.StretchModeEnum.Fit, AnchorRight = 1, AnchorBottom = 1 };
        AddChild(frame);
        frame.AddChild(new TextureRect
        {
            Texture = _screen.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, TextureFilter = TextureFilterEnum.Linear,
        });

        var stream = (VideoStream)ClassDB.Instantiate("VideoStreamSTR");
        stream.File = System.IO.Path.Combine(new RetailInstallation(content.GlobalRoot).DiscPath(RetailDiscs.First), OpeningMovie);
        _movie = new VideoStreamPlayer { Stream = stream, Expand = true };
        _screen.AddChild(_movie);
        _movie.Finished += ShowTitle;
        _notice = new Label
        {
            Text = "The Wild Arms 2 title screen is not implemented yet.", Visible = false,
            AnchorRight = 1, AnchorBottom = 1, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        AddChild(_notice);
        _movie.Play();
        // The movie's picture is centred on the 240-line screen at its own size.
        var picture = _movie.GetVideoTexture();
        if (picture != null)
        {
            _movie.Size = new Vector2(picture.GetWidth(), picture.GetHeight());
            _movie.Position = new Vector2((320 - picture.GetWidth()) / 2, (240 - picture.GetHeight()) / 2);
        }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (_stage == Stage.Opening && input.IsActionPressed("ps_start"))
        {
            GetViewport().SetInputAsHandled();
            _movie.Stop();
            ShowTitle();
        }
    }

    private void ShowTitle()
    {
        if (_stage == Stage.Title) return;
        _stage = Stage.Title;
        _movie.Visible = false;
        _notice.Visible = true;
    }
}
