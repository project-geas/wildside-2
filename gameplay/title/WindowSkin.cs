// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using Wol.Engine.Imaging;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Title;

/// <summary>
/// One of the window skins SYS/WICON.BIN on disc 1 holds. The file starts with a table of 32-bit offsets: the first
/// points at the skins' colours (one 256-colour row of 0x200 bytes a skin, of which the first 16 are used), the next
/// five at each skin's picture, compressed (<see cref="Lzss"/>) to 64 by 72 pixels of 4 bits. A picture's first 64 lines
/// are the background, tiled across a window; its last 8 lines hold the border pieces (<see cref="TopEdge"/> and the
/// rest). Skin 1, dark marble with gold borders, is the start menu's.
/// </summary>
public sealed class WindowSkin
{
    public const string File = "SYS/WICON.BIN";
    public const int Count = 5, Width = 64, Height = 72, Edge = 4, StartMenu = 1;
    private const int ColoursOffset = 0x20, ColoursStride = 0x200;

    /// <summary>The background tile, 64 by 64.</summary>
    public static readonly (int X, int Y, int Width, int Height) Background = (0, 0, 64, 64);
    /// <summary>The border pieces: 8-pixel runs of the 4-pixel top and bottom edges, and of the left and right edges.</summary>
    public static readonly (int X, int Y, int Width, int Height) TopEdge = (0, 64, 8, Edge), BottomEdge = (8, 64, 8, Edge),
        LeftEdge = (16, 64, Edge, 8), RightEdge = (24, 64, Edge, 8);

    /// <summary>The skin's picture, transparent where its colour is 0.</summary>
    public RasterImage Picture { get; }

    private WindowSkin(RasterImage picture) => Picture = picture;

    /// <summary>Decodes skin <paramref name="skin"/> (0 to 4) from the verified WICON.BIN.</summary>
    public static WindowSkin Decode(byte[] wicon, int skin)
    {
        if (skin < 0 || skin >= Count) throw new ArgumentOutOfRangeException(nameof(skin));
        if (wicon.Length < 4 * (Count + 1) || BitConverter.ToInt32(wicon, 0) != ColoursOffset)
            throw new InvalidDataException("The window skins do not start with their table.");
        int colours = ColoursOffset + skin * ColoursStride;
        byte[] packed = Lzss.Decode(wicon, BitConverter.ToInt32(wicon, 4 * (skin + 1)));
        if (packed.Length != Width * Height / 2) throw new InvalidDataException("A window skin did not decode at its retail size.");
        var picture = new RasterImage(Width, Height);
        for (int i = 0; i < Width * Height; i++)
        {
            int index = (packed[i / 2] >> (i % 2 * 4)) & 0x0F;
            ushort value = BitConverter.ToUInt16(wicon, colours + index * 2);
            picture.SetPixel(i % Width, i / Width, index == 0
                ? new Rgba32(0, 0, 0, 0)
                : new Rgba32((byte)((value & 31) * 255 / 31), (byte)((value >> 5 & 31) * 255 / 31), (byte)((value >> 10 & 31) * 255 / 31), 255));
        }
        return new WindowSkin(picture);
    }
}
