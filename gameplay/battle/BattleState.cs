// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Battle;

public enum BattleSide { Party, Enemies }

public enum BattleCommandKind { Attack, Defend, Flee, Item, Cast, Shoot }

/// <summary>
/// One of a member's ARMs in battle (<see cref="BattleArms"/>): its record, name, power (base and first upgrade) and the
/// bullets left, which the field copies back to its roster when the battle ends.
/// </summary>
public sealed class BattleArm
{
    public required int Record { get; init; }
    public required string Name { get; init; }
    public required int Power { get; init; }
    /// <summary>The battle action it performs (skill entry <see cref="Record"/>'s).</summary>
    public required int Action { get; init; }
    public int Bullets { get; set; }
    /// <summary>Maximum bullet capacity (for Bullet Load, item 30); defaults to initial <see cref="Bullets"/> when 0.</summary>
    public int MaxBullets { get; init; }
    /// <summary>Its HIT (<see cref="BattleArms.Accuracy"/>): a shot hits when the draw's (r >> 4) % 100 is under it (the
    /// ARM actions' accuracy routine 7, 0x800A3884, through the hit check 0x800AA4F0). 100 when not given.</summary>
    public int Accuracy { get; init; } = 100;
}

/// <summary>A party member's command for a round: attack a target, defend, flee (the whole party), use
/// <paramref name="Item"/> on a party member, or cast <paramref name="Spell"/> on an enemy or a party member.</summary>
/// <paramref name="Automatic"/>: given by Auto Battle (its critical roll is the auto routine's).
/// <paramref name="Force"/>: the force ability (a skill number) the command is prefixed with (<see cref="BattleState.ForceSkills"/>).
public readonly record struct BattleCommand(BattleCommandKind Kind, Combatant? Target = null, int Item = -1, BattleSpell? Spell = null, BattleArm? Arm = null,
    bool Automatic = false, int Force = -1, BattleArm? Arm2 = null, BattleSpell? Spell2 = null, Combatant? Target2 = null);

/// <summary>One fighter: a party member over its character record, or an enemy over a record of its own.</summary>
public sealed class Combatant
{
    public required BattleSide Side { get; init; }
    /// <summary>The record the rules read and write: the character's own (its HP and FP stay after the battle), or the
    /// enemy's (<see cref="FieldCharacter.FromUnit"/>).</summary>
    public required FieldCharacter Record { get; init; }
    public required string Name { get; init; }
    /// <summary>The battle unit drawn for it.</summary>
    public required int Unit { get; init; }
    /// <summary>The character number of a party member, -1 for an enemy.</summary>
    public int Character { get; init; } = -1;
    /// <summary>The Original Powers / spells the member can cast (<see cref="BattleSpells"/>), in the spell window's order.</summary>
    public IReadOnlyList<BattleSpell> Spells { get; set; } = [];
    /// <summary>The member's ARMs (Ashley's and Brad's original powers), in roster order.</summary>
    public IReadOnlyList<BattleArm> Arms { get; init; } = [];
    /// <summary>The fighter's elemental affinities (an enemy's unit record; none for the party here: what the members'
    /// equipment adds is not established).</summary>
    public BattleElements Elements { get; init; }
    /// <summary>An enemy's rewards (its unit record's EXP and Gella).</summary>
    public int Exp { get; init; }
    public int Gella { get; init; }
    /// <summary>An enemy's letter among the enemies (A, B, …), as the target window shows it.</summary>
    public char Letter { get; init; }
    /// <summary>An enemy's counter chance in percent (<see cref="BattleUnit.CounterRate"/>).</summary>
    public int CounterRate { get; init; }
    /// <summary>Defending this round: the incoming physical power is halved and FP gains doubled.</summary>
    public bool Defending { get; internal set; }
    /// <summary>The statuses held as the round began (battle unit +0x1A8): only those may lift at its end.</summary>
    public BattleStatus RoundStatus { get; internal set; }
    /// <summary>Force levels gained since the round began (battle unit +0x03), for Up Param.</summary>
    public int ForceGained { get; internal set; }
    /// <summary>An enemy's unit data (its AI: <see cref="BattleUnit.Abilities"/>, <see cref="BattleUnit.Rules"/>).</summary>
    public BattleUnit? Source { get; init; }
    /// <summary>The charge (battle unit +0x7CE): formula 30 adds 1.5 × it to the value and clears it (0x800A4880); an
    /// enemy with a charge spends its next turn attacking (0x800D0AC4).</summary>
    public int Charge { get; internal set; }
    /// <summary>Battle unit +0x7D8 bit 0x1000000: the next formula-30 value is doubled (an enemy's Undead Howl).</summary>
    public bool Doubled { get; internal set; }
    /// <summary>Battle unit +0x7D8 bit 0x10: Hunting Time's mark, which AI condition 14 tests.</summary>
    public bool Hunting { get; internal set; }
    /// <summary>Gone from the battle without falling (an enemy's Flee, formula 92).</summary>
    public bool Fled { get; internal set; }
    /// <summary>A linked part's body (battle unit +0x30), null for a body or a party member.</summary>
    public Combatant? Body { get; init; }
    /// <summary>A body's linked parts (battle unit +0x34, +0x38; <see cref="BattleUnit.Parts"/>), each cleared when the
    /// part falls (0x800A9018).</summary>
    public Combatant?[] Parts { get; } = new Combatant?[BattleUnit.LinkedParts];
    /// <summary>Fallen with its body: beaten without rewards (0x800A8FB8 beats a fallen body's parts with no reward).</summary>
    public bool Swept { get; internal set; }
    /// <summary>The stat bonuses the battle added, undone when it ends (<see cref="BattleState.EndBattle"/>).</summary>
    internal readonly int[] StatShifts = new int[FieldCharacter.StatCount];
    /// <summary>Battle fighter +0x2B: elemental affinity bits set by Field (formula 64, 0x800A5914).</summary>
    public byte FieldElements { get; internal set; }
    /// <summary>Whether this member has transformed via Access (Knight Blazer, skill 0x87).</summary>
    public bool Transformed { get; internal set; }
    /// <summary>Whether Reflect (spell 13) is active on this fighter (bounces the next hostile spell back at its caster).</summary>
    public bool Reflecting { get; internal set; }
    /// <summary>A party member's command for this round, null until it is given.</summary>
    public BattleCommand? Command { get; internal set; }
    public bool Alive => Record.Hp > 0 && !Fled;
}

public enum BattleEventKind { Attack, Defend, FleeFailed, Escaped, Defeated, Item, Spell, Missed, Shot, Guarded, Ability,
    /// <summary>Statuses given (<see cref="BattleEvent.Damage"/>: the <see cref="BattleStatus"/> bits), lifted, or a round's
    /// status change of HP (Damage: the signed change).</summary>
    Status, Recovered, Tick }

/// <summary>What happened, in order, for the screen to play: an attack with its damage, an item with the HP it restored
/// (<paramref name="Damage"/>) and its number (<paramref name="Item"/>), a defence, a flee, or a fighter falling.</summary>
/// <remarks>A spell's event holds its number in <paramref name="Item"/> and its damage, or for a heal the HP restored, in
/// <paramref name="Damage"/>.</remarks>
/// <paramref name="Ability"/>: the ability the action names when it is not the plain one (Critical; Advanced Guard on a
/// <see cref="BattleEventKind.Guarded"/>), -1 otherwise.
public readonly record struct BattleEvent(BattleEventKind Kind, Combatant Actor, Combatant? Target = null, int Damage = 0, int Item = -1, int Ability = -1);

/// <summary>How a battle ended. <see cref="Continued"/>: the party fell and the player chose Continue on the defeat
/// screen (the battle is fought again from the state before it; see FieldScene).</summary>
public enum BattleOutcome { None, Victory, Defeat, Escaped, Continued }

/// <summary>The party's reward for a won battle: the beaten enemies' EXP and Gella.</summary>
public readonly record struct BattleRewards(int Exp, int Gella);

/// <summary>A level a party member gained after a battle (its new level counted from 1).</summary>
public readonly record struct LevelGain(Combatant Member, int Level);

/// <summary>
/// A battle's rules: rounds in which each living party member takes a command, then every living fighter acts in
/// initiative order, until one side has fallen or the party has fled.
/// </summary>
/// <remarks>
/// <para>Established from the executable's code (the user's allowed last resort) and checked against the footage's first
/// battle (Ashley 29 ATP / 16 DFP against a Kobold's 11 / 20: hits of 39, 38 and 40 one way and 7 and 6 the other;
/// FP 1 → 17 for a hit dealt and +7 for 7 taken; "Got 4 EXP", "Acquired 16 Gella"):</para>
/// <para><b>Order</b> (0x800A1754): the living fighters, shuffled by sixteen swaps of the first with a random one, then
/// sorted by initiative, highest first (ties keep the shuffle). Initiative (0x800A162C) is the current RES; the
/// command and ability terms it can add are not modelled.</para>
/// <para><b>Attack</b> (action 0: formula 30, power 2 × 10, 0x800AAA28 and 0x800A482C, applied by 0x800A9AE4): the
/// attacker gains 16 FP; the power is halved against a defending target; the value is the target's DFP − the
/// attacker's ATP × power / 10; it is scaled by (100 + (r >> 4) mod 11) / 100, then (r >> 4) mod 2 more is taken
/// (r: two draws of the game's generator), and a positive value is 0. The target loses −value HP (kept to 0) and gains
/// −value × 40 / its maximum HP + 4 FP, doubled while defending. FP counts tenths and is kept to 100. The battle's
/// global damage scale (a percentage at 0x801104F0) is taken as 100, which the footage's numbers fit; where it is
/// set is not established. Misses, elements and the abilities' terms are not modelled.</para>
/// <para><b>Flee</b> (the odds 0x800ABE28, caller 0x800D329C): 100 % when the party's mean level is at least 6 above the enemies', 40 %
/// when more than 4 below, 70 % otherwise, times the luck table (<see cref="EscapeLuck"/>) at the party's best luck.
/// Tried before the enemies act: on success sets battle state 3 (0x800D32AC); on failure shows "Couldn't escape!" and
/// costs the party its turn (0x800D32C4–0x800D32DC).</para>
/// <para><b>The refusal.</b> The executable refuses the Escape command in this order (0x80091FC4): the battle's flags, a
/// byte at gp+0x564 (0x800F6258), with the bit 0x01 give "Time is halted" and the bit 0x10 give "Can't escape!"; the
/// bit 0x10 is set as the battle starts and cleared only when a party member carries the ability that lets the party
/// flee (0x8008FE10 reads the member's word and its bits 0xF80), so a battle whose members may not flee is refused with
/// "Can't escape!"; then the game flag 1011 (the game's flag test, 0x800797B4) gives "Can't run from this battle"
/// (0x8001E2B6) when it is clear. <see cref="CanFlee"/> stands for the first of these: the battle is one the party may
/// not flee from.</para>
/// <para><b>Items</b> (the item command, 0x800B8A24, and the item effect 0x80037470 it shares with the field): one of the
/// party's stock is spent and its HP, FP and stat effects apply to the chosen member (<see cref="FieldCharacter.UseItem"/>)
/// when the user's turn comes; a fallen target takes it on the user instead (not established). Items whose effect is
/// only a status cure, and the user's FP for the action, are not modelled.</para>
/// <para><b>Enemies</b> attack a random living party member: their own choices (the footage's Kobold also flees, and
/// later enemies use skills) are not established.</para>
/// <para><b>Victory</b> (0x800A8E0C): the beaten enemies' EXP and Gella; every living member gains the EXP and the
/// levels it reaches (<see cref="CharacterGrowth"/>).</para>
/// </remarks>
public sealed partial class BattleState
{
    /// <summary>The escape odds' luck table at <see cref="EscapeLuckAddress"/>: percentages for the luck 0..4.</summary>
    public const uint EscapeLuckAddress = 0x800EC7FC;


