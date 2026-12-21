// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Wol.Games.Wild2.Battle;

namespace Wol.Games.Wild2.Field;

/// <summary>The "!" over the leader that comes before a random battle (see <see cref="EncounterState"/>).</summary>
public enum EncounterSign
{
    /// <summary>No encounter is coming.</summary>
    None,
    /// <summary>The battle follows two game frames later (executable state bit 0x4).</summary>
    Forced,
    /// <summary>The player may cancel the battle within <see cref="EncounterState.CancelFrames"/> (bit 0x8).</summary>
    Cancellable,
}

/// <summary>A random battle the encounter rules chose: the formation, the group it came from and the room's stage.</summary>
public readonly record struct EncounterBattle(EnemyFormation Formation, int Group, int Slot, int Stage, EncounterSign Sign);

/// <summary>What one game frame of the encounter rules did.</summary>
public enum EncounterStep
{
    None,
    /// <summary>A check found an encounter: the sign shows (<see cref="EncounterState.Sign"/>).</summary>
    SignShown,
    /// <summary>The sign's time is up: the battle starts (<see cref="EncounterState.Pending"/>).</summary>
    Battle,
    /// <summary>A cancellable sign ended without a battle (the press, or the time with BattleEncounter on "starts
    /// battle").</summary>
    Cancelled,
}

/// <summary>
/// The party as the encounter rules see it: its mean of (level + 1) × 10 over its members (the executable's own mean,
/// whole numbers) and whether places 3–5 of the scenario's party hold anyone.
/// </summary>
public readonly record struct EncounterParty(int MeanLevelTerm, bool BackRow);

