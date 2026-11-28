// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// The field's gems, the faintly sparkling jewels the leader picks up by walking into them. Established from the
/// executable (its record placement 0x8005DF60, its pickup 0x80065DB8 and the heal 0x80065CBC, read as the user's
/// allowed last resort):
/// <list type="bullet">
/// <item>A gem is a record whose size (EventRecord.GemSize, 1 to 3) is not 0, placed at a room marker plus its record
/// shape's offset, with the marker's gem flag (RoomMarker.GemFlag). It is not placed once its flag is among the taken
/// gems (FieldWorld.GemsTaken).</item>
/// <item>Its box (<see cref="Box"/>): 16 units each way for a small gem, the record shape's for a middle one, 36 wide,
/// 32 high and 36 deep for a large one; centred at its place plus the shape's box offset.</item>
/// <item>The leader inside the box picks it up: the gem's flag is taken, the pickup sound plays (field sound 0x23),
/// every living member of the party heals <see cref="HealPercentsAddress"/>[size − 1] percent of its maximum HP (at least
/// one point, never past the maximum) and the gem is gone. While flag 1016 is clear and no event runs, the pickup
/// either sets 1016 (when flags 1002, 1003 and 1004 are all set) or runs the slot's init script again with flag 967
/// (the restart start 0x80078C54 with the executable's program 0, a call of the init script; slots 23, 24 and 25 open
/// their init with that test, show "Pick up the Gems…" and set 1016).</item>
/// </list>
/// </summary>
public static class FieldGem
{
    /// <summary>The executable's three heal percentages, small to large (read from the installed executable).</summary>
    public const uint HealPercentsAddress = 0x800F5E28;

    /// <summary>The pickup sound (the executable's sound 0x100023: field sound 0x23).</summary>
    public const int PickupSound = 0x23;

    /// <summary>The flags of the gem lesson: set once it has been given; the flag the field program restarts with.</summary>
    public const int LessonGivenFlag = 1016, LessonFlag = 967;

    /// <summary>The three flags that together make a pickup only mark the lesson given.</summary>
    public static ReadOnlySpan<int> LessonSkipFlags => [1002, 1003, 1004];

    /// <summary>The three heal percentages, small to large.</summary>
    public static byte[] ReadHealPercents(ReadOnlySpan<byte> executable) => GameExecutable.At(executable, HealPercentsAddress, 3).ToArray();

    /// <summary>A gem's box (width, height, depth) for its size and record shape.</summary>
    public static (int X, int Y, int Z) Box(int size, RecordShape shape) => size switch
    {
        1 => (16, 16, 16),
        3 => (0x24, 0x20, 0x24),
        _ => (shape.SizeX, shape.SizeY, shape.SizeZ),
    };
}