    public const int AttackFp = 160, DodgeFp = 120;

    private readonly List<Combatant> _party = new();
    private readonly List<Combatant> _enemies = new();
    private readonly BattleAction _attack;
    private readonly byte[] _escapeLuck;
    private readonly int[] _itemCounts;
    private readonly BattleActions _actions;
    private readonly ItemStats _items;

    public IReadOnlyList<Combatant> Party => _party;
    public IReadOnlyList<Combatant> Enemies => _enemies;
    /// <summary>The installed executable's battle actions (a spell's action gives its elements).</summary>
    public BattleActions Actions => _actions;
    public BattleOutcome Outcome { get; private set; }
    /// <summary>Whether the party may flee (random encounters).</summary>
    public bool CanFlee { get; }
    /// <summary>The escape odds' luck percentages, read from the installed WILDARM2.EXE.</summary>
    public IReadOnlyList<byte> EscapeLuck => _escapeLuck;

    /// <summary>A battle between <paramref name="party"/> and <paramref name="enemies"/> (battle unit records), with the
    /// installed executable's actions and escape table.</summary>
    public BattleState(IEnumerable<Combatant> party, IEnumerable<BattleUnit> enemies, BattleActions actions, ReadOnlySpan<byte> executable, bool canFlee,
        int[] itemCounts, ItemStats items)
    {
        _itemCounts = itemCounts; _items = items;
        _party.AddRange(party);
        foreach (var unit in enemies) AddEnemy(unit);
        _attack = actions[BattleActions.Attack];
        _actions = actions;
        _escapeLuck = GameExecutable.At(executable, EscapeLuckAddress, 5).ToArray();
        ReadForce(executable);
        CanFlee = canFlee;
        if (_party.Count == 0 || _enemies.Count == 0) throw new ArgumentException("A battle needs a party and enemies.");
    }

    /// <summary>Auto Battle (G+0x9B6): members with an auto style (<see cref="FieldCharacter.AutoStyle"/>) take no
    /// command and act by it when the round plays (0x800A17F8).</summary>
    public bool Auto { get; set; }

    /// <summary>The battle's command flags (the byte at gp+0x564, 0x800F6258), which refuse a command (0x80091F48):
    /// 0x01 "Time is halted", 0x02 "Cannot change places", 0x04 "Cannot change equipment" and 0x10 "Can't escape!".
    /// The executable's own scripts set them; nothing sets them here yet.</summary>
    public byte CommandFlags { get; set; }

    /// <summary>
    /// Turns Auto Battle on or off: the game's byte G+0x9B6 (0x8011B0A6), which the battle's Auto command toggles and
    /// which the System menu's Auto choice keeps (0x80091DFC).
    /// </summary>
    public void ToggleAuto() => Auto = !Auto;

    /// <summary>The formation's arrangement (<see cref="EnemyFormation.Layout"/>), which places the fighters.</summary>
    public int Layout { get; init; }

    /// <summary>The formation's camera preset (<see cref="EnemyFormation.Low"/>).</summary>
    public int CameraPreset { get; init; }

    /// <summary>The personal skills' values (Up HP's percent); without them a level gains no Up HP bonus.</summary>
    public Wol.Games.Wild2.Field.PersonalSkills? Skills { get; init; }

    private bool Automatic(Combatant member) => Auto && member.Record.AutoStyle is FieldCharacter.AutoAttack or FieldCharacter.AutoPowers;

    /// <summary>
    /// An automatic member's command: Attack on a living enemy drawn at random (0x800D0F58 through 0x800D0B04); with
    /// original powers first, an ARM with bullets is shot, else an attack spell with the FP is cast, else it attacks.
    /// The second's order is inferred from the routine's calls (0x800D1744), not read through.
    /// </summary>
    private BattleCommand AutoCommand(Combatant member)
    {
        if (member.Record.AutoStyle == FieldCharacter.AutoPowers && !PowersBlocked(member))
        {
            if (_party.FirstOrDefault(p => !p.Alive) is { } fallen
                && member.Spells.Where(s => s.Number is 8 or 24 && CanCast(member, s)).Select(s => (BattleSpell?)s).FirstOrDefault() is { } revive)
                return new BattleCommand(BattleCommandKind.Cast, fallen, Spell: revive);
            if (_party.FirstOrDefault(p => p.Alive && p.Record.Hp < p.Record.MaxHp / 2) is { } wounded
                && member.Spells.Where(s => s.Number is 7 or 23 or 50 or 55 && CanCast(member, s)).Select(s => (BattleSpell?)s).FirstOrDefault() is { } heal)
                return new BattleCommand(BattleCommandKind.Cast, wounded, Spell: heal);
            // Retail 0x800D17A4–0x800D17D8: if a plain physical attack defeats a living enemy (Hp < Atp * 2 - Dfp),
            // conserve FP/bullets and attack.
            int atp2 = member.Record.Stats[FieldCharacter.Atp].Current * 2;
            if (_enemies.Any(e => e.Alive && e.Record.Hp < atp2 - e.Record.Stats[FieldCharacter.Dfp].Current))
                return new BattleCommand(BattleCommandKind.Attack, Automatic: true);
            if (!member.Transformed && member.Arms.FirstOrDefault(arm => arm.Bullets > 0) is { } arm) return new BattleCommand(BattleCommandKind.Shoot, Arm: arm);
            if (member.Spells.Where(spell => spell.OnEnemy && CanCast(member, spell)).Select(spell => (BattleSpell?)spell).FirstOrDefault() is { } spell)
                return new BattleCommand(BattleCommandKind.Cast, Spell: spell);
        }
        return new BattleCommand(BattleCommandKind.Attack, Automatic: true);
    }

    /// <summary>The next living party member without a command this round, or null when all have one.</summary>
    public Combatant? NextCommander => _party.FirstOrDefault(member => member.Alive && member.Command == null && !Automatic(member));

    /// <summary>Clears the most recently assigned party member's command this round (retail Circle cancel in multi-member
    /// command selection) and returns whether a previous member's command was undone.</summary>
    public bool CancelLastCommand()
    {
        for (int i = _party.Count - 1; i >= 0; i--)
        {
            var member = _party[i];
            if (!member.Alive || member.Command == null || Automatic(member)) continue;
            member.Command = null;
            return true;
        }
        return false;
    }

    /// <summary>Gives <paramref name="member"/> its command for this round. A flee is the whole party's.</summary>
    public void Command(Combatant member, BattleCommand command)
    {
        if (member.Side != BattleSide.Party || !member.Alive) throw new InvalidOperationException($"{member.Name} cannot take a command.");
        if (command.Kind == BattleCommandKind.Flee && !CanFlee) throw new InvalidOperationException("This battle cannot be fled.");
        if (command.Kind == BattleCommandKind.Attack && !ForceSelfContained(command.Force) && command.Target is not { Side: BattleSide.Enemies }) throw new ArgumentException("An attack needs an enemy target.");
        if (command.Kind == BattleCommandKind.Item)
        {
            bool offensive = ItemStats.IsAttackItem(command.Item);
            if (!Usable(command.Item) || command.Target is not { } tgt || tgt.Side != (offensive ? BattleSide.Enemies : BattleSide.Party))
                throw new ArgumentException("An item needs one the party carries and a valid target.");
        }
        if (command.Kind == BattleCommandKind.Cast && (command.Spell is not { } spell || !member.Spells.Contains(spell) || !CanCast(member, spell)
            || command.Target is not { } aim || (aim.Side == BattleSide.Enemies) != spell.OnEnemy))
            throw new ArgumentException("A spell needs one the member knows and has the FP for, and a target on the side it is cast on.");
        if (command.Kind == BattleCommandKind.Flee)
            foreach (var other in _party.Where(other => other.Alive)) other.Command = command;
        else member.Command = command;
    }

    /// <summary>The living fighters in the order a round plays them (see the remarks).</summary>
    public List<Combatant> Order(Func<int> random)
    {
        var fighters = _party.Concat(_enemies).Where(fighter => fighter.Alive).ToList();
        int n = fighters.Count;
        for (int i = 0; i < 16 && n > 0; i++)
        {
            int j = random() % n;
            (fighters[0], fighters[j]) = (fighters[j], fighters[0]);
        }
        for (int i = 0; i < n; i++)
            for (int j = i; j < n; j++)
                if (Initiative(fighters[j]) > Initiative(fighters[i])) (fighters[i], fighters[j]) = (fighters[j], fighters[i]);
        // Accelerator: a fighter whose command it prefixes acts first (battle unit +0x7D4 bit 0x400000, set at the
        // round's start for a first entry of action 131, skill 0x84, 0x800D1AE8, and moved ahead by 0x800A1CD0).
        var first = fighters.Where(fighter => fighter.Command is { Force: AcceleratorSkill }).ToList();
        return first.Concat(fighters.Except(first)).ToList();
    }

