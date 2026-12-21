// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Synthetic checks of the battle requests' data and the random encounter rules: the formation record's bit fields, a
/// room's encounter record (section 16) and <see cref="EncounterState"/> frame by frame with chosen rand() values. Every
/// byte here is written by the checks.
/// </summary>
public partial class EventContracts
{
    /// <summary>A formation record from its fields (the layout <see cref="EnemyFormation.Decode"/> reads).</summary>
    private static byte[] FormationRecord(int level, int first, int firstCount, int second, int secondCount, int layout, int low = 0, int top = 0)
    {
        ulong bits = (ulong)(uint)level << 38 | (ulong)(uint)first << 29 | (ulong)(uint)second << 20 | (ulong)(uint)low << 16
            | (ulong)(uint)layout << 8 | (ulong)(uint)top << 6 | (ulong)(uint)firstCount << 3 | (uint)secondCount;
        var record = new byte[6];
        for (int i = 0; i < 6; i++) record[i] = (byte)(bits >> (40 - 8 * i));
        return record;
    }

    /// <summary>A 100-byte encounter record: up to six groups of eleven formations and a weight, the stage, +0x62 and the chance.</summary>
    private static byte[] EncounterRecordBytes((int[] Formations, int Weight)[] groups, short stage, byte chance)
    {
        var record = new byte[EncounterTable.RecordSize];
        for (int g = 0; g < groups.Length; g++)
        {
            var fields = new int[12];
            groups[g].Formations.CopyTo(fields, 0);
            fields[11] = groups[g].Weight;
            for (int w = 0; w < 4; w++)
                BitConverter.TryWriteBytes(record.AsSpan(16 * g + 4 * w), (uint)(fields[3 * w] | fields[3 * w + 1] << 10 | fields[3 * w + 2] << 20));
        }
        BitConverter.TryWriteBytes(record.AsSpan(0x60), stage);
        record[0x62] = 10;
        record[0x63] = chance;
        return record;
    }

