// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// A colour-table edit of vram_copy_task (C0041): the 256 16-bit colours of the VRAM rectangle (0, 480 + row, 256, 1)
/// are read back, bit 15 (the PlayStation's semi-transparency bit) is set on every colour that is not 0 (0 stays fully
/// transparent), and they are written back to the same place. Established from the routine's code (the user's allowed
/// last resort): it stores the rectangle into a 256-entry buffer, ORs 0x8000 into each non-zero entry, loads the buffer
/// back and waits for the GPU each time.
/// </summary>
public readonly record struct ClutSemiTransparency(int Row)
{
    public const int X = 0, Width = 256, Height = 1, FirstRow = 480;
    /// <summary>The VRAM line the edit covers.</summary>
    public int Y => FirstRow + Row;
}

/// <summary>Presentation of the partition-4 native routines.</summary>
public partial interface IFieldStage
{
    void MarkClutSemiTransparent(in ClutSemiTransparency edit);
}
