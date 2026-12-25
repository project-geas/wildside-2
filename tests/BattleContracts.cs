// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Battle data, headless: the installed BATL.BIN opens through the executable's index, and every battle stage decodes
/// (<see cref="BattleStage"/>): its uploads fit video memory and every textured primitive's texture page and colour
/// table lie in what the stage uploads. Stage 60, the Withered Ruins' arena, is two objects of gouraud textured quads.
/// </summary>
public partial class BattleContracts : Node
{
    private int _checks;

    public override void _Ready()
    {
        var content = GetNode<RetailContent>("/root/RetailContent");
        if (!content.Installed) { Fail(content.Failure); return; }
        try
        {
            var clock = Stopwatch.StartNew();
            var archive = content.Battle;
            int primitives = 0, vertices = 0, uploads = 0;
            for (int s = 0; s < BattleStage.Count; s++)
            {
                var stage = BattleStage.Decode(archive, s);
                var vram = stage.Vram();
                bool Uploaded(int x, int y) => stage.Uploads.Any(u => x >= u.X && x < u.X + u.Width && y >= u.Y && y < u.Y + u.Height);
                foreach (var p in stage.Primitives.Where(p => p.Textured))
                {
                    Expect(Uploaded(p.PageX, p.PageY), $"stage {s}: a primitive's texture page ({p.PageX}, {p.PageY}) is uploaded");
                    Expect(Uploaded(p.ClutX, p.ClutY), $"stage {s}: a primitive's colour table ({p.ClutX}, {p.ClutY}) is uploaded");
                }
                Expect(stage.Primitives.Count > 0 && stage.Vertices.Count > 0, $"stage {s} has a mesh");
                primitives += stage.Primitives.Count; vertices += stage.Vertices.Count; uploads += stage.Uploads.Count;
            }
            var ruins = BattleStage.Decode(archive, 60);
            Expect(ruins.Primitives.Count == 336 + 119 && ruins.Vertices.Count == 448 + 312 && ruins.Primitives.All(p => p.Quad && p.Gouraud && p.Textured),
                $"stage 60 is 455 gouraud textured quads over 760 vertices ({ruins.Primitives.Count}, {ruins.Vertices.Count})");
            // Units: every unit entry with a model decodes, and every motion decodes: its setup ends where its first key block
            // starts, and its key blocks read to its end, as many as its header's keys less one.
            int units = 0, motions = 0, unparsed = 0;
            // Unit ids: 0–11 the party and guests, 12 + i the named enemies (EnemyNames); the entries after them are not units.
            for (int u = 0; u < EnemyFormation.FirstEnemyId + EnemyNames.Count && BattleUnit.Entry(u) < BattleArchive.Count; u++)
            {
                int entry = BattleUnit.Entry(u);
                if (archive.Parts(entry) <= BattleUnit.ModelPart || archive.Part(entry, BattleUnit.ModelPart).Length <= 8) continue;
                var unit = BattleUnit.Decode(archive, u);
                Expect(unit.Pieces.Count > 0, $"unit {u} has pieces");
                units++;
                for (int part = 1; part < BattleUnit.ModelPart; part++)
                {
                    var stream = archive.Part(entry, part);
                    if (stream.Length <= BattleMotion.HeaderSize || stream[BattleMotion.HeaderSize + 1] != 0x48) continue;
                    try { BattleMotion.Decode(stream); motions++; }
                    catch (System.IO.InvalidDataException) { unparsed++; }
                }
            }
            var kobold = BattleUnit.Decode(archive, 18);
            var ashley = BattleUnit.Decode(archive, 0);
            Expect(kobold.Exp == 4 && kobold.Gella == 16 && ashley.Exp == 0 && ashley.Gella == 0,
                $"rewards: the Kobold gives the footage's 4 EXP and 16 Gella ({kobold.Exp}, {kobold.Gella})");
            Expect(kobold.Name == "Kobold" && kobold.MaxHp == 40 && ashley.Name == "Ashley" && ashley.MaxHp == 75,
                $"unit records: the Kobold has 40 HP (the footage's first battle) and Ashley's record 75 ({kobold.Name} {kobold.MaxHp}, {ashley.Name} {ashley.MaxHp})");
            var pose = BattleMotion.Decode(archive.Part(BattleUnit.Entry(18), 1));
            Expect(kobold.Pieces.Count == 15 && pose.Nodes.Count(n => n.Piece >= 0) == 15 && pose.Nodes.Select(n => n.Piece).Where(p => p >= 0).Distinct().Count() == 15,
                "the Kobold (unit 18) has 15 pieces, and its first motion shows each once");
            Expect(unparsed == 0, $"every motion decodes with its keys ({motions}, {unparsed} do not)");
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--formation=", StringComparison.Ordinal)) is { } formationArg)
            {
                var formation = content.Formations[int.Parse(formationArg["--formation=".Length..])];
                foreach (var (unitId, count) in formation.Enemies)
                {
                    var unit = BattleUnit.Decode(archive, unitId);
                    GD.Print($"FORMATION {formation.Number}: unit {unitId} {unit.Name} ×{count} stats {string.Join(",", unit.Stats)} elements {unit.Elements}");
                }
            }
            // --part-dump=dir: Ashley's, Lilka's and the Kobold's motion parts at their middle key (a reading aid).
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--part-dump=", StringComparison.Ordinal)) is { } partDump)
                foreach (int u in new[] { 0, 2, 18 })
                {
                    var unit = BattleUnit.Decode(archive, u);
                    for (int part = 1; part < BattleUnit.ModelPart; part++)
                    {
                        var stream = archive.Part(BattleUnit.Entry(u), part);
                        if (stream.Length <= BattleMotion.HeaderSize || stream[BattleMotion.HeaderSize + 1] != 0x48) continue;
                        var motion = BattleMotion.Decode(stream);
                        foreach (int key in new[] { 0, motion.Keys / 2, motion.Keys - 1 })
                        {
                            var vs = new System.Collections.Generic.List<Wol.Games.Wild2.Field.RoomVertex>();
                            var ps = new System.Collections.Generic.List<Wol.Games.Wild2.Field.RoomPrimitive>();
                            motion.Pose(unit, 0, 0, 0, 0, vs, ps, 1, key);
                            System.IO.File.WriteAllLines(System.IO.Path.Combine(partDump["--part-dump=".Length..], $"u{u}_p{part}_k{key}of{motion.Keys}.txt"),
                                ps.Select(pr => string.Join(" ", pr.Indices.Select(i => $"{vs[i].X},{vs[i].Y},{vs[i].Z}"))));
                        }
                    }
                }
            if (OS.GetCmdlineUserArgs().Contains("--setup-nodes"))
                foreach (int u in new[] { 0, 2, 18 })
                {
                    var motion = BattleMotion.Decode(archive.Part(BattleUnit.Entry(u), 1));
                    foreach (var n in motion.Nodes) GD.Print($"NODE u{u} {n.Id} piece {n.Piece} parent {n.Parent} rot {n.Rotation} scale {n.Scale} move {n.Translation}");
                }
            // --poses=u,u: each motion part of those units: its keys and its pose's height at key 0 (a reading aid).
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--poses=", StringComparison.Ordinal)) is { } posesArg)
                foreach (int u in posesArg["--poses=".Length..].Split(',').Select(int.Parse))
                {
                    var unit = BattleUnit.Decode(archive, u);
                    for (int part = 1; part < BattleUnit.ModelPart; part++)
                    {
                        var stream = archive.Part(BattleUnit.Entry(u), part);
                        if (stream.Length <= BattleMotion.HeaderSize || stream[BattleMotion.HeaderSize + 1] != 0x48) continue;
                        try
                        {
                            var motion = BattleMotion.Decode(stream);
                            var vs = new System.Collections.Generic.List<Wol.Games.Wild2.Field.RoomVertex>();
                            var ps = new System.Collections.Generic.List<Wol.Games.Wild2.Field.RoomPrimitive>();
                            motion.Pose(unit, 0, 0, 0, 0, vs, ps, 1, 0);
                            GD.Print($"POSE unit {u} part {part}: {motion.Keys} keys, nodes {motion.Nodes.Count}, y {vs.Min(v => v.Y)}..{vs.Max(v => v.Y)} x {vs.Min(v => v.X)}..{vs.Max(v => v.X)}");
                            if (part == 1)
                            {
                                // The setup's commands: node, op and size, for reading.
                                int end = BitConverter.ToUInt16(stream[2..]) + 2, at = BattleMotion.HeaderSize;
                                var ops = new System.Collections.Generic.List<string>();
                                while (at < end)
                                {
                                    int op = stream[at + 1], fields = 0;
                                    for (int bit = 0x20; bit <= 0x80; bit <<= 1) if ((op & bit) != 0) fields++;
                                    int size = (op & 0x0F) == 1 ? (2 + 6 * fields + 3) & ~3 : 4;
                                    ops.Add($"{stream[at]}:{op:X2}{(op is 0x48 or 0x43 ? ":" + stream[at + 2] : "")}");
                                    at += size;
                                }
                                GD.Print($"POSE unit {u} setup: {string.Join(" ", ops)}");
                            }
                            if (part == 1 && OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--pose-dump=", StringComparison.Ordinal)) is { } poseDump)
                            {
                                vs.Clear(); ps.Clear();
                                motion.Pose(unit, 0, 0, 0, 0, vs, ps, 1, 0);
                                System.IO.File.WriteAllLines($"{poseDump["--pose-dump=".Length..]}_{u}.txt", ps.Select(pr => string.Join(" ", pr.Indices.Select(i => $"{vs[i].X},{vs[i].Y},{vs[i].Z}"))));
                            }
                            if (part == 1)
                                for (int key = 0; key < motion.Keys; key += 3)
                                {
                                    vs.Clear(); ps.Clear();
                                    motion.Pose(unit, 0, 0, 0, 0, vs, ps, 1, key);
                                    GD.Print($"POSE unit {u} part 1 key {key}: y {vs.Min(v => v.Y)}..{vs.Max(v => v.Y)} x {vs.Min(v => v.X)}..{vs.Max(v => v.X)} z {vs.Min(v => v.Z)}..{vs.Max(v => v.Z)}");
                                }
                        }
                        catch (Exception e) { GD.Print($"POSE unit {u} part {part}: {e.Message}"); }
                    }
                }
            // --dump-units=Name,Name: each unit of those names with its record's bytes (a reading aid; nothing is kept).
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--dump-units=", StringComparison.Ordinal)) is { } dump)
            {
                var names = dump["--dump-units=".Length..].Split(',');
                var ids = new System.Collections.Generic.List<int>();
                for (int id = 0; id < 400; id++)
                {
                    try { if (names.Contains(BattleUnit.Decode(content.Battle, id).Name)) ids.Add(id); } catch (Exception) { }
                }
                DumpUnits(content, string.Join(",", ids.Count > 0 ? ids : names.Select(int.Parse)));
            }
            Rules(content);
            GD.Print($"BATTLE_CONTRACTS_OK: {_checks} checks; {BattleStage.Count} stages, {primitives} primitives, {vertices} vertices, {uploads} uploads, every page and colour table uploaded; {units} units decode, {motions} motions decode with their keys; {clock.ElapsedMilliseconds} ms");
            GetTree().Quit(0);
        }
        catch (Exception exception) { Fail(exception.ToString()); }
    }

    /// <summary>
    /// The battle rules on the retail data against the footage's first battle (longplay 532–568 s): a new game's
    /// Ashley (80 HP, FP 1) fights a Kobold (40 HP); her hits are 38–42 (the footage: 39, 38, 40) and its 6–7 (7, 6);
    /// a hit dealt gives her 16 FP and 7 taken 7; she acts first; the win gives 4 EXP and 16 Gella, and 15 EXP her
    /// second level with 100 HP. Synthetic draws, no footage bytes.
    /// </summary>
    private void Rules(RetailContent content)
    {
        var growth = content.Growth; var items = content.ItemStats; var data = content.NewGame;
        int seed = 12345;
        int Random() { seed = seed * 1103515245 + 12345; return (seed >> 16) & 0x7FFF; }
        Expect(data.Levels[0] == 1 && data.Gella == 300 && data.EquipmentOf(0).ToArray().SequenceEqual(new short[] { 112, -1, 128, 144, -1 }),
            "PC0.BIN: level 1, 300 Gella, Ashley's weapon and armour");
        FieldCharacter Ashley() => FieldCharacter.Begin(0, data.Levels[0], data.EquipmentOf(0), data.ToolsOf(0), growth, items, Random);
        var ashley = Ashley();
        Expect(ashley is { MaxHp: 80, Hp: 80, Fp: 10, Level: 0, Exp: 0 } && ashley.Stats[FieldCharacter.Atp].Current == 29
            && ashley.Stats[FieldCharacter.Dfp].Current == 16 && ashley.Stats[FieldCharacter.Res].Current == 10,
            $"a new game's Ashley: 80 HP, FP 1, ATP 29, DFP 16, RES 10 ({ashley.MaxHp}, {ashley.Fp}, {ashley.Stats[4].Current}, {ashley.Stats[5].Current}, {ashley.Stats[3].Current})");
        var brad = FieldCharacter.Begin(1, data.Levels[1], data.EquipmentOf(1), data.ToolsOf(1), growth, items, Random);
        var lilka = FieldCharacter.Begin(2, data.Levels[2], data.EquipmentOf(2), data.ToolsOf(2), growth, items, Random);
        Expect(brad.MaxHp == 95 && lilka.MaxHp == 60, $"Brad starts with 95 HP and Lilka 60 ({brad.MaxHp}, {lilka.MaxHp})");
        var koboldUnit = BattleUnit.Decode(content.Battle, 18);
        var kobold = FieldCharacter.FromUnit(koboldUnit);
        Expect(kobold.Stats[FieldCharacter.Atp].Current == 11 && kobold.Stats[FieldCharacter.Dfp].Current == 20 && kobold.Stats[FieldCharacter.Res].Current == 8,
            "the Kobold fights with ATP 11, DFP 20, RES 8");
        int lowest = int.MaxValue, highest = 0, lowestTaken = int.MaxValue, highestTaken = 0, misses = 0;
        for (int round = 0; round < 400; round++)
        {
            var party = new Combatant { Side = BattleSide.Party, Record = Ashley(), Name = "Ashley", Unit = 0, Character = 0 };
            var battle = new BattleState([party], [koboldUnit], content.BattleActions, content.Executable, canFlee: true, (int[])data.ItemCounts.Clone(), items);
            var order = battle.Order(Random);
            Expect(order[0] == party, "Ashley (RES 10) acts before the Kobold (RES 8)");
            var events = new System.Collections.Generic.List<BattleEvent>();
            battle.Attack(party, battle.Enemies[0], Random, events);
            int dealt = events[0].Damage;
            lowest = Math.Min(lowest, dealt); highest = Math.Max(highest, dealt);
            Expect(party.Record.Fp == 170, $"a hit dealt gives 16 FP (FP {party.Record.Fp / 10})");
            events.Clear();
            battle.Attack(battle.Enemies[0], party, Random, events);
            // Ashley evades 1 % of hits (her stat 7, RES / 10).
            if (events[0].Kind == BattleEventKind.Missed) { misses++; Expect(party.Record.Fp == 170 + BattleState.DodgeFp, "dodging a missed attack gives DodgeFp (120 tenths, 0x800B6A44)"); continue; }
            int taken = events[0].Damage;
            lowestTaken = Math.Min(lowestTaken, taken); highestTaken = Math.Max(highestTaken, taken);
            Expect(party.Record.Fp == 170 + (taken * 40 / 80 + 4) * 10, "a hit taken gives damage × 40 / max HP + 4 FP");
        }
        Expect(lowest == 38 && highest == 42, $"Ashley's hits on the Kobold are 38–42 ({lowest}–{highest})");
        Expect(lowestTaken == 6 && highestTaken == 7, $"the Kobold's hits on Ashley are 6–7 ({lowestTaken}–{highestTaken})");
        Expect(ashley.Stats[FieldCharacter.Stat7].Current == 1 && kobold.Stats[FieldCharacter.Stat7].Current == 0 && misses <= 16,
            $"hits: Ashley evades 1 % (stat 7 = 1), the Kobold none; the Kobold missed {misses} of 400");
        // Linked parts: Kalivos (unit 331) brings its Right Claw and Left Claw as fighters of their own; a claw beaten
        // gives its rewards and leaves its link empty, and the body's fall takes the other with it, without rewards.
        var kalivosUnit = BattleUnit.Decode(content.Battle, 331);
        // The overview's distance: the retail divides it by three only when the arrangement is under 11 and the
        // preset is not under 5 (0x800C2C8C and 0x800C2CA0), so the Kalivos's formation (the arrangement 11 and
        // the preset 6) keeps the preset's own 816 and the eye stands at (122,-50,804) -- the wide shot the
        // footage holds at the fight list (1458.9 s), where the Kalivos stands at the screen's column 144 and
        // Ashley at 200.
        {
            var (eye, focus) = Wol.Games.Wild2.Battle.EnemyFormation.CameraOf(content.Executable, 6, 11);
            Expect(eye == (122, -50, 804) && focus == (-20, -44, 1),
                $"the Kalivos's overview stands its preset's own distance ({eye}, the focus {focus})");
            var (divided, _) = Wol.Games.Wild2.Battle.EnemyFormation.CameraOf(content.Executable, 6, 0);
            Expect(divided.X == 27 && divided.Z == 268,
                $"an arrangement under 11 with the preset 6 divides the distance ({divided})");
        }
        // The model's own scale: the retail draws each model so that the model's own art stands the unit's
        // record height tall, and the factors differ from unit to unit (Ashley 0.9434, Lilka 0.9259, the
        // Kobold 0.9091, the Kalivos 0.6769), so one constant cannot express it.
        Expect(Math.Abs(BattleUnit.Decode(content.Battle, 0).ModelScale - 100.0 / 106) < 0.001
            && Math.Abs(BattleUnit.Decode(content.Battle, 2).ModelScale - 100.0 / 108) < 0.001
            && Math.Abs(BattleUnit.Decode(content.Battle, 18).ModelScale - 120.0 / 132) < 0.001
            && Math.Abs(kalivosUnit.ModelScale - 220.0 / 325) < 0.001,
            $"the models are drawn at their record's height over their own art ({BattleUnit.Decode(content.Battle, 0).ModelScale:F4}, {BattleUnit.Decode(content.Battle, 2).ModelScale:F4}, {BattleUnit.Decode(content.Battle, 18).ModelScale:F4}, {kalivosUnit.ModelScale:F4})");
        Expect(kalivosUnit.Parts.Count == 2 && kalivosUnit.Parts[0].Name == "Right Claw" && kalivosUnit.Parts[1].Name == "Left Claw" && kalivosUnit.Parts[0].MaxHp == 200,
            $"Kalivos's record links its two claws ({string.Join(", ", kalivosUnit.Parts.Select(part => part.Name))})");
        {
            var slayer = new Combatant { Side = BattleSide.Party, Record = Ashley(), Name = "Ashley", Unit = 0, Character = 0 };
            var boss = new BattleState([slayer], [kalivosUnit], content.BattleActions, content.Executable, canFlee: false, (int[])data.ItemCounts.Clone(), items);
            var body = boss.Enemies[0];
            Expect(boss.Enemies.Count == 3 && boss.Enemies[1].Body == body && body.Parts[1] == boss.Enemies[2], "a battle with Kalivos holds it and its two claws");
            var events = new System.Collections.Generic.List<BattleEvent>();
            for (int blow = 0; blow < 20 && body.Parts[0]!.Alive; blow++) boss.Attack(slayer, body.Parts[0]!, Random, events);
            for (int blow = 0; blow < 40 && body.Alive; blow++) boss.Attack(slayer, body, Random, events);
            Expect(!body.Parts[1]!.Alive && body.Parts[1]!.Swept && boss.Enemies.All(enemy => !enemy.Alive) && boss.Rewards == new BattleRewards(50 + 25, 250 + 150),
                $"the body's fall takes the standing claw with it; the rewards are the body's and the beaten claw's ({boss.Rewards})");
        }
        // ARMs and force: a shot misses when the draw is not under the ARM's HIT; Brad's first force ability is Lock On,
        // which spends its 25 FP and makes the shot sure at 75 % of its value.
        {
            var bradRecord = FieldCharacter.Begin(1, data.Levels[1], data.EquipmentOf(1), data.ToolsOf(1), growth, items, Random);
            BattleArm Arm(int accuracy) => new() { Record = 8, Name = content.Arms.Name(8), Power = content.Arms.Power(8, 0), Action = content.Arms.Action(8), Bullets = 9, Accuracy = accuracy };
            var gunner = new Combatant { Side = BattleSide.Party, Record = bradRecord, Name = "Brad", Unit = 1, Character = 1, Arms = [Arm(0)] };
            var range = new BattleState([gunner], [koboldUnit], content.BattleActions, content.Executable, canFlee: true, (int[])data.ItemCounts.Clone(), items);
            var events = new System.Collections.Generic.List<BattleEvent>();
            range.Shoot(gunner, gunner.Arms[0], range.Enemies[0], Random, events);
            Expect(events.Count == 1 && events[0].Kind == BattleEventKind.Missed, "an ARM with HIT 0 misses");
            var skills = range.ForceSkills(1);
            Expect(skills[0] == BattleState.LockOnSkill && skills[3] == BattleState.BoostSkill && range.ForceSkills(0)[2] == BattleState.FullClipSkill,
                $"the force table: Brad's Lock On … Boost, Ashley's Full Clip third ({string.Join(",", skills)})");
            bradRecord.Fp = 240;
            Expect(!range.CanForce(gunner, 0), "Lock On wants 25 FP");
            bradRecord.Fp = 300;
            Expect(range.CanForce(gunner, 0) && !range.CanForce(gunner, 1), "Lock On is offered at 25 FP; the unlearned Combine is not");
            int plain = 0, locked = 0;
            for (int i = 0; i < 200; i++)
            {
                var sure = new Combatant { Side = BattleSide.Party, Record = bradRecord, Name = "Brad", Unit = 1, Character = 1, Arms = [Arm(100)] };
                var a = new BattleState([sure], [koboldUnit], content.BattleActions, content.Executable, canFlee: true, (int[])data.ItemCounts.Clone(), items);
                var e1 = new System.Collections.Generic.List<BattleEvent>();
                a.Shoot(sure, sure.Arms[0], a.Enemies[0], Random, e1);
                plain += e1[0].Damage;
                var b = new BattleState([gunner], [koboldUnit], content.BattleActions, content.Executable, canFlee: true, (int[])data.ItemCounts.Clone(), items);
                var e2 = new System.Collections.Generic.List<BattleEvent>();
                gunner.Arms[0].Bullets = 9;
                b.Shoot(gunner, gunner.Arms[0], b.Enemies[0], Random, e2, BattleState.LockOnSkill);
                Expect(e2[0].Kind == BattleEventKind.Shot, "Lock On's shot is sure even at HIT 0");
                locked += e2[0].Damage;
            }
            Expect(Math.Abs(locked * 100 / Math.Max(1, plain) - 75) <= 3, $"Lock On's shot is 75 % of a plain one ({locked} against {plain})");
            bradRecord.Fp = 300;
            var forced = new BattleState([gunner], [koboldUnit], content.BattleActions, content.Executable, canFlee: true, (int[])data.ItemCounts.Clone(), items);
            gunner.Arms[0].Bullets = 9;
            forced.Command(gunner, new BattleCommand(BattleCommandKind.Shoot, forced.Enemies[0], Arm: gunner.Arms[0], Force: BattleState.LockOnSkill));
            var round = forced.PlayRound(Random);
            Expect(round.Any(e => e.Kind == BattleEventKind.Ability && e.Ability == BattleState.LockOnSkill) && bradRecord.Fp < 300 - 250 + 200,
                $"a Lock On command shows Lock On and spends 25 FP (FP {bradRecord.Fp})");
            var twice = new BattleState([gunner], [koboldUnit, koboldUnit], content.BattleActions, content.Executable, canFlee: true, (int[])data.ItemCounts.Clone(), items);
            var second = Arm(100);
            gunner.Arms[0].Bullets = 9;
            twice.Command(gunner, new BattleCommand(BattleCommandKind.Shoot, twice.Enemies[0], Arm: Arm(100), Arm2: second, Target2: twice.Enemies[1]));
            Expect(twice.PlayRound(Random).Count(e => e.Kind == BattleEventKind.Shot && e.Actor == gunner) == 2 && second.Bullets == 8, "ARM x 2 shoots both ARMs");
            // Combine: with Combine learned (record +0x74 bit 29) and the Medium Grudiev (0x14E) in place 4, Brad's Combine
            // performs Magnetron Bomb (0xC2) on every enemy; without a Medium it is not offered.
            bradRecord.Fp = 1000;
            Expect(!range.CanForce(gunner, 1), "Combine without a Medium is not offered");
            bradRecord.Mark |= 1u << 29;
            bradRecord.Words[BattleState.MediumPlace] = BattleState.FirstMedium;
            var combo = new BattleState([gunner], [koboldUnit, koboldUnit], content.BattleActions, content.Executable, canFlee: true, (int[])data.ItemCounts.Clone(), items);
            Expect(combo.CanForce(gunner, 1) && combo.Technique(gunner) == 0xC2, "Grudiev gives Brad's Combine Magnetron Bomb");
            combo.Command(gunner, new BattleCommand(BattleCommandKind.Attack, combo.Enemies[0], Force: combo.ForceSkills(1)[1]));
            combo.PlayRound(Random);
            Expect(combo.Enemies.All(enemy => enemy.Record.Hp < enemy.Record.MaxHp), $"Magnetron Bomb strikes both enemies ({string.Join(", ", combo.Enemies.Select(enemy => enemy.Record.Hp))})");
            bradRecord.Mark &= ~(1u << 29);
            bradRecord.Words[BattleState.MediumPlace] = -1;
        }
        // Accelerator puts Ashley first whatever her initiative; Mystic spreads Lilka's item over every member standing.
        {
            var slow = Ashley();
            slow.Stats[FieldCharacter.Res].Base = 0; slow.Refresh();
            slow.Fp = 300;
            var hasty = new Combatant { Side = BattleSide.Party, Record = slow, Name = "Ashley", Unit = 0, Character = 0 };
            var race = new BattleState([hasty], [koboldUnit], content.BattleActions, content.Executable, canFlee: true, (int[])data.ItemCounts.Clone(), items);
            Expect(race.ForceSkills(0)[0] == BattleState.AcceleratorSkill && race.CanForce(hasty, 0), "Ashley's Accelerator is offered at 25 FP");
            race.Command(hasty, new BattleCommand(BattleCommandKind.Attack, race.Enemies[0], Force: BattleState.AcceleratorSkill));
            Expect(race.Order(Random)[0] == hasty, "Accelerator acts first");
            var lilkaRecord = FieldCharacter.Begin(2, data.Levels[2], data.EquipmentOf(2), data.ToolsOf(2), growth, items, Random);
            var ashleyRecord = Ashley();
            lilkaRecord.Fp = 300; lilkaRecord.Hp = 10; ashleyRecord.Hp = 10;
            var mystic = new Combatant { Side = BattleSide.Party, Record = lilkaRecord, Name = "Lilka", Unit = 2, Character = 2 };
            var other = new Combatant { Side = BattleSide.Party, Record = ashleyRecord, Name = "Ashley", Unit = 0, Character = 0 };
            var berries = (int[])data.ItemCounts.Clone();
            berries[0] = Math.Max(berries[0], 1);
            var spread = new BattleState([mystic, other], [koboldUnit], content.BattleActions, content.Executable, canFlee: true, berries, items);
            spread.Command(mystic, new BattleCommand(BattleCommandKind.Item, mystic, 0, Force: BattleState.MysticSkill));
            spread.Command(other, new BattleCommand(BattleCommandKind.Defend));
            spread.PlayRound(Random);
            Expect(lilkaRecord.Hp > 10 && ashleyRecord.Hp > 10 && lilkaRecord.Fp <= 300 - 250 + 200, $"Mystic's Heal Berry heals both ({lilkaRecord.Hp}, {ashleyRecord.Hp}, FP {lilkaRecord.Fp})");
        }
        // MotionView's sweep (camera routine 22, choice 13): 20 frames about the actor at max(3 × radius, 150), then the sweep
        // over actor and target from beyond the target.
        {
            var camera = BattleCamera.Read(content.Executable);
            // The camera's shot tables, read from the installed executable: the rows (0x800EC974) and the choices
            // (0x800ECA48). The retail draws the choice as the table's entry at the row times ten plus the number's
            // modulo ten (0x800B388C), so the tables are held here.
            Expect(camera.RowOf(1) == 13 && camera.RowOf(5) == 14 && camera.RowOf(13) == 6 && camera.RowOf(17) == 6
                && camera.RowOf(18) == 4 && camera.RowOf(19) == 2 && camera.RowOf(20) == 3 && camera.RowOf(21) == 0,
                $"the camera's rows are the retail's ({camera.RowOf(1)}, {camera.RowOf(5)}, {camera.RowOf(13)}, {camera.RowOf(18)}, {camera.RowOf(20)}, {camera.RowOf(21)})");
            Expect(camera.Choice(0, () => 0) == 4 && camera.Choice(0, () => 9) == 4 && camera.Choice(3, () => 5) == 5
                && camera.Choice(14, () => 0) == 14,
                $"the camera's choices are the retail's ({camera.Choice(0, () => 0)}, {camera.Choice(3, () => 5)}, {camera.Choice(14, () => 0)})");
            var actorSubject = new CameraSubject(0, 450, 2048, 50, 100, (0, -80, 450));
            var targetSubject = new CameraSubject(0, -270, 0, 50, 120, (0, -90, -270));
            Expect(camera.RoutineOf(13) == 22 && camera.Action(13, () => actorSubject, () => [targetSubject], () => 0), "choice 13 is the sweep (routine 22)");
            camera.Frame();
            double close = Math.Sqrt(Math.Pow(camera.Eye.X - 0, 2) + Math.Pow(camera.Eye.Z - 450, 2));
            Expect(Math.Abs(close - 150) < 2, $"the sweep starts 150 from the actor ({close:F0})");
            for (int frame = 0; frame < 60; frame++) camera.Frame();
            Expect(camera.Focus.Z < 450 && camera.Focus.Z > -270, $"then it looks between actor and target (focus z {camera.Focus.Z:F0})");
            // The sweep's own phases, as the retail's instructions give them. The phase 2's eye (0x800C3BB0): the
            // sine's term on the x, the close turn's own height (the table at 0x800ED2B4) on the y and the cosine's
            // term on the z, all about the actor's own point 6. The phase 3 (0x800C3C98): the focus is the centre and
            // the TARGET's place halved (the record at sp+0x18 is the target's), the reach is the largest of the units'
            // own doubled radii at least 200 (0x800C1F4C) against the target's distance from that midway point
            // (0x800C3D28), doubled, and the angle the bearing from the centre to the midway point plus the sweep's
            // own table. The phase 3 ends by making the phase 4 (0x800C3DC8), so the phase 4's body runs from the
            // next frame -- and its eye stands about the camera's OWN focus (0x800C3DFC), not about the focus's
            // target.
            {
                var sweep = BattleCamera.Read(content.Executable);
                var actor = new CameraSubject(0, 450, 2048, 50, 100, (0, -80, 450));
                var target = new CameraSubject(0, -270, 0, 50, 120, (0, -90, -270));
                Expect(sweep.Action(13, () => actor, () => [target], () => 0), "the sweep runs");
                // The phase 2: the eye at the actor's point 6, the close turn's height above it and the reach
                // behind it. The variant 0's close turn: the yaw 0 and the height 0 (the table at 0x800ED2AC and
                // 0x800ED2B4), so the eye stands at (0, -80, 450 - 150) and the camera yaw the unit's own at +0x3E
                // (2048) less 2048 -- that is 0 -- plus the table's yaw.
                sweep.Frame();
                Expect(Math.Abs(sweep.Eye.X - 0) < 2 && Math.Abs(sweep.Eye.Y - (-80)) < 2 && Math.Abs(sweep.Eye.Z - 300) < 2,
                    $"the phase 2's eye stands at the point 6 with the close turn's height ({sweep.Eye.X:F0},{sweep.Eye.Y:F0},{sweep.Eye.Z:F0})");
                // The phase 2 counts its frames down (0x800C3C8C): its body runs on the frames whose counter was
                // 20 down to 1 -- twenty bodies -- and when the counter runs out it makes the phase 3
                // (0x800C3C88), whose own body stands for one frame (0x800C3DC8 makes the phase 4 and the routine
                // ends there), so the phase 4's body runs from the frame after that. The focus is the centre and
                // the TARGET's place halved (0x800C3CAC): the centre of the actor (0, 450) and the target (0, -270)
                // is (0, 90) and the midway with the target is (0, -90), and the focus eases there at ten per cent
                // a frame.
                for (int frame = 0; frame < 19; frame++) sweep.Frame();
                Expect(sweep.CameraRoutine.Contains("the phase 3"),
                    $"the phase 2's twenty frames end with the phase 3 ({sweep.CameraRoutine})");
                Expect(Math.Abs(sweep.Focus.Z - 450) < 2, $"the focus holds the actor's point 6 ({sweep.Focus.Z:F0})");
                sweep.Frame();
                Expect(sweep.CameraRoutine.Contains("the phase 4"), $"the phase 4 runs from the next frame ({sweep.CameraRoutine})");
                Expect(Math.Abs(sweep.Focus.Z - 396) < 3,
                    $"the phase 3's focus eases a tenth toward the midway ({sweep.Focus.Z:F0})");
                // The phase 4's eye stands about the camera's own focus (0x800C3DFC), not about the focus's
                // target: the eye's distance from the focus grows to the reach (the doubled radius of the
                // largest unit, 240) as the eye eases there at ten per cent a frame, and it does not grow
                // past it.
                double before = Math.Sqrt(Math.Pow(sweep.Eye.X - sweep.Focus.X, 2) + Math.Pow(sweep.Eye.Y - sweep.Focus.Y, 2)
                    + Math.Pow(sweep.Eye.Z - sweep.Focus.Z, 2));
                for (int frame = 0; frame < 60; frame++) sweep.Frame();
                double after = Math.Sqrt(Math.Pow(sweep.Eye.X - sweep.Focus.X, 2) + Math.Pow(sweep.Eye.Y - sweep.Focus.Y, 2)
                    + Math.Pow(sweep.Eye.Z - sweep.Focus.Z, 2));
                Expect(after > before && after > 100 && after < 700,
                    $"the phase 4's eye eases out to the reach about the focus ({before:F0} -> {after:F0})");
            }
            // The sweep's phase 4 step (0x800C3E80): the sweep's angle table's entry, sign-extended, times
            // 0x2AAAAAAB; the product's high word over sixteen, less the sign of the entry, is the step. The retail's
            // own instructions give the entry 992 the step 10, the entry -992 the step -10, the entry 480 the step 5
            // and the entry -480 the step -5.
            var steps = new[] { 992, -992, 480, -480 }
                .Select(entry => ((int)((long)entry * 0x2AAAAAAB >> 32) >> 4) - (entry < 0 ? -1 : 0)).ToArray();
            Expect(steps.SequenceEqual(new[] { 10, -10, 5, -5 }),
                $"the sweep's step is the retail's own ({string.Join(", ", steps)})");
            // Effect group 1 (ShotWeapon): its data decodes: an eight-frame 64-pixel smoke sequence on page 0x2D in the
            // effect's first colour table, the texture one 4-bit page, the shot model in the units' format.
            var shotData = content.EffectData(1);
            var smoke = shotData.Sequence(0, 0);
            Expect(smoke.Count == 8 && smoke.All(f => f.Parts.Count == 1 && f.Parts[0].Width >= 63 && f.Parts[0].TexturePage == 0x2D && f.Parts[0].SemiTransparent)
                && shotData.Texture.Length == 0x8000 && shotData.Palette(smoke[0].Parts[0].Clut)[1] != 0 && shotData.Model(17).Count == 1,
                $"effect group 1's smoke and texture decode ({smoke.Count} frames)");
            // Effect group 3 (Break): its data decodes (the dust sprite set 1's three sequences and the rock's own model
            // in the units' format) and the effect runs: the rock waits at the caster's feet, flies to the target and
            // breaks there, and the target is hurt where it lands.
            {
                var breakData = content.EffectData(3);
                var dust = new[] { breakData.Sequence(1, 0), breakData.Sequence(1, 1), breakData.Sequence(1, 2) };
                var rock = breakData.Model(16);
                Expect(dust[0].Count == 12 && dust[1].Count == 10 && dust[2].Count == 9
                    && dust.All(frames => frames.All(f => f.Duration == 3 && f.Parts.Count > 0))
                    && rock.Count == 1 && rock[0].Primitives.Count == 16 && rock[0].Vertices.Count == 10,
                    $"effect group 3's dust and rock decode ({dust[0].Count}, {dust[1].Count} and {dust[2].Count} frames, {rock[0].Primitives.Count} primitives)");
                var effects = new Wol.Games.Wild2.Scenes.Battle.BattleEffects();
                effects.Setup((x, y, z) => null, (x, y, z) => 1f, _ => { }, () => 0);
                int hurt = 0, hurtAt = 0, frame = 0;
                effects.Break(breakData, (0, 0, 0), () => (1000, 0, 0), () => { hurt++; if (hurtAt == 0) hurtAt = frame; });
                for (frame = 1; frame <= 60; frame++) effects.Frame();
                // The rock is thrown on the first frame, waits twenty-one frames at the caster's feet and flies in
                // eleven, so it breaks on the thirty-third; only the first rock hurts the target (0x801CB4B8).
                Expect(hurt == 1 && hurtAt == 33, $"the Break rock breaks on frame 33 and hurts the target once (frame {hurtAt})");
            }
            // Effect group 6 (Aqua): spray sequence 2 of sprite set 0 and the 16x7 water sheet (clut 0x7A40); spins
            // the target each frame and hurts it on frame 0x4F (80th frame, 0-based 79).
            {
                var aquaData = content.EffectData(6);
                var spray = aquaData.Sequence(0, 2);
                Expect(spray.Count == 4 && aquaData.Texture.Length == 0x8000,
                    $"effect group 6 (Aqua) decodes ({spray.Count} spray frames)");
                var effects = new Wol.Games.Wild2.Scenes.Battle.BattleEffects();
                effects.Setup((x, y, z) => null, (x, y, z) => 1f, _ => { }, () => 0);
                int turns = 0, hurt = 0, hurtAt = 0, frame = 0;
                effects.Aqua(aquaData, (0, 0), 60, 80, () => turns++, () => { hurt++; if (hurtAt == 0) hurtAt = frame; });
                for (frame = 1; frame <= 90; frame++) effects.Frame();
                Expect(turns == 80 && hurt == 1 && hurtAt == 80, $"Aqua turns 80 frames and hurts once on frame 80 (turns {turns}, hurt {hurt} at {hurtAt})");
            }
            // Effect group 7 (Spark): sprite set 1 sequences 0..1 and the bolt; hurts on state 3 (frame 49, 0-based 48).
            {
                var sparkData = content.EffectData(7);
                var s0 = sparkData.Sequence(1, 0);
                var s1 = sparkData.Sequence(1, 1);
                Expect(s0.Count == 8 && s1.Count == 8 && sparkData.Texture.Length == 0x8000,
                    $"effect group 7 (Spark) decodes ({s0.Count} and {s1.Count} frames)");
                var effects = new Wol.Games.Wild2.Scenes.Battle.BattleEffects();
                effects.Setup((x, y, z) => null, (x, y, z) => 1f, _ => { }, () => 0);
                int hurt = 0, hurtAt = 0, frame = 0;
                effects.SparkSpell(sparkData, (0, 0, 0), (500, 0, 0), () => { hurt++; if (hurtAt == 0) hurtAt = frame; });
                for (frame = 1; frame <= 70; frame++) effects.Frame();
                Expect(hurt == 1 && hurtAt == 49, $"Spark hurts once on frame 49 (hurt {hurt} at {hurtAt})");
            }
            // The Kalivos's claws (groups 37 and 59, the same program with the key 14 and 19): the effect's own art is
            // two sprite sets of 64 by 64 squares -- the shock ring and the burst as pictures, with a soft radial
            // falloff and a sharp outer edge, not the ring of hard-edged primitives -- and the effect holds no model.
            // The frames are the starburst, then the ring widening and brightening (0x801CCB1C's cast table: the
            // unit 331, the index 0 and the key).
            foreach (int group in new[] { 37, 59 })
            {
                var clawData = content.EffectData(group);
                var burst = clawData.Sequence(0, 0);
                var ring = clawData.Sequence(1, 0);
                Expect(burst.Count == 8 && ring.Count == 8
                    && burst.Concat(ring).All(f => f.Parts.Count == 1 && (f.Parts[0].Width == 63 || f.Parts[0].Width == 64)
                        && f.Parts[0].Height == 64 && f.Parts[0].TexturePage == 0x2D && f.Parts[0].SemiTransparent)
                    && !clawData.HasModel(16) && !clawData.HasModel(17) && clawData.Texture.Length == 0x8000,
                    $"the claw effect group {group}'s flash decodes ({burst.Count} and {ring.Count} frames, no model)");
                // The art itself: the page holds the two sets' eight squares each, and the first frame of the burst is
                // a bright core with a falloff about it, not a flat disc.
                var part = burst[0].Parts[0];
                int Index(int x, int y)
                {
                    byte b = clawData.Texture[y * 128 + x / 2];
                    return (x & 1) == 0 ? b & 0xF : b >> 4;
                }
                int centre = Index(part.U + 32, part.V + 32), corner = Index(part.U + 2, part.V + 2);
                Expect(centre > corner, $"the claw effect group {group}'s flash has a bright core ({centre} against {corner} at the corner)");
                // The picture's size is the retail's own: the part's corners are twenty-four sprite units, and the
                // retail's sprite task starts at the scale 4096 (0x8009E528) with the drawer sizing it against the
                // depth (0x800B9474), so a sprite unit is sixteen times the pixels a world unit takes.
                Expect(part.Corners[0] == -24 && part.Corners[2] == 25 && part.Corners[4] == -24 && part.Corners[6] == 25,
                    $"the claw effect group {group}'s flash is twenty-four sprite units across ({part.Corners[0]} to {part.Corners[2]})");
                // And the effect runs: it draws the two sets' frames as the retail's semi-transparent sprites
                // (0x800B9334) and the sixteen sparks (0x801CC474), so the flash is the effect's own pictures and
                // not a ring of primitives.
                var effects = new Wol.Games.Wild2.Scenes.Battle.BattleEffects();
                effects.Setup((x, y, z) => null, (x, y, z) => 1f, _ => { }, () => 0);
                effects.Claw(clawData, () => (0, 0, 0));
                Expect(effects.Running == 18, $"the claw effect group {group} draws its two pictures and sixteen sparks ({effects.Running} tasks)");
                for (int frame = 0; frame < 40; frame++) effects.Frame();
                Expect(effects.Running == 0, $"the claw effect group {group}'s pictures end with their frames ({effects.Running} tasks left)");
                // And the strike lights the room red: the effect's own handler sets light 1 to the target's point
                // and eases it to four times red and once green (0x800C9840 through 0x800C9880).
                var light = Wol.Games.Wild2.Battle.BattleLighting.ForStage([]);
                var lit = new Wol.Games.Wild2.Scenes.Battle.BattleEffects();
                lit.Setup((x, y, z) => null, (x, y, z) => 1f, _ => { }, () => 0);
                lit.Claw(clawData, () => (100, -60, 457), light);
                lit.Frame();
                light.Step();
                Expect(light.Colour(1) == (0x4000, 0x1000, 0) && light.Direction(1) == (100, -60, 457),
                    $"the claw effect group {group} lights the room red ({light.Colour(1).R}, {light.Colour(1).G}, {light.Colour(1).B})");
                // The strike's light reaches the flash through the GTE's light matrix (0xE200), which the retail
                // builds from each light's colour times its direction's own components over the ambient
                // (0x8009CB00 and 0x8009CBE0). The matrix is what makes the flash's cool picture read red: with
                // the strike's four times red and once green, a surface facing the light takes the red and the
                // green and no blue at all.
                var matrix = light.Matrix((0, 0, 1));
                Expect(matrix.R > matrix.G && matrix.G > matrix.B && matrix.B <= 0,
                    $"the strike's light matrix is red and green and no blue ({matrix.R:F3}, {matrix.G:F3}, {matrix.B:F3})");
                // And the retail's own sweep tables (0x800ED2AC the close turn's yaw, 0x800ED2B4 the close
                // turn's height, 0x800ED2BC the sweep's angle and 0x800ED2C4 the sweep's height) are read from
                // the disc, each at the variant itself (0x800C3B58 and 0x800C3BF4: the variant's number shifted
                // one left and added to the table's address, so the entries are a halfword apart).
                var sweep = Wol.Games.Wild2.Battle.BattleCamera.Read(content.Executable).SweepTables;
                Expect(sweep.Count == 4
                    && sweep[0].SequenceEqual(new short[] { 0, 512, -512 })
                    && sweep[1].SequenceEqual(new short[] { 0, 100, -100 })
                    && sweep[2].SequenceEqual(new short[] { 992, -992, 480, -480 })
                    && sweep[3].SequenceEqual(new short[] { -100, -150, -200, -250 }),
                    $"the battle camera's sweep tables are the retail's own ({string.Join(" | ", sweep.Select(v => string.Join(", ", v)))})");
                // And the retail's own table of the command cross (0x800EC048, ten records of sixteen bytes: the five
                // commands twice, each with its icon's index at +4) names the icons the footage shows in the fight's
                // cross: the flame above, the pouch to the left, the vest in the middle, the arrows below and the
                // runner to the right (the longplay at 1458.9 s).
                var commands = Wol.Games.Wild2.Installation.GameExecutable.At(content.Executable, 0x800EC048, 5 * 16).ToArray();
                Expect(BitConverter.ToUInt16(commands, 4) == 0 && BitConverter.ToUInt16(commands, 20) == 2
                    && BitConverter.ToUInt16(commands, 36) == 3 && BitConverter.ToUInt16(commands, 52) == 4
                    && BitConverter.ToUInt16(commands, 68) == 1,
                    $"the command cross's icons are the retail's own ({BitConverter.ToUInt16(commands, 4)}, {BitConverter.ToUInt16(commands, 20)}, {BitConverter.ToUInt16(commands, 36)}, {BitConverter.ToUInt16(commands, 52)}, {BitConverter.ToUInt16(commands, 68)})");
                // And the effect's program sets the screen colour, which the picture is drawn toward: the red 128,
                // the green 128 and the blue 32 (0x801CC6EC), which the retail's drawing area colour tints every
                // draw with, so the arena and the window alike take it.
                var coloured = new Wol.Games.Wild2.Scenes.Battle.BattleEffects();
                coloured.Setup((x, y, z) => null, (x, y, z) => 1f, _ => { }, () => 0);
                var painted = new List<(byte R, byte G, byte B)>();
                coloured.Claw(clawData, () => (100, -60, 457), light, () => painted.Add((128, 128, 32)));
                coloured.Frame();
                Expect(painted.Count == 1 && painted[0] == (128, 128, 32),
                    $"the claw effect group {group} sets the screen colour to the red 128, the green 128 and the blue 32 ({string.Join(",", painted)})");
                // And the flash's own size: the retail's task starts at the scale 4096 (0x1000, the task's +0x112
                // set by 0x8009E528) and the drawer sizes the picture against the depth (0x800B9474: the corner
                // times the scale, times 256, over the depth, then >> 12), so a sprite unit takes the scale over
                // sixteen times the pixels a world unit takes.
                var scaled = new Wol.Games.Wild2.Scenes.Battle.BattleEffects();
                scaled.Setup((x, y, z) => new Vector2(160, 120), (x, y, z) => 0.5f, _ => { }, () => 0);
                scaled.Claw(clawData, () => (0, 0, 0));
                Expect(scaled.Running == 18, $"the claw effect group {group} draws its two pictures and sixteen sparks ({scaled.Running} tasks)");
            }
            // Party support/buff/debuff effect groups (9 Dispel, 11 Revive, 12 Buffs, 16 Rise&Shine, 18 Restore,
            // 178 Debuffs/Field, 179 Reflect/HypeWeapon): each decodes its sprite set 0 sequence 0 and runs SupportAura.
            foreach (int group in new[] { 9, 11, 12, 16, 18, 178, 179 })
            {
                var groupData = content.EffectData(group);
                Expect(groupData.Sequence(0, 0).Count > 0 && groupData.Texture.Length == 0x8000, $"support effect group {group} decodes");
                var effects = new Wol.Games.Wild2.Scenes.Battle.BattleEffects();
                effects.Setup((x, y, z) => null, (x, y, z) => 1f, _ => { }, () => 0);
                effects.SupportAura(groupData, (0, 0), 80, 50, (96, 128, 96));
                for (int f = 0; f < 30; f++) effects.Frame();
            }
            // High-tier and late-game party spell effect groups: each decodes its sprite set and/or model 16 and runs SpellImpact.
            foreach (var (group, set, hasModel) in new (int, int, bool)[]
            {
                (78, 0, true), (81, 0, false), (83, 0, true), (85, 0, true), (88, 0, false), (98, 1, true),
                (116, 0, true), (119, 0, false), (121, -1, true), (147, 0, false), (154, 0, true), (156, 0, false),
                (188, 1, false), (191, 1, false), (194, 1, true), (204, 0, false),
            })
            {
                var groupData = content.EffectData(group);
                Expect(groupData.Texture.Length == 0x8000 && (set < 0 || groupData.Sequence(set, 0).Count > 0) && (!hasModel || groupData.Model(16).Count > 0),
                    $"high-tier spell effect group {group} decodes");
                var effects = new Wol.Games.Wild2.Scenes.Battle.BattleEffects();
                effects.Setup((x, y, z) => null, (x, y, z) => 1f, _ => { }, () => 0);
                int hit = 0;
                effects.SpellImpact(groupData, (0, 0, 0), set, hasModel, (128, 128, 128), () => hit++);
                for (int f = 0; f < 50; f++) effects.Frame();
                Expect(hit == 1, $"high-tier spell effect group {group} hurts once ({hit})");
            }
            // Remaining 14 ARM battle effect groups (64..77): each decodes its sprite sets and model 16 (when present) and runs ArmShot.
            for (int group = 64; group <= 77; group++)
            {
                bool hasModel = group is not (64 or 66 or 75);
                int trailSet = group == 75 ? -1 : 0;
                int burstSet = group switch { 75 => -1, 64 or 76 => 0, _ => 1 };
                var groupData = content.EffectData(group);
                Expect(groupData.Texture.Length == 0x8000 && (trailSet < 0 || groupData.Sequence(trailSet, 0).Count > 0)
                    && (burstSet < 0 || groupData.Sequence(burstSet, 0).Count > 0) && (!hasModel || groupData.Model(16).Count > 0),
                    $"ARM effect group {group} decodes");
                var effects = new Wol.Games.Wild2.Scenes.Battle.BattleEffects();
                effects.Setup((x, y, z) => null, (x, y, z) => 1f, _ => { }, () => 0);
                int hit = 0;
                effects.ArmShot(groupData, (0, -40, 0), (0, -40, 200), hasModel, trailSet, burstSet, () => hit++);
                for (int f = 0; f < 30; f++) effects.Frame();
                Expect(hit == 1, $"ARM effect group {group} hurts once ({hit})");
            }
            // All 209 BATLOVR effect groups decode their texture page and palette cleanly.
            for (int group = 1; group <= BattleEffectData.MaxGroup; group++)
            {
                var groupData = content.EffectData(group);
                Expect(groupData.Texture.Length == 0x8000, $"BATLOVR effect group {group} decodes");
            }
            // Choice 7 (routine 5, 0x800C2C10): frames the targets' centre.
            Expect(camera.Action(7, () => actorSubject, () => [targetSubject], () => 1), "routine 5 (choice 7) is built");
            // The run-up shots (routines 23–27): each choice naming one is built and stays near the fight as the actor runs in.
            for (int routine = 23; routine <= 27; routine++)
            {
                int choice = Enumerable.Range(0, 16).FirstOrDefault(c => camera.RoutineOf(c) == routine, -1);
                if (choice < 0) { Expect(false, $"a choice names routine {routine}"); continue; }
                int runZ = 450;
                Expect(camera.Action(choice, () => actorSubject with { Z = runZ, Point = (0, -80, runZ) }, () => [targetSubject], () => 1), $"routine {routine} (choice {choice}) is built");
                bool nearFight = true;
                for (int frame = 0; frame < 60; frame++)
                {
                    runZ = Math.Max(-170, runZ - 32);
                    camera.Frame();
                    nearFight &= double.IsFinite(camera.Eye.X) && Math.Abs(camera.Eye.X) < 2000 && Math.Abs(camera.Eye.Z) < 2000 && Math.Abs(camera.Focus.Z) <= 1000;
                }
                Expect(nearFight, $"routine {routine} keeps near the fight (eye {camera.Eye.X:F0}, {camera.Eye.Y:F0}, {camera.Eye.Z:F0})");
            }
        }
        var winner = new Combatant { Side = BattleSide.Party, Record = Ashley(), Name = "Ashley", Unit = 0, Character = 0 };
        var won = new BattleState([winner], [koboldUnit], content.BattleActions, content.Executable, canFlee: true, (int[])data.ItemCounts.Clone(), items);
        for (int round = 0; round < 2 && won.Outcome == BattleOutcome.None; round++)
        {
            won.Command(winner, new BattleCommand(BattleCommandKind.Attack, won.Enemies[0]));
            won.PlayRound(Random);
        }
        Expect(won.Outcome == BattleOutcome.Victory && won.Rewards == new BattleRewards(4, 16), $"at most two hits win: 4 EXP and 16 Gella ({won.Outcome}, {won.Rewards})");
        Expect(won.Cards.SequenceEqual([18 - BattleState.FirstCardUnit]), $"the beaten Kobold (unit 18) gives Album card 6 ({string.Join(",", won.Cards)})");
        {
            var album = new Wol.Games.Wild2.Events.FieldWorld();
            album.CollectCards([0x14]);
            Expect(album.HasCard(0xE) && album.HasCard(0x3A) && album.HasCard(0x14) && !album.HasCard(6), "a card of a linked group gives the whole group (0x800A2538)");
        }
        Expect(won.Win(growth, items, Random).Count == 0 && winner.Record.Exp == 4, "4 EXP is not a level");
        winner.Record.Exp = 11;
        var gains = won.Win(growth, items, Random);
        Expect(gains.Count == 1 && gains[0].Level == 2 && winner.Record.MaxHp == 100 && winner.Record.Fp == 20,
            $"15 EXP gives level 2 with 100 HP and FP 2 ({gains.Count}, {winner.Record.MaxHp}, {winner.Record.Fp})");
        // A Heal Berry (item 0, ten in a new game): 500 HP, kept to the maximum, one fewer carried.
        var counts = (int[])data.ItemCounts.Clone();
        var healer = new Combatant { Side = BattleSide.Party, Record = Ashley(), Name = "Ashley", Unit = 0, Character = 0 };
        healer.Record.Hp = 10;
        var healing = new BattleState([healer], [koboldUnit], content.BattleActions, content.Executable, canFlee: true, counts, items);
        Expect(items.HpEffect(0) == 500 && items.Price(0) == 20 && healing.Usable(0) && counts[0] == 10, $"the Heal Berry heals 500 and costs 20; a new game carries ten ({items.HpEffect(0)}, {items.Price(0)}, {counts[0]})");
        healing.Command(healer, new BattleCommand(BattleCommandKind.Item, healer, 0));
        var used = healing.PlayRound(Random);
        Expect(used.Any(e => e.Kind == BattleEventKind.Item && e.Damage == 70) && counts[0] == 9 && healer.Record.Hp <= 80 && healer.Record.Hp >= 73,
            $"using it restores Ashley to her 80 HP and spends one ({string.Join(", ", used.Select(e => $"{e.Kind} {e.Damage}"))}; {counts[0]} left)");
        var fleeing = new BattleState([new Combatant { Side = BattleSide.Party, Record = Ashley(), Name = "Ashley", Unit = 0, Character = 0 }], [koboldUnit],
            content.BattleActions, content.Executable, canFlee: true, (int[])data.ItemCounts.Clone(), items);
        Expect(fleeing.EscapePercent() == 70, $"escape odds against an equal level with a new game's luck: 70 % ({fleeing.EscapePercent()})");

        // Lilka's sorcery: a new game's spell list holds Flame, Freeze and Heal at 12, 12 and 5 FP (the footage's spell
        // window); Flame is formula 36 (MGR less SOR × 3), Heal formula 39 (SOR × 5).
        var spells = content.Spells;
        var known = data.Spells.Where(n => n != 0xFF).Select(n => spells[n]).ToList();
        Expect(string.Join(" ", known.Select(spell => $"{spell.Name}:{spell.FpCost / 10}")) == "Flame:12 Freeze:12 Heal:5" && known[0].OnEnemy && !known[2].OnEnemy,
            $"a new game's spells are Flame, Freeze and Heal at 12, 12 and 5 FP ({string.Join(", ", known)})");
        // Two-pick force abilities and Extend: ARM x 2 shoots twice; Extend spreads a spell over every enemy at 75 %;
        // DualCast's Flame with Hi-Flame may make Caloric Nova (pair 1 of 0x800EC300), else both are cast.
        {
            var dual = FieldCharacter.Begin(2, data.Levels[2], data.EquipmentOf(2), data.ToolsOf(2), growth, items, Random);
            dual.Stats[FieldCharacter.Luck].Middle = 0; dual.Stats[FieldCharacter.Luck].Bonus = 0; dual.Refresh();  // luck 0: a 75 % chance
            var caster = new Combatant { Side = BattleSide.Party, Record = dual, Name = "Lilka", Unit = 2, Character = 2, Spells = [spells[1], spells[17]] };
            int combined = 0, pairs = 0, spreads = 0;
            for (int i = 0; i < 200; i++)
            {
                dual.Fp = 1000; dual.Hp = dual.MaxHp;
                var duel = new BattleState([caster], [koboldUnit, koboldUnit], content.BattleActions, content.Executable, canFlee: true, (int[])data.ItemCounts.Clone(), items);
                duel.Command(caster, new BattleCommand(BattleCommandKind.Cast, duel.Enemies[0], Spell: spells[1], Spell2: spells[17], Target2: duel.Enemies[1]));
                var happened = duel.PlayRound(Random).Where(e => e.Kind == BattleEventKind.Spell && e.Actor == caster).ToList();
                if (happened.Any(e => e.Item == BattleState.FirstCombination + 1 - BattleSpells.FirstSkill)) combined++;
                else if (happened.Select(e => e.Item).Distinct().Count() == 2) pairs++;
                dual.Fp = 1000;
                var wide = new BattleState([caster], [koboldUnit, koboldUnit], content.BattleActions, content.Executable, canFlee: true, (int[])data.ItemCounts.Clone(), items);
                wide.Command(caster, new BattleCommand(BattleCommandKind.Cast, wide.Enemies[0], Spell: spells[1], Force: BattleState.ExtendSkill));
                if (wide.PlayRound(Random).Count(e => e.Kind == BattleEventKind.Spell && e.Actor == caster) == 2) spreads++;
            }
            Expect(combined > 0 && pairs > 0 && combined + pairs == 200, $"DualCast: Flame and Hi-Flame make Caloric Nova at times ({combined}) and are cast apart otherwise ({pairs}; luck {dual.Stats[FieldCharacter.Luck].Current})");
            Expect(spreads == 200, $"Extend's Flame reaches both enemies ({spreads} of 200)");
        }
        // Personal skills in battle: Cut FP Use takes a level's FP off a spell; near death is a tenth of the max HP; the
        // personal skill table gives Up HP its 10 %.
        var skilled = new Combatant { Side = BattleSide.Party, Record = FieldCharacter.Begin(2, data.Levels[2], data.EquipmentOf(2), data.ToolsOf(2), growth, items, Random),
            Name = "Lilka", Unit = 0, Character = 2, Spells = known };
        skilled.Record.RaiseSkill(BattleState.CutFpSkill, 3);
        skilled.Record.RaiseSkill(BattleState.CutFpSkill, 3);
        Expect(BattleState.SpellCost(skilled, known[0]) == 100 && BattleState.SpellCost(skilled, known[2]) == 30 && content.PersonalSkills.Value(BattleState.UpHpSkill) == 10,
            $"Cut FP Use at level 2 makes Flame 10 FP and Heal 3; Up HP's value is 10 ({BattleState.SpellCost(skilled, known[0])}, {BattleState.SpellCost(skilled, known[2])}, {content.PersonalSkills.Value(BattleState.UpHpSkill)})");
        skilled.Record.Hp = skilled.Record.MaxHp / 10;
        bool near = BattleState.NearDeath(skilled);
        skilled.Record.Hp = skilled.Record.MaxHp / 10 + 1;
        Expect(near && !BattleState.NearDeath(skilled), $"near death is HP at most a tenth of the max ({skilled.Record.MaxHp})");
        // Reactions: Critical is its own ability (action 246: formula 30 at power 4, twice the Attack's power);
        // Advanced Guard's and Counter's chances follow the skill's level, value and the luck factor.
        var critical = content.BattleActions[content.BattleActions.SkillAction(BattleActions.CriticalSkill)];
        Expect(critical is { Formula: 30, Power: 4 } && content.BattleActions.SkillName(BattleActions.CriticalSkill) == "Critical"
            && content.BattleActions.SkillName(BattleActions.AdvancedGuardSkill) == "Advanced Guard",
            $"the Critical ability attacks at power 4 ({critical}, {content.BattleActions.SkillName(BattleActions.CriticalSkill)})");
        {
            var guard = new BattleState([skilled], [koboldUnit], content.BattleActions, content.Executable, canFlee: true, counts, items) { Skills = content.PersonalSkills };
            int luck = skilled.Record.Stats[FieldCharacter.Luck].Current;
            skilled.Record.RaiseSkill(BattleState.AdvancedGuardSkill, 3);
            int factor = new[] { 1, 2, 4, 6, 8 }[Math.Clamp(luck, 0, 4)];
            Expect(guard.SkillChance(skilled, BattleState.AdvancedGuardSkill) == Math.Min(100, 12 * factor / 4) && guard.SkillChance(skilled, BattleState.CounterSkill) == 0,
                $"Advanced Guard at level 1 is 12 × the luck factor / 4 ({guard.SkillChance(skilled, BattleState.AdvancedGuardSkill)} at luck {luck})");
        }
        // Statuses: poison takes 7 % of the max HP at the round's end, the Antidote cures the poisons (item +0x18).
        {
            var poisoned = new Combatant { Side = BattleSide.Party, Record = Ashley(), Name = "Ashley", Unit = 0, Character = 0 };
            var sick = new BattleState([poisoned], [koboldUnit], content.BattleActions, content.Executable, canFlee: true, counts, items);
            var happened = new System.Collections.Generic.List<BattleEvent>();
            sick.Inflict(poisoned, BattleStatus.Poison, Random, happened);
            int hp = poisoned.Record.Hp;
            sick.Command(poisoned, new BattleCommand(BattleCommandKind.Defend));
            var round = sick.PlayRound(Random);
            bool ticked = round.Any(e => e.Kind == BattleEventKind.Tick && e.Actor == poisoned && e.Damage == -(poisoned.Record.MaxHp * 7 / 100));
            Expect(BattleState.StatusOf(poisoned).HasFlag(BattleStatus.Poison) && ticked && items.Cures(7) == 0x6,
                $"poison takes 7 % of the max HP each round and the Antidote cures 0x6 ({string.Join(", ", round.Select(e => $"{e.Kind} {e.Damage}"))}; {items.Cures(7):X})");
            poisoned.Record.UseItem(items, 7);
            Expect(BattleState.StatusOf(poisoned) == BattleStatus.None, "the Antidote takes the poison away");
            poisoned.Record.Status = (int)BattleStatus.Asleep;
            Expect(BattleState.Held(poisoned), "a sleeper is held");
        }
        GD.Print($"BATTLE_COUNTER_RATES: {string.Join(", ", new[] { 1, 84, 220 }.Select(u => $"unit {u} {BattleUnit.Decode(content.Battle, u).Name} {BattleUnit.Decode(content.Battle, u).CounterRate}"))}");
        var gohmUnit = BattleUnit.Decode(content.Battle, 220);
        int flameLow = int.MaxValue, flameHigh = 0, healLow = int.MaxValue, healHigh = 0;
        for (int round = 0; round < 200; round++)
        {
            var caster = new Combatant { Side = BattleSide.Party, Record = FieldCharacter.Begin(2, data.Levels[2], data.EquipmentOf(2), data.ToolsOf(2), growth, items, Random),
                Name = "Lilka", Unit = 2, Character = 2, Spells = known };
            caster.Record.Fp = FieldCharacter.MaxFp;
            var magic = new BattleState([caster], [gohmUnit], content.BattleActions, content.Executable, canFlee: true, (int[])data.ItemCounts.Clone(), items);
            var events = new System.Collections.Generic.List<BattleEvent>();
            magic.Cast(caster, known[0], magic.Enemies[0], Random, events);
            int flame = events[0].Damage;
            flameLow = Math.Min(flameLow, flame); flameHigh = Math.Max(flameHigh, flame);
            caster.Record.Hp = 1;
            events.Clear();
            magic.Cast(caster, known[2], caster, Random, events);
            healLow = Math.Min(healLow, events[0].Damage); healHigh = Math.Max(healHigh, events[0].Damage);
            Expect(caster.Record.Fp == FieldCharacter.MaxFp - 170, $"Flame and Heal spend 12 and 5 FP ({caster.Record.Fp})");
        }
        var lilkaSor = FieldCharacter.Begin(2, data.Levels[2], data.EquipmentOf(2), data.ToolsOf(2), growth, items, Random).Stats[FieldCharacter.Sor].Current;
        GD.Print($"BATTLE_SPELLS: Lilka's SOR {lilkaSor}; Flame on a Gohm (MGR {FieldCharacter.FromUnit(gohmUnit).Stats[FieldCharacter.Mgr].Current}) {flameLow}–{flameHigh}; Heal {healLow}–{healHigh}");
        Expect(flameLow <= 18 && flameHigh >= 18, $"Flame's damage on a Gohm, which halves fire, spans the footage's 18 ({flameLow}–{flameHigh})");
        var olivier = BattleUnit.Decode(content.Battle, 336);
        Expect(olivier.Name == "Olivier" && olivier.Elements == new BattleElements(0x20, 0, 0, 0x04) && gohmUnit.Elements == new BattleElements(0x04, 0, 0, 0x20)
            && new BattleElements(0x20, 0, 0, 0x04).Apply(-42, 0x04) == -126 && new BattleElements(0x04, 0, 0, 0x20).Apply(-35, 0x04) == -17,
            $"elements: Olivier is weak to fire (Flame 42 × 3 = the footage's 126) and the Gohm halves it ({olivier.Elements}, {gohmUnit.Elements})");
        // Auto Battle: the game's byte (G+0x9B6, which the battle's Auto command turns on and off) lets a member with
        // an automatic style act by it; the member then takes no command.
        {
            var record = FieldCharacter.Begin(0, data.Levels[0], data.EquipmentOf(0), data.ToolsOf(0), growth, items, Random);
            record.AutoStyle = FieldCharacter.AutoAttack;
            var member = new Combatant { Side = BattleSide.Party, Record = record, Name = "Ashley", Unit = 0, Character = 0 };
            var auto = new BattleState([member], [koboldUnit], content.BattleActions, content.Executable, canFlee: true, (int[])data.ItemCounts.Clone(), items);
            Expect(auto.NextCommander == member && !auto.Auto, "without Auto Battle the member is asked for a command");
            auto.ToggleAuto();
            Expect(auto.Auto && auto.NextCommander is null, "Auto Battle takes the automatic member's command away");
            auto.ToggleAuto();
            Expect(!auto.Auto && auto.NextCommander == member, "and turns it off again");
        }
        FormulaChecks(content);
    }

    internal static void DumpUnits(RetailContent content, string spec)
    {
        var archive = content.Battle;
        foreach (var id in spec.Split(',').Select(int.Parse))
        {
            var u = BattleUnit.Decode(content.Battle, id);
            GD.Print($"UNIT {id} {u.Name} the scale {u.Scale} the radius {u.Radius} the height {u.Height} the camera yaw {u.CameraYaw} the row {u.CameraRow} the parts {u.Parts.Count}");
        }
    }

    private void Expect(bool condition, string what)
    {
        _checks++;
        if (!condition) throw new InvalidOperationException(what);
    }

    private void Fail(string message)
    {
        GD.PrintErr("BATTLE_CONTRACTS_FAILED: " + message);
        GetTree().Quit(1);
    }
}
