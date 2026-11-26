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
    /// Every colour becomes the colour at (<see cref="ClutEdit.SourceX"/> + its column − X, <see cref="ClutEdit.SourceY"/> +
    /// its line − Y): a run copied whole. Slot 24's sepia toggle (0x587e7351d3afcadc) backs its rows up and restores them
    /// so, and slot 23's flash launcher backs a run up to line 448 onward at x 0, storing the source and loading it at the
    /// destination.
    /// </summary>
    CopyRows,
    /// <summary>
    /// Every colour becomes one hue at its own brightness: brightness (3 red + 6 green + blue) / 10 of the 5-bit channels,
    /// plus 2 when it is not 0, at most 31, as the value of <see cref="ClutEdit.Hsv"/> with <see cref="ClutEdit.Hue"/> and
    /// <see cref="ClutEdit.Saturation"/>. Bit 15 is dropped; a black colour stays 0 (transparent). Slot 24's sepia toggle
    /// uses hue 21, saturation 31.
    /// </summary>
    Monotone,
    /// <summary>
    /// Every colour becomes its source colour (as <see cref="CopyRows"/> reads it) blended toward one hue by
    /// <see cref="ClutEdit.Level"/> (0..4096): a source colour of 0 stays 0; otherwise its brightness (3 red + 6 green +
    /// blue) / 10 is the value of <see cref="ClutEdit.Hsv"/> with the hue and saturation, each channel becomes
    /// (source × (4096 − level) + hue colour × level) / 4096 (kept to 5 bits) and bit 15 is set. Slot 23's flash handler
    /// (task 8) fades so.
    /// </summary>
    BlendToHue,
    /// <summary>Each 5-bit channel grows by 1 (at most 31) and bit 15 is cleared: slot 25's palette pulse while it brightens.</summary>
    StepUp,
    /// <summary>Each 5-bit channel falls by 1 (at least 0) and bit 15 is set: slot 25's palette pulse while it darkens.</summary>
    StepDown,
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
public readonly record struct ClutEdit(int X, int Y, int Width, int Height, ClutOperation Operation, ushort Colour = 0,
    int SourceY = 0, int SourceX = 0, int Hue = 0, int Saturation = 0, int Level = 0)
{
    /// <summary>The colour <paramref name="colour"/> becomes under the operation (every operation but those that read another
    /// place: <see cref="ClutOperation.CopyRows"/> and <see cref="ClutOperation.BlendToHue"/>; see <see cref="From"/>).</summary>
    public ushort Apply(ushort colour) => Operation switch
    {
        ClutOperation.Fill => Colour,
        ClutOperation.SetSemiTransparent => (ushort)(colour | 0x8000),
        ClutOperation.SetSemiTransparentOpaque => colour == 0 ? colour : (ushort)(colour | 0x8000),
        ClutOperation.ClearSemiTransparent => (ushort)(colour & 0x7FFF),
        ClutOperation.KeepSemiTransparent => (colour & 0x8000) != 0 ? (ushort)(colour & 0x7FFF) : (ushort)0,
        ClutOperation.Monotone => MonotoneOf(colour),
        ClutOperation.StepUp => Step(colour, 1, 0),
        ClutOperation.StepDown => Step(colour, -1, 0x8000),
        _ => throw new System.InvalidOperationException($"{Operation} does not change a colour by itself."),
    };

    /// <summary>The colour that goes at (<paramref name="column"/>, <paramref name="line"/>) of the rectangle, given the
    /// colour <paramref name="source"/> at the matching place of the source run (<see cref="SourceX"/>, <see cref="SourceY"/>)
    /// and the colour <paramref name="here"/> there now.</summary>
    public ushort From(ushort source, ushort here) => Operation switch
    {
        ClutOperation.CopyRows => source,
        ClutOperation.BlendToHue => BlendToHueOf(source),
        _ => Apply(here),
    };

    /// <summary>Whether the operation reads its colours from the source run.</summary>
    public bool ReadsSource => Operation is ClutOperation.CopyRows or ClutOperation.BlendToHue;

    /// <summary>
    /// The HSV colour the routines compute (slot 24's sepia, slot 23's flash; read as the user's allowed last resort):
    /// hue 0..191 in 32 steps a sector (red, yellow, green, cyan, blue, magenta), saturation and value in 31sts; the three
    /// levels are rounded (adding half of 992 and dividing by 992, toward zero) and each channel is kept to 5 bits, as
    /// the routines store them; a saturation of 0 gives grey. The routines are called with saturations above 31 too.
    /// </summary>
    public static ushort Hsv(int hue, int saturation, int value)
    {
        if (saturation == 0) return (ushort)((value & 0x1F) * 0x421);
        int sector = hue >> 5, step = hue & 31;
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

    private static ushort Step(ushort colour, int by, int bit15)
    {
        int Channel(int shift) => System.Math.Clamp((colour >> shift & 0x1F) + by, 0, 31) << shift;
        return (ushort)(bit15 | Channel(0) | Channel(5) | Channel(10));
    }

    private static int Brightness(ushort colour) => (3 * (colour & 0x1F) + 6 * (colour >> 5 & 0x1F) + (colour >> 10 & 0x1F)) / 10;

    private ushort BlendToHueOf(ushort source)
    {
        if (source == 0) return 0;
        ushort hue = Hsv(Hue, Saturation, Brightness(source));
        int level = Level, keep = 4096 - level;
        int Channel(int shift) => ((source >> shift & 0x1F) * keep + (hue >> shift & 0x1F) * level) >> 12 & 0x1F;
        return (ushort)(0x8000 | Channel(0) | Channel(5) << 5 | Channel(10) << 10);
    }

    private ushort MonotoneOf(ushort colour)
    {
        int brightness = Brightness(colour);
        if (brightness != 0) brightness = System.Math.Min(31, brightness + 2);
        return Hsv(Hue, Saturation, brightness);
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