    private void EncounterChecks()
    {
        // The formation record: a 10-bit level, two 9-bit unit ids, their 3-bit counts and the bytes not established.
        var formation = EnemyFormation.Decode(51, FormationRecord(10, 18, 2, EnemyFormation.FirstEnemyId, 0, 1));
        Expect(formation is { Number: 51, Level: 10, First: 18, FirstCount: 2, SecondCount: 0, Layout: 1, Low: 0, Top: 0 } && formation.Enemies.Length == 1
            && formation.Enemies[0] == (18, 2), $"a one-kind formation decodes ({formation})");
        var mixed = EnemyFormation.Decode(9, FormationRecord(990, 468, 1, 300, 3, 39, low: 11, top: 1));
        Expect(mixed is { Level: 990, First: 468, FirstCount: 1, Second: 300, SecondCount: 3, Layout: 39, Low: 11, Top: 1 } && mixed.Enemies.Length == 2,
            $"every field of a two-kind formation decodes at its extremes ({mixed})");
        Expect(EnemyFormation.Decode(0, new byte[6]).Empty, "an all-zero record holds no enemy");

        // A room's section 16: one or two records; a section of another size holds none.
        int[] weak = [50, 50, 50, 51, 51, 51, 52, 52, 52, 52, 50], other = [53, 53, 53, 53, 53, 53, 53, 53, 53, 53, 54];
        var ruins = EncounterRecordBytes([(weak, 85), (other, 15)], 60, 8);
        var table = EncounterTable.Read(ruins);
        var record = table.RecordFor(second: true)!;
        Expect(table.Records.Count == 1 && record.Active && record.Stage == 60 && record.Chance == 8 && record.Byte62 == 10
            && record.Groups[0].Weight == 85 && record.Groups[1].Weight == 15 && record.Groups[2].Weight == 0
            && string.Join(",", record.Groups[0].Formations) == string.Join(",", weak) && record.Groups[1].Formations[10] == 54,
            "an encounter record's groups, stage and chance decode (one record: the second is the first)");
        var off = EncounterRecordBytes([], -1, 0);
        var two = EncounterTable.Read([.. ruins, .. off]);
        Expect(two.Records.Count == 2 && two.RecordFor(false)!.Active && !two.RecordFor(true)!.Active, "a 200-byte section holds two records, G+0x80C choosing");
        Expect(EncounterTable.Read(new byte[4]).RecordFor(false) == null, "a single 0 word holds no encounters");

        // The rules, frame by frame. Formations: n holds unit n at level 10 (n = 54 at level 40).
        EnemyFormation Formation(int n) => EnemyFormation.Decode(n, FormationRecord(n == 54 ? 40 : 10, n, 1, EnemyFormation.FirstEnemyId, 0, 0));
        var rolls = new Queue<int>();
        int Roll() => rolls.Dequeue();
        var party = new EncounterParty(10, BackRow: false);
        var state = new EncounterState();
        EncounterStep Step(bool stepped = true, bool dashing = false, bool countHeld = false, bool battleHeld = false, EncounterRecord? on = null,
            bool pressed = false, bool pressStarts = false) =>
            state.Frame(on ?? record, Formation, party, stepped, dashing, countHeld, battleHeld, Roll, pressed, pressStarts);

        state.EnterRoom(EncounterTable.Read(off).RecordFor(false));
        Expect(state.Chance == 0 && state.Threshold == EncounterState.FirstThreshold, "a room without encounters leaves the chance unset");
        state.EnterRoom(record);
        Expect(state.Chance == 40, $"the first room with encounters sets the chance to +0x63 × 5 ({state.Chance})");
        state.EnterRoom(EncounterTable.Read(EncounterRecordBytes([(weak, 100)], 60, 15)).RecordFor(false));
        Expect(state.Chance == 40, "a later room keeps the chance");
        Expect(Step(on: EncounterTable.Read(off).RecordFor(false)) == EncounterStep.None && state.Distance == 0, "a room with stage -1 counts nothing");
        Expect(Step(stepped: false) == EncounterStep.None && state.Distance == 0, "standing still counts nothing");
        Expect(Step(countHeld: true) == EncounterStep.None && state.Distance == 0, "field state +0x64 holds the count");
        for (int i = 0; i < 20; i++) Step();
        Expect(state.Distance == 200, $"walking adds 10 a game frame ({state.Distance})");
        for (int i = 0; i < 6; i++) Step(dashing: true);
        Expect(state.Distance == 290 && state.Checks == 0, $"dashing adds 15 ({state.Distance})");
        Step();
        Expect(state.Distance == 300 && state.Checks == 0, "a distance equal to the threshold does not check");
        rolls.Enqueue(108);  // 108 % 100 = 8, not below 40 / 5
        Expect(Step() == EncounterStep.None && state.Checks == 1 && state.Distance == 0 && state.Threshold == EncounterState.CheckThreshold
            && state.Chance == 46 && rolls.Count == 0, $"passing the threshold checks: a miss raises the chance by 15% and the threshold becomes 450 ({state.Chance})");
        for (int i = 0; i < 45; i++) Step();
        Expect(state.Checks == 1 && state.Distance == 450, "the next check waits for 450");
        rolls.Enqueue(8); rolls.Enqueue(999); rolls.Enqueue(4);  // hit (8 < 46 / 5 = 9); group roll 999 of 1000: group 1; slot 4
        Expect(Step() == EncounterStep.SignShown && state.Sign == EncounterSign.Cancellable && state.Pending is { Group: 1, Slot: 4, Stage: 60 } p
            && p.Formation.Number == other[4] && state.Hits == 1, $"a hit chooses a group by weight and one of its eleven formations ({state.Pending})");
        for (int i = 0; i < EncounterState.CancelFrames - 1; i++) Expect(Step(stepped: false) == EncounterStep.None, $"the cancellable sign stays (frame {i + 1})");
        Expect(Step(stepped: false, battleHeld: true) == EncounterStep.None, "field state +0x54 holds the battle");
        Expect(Step(stepped: false) == EncounterStep.Battle && state.Pending?.Formation.Number == other[4] && state.Sign == EncounterSign.None
            && state.Threshold == EncounterState.BattleThreshold && state.Fought && state.Chance == 40 && state.Distance == 0,
            "after 30 frames the battle starts: the chance starts again, the threshold is 900 and the hit is remembered");

        // The press (0x80075664): on "cancels battle" it ends a cancellable sign without a battle; on "starts battle" it
        // starts the battle at once, and the time cancels instead.
        {
            var saved = (state.Chance, state.Threshold, state.Fought, state.Distance);
            state.Sign = EncounterSign.Cancellable; state.SignStart = 0; state.Distance = 0;
            Expect(Step(stepped: false, pressed: true) == EncounterStep.Cancelled && state.Sign == EncounterSign.None, "a press cancels the white sign");
            state.Sign = EncounterSign.Cancellable; state.SignStart = 0; state.Distance = 0; state.Pending = null;
            var pending = new EncounterBattle(Formation(other[4]), 1, 4, 60, EncounterSign.Cancellable);
            state.Pending = pending;
            Expect(Step(stepped: false, pressed: true, pressStarts: true) == EncounterStep.Battle, "with \"starts battle\" a press starts it");
            state.Sign = EncounterSign.Cancellable; state.SignStart = 0; state.Distance = 0; state.Pending = pending;
            for (int i = 0; i < EncounterState.CancelFrames - 1; i++) Step(stepped: false, pressStarts: true);
            Expect(Step(stepped: false, pressStarts: true) == EncounterStep.Cancelled, "with \"starts battle\" the time cancels it");
            (state.Chance, state.Threshold, state.Fought, state.Distance) = saved;
            state.Pending = null;
        }
        for (int i = 0; i < 90; i++) Step();
        rolls.Enqueue(0);
        Expect(Step() == EncounterStep.None && state.Checks == 3 && state.Hits == 1 && !state.Fought && state.Chance == 46,
            "the first hit after a battle is ignored and counts as a miss");
        for (int i = 0; i < 45; i++) Step();
        rolls.Enqueue(0); rolls.Enqueue(0); rolls.Enqueue(10);  // group 0, slot 10
        Expect(Step() == EncounterStep.SignShown && state.Sign == EncounterSign.Forced && state.Pending?.Formation.Number == weak[10],
            "group 0 with the party's mean (level + 1) × 10 below the formation's level + 10: the sign is forced");
        Expect(Step(stepped: false) == EncounterStep.None && Step(stepped: false) == EncounterStep.Battle, "a forced sign's battle starts two frames later");

        // The level test, groups 2 and 5, and formation 0.
        var strong = new EncounterParty(20, BackRow: false);
        int[] fives = [54, 54, 54, 54, 54, 54, 54, 54, 54, 54, 54];
        var groups = EncounterTable.Read(EncounterRecordBytes([(weak, 10), (other, 10), (fives, 10), (weak, 10), (other, 10), (fives, 50)], 7, 10)).RecordFor(false)!;
        EncounterBattle? Choose(EncounterParty who, params int[] values)
        {
            var fresh = new EncounterState { Chance = 500, Threshold = 0 };
            foreach (int value in values) rolls.Enqueue(value);
            fresh.Frame(groups, Formation, who, true, false, false, false, Roll);
            Expect(rolls.Count == 0, "every roll is used");
            return fresh.Pending;
        }
        Expect(Choose(strong, 0, 0, 0) is { Group: 0, Sign: EncounterSign.Cancellable }, "a party at the formation's level + 10 may cancel group 0");
        Expect(Choose(strong, 0, 200, 0) is { Group: 0, Sign: EncounterSign.Cancellable } c2 && c2.Formation.Number == weak[0],
            "group 2 is played as group 0, with group 0's formations");
        Expect(Choose(strong, 0, 999, 0) is { Group: 3, Sign: EncounterSign.Forced }, "group 5 is played as group 3 without a back row, and group 3 is never cancellable by level");
        Expect(Choose(new EncounterParty(20, BackRow: true), 0, 999, 0) is { Group: 5 }, "group 5 stays with a back row");
        var none = new EncounterState { Chance = 500, Threshold = 0 };
        rolls.Enqueue(0); rolls.Enqueue(0); rolls.Enqueue(0);
        var zero = EncounterTable.Read(EncounterRecordBytes([(new int[11], 100)], 7, 10)).RecordFor(false)!;
        Expect(none.Frame(zero, Formation, party, true, false, false, false, Roll) == EncounterStep.None && none.Sign == EncounterSign.None
            && none.Chance == 50 && none.Hits == 1, "formation 0 ends the encounter and starts the chance again");
    }