    /// <summary>A fighter's initiative: its RES, raised by RES × 25 × RES Up's level / 100 near death (personal skill 9,
    /// 0x800A16E4).</summary>
    private static int Initiative(Combatant fighter)
    {
        int res = fighter.Record.Stats[FieldCharacter.Res].Current;
        return NearDeath(fighter) ? res + res * 25 * fighter.Record.SkillLevel(ResUpSkill) / 100 : res;
    }

    /// <summary>
    /// Plays a round once every living member has its command: a flee first when chosen, then each fighter in
    /// <see cref="Order"/>. <paramref name="random"/> draws the game's generator (0..32767).
    /// </summary>
    public IReadOnlyList<BattleEvent> PlayRound(Func<int> random)
    {
        if (Outcome != BattleOutcome.None) throw new InvalidOperationException("The battle is over.");
        if (NextCommander is { } waiting) throw new InvalidOperationException($"{waiting.Name} has no command yet.");
        var events = new List<BattleEvent>();
        foreach (var member in _party.Where(member => member.Alive && member.Command == null && Automatic(member))) member.Command = AutoCommand(member);
        foreach (var fighter in _party.Concat(_enemies)) fighter.Defending = fighter.Command?.Kind == BattleCommandKind.Defend;
        // Auto Guard (personal skill 11, 0x800B4298): a member near death guards with 50 × its level percent.
        foreach (var member in _party.Where(member => NearDeath(member) && member.Record.SkillLevel(AutoGuardSkill) > 0))
            if (random() % 100 < 50 * member.Record.SkillLevel(AutoGuardSkill)) member.Defending = true;
        var fleeing = _party.Any(member => member.Command?.Kind == BattleCommandKind.Flee);
        var leader = _party.First(member => member.Alive);
        if (fleeing)
        {
            if (random() % 100 < EscapePercent())
            {
                events.Add(new BattleEvent(BattleEventKind.Escaped, leader));
                Outcome = BattleOutcome.Escaped;
                ClearCommands();
                return events;
            }
            events.Add(new BattleEvent(BattleEventKind.FleeFailed, leader));
        }
        BeginRoundStatuses();
        ForceParameters();
        foreach (var fighter in Order(random))
        {
            _previousActor = _currentActor;
            _currentActor = fighter;
            if (Outcome != BattleOutcome.None) break;
            if (!fighter.Alive) continue;
            // A held fighter does nothing; a confused one strikes anyone standing (0x800D0F58, mode 15).
            if (Held(fighter)) continue;
            if ((StatusOf(fighter) & BattleStatus.Confused) != 0)
            {
                var anyone = _party.Concat(_enemies).Where(other => other != fighter && Pickable(other)).ToList();
                if (anyone.Count > 0) Attack(fighter, anyone[random() % anyone.Count], random, events);
                Settle();
                continue;
            }
            if (fighter.Side == BattleSide.Party)
            {
                if (fighter.Command is not { } command || command.Kind == BattleCommandKind.Flee) continue;
                // A force command's ability acts first (its own entry ahead of the command's, 0x80093D48).
                if (command.Force >= 0) Force(fighter, command.Force, events, command.Target);
                if (command.Kind == BattleCommandKind.Defend) { GainFp(fighter, AttackFp); events.Add(new BattleEvent(BattleEventKind.Defend, fighter)); continue; }
                if (command.Kind == BattleCommandKind.Item)
                {
                    if (_itemCounts[command.Item] <= 0) continue;
                    _itemCounts[command.Item]--;
                    GainFp(fighter, AttackFp);
                    if (command.Item == LuckyCardItem)
                    {
                        LuckyCardUsed = true;
                        events.Add(new BattleEvent(BattleEventKind.Item, fighter, fighter, 0, command.Item));
                        continue;
                    }
                    if (ItemStats.IsAttackItem(command.Item))
                    {
                        // Retail 0x800B8AAC–0x800B8B00: item +0x16 gives the battle skill (thrown items 48..55 use
                        // formula 59 fixed damage -(power10 * 10), 0x800A579C; elemental gems 56..63 use formula 36
                        // magic damage, 0x800A4AF8).
                        int skill = _items.BattleSkill(command.Item);
                        int actId = _actions.SkillAction(skill);
                        var action = _actions[actId];
                        int skillFlags = _actions.SkillFlags(skill);
                        var foes = command.Force == MysticSkill || action.TargetClass == 3
                            ? _enemies.Where(Pickable).ToList()
                            : (command.Target is { Alive: true } aimed ? [aimed] : RandomLiving(_enemies, random) is { } any ? [any] : []);
                        foreach (var foe in foes)
                        {
                            var aim = ReflectTarget(fighter, foe, skillFlags);
                            if (KindBlocked(fighter, aim, action))
                            {
                                events.Add(new BattleEvent(BattleEventKind.Missed, fighter, aim));
                                continue;
                            }
                            bool isMagic = action.Formula == MagicDamageFormula;
                            int power = SkilledPower(action.Power * 10, fighter, aim, magic: isMagic, random: random);
                            int raw = action.Formula == FixedItemDamageFormula
                                ? -power * 10
                                : aim.Record.Stats[FieldCharacter.Mgr].Current - fighter.Record.Stats[FieldCharacter.Sor].Current * power / 10;
                            raw = raw * (100 + (random() >> 4) % 11) / 100;
                            raw -= (random() >> 4) % 2;
                            if (raw > 0) raw = 0;
                            int val = EffectiveElements(aim).Apply(raw, action.Elements);
                            if (val > 0)
                            {
                                int absorbed = Math.Clamp(val, 0, aim.Record.MaxHp - aim.Record.Hp);
                                aim.Record.Hp += absorbed;
                                events.Add(new BattleEvent(BattleEventKind.Item, fighter, aim, -absorbed, command.Item));
                                continue;
                            }
                            int dmg = Math.Max(0, -val);
                            int aimHpBefore = aim.Record.Hp;
                            aim.Record.Hp = Math.Clamp(aimHpBefore - dmg, 0, aim.Record.MaxHp);
                            StruckFp(aim, dmg, aimHpBefore);
                            events.Add(new BattleEvent(BattleEventKind.Item, fighter, aim, dmg, command.Item));
                            if (!aim.Alive) Fall(aim, events);
                            else Afflict(aim, action, random, events);
                        }
                        Settle();
                        continue;
                    }
                    int cures = _items.Cures(command.Item);
                    var ally = command.Target!.Alive || (cures & (int)BattleStatus.Down) != 0 ? command.Target : fighter;
                    // Mystic or Mega Berry (item 2): reaches every standing member (or all members when reviving KO'd allies).
                    bool partyWide = command.Force == MysticSkill || command.Item == MegaBerryItem;
                    var targets = partyWide
                        ? ((cures & (int)BattleStatus.Down) != 0 ? _party.ToList() : _party.Where(member => member.Alive).ToList())
                        : [ally];
                    foreach (var member in targets)
                    {
                        if (command.Item == BulletLoadItem)
                        {
                            foreach (var weapon in member.Arms) weapon.Bullets = Math.Max(weapon.Bullets, weapon.MaxBullets);
                            events.Add(new BattleEvent(BattleEventKind.Item, fighter, member, 0, command.Item));
                            continue;
                        }
                        int beforeStatus = member.Record.Status;
                        int beforeFp = member.Record.Fp;
                        int healed = (StatusOf(member) & BattleStatus.Disease) != 0 && (cures & (int)BattleStatus.Disease) == 0
                            ? 0 : member.Record.UseItem(_items, command.Item);
                        if (member.Record.Fp != beforeFp)
                        {
                            // Retail 0x800AAD70–0x800AAD98: route item FP changes through SetFp so force-level
                            // Restore HP / Up Param. and the 100 FP status cure (0x7FE) trigger.
                            int newFp = member.Record.Fp;
                            member.Record.Fp = beforeFp;
                            SetFp(member, newFp);
                        }
                        if (healed == 0 && cures != 0) member.Record.Status &= ~cures;
                        int lifted = beforeStatus & ~member.Record.Status;
                        if (lifted != 0) events.Add(new BattleEvent(BattleEventKind.Recovered, fighter, member, lifted));
                        events.Add(new BattleEvent(BattleEventKind.Item, fighter, member, healed, command.Item));
                    }
                    continue;
                }
                if (command.Kind == BattleCommandKind.Shoot && command.Arm is { Bullets: > 0 } arm)
                {
                    var aim = command.Target is { Alive: true } aimed ? aimed : RandomLiving(_enemies, random);
                    if (aim != null) Shoot(fighter, arm, aim, random, events, command.Force);
                    // ARM x 2: the second ARM's shot (its own target, or any standing enemy).
                    if (command.Arm2 is { Bullets: > 0 } second && Outcome == BattleOutcome.None
                        && (command.Target2 is { Alive: true } aim2 ? aim2 : RandomLiving(_enemies, random)) is { } secondAim)
                        Shoot(fighter, second, secondAim, random, events);
                    Settle();
                    continue;
                }
                if (command.Kind == BattleCommandKind.Cast && command.Spell is { } spell)
                {
                    bool revives = spell.Number is 8 or 24;
                    var on = command.Target is { } aimed && (aimed.Alive || revives) ? aimed : spell.OnEnemy ? RandomLiving(_enemies, random) : fighter;
                    if (on == null) { Settle(); continue; }
                    // DualCast: a matched pair may combine (0x8009B038); otherwise both are cast in turn.
                    if (command.Spell2 is { } second && Combination(fighter, spell, second, random) is { } combined)
                    {
                        if (CanCast(fighter, combined))
                        {
                            // The Critical Heal's action reaches every member (its target class 4).
                            if (_actions[combined.Action].TargetClass == 4)
                            {
                                bool paid = false;
                                foreach (var member in _party.Where(member => member.Alive))
                                {
                                    Cast(fighter, combined, member, random, events, spread: paid);
                                    paid = true;
                                }
                            }
                            else Cast(fighter, combined, on, random, events);
                        }
                    }
                    else
                    {
                        var reachedList = Spread(fighter, spell, on, command.Force);
                        int spellPercent = command.Force == ExtendSkill && _actions[spell.Action].TargetClass is not (3 or 4 or 5 or 6)
                            ? ForcePercent(ExtendSkill) : 100;
                        bool paid = false;
                        foreach (var reached in reachedList)
                            if ((reached.Alive || revives) && (paid || CanCast(fighter, spell)))
                            {
                                Cast(fighter, spell, reached, random, events, spread: paid, percent: spellPercent);
                                paid = true;
                            }
                        if (command.Spell2 is { } next && Outcome == BattleOutcome.None)
                        {
                            bool revives2 = next.Number is 8 or 24;
                            var on2 = command.Target2 is { } aimed2 && (aimed2.Alive || revives2) ? aimed2 : next.OnEnemy ? RandomLiving(_enemies, random) : fighter;
                            if (on2 != null)
                            {
                                bool paid2 = false;
                                foreach (var reached in Spread(fighter, next, on2, -1))
                                    if ((reached.Alive || revives2) && (paid2 || CanCast(fighter, next)))
                                    {
                                        Cast(fighter, next, reached, random, events, spread: paid2);
                                        paid2 = true;
                                    }
                            }
                        }
                    }
                    Settle();
                    continue;
                }
                if (IsCombine(command.Force)) { if (Technique(fighter) is var technique and >= 0) PerformTechnique(fighter, technique, command.Target, random, events); continue; }
                if (command.Force == AccessSkill) { TransformAccess(fighter, _actions); continue; }
                if (ForceSelfContained(command.Force)) { PerformForceSpecial(fighter, command.Force, command.Target, random, events); continue; }
                var target = command.Target is { Alive: true } chosen ? chosen : RandomLiving(_enemies, random);
                if (target != null) Attack(fighter, target, random, events, CriticalRoll(fighter, command.Automatic, random));
            }
            else EnemyTurn(fighter, random, events);
            Settle();
        }
        if (Outcome == BattleOutcome.None) EndRoundStatuses(random, events);
        _round++;
        ClearCommands();
        return events;
    }

