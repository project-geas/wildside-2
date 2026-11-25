// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Scenes.Field;
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// The Withered Ruins along the longplay's route from 4:38, driven with the pad: Ashley's prologue runs to where the
/// player takes control in field 7, then the leader walks (the pad only, toward each way out the footage takes) through
/// fields 7, 11, 10, 30, 31, 12 and 16. Each room change is checked against the footage: the way out the leader walks
/// into, the field and the point it enters at, the facing kept, the camera's angles, the slot, the actors the room
/// places, the music playing on, and the transition's timing (8 game frames darkening, 21 black, 8 brightening). The
/// player's own scenes on the way (talks, chests) are not started. Arguments: <c>--install-root=</c>;
/// <c>--capture=DIR</c> (on a rendering display) saves each room as it is entered, once it has brightened.
/// </summary>
public partial class FieldRouteContracts : Node
{
    /// <summary>
    /// One room change of the route: the way out (a touch record of the room the leader is in) and where the footage
    /// shows the leader next. <paramref name="Footage"/> is the longplay second the picture starts to darken.
    /// </summary>
    private readonly record struct Leg(int Exit, int Field, int X, int Y, int Z, double Footage, string Room);

    /// <summary>The longplay's route from 4:38 (see the class remarks); rooms named as the footage shows them.</summary>
    private static readonly Leg[] Route =
    {
        new(4, 11, 64, 0, 48, 303.77, "the east door's dead end: a Musketeer, two braziers by the door"),
        new(5, 7, 512, 0, 176, 314.00, "back to the entrance hall at the east door"),
        new(2, 10, 256, 0, 48, 319.10, "the west door's room: the Gimel Coin chest and a Musketeer"),
        new(54, 30, 32, 0, 48, 338.43, "the corridor from the west room's corner, with the stairs up"),
        new(51, 7, 32, -96, 272, 343.43, "the entrance hall's upper walkway, west end"),
        new(52, 31, 32, 0, 48, 362.63, "the Mini Carrot chest room off the walkway's east end"),
        new(53, 7, 544, -96, 272, 368.87, "back on the walkway's east end"),
        new(50, 30, 224, -96, 48, 378.27, "down the corridor's stairs"),
        new(55, 10, 32, 0, 80, 383.87, "back in the west room"),
        new(3, 7, 64, 0, 176, 388.00, "back in the entrance hall at the west door"),
        new(6, 12, 320, -96, 48, 394.77, "the long hall north of the entrance, Musketeers on watch"),
        new(9, 16, 64, -96, 64, 417.90, "the Heal Berry room east of the long hall's end"),
        new(10, 12, 592, -96, 560, 428.33, "back at the long hall's north end"),
    };

    private string _capture = "";
    private int _checks;

    public override void _Ready()
    {
        foreach (string argument in OS.GetCmdlineUserArgs())
            if (argument.StartsWith("--capture=", StringComparison.Ordinal)) _capture = argument["--capture=".Length..];
        CallDeferred(MethodName.Run);
    }

    private void Expect(bool condition, string what)
    {
        _checks++;
        if (!condition) throw new InvalidOperationException(what);
    }