/// <summary>
/// Random encounters on the field: a distance count that the leader's steps raise, a check each time it passes a
/// threshold, a chance that grows with every check that finds nothing, the choice of a group and a formation from the
/// room's <see cref="EncounterRecord"/>, and the "!" sign before the battle. The one owner of these rules and their state.
/// </summary>
/// <remarks>
/// <para><b>How this was established.</b> From the executable's encounter routines, read as the user's allowed last
/// resort and written here independently: the per-frame routine 0x800750D0 (called by the field's main loop,
/// 0x8002B67C), the chance reset 0x80074630, the choice 0x80074BA0 and the formation loader 0x800747B0. Their state:
/// the distance (halfword 0x8011E010), the sign's start (0x8011E012), the chance (0x8011E014, five times the percent),
/// the threshold (G+0x80A: 300 when a game starts, 450 after a check, 900 after a battle) and the bits 0x4, 0x8 (the
/// sign) and 0x10 (a battle came from the last hit) of the word 0x800F5FA4.</para>
/// <para><b>Each game frame</b> (no sign showing): nothing happens unless the leader stepped that frame (the movement
/// code sets bit 0x20000 of the game state word 0x800F5F1C when it moves the leader) and the room has encounters. The
/// distance grows by 10, or 15 while the leader dashes (the dash record's mode, field state +0x4C), and not at all while
/// field state +0x64 is set. When the distance passes the threshold, it starts again from 0, the threshold becomes 450
/// and rand() % 100 is compared with chance / 5: below it, and unless the last hit started a battle, an encounter is
/// chosen and its sign shows; otherwise the chance grows by 15% (× 115 / 100, whole numbers) and the "last hit" bit
/// clears. The chance starts at the record's +0x63 × 5 (8% in the Withered Ruins), doubled when a party member has
/// ability 0x69 and halved for 0x6A.</para>
/// <para><b>The choice.</b> Each of the six groups' weights (×10, cumulated) against rand() % the total; group 2 is
/// played as group 0, and group 5 as group 3 when places 3–5 of the party are empty. Then one of the group's eleven
/// formations by rand() % 11. A formation of 0 ends the encounter at once. The sign is cancellable when the group is 1,
/// or when the party's mean of (level + 1) × 10 is at least the formation's level + 10 and the group is 0..2; otherwise
/// the battle cannot be avoided.</para>
/// <para><b>Which formation a run gets.</b> The group and the formation are draws of the game's random numbers
/// (0x80074BA0), and the game's random numbers are the retail's own (the field world's <c>NextRandom</c>), so a
/// run's battle is the footage's battle when the run's own draws are the footage's: the longplay's first battle
/// drew group 0's formation 50 (one Kobold) and a red sign, and so does this route's run. The draw order is the
/// retail's: the check's chance, then the group, then the formation's slot, each a fresh number of the one seed
/// the whole game shares.</para>
/// <para><b>The sign</b> counts the distance by 1 every frame, moving or not. A forced sign starts the battle once the
/// distance passes its start + 1 (two frames); a cancellable one after <see cref="CancelFrames"/> frames (60 with
/// ability 0x6A), while field state +0x54 is clear. A battle resets the chance, sets the threshold to 900 and the "last
/// hit" bit, and the field leaves for the battle (state bit 0x20).</para>
/// <para><b>The press</b> (0x80075664): on a cancellable sign the per-frame routine tests bit 0x80000 of the pad word,
/// the Cancel button (the circle). With System's BattleEncounter on "cancels battle" (G+0x9B3 = 0) the press cancels
/// the encounter and the time starts the battle; on "starts battle" (1) the press starts it at once and the time
/// cancels it. A cancel resets the chance (0x80074630) and plays sound 0x2A.</para>
/// <para><b>Not modelled</b> (the checks report it where it matters): the party abilities 0x67–0x6A (equipment the prologue has none of); the
/// "forced battle" state bit 0x40000, which counts every check as a hit and opens groups with weights over 100; and the
/// world map, whose zones (resource 215) and terrain stages take the room record's place.</para>
/// </remarks>
public sealed class EncounterState
{
    /// <summary>The threshold a new game starts with (G+0x80A, set as the game state is created).</summary>
    public const int FirstThreshold = 300;
    /// <summary>The threshold after a check and after a battle.</summary>
    public const int CheckThreshold = 450, BattleThreshold = 900;
    /// <summary>Distance a moving game frame adds, walking and dashing; during a sign, every frame adds 1.</summary>
    public const int WalkDistance = 10, DashDistance = 15;
    /// <summary>The game frames a cancellable sign stays before its battle.</summary>
    public const int CancelFrames = 30;
    /// <summary>rand()'s range: 0..32767.</summary>
    public const int RandomRange = 32768;

    /// <summary>0x8011E010: the distance since the last check, or the frames since the sign showed.</summary>
    public int Distance;
    /// <summary>0x8011E012: the distance when the sign showed (rounded down to tens).</summary>
    public int SignStart;
    /// <summary>0x8011E014: five times the chance in percent; 0 until a room has set it.</summary>
    public int Chance;
    /// <summary>G+0x80A: the distance the next check waits for.</summary>
    public int Threshold = FirstThreshold;
    /// <summary>Bit 0x10 of 0x800F5FA4: the last hit started a battle, so the next hit is ignored.</summary>
    public bool Fought;
    /// <summary>Bits 0x4 and 0x8 of 0x800F5FA4: the sign showing.</summary>
    public EncounterSign Sign;
    /// <summary>The encounter the sign announces; set while a sign shows and when its battle starts.</summary>
    public EncounterBattle? Pending;
    /// <summary>The checks made since the game started, and how many of them found an encounter (for the checks).</summary>
    public int Checks, Hits;

    /// <summary>
    /// 0x80074630: the distance starts again and the sign goes; with <paramref name="chance"/> the chance starts again
    /// from <paramref name="record"/>'s +0x63.
    /// </summary>
    public void Reset(EncounterRecord? record, bool chance)
    {
        Distance = 0;
        Sign = EncounterSign.None;
        Pending = null;
        if (chance && record != null) Chance = record.Chance * 5;
    }

