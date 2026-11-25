// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Diagnostics;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Battle;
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
            GD.Print($"BATTLE_CONTRACTS_OK: {_checks} checks; {BattleStage.Count} stages, {primitives} primitives, {vertices} vertices, {uploads} uploads, every page and colour table uploaded; {units} units decode, {motions} motions decode with their keys; {clock.ElapsedMilliseconds} ms");
            GetTree().Quit(0);
        }
        catch (Exception exception) { Fail(exception.ToString()); }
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
