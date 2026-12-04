// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Battle;

/// <summary>One sprite part: a texture rectangle drawn as a quad about its anchor (corners in sprite units, × 2 world units at scale 1).</summary>
public readonly record struct BattleSpritePart(int U, int V, int Width, int Height, int Clut, bool SemiTransparent, int TexturePage, sbyte[] Corners);

/// <summary>A frame of a sprite sequence: how many game frames it shows (0 or less: the sequence stops on it) and the parts it draws.</summary>
public readonly record struct BattleSpriteFrame(int Duration, IReadOnlyList<BattleSpritePart> Parts);

/// <summary>
/// An action effect's data: a record of BTL/BATLOVR.BIN (<see cref="RecordSize"/> bytes; record <see cref="FirstEffectRecord"/>
/// + effect number ÷ 100, the loader 0x8009F37C reads it at (n ÷ 2) × 0x18000). Its first 0x10000 bytes are the data the
/// game loads to 0x801C3000 (0x8009F674): a table of 32 (offset, size) sections (0x8009D6E8), the later ones running
/// past the first 0x8000 bytes in the larger effects. Found in the game's handling of effect
/// group 1 (ShotWeapon; read as the user's allowed last resort) and checked against its data:
/// sections 0 and 1 are sprite sets (0x800B00A8, drawn by 0x800B91C8), 16 and 17 models in the units' format
/// (0x800C5C2C), 30 the colour tables (two rows of 256 colours: the effect's start, 0x800B80A0, uploads row k to (0,
/// 488 + k), 256 by 1, for k = 0 and 1, each when section 28 + k is longer than 16 bytes) and 31 the texture, LZSS,
/// one 4-bit page for x 832, y 0 (page 0x2D; the drawers take it with 0x800DBA80 at x 0x340).
/// The record's last 0x8000 bytes are the effect's code (0x801CB000), ported effect by effect elsewhere.
/// </summary>
/// <remarks>
/// <para><b>Sprite sets</b> (0x800B90E8). Four offsets from +0x10: sequences (count, first frame; 4 bytes each), frames
/// (duration, cell; 4 bytes; cell 0xFFFF keeps the last), cells (part count, first part; 4 bytes) and parts of 16 bytes:
/// u, v, palette (bit 15: semi-transparent), width, height, texture page, then four corners as signed bytes
/// (x, y in the order top left, top right, bottom left, bottom right). A sequence runs its frames and starts over
/// (0x800B8FD4).</para>
/// </remarks>
public sealed class BattleEffectData
{
    public const string File = "BTL/BATLOVR.BIN";
    public const int RecordSize = 0x18000, DataSize = 0x10000, FirstEffectRecord = 55, Sections = 32, MaxGroup = 209;
    public const int PaletteSection = 30, TextureSection = 31, PaletteLine = 488, TexturePageX = 832, TexturePageY = 0;

    private readonly byte[] _data;

    /// <summary>The texture page (256 by 256 indices of 4 bits, low nibble first) and the colour tables (512 colours, PlayStation 15-bit).</summary>
    public byte[] Texture { get; }
    public ushort[] Palettes { get; }

    private BattleEffectData(byte[] data, byte[] texture, ushort[] palettes) { _data = data; Texture = texture; Palettes = palettes; }

    /// <summary>The effect group's record from the installed BATLOVR.BIN.</summary>
    public static BattleEffectData Read(Stream file, int group)
    {
        var data = new byte[DataSize];
        file.Seek((long)(FirstEffectRecord + group) * RecordSize, SeekOrigin.Begin);
        file.ReadExactly(data);
        var (paletteAt, paletteSize) = SectionOf(data, PaletteSection);
        var palettes = new ushort[paletteSize / 2];
        for (int i = 0; i < palettes.Length; i++) palettes[i] = BitConverter.ToUInt16(data, paletteAt + 2 * i);
        var (textureAt, textureSize) = SectionOf(data, TextureSection);
        var texture = textureSize <= 4 && BitConverter.ToInt32(data, textureAt) == 0 ? new byte[0x8000] : Lzss.Decode(data, textureAt);
        if (texture.Length != 0x8000) throw new InvalidDataException($"Effect group {group}'s texture is {texture.Length} bytes, not one 4-bit page.");
        return new BattleEffectData(data, texture, palettes);
    }

    private static (int Offset, int Size) SectionOf(byte[] data, int section)
    {
        int offset = BitConverter.ToInt32(data, 8 * section), size = BitConverter.ToInt32(data, 8 * section + 4);
        if (offset < 8 * Sections || size < 0 || offset + size > data.Length) throw new InvalidDataException($"Effect section {section} lies outside its data.");
        return (offset, size);
    }

