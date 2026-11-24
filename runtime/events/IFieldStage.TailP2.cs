// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>Stage members the partition-2 native routines call.</summary>
public partial interface IFieldStage
{
    /// <summary>
    /// The executable's service-table entry 0x58 as the slot routines use it: given a point in whole field units and
    /// the mode 8, the height (y, whole field units) of the ground the point stands on. Inferred from its only callers
    /// read here (slot 49's <c>actors_settle_in_box</c>): they pass a point 256 units above the actor and store the
    /// answer, shifted left by 8, as the actor's y. The service itself runs in the executable and is not read; the
    /// field scene answers it from the room's collision.
    /// </summary>
    int GroundHeight(int x, int y, int z, int mode);
}

/// <summary>
/// A change of palettes in video memory: every 16-bit colour of the rectangle (<paramref name="X"/>,
/// <paramref name="Y"/>, <paramref name="Width"/>, <paramref name="Height"/>) in VRAM pixels whose semi-transparency bit
/// (0x8000) is set keeps its colour without that bit, and every other colour becomes 0 (transparent). The retail
/// routine reads and writes the rectangle 16 pixels by 1 row at a time, waiting for the GPU after each transfer.
/// </summary>
public readonly record struct PaletteMask(int X, int Y, int Width, int Height);

public partial interface IFieldStage
{
    /// <summary>Applies <paramref name="mask"/> to the palettes in video memory before the next frame is drawn.</summary>
    void MaskPalettes(in PaletteMask mask);
}