    /// <summary>
    /// A room was entered: as the field's room load does, the chance is set from the room's record when it has none yet.
    /// </summary>
    public void EnterRoom(EncounterRecord? record)
    {
        if (Chance == 0) Reset(record, chance: true);
    }

    /// <summary>
    /// One game frame of the rules (see the remarks). <paramref name="stepped"/>: the leader moved under the player's
    /// control this frame; <paramref name="formations"/>: formation n (<see cref="FormationTable"/>); <paramref name="dashing"/>: its dash is on; <paramref name="countHeld"/> and
    /// <paramref name="battleHeld"/>: field state +0x64 and +0x54; <paramref name="random"/>: the game's rand(), 0..32767.
    /// </summary>
    public EncounterStep Frame(EncounterRecord? record, Func<int, EnemyFormation> formations, EncounterParty party, bool stepped, bool dashing,
        bool countHeld, bool battleHeld, Func<int> random, bool pressed = false, bool pressStarts = false)
    {
        if (Sign == EncounterSign.None)
        {
            if (!stepped || record is not { Active: true }) return EncounterStep.None;
            if (!countHeld) Distance += dashing ? DashDistance : WalkDistance;
            if (Distance <= Threshold) return EncounterStep.None;
            Distance = 0;
            Threshold = CheckThreshold;
            Checks++;
            if (random() % 100 < Chance / 5 && !Fought)
            {
                Hits++;
                var battle = Choose(record, formations, party, random);
                if (battle is null) { Reset(record, chance: true); return EncounterStep.None; }
                Pending = battle;
                Sign = battle.Value.Sign;
                SignStart = Distance / 10 * 10;
                return EncounterStep.SignShown;
            }
            Chance = Chance * 115 / 100;
            Fought = false;
            return EncounterStep.None;
        }
        if (!countHeld) Distance++;
        bool timeUp = Distance >= SignStart + CancelFrames && !battleHeld;
        if (Sign == EncounterSign.Cancellable && (pressed && !pressStarts || timeUp && pressStarts && !pressed))
        {
            Reset(record, chance: true);
            return EncounterStep.Cancelled;
        }
        bool due = Sign == EncounterSign.Forced ? SignStart + 1 < Distance : pressed && pressStarts || timeUp;
        if (!due) return EncounterStep.None;
        var started = Pending;
        Reset(record, chance: true);
        Pending = started;
        Threshold = BattleThreshold;
        Fought = true;
        return EncounterStep.Battle;
    }

    /// <summary>The battle the last <see cref="EncounterStep.Battle"/> started is over: nothing is pending.</summary>
    public void EndBattle() => Pending = null;

    /// <summary>0x80074BA0 and 0x800747B0: the group, the formation and the kind of sign (see the remarks); null for formation 0.</summary>
    private static EncounterBattle? Choose(EncounterRecord record, Func<int, EnemyFormation> formations, EncounterParty party, Func<int> random)
    {
        Span<int> bounds = stackalloc int[EncounterRecord.GroupCount];
        int total = 0;
        for (int g = 0; g < EncounterRecord.GroupCount; g++)
        {
            int weight = record.Groups[g].Weight;
            total += (weight > 100 ? 0 : weight) * 10;
            bounds[g] = total;
        }
        if (total == 0) return null;
        int roll = random() % total, group = 0;
        while (group < EncounterRecord.GroupCount && (record.Groups[group].Weight is 0 or > 100 || roll >= bounds[group])) group++;
        if (group == 5 && !party.BackRow) group = 3;
        if (group == 2) group = 0;
        int slot = random() % EncounterGroup.Slots;
        int number = record.Groups[group].Formations[slot];
        if (number == 0) return null;
        var formation = formations(number);
        bool cancellable = group == 1 || party.MeanLevelTerm >= formation.Level + 10 && group < 3;
        return new EncounterBattle(formation, group, slot, record.Stage, cancellable ? EncounterSign.Cancellable : EncounterSign.Forced);
    }
}
