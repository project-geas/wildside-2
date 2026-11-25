// SPDX-License-Identifier: AGPL-3.0-only
using Godot;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The red and grey gem under the field picture while the player has control (<see cref="FieldHost.HasControl"/>):
/// it shows on the first game frame of control, pulses, and goes on the frame an event (a talk, a touch, a chest)
/// takes control away. The host calls <see cref="Frame"/> once a game frame.
/// </summary>
/// <remarks>
/// <para><b>Picture.</b> The gem is the 13 by 24 diamond of SYS/SY0.BIN's system picture 1 at (193, 224)
/// (<see cref="SystemPictures"/>): its top half uses colours 9..15, its bottom half 2..8. The footage (longplay
/// 363.8–365.2 s, field 31, over black) shows it mirrored: the flat dark colours 9 and 10 left of the seam, the bright
/// ramp from 15 to 11 right of it, so it is drawn with its columns reversed. It covers screen columns 154..166 of the
/// 320 and lines 198..221 of the 240 (footage columns 331..360 and rows 396..445 of the 686 by 480 capture).</para>
/// <para><b>Colours.</b> No 16-colour table of SY0.BIN (208 tables), WILDARM2.EXE, OPENING.EXE, the SYS files or
/// STGEVT.BIN holds grey at 9..15 and red at 2..8, so the table the game uses is not established from the data. The
/// colours here are measured on the footage at the pulse's peak over black (frames 364.633–364.700 s, each index the
/// mean of its pixels; the brightest reds are clipped at 255 there). The grey ramp 11..14 agrees with SY0 tables 36 and
/// 128 (115, 148, 180, 213) within a few steps, which those tables' other colours do not.</para>
/// <para><b>Blending and pulse.</b> The gem adds to the picture behind it (rule 1): over the lit floor of field 7's
/// walkway the footage's gem takes the floor's colour (345–349 s) and over black it is its own. Its brightness is a
/// triangle wave of 64 game frames, 0 to full in 32 and back (footage: peaks at 340.53 and 342.67 s, black at 341.60 s);
/// it starts 4 frames up the rise when it appears (full 28 game frames after it shows: 363.8 → 364.7 s in field 31,
/// 344.8 → 345.7 s on the walkway). The brightness multiplies the colours in 32 steps.</para>
/// </remarks>
public partial class ControlGem : Node2D
{
    /// <summary>The gem's rectangle in SY0.BIN's picture 1.</summary>
    public const int Picture = 1, SourceX = 193, SourceY = 224, Width = 13, Height = 24;
    /// <summary>Where its top-left pixel is drawn on the 320 by 240 screen.</summary>
    public const int ScreenX = 154, ScreenY = 198;
    /// <summary>The pulse: game frames from black to full, and the step it starts at.</summary>
    public const int Rise = 32, FirstStep = 4;

    /// <summary>The footage-measured colours of indices 0..15 (see the remarks); 0 and 1 do not occur in the gem.</summary>
    private static readonly Color[] Colours =
    [
        new(0, 0, 0), new(0, 0, 0),
        Rgb(162, 12, 12), Rgb(188, 33, 26), Rgb(236, 72, 98), Rgb(245, 89, 123), Rgb(252, 82, 132), Rgb(248, 128, 165), Rgb(247, 150, 169),
        Rgb(56, 55, 57), Rgb(56, 55, 57), Rgb(101, 104, 105), Rgb(144, 144, 146), Rgb(176, 177, 178), Rgb(210, 208, 213), Rgb(221, 221, 224),
    ];

    private static Color Rgb(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f);

    private ImageTexture? _texture;
    private int _step = -1;

    /// <summary>True while the gem is shown.</summary>
    public bool Shown => _step >= 0;
    /// <summary>The pulse's place, 0..63 game frames (−1 when not shown).</summary>
    public int Step => _step;
    /// <summary>The brightness now, 0..1.</summary>
    public float Brightness => _step < 0 ? 0 : (_step <= Rise ? _step : 2 * Rise - _step) / (float)Rise;

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        Scale = new Vector2(2, 2);
        Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        Visible = false;
    }

    /// <summary>
    /// One game frame: shown while <paramref name="control"/> holds, the pulse running from its first step; while
    /// <paramref name="held"/> (an encounter's "!" is up) a shown gem stays and its pulse stops where it is (footage
    /// longplay 528.9–529.7 s: the gem holds its brightness through the "!" and goes when the battle takes the screen).
    /// </summary>
    public void Frame(bool control, bool held = false)
    {
        if (held && _step >= 0) return;
        int step = !control ? -1 : _step < 0 ? FirstStep : (_step + 1) % (2 * Rise);
        if (step == _step) return;
        _step = step;
        Visible = step >= 0;
        float level = Brightness;
        Modulate = new Color(level, level, level);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_step < 0) return;
        _texture ??= Texture(GetNode<RetailContent>("/root/RetailContent").SystemPictures);
        DrawTextureRect(_texture, new Rect2(ScreenX, ScreenY, Width, Height), false);
    }

    /// <summary>The gem's picture with its columns reversed, as the footage shows it; colour 0 transparent.</summary>
    private static ImageTexture Texture(SystemPictures pictures)
    {
        var image = Image.CreateEmpty(Width, Height, false, Image.Format.Rgba8);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int index = pictures.Index(Picture, SourceX + Width - 1 - x, SourceY + y);
                image.SetPixel(x, y, index == 0 ? new Color(0, 0, 0, 0) : Colours[index]);
            }
        return ImageTexture.CreateFromImage(image);
    }
}
