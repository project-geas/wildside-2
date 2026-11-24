// SPDX-License-Identifier: AGPL-3.0-only
namespace Wol.Games.Wild2.Events;

/// <summary>The field mode word (the word service-table entry 0x10 points to) as the native routines use it.</summary>
public sealed partial class FieldWorld
{
    /// <summary>The field mode word. Only <see cref="CameraHeld"/> is written by the native routines.</summary>
    public uint FieldMode;

    /// <summary>
    /// Bit 0x40 of <see cref="FieldMode"/>. The executable's field camera code (read as the user's allowed last
    /// resort) tests it before its own following step and skips that step while it is set, so scripts set it around
    /// camera moves of their own (see <c>camera.hold</c>). Any further use is not established.
    /// </summary>
    public const uint CameraHeld = 0x40;
}
