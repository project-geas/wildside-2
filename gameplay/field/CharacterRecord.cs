// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using Wol.Engine.Imaging;

namespace Wol.Games.Wild2.Field;

/// <summary>Which texels of a part a picture holds: all, or those a semi-transparent part draws opaque or blends.</summary>
public enum SpriteTexels : byte
{
    All,
    /// <summary>The texels without bit 15, which a semi-transparent part draws opaque.</summary>
    Opaque,
    /// <summary>The texels with bit 15, which a semi-transparent part blends (<see cref="SpritePart.SemiTransparent"/>).</summary>
    Blended,
}

/// <summary>The pictures of a sprite set's parts: the room's video memory, or a character record's cels.</summary>
public interface ISpritePictures
{
    /// <summary>The part's texture, <see cref="SpritePart.Width"/> by <see cref="SpritePart.Height"/>, transparent where
    /// the PlayStation draws nothing (colour 0) and, unless <paramref name="texels"/> is <see cref="SpriteTexels.All"/>,
    /// where the texel is not of that kind.</summary>
    RasterImage Picture(SpritePart part, SpriteTexels texels = SpriteTexels.All);
}

/// <summary>
/// One record of the installed <c>disc1/SYS/CH0.BIN</c>: a playable character's field sprites, which the game loads
/// whole at <see cref="LoadAddress"/>. The file is <see cref="Count"/> records of <see cref="Stride"/> bytes; the space
/// after a record's data is stale.
/// </summary>
/// <remarks>
/// <para>Layout, established by data inspection: ten u32 pointers (memory addresses from <see cref="LoadAddress"/>), to
/// seven shared sprite sets (identical in every record, drawn from the room's video memory), the record's palettes
/// (256 colours: 16 palettes of 16), the cel table (u32 offsets from the table's own start; the first one also gives
/// the count) and the character's own set (<see cref="Character"/>). A cel is the part's 4-bit pixels, width by height,
/// low nibble first.</para>
/// <para>How the executable reads it (its code, the user's allowed last resort): resource ids 500–509 and 100–102 name
/// the pointers (<see cref="ActorMotionBanks"/>); resource 100, the palettes, is copied to one 256-wide colour row of
/// video memory (y 479), and each frame the leader's parts' cels (resource 101, index = source word &amp; 0xFFF, at most
/// seven) are copied side by side to video memory at (256 + 9 × part, 448) before they are drawn.</para>
/// <para>Palettes: a character part's clut word reads as a colour table at x = 16 × (bits 0–5), y = bits 6–14, with y
/// 480–485. Its column selects the palette: each record holds the whole party's palettes (palettes 0–2 Ashley's, 3–5
/// Lilka's, 6–8 Brad's in Ashley's record; the same 32-byte palettes recur in Brad's and Lilka's records and in room
/// 57's colour rows), and Ashley's parts use columns 0–2, Lilka's 3–5 and Brad's 6–8. Drawn with that palette, every
/// record matches the footage (Brad's white forelock, Lilka's red and blue). The row (0–5) is not part of the palette
/// choice and its meaning is not established; bit 15 of the word (Ashley 28 parts, Lilka 60, record 4 21) is a flag
/// whose effect is not established.</para>
/// <para>Records 0, 1 and 2 are Ashley, Brad and Lilka (compared with the footage). By their look 3 is Tim and 5
/// Marivel; 4, 6, 7 and 8 are not identified (7 is a second Brad, 8 a large creature).</para>
/// </remarks>
public sealed class CharacterRecord : ISpritePictures
{
    public const string File = "SYS/CH0.BIN";
    public const int Stride = 0x21000, Count = 9, Ashley = 0, Brad = 1, Lilka = 2;
    public const uint LoadAddress = 0x801D8000;
    /// <summary>The pointers of the shared sets, the palettes, the cels and the character's set.</summary>
    public const int SharedSets = 7, PalettesPointer = 7, CelsPointer = 8, CharacterPointer = 9, Pointers = 10;

    private readonly byte[] _record;
    private readonly int[] _cels;

    public int Index { get; }
    /// <summary>The seven sets every record carries (motion banks 10–16), drawn from the room's video memory.</summary>
    public IReadOnlyList<SpriteSet> Shared { get; }
    /// <summary>The character's own set (motion bank 19).</summary>
    public SpriteSet Character { get; }
    /// <summary>16 palettes of 16 PlayStation colours (15-bit, bit 15 the mask bit).</summary>
    public ushort[] Palettes { get; }
    public int CelCount => _cels.Length;