    private async void Run()
    {
        try
        {
            var content = GetNode<RetailContent>("/root/RetailContent");
            if (!content.Installed) throw new InvalidOperationException(content.Failure);
            var scene = new FieldScene();
            AddChild(scene);
            var host = scene.Host;
            host.Manual = true;
            BattleRequest? battle = null;
            host.BattleRequested += request => battle ??= request;
            scene.Begin(content.Prologues[(int)Protagonist.Ashley]);
            FieldControlContracts.ToControl(scene);
            Expect(host.Slot.Index == 23 && scene.Room.Room!.Index == 7, "control starts in slot 23 on field 7");
            await Save(host, "route_00_field7");
            int leg = 0;
            foreach (var step in Route)
            {
                leg++;
                int from = scene.Room.Room!.Index;
                var exit = scene.Room.Room.Markers.First(marker => marker.Record == step.Exit);
                Expect(host.Slot.Records[step.Exit].Trigger == EventTrigger.Touch, $"record {step.Exit} of field {from} is a touch area");
                int music = scene.Sound.MusicHandle;
                bool playing = scene.Driver.Playing(music); long ticks = scene.Driver.Ticks;
                var change = WalkTo(scene, exit, step.Exit, ref battle);
                var room = scene.Room.Room!;
                var leader = host.World.Leader;
                var at = (leader.Position.X >> 8, leader.Position.Y >> 8, leader.Position.Z >> 8);
                var camera = host.World.Camera;
                var actors = host.World.Actors.Where(actor => !ReferenceEquals(actor, leader)).Select(actor => $"{actor.Id}@({actor.Position.X >> 8},{actor.Position.Z >> 8})");
                GD.Print($"ROUTE_ROOM: {leg} field {from} -> {room.Index} by record {step.Exit} (footage {step.Footage:0.00} s, {step.Room}): " +
                    $"walked {change.Walked} game frames, darkened {change.Darken}, black {change.Black}, brightened {change.Brighten}; " +
                    $"leader at {at} facing {leader.Facing.Direction}, camera pitch {camera.PitchApplied} yaw {camera.YawApplied} distance {camera.DistanceApplied}; actors [{string.Join(", ", actors)}]; " +
                    $"music handle {scene.Sound.MusicHandle} (was {music}) playing {scene.Driver.Playing(scene.Sound.MusicHandle)}");
                Expect(host.Slot.Index == 23, $"leg {leg}: slot 23 runs on ({host.Slot.Index})");
                Expect(room.Index == step.Field, $"leg {leg}: record {step.Exit} leads to field {step.Field} (entered {room.Index})");
                Expect(at.Item1 == step.X && at.Item3 == step.Z && Math.Abs(at.Item2 - step.Y) <= 16, $"leg {leg}: the leader enters at ({step.X}, {step.Y}, {step.Z}) ({at})");
                Expect(leader.Facing.Direction == change.Facing, $"leg {leg}: the leader keeps the facing it walked out with ({change.Facing}, now {leader.Facing.Direction})");
                Expect(change.Darken == 8 && change.Black == FieldHost.TransitionHoldFrames + 1 && change.Brighten == 8,
                    $"leg {leg}: the screen darkens in 8 game frames, stays black 21 and brightens in 8, as in the footage ({change.Darken}, {change.Black}, {change.Brighten})");
                Expect(camera.PitchApplied == 512 && camera.YawApplied == 0 && camera.DistanceApplied == 512, $"leg {leg}: the room is seen from pitch 512, yaw 0, distance 512");
                Expect(camera.FocusApplied.X == leader.Position.X && camera.FocusApplied.Z == leader.Position.Z, $"leg {leg}: the camera is on the leader");
                Expect(scene.Actors.Shown(leader), $"leg {leg}: the leader is shown");
                Expect(music >= 0 && scene.Sound.MusicHandle == music && scene.Driver.Playing(music), $"leg {leg}: the ruins theme plays on through the change (handle {music}, playing {playing} at {ticks} ticks; now {scene.Sound.MusicHandle} at {scene.Driver.Ticks}, current entry {scene.Sound.MusicEntry}, driver failure '{scene.Driver.Failure}')");
                Expect(host.HasControl && host.Fault == null, $"leg {leg}: the player has control in field {room.Index}");
                foreach (var marker in room.Markers)
                {
                    var record = host.Slot.Records[marker.Record];
                    if ((record.Kind & 0x40) != 0 && record.Model >= 0)
                        Expect(host.World.Actors.Any(actor => actor.Id == marker.Record && scene.Actors.Shown(actor)), $"leg {leg}: record {marker.Record}'s actor stands at its marker in field {room.Index}");
                }
                await Save(host, $"route_{leg:00}_field{room.Index}");
            }
            var encounters = host.World.Encounters;
            GD.Print($"ROUTE_ENCOUNTERS: {encounters.Checks} encounter checks on the way (fields 12 and 16), {encounters.Hits} hits; the footage shows no \"!\" before 528.9 s");
            Expect(encounters.Hits == 0 && host.Battle == null, "no encounter on the footage's route");
            var pit = scene.Room.Room!.Collision!.Ground(320, -96, 600, 128, out ushort pitFloor);
            Expect(scene.Room.Room.Index == 12 && pit == 0 && pitFloor == LeaderMovement.FallOutFace, $"the long hall's pit floor lies at 0, 96 below the hall, an untextured face ({pit}, attribute 0x{pitFloor:x})");
            await Fall(scene, () => battle);
            await WakeUp(scene);
            GD.Print($"ROUTE_CONTRACTS_OK: {_checks} checks; {Route.Length} room changes by the pad from field 7 along the footage's route (fields {string.Join(" ", Route.Select(step => step.Field))}), the fall into field 13");
            GetTree().Quit(0);
        }
        catch (Exception error)
        {
            GD.PrintErr("ROUTE_CONTRACTS_FAILED: " + error);
            GetTree().Quit(1);
        }
    }

