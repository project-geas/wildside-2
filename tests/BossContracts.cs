// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Scenes.Field;
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// The first areas' scripted battles, played: a new game's world for a prologue's character starts at a slot and field
/// (<c>--start=character:slot:field</c>, for example <c>ashley:72:254</c>, Kalivos's hall) and its scripts run as the
/// game runs them, a second's wait then Cross on every message window, the default names confirmed. Every scripted
/// battle is fought through the battle screen's own controls (Fight on the first enemy, Cross on each result line); it
/// must be won, and the scripts must go on after it, until the player has control or the slot hands over. A fault, a
/// lost battle or no battle at all fails the check. Arguments: <c>--install-root=</c>, <c>--start=</c>; <c>--walk=x:z</c>
/// walks the leader straight toward that point (map units) whenever the player has control before the first battle;
/// <c>--warp=field:x:y:z</c> moves the leader to that field and place once the player first has control;
/// <c>--at=x:y:z</c> places the leader there (map units) when the start field gives no place; <c>--marker=record</c> only lists the fields whose markers place a record.
/// </summary>
public partial class BossContracts : Node
{
    private static readonly InputEventAction Cross = new() { Action = "ps_cross", Pressed = true }, StartButton = new() { Action = "ps_start", Pressed = true };
    private const long FrameLimit = 60L * 900;

    /// <summary>The actors the running animation-end tasks watch, with their frame bytes.</summary>
    private static string Watched(FieldHost host)
    {
        var overlay = host.World.Overlay;
        var parts = new List<string>();
        for (int record = 0; record < overlay.Tasks.Length; record++)
        {
            if (overlay.Tasks[record] == 0) continue;
            int id = overlay.RecordWords[record, 2];
            var actor = host.World.Actors.FirstOrDefault(a => a.Id == id);
            parts.Add($"task {overlay.Tasks[record]} record {record} param {id}" + (actor == null ? "" : $" actor frame {actor.AnimationByte21}/{actor.AnimationByte22}"));
        }
        return string.Join(", ", parts);
    }

    public override void _Ready() => CallDeferred(MethodName.Run);

