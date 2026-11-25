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
            GD.Print($"BATTLE_CONTRACTS_OK: {_checks} checks; {BattleStage.Count} stages, {primitives} primitives, {vertices} vertices, {uploads} uploads, every page and colour table uploaded; {clock.ElapsedMilliseconds} ms");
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
