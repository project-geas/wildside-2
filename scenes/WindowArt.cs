// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Scenes;

/// <summary>
/// The one owner of drawing the game's windows and their words on the PlayStation's 320 by 240 screen: a window is a
/// <see cref="WindowSkin"/> (SYS/WICON.BIN) background tiled over its rectangle with the skin's border pieces round it,
/// and words are the title's gothic font (<see cref="TitleArt"/>: the OPENING.EXE font's bit-2 plane, seven pixels a
/// letter and six a space, the advances the game's own writer gives it). The start menu (<c>StartMenu</c>) and the field's message window
/// (<c>MessageWindow</c>) both draw through it; each canvas that uses it is drawn at twice its size with nearest
/// filtering.
/// </summary>
/// <remarks>
/// Retail footage shows the same skin, skin <see cref="WindowSkin.StartMenu"/>, behind the start menu and behind field
/// dialogue: the mean colour of the dialogue box's marble in the truck briefing (37, 52, 53) and of the start menu's
/// (40, 55, 55) both match skin 1's background (42, 58, 56), and its border rows (gold, dark brown, near black, blue
/// grey) are the skin's top edge piece row for row; skins 2, 3 and 4 are olive, green and stone.
/// </remarks>
public sealed class WindowArt
{
    private readonly TitleArt _art;
    private readonly Texture2D _skin, _font;
    /// <summary>The field's small font (SYS/SY0.BIN's picture 0), the one the field's own numbers are written in, and
    /// its sheets in the colours of the palettes they are drawn with.</summary>
    private SystemPictures? _small;
    private readonly Dictionary<int, Texture2D> _smallSheets = new();

    /// <summary>
    /// System's WindowDesign (G+0x9B4; MENU.OVR's list: Custom, Type A–D): the skin every window takes, 0 Custom (skin 0:
    /// its border pieces round a background shaded between <see cref="DesignCorners"/>), 1–4 the textured skins. Null
    /// leaves each window its own skin (the title's).
    /// </summary>
    public static int? DesignSkin { get; set; }
    /// <summary>Custom's corner colours, upper left, upper right, lower left, lower right (G+0x9A0 …).</summary>
    public static Color[] DesignCorners { get; set; } = [Colors.Black, Colors.Black, Colors.Black, Colors.Black];
    /// <summary>The skins as the installation holds them, for the design.</summary>
    public static Func<int, WindowSkin>? Skins { get; set; }
    private static readonly Texture2D?[] Designed = new Texture2D?[WindowSkin.Count];

    /// <summary>
    /// The field's text colours, as the disc's palettes hold them: the executable's colour table (the live one at
    /// 0x800FB1E8, its first copy in the file at 0x800EB1E8) sends the colour 0 to the palette 14, the colour 1 to the
    /// 13, the colour 3 to the 11, the colour 4 to the 10 and the colour 5 to the 9 of SYS/SY0.BIN, and each of them
    /// holds its ink at the colour 8. The field's words are written in them by the executable's writer 0x8007F5C8.
    /// </summary>
    /// <remarks>The colours are the linear values that render at the disc's own 15-bit colours: the canvas holds
    /// linear colours and the picture is written as sRGB, so the disc's 238, 238, 230 has to be given as the linear
    /// value that becomes it. The footage holds the retail's own ink (the name entry's prompt at 240.5 s peaks at
    /// 227, 230, 223 against our 243, 250, 244 before this change).</remarks>
    public static readonly Color Ink0 = new(0.854993f, 0.854993f, 0.791298f),
        Ink1 = new(1f, 0.558340f, 0f), Ink3 = new(0.456411f, 0.052861f, 0.052861f),
        Ink4 = new(0.371238f, 0.371238f, 0.371238f), Ink5 = new(0.226966f, 1f, 0.226966f);
    /// <summary>The frame the executable's selection routine (0x80084D20) draws round the chosen one.</summary>
    public static readonly Color Box = new(1, 1, 1, 0.26f);

    private Texture2D Skin => DesignSkin is { } skin && Skins != null
        ? Designed[skin] ??= ImageTexture.CreateFromImage(Runtime.RetailContent.ImageOf(Skins(skin).Magnified()))
        : _skin;

    public WindowArt(TitleArt art, WindowSkin skin)
    {
        _art = art;
        _skin = ImageTexture.CreateFromImage(Runtime.RetailContent.ImageOf(skin.Magnified()));
        _font = ImageTexture.CreateFromImage(Runtime.RetailContent.ImageOf(TitleArt.Magnified(art.Font)));
    }

    /// <summary>The width <paramref name="text"/> takes in the font.</summary>
    public int Measure(string text) => _art.Measure(text);

