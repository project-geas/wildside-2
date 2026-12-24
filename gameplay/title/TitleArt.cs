// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using Wol.Engine.Imaging;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Title;

/// <summary>
/// The title screen's pictures, as EXE/OPENING.EXE on disc 1 holds them compressed (<see cref="Lzss"/>): the 640 by 512
/// title picture (8 bits a pixel, its 256 colours stored just before it), whose 480 shown lines carry the logo and
/// copyright and whose last 32 lines the PUSH START BUTTON sprite; and the title's 256 by 256 font sheet, four 1-bit
/// glyph sets in one 4-bit picture, of which the third bit is the small set the menu is written in.
/// </summary>
public sealed class TitleArt
{
    public const string File = "EXE/OPENING.EXE";
    private const int FontStream = 0xA04, Palette = 0x4B88, ScreenStream = 0x4D88;
    public const int Width = 640, Height = 512, ShownLines = 480;
    /// <summary>Glyph cells of the menu font: 8 pixels wide on a 12-line pitch, 32 codes a row from line 128.</summary>
    public const int GlyphWidth = 8, GlyphHeight = 12, GlyphTop = 128;

    /// <summary>The whole title picture, transparent where its colour is 0.</summary>
    public RasterImage Screen { get; }
    /// <summary>Where the PUSH START BUTTON sprite lies in <see cref="Screen"/>, below the shown lines.</summary>
    public (int X, int Y, int Width, int Height) PushStart { get; }
    /// <summary>The menu font: white glyphs on transparency.</summary>
    public RasterImage Font { get; }

    private TitleArt(RasterImage screen, (int, int, int, int) pushStart, RasterImage font)
    {
        Screen = screen;
        PushStart = pushStart;
        Font = font;
    }

    /// <summary>The cell of character <paramref name="code"/> (32 to 126) in <see cref="Font"/>.</summary>
    public static (int X, int Y) Glyph(char code) => ((code & 31) * GlyphWidth, GlyphTop + (code >> 5) * GlyphHeight);

    /// <summary>
    /// The font with the PlayStation's magnification (the texture page's bit 0, the GTE's texpage command 0xA0):
    /// the GPU reads the four texels round the point and mixes them, so a glyph's edge is a soft gradient and
    /// not the hard step a nearest fetch gives. The footage's letters are that gradient: the name entry's
    /// prompt at 240.5 s of the longplay, whose 'E' stands a pixel lower and half a tone lighter at the top
    /// than ours does.
    /// </summary>
    public static RasterImage Magnified(RasterImage source)
    {
        var magnified = new RasterImage(source.Width * 2, source.Height * 2);
        for (int y = 0; y < magnified.Height; y++)
            for (int x = 0; x < magnified.Width; x++)
            {
                float u = (x - 0.5f) / 2f, v = (y - 0.5f) / 2f;
                int x0 = (int)Math.Floor(u), y0 = (int)Math.Floor(v);
                float fx = u - x0, fy = v - y0;
                var c00 = Texel(source, x0, y0);
                var c10 = Texel(source, x0 + 1, y0);
                var c01 = Texel(source, x0, y0 + 1);
                var c11 = Texel(source, x0 + 1, y0 + 1);
                // A transparent texel takes no part in the mix, as the GPU's magnification does.
                float w00 = c00.Alpha > 0 ? (1 - fx) * (1 - fy) : 0, w10 = c10.Alpha > 0 ? fx * (1 - fy) : 0;
                float w01 = c01.Alpha > 0 ? (1 - fx) * fy : 0, w11 = c11.Alpha > 0 ? fx * fy : 0;
                float sum = w00 + w10 + w01 + w11;
                if (sum <= 0) { magnified.SetPixel(x, y, new Rgba32(0, 0, 0, 0)); continue; }
                float r = (c00.Red * w00 + c10.Red * w10 + c01.Red * w01 + c11.Red * w11) / sum;
                float g = (c00.Green * w00 + c10.Green * w10 + c01.Green * w01 + c11.Green * w11) / sum;
                float b = (c00.Blue * w00 + c10.Blue * w10 + c01.Blue * w01 + c11.Blue * w11) / sum;
                magnified.SetPixel(x, y, new Rgba32((byte)r, (byte)g, (byte)b, (byte)(255 * sum)));
            }
        return magnified;
    }

