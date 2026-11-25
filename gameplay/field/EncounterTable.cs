// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// A room's random encounters: section 16 (game resource 216), one or two <see cref="EncounterRecord"/>s of 100 bytes.
/// </summary>
/// <remarks>
/// <para><b>How this was established.</b> Data inspection of all 1,179 rooms: 1,157 sections are 100 bytes and 13 (fields
/// 55–58 and 62–70) 200 bytes; the rest are a single 0 word (4 bytes) or other data (three rooms). Of the 1,183 records,
/// 733 have stage −1, and those include the Withered Ruins' rooms the footage walks without a battle before the first
/// one (fields 7, 10, 11, 30, 31); field 12 onwards has stage 60. The groups' weights add up to 100 in 442 of the 450
/// records with a stage (101 in the other 8).</para>
/// <para>The executable's encounter routines (0x800750D0 each game frame, 0x80074BA0 choosing a formation, 0x80074630
/// starting the chance; read as the user's allowed last resort) settled the rest: a room's record is resource 216 +
/// 100 × G+0x80C, the stage −1 turns the room's encounters off, and the stage goes to the battle with the formation
/// (the battle setup's +0x08, where opcode 0x1E puts its first operand). G+0x80C is set as a room loads: 1 when game flag
/// 6 is set and the current scenario's word G+0x10 + 2·scenario is 24, otherwise 0
/// (<see cref="RecordFor"/>).</para>
/// </remarks>
public sealed class EncounterTable
{
    public const int Section = 16, RecordSize = 100;

    /// <summary>The room's records; empty when the section holds none.</summary>
    public IReadOnlyList<EncounterRecord> Records { get; }

    private EncounterTable(IReadOnlyList<EncounterRecord> records) => Records = records;

    /// <summary>
    /// The record G+0x80C selects: record 1 when the room has one and <paramref name="second"/> (game flag 6 with the
    /// scenario word 24, see the remarks), otherwise record 0; null when the room has no record.
    /// </summary>
    public EncounterRecord? RecordFor(bool second) => Records.Count == 0 ? null : Records[second && Records.Count > 1 ? 1 : 0];

    /// <summary>Reads section 16; a section that is not whole records holds no encounters.</summary>
    public static EncounterTable Read(ReadOnlySpan<byte> section)
    {
        if (section.Length == 0 || section.Length % RecordSize != 0) return new EncounterTable([]);
        var records = new EncounterRecord[section.Length / RecordSize];
        for (int i = 0; i < records.Length; i++) records[i] = EncounterRecord.Read(section.Slice(i * RecordSize, RecordSize));
        return new EncounterTable(records);
    }
}

/// <summary>
/// One encounter record (100 bytes): six <see cref="EncounterGroup"/>s of 16 bytes, then the battle stage (s16 at
/// +0x60, −1 for no encounters), a byte at +0x62 and the chance byte at +0x63.
/// </summary>
/// <param name="Stage">+0x60: the battle stage the room's battles take place on, −1 when the room has no encounters.
/// The Withered Ruins' rooms with encounters have 60; values run 0..133. That it names the battle's background is a
/// reading of where it goes (the battle setup's +0x08), not established.</param>
/// <param name="Byte62">+0x62: 10 in 449 of the 450 records with a stage (20 in one, and in most without); the routines
/// read for the field do not use it. Not established.</param>
/// <param name="Chance">+0x63: the encounter chance in percent per check at the room's start (8 in the Withered Ruins;
/// 8, 10, 12 or 15); see <see cref="EncounterState"/>.</param>
public sealed record EncounterRecord(IReadOnlyList<EncounterGroup> Groups, short Stage, byte Byte62, byte Chance)
{
    public const int GroupCount = 6, GroupSize = 16;

    /// <summary>Whether the room has random encounters.</summary>
    public bool Active => Stage >= 0;

    internal static EncounterRecord Read(ReadOnlySpan<byte> record)
    {
        var groups = new EncounterGroup[GroupCount];
        for (int g = 0; g < GroupCount; g++) groups[g] = EncounterGroup.Read(record.Slice(g * GroupSize, GroupSize));
        return new EncounterRecord(groups, BitConverter.ToInt16(record[0x60..]), record[0x62], record[0x63]);
    }
}

/// <summary>
/// One group of an encounter record: four little-endian words of three 10-bit fields each (bits 0–9, 10–19, 20–29; bits
/// 30–31 are 0 throughout), the first eleven <see cref="Formations"/> and the last the group's <see cref="Weight"/>.
/// </summary>
/// <param name="Formations">Formation numbers (<see cref="Battle.FormationTable"/>); a battle takes one of the eleven
/// with equal chance. Field 12's group 0: 50, 50, 50, 51, 51, 51, 52, 52, 52, 52, 50.</param>
/// <param name="Weight">The group's chance in percent of being chosen (field 12: 85 and 15). A weight over 100 counts
/// (as weight − 100) only for a battle the game forces (a state bit not modelled here), otherwise as 0; the retail data
/// has none.</param>
public sealed record EncounterGroup(IReadOnlyList<int> Formations, int Weight)
{
    public const int Slots = 11;

    internal static EncounterGroup Read(ReadOnlySpan<byte> group)
    {
        var fields = new int[12];
        for (int w = 0; w < 4; w++)
        {
            uint word = BitConverter.ToUInt32(group[(4 * w)..]);
            if (word >> 30 != 0) throw new InvalidDataException("An encounter group's word has its top bits set.");
            for (int k = 0; k < 3; k++) fields[3 * w + k] = (int)(word >> (10 * k)) & 0x3FF;
        }
        return new EncounterGroup(fields[..Slots], fields[Slots]);
    }
}
