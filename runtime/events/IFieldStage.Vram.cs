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
public readonly record struct ClutEdit(int X, int Y, int Width, int Height, ClutOperation Operation, ushort Colour = 0)
{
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