    /// <summary>
    /// The fall into field 13 (footage 436.77–440.3 s): the leader walks by the pad through the gap in the pit's 16-unit rim north of Musketeer 67 (x 288–352)
    /// (past Musketeer 67), then up the screen into the pit. Checked against the footage and the executable's rules: the
    /// leader falls without the "oops" (the pit's floor is an untextured face), flailing; the screen starts to darken on
    /// the fall's 15th frame (footage: 14 frames after the flail) and the room restarts 16 frames later (footage: black
    /// 16 frames after the darkening began); slot 23's init then runs entry 8 (flag 966, var[12] = 12), which enters
    /// field 13 on the black screen, puts Ashley 256 units above its floor, brightens the screen in 16 frames (footage
    /// 439.77–440.27 s) and lets her drop onto the floor; the player has control once she has landed.
    /// </summary>
    private async System.Threading.Tasks.Task Fall(FieldScene scene, Func<BattleRequest?> battle)
    {
        var host = scene.Host;
        var state = host.World.LeaderState;
        var approach = new RoomMarker(320, -96, 528, -1);
        var path = Path(scene, approach, -1);
        int next = 0, frame = 0, walked = 0, fell = -1, fadeAt = -1, restartAt = -1, field13At = -1, brightAt = -1, landedAt = -1, controlAt = -1;
        int pose = -1, landedY = 0, brightStep = -1;
        bool flailed = false, oops = false, entry8 = false, pushing = false;
        void Restarted(int field) { if (restartAt < 0) restartAt = frame; }
        void Loaded(int field) { if (field == 13 && field13At < 0) field13At = frame; }
        host.FellOut += Restarted;
        host.FieldLoaded += Loaded;
        try
        {
            for (; frame < 30 * 60; frame++)
            {
                var pad = FieldPad.None;
                if (fell < 0 && host.HasControl)
                {
                    var at = host.World.Leader.Position;
                    int lx = at.X >> 8, lz = at.Z >> 8;
                    while (next < path.Count - 1 && Math.Abs(path[next].X - lx) <= 4 && Math.Abs(path[next].Z - lz) <= 4) next++;
                    pushing |= next >= path.Count - 1 && Math.Abs(path[^1].X - lx) <= 8 && Math.Abs(path[^1].Z - lz) <= 8;
                    if (pushing) pad = new FieldPad(0, false, false);
                    else
                    {
                        var (tx, tz) = path[next];
                        double angle = Math.Atan2(tx - lx, tz - lz) * 16 / Math.Tau;
                        pad = new FieldPad(((int)Math.Round(angle / 2) * 2 + 16) & 15, false, false);
                    }
                    walked++;
                }
                host.PadOverride = pad;
                for (int half = 0; half < 2; half++)
                {
                    host.Frame();
                    scene.Driver.Advance();
                    if (host.Fault != null) throw new InvalidOperationException($"the field faulted in field {scene.Room.Room!.Index}: {host.Fault.Message}");
                    if (battle() is { } request) throw new InvalidOperationException($"ROUTE_STOP: a battle was requested ({request}); there is no battle system yet");
                    if (host.Battle is { } stopped) throw new InvalidOperationException($"BATTLE_STOP: an encounter on the way to the pit, which the footage does not show: {stopped.Description}");
                }
                oops |= state.Oops != 0;
                if (fell < 0 && state.Air != 0) fell = frame;
                if (fell >= 0 && restartAt < 0 && scene.Actors.Showing(host.World.Leader) is { } shown)
                {
                    pose = shown.Sequence;
                    flailed |= shown.Sequence is >= FieldActors.LeaderFlail and < FieldActors.LeaderFlail + 5;
                }
                if (fadeAt < 0 && fell >= 0 && host.FadeCommand is { Blend: ScreenBlend.Subtract, Step: 8 }) fadeAt = frame;
                entry8 |= host.World.Flags[982] != 0;
                if (field13At >= 0 && brightAt < 0 && host.FadeColour is not { Red: 255 }) { brightAt = frame; brightStep = host.FadeCommand?.Step ?? 0; }
                if (field13At >= 0 && landedAt < 0 && state.Air == LeaderMovement.Landed) { landedAt = frame; landedY = host.World.Leader.Position.Y >> 8; }
                if (landedAt >= 0 && host.HasControl) { controlAt = frame; break; }
            }
        }
        finally
        {
            host.FellOut -= Restarted;
            host.FieldLoaded -= Loaded;
            host.PadOverride = null;
        }
        var leader = host.World.Leader.Position;
        GD.Print($"ROUTE_FALL: walked {walked} game frames to the pit's edge; the fall began at frame {fell} (oops {oops}), pose {pose} (flailing {flailed}); " +
            $"darkening from {fadeAt} ({fadeAt - fell} after; footage 14), restart at {restartAt} ({restartAt - fadeAt} after; footage 16); field 13 at {field13At}, " +
            $"brightening from {brightAt} ({brightAt - restartAt} black; footage 60, two disc reads), landed at {landedAt} on y {landedY} ({landedAt - brightAt} after the brightening began; footage about 12), " +
            $"control at {controlAt}; leader at ({leader.X >> 8}, {leader.Y >> 8}, {leader.Z >> 8}) in field {scene.Room.Room!.Index}");
        Expect(fell >= 0 && !oops, "the leader walks into the pit and falls without the oops (its floor is an untextured face)");
        Expect(flailed, "the leader flails as it falls (its set's 51..55)");
        Expect(fadeAt - fell == LeaderMovement.FallOutFadeFrame + 1, "the screen starts to darken on the fall's 15th frame (footage: 14–15 frames after the flail)");
        Expect(restartAt - fadeAt == 16, "the room restarts once the darkening is half done, 16 frames on (footage: black 16 frames after it began)");
        Expect(entry8, "the restart's init script runs entry 8 (flag 966 in field 12), which sets flag 982");
        Expect(field13At >= restartAt && scene.Room.Room!.Index == 13 && host.Slot.Index == 23, "entry 8 enters field 13");
        Expect(brightAt > field13At && brightStep == 16, $"field 13 brightens by 16 a frame (footage 439.77–440.27 s; step {brightStep})");
        Expect(landedAt > brightAt && landedY == -32, $"Ashley drops onto the floor at -32 as the screen brightens ({landedY})");
        Expect(controlAt > landedAt && host.World.Flags[982] == 0 && host.World.Flags[966] != 0, "the player has control in field 13 once she has landed");
        await Save(host, "route_fall_field13");
    }

