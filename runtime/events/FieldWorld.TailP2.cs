// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Members of the game-state block, the render block and the leader's record that the partition-2 native routines
/// write. Each was established by reading the routine's code (the user's allowed last resort) and checked against the
/// scripts that call it; where a value's meaning is not established, it is named by its offset.
/// </summary>
public sealed partial class FieldWorld
{
    /// <summary>
    /// G+0x0E and G+0x0C (s16): the pair <c>room_change_parameters(a, b)</c> writes. Script context: all 99 call sites
    /// are followed within a few instructions by an opcode 0x1E room change (checked over every reached site), with
    /// <c>a</c> always 0 and <c>b</c> one of -1, 1, 4..13. What the room loader does with them is not established.
    /// </summary>
    public short RoomChangeA, RoomChangeB;

    /// <summary>
    /// Three bytes of the render block (service-table entry 0x70) that <c>render_mode_set</c> writes: +0x17D = 5,
    /// +0x17E = 1 and +0x15136 = 2. Their meaning is not established; the survey called the routine "light_mode5".
    /// 18 sites in 16 slots, each with three 0 arguments the routine does not read.
    /// </summary>
    public byte Render17D, Render17E, Render15136;

    /// <summary>
    /// Byte +0x15 of the leader's record (the block G+0x810 points to, whose +0, +4 and +8 are the position), signed.
    /// <c>var_from_leader_15(i)</c> copies it into var[i]. Its meaning is not established.
    /// </summary>
    public sbyte LeaderByte15;
}

public sealed partial class FieldActor
{
    /// <summary>
    /// Entry +0x1E (s16). The turn task (<see cref="FieldOverlay.TurnHandler"/>) clears it when it ends; its meaning is
    /// not established.
    /// </summary>
    public short Word1E;

    /// <summary>
    /// Model +0x22: compared with <see cref="AnimationByte21"/> by the animation-end task
    /// (<see cref="FieldOverlay.AnimationEndHandler"/>), which ends when byte 0x21 equals this less one; so 0x21 reads as
    /// the current frame and 0x22 as the frame count. Not otherwise established.
    /// </summary>
    public byte AnimationByte22;

    /// <summary>
    /// Model +0x04, +0x05, +0x06: three colour bytes the fade task (<see cref="FieldOverlay.FadeHandler"/>) lowers from
    /// 255 to 0, and model +0x07, in which it sets bits 0x21. What the renderer does with them is not established.
    /// </summary>
    public byte FadeRed, FadeGreen, FadeBlue, FadeFlags;
}
