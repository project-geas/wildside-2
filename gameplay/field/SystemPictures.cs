// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.IO;
using Wol.Engine.Imaging;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// The system pictures of SYS/SY0.BIN on disc 1: the game's own font, button and item icons, the characters' faces and
/// effect sprites, as five 4-bit pictures of 256 by 256 with a table of 16-colour palettes.
/// </summary>
/// <remarks>
/// Found by data inspection. The file starts with six 32-bit addresses from <see cref="LoadAddress"/> (the first is
/// 0x801E0100): the palettes (0x1A00 bytes, 208 palettes of 16 PlayStation colours) and five pictures, each LZSS
/// (<see cref="Lzss"/>) of 0x8000 bytes, 256 by 256 pixels of 4 bits, low nibble first. Picture 3 starts with a row of
/// eight 32 by 32 faces in character order (Ashley, Brad, Lilka, Tim, Kanon, Marivel, Anastasia, Lucied). Which
/// palette a face takes was found against the footage of the name entry screen: of the 208, palette 48 + n matches
/// face n best for Ashley, Brad and Lilka (longplay 238.5 s, 1890.8 s, 3550.5 s), in that order.
/// </remarks>
public sealed class SystemPictures
{
    public const string File = "SYS/SY0.BIN";
    public const uint LoadAddress = 0x801E0000;
    public const int Pictures = 5, Size = 256, FaceSize = 32, Faces = 8, FacePicture = 3, FacePalette = 48;
    private const int PaletteBytes = 32;

    private readonly byte[][] _pictures;
    private readonly ushort[][] _palettes;

    private SystemPictures(byte[][] pictures, ushort[][] palettes) { _pictures = pictures; _palettes = palettes; }

