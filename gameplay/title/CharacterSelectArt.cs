// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using Wol.Engine.Imaging;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Title;

/// <summary>
/// The pictures of the CHARACTER SELECT screen that follows New Game's opening movie, as SYS/UTIL.OVR on disc 1 holds
/// them in one picture pack at 0x42000: a table of four 32-bit offsets from the pack's start (the first is 0x40, the
/// table's size), then four pictures, each a 256-colour palette (0x200 bytes of 15-bit colours, 0 transparent) followed
/// by its 8-bit pixels compressed (<see cref="Lzss"/>). The first picture is the 320 by 224 background with the
/// CHARACTER SELECT letters drawn in; the other three are the 110 by 160 cards of Ashley, Brad and Lilka in that order
/// (character numbers 0, 1, 2), each a portrait over its caption ("A young man ready for action", "A former hero now
/// war criminal", "A sorceress just getting started") in a light frame with transparent rounded corners.
/// </summary>
/// <remarks>
/// Found by data inspection: the table's four offsets each lead to a palette whose next 32-bit word is a compressed
/// size, 0x11800 (320 × 224) for the first and 0x44C0 (110 × 160) for the others; the widths are the ones at which the
/// pictures decode to the footage's background and cards. Nothing in the pack records the widths.
/// </remarks>
public sealed class CharacterSelectArt
{
    public const string File = "SYS/UTIL.OVR";
    private const int Pack = 0x42000, Entries = 4, TableSize = 0x40, PaletteSize = 0x200;
    public const int BackgroundWidth = 320, BackgroundHeight = 224, CardWidth = 110, CardHeight = 160;

    /// <summary>The background with the CHARACTER SELECT letters.</summary>
    public RasterImage Background { get; }
    /// <summary>The cards by character number: 0 Ashley, 1 Brad, 2 Lilka.</summary>
    public IReadOnlyList<RasterImage> Cards { get; }

    private CharacterSelectArt(RasterImage background, RasterImage[] cards)
    {
        Background = background;
        Cards = cards;
    }

    /// <summary>Decodes the pictures from the verified UTIL.OVR. Throws <see cref="InvalidDataException"/> when they do not decode.</summary>
    public static CharacterSelectArt Decode(byte[] util)
    {
        if (util.Length < Pack + TableSize || BitConverter.ToInt32(util, Pack) != TableSize)
            throw new InvalidDataException("The character select pictures do not start with their table.");
        var pictures = new RasterImage[Entries];
        for (int i = 0; i < Entries; i++)
        {
            var (width, height) = i == 0 ? (BackgroundWidth, BackgroundHeight) : (CardWidth, CardHeight);
            pictures[i] = Picture(util, Pack + BitConverter.ToInt32(util, Pack + 4 * i), width, height);
        }
        return new CharacterSelectArt(pictures[0], pictures[1..]);
    }

    private static RasterImage Picture(byte[] util, int offset, int width, int height)
    {
        if (offset + PaletteSize + 4 > util.Length) throw new InvalidDataException("A character select picture lies outside its file.");
        byte[] indices = Lzss.Decode(util, offset + PaletteSize);
        if (indices.Length != width * height) throw new InvalidDataException("A character select picture did not decode at its retail size.");
        var colours = new Rgba32[256];
        for (int i = 0; i < 256; i++)
        {
            ushort value = BitConverter.ToUInt16(util, offset + i * 2);
            colours[i] = value == 0
                ? new Rgba32(0, 0, 0, 0)
                : new Rgba32((byte)((value & 31) * 255 / 31), (byte)((value >> 5 & 31) * 255 / 31), (byte)((value >> 10 & 31) * 255 / 31));
        }
        var picture = new RasterImage(width, height);
        for (int i = 0; i < indices.Length; i++) picture.SetPixel(i % width, i / width, colours[indices[i]]);
        return picture;
    }
}