    private void ClearCommands()
    {
        foreach (var member in _party) member.Command = null;
    }

    private static Combatant? RandomLiving(List<Combatant> side, Func<int> random)
    {
        var living = side.Where(fighter => fighter.Alive).ToList();
        return living.Count == 0 ? null : living[random() % living.Count];
    }

    /// <summary>Whether <paramref name="item"/> can be chosen in battle: the party carries it and it restores HP or FP.</summary>
    /// <summary>Continue was chosen on the defeat screen: the outcome becomes <see cref="BattleOutcome.Continued"/>.</summary>
    public void ContinueChosen()
    {
        if (Outcome == BattleOutcome.Defeat) Outcome = BattleOutcome.Continued;
    }

    /// <summary>Whether Lucky Card (item 19) was used in this battle (doubles EXP and Gella rewards).</summary>
    public bool LuckyCardUsed { get; private set; }
    public const int MegaBerryItem = 2, LuckyCardItem = 19, BulletLoadItem = 30;
    public const int GimelCoin = 47;

    public bool Usable(int item) => item >= 0 && item < _itemCounts.Length && _itemCounts[item] > 0
        && (_items.HpEffect(item) != 0 || _items.FpEffect(item) != 0 || _items.Cures(item) != 0 || item is LuckyCardItem or BulletLoadItem || ItemStats.IsAttackItem(item));

    /// <summary>The items <see cref="Usable"/> in battle, by number.</summary>
    public IEnumerable<int> UsableItems => Enumerable.Range(0, _itemCounts.Length).Where(Usable);

    /// <summary>How many of <paramref name="item"/> the party carries.</summary>
    public int Carried(int item) => _itemCounts[item];

    /// <summary>One physical attack (see the remarks).</summary>
    /// <summary>
    /// The personal skills' chance routine (0x80073FC4): a skill's level × its value × the luck factor (0x800EB8E0: 1, 2,
    /// 4, 6, 8 for luck 0–4) / 4, at most 100.
    /// </summary>
    public int SkillChance(Combatant fighter, int skill)
    {
        if (Skills == null) return 0;
        int luck = Math.Clamp(fighter.Record.Stats[FieldCharacter.Luck].Current, 0, LuckFactors.Length - 1);
        return Math.Min(100, fighter.Record.SkillLevel(skill) * Skills.Value(skill) * LuckFactors[luck] / 4);
    }

    private static readonly int[] LuckFactors = [1, 2, 4, 6, 8];
    public const int CriticalSkill = 4, AdvancedGuardSkill = 5, CounterSkill = 6;

    /// <summary>
    /// Whether a party member's Attack is a critical: a command's when random % 100 + 1 is at most the Critical chance
    /// (<see cref="SkillChance"/>, 0x80091500); Auto Battle's when random % 100 is under 12 × Critical's level
    /// (0x800D0FB0). A critical performs the Critical ability's action (power 4 to the Attack's 2).
    /// </summary>
    private bool CriticalRoll(Combatant member, bool automatic, Func<int> random)
    {
        int level = member.Record.SkillLevel(CriticalSkill);
        if (level == 0) return false;
        return automatic ? random() % 100 < 12 * level : random() % 100 + 1 <= SkillChance(member, CriticalSkill);
    }

    /// <summary>Retail unit-kind vs HitClass immunity checks (WILDARM2.EXE 0x800AA530, 0x800AA554, 0x800AA6EC,
    /// 0x800AA72C, 0x800AA77C): kind bit 0x10 blocks HitClass 0x10 even on sure hits; kind bits 0x01/0x02/0x08 require
    /// matching HitClass bits (bypassed by sure hits, and bit 0x02 is also bypassed when the attacker holds status
    /// 0x00400000).</summary>
    private static bool KindBlocked(Combatant attacker, Combatant target, BattleAction action, bool sure = false)
    {
        if (target.Source is not { Kind: var kind } || kind == 0) return false;
        int flags = action.HitClass;
        if ((kind & 0x10) != 0 && (flags & 0x10) != 0) return true;
        if (sure) return false;
        if ((kind & 0x02) != 0 && (flags & 0x02) == 0 && (attacker.Record.Status & 0x400000) == 0) return true;
        if ((kind & 0x01) != 0 && (flags & 0x01) == 0) return true;
        if ((kind & 0x08) != 0 && (flags & 0x08) == 0) return true;
        return false;
    }

    /// <summary>
    /// A physical attack (the plain Attack or a critical). Before an enemy's attack lands on a party member, Advanced
    /// Guard may turn it aside (random % 100 under its <see cref="SkillChance"/>, 0x800B4054): the Advanced Guard ability
    /// takes its place and does nothing. After a hit that leaves its target standing, the target may counter (random %
    /// 100 under Counter's chance for a member, the unit record's rate for an enemy; 0x800AA290): it attacks the attacker
    /// at once, and a counter is not countered.
    /// </summary>
    public void Attack(Combatant attacker, Combatant target, Func<int> random, List<BattleEvent> events, bool critical = false, bool counter = false,
        BattleAction? performed = null, int ability = -1)
    {
        if (attacker.Side == BattleSide.Enemies && target.Side == BattleSide.Party && !counter && ability is -1 or BattleActions.NormalAttackSkill
            && random() % 100 < SkillChance(target, AdvancedGuardSkill))
        {
            events.Add(new BattleEvent(BattleEventKind.Guarded, target, attacker, Ability: BattleActions.AdvancedGuardSkill));
            return;
        }
        var action = performed ?? (critical ? _actions[_actions.SkillAction(BattleActions.CriticalSkill)] : _attack);
        // The hit check (0x800AA4F0 with the Attack's accuracy routine 0x800A3858): unit-kind vs HitClass immunities
        // (0x800AA530–0x800AA79C) or status bit 0x1000 (0x800AA65C) force a physical miss; otherwise a hit when
        // (r >> 4) % 100 < 100 - target.Stat7 (or target is Held).
        if (KindBlocked(attacker, target, action))
        {
            events.Add(new BattleEvent(BattleEventKind.Missed, attacker, target));
            return;
        }
        int hitChance = ((int)StatusOf(target) & 0x1000) != 0 ? 0 : 100 - target.Record.Stats[FieldCharacter.Stat7].Current;
        if (!Held(target) && (random() >> 4) % 100 >= hitChance)
        {
            // Retail 0x800B6A44 (0x800AB534 mode 3): a fighter that dodges a missed attack gains 120 tenths FP
            // (doubled while Defending or wearing Force Unit, capped to 10 while Downhearted).
            GainFp(target, target.Defending ? DodgeFp * 2 : DodgeFp);
            events.Add(new BattleEvent(BattleEventKind.Missed, attacker, target));
            return;
        }
        GainFp(attacker, AttackFp);
        int power = SkilledPower(action.Power * 10, attacker, target, magic: false, random: random);
        if (target.Defending) power /= 2;
        var a = attacker.Record; var t = target.Record;
        int value = t.Stats[FieldCharacter.Dfp].Current - a.Stats[FieldCharacter.Atp].Current * power / 10;
        // Formula 30's charge (0x800A4880): 1.5 × the charge more, doubled once by the enemy's flag; both are spent.
        value += value * attacker.Charge * 3 / 2;
        if (attacker.Doubled) value *= 2;
        attacker.Charge = 0; attacker.Doubled = false;
        value = value * (100 + (random() >> 4) % 11) / 100;
        value -= (random() >> 4) % 2;
        if (value > 0) value = 0;
        value = EffectiveElements(target).Apply(value, action.Elements);
        if (value > 0) value = 0;
        int damage = -value;
        int hpBefore = t.Hp;
        t.Hp = Math.Clamp(hpBefore - damage, 0, t.MaxHp);
        StruckFp(target, damage, hpBefore);
        events.Add(new BattleEvent(BattleEventKind.Attack, attacker, target, damage,
            Ability: critical ? BattleActions.CriticalSkill : ability is BattleActions.NormalAttackSkill ? -1 : ability));
        Afflict(target, action, random, events);
        if (!target.Alive) { Fall(target, events); return; }
        if (damage > 0 && (StatusOf(target) & BattleStatus.Asleep) != 0) Cure(target, BattleStatus.Asleep, events);
        if (counter || !attacker.Alive) return;
        int chance = target.Side == BattleSide.Party ? SkillChance(target, CounterSkill) : target.CounterRate;
        if (random() % 100 < chance) Attack(target, attacker, random, events, counter: true);
    }