    /// <summary>
    /// The random encounters where the route stops (field 12, stage 60): the leader walks the hall's north end west and
    /// east by the pad until a check finds an encounter. The "!" holds the leader, its battle starts two game frames later
    /// (red, forced) or thirty (white, cancellable), and the battle stops the field with a formation of field 12's record
    /// (FIELD_BATTLE). The footage's first battle is of this kind: a red "!" and one Kobold, in a later room (528.9 s).
    /// </summary>
    private void Encounter(FieldScene scene)
    {
        var host = scene.Host;
        var encounters = host.World.Encounters;
        var record = scene.Room.Room!.Encounters.RecordFor(false)!;
        Expect(record.Active && record.Stage == 60 && record.Chance == 8, $"field 12's encounters: stage 60, chance 8% ({record.Stage}, {record.Chance})");
        int checks = encounters.Checks;
        long sign = -1;
        (int X, int Z) held = default;
        for (int frame = 0; frame < 60 * 600 && host.Battle == null; frame++)
        {
            host.PadOverride = sign < 0 ? new FieldPad(frame % 118 < 60 ? 12 : 4, false, false) : FieldPad.None;  // west 120 units, east 116, clear of the way out east (record 9)
            host.Frame();
            scene.Driver.Advance();
            if (host.Fault != null) throw new InvalidOperationException($"the field faulted: {host.Fault.Message}");
            if (sign < 0 && encounters.Sign != EncounterSign.None) { sign = host.Frames; held = (host.World.Leader.Position.X, host.World.Leader.Position.Z); }
            else if (sign >= 0 && host.Battle == null)
                Expect(!host.HasControl && (host.World.Leader.Position.X, host.World.Leader.Position.Z) == held, "the \"!\" holds the leader");
        }
        host.PadOverride = null;
        var battle = host.Battle ?? throw new InvalidOperationException($"no encounter in field 12 after {encounters.Checks - checks} more checks");
        var chosen = battle.Random ?? throw new InvalidOperationException("the battle is not a random encounter");
        Expect(battle.Field == 12 && battle.Stage == 60 && battle.Scripted == null, $"the battle is field 12's, on stage 60 ({battle.Field}, {battle.Stage})");
        Expect(record.Groups[chosen.Group].Formations[chosen.Slot] == battle.Formation.Number && battle.Formation.Number is >= 50 and <= 52,
            $"its formation is slot {chosen.Slot} of group {chosen.Group} of field 12's record ({battle.Formation.Number})");
        Expect(chosen.Sign == (chosen.Group == 1 ? EncounterSign.Cancellable : EncounterSign.Forced),
            "the sign: group 1 may be cancelled; group 0's level-10 formations may not, at the party's level");
        long shown = host.Frames - sign, expected = 2 * (chosen.Sign == EncounterSign.Forced ? 2 : EncounterState.CancelFrames);
        Expect(Math.Abs(shown - expected) <= 1, $"the \"!\" shows {expected / 2} game frames before the battle ({shown} frames at 60 Hz)");
        string name = scene.GetNode<RetailContent>("/root/RetailContent").EnemyName(battle.Formation.First);
        Expect(!name.StartsWith("unit ", StringComparison.Ordinal) && battle.Description.Contains($"× {name} (unit {battle.Formation.First})"), $"the stop names the enemies ({name})");
        long stopped = host.Frames;
        host.Frame(); host.Frame();
        Expect(host.Frames == stopped, "the field stops at the battle");
        GD.Print($"BATTLE_STOP: {battle.Description} (after {encounters.Checks - checks} more checks; the \"!\" {shown} frames at 60 Hz)");
    }

