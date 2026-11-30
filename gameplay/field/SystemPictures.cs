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

    /// <summary>A rectangle of picture <paramref name="picture"/> drawn with palette <paramref name="palette"/>; colour 0 transparent.</summary>
    public RasterImage Cut(int picture, int x, int y, int width, int height, int palette)
    {
        var image = new RasterImage(width, height);
        var colours = _palettes[palette];
        for (int v = 0; v < height; v++)
            for (int u = 0; u < width; u++)
            {
                int px = x + u, index = (_pictures[picture][((y + v) * Size + px) / 2] >> (px % 2 * 4)) & 0xF;
                image.SetPixel(u, v, FieldVram.Colour(colours[index]));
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

    /// <summary>Character <paramref name="character"/>'s face (0..7), 32 by 32.</summary>
    public RasterImage Face(int character)
    {
        if (character < 0 || character >= Faces) throw new ArgumentOutOfRangeException(nameof(character));
        return Cut(FacePicture, character * FaceSize, 0, FaceSize, FaceSize, FacePalette + character);
    }
}
