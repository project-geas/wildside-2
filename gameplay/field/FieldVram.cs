// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using Wol.Engine.Imaging;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// The PlayStation's 1024 by 512 halfwords of video memory as a field room fills it (<see cref="FieldRoom.Vram"/>),
/// and the GPU's texel fetch through a texture page and a colour table. Sprite parts drawn from video memory are
/// rasterised here (<see cref="Picture"/>).
/// </summary>
public sealed class FieldVram : ISpritePictures
{
    public const int Width = 1024, Height = 512;

    private readonly ushort[] _words = new ushort[Width * Height];

    /// <summary>Copies <paramref name="pixels"/> (little-endian halfwords, row by row) to the rectangle at
    /// (<paramref name="x"/>, <paramref name="y"/>), <paramref name="width"/> halfwords wide.</summary>
    public void Upload(int x, int y, int width, int height, ReadOnlySpan<byte> pixels)
    {
        if (x < 0 || y < 0 || width <= 0 || height <= 0 || x + width > Width || y + height > Height)
            throw new InvalidDataException($"A video memory upload ({x},{y} {width}x{height}) lies outside video memory.");
        if (pixels.Length < width * height * 2) throw new InvalidDataException($"A video memory upload of {width}x{height} has {pixels.Length} bytes.");
        for (int row = 0; row < height; row++)
            for (int column = 0; column < width; column++)
                _words[(y + row) * Width + x + column] = (ushort)(pixels[2 * (row * width + column)] | pixels[2 * (row * width + column) + 1] << 8);
    }

    /// <summary>The halfword at (<paramref name="x"/>, <paramref name="y"/>); the scripts' colour-table edits write it.</summary>
    public ushort this[int x, int y]
    {
        get => _words[y * Width + x];
        set => _words[y * Width + x] = value;
    }

    /// <summary>All of video memory as little-endian halfwords, row by row (1024 × 512 × 2 bytes).</summary>
    public byte[] ToBytes()
    {
        var bytes = new byte[_words.Length * 2];
        Buffer.BlockCopy(_words, 0, bytes, 0, bytes.Length);
        return bytes;
    }

    /// <summary>Whether any halfword of the 64 by 256 texture page at (<paramref name="x"/>, <paramref name="y"/>) is not 0.</summary>
    public bool PageHolds(int x, int y)
    {
        for (int row = y; row < y + 256 && row < Height; row++)
            for (int column = x; column < x + 64 && column < Width; column++)
                if (_words[row * Width + column] != 0) return true;
        return false;
    }

    /// <summary>
    /// The colour the GPU fetches for texel (<paramref name="u"/>, <paramref name="v"/>) of the texture page word
    /// <paramref name="page"/> (bits 0–3 x / 64, bit 4 y / 256, bits 7–8 depth: 4-bit, 8-bit or 15-bit) through the colour
    /// table word <paramref name="clut"/> (x / 16 in bits 0–5, y in bits 6–14). u and v wrap at 256 as on the GPU.
    /// </summary>
    public ushort Texel(ushort page, ushort clut, int u, int v)
    {
        int pageX = (page & 0x0F) * 64, pageY = (page >> 4 & 1) * 256, depth = page >> 7 & 3;
        int clutX = (clut & 0x3F) * 16, clutY = clut >> 6 & 0x1FF;
        u &= 0xFF; v &= 0xFF;
        int row = (pageY + v) * Width;
        switch (depth)
        {
            case 0:
            {
                int index = _words[row + ((pageX + u / 4) & (Width - 1))] >> (u % 4 * 4) & 0x0F;
                return _words[clutY * Width + clutX + index];
            }
            case 1:
            {
                int index = _words[row + ((pageX + u / 2) & (Width - 1))] >> (u % 2 * 8) & 0xFF;
                return _words[clutY * Width + ((clutX + index) & (Width - 1))];
            }
            default:
                return _words[row + ((pageX + u) & (Width - 1))];
        }
    }

    /// <summary>A sprite part drawn from video memory: its texture page, colour table (bit 15 of the clut word is not a
    /// GPU bit: it marks the part semi-transparent, <see cref="SpritePart.SemiTransparent"/>) and texel rectangle;
    /// <paramref name="texels"/> keeps only the texels without or with bit 15.</summary>
    public RasterImage Picture(SpritePart part, SpriteTexels texels = SpriteTexels.All)
    {
        var picture = new RasterImage(part.Width, part.Height);
        for (int y = 0; y < part.Height; y++)
            for (int x = 0; x < part.Width; x++)
            {
                ushort texel = Texel(part.Source, (ushort)(part.Clut & 0x7FFF), part.U + x, part.V + y);
                bool blended = (texel & 0x8000) != 0;
                if (texels == SpriteTexels.All || blended == (texels == SpriteTexels.Blended)) picture.SetPixel(x, y, Colour(texel));
            }
        return picture;
    }

    /// <summary>A 15-bit PlayStation colour as a textured primitive draws it: colour 0 is not drawn; the others are
    /// opaque (a semi-transparent part's blended texels are drawn by their blend rule, see <see cref="SpritePart.SemiTransparent"/>).</summary>
    public static Rgba32 Colour(ushort value) => value == 0
        ? new Rgba32(0, 0, 0, 0)
        : new Rgba32((byte)((value & 31) * 255 / 31), (byte)((value >> 5 & 31) * 255 / 31), (byte)((value >> 10 & 31) * 255 / 31), 255);
}