    /// <summary>
    /// Field 13's fallen Musketeer (record 68, entry 68; footage 440.3–492 s): the leader walks up to him by the pad and
    /// presses Cross; the scene runs with every window answered after a second.
    /// </summary>
    private async System.Threading.Tasks.Task WakeUp(FieldScene scene)
    {
        var host = scene.Host;
        var world = host.World;
        var musketeer = world.Actors.FirstOrDefault(actor => actor.Id == 68 && !ReferenceEquals(actor, world.Leader))
            ?? throw new InvalidOperationException("field 13 has no actor of record 68");
        int start = host.Frames is var f ? (int)f : 0;
        for (int i = 0; i < 300 && host.LastTalk is not (68, _); i++)
        {
            var at = world.Leader.Position;
            int dx = (musketeer.Position.X - at.X) >> 8, dz = (musketeer.Position.Z - at.Z) >> 8;
            int direction = ((int)Math.Round(Math.Atan2(dx, dz) * 8 / Math.Tau) * 2 + 16) & 15;
            bool near = dx * dx + dz * dz <= 28 * 28;
            FieldControlContracts.Walk(host, new FieldPad(direction, false, near && i % 2 == 1), 1);
        }
        Expect(host.LastTalk is (68, _), $"Cross by the fallen Musketeer starts his talk (record 68; {host.LastTalk})");
        long talked = host.Frames;
        var shown = FieldControlContracts.Converse(host, 0);
        foreach (var (frame, message) in shown) GD.Print($"ROUTE_SCENE 68: +{(frame - talked) / 60.0:0.00} s: {FieldControlContracts.Plain(message)}");
        GD.Print($"ROUTE_SCENE 68: control at +{(host.Frames - talked) / 60.0:0.00} s; fault {host.Fault?.Message}");
        await Save(host, "route_wake_up");
    }

