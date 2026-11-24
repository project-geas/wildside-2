// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// A row of 16-bit colours in VRAM: a palette (CLUT) of <paramref name="Width"/> entries at (<paramref name="X"/>,
/// <paramref name="Y"/>), in VRAM pixels.
/// </summary>
public readonly record struct PaletteRow(int X, int Y, int Width);

/// <summary>A rectangle of VRAM (pixels) filled with one 16-bit colour.</summary>
public readonly record struct VramFill(int X, int Y, int Width, int Height, ushort Colour);

/// <summary>Stage members of the partition-1 native routines' GPU effects.</summary>
public partial interface IFieldStage
{
    /// <summary>
    /// Sets the semi-transparency bit (bit 15) of every colour of <paramref name="palette"/>, as slot 30's palette task
    /// launcher does by reading the row from VRAM, setting the bit and writing it back (waiting for the GPU each time).
    /// Textures drawn through that palette with semi-transparency on then blend.
    /// </summary>
    void SetPaletteTranslucent(in PaletteRow palette);

    /// <summary>
    /// Fills a VRAM rectangle with one colour, as the palette-row clear routine does by loading a buffer of 256 copies of
    /// the colour into each row (one transfer per row, waiting for the GPU after each).
    /// </summary>
    void FillVram(in VramFill fill);
}
