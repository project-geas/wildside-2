// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// A colour-table edit of the semi-transparency bit: the 256 16-bit colours of the VRAM rectangle
/// (<paramref name="X"/>, <paramref name="Y"/>, 256, 1) are read back, changed and written back to the same place.
/// With <paramref name="SemiTransparent"/> bit 15 (the PlayStation's semi-transparency bit) is set on every colour that
/// is not 0 (0 stays fully transparent); without it bit 15 is cleared on every colour.
/// </summary>
/// <remarks>Established from the routines' code (the user's allowed last resort): vram_copy_task (C0041), C0201 and
/// C0386 store the line into a buffer, OR 0x8000 into each non-zero entry and load it back (C0386 does it as sixteen
/// 16-colour pieces of line 488, the same result); C0500 ANDs 0x7FFF into every entry. Each waits for the GPU after
/// each transfer.</remarks>
public readonly record struct ClutEdit(int X, int Y, bool SemiTransparent)
{
    public const int Width = 256, Height = 1;
    /// <summary>The first VRAM line of the colour tables the launchers name by row (480 + row).</summary>
    public const int FirstRow = 480;
}

/// <summary>Presentation of the partition-4 native routines.</summary>
public partial interface IFieldStage
{
    void EditClut(in ClutEdit edit);
}