    /// <summary>Whether <paramref name="member"/> has the FP for <paramref name="spell"/>.</summary>
    public static bool CanCast(Combatant member, BattleSpell spell) => member.Record.Fp >= SpellCost(member, spell);

    /// <summary>A spell's FP cost in tenths with Cut FP Use (personal skill 0, 0x80073EC4): the cost in FP less the
    /// skill's level, kept to 0..100.</summary>
    public static int SpellCost(Combatant member, BattleSpell spell) =>
        Math.Clamp(spell.FpCost / 10 - member.Record.SkillLevel(CutFpSkill), 0, 100) * 10;

    /// <summary>
    /// Casts <paramref name="spell"/>: its FP cost is spent and its action's formula resolved. Formula 36 (Flame,
    /// Freeze: 0x800A4AF8) is the target's MGR less the caster's SOR × power / 10, as formula 30 is DFP less ATP: a
    /// negative value is damage; formula 39 (Heal: 0x800A4C3C) is the caster's SOR × power / 10, HP restored. Both are
    /// read from the executable's code (the user's allowed last resort), the powers from the action table (3 and 5,
    /// × 10). The variance and then the target's elements (<see cref="BattleElements"/>) are applied as the value-applying
    /// routine does (0x800A9AE4); the FP a struck fighter gains is the attack's and the caster gains none (inferred).
    /// Footage (Lilka's prologue): Flame takes 18 HP from a Gohm, which halves fire; Heal restores 62 HP.
    /// <para>Formula 54 (0x800A541C) is the target's missing HP, so Hi-Revive and bolt restore all of it, and formula
    /// 66 (0x800A5D14) is empty, so the action it belongs to does nothing.</para>
    /// <para>The stat formulas (MageWeapon, Shield, Protect, Quick, Air Screen and the rest) change the target's own
    /// stats and write no value at all, so the spell neither wounds nor heals (<see cref="ShiftStats"/>); formula 97
    /// (Revive: 0x800A7384) restores the target's vitality in tenths and formula 57 (Life Drain: 0x800A5668) gives the
    /// damage of the target's own remaining HP. A formula that is not built yet is played as a plain attack, as the
    /// enemies' unbuilt formulas are (<see cref="UnbuiltFormulas"/>).</para>
    /// </summary>
    public void Cast(Combatant caster, BattleSpell spell, Combatant target, Func<int> random, List<BattleEvent> events, bool spread = false, int percent = 100)
    {
        // A spread spell (Extend) is paid once, for its first target.
        if (!spread) caster.Record.Fp -= SpellCost(caster, spell);
        var action = _actions[spell.Action];
        // Reflect (spell 13): grants Reflect barrier; Dispel (spell 6): strips Reflect and positive stat buffs.
        if (spell.Number == 13)
        {
            target.Reflecting = true;
            events.Add(new BattleEvent(BattleEventKind.Spell, caster, target, 0, spell.Number));
            return;
        }
        if (spell.Number == 6)
        {
            target.Reflecting = false;
            target.Record.Status &= ~action.Cures;
            for (int k = 0; k < FieldCharacter.StatCount; k++)
                if (target.StatShifts[k] > 0) { target.Record.Stats[k].Bonus -= target.StatShifts[k]; target.StatShifts[k] = 0; }
            target.Record.Refresh();
            events.Add(new BattleEvent(BattleEventKind.Spell, caster, target, 0, spell.Number));
            return;
        }
        // Retail Reflect check (WILDARM2.EXE 0x800AB148–0x800AB1E8): reflectable skills (skill flags bit 0x20) bounce
        // off a target with Reflect status or Reflex gear (0x5F); Reflex never expires (0x800AB1B4).
        target = ReflectTarget(caster, target, spell.Flags);
        // Retail unit-kind vs HitClass immunity checks (0x800AA530–0x800AA79C) and instant-death evasion checks
        // (0x800AA688, 0x800AA6B4, 0x800AA7A8–0x800AA7F0).
        if (KindBlocked(caster, target, action))
        {
            events.Add(new BattleEvent(BattleEventKind.Missed, caster, target));
            return;
        }
        if ((action.HitClass & InstantDeathClass) != 0 && target.Side == BattleSide.Party)
        {
            if ((target.Record.Status & DeathShield) != 0
                || target.Record.Words[GearPlace] is AllGuardA or AllGuardB or 102
                || (target.Record.SkillLevel(DownGuardSkill) is var guard and > 0
                    && (random() >> 4) % 100 >= 100 - 100 * guard / 4))
            {
                events.Add(new BattleEvent(BattleEventKind.Missed, caster, target));
                return;
            }
        }
        if (action.Formula is 0 or EmptyFormula)
        {
            // Formula 0 (status/buff-only spells: Restore, Rise&Shine, Thanatos X, Counterattack, Defencer) and
            // 0x800A5D14 (formula 66): no HP damage, just apply the action's status inflicts/cures.
            Afflict(target, action, random, events);
            events.Add(new BattleEvent(BattleEventKind.Spell, caster, target, 0, spell.Number));
            return;
        }
        if (action.Formula == FieldFormula)
        {
            // 0x800A5914 (Field, spell 30): selects 1..3 elements by caster Luck from a 32-swap shuffle of 0..7
            // and sets that many unset bits of target's +0x2B element mask.
            int added = ApplyFieldElements(caster, target, random);
            Afflict(target, action, random, events);
            events.Add(new BattleEvent(BattleEventKind.Spell, caster, target, added, spell.Number));
            return;
        }
        if (action.Formula == AntiMagicFormula)
        {
            // Anti-Magic (formula 68, 0x800A5D24): clears all stat bonuses on every combatant in battle.
            foreach (var fighter in _party.Concat(_enemies))
            {
                for (int k = 0; k < FieldCharacter.StatCount; k++)
                    if (fighter.StatShifts[k] != 0) { fighter.Record.Stats[k].Bonus -= fighter.StatShifts[k]; fighter.StatShifts[k] = 0; }
                fighter.Record.Refresh();
            }
            events.Add(new BattleEvent(BattleEventKind.Spell, caster, target, 0, spell.Number));
            return;
        }
        if (action.Formula == SkillDrainFormula)
        {
            // Skil Drain (formula 79, 0x800A6458): collects enemy abilities whose skill flags have bit 0x10
            // (learnable Red Magic), picks one at random, and adds it to the caster's Spells.
            int learned = -1;
            if (target.Source is { Abilities.Count: > 0 } unit)
            {
                var candidates = new List<int>();
                foreach (int skillId in unit.Abilities)
                    if (skillId >= BattleSpells.FirstSkill && skillId < BattleSpells.FirstSkill + BattleSpells.Count
                        && (_actions.SkillFlags(skillId) & 0x10) != 0)
                        candidates.Add(skillId);
                if (candidates.Count > 0)
                {
                    int picked = candidates[random() % candidates.Count];
                    int spellNum = picked - BattleSpells.FirstSkill;
                    int pickedAct = _actions.SkillAction(picked);
                    if (pickedAct >= 0 && !caster.Spells.Any(s => s.Number == spellNum))
                    {
                        var drained = new BattleSpell(spellNum, _actions.SkillName(picked), pickedAct,
                            _actions.SkillCost(picked), _actions.SkillFlags(picked), _actions[pickedAct].TargetClass);
                        caster.Spells = [.. caster.Spells, drained];
                        LearnedRedMagic.Add(spellNum);
                        learned = spellNum;
                    }
                }
            }
            events.Add(new BattleEvent(BattleEventKind.Spell, caster, target, Math.Max(0, learned), spell.Number));
            return;
        }
        // A stat formula changes the target's own stats and writes no value (0x800A3BE8 and the formulas after it).
        if (ShiftStats(action.Formula, target) is { } changed)
        {
            Afflict(target, action, random, events);
            events.Add(new BattleEvent(BattleEventKind.Spell, caster, target, changed, spell.Number));
            return;
        }
        bool heals = action.Formula is HealFormula or MissingHpFormula or ReviveFormula;
        bool physical = action.Formula is BattleActions.PhysicalFormula or BionicFormula;
        int power = SkilledPower(action.Power * 10, caster, target, magic: !physical, damaging: !heals, random: random);
        var a = caster.Record; var t = target.Record;
        int sor = a.Stats[FieldCharacter.Sor].Current;
        int value;
        switch (action.Formula)
        {
            case BattleActions.PhysicalFormula:
                // Wolf Fang (60) / Last Fang (61) / Hot Fencer (110) / Gun Blaze (113): physical formula 30 using ATP vs DFP.
                value = t.Stats[FieldCharacter.Dfp].Current - a.Stats[FieldCharacter.Atp].Current * power / 10;
                break;
            case BionicFormula:
                // Kanon's Bionics (formula 34, 0x800A494C): STR vs target DFP.
                value = t.Stats[FieldCharacter.Dfp].Current - a.Stats[FieldCharacter.Str].Current * power / 10;
                break;
            case AbsoluteZeroFormula:
                // Goldhammer (58, 0x800A4B54): sets double-Gella battle flag 0x04 and deals magic damage.
                GoldhammerUsed = true;
                value = t.Stats[FieldCharacter.Mgr].Current - sor * power / 10;
                break;
            case ErgPhasorFormula:
            {
                // Erg Phasor (formula 42, 0x800A4D64–0x800A4DC8): multiplier by caster HP% (<10%:5, <51%:2, <100%:1, 100%:3).
                int pct = a.MaxHp > 0 ? a.Hp * 100 / a.MaxHp : 100;
                int mult = pct < 10 ? 5 : pct < 51 ? 2 : pct < 100 ? 1 : 3;
                value = t.Stats[FieldCharacter.Mgr].Current - sor * mult * power / 10;
                break;
            }
            case GellaCrazyFormula:
                // GellaCrazy (formula 55, 0x800A5448 + 0x800AAB28): deals -(PartyGella % 10000) and spends the thrown
                // remainder (PartyGella = PartyGella / 10000 * 10000) once per cast.
                if (!spread) { _gellaCrazyThrown = PartyGella % 10000; PartyGella = PartyGella / 10000 * 10000; }
                value = -_gellaCrazyThrown;
                break;
            case LastBurstFormula:
                // Last Burst (formula 102, 0x800A77C4): drops caster FP to 0 and HP to 1, deals massive AoE magic damage.
                if (!spread) { a.Fp = 0; a.Hp = Math.Min(a.Hp, 1); }
                value = t.Stats[FieldCharacter.Mgr].Current - sor * power / 10;
                break;
            case MagicDamageFormula:
            case LifeDrainDrainFormula:
            case BanisherFormula:
            case CancellerFormula:
                value = t.Stats[FieldCharacter.Mgr].Current - sor * power / 10;
                break;
            case HealFormula:
                value = sor * power / 10;
                break;
            case MissingHpFormula:
                value = t.MaxHp - t.Hp;
                break;
            case ReviveFormula:
                value = t.Stats[FieldCharacter.Vit].Current * power / 10;
                break;
            case TurnUndeadFormula:
                // TurnUndead (51, 0x800A5FA0): lethal to non-boss undead (Kind bit 0x10 clear); deals magic damage to boss undead (0x800A5FE8).
                value = ((target.Source?.Kind ?? 0) & 0x10) == 0 ? -t.Hp : t.Stats[FieldCharacter.Mgr].Current - sor * power / 10;
                break;
            case LifeDrainFormula:
            case 40:
            case 60:
                value = -t.Hp;
                break;
            default:
                // A formula that is not built yet is played as a plain attack, as the enemies' unbuilt formulas are.
                UnbuiltFormulas.Add(action.Formula);
                Attack(caster, target, random, events);
                return;
        }
        value = value * percent / 100;
        value = value * (100 + (random() >> 4) % 11) / 100;
        value -= (random() >> 4) % 2;
        if (!heals && value > 0) value = 0;
        value = EffectiveElements(target).Apply(value, action.Elements);
        if (heals)
        {
            if (spell.Number is 8 or 24 && !target.Alive) t.Status &= ~(int)BattleStatus.Down;
            int restored = (StatusOf(target) & BattleStatus.Disease) != 0 ? 0 : Math.Clamp(value, 0, t.MaxHp - t.Hp);
            t.Hp += restored;
            Afflict(target, action, random, events);
            events.Add(new BattleEvent(BattleEventKind.Spell, caster, target, restored, spell.Number));
            return;
        }
        if (value > 0)
        {
            int absorbed = Math.Clamp(value, 0, t.MaxHp - t.Hp);
            t.Hp += absorbed;
            events.Add(new BattleEvent(BattleEventKind.Spell, caster, target, -absorbed, spell.Number));
            return;
        }
        int damage = Math.Max(0, -value);
        int hpBefore = t.Hp;
        t.Hp = Math.Clamp(hpBefore - damage, 0, t.MaxHp);
        if (action.Formula == LifeDrainDrainFormula && damage > 0 && (StatusOf(caster) & BattleStatus.Disease) == 0)
            a.Hp = Math.Min(a.MaxHp, a.Hp + damage);
        if (action.Formula == CancellerFormula) { target.Charge = 0; target.Command = null; }
        StruckFp(target, damage, hpBefore);
        events.Add(new BattleEvent(BattleEventKind.Spell, caster, target, damage, spell.Number));
        if (!target.Alive) { Fall(target, events); return; }
        Afflict(target, action, random, events);
    }