    /// <summary>What one room change took, in game frames, and the facing the leader walked out with.</summary>
    private readonly record struct Change(int Walked, int Darken, int Black, int Brighten, int Facing);

    /// <summary>
    /// Walks the leader by the pad into <paramref name="exit"/>'s area, along the shortest way over the room's ground
    /// (a 16-unit grid, steps the collision allows, kept off the walls and the other touch areas), answering any window
    /// after a second, until the field has changed and the player has control again. A battle request ends the route.
    /// </summary>
    private Change WalkTo(FieldScene scene, RoomMarker exit, int record, ref BattleRequest? battle)
    {
        var host = scene.Host;
        var room = scene.Room.Room!;
        var path = Path(scene, exit, record);
        int next = 0, walked = 0, darken = 0, black = 0, brighten = 0, facing = -1, field = room.Index;
        long awaiting = -1;
        bool loaded = false;
        void Loaded(int _) => loaded = true;
        host.FieldLoaded += Loaded;
        try
        {
            for (int frame = 0; frame < 60 * 120; frame++)
            {
                var pad = FieldPad.None;
                if (!host.Transitioning && !loaded && host.HasControl)
                {
                    var at = host.World.Leader.Position;
                    int lx = at.X >> 8, lz = at.Z >> 8;
                    // A waypoint counts as reached within a step (4 units), so the leader does not cut a corner onto a wall top it cannot
                    // leave (field 30's stair balustrade, 16 above the walkway, and a floor 32 below it: a drop).
                    while (next < path.Count - 1 && Math.Abs(path[next].X - lx) <= 4 && Math.Abs(path[next].Z - lz) <= 4) next++;
                    var (tx, tz) = path[next];
                    double angle = Math.Atan2(tx - lx, tz - lz) * 16 / Math.Tau;
                    int direction = ((int)Math.Round(angle / 2) * 2 + 16 + ((host.World.Camera.YawApplied + 128) >> 8)) & 15;
                    pad = new FieldPad(direction, false, false);
                    walked++;
                }
                host.PadOverride = pad;
                for (int half = 0; half < 2; half++)
                {
                    host.Frame();
                    scene.Driver.Advance();  // the sound driver keeps time with the game
                    if (host.Fault != null) throw new InvalidOperationException($"the field faulted in field {room.Index}: {host.Fault.Message}");
                    if (battle is { } request)
                        throw new InvalidOperationException($"ROUTE_STOP: a battle was requested ({request}) in field {scene.Room.Room!.Index} at frame {host.Frames}; there is no battle system yet");
                    if (host.Messages.AwaitingButton) { if (awaiting < 0) awaiting = host.Frames; else if (host.Frames - awaiting >= 60) { host.Messages.Press(new InputEventAction { Action = "ps_cross", Pressed = true }); awaiting = -1; } }
                    else awaiting = -1;
                }
                if (host.Transitioning)
                {
                    if (facing < 0) facing = host.World.Leader.Facing.Direction;
                    if (host.TransitionLevel == 255) black++;
                    else if (!loaded) darken++;
                    else brighten++;
                }
                else if (loaded)
                {
                    if (brighten > 0) brighten++;  // the frame the overlay went
                    if (host.HasControl) return new Change(walked, darken + 1, black, brighten, facing);
                }
                else if (walked > 400)
                    throw new InvalidOperationException($"the leader did not reach record {record}'s area in field {field} (at {host.World.Leader.Position.X >> 8}, {host.World.Leader.Position.Y >> 8}, {host.World.Leader.Position.Z >> 8}, {host.Movement.Blocked}; last touch {host.LastTouch}; path {string.Join(" ", path)})");
            }
            throw new InvalidOperationException($"the change from field {field} by record {record} did not end");
        }
        finally
        {
            host.FieldLoaded -= Loaded;
            host.PadOverride = null;
        }
    }