    /// <summary>The sheet's texel at a place, transparent outside it.</summary>
    private static Rgba32 Texel(RasterImage source, int x, int y) =>
        (uint)x < (uint)source.Width && (uint)y < (uint)source.Height
            ? source.Pixel(x, y)
            : new Rgba32(0, 0, 0, 0);

    /// <summary>
    /// How far the menu font moves on after a letter: seven pixels, the advance the game gives this font. The
    /// executable's field text writer (0x8007F5C8) adds the advance it keeps at 0x800F5D14 after every character it
    /// draws, and the sixty-five places that write in this font set that advance to eight, which the writer turns into
    /// seven; the sheet holds no widths of its own, so the font steps by that much whatever the glyph. The manual's
    /// party panel agrees: the widths of its three names fit a fixed seven a letter and not the ink's own width.
    /// </summary>
    public const int AdvanceWidth = 7;

    /// <summary>
    /// How far the menu font moves on after a space: six pixels, one less than a letter. The sheet's own space cell is
    /// blank, so the space is the one character whose advance the footage can settle, and it does: written from column
    /// 8, the name entry's prompt "Enter the name for Musketeer B." (five spaces) stands at the footage's columns 8,
    /// 51, 76, 112, 137, 206 and 216 with a space of six and a letter of seven, and every one of its eighteen ink runs
    /// lands within a column of the footage's own. A space of seven puts the words a column further on after each of
    /// the five spaces and off the footage's by three columns by the end. The mysterious girl's prompt, whose letters
    /// are narrow as well as many, agrees to a column.
    /// </summary>
    public const int SpaceAdvanceWidth = 6;

    /// <summary>How far the menu font moves on after <paramref name="code"/>.</summary>
    public static int Advance(char code) => code == ' ' ? SpaceAdvanceWidth : AdvanceWidth;

    /// <summary>The width <paramref name="text"/> takes in the menu font.</summary>
    public int Measure(string text)
    {
        int width = 0;
        foreach (char code in text) width += Advance(code);
        return width;
    }
    private static readonly Rgba32 Transparent = new(0, 0, 0, 0);

    /// <summary>Decodes the pictures from the verified OPENING.EXE. Throws <see cref="InvalidDataException"/> when they do not decode.</summary>
    public static TitleArt Decode(byte[] opening)
    {
        byte[] indices = Lzss.Decode(opening, ScreenStream);
        if (indices.Length != Width * Height) throw new InvalidDataException("The title picture did not decode at its retail size.");
        var colours = new Rgba32[256];
        for (int i = 0; i < 256; i++) colours[i] = Colour(BitConverter.ToUInt16(opening, Palette + i * 2));
        var screen = new RasterImage(Width, Height);
        for (int i = 0; i < indices.Length; i++) screen.SetPixel(i % Width, i / Width, colours[indices[i]]);

        // The sprite is whatever differs from the background in the lines below the shown picture.
        var background = screen.Pixel(Width - 1, ShownLines);
        int left = Width, top = Height, right = -1, bottom = -1;
        for (int y = ShownLines; y < Height; y++)
            for (int x = 0; x < Width; x++)
                if (screen.Pixel(x, y) != background)
                {
                    left = Math.Min(left, x); right = Math.Max(right, x);
                    top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                }
        if (right < 0) throw new InvalidDataException("The title picture holds no PUSH START BUTTON sprite.");

        byte[] packed = Lzss.Decode(opening, FontStream);
        if (packed.Length != 256 * 256 / 2) throw new InvalidDataException("The title font did not decode at its retail size.");
        var font = new RasterImage(256, 256);
        for (int i = 0; i < packed.Length * 2; i++)
        {
            int nibble = (packed[i / 2] >> (i % 2 * 4)) & 0x0F;
            font.SetPixel(i % 256, i / 256, (nibble & 0x04) != 0 ? new Rgba32(255, 255, 255) : Transparent);
        }
        return new TitleArt(screen, (left, top, right - left + 1, bottom - top + 1), font);
    }

    /// <summary>A PlayStation 15-bit colour; 0 is transparent.</summary>
    private static Rgba32 Colour(ushort value) => value == 0
        ? new Rgba32(0, 0, 0, 0)
        : new Rgba32((byte)((value & 31) * 255 / 31), (byte)((value >> 5 & 31) * 255 / 31), (byte)((value >> 10 & 31) * 255 / 31));
}