    /// <summary>
    /// An ARM's shot (formula 44, 0x800A4EB4, read as the user's allowed last resort; see <see cref="BattleArms"/>): one
    /// bullet is spent (0x800AB4D8); the value is the target's DFP less the shooter's level × 15 and the ARM's power ×
    /// the action's power × 10 / 10, then the variance and the target's elements as for the other formulas; a negative
    /// value is damage. The ARM always hits outside the battle mode whose roll the formula also makes (not modelled).
    /// The struck fighter gains FP as from an attack (inferred).
    /// </summary>
    public void Shoot(Combatant shooter, BattleArm arm, Combatant target, Func<int> random, List<BattleEvent> events, int force = -1)
    {
        int shots = force == FullClipSkill ? Math.Max(1, arm.Bullets) : 1;
        arm.Bullets = force == FullClipSkill ? 0 : arm.Bullets - 1;
        GainFp(shooter, AttackFp);
        var action = _actions[arm.Action];
        // Lock On, Boost and Full Clip make the shot sure (battle unit +0x7D4 bit 0x800000, 0x800B3E04 and 0x800AA554);
        // Lock On and Boost scale its value by their action's power × 5 percent (0x80093118, applied at 0x800A9C90).
        bool sure = force is LockOnSkill or BoostSkill or FullClipSkill;
        if (KindBlocked(shooter, target, action, sure) || (!sure && (random() >> 4) % 100 >= arm.Accuracy))
        {
            events.Add(new BattleEvent(BattleEventKind.Missed, shooter, target));
            return;
        }
        int percent = force is LockOnSkill or BoostSkill ? _actions[_actions.SkillAction(force)].Power * 5 : 100;
        int power = SkilledPower(action.Power * 10, shooter, target, magic: false, random: random);
        var t = target.Record;
        int value = t.Stats[FieldCharacter.Dfp].Current - (shooter.Record.Level * 15 + arm.Power * power / 10);
        value = value * percent / 100;
        value = value * (100 + (random() >> 4) % 11) / 100;
        value -= (random() >> 4) % 2;
        if (value > 0) value = 0;
        value = EffectiveElements(target).Apply(value, action.Elements);
        int damage = Math.Max(0, -value) * shots;
        int hpBefore = t.Hp;
        t.Hp = Math.Clamp(hpBefore - damage, 0, t.MaxHp);
        StruckFp(target, damage, hpBefore);
        events.Add(new BattleEvent(BattleEventKind.Shot, shooter, target, damage, arm.Record));
        if (!target.Alive) { Fall(target, events); return; }
        Afflict(target, action, random, events);
    }

    /// <summary>The formulas the spells built here use: magic damage (Flame, Freeze), healing (Heal), fixed item damage (59, 0x800A579C), and Field (64).</summary>
    public const int MagicDamageFormula = 36, HealFormula = 39, FixedItemDamageFormula = 59, FieldFormula = 64;

    /// <summary>Formula 64 (0x800A5914, Field): base count [1,1,1,2,3] + rand % [0,1,2,1,0] by caster Luck,
    /// shuffling elements 0..7 with 32 swaps and setting up to that many unset bits of target +0x2B.</summary>
    private static int ApplyFieldElements(Combatant caster, Combatant target, Func<int> random)
    {
        int luck = Math.Clamp(caster.Record.Stats[FieldCharacter.Luck].Current, 0, 4);
        ReadOnlySpan<byte> baseCount = [1, 1, 1, 2, 3];
        ReadOnlySpan<byte> randRange = [0, 1, 2, 1, 0];
        int wanted = baseCount[luck];
        if (luck is not 0 and not 4 && randRange[luck] > 0) wanted += random() % randRange[luck];
        Span<byte> order = [0, 1, 2, 3, 4, 5, 6, 7];
        for (int i = 0; i < 32; i++)
        {
            int j = random() & 7;
            (order[0], order[j]) = (order[j], order[0]);
        }
        int already = System.Numerics.BitOperations.PopCount(target.FieldElements);
        wanted = Math.Min(wanted, 8 - already);
        int added = 0;
        for (int i = 0; i < 8 && added < wanted; i++)
        {
            byte bit = (byte)(1 << order[i]);
            if ((target.FieldElements & bit) != 0) continue;
            target.FieldElements |= bit;
            added++;
        }
        return added;
    }
    /// <summary>The formula that restores the target's missing HP (0x800A541C: the target's max HP less its HP, and
    /// nothing else), which Hi-Revive, bolt and the Critical Heal combination use; and the empty one (0x800A5D14: it
    /// returns at once), which does nothing at all, as Access's action does.</summary>
    public const int MissingHpFormula = 54, EmptyFormula = 66;

    /// <summary>
    /// The formulas that change the target's own stats and write no value (the executable's 0x800A3BE8 and the
    /// formulas after it): MageWeapon, HypeWeapon, the ATP drop, Shield, Armor Down, Protect, Irresist, Quick,
    /// Slowdown, Air Screen, Geyser and Might Body; and Lucky Word, which raises the luck by one (0x800A60A0).
    /// </summary>
    public const int MageWeaponFormula = 1, HypeWeaponFormula = 2, AtpDownFormula = 3, ShieldFormula = 5, ArmorDownFormula = 8,
        ProtectFormula = 11, IrresistFormula = 14, QuickFormula = 17, SlowdownFormula = 19, AirScreenFormula = 20, GeyserFormula = 26,
        MightBodyFormula = 77, LuckyWordFormula = 75;

    /// <summary>
    /// Party skill formulas: 34 (Kanon Bionics, 0x800A494C), 37 (Goldhammer, 0x800A4B54), 42 (Erg Phasor, 0x800A4D64),
    /// 55 (GellaCrazy, 0x800A5448), 57 (Arcana 13, 0x800A5668), 68 (Anti-Magic, 0x800A5D24), 73 (TurnUndead, 0x800A5FA0),
    /// 78 (Life Drain), 79 (Skil Drain, 0x800A6458), 97 (Revive, 0x800A7384), 101 (Banisher, 0x800A7768),
    /// 102 (Last Burst, 0x800A77C4), and 127 (Canceller, 0x800A81E4).
    /// </summary>
    public const int BionicFormula = 34, AbsoluteZeroFormula = 37, ErgPhasorFormula = 42, GellaCrazyFormula = 55,
        LifeDrainFormula = 57, AntiMagicFormula = 68, TurnUndeadFormula = 73, LifeDrainDrainFormula = 78,
        SkillDrainFormula = 79, ReviveFormula = 97, BanisherFormula = 101, LastBurstFormula = 102, CancellerFormula = 127;

