// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using Wol.Engine.Imaging;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Title;

/// <summary>
/// The three company logos shown before the title screen, decoded from <c>SCUS_944.84</c> on disc 1:
/// Sony Computer Entertainment America Presents, Contrail, and Media.Vision. Each is stored as an LZSS-compressed
/// PlayStation image preceded by a 512-byte 15-bit colour table.
/// </summary>
public sealed class LogoArt
{
    public const string File = "SCUS_944.84";
    public const int Width = 640, Height = 480;

    private const int SceaPalette = 0x4F2C, SceaStream = 0x512C;
    private const int ContrailPalette = 0x6BC4, ContrailStream = 0x6DC4;
    private const int MediaVisionPalette = 0xB5B4, MediaVisionStream = 0xB7B4;
    private const int MediaVisionArcPalette = 0xDEE0, MediaVisionArcStream = 0xE0E0;

    /// <summary>The three 640 by 480 company logo screens in boot order.</summary>
    public IReadOnlyList<RasterImage> Logos { get; }

    private LogoArt(IReadOnlyList<RasterImage> logos) => Logos = logos;

    /// <summary>Decodes the three company logos from the verified <c>SCUS_944.84</c> executable.</summary>
    public static LogoArt Decode(byte[] bootExecutable) => new([
        DecodeScea(bootExecutable),
        DecodeContrail(bootExecutable),
        DecodeMediaVision(bootExecutable),
    ]);

    private static RasterImage DecodeScea(byte[] exe)
    {
        byte[] raw = Lzss.Decode(exe, SceaStream);
        if (raw.Length != 256 * 256 / 2) throw new InvalidDataException("The SCEA logo did not decode at its retail size.");
        var palette = ReadPalette(exe, SceaPalette, 16);
        var image = Black();
        Blit4Bit(raw, palette, image, srcY: 0, rows: 64, dstX: 64, dstY: 208);
        Blit4Bit(raw, palette, image, srcY: 64, rows: 64, dstX: 320, dstY: 208);
        return image;
    }

    private static RasterImage DecodeContrail(byte[] exe)
    {
        byte[] raw = Lzss.Decode(exe, ContrailStream);
        if (raw.Length != 256 * 256) throw new InvalidDataException("The Contrail logo did not decode at its retail size.");
        var palette = ReadPalette(exe, ContrailPalette, 256);
        var image = Black();
        for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                byte index = raw[y * 256 + x];
                if (index != 0) image.SetPixel(222 + x, 71 + y, palette[index]);
            }
        return image;
    }

    private static RasterImage DecodeMediaVision(byte[] exe)
    {
        byte[] textRaw = Lzss.Decode(exe, MediaVisionStream);
        byte[] arcRaw = Lzss.Decode(exe, MediaVisionArcStream);
        if (textRaw.Length != 256 * 256 / 2 || arcRaw.Length != 256 * 256 / 2)
            throw new InvalidDataException("The Media.Vision logo did not decode at its retail size.");
        var textPalette = ReadPalette(exe, MediaVisionPalette, 16);
        var arcPalette = ReadPalette(exe, MediaVisionArcPalette, 16);
        var image = Black();
        Blit4Bit(textRaw, textPalette, image, srcY: 0, rows: 128, dstX: 64, dstY: 154);
        Blit4Bit(textRaw, textPalette, image, srcY: 128, rows: 128, dstX: 320, dstY: 154);
        Blit4Bit(arcRaw, arcPalette, image, srcY: 0, rows: 128, dstX: 64, dstY: 160);
        Blit4Bit(arcRaw, arcPalette, image, srcY: 128, rows: 128, dstX: 320, dstY: 128);
        return image;
    }

    private static RasterImage Black()
    {
        var image = new RasterImage(Width, Height);
        var black = new Rgba32(0, 0, 0, 255);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++) image.SetPixel(x, y, black);
        return image;
    }

    private static void Blit4Bit(byte[] packed, Rgba32[] palette, RasterImage into, int srcY, int rows, int dstX, int dstY)
    {
        for (int row = 0; row < rows; row++)
        {
            int sy = srcY + row, dy = dstY + row;
            if ((uint)dy >= Height) continue;
            for (int x = 0; x < 256; x++)
            {
                int dx = dstX + x;
                if ((uint)dx >= Width) continue;
                byte b = packed[sy * 128 + (x >> 1)];
                int index = (x & 1) == 0 ? b & 0x0F : (b >> 4) & 0x0F;
                if (index != 0) into.SetPixel(dx, dy, palette[index]);
            }
        }
    }

    private static Rgba32[] ReadPalette(byte[] data, int offset, int count)
    {
        var colours = new Rgba32[count];
        for (int i = 0; i < count; i++)
        {
            ushort v = BitConverter.ToUInt16(data, offset + i * 2);
            colours[i] = v == 0
                ? new Rgba32(0, 0, 0, 0)
                : new Rgba32((byte)((v & 31) * 255 / 31), (byte)((v >> 5 & 31) * 255 / 31), (byte)((v >> 10 & 31) * 255 / 31));
        }
        return colours;
    }
}
