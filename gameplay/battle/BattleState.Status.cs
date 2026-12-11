// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Battle;

/// <summary>
/// The status conditions of a fighter's record (+0x00), as the executable names and handles them (read as the user's
/// allowed last resort and written here independently; the names are the cure items' descriptions, 0x80013DAE …).
/// </summary>
[Flags]
public enum BattleStatus
{
    None = 0,
    Down = 0x1, VilePoison = 0x2, Poison = 0x4, Disease = 0x8, Forgetful = 0x10, Blocked = 0x20, Downhearted = 0x40,
    Confused = 0x80, Asleep = 0x100, Nightmare = 0x200, Paralysed = 0x400, Petrified = 0x800,
}

/// <remarks>
/// <para><b>Infliction</b> (0x800A9B58): each status of the action's <see cref="BattleAction.Inflicts"/> is drawn
/// (random % 100 under <see cref="BattleAction.StatusChance"/>), and so is each it cures. A party member then resists
/// each status its personal skills cover (0x800ADBBC with the table at 0x800EC90C: Poison 17 the poison, 18 disease, 19
/// forgetfulness, 20 ability block, 21 downhearted, 22 confusion, 23 sleep, 24 paralysis, 25 petrification) when
/// random % 100 + 1 is under 25 × the skill's level. A status then takes (0x800AD7BC …) unless the fighter is down,
/// petrified or holds status 0x10000, or wears an item against it in its gear place (+0x60: 0x4A and 0x6F against all;
/// 0x40 the poisons, 0x41 disease, 0x45 forgetfulness, 0x42 ability block, 0x48 downhearted, 0x44 confusion, 0x43
/// paralysis, 0x47 petrification). Vile poison replaces poison and keeps it out; the nightmare is kept out by sleep;
/// petrification ends the others and the charge.</para>
/// <para><b>Turns.</b> A fighter asleep, in a nightmare, paralysed or petrified does nothing (0x800B428C's 0x700); a
/// confused one attacks a living fighter of either side at random (0x800D0F58 with mode 15). Ability block takes
/// away a member's original powers (0x8008FC7C). A downhearted fighter gains a single FP from a blow (0x800AB5EC).</para>
/// <para><b>The round's end</b> (0x800D1F80, each fighter standing, unless status 0x300000): a status present since
/// the round began may lift — sleep and the nightmare by the luck's chance (0x800ED620: 33, 40, 50, 60, 75 %),
/// confusion by 0x800ED618's (40, 50, 60, 70, 80 %), paralysis 33 % — then vile poison takes a quarter of the max HP,
/// the poison and the nightmare 7 % each, and gear item 0x53 restores a tenth unless diseased.</para>
/// </remarks>
public sealed partial class BattleState
{
    /// <summary>The resistance each personal skill gives (0x800EC90C).</summary>
    private static readonly (int Skill, BattleStatus Status)[] Resistances =
    [
        (17, BattleStatus.Poison), (18, BattleStatus.Disease), (19, BattleStatus.Forgetful), (20, BattleStatus.Blocked),
        (21, BattleStatus.Downhearted), (22, BattleStatus.Confused), (23, BattleStatus.Asleep), (24, BattleStatus.Paralysed),
        (25, BattleStatus.Petrified),
    ];

    /// <summary>The gear item that keeps each status out (record +0x60), beside 0x4A and 0x6F, which keep all out.</summary>
    private static int GuardItem(BattleStatus status) => status switch
    {
        BattleStatus.VilePoison or BattleStatus.Poison => 0x40,
        BattleStatus.Disease => 0x41, BattleStatus.Forgetful => 0x45, BattleStatus.Blocked => 0x42, BattleStatus.Downhearted => 0x48,
        BattleStatus.Confused => 0x44, BattleStatus.Paralysed => 0x43, BattleStatus.Petrified => 0x47,
        _ => -1,
    };

    private const int GearPlace = 1, AllGuardA = 0x4A, AllGuardB = 0x6F, RegenerationItem = 0x53, FpItem = 0x55,
        PowerBoostItem = 0x57, ReflectItem = 0x5F,
        DeathShield = 0x8000, StatusProof = 0x10000, SleepProof = 0x20000, ReflectBit = 0x08080000, ReflectableFlag = 0x20;
    private static readonly int[] SleepRecovery = [33, 40, 50, 60, 75], ConfusionRecovery = [40, 50, 60, 70, 80];

    public static BattleStatus StatusOf(Combatant fighter) => (BattleStatus)fighter.Record.Status;

    /// <summary>A fighter that cannot act this turn (asleep, in a nightmare, paralysed or petrified).</summary>
    public static bool Held(Combatant fighter) =>
        (StatusOf(fighter) & (BattleStatus.Asleep | BattleStatus.Nightmare | BattleStatus.Paralysed | BattleStatus.Petrified)) != 0;

    /// <summary>A member whose original powers are taken away (ability block).</summary>
    public static bool PowersBlocked(Combatant member) => (StatusOf(member) & BattleStatus.Blocked) != 0;