    /// <summary>The effect's video memory: its texture page at (832, 0), 64 halfwords by 256 lines, and its colour rows
    /// at (0, 488 + k) (as <c>LoadImage</c> takes them).</summary>
    public IEnumerable<(int X, int Y, int Width, int Height, byte[] Pixels)> Uploads()
    {
        yield return (TexturePageX, TexturePageY, 64, 256, Texture);
        // Row k of the colour tables, when section 28 + k is longer than 16 bytes (0x800B80A0).
        for (int k = 0; k < 2 && 256 * (k + 1) <= Palettes.Length; k++)
        {
            if (SectionOf(_data, 28 + k).Size <= 16) continue;
            var row = new byte[512];
            Buffer.BlockCopy(Palettes, 512 * k, row, 0, 512);
            yield return (0, PaletteLine + k, 256, 1, row);
        }
    }

    /// <summary>Section <paramref name="section"/>'s bytes.</summary>
    public ReadOnlySpan<byte> Section(int section) { var (o, s) = SectionOf(_data, section); return _data.AsSpan(o, s); }

    /// <summary>Whether sprite set <paramref name="set"/> (0 or 1) holds at least one sequence with frames.</summary>
    public bool HasSpriteSet(int set)
    {
        var (o, s) = SectionOf(_data, set);
        if (s < 20) return false;
        var m = _data.AsSpan(o, s);
        int seqs = 0x10 + BitConverter.ToInt32(m);
        return seqs >= 0x10 && seqs + 4 <= s && BitConverter.ToUInt16(m[seqs..]) > 0;
    }

    /// <summary>Whether model section <paramref name="section"/> (typically 16) holds at least one model object.</summary>
    public bool HasModel(int section = 16)
    {
        var (o, s) = SectionOf(_data, section);
        if (s < 16) return false;
        uint objects = BitConverter.ToUInt32(_data, o);
        return objects > 0 && 4 + 12L * objects <= s;
    }

    /// <summary>The 16 colours of palette (<paramref name="clut"/> &amp; 63) × 16 on line clut ÷ 64 (the effect's own lines only).</summary>
    public ReadOnlySpan<ushort> Palette(int clut)
    {
        int at = ((clut >> 6 & 0x1FF) - PaletteLine) * 256 + (clut & 63) * 16;
        if (at < 0 || at + 16 > Palettes.Length) throw new InvalidDataException($"Colour table 0x{clut:X4} is not one of the effect's.");
        return Palettes.AsSpan(at, 16);
    }

    /// <summary>Sequence <paramref name="sequence"/> of sprite set <paramref name="set"/> (section 0 or 1) as its frames.</summary>
    public IReadOnlyList<BattleSpriteFrame> Sequence(int set, int sequence)
    {
        var m = Section(set);
        int sequences = 0x10 + BitConverter.ToInt32(m), frames = 0x10 + BitConverter.ToInt32(m[4..]);
        int cells = 0x10 + BitConverter.ToInt32(m[8..]), parts = 0x10 + BitConverter.ToInt32(m[12..]);
        int count = BitConverter.ToUInt16(m[(sequences + 4 * sequence)..]), first = BitConverter.ToUInt16(m[(sequences + 4 * sequence + 2)..]);
        var result = new List<BattleSpriteFrame>();
        IReadOnlyList<BattleSpritePart> last = Array.Empty<BattleSpritePart>();
        for (int f = 0; f < count; f++)
        {
            int at = frames + 4 * (first + f);
            int duration = BitConverter.ToInt16(m[at..]), cell = BitConverter.ToUInt16(m[(at + 2)..]);
            if (cell != 0xFFFF)
            {
                int n = BitConverter.ToUInt16(m[(cells + 4 * cell)..]), firstPart = BitConverter.ToUInt16(m[(cells + 4 * cell + 2)..]);
                var list = new List<BattleSpritePart>();
                for (int p = 0; p < n; p++)
                {
                    var e = m.Slice(parts + 16 * (firstPart + p), 16);
                    int clut = BitConverter.ToUInt16(e[2..]);
                    var corners = new sbyte[8];
                    for (int c = 0; c < 8; c++) corners[c] = (sbyte)e[8 + c];
                    list.Add(new BattleSpritePart(e[0], e[1], e[4], e[5], clut & 0x7FFF, (clut & 0x8000) != 0, BitConverter.ToUInt16(e[6..]), corners));
                }
                last = list;
            }
            result.Add(new BattleSpriteFrame(duration, last));
        }
        return result;
    }

    /// <summary>Model section <paramref name="section"/> in the units' format.</summary>
    public List<BattleUnitPiece> Model(int section) => BattleUnit.ReadModel(Section(section), section);
}