    /// <summary>Writes <paramref name="text"/> with its glyph cells' top-left at (<paramref name="x"/>, <paramref name="top"/>); returns the x after it.</summary>
    public int Write(CanvasItem canvas, string text, int x, int top, Color colour)
    {
        foreach (char code in text)
        {
            if (code != ' ' && code >= 32 && code < 127)
            {
                var (gx, gy) = TitleArt.Glyph(code);
                // The magnified sheet is twice the font's own size, so the glyph's cell is doubled.
                canvas.DrawTextureRectRegion(_font, new Rect2(x, top, TitleArt.GlyphWidth, TitleArt.GlyphHeight),
                    new Rect2(gx * 2, gy * 2, TitleArt.GlyphWidth * 2, TitleArt.GlyphHeight * 2), colour);
            }
            x += TitleArt.Advance(code);
        }
        return x;
    }

    /// <summary>Gives the artist the field's small font, the one the field's numbers and short labels are written in.</summary>
    public void UseSmallFont(SystemPictures pictures) => _small = pictures;

    /// <summary>
    /// Writes <paramref name="text"/> in the field's small font with the colours of <paramref name="palette"/> (the ink
    /// the palette holds at the colour 8 and the shadow under the glyph at the colour 4), its glyph cells' top-left at
    /// (<paramref name="x"/>, <paramref name="top"/>); returns the x after it.
    /// </summary>
    public int WriteSmall(CanvasItem canvas, string text, int x, int top, int palette)
    {
        if (_small is null) return x;
        foreach (char code in text)
        {
            if (code != ' ')
            {
                var (gx, gy) = SystemPictures.SmallGlyph(code);
                canvas.DrawTextureRectRegion(SmallSheet(palette),
                    new Rect2(x, top, SystemPictures.SmallFontWidth, SystemPictures.SmallFontHeight),
                    new Rect2(gx, gy, SystemPictures.SmallFontWidth, SystemPictures.SmallFontHeight));
            }
            x += SystemPictures.SmallFontAdvance;
        }
        return x;
    }

    /// <summary>The field's small font's sheet in the colours of <paramref name="palette"/>.</summary>
    private Texture2D SmallSheet(int palette) => _smallSheets.TryGetValue(palette, out var sheet) ? sheet
        : _smallSheets[palette] = ImageTexture.CreateFromImage(Runtime.RetailContent.ImageOf(
            _small!.Cut(SystemPictures.SmallFontPicture, 0, 0, SystemPictures.Size, SystemPictures.Size, palette)));

    /// <summary>A window: the skin's background tiled over <paramref name="area"/>, then its edges.</summary>
    public void DrawWindow(CanvasItem canvas, Rect2I area)
    {
        var (_, _, tile, _) = WindowSkin.Background;
        if (DesignSkin == 0)
        {
            var c = DesignCorners;
            canvas.DrawPolygon([new Vector2(area.Position.X, area.Position.Y), new Vector2(area.End.X, area.Position.Y),
                new Vector2(area.End.X, area.End.Y), new Vector2(area.Position.X, area.End.Y)], [c[0], c[1], c[3], c[2]]);
        }
        else for (int y = area.Position.Y; y < area.End.Y; y += tile)
            for (int x = area.Position.X; x < area.End.X; x += tile)
                Piece(canvas, WindowSkin.Background, x, y, Math.Min(tile, area.End.X - x), Math.Min(tile, area.End.Y - y));
        var (_, _, run, edge) = WindowSkin.TopEdge;
        for (int x = area.Position.X; x < area.End.X; x += run)
        {
            int width = Math.Min(run, area.End.X - x);
            Piece(canvas, WindowSkin.TopEdge, x, area.Position.Y, width, edge);
            Piece(canvas, WindowSkin.BottomEdge, x, area.End.Y - edge, width, edge);
        }
        for (int y = area.Position.Y + edge; y < area.End.Y - edge; y += run)
        {
            int height = Math.Min(run, area.End.Y - edge - y);
            Piece(canvas, WindowSkin.LeftEdge, area.Position.X, y, edge, height);
            Piece(canvas, WindowSkin.RightEdge, area.End.X - edge, y, edge, height);
        }
    }

    /// <summary>
    /// A piece of the skin, drawn from the magnified picture: the picture is twice the skin's own size, so the
    /// piece's place and its size are doubled and the piece is drawn at the screen's own scale.
    /// </summary>
    private void Piece(CanvasItem canvas, (int X, int Y, int Width, int Height) piece, int x, int y, int width, int height) =>
        canvas.DrawTextureRectRegion(Skin, new Rect2(x, y, width, height),
            new Rect2(piece.X * 2, piece.Y * 2, width * 2, height * 2));
}