    /// <summary>Red Magic spell numbers learned via Skil Drain (formula 79) during this battle.</summary>
    public readonly List<int> LearnedRedMagic = new();

    /// <summary>
    /// Changes the target's own stats as the executable's stat formulas do (0x800A3BE8 and the formulas after it) and
    /// returns the change's size, negative when a stat is lowered; null for a formula that changes no stat.
    /// </summary>
    /// <remarks>
    /// Read from the executable's code (the user's allowed last resort). The formula routines read the target's own
    /// record (0x1C of the battle unit the routine is given as its fifth argument) and change its stats' bonuses (the
    /// record's +0x1A + 8k): by half a stat's base, rounded up, for MageWeapon, Quick, Slowdown, Geyser and Air Screen;
    /// by a whole base for HypeWeapon; by a quarter for Shield, Armor Down, Protect, Irresist and the ATP drop; by a
    /// tenth of ATP's and DFP's middles for Might Body; and by one for the luck for Lucky Word.
    /// </remarks>
    /// <summary>Whether <paramref name="formula"/> is a stat-shift formula handled by <see cref="ShiftStats"/>.</summary>
    public static bool IsStatShiftFormula(int formula) => formula is MageWeaponFormula or HypeWeaponFormula or AtpDownFormula
        or ShieldFormula or 6 or ArmorDownFormula or 22 or 23 or 24 or 99 or ProtectFormula or IrresistFormula
        or QuickFormula or 25 or SlowdownFormula or GeyserFormula or AirScreenFormula or MightBodyFormula or LuckyWordFormula;

    /// <summary>Whether <paramref name="formula"/> produces an HP damage or heal value rather than a stat/status/utility effect.</summary>
    public static bool IsHpFormula(int formula) => formula is not (0 or EmptyFormula or FieldFormula or AntiMagicFormula or SkillDrainFormula)
        && !IsStatShiftFormula(formula);

    public static int? ShiftStats(int formula, Combatant target)
    {
        var record = target.Record;
        switch (formula)
        {
            case MageWeaponFormula:
                return Shift(target, FieldCharacter.Atp, Half(record.Stats[FieldCharacter.Atp].Base));
            case HypeWeaponFormula:
                return Shift(target, FieldCharacter.Atp, record.Stats[FieldCharacter.Atp].Base);
            case AtpDownFormula:
                return Shift(target, FieldCharacter.Atp, -Quarter(record.Stats[FieldCharacter.Atp].Base));
            case ShieldFormula:
                return Shift(target, FieldCharacter.Dfp, Quarter(record.Stats[FieldCharacter.Dfp].Base));
            case 6:
                // 0x800A3D70: DFP +Half(base).
                return Shift(target, FieldCharacter.Dfp, Half(record.Stats[FieldCharacter.Dfp].Base));
            case ArmorDownFormula:
                return Shift(target, FieldCharacter.Dfp, -Quarter(record.Stats[FieldCharacter.Dfp].Base));
            case 22:
                // 0x800A4310: clears stat 7 (evasion) by subtracting its current value from its bonus.
                return Shift(target, FieldCharacter.Stat7, -record.Stats[FieldCharacter.Stat7].Current);
            case 23:
                // 0x800A4340: DFP +Quarter(base) and MGR +Quarter(base).
                return Shift(target, FieldCharacter.Dfp, Quarter(record.Stats[FieldCharacter.Dfp].Base))
                     + Shift(target, FieldCharacter.Mgr, Quarter(record.Stats[FieldCharacter.Mgr].Base));
            case 24:
                // 0x800A4404: DFP -Quarter(base) and MGR -Quarter(base).
                return Shift(target, FieldCharacter.Dfp, -Quarter(record.Stats[FieldCharacter.Dfp].Base))
                     + Shift(target, FieldCharacter.Mgr, -Quarter(record.Stats[FieldCharacter.Mgr].Base));
            case 99:
                // 0x800A74D4 (Booster): raises ATP, DFP, MGR, RES by Quarter(middle).
                return Shift(target, FieldCharacter.Atp, Quarter(record.Stats[FieldCharacter.Atp].Middle))
                     + Shift(target, FieldCharacter.Dfp, Quarter(record.Stats[FieldCharacter.Dfp].Middle))
                     + Shift(target, FieldCharacter.Mgr, Quarter(record.Stats[FieldCharacter.Mgr].Middle))
                     + Shift(target, FieldCharacter.Res, Quarter(record.Stats[FieldCharacter.Res].Middle));
            case ProtectFormula:
                return Shift(target, FieldCharacter.Mgr, Quarter(record.Stats[FieldCharacter.Mgr].Base));
            case IrresistFormula:
                return Shift(target, FieldCharacter.Mgr, -Quarter(record.Stats[FieldCharacter.Mgr].Base));
            case QuickFormula:
            case 25: // Air Guard (0x800A44C8): RES +Half(base) and Stat7 +Half(base).
                return Shift(target, FieldCharacter.Res, Half(record.Stats[FieldCharacter.Res].Base))
                     + Shift(target, FieldCharacter.Stat7, Half(record.Stats[FieldCharacter.Stat7].Base));
            case SlowdownFormula:
            case GeyserFormula:
                return Shift(target, FieldCharacter.Res, -Half(record.Stats[FieldCharacter.Res].Base))
                     + Shift(target, FieldCharacter.Stat7, -Half(record.Stats[FieldCharacter.Stat7].Base));
            case AirScreenFormula:
                // The stat 7's half, but never less than one.
                return Shift(target, FieldCharacter.Stat7, Math.Max(1, Half(record.Stats[FieldCharacter.Stat7].Base)));
            case MightBodyFormula:
                // 0x800A61E4: raises ATP, DFP, SOR and MGR by Middle / 10.
                return Shift(target, FieldCharacter.Atp, record.Stats[FieldCharacter.Atp].Middle / 10)
                     + Shift(target, FieldCharacter.Dfp, record.Stats[FieldCharacter.Dfp].Middle / 10)
                     + Shift(target, FieldCharacter.Sor, record.Stats[FieldCharacter.Sor].Middle / 10)
                     + Shift(target, FieldCharacter.Mgr, record.Stats[FieldCharacter.Mgr].Middle / 10);
            case LuckyWordFormula:
                return Shift(target, FieldCharacter.Luck, 1);
            default:
                return null;
        }
    }

    /// <summary>Half a stat's base, rounded up (the executable's 0x800A3BE8: the base plus one, in two).</summary>
    private static int Half(int baseValue) => (baseValue + 1) / 2;

    /// <summary>A quarter of a stat's base (the executable's 0x800A3D04: the base times 27 in ten, plus nine, in ten).</summary>
    private static int Quarter(int baseValue) => (baseValue * 27 / 10 + 9) / 10;

    /// <summary>A stat's bonus moved for the battle (undone at its end).</summary>
    private static int Shift(Combatant fighter, int stat, int step)
    {
        var record = fighter.Record;
        record.Stats[stat].Bonus += step;
        fighter.StatShifts[stat] += step;
        record.Refresh();
        return step;
    }

    /// <summary>
    /// The FP a struck fighter gains (0x800AB534 mode 1): damage × 40 / its max HP + 4, doubled while defending, in
    /// tenths; FP Up (personal skill 10, 0x800AA020–0x800AA0AC) adds 250 × its level directly via <see cref="SetFp"/>
    /// when a hit crosses the near-death threshold (hpBefore &gt; MaxHp / 10 and hpAfter &lt;= MaxHp / 10).
    /// </summary>
    private static void StruckFp(Combatant target, int damage, int hpBefore)
    {
        var t = target.Record;
        int gain = t.MaxHp > 0 ? damage * 40 / t.MaxHp + 4 : 4;
        int tenths = (target.Defending ? gain * 2 : gain) * 10;
        GainFp(target, tenths);
        if (target.Side == BattleSide.Party && target.Alive && hpBefore > t.MaxHp / 10 && t.Hp <= t.MaxHp / 10)
        {
            int bonus = 250 * t.SkillLevel(FpUpSkill);
            if (bonus > 0) SetFp(target, t.Fp + bonus);
        }
    }

    /// <summary>The target's elemental affinities combined with any <see cref="Combatant.FieldElements"/> set by Field
    /// (formula 64) and its live equipped Gear element (+0x1C, WILDARM2.EXE 0x800A2EA8–0x800A2EDC).</summary>
    private BattleElements EffectiveElements(Combatant target)
    {
        int halved = target.Elements.Halved | target.FieldElements;
        if (target.Side == BattleSide.Party) halved |= _items.ElementHalf(target.Record.Words[GearPlace]);
        return halved == target.Elements.Halved ? target.Elements
            : new BattleElements(halved, target.Elements.Nullified, target.Elements.Absorbed, target.Elements.Weak);
    }

    /// <summary>A party member at most a tenth of its max HP (0x800A16A0): the near-death skills' condition.</summary>
    public static bool NearDeath(Combatant fighter) => fighter.Side == BattleSide.Party && fighter.Alive && fighter.Record.Hp <= fighter.Record.MaxHp / 10;

    /// <summary>The personal skills battle reads (<see cref="Wol.Games.Wild2.Field.PersonalSkills"/>).</summary>
    public const int CutFpSkill = 0, UpHpSkill = 1, RestoreHp2Skill = 7, ConvertHpSkill = 8, ResUpSkill = 9, FpUpSkill = 10, AutoGuardSkill = 11,
        UpPhysicalAttack = 13, UpMagicAttack = 14, UpPhysicalDefend = 15, UpMagicDefend = 16;

    /// <summary>The power steps of the attack and defend skills by level (0x800EC760: 0, 5, 10, 15).</summary>
    private static readonly int[] PowerSteps = [0, 5, 10, 15];

    /// <summary>
    /// Retail Reflect check (WILDARM2.EXE 0x800AB148–0x800AB1E8): if the skill's flags hold bit 0x20 and
    /// <paramref name="target"/> has Reflect active or wears Reflex (item 0x5F), bounces the skill onto
    /// <paramref name="caster"/>. Reflex never consumes Reflect (0x800AB1B4).
    /// </summary>
    private static Combatant ReflectTarget(Combatant caster, Combatant target, int skillFlags)
    {
        if (target == caster || (skillFlags & ReflectableFlag) == 0) return target;
        bool permanent = target.Record.Words[GearPlace] == ReflectItem;
        if (!target.Reflecting && !permanent) return target;
        if (!permanent) target.Reflecting = false;
        return caster;
    }