    private async void Run()
    {
        try
        {
            var content = GetNode<RetailContent>("/root/RetailContent");
            if (!content.Installed) throw new InvalidOperationException(content.Failure);
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--marker=", StringComparison.Ordinal)) is { } marker)
            {
                // --marker=record prints the fields whose markers place that record.
                int wanted = int.Parse(marker["--marker=".Length..]);
                for (int field = 0; field < content.StageMap.Count; field++)
                {
                    FieldRoom room;
                    try { room = content.StageMap.Room(field); } catch (Exception) { continue; }
                    foreach (var m in room.Markers.Where(m => m.Record == wanted)) GD.Print($"MARKER: field {field} places record {wanted} at ({m.X}, {m.Y}, {m.Z})");
                }
                GetTree().Quit(0);
                return;
            }
            string spec = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--start=", StringComparison.Ordinal))?["--start=".Length..] ?? "ashley:72:254";
            var parts = spec.Split(':');
            var character = Enum.Parse<Protagonist>(parts[0], ignoreCase: true);
            var start = content.Prologues[(int)character] with { Slot = int.Parse(parts[1]), Field = int.Parse(parts[2]) };
            var scene = new FieldScene();
            AddChild(scene);
            var host = scene.Host;
            host.Manual = true;
            host.OutputSize = new Vector2I(640, 480);
            scene.Begin(start);
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--at=", StringComparison.Ordinal)) is { } placed)
            {
                var p = placed["--at=".Length..].Split(':').Select(int.Parse).ToArray();
                host.World.Leader.Position.Set(p[0] << 8, p[1] << 8, p[2] << 8);
            }
            host.PadOverride = FieldPad.None;
            // --warp=field:x:y:z: once the player first has control in the start slot, the leader is moved to that
            // field and place (the story's own way there is not walked).
            var warp = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--warp=", StringComparison.Ordinal))?["--warp=".Length..].Split(':').Select(int.Parse).ToArray();
            (int X, int Z)? walk = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--walk=", StringComparison.Ordinal)) is { } w
                ? (int.Parse(w["--walk=".Length..].Split(':')[0]), int.Parse(w.Split(':')[1])) : null;
            long awaiting = -1, naming = -1;
            int battles = 0, slotsAtBattle = 0;
            var slots = new List<int> { start.Slot };
            for (long i = 0; i < FrameLimit; i++)
            {
                if (scene.Battle is { } shown)
                {
                    BattleOutcome? outcome = null;
                    shown.Finished += result => outcome = result;
                    var state = shown.State;
                    int rounds = 0;
                    for (int frame = 0; frame < 60 * 600 && outcome == null; frame++)
                    {
                        if (shown.AwaitingCommand) { if (shown.Overlay.TargetName == null) rounds++; shown.Confirm(); }
                        else if (shown.AwaitingResult) shown.Confirm();
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    }
                    battles++;
                    GD.Print($"BOSS_BATTLE: {string.Join(", ", state.Enemies.Select(e => $"{e.Name} {e.Letter} ({e.Record.MaxHp} HP)"))}: {outcome?.ToString() ?? "not over"} after {rounds} rounds; "
                        + string.Join(", ", state.Party.Select(m => $"{m.Name} {m.Record.Hp}/{m.Record.MaxHp} HP, level {m.Record.Level + 1}")));
                    if (outcome != BattleOutcome.Victory) throw new InvalidOperationException($"the battle was not won ({outcome})");
                    slotsAtBattle = slots.Count;
                    continue;
                }
                host.Frame();
                scene.Driver.Advance();
                if (host.Slot is { } slot && slots[^1] != slot.Index) slots.Add(slot.Index);
                if (host.Fault != null) throw new InvalidOperationException($"fault at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}: {host.Fault.Message}");
                if (battles > 0 && (host.HasControl || slots.Count > slotsAtBattle))
                {
                    GD.Print($"BOSS_CONTRACTS_OK: {character} from slot {start.Slot} field {start.Field}: {battles} battle(s) won, then {(host.HasControl ? "control" : "a hand-over")} at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index} (slots {string.Join(" ", slots)})");
                    GetTree().Quit(0);
                    return;
                }
                if (host.HasControl && warp != null && battles == 0)
                {
                    GD.Print($"BOSS_WARP: control at frame {host.Frames} in field {scene.Room.Room?.Index}; to field {warp[0]} at ({warp[1]}, {warp[2]}, {warp[3]})");
                    host.Warp(warp[0], warp[1], warp[2], warp[3]);
                    warp = null;
                    continue;
                }
                if (host.HasControl && walk is { } to && slots[^1] == start.Slot)
                {
                    // Walk straight toward the given point (map units), the pad's sixteen directions.
                    var at = host.World.Leader.Position;
                    double angle = Math.Atan2(to.X - (at.X >> 8), to.Z - (at.Z >> 8)) * 16 / Math.Tau;
                    host.PadOverride = new FieldPad(((int)Math.Round(angle / 2) * 2 + 16) & 15, false, false);
                    continue;
                }
                host.PadOverride = FieldPad.None;
                if (host.HasControl) throw new InvalidOperationException($"the player has control at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index} before any battle");
                if (host.Messages.AwaitingButton) { if (awaiting < 0) awaiting = host.Frames; else if (host.Frames - awaiting >= 60) { host.Messages.Press(Cross); awaiting = -1; } }
                else awaiting = -1;
                if (scene.NameEntry.Shown && scene.NameEntry.Entry != null)
                {
                    if (naming < 0) naming = host.Frames;
                    else if (host.Frames - naming == 30) scene.NameEntry.Press(StartButton);
                    else if (host.Frames - naming == 60) { scene.NameEntry.Press(Cross); naming = -1; }
                }
            }
            throw new InvalidOperationException($"nothing happened in {FrameLimit} frames (slot {host.Slot?.Index}, field {scene.Room.Room?.Index}, {battles} battles; control withheld by: {host.ControlBlockers}; var[0..3] {host.World.Variables[0]} {host.World.Variables[1]} {host.World.Variables[2]} {host.World.Variables[3]}; tasks {string.Join(" ", host.World.Overlay.Tasks.Where(t => t != 0))}; var[63] {host.World.Variables[63]}; {Watched(host)}; leader at ({host.World.Leader.Position.X >> 8}, {host.World.Leader.Position.Y >> 8}, {host.World.Leader.Position.Z >> 8}))");
        }
        catch (Exception error)
        {
            GD.PrintErr("BOSS_CONTRACTS_FAILED: " + error.Message);
            GetTree().Quit(1);
        }
    }
}
