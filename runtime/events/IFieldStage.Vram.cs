// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>What a <see cref="ClutEdit"/> does to each 16-bit colour of its rectangle.</summary>
/// <remarks>Bit 15 is the PlayStation's semi-transparency bit; a colour of 0 is fully transparent.</remarks>
public enum ClutOperation : byte
{
    /// <summary>
    /// Every colour becomes <see cref="ClutEdit.Colour"/>. The palette-row clear (0x72e5b438d6e8273e) loads a buffer of
    /// 256 copies of the colour into each row, one transfer per row.
    /// </summary>
    Fill,
    /// <summary>
    /// Bit 15 is set on every colour, 0 included. Slot 30's palette task launcher (0x80c961a6eb274ebb) reads the row,
    /// ORs 0x8000 into each of its 16 entries with no test and loads it back.
    /// </summary>
    SetSemiTransparent,
    /// <summary>
    /// Bit 15 is set on every colour that is not 0 (0 stays fully transparent). vram_copy_task (C0041), C0201 and C0386
    /// test each entry before ORing 0x8000 (C0386 as sixteen 16-colour pieces of its line, the same result).
    /// </summary>
    SetSemiTransparentOpaque,
    /// <summary>Bit 15 is cleared on every colour: C0500 ANDs 0x7FFF into each entry.</summary>
    ClearSemiTransparent,
    /// <summary>
    /// Every colour whose bit 15 is set keeps its colour without that bit; every other colour becomes 0. palette_mask_toggle
    /// (C0086) reads and writes its rectangle 16 pixels by 1 row at a time.
    /// </summary>
    KeepSemiTransparent,
    /// <summary>
    /// Every colour becomes the colour at the same column of line <see cref="ClutEdit.SourceY"/> + (its line − Y): rows
    /// copied whole. Slot 24's sepia toggle (0x587e7351d3afcadc) backs its rows up and restores them so, storing each source
    /// row and loading it at the destination.
    /// </summary>
    CopyRows,
    /// <summary>
    /// Every colour becomes one hue at its own brightness: brightness (3 red + 6 green + blue) / 10 of the 5-bit channels,
    /// plus 2 when it is not 0, at most 31, as the value of the HSV colour with hue <see cref="ClutEdit.Hue"/> (0..191, 32
    /// steps a sector: red, yellow, green, cyan, blue, magenta) and saturation <see cref="ClutEdit.Saturation"/> (0..31).
    /// Bit 15 is dropped; a black colour stays 0 (transparent). Slot 24's sepia toggle uses hue 21, saturation 31.
    /// </summary>
    Monotone,
}

/// <summary>
/// One edit of colour tables (CLUTs) in video memory: <paramref name="Operation"/> applied to every 16-bit colour of the
/// VRAM rectangle (<paramref name="X"/>, <paramref name="Y"/>, <paramref name="Width"/>, <paramref name="Height"/>), in
/// VRAM pixels; <paramref name="Colour"/> is used by <see cref="ClutOperation.Fill"/> only.
/// </summary>
/// <remarks>
/// Every routine that edits the tables (each one's code read as the user's allowed last resort) reads the colours back
/// from VRAM into a buffer, changes them and loads them back to the same place, waiting for the GPU after each
/// transfer, so an edit takes effect before the next frame is drawn. Video memory is the stage's, so the edit is a
/// presented command.
/// </remarks>
public readonly record struct ClutEdit(int X, int Y, int Width, int Height, ClutOperation Operation, ushort Colour = 0, int SourceY = 0)
{
    /// <summary><see cref="ClutOperation.Monotone"/>'s hue (the low byte of <see cref="Colour"/>) and saturation (the high byte).</summary>
    public int Hue => Colour & 0xFF;
    public int Saturation => Colour >> 8;

    /// <summary>The colour <paramref name="colour"/> becomes under the operation (every operation but <see cref="ClutOperation.CopyRows"/>,
    /// which takes its colours from another line).</summary>
    public ushort Apply(ushort colour) => Operation switch
    {
        ClutOperation.Fill => Colour,
        ClutOperation.SetSemiTransparent => (ushort)(colour | 0x8000),
        ClutOperation.SetSemiTransparentOpaque => colour == 0 ? colour : (ushort)(colour | 0x8000),
        ClutOperation.ClearSemiTransparent => (ushort)(colour & 0x7FFF),
        ClutOperation.KeepSemiTransparent => (colour & 0x8000) != 0 ? (ushort)(colour & 0x7FFF) : (ushort)0,
        ClutOperation.Monotone => MonotoneOf(colour),
        _ => throw new System.InvalidOperationException($"{Operation} does not change a colour by itself."),
    };

    private ushort MonotoneOf(ushort colour)
    {
        int brightness = (3 * (colour & 0x1F) + 6 * (colour >> 5 & 0x1F) + (colour >> 10 & 0x1F)) / 10;
        if (brightness != 0) brightness = System.Math.Min(31, brightness + 2);
        int value = brightness, saturation = Saturation;
        if (saturation == 0) return (ushort)(value | value << 5 | value << 10);
        int sector = Hue >> 5, step = Hue & 31;
        // The three levels of 6-sector HSV in 31sts, rounded to the nearest (the routine adds half of 992 and divides).
        int low = (value * (992 - 32 * saturation) + 496) / 992;
        int falling = (value * (992 - saturation * step) + 496) / 992;
        int rising = (value * (992 - saturation * (32 - step)) + 496) / 992;
        var (red, green, blue) = sector switch
        {
            0 => (value, rising, low),
            1 => (falling, value, low),
            2 => (low, value, rising),
            3 => (low, falling, value),
            4 => (rising, low, value),
            _ => (value, low, falling),
        };
        return (ushort)(red & 0x1F | (green & 0x1F) << 5 | (blue & 0x1F) << 10);
    }

    /// <summary>The first VRAM line of the field's colour tables, which the launchers name by row (480 + row).</summary>
    public const int FirstRow = 480;

    /// <summary>The 256 colours of colour-table row <paramref name="row"/> (VRAM line 480 + row) edited by <paramref name="operation"/>.</summary>
    public static ClutEdit Row(int row, ClutOperation operation) => new(0, FirstRow + row, 256, 1, operation);
}

/// <summary>The one stage member of every colour-table edit.</summary>
public partial interface IFieldStage
{
    /// <summary>Applies <paramref name="edit"/> to video memory before the next frame is drawn.</summary>
    void EditClut(in ClutEdit edit);
}
