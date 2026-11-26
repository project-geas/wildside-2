// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// One entry of a room's record shapes (section 2, game resource 202): 24 bytes per record of the running slot, by
/// record index. The first nine bytes are three signed offsets from the record's place to the actor's position, three
/// signed offsets of the actor's box from that position (actor +0x24..+0x26) and the box's sizes in x, y and z (actor
/// +0x27..+0x29), whole map units.
/// </summary>
/// <remarks>Established from the executable's code (the user's allowed last resort): the routine that builds an actor
/// entry from a record (0x8005DF60, called with resource 202's entry for the record, 0x8005E240) copies these bytes so.
/// What the remaining fifteen bytes hold is not established. Data: slot 25's switchblocks hold boxes of 24, its blocks
/// 32 and the big Switchblock 64; slot 1's villager behind field 40's counter (record 51) has a 16-unit box set 24
/// units toward the counter, where the leader reaches it.</remarks>
public readonly record struct RecordShape(sbyte OffsetX, sbyte OffsetY, sbyte OffsetZ, sbyte BoxOffsetX, sbyte BoxOffsetY,
    sbyte BoxOffsetZ, byte SizeX, byte SizeY, byte SizeZ)
{
    public const int Section = 2, Size = 24;

    /// <summary>Reads a room's record shapes.</summary>
    public static IReadOnlyList<RecordShape> Read(ReadOnlySpan<byte> section)
    {
        var shapes = new List<RecordShape>();
        for (int at = 0; at + Size <= section.Length; at += Size)
        {
            var e = section.Slice(at, Size);
            shapes.Add(new RecordShape((sbyte)e[0], (sbyte)e[1], (sbyte)e[2], (sbyte)e[3], (sbyte)e[4], (sbyte)e[5], e[6], e[7], e[8]));
        }
        return shapes;
    }
}