    private CharacterRecord(int index, byte[] record)
    {
        Index = index; _record = record;
        int Pointer(int i)
        {
            long value = (long)BinaryPrimitives.ReadUInt32LittleEndian(record.AsSpan(4 * i)) - LoadAddress;
            if (value < 4 * Pointers || value >= record.Length) throw new InvalidDataException($"CH0 record {index} pointer {i} is outside the record.");
            return (int)value;
        }
        var shared = new SpriteSet[SharedSets];
        for (int i = 0; i < SharedSets; i++) shared[i] = SpriteSet.Decode(record, Pointer(i), Pointer(i + 1) - Pointer(i));
        Shared = shared;
        int palettes = Pointer(PalettesPointer), cels = Pointer(CelsPointer), character = Pointer(CharacterPointer);
        if (cels - palettes != 512) throw new InvalidDataException($"CH0 record {index} does not hold 256 colours.");
        Palettes = new ushort[256];
        for (int i = 0; i < 256; i++) Palettes[i] = BinaryPrimitives.ReadUInt16LittleEndian(record.AsSpan(palettes + 2 * i));
        int count = BinaryPrimitives.ReadInt32LittleEndian(record.AsSpan(cels)) / 4;
        if (count <= 0 || cels + 4 * count > character) throw new InvalidDataException($"CH0 record {index} has no cel table.");
        _cels = new int[count + 1];
        for (int i = 0; i < count; i++) _cels[i] = cels + BinaryPrimitives.ReadInt32LittleEndian(record.AsSpan(cels + 4 * i));
        _cels[count] = character;
        for (int i = 0; i < count; i++)
            if (_cels[i + 1] < _cels[i]) throw new InvalidDataException($"CH0 record {index} cel {i} is out of order.");
        Character = SpriteSet.Decode(record, character, record.Length - character);
    }

    /// <summary>Decodes record <paramref name="index"/> of the installed CH0.BIN.</summary>
    public static CharacterRecord Decode(byte[] file, int index)
    {
        if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
        if (file.Length != Count * Stride) throw new InvalidDataException($"CH0.BIN is {file.Length} bytes, not {Count * Stride}.");
        return new CharacterRecord(index, file.AsSpan(index * Stride, Stride).ToArray());
    }

    /// <summary>The byte length of cel <paramref name="cel"/> as the table stores it.</summary>
    public int CelLength(int cel) => _cels[cel + 1] - _cels[cel];

    /// <summary>The VRAM colour row where the retail engine uploads the leading character's 256-colour palette (below the room's rows 480..495; sepia covers 479..495).</summary>
    public const int PaletteRow = 479;

    /// <summary>
    /// A part of <see cref="Character"/>: its cel drawn with the palette its clut word's column names. The characters'
    /// parts are not semi-transparent, so every drawn texel counts as opaque.
    /// </summary>
    public RasterImage Picture(SpritePart part, SpriteTexels texels = SpriteTexels.All) => Picture(part, texels, null);

    /// <summary>Same as <see cref="Picture(SpritePart, SpriteTexels)"/>, reading the 256-colour palette from <paramref name="vram"/> row <see cref="PaletteRow"/> when supplied so room colour-table edits (such as sepia) affect the leader too.</summary>
    public RasterImage Picture(SpritePart part, SpriteTexels texels, FieldVram? vram)
    {
        if (texels == SpriteTexels.Blended) return new RasterImage(part.Width, part.Height);
        if (part.Cel >= CelCount) throw new InvalidDataException($"CH0 record {Index} has no cel {part.Cel}.");
        int palette = part.Clut & 0x3F, rowBytes = (part.Width + 1) / 2;
        if (palette >= 16) throw new InvalidDataException($"CH0 record {Index}: clut 0x{part.Clut:X4} names palette {palette}.");
        if (rowBytes * part.Height > CelLength(part.Cel)) throw new InvalidDataException($"CH0 record {Index} cel {part.Cel} is smaller than {part.Width}x{part.Height}.");
        var picture = new RasterImage(part.Width, part.Height);
        int start = _cels[part.Cel];
        for (int y = 0; y < part.Height; y++)
            for (int x = 0; x < part.Width; x++)
            {
                int index = (_record[start + y * rowBytes + x / 2] >> (x % 2 * 4)) & 0x0F;
                ushort raw = vram != null ? vram[palette * 16 + index, PaletteRow] : Palettes[palette * 16 + index];
                picture.SetPixel(x, y, FieldVram.Colour(raw));
            }
        return picture;
    }

    /// <summary>A view of this character's pictures whose palette comes from <paramref name="vram"/> row <see cref="PaletteRow"/>.</summary>
    public ISpritePictures WithVram(FieldVram vram) => new VramPictures(this, vram);

    private sealed class VramPictures(CharacterRecord record, FieldVram vram) : ISpritePictures
    {
        public RasterImage Picture(SpritePart part, SpriteTexels texels = SpriteTexels.All) => record.Picture(part, texels, vram);
    }
}
