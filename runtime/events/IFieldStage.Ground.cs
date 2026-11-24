// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>The ground height the slot routines ask the field scene for.</summary>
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