    public static SystemPictures Decode(byte[] file)
    {
        int Section(int i) => (int)(BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(4 * i)) - LoadAddress);
        int colours = Section(0), first = Section(1);
        if (colours <= 0 || first <= colours || first > file.Length) throw new InvalidDataException("SY0.BIN does not start with its table.");
        var palettes = new ushort[(first - colours) / PaletteBytes][];
        for (int p = 0; p < palettes.Length; p++)
        {
            palettes[p] = new ushort[16];
            for (int c = 0; c < 16; c++) palettes[p][c] = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(colours + p * PaletteBytes + 2 * c));
        }
        var pictures = new byte[Pictures][];
        for (int i = 0; i < Pictures; i++)
        {
            pictures[i] = Lzss.Decode(file, Section(i + 1));
            if (pictures[i].Length != Size * Size / 2) throw new InvalidDataException($"SY0.BIN picture {i} is not 256 by 256 of 4 bits.");
        }
        return new SystemPictures(pictures, palettes);
    }

    /// <summary>A rectangle of picture <paramref name="picture"/> drawn with palette <paramref name="palette"/>; the
    /// texels of colour index 0 are not drawn.</summary>
    /// <remarks>
    /// The PlayStation does not draw the texels of colour index 0 of a four-bit texture, and the system pictures are
    /// four-bit: the menu's command icons show the window's marble between their colours and the portraits of the
    /// party panel melt into it (the manual's photograph of the menu, page 18). The palettes also keep bit 15 of every
    /// colour, the PlayStation's semi-transparent flag, which these graphics do not use: the item icons of the shop
    /// and the portraits are drawn opaque in the retail (the manual's photographs of both screens), so the colour is
    /// the low fifteen bits.
    /// </remarks>
    public RasterImage Cut(int picture, int x, int y, int width, int height, int palette)
    {
        var image = new RasterImage(width, height);
        var colours = _palettes[palette];
        for (int v = 0; v < height; v++)
            for (int u = 0; u < width; u++)
            {
                int px = x + u, index = (_pictures[picture][((y + v) * Size + px) / 2] >> (px % 2 * 4)) & 0xF;
                image.SetPixel(u, v, index == 0 ? FieldVram.Colour(0)
                    : FieldVram.Colour((ushort)(colours[index] & 0x7FFF)));
            }
        return image;
    }

    /// <summary>The 4-bit colour index at (<paramref name="x"/>, <paramref name="y"/>) of picture <paramref name="picture"/>.</summary>
    public int Index(int picture, int x, int y)
    {
        if ((uint)picture >= Pictures || (uint)x >= Size || (uint)y >= Size) throw new ArgumentOutOfRangeException(nameof(picture), $"({picture}, {x}, {y}) is not a system picture pixel.");
        return (_pictures[picture][(y * Size + x) / 2] >> (x % 2 * 4)) & 0xF;
    }

    /// <summary>Picture 2's item icons: item n's 12 by 12 cell at (n mod 21, n ÷ 21), in palette 32 + its icon byte
    /// (<see cref="ItemNames.Icon"/>). The palette was found in SCR.BIN's unused module 1 (0x80179AE4: the colour table
    /// column (byte + 17) × 16, row 480) and by inspection: of palette 32 + byte and 32 + 16 × byte, only the first leaves
    /// every icon's ground clear. The grid's width is settled by the data: the sheet's art runs the whole 252 by 252 of the
    /// picture (21 cells of 12), and the items stand in it in their own order — the three berries (0, 1, 2) share one
    /// picture, the "Lucky Card" (19) has a card's, the three crests (20, 21, 22) have three of their own and the four
    /// "Crest Cap" (24–27) one, with the next item's picture after them. Twenty cells to a row would put the crests and
    /// the caps on one another's cells.</summary>
    public const int ItemIconPicture = 2, ItemIconSize = 12, ItemIconColumns = 21, ItemIconPalette = 32;

    public RasterImage ItemIcon(int item, byte icon) =>
        Cut(ItemIconPicture, item % ItemIconColumns * ItemIconSize, item / ItemIconColumns * ItemIconSize, ItemIconSize, ItemIconSize, ItemIconPalette + icon);

    /// <summary>
    /// The Auto screen's checkbox: the executable's marker routine (0x800838CC) draws a twelve by twelve sprite of
    /// picture 1 at the u 72, the v 224 when the box is ticked and the v 236 when it is empty, in the palette 0x1F5
    /// (the system's palette 53).
    /// </summary>
    public const int AutoMarkerPicture = 1, AutoMarkerSize = 12, AutoMarkerColumn = 72, AutoMarkerRow = 224,
        AutoMarkerPalette = 53;

    /// <summary>
    /// The equip screen's arrows: the executable's arrow drawer (0x80082EB0) draws an eight by twelve sprite of
    /// picture 1 at the u = ((frame % 8) / 2) * 8 (four animation frames: u = 0, 8, 16, 24), the v 224 for the one
    /// that points up and the v 236 for the one that points down, in the palette 0x1F1 (the system's palette 49).
    /// </summary>
    public const int ArrowPicture = 1, ArrowWidth = 8, ArrowHeight = 12, ArrowColumn = 8, ArrowRow = 224,
        ArrowFrames = 4, ArrowPalette = 49;

    /// <summary>The equip screen's arrow of the frame <paramref name="frame"/>, pointing up or down.</summary>
    public RasterImage Arrow(int frame, bool up) => Cut(ArrowPicture, ArrowColumn * (frame % ArrowFrames),
        ArrowRow + (up ? 0 : ArrowHeight), ArrowWidth, ArrowHeight, ArrowPalette);

    /// <summary>The Auto screen's checkbox, ticked or empty.</summary>
    public RasterImage AutoMarker(bool ticked) => Cut(AutoMarkerPicture, AutoMarkerColumn,
        AutoMarkerRow + (ticked ? 0 : AutoMarkerSize), AutoMarkerSize, AutoMarkerSize, AutoMarkerPalette);

    /// <summary>
    /// The main menu's command icons: picture 1's 16 by 16 cells in the row 16, the cell of the command at
    /// (64 + 16·index, 16), and the same pictures in the row 140 as 20 by 20 cells, the cell of the command at
    /// (20·index, 140). Each icon has a palette of its own, 48 + index.
    /// </summary>
    /// <remarks>
    /// Read from the executable's module of the menu (the routine 0x8008DF44): the command's icon is drawn as a sprite
    /// of 16 by 16 at u = 64 + 16·index, v = 16, in the palette 0x1F0 + index, or as one of 20 by 20 at u = 20·index,
    /// v = 140 in the same palette; the index is the command's own word number (the order table at 0x800EBF94), so
    /// the commands show the bag, the vest, the horn, the heart, the arrows, the horn, the book and the controller.
    /// The palette is the one the boot puts at the icons' colour column (the executable's 0x80030434 puts the
    /// system's palette 48 at VRAM 288, 480, the column 18 the icon's colour 0x1F0 + index names), and the manual's
    /// photograph of the menu (page 18) agrees: the heart and the horn are the ones of the palettes 51 and 53.
    /// </remarks>
    public const int CommandIconPicture = 1, CommandIconSize = 16, CommandIconBigSize = 20, CommandIconRow = 16,
        CommandIconBigRow = 140, CommandIconColumn = 64, CommandIconPalette = 48;

    /// <summary>The main menu's command icon <paramref name="index"/>: the 16 by 16 cell, or the 20 by 20 one.</summary>
    public RasterImage CommandIcon(int index, bool big) => big
        ? Cut(CommandIconPicture, CommandIconBigSize * index, CommandIconBigRow, CommandIconBigSize, CommandIconBigSize, CommandIconPalette + index)
        : Cut(CommandIconPicture, CommandIconColumn + CommandIconSize * index, CommandIconRow, CommandIconSize, CommandIconSize, CommandIconPalette + index);

    /// <summary>
    /// The icons of the twenty-four field tools: picture 1's 16 by 16 cells, the tool's cell at
    /// (16·(tool ÷ 3), 72 + 16·(tool mod 3)), in the palette 48 + tool.
    /// </summary>
    /// <remarks>
    /// Read from the executable's code (the user's allowed last resort): the routine 0x800837AC, which draws the
    /// main menu's Tools cell, takes the tool's number and divides it by three for the cell's column and takes the
    /// rest for its row, the three rows of the grid standing at 72, 88 and 104 of the picture; the palette is the
    /// tool's own, the one the boot puts at the icons' colour row (the executable's 0x80030434 puts the system's
    /// palettes 48 to 63 at the colour column 18). The manual's photograph of the menu (page 18) agrees: the cell
    /// shows a portrait in brown and tan, the colours of palette 51, the palette of the third tool.
    /// </remarks>
    public const int ToolIconPicture = 1, ToolIconSize = 16, ToolIconRow = 72, ToolIconColumns = 3, ToolIconPalette = 48,
        ToolIcons = 24;

    /// <summary>The tool <paramref name="tool"/>'s icon: the 16 by 16 cell of the grid, in the tool's own palette.</summary>
    public RasterImage ToolIcon(int tool) => Cut(ToolIconPicture, ToolIconSize * (tool / ToolIconColumns),
        ToolIconRow + ToolIconSize * (tool % ToolIconColumns), ToolIconSize, ToolIconSize, ToolIconPalette + tool);

    /// <summary>
    /// The field's small font: SYS/SY0.BIN's picture 0 carries the game's own glyphs at its bottom, the marks and the
    /// digits in the row at y 236 and the letters in the row at y 248, each cell six by eight pixels. The executable's
    /// glyph drawer (0x8007F37C) picks the cells of the two rows: the marks and the digits six pixels apart from
    /// x 184 ('-' at 184, the point at 190 and the digits from 196 to 250) and the letters six pixels apart from
    /// x 0 ('A' at 0, 'Z' at 150, '%' at 156, the cell of a sign it has no glyph for at 174, '(' at 240 and ')' at 246).
    /// </summary>
    /// <remarks>
    /// The drawer counts the letters twice the cell's place (twelve times the index, half a texel a step) and the digits
    /// once (six pixels a step from 184); the sheet's cells are the ones above, which the drawer's own places name.
    /// </remarks>
    public const int SmallFontPicture = 0, SmallFontWidth = 6, SmallFontHeight = 8;
    /// <summary>How far the small font moves on after a character: the retail's advance (the global at 0x800F5D14, six
    /// for the party panel's rows).</summary>
    public const int SmallFontAdvance = 6;
    /// <summary>The system's palettes the field's small font is written in: the green of the labels (9), the gold of a
    /// full HP (13), the red of a low one (11) and the white of the other numbers (14). Each of them holds its ink at
    /// the colour 8 and the shadow the sheet carries under the glyphs at the colour 4.</summary>
    public const int LabelPalette = 9, HpFullPalette = 13, HpLowPalette = 11, ValuePalette = 14;
    /// <summary>The palettes the field's colour table sends its colours to: the executable's table (its first copy in
    /// the file at 0x800EB1E8, the live one at 0x800FB1E8) holds the palette 14 for the colour 0, the 13 for the 1, the
    /// 12 for the 2, the 11 for the 3, the 10 for the 4, the 9 for the 5 and the 8 for the 6. The grey of the colour 4
    /// and the near-black of the colour 6 are the two the other constants do not name.</summary>
    public const int GreyPalette = 10, EmptyPalette = 8;

    /// <summary>The cell of <paramref name="code"/> in the field's small font.</summary>
    public static (int X, int Y) SmallGlyph(char code) => code switch
    {
        '-' or '.' => (184, 236),
        '/' => (190, 236),
        >= '0' and <= '9' => (184 + 6 * (code - '.'), 236),
        >= 'A' and <= 'Z' => (6 * (code - 'A'), 248),
        '%' => (156, 248),
        '(' => (240, 248),
        ')' => (246, 248),
        _ => (174, 248),
    };

    /// <summary>Character <paramref name="character"/>'s face (0..7), 32 by 32.</summary>
    public RasterImage Face(int character)
    {
        if (character < 0 || character >= Faces) throw new ArgumentOutOfRangeException(nameof(character));
        return Cut(FacePicture, character * FaceSize, 0, FaceSize, FaceSize, FacePalette + character);
    }

    /// <summary>
    /// The field actor ground shadow (0x80063380–0x80063664): a 16 by 16 4-bit sprite at (240, 16) of picture 1
    /// (VRAM (896, 256), uploaded at 0x800303B0) in palette 25 (CLUT 0x7E4A = (160, 505), uploaded at 0x80030384),
    /// drawn with PS1 subtractive blending (abr = 2) and RGB modulation (48, 48, 48).
    /// </summary>
    public const int ActorShadowPicture = 1, ActorShadowX = 240, ActorShadowY = 16, ActorShadowSize = 16, ActorShadowPalette = 25;

    /// <summary>The 16 by 16 field actor ground shadow sprite.</summary>
    public RasterImage ActorShadow() => Cut(ActorShadowPicture, ActorShadowX, ActorShadowY, ActorShadowSize, ActorShadowSize, ActorShadowPalette);
}