    /// <summary>
    /// An action's power × 10 with the attack and defend skills (0x800AAF48) and gear item 0x57 (0x800AB0D8): a party
    /// attacker adds its Up P Attack (skill flags &amp; 3 = 0) or Up M Attack (1) step, a party target takes off its
    /// Up P Defend or Up M Defend step (0x800AB090: action +0x09 &lt; 2 or == 8, excluding heals), and an attacker wearing
    /// item 0x57 has a 25% chance ((rand &amp; 3) == 0) to double power.
    /// </summary>
    private static int SkilledPower(int power, Combatant attacker, Combatant target, bool magic, bool damaging = true, Func<int>? random = null)
    {
        if (attacker.Side == BattleSide.Party) power += PowerSteps[attacker.Record.SkillLevel(magic ? UpMagicAttack : UpPhysicalAttack)];
        if (damaging && target.Side == BattleSide.Party) power -= PowerSteps[target.Record.SkillLevel(magic ? UpMagicDefend : UpPhysicalDefend)];
        if (random != null && attacker.Record.Words[GearPlace] == PowerBoostItem && (random() & 3) == 0) power *= 2;
        return power;
    }

    /// <summary>FP gained (in tenths): Force Unit (0x55, 0x800AB5D8) doubles FP gained before Downhearted caps positive
    /// gains to a single FP (0x800AB5EC).</summary>
    private static void GainFp(Combatant fighter, int tenths)
    {
        if (tenths > 0 && fighter.Record.Words[GearPlace] == FpItem) tenths *= 2;
        SetFp(fighter, fighter.Record.Fp + ((StatusOf(fighter) & BattleStatus.Downhearted) != 0 && tenths > 0 ? 10 : tenths));
    }

    /// <summary>
    /// A member's FP set (0x800A31BC), in tenths, kept to 0..1000. The force level is FP / 250 (0–4): each level gained
    /// restores max HP / 10 × Restore HP's level (personal skill 2) and counts toward Up Param. (skill 3, spent as the next
    /// round begins: <see cref="ForceParameters"/>); reaching the full 100 FP lifts every status but a fall (0x7FE).
    /// </summary>
    private static void SetFp(Combatant fighter, int tenths)
    {
        var record = fighter.Record;
        int before = record.Fp;
        record.Fp = Math.Clamp(tenths, 0, FieldCharacter.MaxFp);
        if (fighter.Side != BattleSide.Party || record.Fp <= before) return;
        if (record.Fp == FieldCharacter.MaxFp && before < FieldCharacter.MaxFp) record.Status &= ~0x7FE;
        int levels = record.Fp / ForceStep - before / ForceStep;
        if (levels <= 0) return;
        record.Hp += Math.Min(record.MaxHp / 10 * levels * record.SkillLevel(RestoreHpSkill), record.MaxHp - record.Hp);
        if (record.SkillLevel(UpParameterSkill) > 0) fighter.ForceGained += levels;
    }

    /// <summary>The FP of a force level (0x800A329C: FP / 250).</summary>
    public const int ForceStep = 250, RestoreHpSkill = 2, UpParameterSkill = 3;

    /// <summary>Up Param. (personal skill 3, 0x800B44CC): as a round begins, each member's force levels gained raise its
    /// ATP, DFP, SOR, MGR and RES by the current value × the levels × the skill's level / 33, for the battle.</summary>
    private void ForceParameters()
    {
        foreach (var member in _party)
        {
            int n = member.ForceGained, level = member.Record.SkillLevel(UpParameterSkill);
            member.ForceGained = 0;
            if (n == 0 || level == 0 || !member.Alive) continue;
            foreach (int k in (ReadOnlySpan<int>)[FieldCharacter.Atp, FieldCharacter.Dfp, FieldCharacter.Sor, FieldCharacter.Mgr, FieldCharacter.Res])
                Shift(member, k, member.Record.Stats[k].Current * n * level / 33);
        }
    }

    /// <summary>Victory when no enemy stands (fallen, fled or petrified), defeat when no member does.</summary>
    private void Settle()
    {
        static bool Out(Combatant fighter) => !fighter.Alive || (StatusOf(fighter) & BattleStatus.Petrified) != 0;
        if (_enemies.All(Out)) Outcome = BattleOutcome.Victory;
        else if (_party.All(Out)) Outcome = BattleOutcome.Defeat;
    }

    /// <summary>The flee odds in percent (see the remarks).</summary>
    public int EscapePercent()
    {
        int party = (int)_party.Average(member => member.Record.Level);
        int enemies = (int)_enemies.Average(enemy => enemy.Record.Level);
        int difference = party - enemies;
        int odds = difference >= 6 ? 100 : difference < -4 ? 40 : 70;
        int luck = Math.Clamp(_party.Max(member => member.Record.Stats[FieldCharacter.Luck].Current), 0, _escapeLuck.Length - 1);
        return odds * _escapeLuck[luck] / 100;
    }

    /// <summary>Whether Goldhammer (formula 37) was cast in this battle (doubles Gella reward).</summary>
    public bool GoldhammerUsed { get; private set; }
    /// <summary>Whether Lucky Shot (formula 38, 0x800A4BC8) set battle flag 0x08 (guarantees next drop roll at 100%, 0x800A3500).</summary>
    public bool LuckyShotUsed { get; private set; }
    /// <summary>The party's carried Gella during battle (used and spent by GellaCrazy, formula 55, 0x800A5448/0x800AAB28).</summary>
    public int PartyGella { get; set; }
    private int _gellaCrazyThrown;

    /// <summary>The beaten enemies' EXP and Gella (doubled when Lucky Card or Goldhammer was used).</summary>
    public BattleRewards Rewards => new(
        _enemies.Where(Beaten).Sum(enemy => enemy.Exp) * (LuckyCardUsed ? 2 : 1),
        _enemies.Where(Beaten).Sum(enemy => enemy.Gella) * (LuckyCardUsed || GoldhammerUsed ? 2 : 1));

    /// <summary>Rolls item drops for each beaten enemy using its unit record's drop table (+0x40..+0x48).</summary>
    public IReadOnlyList<int> RollDrops(Func<int> random)
    {
        var dropped = new List<int>();
        foreach (var enemy in _enemies.Where(Beaten))
        {
            if (enemy.Source is not { Drops.Count: > 0 } source) continue;
            bool guaranteed = LuckyShotUsed;
            if (guaranteed) LuckyShotUsed = false;
            foreach (var (item, rate) in source.Drops)
                if (guaranteed || random() % 100 < rate) { dropped.Add(item); break; }
        }
        return dropped;
    }

    /// <summary>The Album cards a won battle gives (0x800A8F38 through 0x8009E0A4): each beaten enemy's unit − 12 (units
    /// 0–11 are the party's), its parts' too, at most 16; a fled enemy gives none.</summary>
    public IReadOnlyList<int> Cards => _enemies.Where(enemy => (!enemy.Alive || (StatusOf(enemy) & BattleStatus.Petrified) != 0) && !enemy.Fled && enemy.Unit >= FirstCardUnit)
        .Select(enemy => enemy.Unit - FirstCardUnit).Distinct().Take(16).ToList();
    public const int FirstCardUnit = 12;

    private static bool Beaten(Combatant enemy) => (!enemy.Alive || (StatusOf(enemy) & BattleStatus.Petrified) != 0) && !enemy.Fled && !enemy.Swept;

    /// <summary>
    /// Gives the living members the <see cref="Rewards"/>' EXP and the levels it reaches: each level's entry
    /// (<see cref="CharacterGrowth.Step"/>) is gained in turn (<see cref="FieldCharacter.LevelUp"/>) and the equipment put
    /// on again. Returns the levels gained.
    /// </summary>
    public IReadOnlyList<LevelGain> Win(CharacterGrowth growth, ItemStats items, Func<int> random)
    {
        if (Outcome != BattleOutcome.Victory) throw new InvalidOperationException("The battle is not won.");
        var gains = new List<LevelGain>();
        int exp = Rewards.Exp;
        // Convert HP (personal skill 8, 0x800A284C with 0x800740D8): a living member gains FP / 10 × 10 × its level HP,
        // up to its max.
        foreach (var member in _party.Where(member => member.Alive))
            member.Record.Hp += Math.Min(member.Record.Fp / 10 * 10 * member.Record.SkillLevel(ConvertHpSkill), member.Record.MaxHp - member.Record.Hp);
        foreach (var member in _party.Where(member => member.Alive && (StatusOf(member) & BattleStatus.Forgetful) == 0))
        {
            var record = member.Record;
            record.Exp += exp;
            bool levelled = false;
            while (record.Level + 1 < CharacterGrowth.Levels && record.Exp >= growth.Step(member.Character, record.Level + 1).Exp)
            {
                record.Level++;
                record.LevelUp(growth, member.Character, record.Level, random, Skills?.Value(UpHpSkill) ?? 0);
                // Restore HP2 (personal skill 7, 0x800740D8): a level gained restores max HP / 2 × its level, up to the max.
                record.Hp += Math.Min(record.MaxHp / 2 * record.SkillLevel(RestoreHp2Skill), record.MaxHp - record.Hp);
                gains.Add(new LevelGain(member, record.Level + 1));
                levelled = true;
            }
            if (levelled) record.Derive(items);
        }
        // The victory's end (0x800A2900): a fallen member gets up with 1 HP, and the statuses that last only the battle
        // lift (confusion, sleep, the nightmare, paralysis, petrification and the battle bits 0x1000–0x2000000); the
        // poisons, disease, forgetfulness, ability block and downheartedness stay.
        foreach (var member in _party)
        {
            if (member.Record.Hp == 0) { member.Record.Hp = 1; member.Record.Status &= ~(int)BattleStatus.Down; }
            member.Record.Status &= ~BattleOnlyStatuses;
        }
        return gains;
    }

    private const int BattleOnlyStatuses = 0x3FFFF80;
}