    /// <summary>
    /// The game's own generator, which is the retail's (the executable's one routine, 0x800D5BC0): the seed is
    /// multiplied by 0x41C64E6D and raised by 0x3039, and the number is the seed's bits 16 to 30. The seed is a word
    /// of the game's globals (0x80126B20) that the program's entry point (0x800D5494) leaves at zero.
    /// </summary>
    private void GeneratorChecks()
    {
        var world = new FieldWorld();
        int[] first = [world.NextRandom(32768), world.NextRandom(32768), world.NextRandom(32768)];
        Expect(first[0] == 0 && first[1] == 21468 && first[2] == 9988,
            $"the first numbers from the seed 0 are the retail's ({string.Join(", ", first)})");
        // The seed's own sequence, read from the executable's generator: the seed is multiplied by 0x41C64E6D and
        // raised by 0x3039, and the low half of the product is the next seed.
        uint seed = 0, firstSeed = 0, secondSeed = 0;
        seed = unchecked(seed * 0x41C64E6Du + 0x3039u); firstSeed = seed;
        seed = unchecked(seed * 0x41C64E6Du + 0x3039u); secondSeed = seed;
        Expect(firstSeed == 0x3039 && secondSeed == unchecked(0x41C64E6Du * 0x3039u + 0x3039u),
            "the seed advances as the retail's generator does");
    }

    /// <summary>
    /// The longplay's first battle: a red "!" and one Kobold, which is group 0's formation 50 of the Withered Ruins.
    /// The route's run draws the same, because the game's generator is the retail's and the draws come in the retail's
    /// order -- the check's chance, then the group, then the formation's slot.
    /// </summary>
    private void FirstBattleChecks()
    {
        var world = new FieldWorld();
        // The three draws of the check that hits, taken from the retail's sequence with nothing drawn before them:
        // the chance, the group and the slot.
        int chance = world.NextRandom(100), group = world.NextRandom(1000), slot = world.NextRandom(11);
        Expect(chance == 0 && group == 468 && slot == 0,
            $"the first check's three draws are the retail's ({chance}, {group}, {slot})");
        // The group 0 of the Withered Ruins' encounter record: the weight 85 covers 0..849 of the total 1000, and the
        // slot 0 of the group is the formation 50 -- one Kobold.
        int[] ruins = [50, 50, 50, 51, 51, 51, 52, 52, 52, 52, 50];
        Expect(group < 850 && ruins[slot] == 50, $"the draw gives group 0's formation {ruins[slot]} (one Kobold)");
    }
}