    /// <summary>An action's statuses drawn and applied to <paramref name="target"/> (see the remarks).</summary>
    private void Afflict(Combatant target, BattleAction action, Func<int> random, List<BattleEvent> events)
    {
        if (!target.Alive || action.Inflicts == 0 && action.Cures == 0) return;
        int given = Drawn(action.Inflicts, action.StatusChance, random), taken = Drawn(action.Cures, action.StatusChance, random);
        int buffs = given & ~0xFFF;
        if (buffs != 0)
        {
            target.Record.Status |= buffs;
            if ((buffs & ReflectBit) != 0) target.Reflecting = true;
        }
        int ailments = given & 0xFFF;
        if (ailments != 0) Inflict(target, (BattleStatus)ailments, random, events);
        if (taken != 0) Cure(target, (BattleStatus)taken, events);
    }

    private static int Drawn(int bits, int chance, Func<int> random)
    {
        int drawn = 0;
        for (int bit = 0; bit < 31; bit++)
            if ((bits & 1 << bit) != 0 && random() % 100 < chance) drawn |= 1 << bit;
        return drawn;
    }

    /// <summary>Statuses given to a fighter, after its resistances and protections (0x800ADBBC).</summary>
    public void Inflict(Combatant target, BattleStatus statuses, Func<int> random, List<BattleEvent> events)
    {
        if (target.Side == BattleSide.Party)
            foreach (var (skill, status) in Resistances)
                if (random() % 100 + 1 < 25 * target.Record.SkillLevel(skill)) statuses &= ~status;
        var record = target.Record;
        int gear = record.Words[GearPlace];
        var before = (BattleStatus)record.Status;
        foreach (BattleStatus status in Enum.GetValues<BattleStatus>())
        {
            if (status is BattleStatus.None or BattleStatus.Down || (statuses & status) == 0) continue;
            var now = (BattleStatus)record.Status;
            if ((now & (BattleStatus.Down | BattleStatus.Petrified)) != 0 || (record.Status & StatusProof) != 0) continue;
            if (status is BattleStatus.Asleep or BattleStatus.Nightmare && (record.Status & SleepProof) != 0) continue;
            if (gear is AllGuardA or AllGuardB || gear == GuardItem(status)) continue;
            switch (status)
            {
                case BattleStatus.Poison when (now & BattleStatus.VilePoison) != 0: continue;
                case BattleStatus.VilePoison: now &= ~BattleStatus.Poison; break;
                case BattleStatus.Nightmare when (now & BattleStatus.Asleep) != 0: continue;
                case BattleStatus.Petrified: now &= ~(BattleStatus)0xFFF; target.Charge = 0; break;
            }
            record.Status = (int)(now | status);
        }
        var gained = (BattleStatus)record.Status & ~before;
        if (gained != BattleStatus.None) events.Add(new BattleEvent(BattleEventKind.Status, target, target, (int)gained));
    }

    /// <summary>Statuses taken away.</summary>
    public static void Cure(Combatant target, BattleStatus statuses, List<BattleEvent> events)
    {
        var lifted = (BattleStatus)target.Record.Status & statuses;
        if (lifted == BattleStatus.None) return;
        target.Record.Status &= ~(int)lifted;
        events.Add(new BattleEvent(BattleEventKind.Recovered, target, target, (int)lifted));
    }

    private void BeginRoundStatuses()
    {
        foreach (var fighter in _party.Concat(_enemies)) fighter.RoundStatus = StatusOf(fighter);
    }

    /// <summary>The round's end for the statuses (see the remarks).</summary>
    private void EndRoundStatuses(Func<int> random, List<BattleEvent> events)
    {
        foreach (var fighter in _party.Concat(_enemies).ToList())
        {
            if (!fighter.Alive || (fighter.Record.Status & 0x300000) != 0) continue;
            var held = fighter.RoundStatus;
            int luck = Math.Clamp(fighter.Record.Stats[FieldCharacter.Luck].Current, 0, 4);
            if (random() % 100 < SleepRecovery[luck] && (held & BattleStatus.Asleep) != 0) Cure(fighter, BattleStatus.Asleep, events);
            if (random() % 100 < SleepRecovery[luck] && (held & BattleStatus.Nightmare) != 0) Cure(fighter, BattleStatus.Nightmare, events);
            if (random() % 100 < ConfusionRecovery[luck] && (held & BattleStatus.Confused) != 0) Cure(fighter, BattleStatus.Confused, events);
            if (random() % 100 < 33 && (held & BattleStatus.Paralysed) != 0) Cure(fighter, BattleStatus.Paralysed, events);
            var record = fighter.Record;
            var now = StatusOf(fighter);
            int change = 0;
            if ((now & BattleStatus.VilePoison) != 0) change -= record.MaxHp / 4;
            if ((now & BattleStatus.Poison) != 0) change -= record.MaxHp * 7 / 100;
            if ((now & BattleStatus.Nightmare) != 0) change -= record.MaxHp * 7 / 100;
            if (record.Words[GearPlace] == RegenerationItem && (now & BattleStatus.Disease) == 0) change += record.MaxHp / 10;
            if (change == 0) continue;
            record.Hp = Math.Clamp(record.Hp + change, 0, record.MaxHp);
            events.Add(new BattleEvent(BattleEventKind.Tick, fighter, fighter, change));
            if (!fighter.Alive) Fall(fighter, events);
        }
        Settle();
    }
}