    /// <summary>The way to <paramref name="exit"/> over the room's ground on a 16-unit grid, from the leader.</summary>
    private static List<(int X, int Z)> Path(FieldScene scene, RoomMarker exit, int record)
    {
        var host = scene.Host;
        var room = scene.Room.Room!;
        var collision = room.Collision!;
        var at = host.World.Leader.Position;
        var start = ((at.X >> 8) / 16 * 16, at.Y >> 8, (at.Z >> 8) / 16 * 16);
        var avoid = room.Markers.Where(marker => marker.Record != record && marker.Record < host.Slot.Records.Length && host.Slot.Records[marker.Record].Trigger == EventTrigger.Touch).ToList();
        var cost = new Dictionary<(int, int), int> { [(start.Item1, start.Item3)] = 0 };
        var from = new Dictionary<(int, int), (int, int)>();
        var queue = new PriorityQueue<(int X, int Y, int Z), int>();
        queue.Enqueue(start, 0);
        (int, int)? goal = null;
        while (queue.TryDequeue(out var cell, out int spent))
        {
            if (spent > cost[(cell.X, cell.Z)]) continue;
            if (Math.Abs(cell.X - exit.X) < 16 && Math.Abs(cell.Z - exit.Z) < 16) { goal = (cell.X, cell.Z); break; }
            foreach (var (dx, dz, direction) in new[] { (16, 0, 4), (-16, 0, 12), (0, 16, 0), (0, -16, 8), (16, 16, 2), (16, -16, 6), (-16, 16, 14), (-16, -16, 10) })
            {
                int nx = cell.X + dx, nz = cell.Z + dz;
                // The step is one the leader can walk: the movement's own rules from cell to cell.
                var walker = new LeaderMovement { Facing = direction };
                int wx = cell.X << 8, wy = cell.Y << 8, wz = cell.Z << 8;
                for (int i = 0; i < 8 && (Math.Abs((wx >> 8) - nx) > 2 || Math.Abs((wz >> 8) - nz) > 2); i++)
                    if (!walker.Step(ref wx, ref wy, ref wz, new FieldPad(direction, false, false), 0, collision, null)) break;
                if (Math.Abs((wx >> 8) - nx) > 2 || Math.Abs((wz >> 8) - nz) > 2) continue;
                int ny = wy >> 8;
                // Away from walls (cells around without ground within reach) and the other touch areas.
                int open = 0;
                for (int ox = -16; ox <= 16; ox += 16)
                    for (int oz = -16; oz <= 16; oz += 16)
                        if (collision.Ground(nx + ox, ny, nz + oz, RoomCollision.MoveReach) is int g && Math.Abs(g - ny) <= RoomCollision.MoveReach) open++;
                int step = (dx != 0 && dz != 0 ? 23 : 16) + (9 - open) * 24;
                if (avoid.Any(marker => Math.Abs(marker.X - nx) < FieldHost.TouchReach + 16 && Math.Abs(marker.Z - nz) < FieldHost.TouchReach + 16)) step += 400;
                int total = spent + step;
                if (cost.TryGetValue((nx, nz), out int previous) && previous <= total) continue;
                cost[(nx, nz)] = total;
                from[(nx, nz)] = (cell.X, cell.Z);
                queue.Enqueue((nx, ny, nz), total);
            }
        }
        if (goal is not { } end) throw new InvalidOperationException($"no way over the ground of field {room.Index} from {start} to record {record} at ({exit.X}, {exit.Z})");
        var path = new List<(int X, int Z)> { (exit.X, exit.Z) };
        for (var cell = end; from.ContainsKey(cell); cell = from[cell]) path.Insert(0, cell);
        return path;
    }

    private async System.Threading.Tasks.Task Save(FieldHost host, string name)
    {
        if (_capture.Length == 0) return;
        System.IO.Directory.CreateDirectory(_capture);
        for (int i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = host.Screen.GetTexture().GetImage();
        image.Convert(Image.Format.Rgba8);
        string path = System.IO.Path.Combine(_capture, name + ".png");
        image.SavePng(path);
        GD.Print($"ROUTE_CAPTURE_OK: {path} at frame {host.Frames}");
    }
}
