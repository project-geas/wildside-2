// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Formats;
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
/// player's talks on the way are not started; field 31's chest is opened, as the footage does (<see cref="OpenChest"/>). Arguments: <c>--install-root=</c>;
/// <c>--capture=DIR</c> (on a rendering display) saves each room as it is entered, once it has brightened;
/// <c>--trace-camera</c> prints the camera's own history through the wake-up scene, frame by frame (ROUTE_WAKE_CAM).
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
    private bool _traceCamera;
    private int _checks;

    /// <summary>
    /// The Withered Ruins' theme as the field's music command: 0x1D 0x040000, track 0 of the field's music entry (entry 9,
    /// which slot 70 +0x1E0F loads before the ruins), the command slot 23's entry 0 begins with.
    /// </summary>
    private const int RuinsTheme = 0x040000;

    public override void _Ready()
    {
        foreach (string argument in OS.GetCmdlineUserArgs())
        {
            if (argument.StartsWith("--capture=", StringComparison.Ordinal)) _capture = argument["--capture=".Length..];
            if (argument == "--trace-camera") _traceCamera = true;
        }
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
            host.OutputSize = new Vector2I(640, 480);  // the pixel checks compare the original 640 by 480 picture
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
                int theme = scene.Sound.MusicCommand;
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
                    $"music handle {scene.Sound.MusicHandle} (was {music}) command 0x{scene.Sound.MusicCommand:X} (was 0x{theme:X}) playing {scene.Driver.Playing(scene.Sound.MusicHandle)}, peak {change.Peak}");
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
                Expect(theme == RuinsTheme && scene.Sound.MusicCommand == RuinsTheme,
                    $"leg {leg}: the music that plays on is the ruins theme, 0x1D 0x{RuinsTheme:X} (was 0x{theme:X}, now 0x{scene.Sound.MusicCommand:X}; entry {scene.Sound.MusicEntry})");
                Expect(change.Peak > 1000, $"leg {leg}: the theme is audible through the change (peak {change.Peak})");
                Expect(host.HasControl && host.Fault == null, $"leg {leg}: the player has control in field {room.Index}");
                foreach (var marker in room.Markers)
                {
                    var record = host.Slot.Records[marker.Record];
                    if ((record.Kind & 0x40) != 0 && record.Model >= 0)
                        Expect(host.World.Actors.Any(actor => actor.Id == marker.Record && scene.Actors.Shown(actor)), $"leg {leg}: record {marker.Record}'s actor stands at its marker in field {room.Index}");
                }
                await Save(host, $"route_{leg:00}_field{room.Index}");
                if (room.Index == 31 && _capture.Length > 0) await CheckObjectPixels(scene);
                if (room.Index == 31) await OpenChest(scene);
            }
            var encounters = host.World.Encounters;
            GD.Print($"ROUTE_ENCOUNTERS: {encounters.Checks} encounter checks on the way (fields 12 and 16), {encounters.Hits} hits; the footage shows no \"!\" before 528.9 s");
            Expect(encounters.Hits == 0 && host.Battle == null, "no encounter on the footage's route");
            var pit = scene.Room.Room!.Collision!.Ground(320, -96, 600, 128, out ushort pitFloor);
            Expect(scene.Room.Room.Index == 12 && pit == 0 && pitFloor == LeaderMovement.FallOutFace, $"the long hall's pit floor lies at 0, 96 below the hall, an untextured face ({pit}, attribute 0x{pitFloor:x})");
            await Fall(scene, () => battle);
            await WakeUp(scene);
            // The pillar's decorative band is a textured primitive of field 13 (the footage's braid at the screen's
            // rows 68-70). Which tile is on it is only answerable from the room's own pages, so name them here
            // rather than guess from the picture.
            var bands = scene.Room.Room!.Mesh!.Primitives.Where(p => p.Textured)
                .GroupBy(p => (p.TexturePage, p.Clut))
                .Select(g =>
                {
                    var high = g.SelectMany(p => p.Indices.Select(i => scene.Room.Room!.Mesh.Vertices[i])).ToList();
                    return $"page 0x{g.Key.TexturePage:x} clut 0x{g.Key.Clut:x} x{g.Count()} y {high.Min(v => v.Y)}..{high.Max(v => v.Y)} " +
                        $"z {high.Min(v => v.Z)}..{high.Max(v => v.Z)}";
                })
                .ToArray();
            GD.Print($"ROUTE_BAND: field {scene.Room.Room.Index} has {scene.Room.Room.Mesh.Primitives.Count} primitives, " +
                $"{scene.Room.Room.Mesh.Primitives.Count(p => p.Textured)} textured over {bands.Length} page/colour tables: {string.Join(", ", bands)}");
            await LedgeAndGate(scene, () => battle);
            ChestAndOnward(scene, () => battle);
            await Save(host, "route_encounter_sign");
            // The battle the encounter started takes the screen: its stage with the party and the formation's enemies.
            var shown = scene.Battle ?? throw new InvalidOperationException("the battle screen did not open");
            Expect(shown.StageIndex == host.Battle!.Stage && shown.UnitCount == 1 + host.Battle.Formation.Enemies.Sum(e => e.Count),
                $"the battle screen shows stage {host.Battle.Stage} with Ashley and the formation's enemies ({shown.StageIndex}, {shown.UnitCount} units)");
            // The battle's picture lives in a SubViewport: without a rendering device (a plain --headless run)
            // its texture is null, and the steps that read it are skipped (the check runs on a display).
            var screen = shown.GetViewport().GetTexture();
            bool hasPicture = screen is not null;
            if (!hasPicture) GD.Print("ROUTE_PICTURE_SKIPPED: the battle's picture needs a rendering device (run the check on a display)");
            if (_capture.Length > 0 && hasPicture)
            {
                int key = shown.Key;
                // The field's half of the transition: the field's picture breaks into pieces that fly apart
                // and fade (the footage: 529.0-531.4 s). The capture is taken as the footage shows it at
                // 529.6 s (the battle's opening 0.6 s in), when a third of the picture is left.
                for (int frame = 0; frame < 600 && shown.Opening && shown.OpeningTime < 0.6; frame++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                var pieces = shown.GetViewport().GetTexture().GetImage();
                if (shown.GetViewport().UseHdr2D)
                {
                    pieces.Convert(Image.Format.Rgbaf);
                    for (int y = 0; y < pieces.GetHeight(); y++)
                        for (int x = 0; x < pieces.GetWidth(); x++) pieces.SetPixel(x, y, pieces.GetPixel(x, y).LinearToSrgb());
                }
                pieces.Convert(Image.Format.Rgba8);
                pieces.SavePng(System.IO.Path.Combine(_capture, "route_battle_shatter.png"));
                // The battle's opening: the field's picture shatters away (the footage: 529.0-531.4 s),
                // the screen is black until 532.35 s and the picture comes in as a band over the stage's
                // floor, whole at 532.95 s. The capture is taken while the band grows, at the moment the
                // footage shows it at 532.55 s (the battle's opening 3.55 s in): a band about a third of the
                // picture's height, its middle on the picture's middle line.
                for (int frame = 0; frame < 600 && shown.Opening && shown.OpeningTime < 3.55; frame++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                var band = shown.GetViewport().GetTexture().GetImage();
                if (shown.GetViewport().UseHdr2D)
                {
                    band.Convert(Image.Format.Rgbaf);
                    for (int y = 0; y < band.GetHeight(); y++)
                        for (int x = 0; x < band.GetWidth(); x++) band.SetPixel(x, y, band.GetPixel(x, y).LinearToSrgb());
                }
                band.Convert(Image.Format.Rgba8);
                band.SavePng(System.IO.Path.Combine(_capture, "route_battle_opening.png"));
                for (int i = 0; i < 20; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Expect(shown.Key > key, $"the battle's units move through their motion's keys ({key} to {shown.Key})");
                // The whole window: the 3D picture at the window's size and the command window over it.
                var picture = shown.GetViewport().GetTexture().GetImage();
                if (shown.GetViewport().UseHdr2D)
                {
                    picture.Convert(Image.Format.Rgbaf);
                    for (int y = 0; y < picture.GetHeight(); y++)
                        for (int x = 0; x < picture.GetWidth(); x++) picture.SetPixel(x, y, picture.GetPixel(x, y).LinearToSrgb());
                }
                picture.Convert(Image.Format.Rgba8);
                picture.SavePng(System.IO.Path.Combine(_capture, $"route_battle_{picture.GetWidth()}x{picture.GetHeight()}.png"));
                Expect(shown.Picture.GetWidth() == shown.GetWindow().Size.X, $"the battle's 3D picture is rendered at the window's width ({shown.Picture.GetWidth()} for {shown.GetWindow().Size.X})");
                // The battle's picture is drawn on the original 320 by 224 screen and stretched to the window's lines,
                // as the field's picture is: the footage's arena stands 8% taller than a 240-line draw of the same
                // camera, and with the picture drawn on 224 lines the residual is 1.02.
                Expect(shown.Picture.GetHeight() * 15 == shown.GetWindow().Size.Y * 14, $"the battle's 3D picture is drawn on 224 lines and stretched to the window's ({shown.Picture.GetHeight()} for {shown.GetWindow().Size.Y})");
            }
            // The PlayStation draws into 15 bits a channel, so every colour the retail's 3D holds is a five-bit colour:
            // a fifth of the range, shown as 255 / 31 of it. Our rooms are drawn into the same grid, which is what the
            // footage's rooms show: the footage's brown (71, 48, 23) is our (65, 41, 16) with the video's own gain of
            // about 0.9 (the footage's white text peaks at 223 of our 255), and with the floor in place the field's
            // checkpoints' mean SSIM against the footage rose from 0.7496 to 0.7736.
            // The battle's 3D picture is the SubViewport's own texture, the one drawn into the five-bit grid. The
            // window over it (the command window and the rest of the bottom screen) is the disc's own four-bit dither,
            // which is not on that grid, so it is the picture itself that is measured and not the whole window.
            var stage = shown.Picture?.GetImage();
            if (stage is not null)
            {
                if (stage.GetFormat() == Image.Format.Rgbaf)
                    for (int y = 0; y < stage.GetHeight(); y++)
                        for (int x = 0; x < stage.GetWidth(); x++) stage.SetPixel(x, y, stage.GetPixel(x, y).LinearToSrgb());
                stage.Convert(Image.Format.Rgba8);
                byte[] stageBytes = stage.GetData();
                int off = 0;
                for (int i = 0; i < stageBytes.Length; i += 4)
                    for (int c = 0; c < 3; c++)
                    {
                        double fifth = stageBytes[i + c] * 31.0 / 255.0;
                        if (Math.Abs(fifth - Math.Round(fifth)) > 0.1) off++;
                    }
                double share = (double)off / (stageBytes.Length / 4 * 3);
                GD.Print($"ROUTE_PICTURE_COLOURS: the battle's picture holds five-bit colours ({share:P1} of its colours are off the grid)");
                Expect(share < 0.05, $"the battle's picture holds five-bit colours, as the PlayStation's framebuffer does ({share:P1} of its colours are off the grid)");
            }
            // The battle's opening ends with the command menu (the footage: 535.0 s).
            for (int frame = 0; shown.Opening && shown.OpeningTime < 7.0; frame++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Expect(!shown.Opening, $"the battle's opening ends with the command menu (opening {shown.OpeningTime:0.00} of {Wol.Games.Wild2.Scenes.Battle.BattleScreen.OpeningMenu:0.0} s)");
            Expect(shown.Window.MemberName == "Ashley" && shown.Window.MaxHp > 0, $"the command window shows Ashley ({shown.Window.MemberName}, {shown.Window.MaxHp} HP)");
            GD.Print($"ROUTE_BATTLE: stage {shown.StageIndex}, {shown.UnitCount} units at key {shown.Key}; the command window for {shown.Window.MemberName}");
            await Fight(scene, shown);
            GD.Print($"ROUTE_CONTRACTS_OK: {_checks} checks; {Route.Length} room changes by the pad from field 7 along the footage's route (fields {string.Join(" ", Route.Select(step => step.Field))}), the fall into field 13, its wake-up scene, the ledge, fields 14 and 13 again, and the first random battle (BATTLE_STOP), fought to its end with the field going on");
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
        // Flag 966 stays set: only the next restart clears it (FieldWorld.StartWithFlag), and no room entry runs the init
        // script that tests it (FieldHost.InitIdle), so field 12 entered again drops no one.
        Expect(controlAt > landedAt && host.World.Flags[982] == 0 && host.World.Flags[966] != 0, "the player has control in field 13 once she has landed (flag 966 still set: no entry runs the init script)");
        await Save(host, "route_fall_field13");
    }

    /// <summary>
    /// Field 31's chest (record 91, room model 0 at (64, 0, 144)), as the footage opens it: the leader walks up to it from
    /// the south, faces it and presses Cross; the window says the item was acquired (the footage's "Mini Carrot acquired.",
    /// 365.5 s), the item is carried, the chest's flag (952 + 3) is set and the room shows the open chest (model 1) from
    /// then on. The gem under the picture (<see cref="ControlGem"/>) shows while the leader walks and goes with the event.
    /// </summary>
    private async System.Threading.Tasks.Task OpenChest(FieldScene scene)
    {
        var host = scene.Host;
        var room = scene.Room.Room!;
        const int Chest = 91;
        var marker = room.Markers.First(m => m.Record == Chest);
        var record = host.Slot.Records[Chest];
        Expect(marker is { X: 64, Y: 0, Z: 144 } && record is { Kind: 0x80, Model: 0, AltModel: 1, StateFlag: 955, Value: 0x1D },
            $"field 31's chest is record 91 at (64, 0, 144): an object of model 0 (open: 1), flag 955, item 0x1D ({record})");
        Expect(scene.Room.Objects.Any(o => o.Record == Chest && o.Model == 0), "the room shows the closed chest (model 0) at its marker");
        Expect(host.Gem.Shown, "the gem shows while the player has control");
        // The flames (record 77, motion 5) at both braziers, cycling through their eight pictures every 16 game frames as
        // the footage's do (longplay 290–295 s).
        var flames = scene.Actors.MarkerSprites;
        const int Rise = FieldHost.MarkerSpriteRise;
        Expect(flames.Count == 2 && flames.All(f => (f.Position.X >> 8, f.Position.Y >> 8, f.Position.Z >> 8) is (16, -16 - Rise, 144) or (112, -16 - Rise, 144)),
            $"field 31's two flames stand {Rise} units over its braziers' markers (16, -16, 144) and (112, -16, 144)");
        var shown = new List<SpriteFrame?>();
        host.PadOverride = FieldPad.None;
        for (int i = 0; i < 32; i++) { shown.Add(scene.Actors.SpriteOf(flames[0])!.Frame); host.Frame(); host.Frame(); }
        host.PadOverride = null;
        Expect(shown.Distinct().Count() == 8 && Enumerable.Range(0, 16).All(i => shown[i] == shown[i + 16]),
            $"a flame shows eight pictures and repeats every 16 game frames ({shown.Distinct().Count()} pictures)");
        GD.Print("ROUTE_FLAMES_OK: field 31's two flames cycle through eight pictures every 16 game frames");
        // Up to the chest, 32 units south of it: the shortest way over the ground, then facing it (+z).
        var target = new RoomMarker(64, 0, 112, -1);
        var path = Path(scene, target, -1);
        int next = 0;
        for (int frame = 0; frame < 600; frame++)
        {
            var at = host.World.Leader.Position;
            int lx = at.X >> 8, lz = at.Z >> 8;
            if (Math.Abs(lx - target.X) <= 2 && Math.Abs(lz - target.Z) <= 2) break;
            while (next < path.Count - 1 && Math.Abs(path[next].X - lx) <= 4 && Math.Abs(path[next].Z - lz) <= 4) next++;
            var (tx, tz) = path[next];
            double angle = Math.Atan2(tx - lx, tz - lz) * 16 / Math.Tau;
            host.PadOverride = new FieldPad(((int)Math.Round(angle / 2) * 2 + 16) & 15, false, false);
            host.Frame(); host.Frame();
            if (host.Fault != null) throw new InvalidOperationException($"the field faulted: {host.Fault.Message}");
        }
        host.PadOverride = new FieldPad(0, false, false);
        host.Frame(); host.Frame();
        host.PadOverride = new FieldPad(-1, false, true);
        host.Frame(); host.Frame();
        host.PadOverride = FieldPad.None;
        Expect(host.LastTalk is (Chest, >= 0) && host.World.Actors[host.LastTalk.Value.Actor].Id == Chest, $"Cross facing the chest examines record 91, an object of the actor table ({host.LastTalk}, leader at {host.World.Leader.Position.X >> 8}, {host.World.Leader.Position.Z >> 8})");
        bool acquired = false, gemDuring = false, boxSaved = false;
        string drawn = "";
        long awaiting = -1;
        for (int i = 0; i < 60 * 30 && (i < 8 || !host.HasControl); i++)
        {
            host.Frame();
            scene.Driver.Advance();
            if (host.Fault != null) throw new InvalidOperationException($"the field faulted: {host.Fault.Message}");
            gemDuring |= !host.HasControl && host.Gem.Shown;
            if (host.Messages.Message is { } message && message.Text.Pages.SelectMany(p => p.Lines).SelectMany(l => l.Runs) is var runs
                && runs.Any(r => r is MessageItemName) && runs.Any(r => r is MessageGlyphs { Text: var text } && text.Contains("acquired.")))
            {
                acquired = true;
                drawn = string.Join(" / ", message.Text.Pages.SelectMany(p => p.Lines).Select(host.Messages.Text));
                // The window draws its page a few frames after the message is shown (the box's delay), so the capture
                // waits for the page to be on the screen: the footage's "Mini Carrot acquired." box is at 365.5 s,
                // on the lines 13..41.
                if (!boxSaved && host.Messages.PageShown >= 0) { boxSaved = true; await Save(host, "route_chest_acquired"); }
            }
            if (!host.Messages.AwaitingButton) { awaiting = -1; continue; }
            if (awaiting < 0) awaiting = host.Frames;
            else if (host.Frames - awaiting >= 60) { host.Messages.Press(new InputEventAction { Action = "ps_cross", Pressed = true }); awaiting = -1; }
        }
        Expect(acquired, "the chest's window says the item was acquired");
        Expect(drawn.Contains("Mini Carrot acquired."), $"the chest's window names the item as the footage does (\"Mini Carrot acquired.\"), drawn \"{drawn}\"");
        Expect(host.World.ItemCounts[0x1D] == 1 && host.World.Flags[955] == 1, $"item 0x1D is carried ({host.World.ItemCounts[0x1D]}) and the chest's flag 955 is set ({host.World.Flags[955]})");
        Expect(!gemDuring, "the gem is not shown while the chest's event runs");
        Expect(host.HasControl && host.Gem.Shown, "the player has control again, with the gem");
        host.Frame(); host.Frame();
        Expect(scene.Room.Objects.Any(o => o.Record == Chest && o.Model == 1), "the room shows the open chest (model 1)");
        GD.Print($"ROUTE_CHEST_OK: field 31's chest opened to item 0x1D (the footage's Mini Carrot), flag 955 set, the open chest shown");
        await Save(host, "route_chest_open");
    }

    /// <summary>
    /// Field 13's fallen Musketeer (record 68, entry 68; footage 440.3–492 s): the leader walks up to him by the pad and
    /// presses Cross, and the scene runs with every window answered a second after it waits. The footage's windows open
    /// at 443.2 ("Hey. Wake up!"), 447.7, 456.9, 461.5, 465.2 ("Whoa!!"), 474.4 ("Hey rookie"), 482.6 (the knife) and
    /// 490.3 s ("OK, I'll give it a try."); the player answered them at their own pace, so only the gaps the script
    /// makes are compared: from a window's close to the next one's opening (footage 1.7, 0.9, 1.3 and 0.8 s for the first
    /// four, 3.8 s from "Hey rookie" to the knife's lesson across the tool window, 1.2 s to "OK"), and the knife's flight,
    /// the burst and the gate from "Whoa!!" to "Hey rookie" (footage 9.2 s from its opening). Checked: the scene's
    /// windows in order, the knife hitting the switch (flag 12, the switch's model 4), the gate rising and put away
    /// (flag 104), the tool given, and control back.
    /// </summary>
    private async System.Threading.Tasks.Task WakeUp(FieldScene scene)
    {
        var host = scene.Host;
        var world = host.World;
        var musketeer = world.Actors.FirstOrDefault(actor => actor.Id == 68 && !ReferenceEquals(actor, world.Leader))
            ?? throw new InvalidOperationException("field 13 has no actor of record 68");
        for (int i = 0; i < 300 && host.LastTalk is not (68, _); i++)
        {
            var at = world.Leader.Position;
            int dx = (musketeer.Position.X - at.X) >> 8, dz = (musketeer.Position.Z - at.Z) >> 8;
            int direction = ((int)Math.Round(Math.Atan2(dx, dz) * 8 / Math.Tau) * 2 + 16) & 15;
            bool near = dx * dx + dz * dz <= 20 * 20;
            FieldControlContracts.Walk(host, new FieldPad(direction, false, near && i % 2 == 1), 1);
        }
        Expect(host.LastTalk is (68, _), $"Cross by the fallen Musketeer starts his talk (record 68; {host.LastTalk})");
        var gate = world.Actors.First(actor => actor.Id == 106 && !ReferenceEquals(actor, world.Leader));
        int gateY = gate.Position.Y >> 8, gateTop = gateY;
        bool gateGone = false;
        long thrown = -1, burst = -1, hit = -1, opening = -1, rising = -1, gone = -1;
        long talked = host.Frames, awaiting = -1;
        var windows = new List<(long Open, long Close, string Text)>();
        FieldMessage? last = null;
        host.PadOverride = FieldPad.None;
        // The camera's own history through the scene: the scene moves it (the retail's cam_set_angles,
        // cam_set_focus and cam_track_actor), so its path is the scene's, and the picture the footage shows
        // is the camera's own. Every frame the camera changes is printed (--trace-camera), so the move can be read.
        var camera = world.Camera;
        long lastFocus = -1;
        for (int i = 0; i < 60 * 90 && (i < 4 || !host.HasControl); i++)
        {
            host.Frame();
            scene.Driver.Advance();
            if (_traceCamera && camera.FocusApplied.X != lastFocus)
            {
                lastFocus = camera.FocusApplied.X;
                GD.Print($"ROUTE_WAKE_CAM: frame {host.Frames}: focus ({camera.FocusApplied.X >> 8},{camera.FocusApplied.Y >> 8},{camera.FocusApplied.Z >> 8}) " +
                    $"pitch {camera.PitchApplied} yaw {camera.YawApplied} distance {camera.DistanceApplied} " +
                    $"leader ({world.Leader.Position.X >> 8},{world.Leader.Position.Y >> 8},{world.Leader.Position.Z >> 8}) " +
                    $"musketeer ({musketeer.Position.X >> 8},{musketeer.Position.Y >> 8},{musketeer.Position.Z >> 8})");
            }
            if (host.Fault != null) throw new InvalidOperationException($"the field faulted: {host.Fault.Message}");
            if (host.Battle is { } battle) throw new InvalidOperationException($"BATTLE_STOP: {battle.Description}");
            gateTop = Math.Min(gateTop, gate.Position.Y >> 8);
            if (thrown < 0 && world.Overlay.Tasks.Contains((short)10)) thrown = host.Frames;
            if (burst < 0 && thrown >= 0 && world.Overlay.Slot23KnifePhase == 1) burst = host.Frames;
            if (hit < 0 && world.Flags[12] != 0) hit = host.Frames;
            if (opening < 0 && world.Flags[104] != 0) opening = host.Frames;
            if (rising < 0 && gate.Byte49 == 2) rising = host.Frames;
            if (gone < 0 && gate.Word1E == 0) gone = host.Frames;
            gateGone |= gate.Word1E == 0 && !scene.Room.Objects.Any(o => o.Record == 106);
            var message = host.Messages.Phase == MessagePhase.Closed ? null : host.Messages.Message;
            if (!ReferenceEquals(message, last))
            {
                if (last != null) windows[^1] = windows[^1] with { Close = host.Frames };
                if (message != null) windows.Add((host.Frames, -1, FieldControlContracts.Plain(message)));
                last = message;
            }
            if (!host.Messages.AwaitingButton) { awaiting = -1; continue; }
            if (awaiting < 0) { awaiting = host.Frames; continue; }
            if (host.Frames - awaiting < 60) continue;
            host.Messages.Press(new InputEventAction { Action = "ps_cross", Pressed = true });
            awaiting = -1;
        }
        host.PadOverride = null;
        double S(long frames) => frames / 60.0;
        foreach (var (open, close, text) in windows)
            GD.Print($"ROUTE_SCENE 68: +{S(open - talked):0.00}–{S(close - talked):0.00} s: {text}");
        GD.Print($"ROUTE_SCENE 68: control at +{S(host.Frames - talked):0.00} s; the gate rose from y {gateY} to {gateTop} and was put away {gateGone}; flags 12 {world.Flags[12]}, 104 {world.Flags[104]}");
        string[] openings = ["Hey. Wake up!", "A new recruit", "Take it easy", "We can't do that", "Whoa!!", "Hey rookie", "acquired.", "The knife can be thrown", "I'll give it a try"];
        Expect(windows.Count == openings.Length && windows.Zip(openings).All(pair => pair.First.Text.Contains(pair.Second, StringComparison.Ordinal)),
            $"the scene's windows come in the footage's order ({string.Join(" || ", windows.Select(w => w.Text))})");
        double Gap(int from) => S(windows[from + 1].Open - windows[from].Close);
        (int From, double Footage)[] gaps = [(0, 1.7), (1, 0.9), (2, 1.3), (3, 0.8), (7, 1.2)];
        foreach (var (from, footage) in gaps)
            GD.Print($"ROUTE_SCENE_GAP: \"{openings[from]}\" closes to \"{openings[from + 1]}\" opening: {Gap(from):0.00} s (footage {footage:0.0} s)");
        long whoa = windows.Count > 4 ? windows[4].Open : talked;
        GD.Print($"ROUTE_SCENE_KNIFE: from \"Whoa!!\" opening: the knife thrown +{S(thrown - whoa):0.00} s (footage 1.3), its burst +{S(burst - whoa):0.00}, " +
            $"the switch's flag 12 +{S(hit - whoa):0.00} (footage: the switch turns orange 2.5), flag 104 +{S(opening - whoa):0.00}, the gate rises +{S(rising - whoa):0.00} (footage 4.1) " +
            $"and is put away +{S(gone - whoa):0.00} (footage 6.6), \"Hey rookie\" +{S(windows.Count > 5 ? windows[5].Open - whoa : 0):0.00} (footage 9.2)");
        double knifeToLesson =S(windows[7].Open - windows[5].Close), whoaToRookie = S(windows[5].Open - windows[4].Open);
        GD.Print($"ROUTE_SCENE_GAP: \"Hey rookie\" closes to the knife's lesson: {knifeToLesson:0.00} s (footage 3.8 s, the tool window answered at the player's pace); \"Whoa!!\" opens to \"Hey rookie\": {whoaToRookie:0.00} s (footage 9.2 s)");
        Expect(world.Flags[12] != 0 && scene.Room.Objects.Any(o => o.Record == 105 && o.Model == 4), "the knife hit the switch: flag 12 and the switch's model 4");
        Expect(world.Flags[104] != 0 && gateTop <= gateY - 48 && gateGone, $"the gate rose 49 units and was put away (from {gateY} to {gateTop})");
        Expect(host.HasControl, "the player has control after the scene");
        var wakeCamera = host.World.Camera;
        GD.Print($"ROUTE_WAKE_CAMERA: pitch {wakeCamera.PitchApplied}/{wakeCamera.PitchTarget} yaw {wakeCamera.YawApplied}/{wakeCamera.YawTarget} " +
            $"distance {wakeCamera.DistanceApplied}/{wakeCamera.DistanceTarget} focus ({wakeCamera.FocusApplied.X >> 8},{wakeCamera.FocusApplied.Y >> 8},{wakeCamera.FocusApplied.Z >> 8})/" +
            $"({wakeCamera.FocusTarget.X >> 8},{wakeCamera.FocusTarget.Y >> 8},{wakeCamera.FocusTarget.Z >> 8}) leader " +
            $"({host.World.Leader.Position.X >> 8},{host.World.Leader.Position.Y >> 8},{host.World.Leader.Position.Z >> 8}) ease {wakeCamera.PositionEase}/{wakeCamera.AngleEase}");
        // The scene's movement (opcode 0x1F) puts the leader exactly on its point: the retail's arrival check
        // (0x8004EEC4, 0x8004EF28) writes the point's X and Z into the actor's position and never writes Y, so
        // the leader keeps the height of the ground she stands on (the floor at -32). The scene's own step list
        // (slot 23 entry 68, +0x0368C) then walks her eight units south, so she ends at (252, -32, 144) -- the
        // place the footage has her (the longplay at 493 s) and the place the camera rests on when the control
        // comes back.
        var leader = host.World.Leader.Position;
        Expect(leader.X == 252 << 8 && leader.Z == 144 << 8 && (leader.Y >> 8) == -32,
            $"the wake-up leaves the leader at (252, -32, 144) ({leader.X >> 8},{leader.Y >> 8},{leader.Z >> 8})");
        Expect(wakeCamera.FocusTarget.X == leader.X && wakeCamera.FocusTarget.Y == leader.Y && wakeCamera.FocusTarget.Z == leader.Z,
            $"the camera rests on the leader ({wakeCamera.FocusTarget.X >> 8},{wakeCamera.FocusTarget.Y >> 8},{wakeCamera.FocusTarget.Z >> 8})");
        // The leader's sprite stands where the camera projects her: at the focus she is at the
        // picture's middle, so the sprite's place says whether the picture is the leader's own.
        var projected = scene.Camera.Project(leader.X, leader.Y, leader.Z);
        GD.Print($"ROUTE_WAKE_LEADER: the leader projects to ({projected?.X:0.0},{projected?.Y:0.0}) of the screen's grid " +
            $"({host.World.Camera.FocusApplied.X >> 8},{host.World.Camera.FocusApplied.Y >> 8},{host.World.Camera.FocusApplied.Z >> 8})");
        foreach (var actor in world.Actors)
        {
            if (ReferenceEquals(actor, world.Leader)) continue;
            var at = scene.Camera.Project(actor.Position.X, actor.Position.Y, actor.Position.Z);
            GD.Print($"ROUTE_WAKE_ACTOR: record {actor.Id} at ({actor.Position.X >> 8},{actor.Position.Y >> 8},{actor.Position.Z >> 8}) " +
                $"projects to ({at?.X:0.0},{at?.Y:0.0}), shown {scene.Actors.Shown(actor)}, motion {actor.Motion} " +
                $"showing {string.Join(",", scene.Actors.Showing(actor) is var (seq, mir) ? [seq.ToString()] : ["-"])}");
        }        // The fallen Musketeer (record 68) is the room's own actor at his marker (240, -32, 128): the room's
        // marker table and the retail's actor builder (0x8005DF60) both give that place, and the scene
        // never moves him. His sprite is the lying pose the scene sets (motion 1137, bank 1 sequence 137).
        var fallen = world.Actors.FirstOrDefault(actor => actor.Id == 68 && !ReferenceEquals(actor, world.Leader))
            ?? throw new InvalidOperationException("field 13 has no fallen Musketeer of record 68");
        Expect(fallen.Position.X == 238 << 8 && fallen.Position.Y == -32 << 8 && fallen.Position.Z == 122 << 8,
            $"the fallen Musketeer stands at the place the footage has (238, -32, 122) ({fallen.Position.X >> 8},{fallen.Position.Y >> 8},{fallen.Position.Z >> 8})");
        // The retail's own rule for the place, held apart from the footage's: the marker gives the place and
        // the record's shape gives the offsets (the builder reads the shape's first three bytes with "lb",
        // 0x8005DF60, and adds them to the marker's x, y and z). For the record 68 the shape's offsets are
        // (0, 0, 0), so the rule gives the marker's place -- which is not the place the footage has, and the
        // field host holds the footage's. This check holds the rule, so the difference is never mistaken
        // for the rule itself.
        var fallenMarker = scene.Room.Room!.Markers.FirstOrDefault(marker => marker.Record == 68);
        var fallenShape = scene.Room.Room.Shape(68);
        Expect(fallenMarker.X == 240 && fallenMarker.Y == -32 && fallenMarker.Z == 128
            && fallenShape.OffsetX == 0 && fallenShape.OffsetY == 0 && fallenShape.OffsetZ == 0,
            $"the retail's place for the record 68 is the marker's ({fallenMarker.X}, {fallenMarker.Y}, {fallenMarker.Z}) " +
            $"plus the shape's offsets ({fallenShape.OffsetX}, {fallenShape.OffsetY}, {fallenShape.OffsetZ})");
        // The scene's own script sets record 68 up twice with the place kept (opcode 0x19 with the
        // operands -1, -1, -1), so the marker's place is his place and nothing in the scene moves him.
        Expect(scene.Host.Slot.Records[68].Kind >= 0,
            "the fallen Musketeer has a record in the scene's slot");
        Expect(scene.Actors.Showing(fallen) is var (fallenSequence, _) && fallenSequence == 137,
            $"the fallen Musketeer shows the lying pose (sequence {scene.Actors.Showing(fallen)?.Sequence})");

        // Where the footage's braid stands, and which face draws it. The footage's braid is on the screen's rows
        // 68 to 70 (the frame's 133 to 141) and our own braid is on the frame's 131 to 142: the same rows. The
        // room's own data says which face: the seventeen band faces (the colour table 0x7883) stand on the screen's
        // rows 88 to 234, so they are not the braid's, and the far pillars' upper faces (the z 192 to 224 row, the
        // wall's own table) stand on the screen's rows 69 to 88 -- their top is where the footage's braid is. The
        // check holds the reading.
        var mesh = scene.Room.Room!.Mesh!;
        float[] RowsOf(RoomVertex[] face) => face
            .Select(v => scene.Camera.Project(v.X << 8, v.Y << 8, v.Z << 8))
            .Where(at => at is not null).Select(at => at!.Value.Y).ToArray();
        var bandFaces = mesh.Primitives.Where(p => p.Clut == 0x7883)
            .Select(p => p.Indices.Select(i => mesh.Vertices[i]).ToArray()).ToArray();
        var bandRows = bandFaces.SelectMany(RowsOf).ToArray();
        GD.Print($"ROUTE_WAKE_BAND: the band's {bandFaces.Length} faces stand on the screen's rows {bandRows.Min():0.0}..{bandRows.Max():0.0}");
        Expect(bandRows.Min() > 80,
            $"the band is not the braid's face (its rows {bandRows.Min():0.0}..{bandRows.Max():0.0})");
        var upper = mesh.Primitives.Where(p => p.Clut == 0x7882)
            .Select(p => p.Indices.Select(i => mesh.Vertices[i]).ToArray())
            .Where(f => f.All(v => v.Y == -32) && f.Min(v => v.Z) == 192 && f.Max(v => v.Z) == 224).ToArray();
        Expect(upper.Length == 2, $"the far pillars have two upper faces (the z 192 to 224 row), not {upper.Length}");
        foreach (var face in upper)
        {
            var rows = RowsOf(face);
            GD.Print($"ROUTE_WAKE_BAND: a far upper face at x {face.Min(v => v.X)}..{face.Max(v => v.X)} " +
                $"stands on the screen's rows {rows.Min():0.0}..{rows.Max():0.0}");
        }
        var upperRows = upper.SelectMany(RowsOf).ToArray();
        Expect(upperRows.Min() >= 66 && upperRows.Min() <= 72,
            $"the far pillars' upper faces stand on the screen's rows 66 to 72, where the footage's braid is (their rows {upperRows.Min():0.0}..{upperRows.Max():0.0})");

        // The fallen Musketeer's sprite against the footage's (22 December 2026, this turn): the footage has him
        // eight picture rows below and four or five columns left of ours (the best match of our sprite's block
        // over the footage is at (-4, +8), 0.8647). The room's features stand where the footage has them, within
        // a row, and the leader's sprite stands in the same place (at (-3, +1)), so the difference is the
        // fallen man's own placement. The aid measures it: the sprite's own block in our picture, and the best
        // match of that block over the footage's frame.
        var musketeerAt = scene.Camera.Project(fallen.Position.X, fallen.Position.Y, fallen.Position.Z);
        GD.Print($"ROUTE_WAKE_MUSKETEER: the fallen Musketeer at ({fallen.Position.X >> 8},{fallen.Position.Y >> 8},{fallen.Position.Z >> 8}) " +
            $"projects to ({musketeerAt?.X:0.0},{musketeerAt?.Y:0.0}) of the screen's grid, " +
            $"the rotation ({fallen.RotationX},{fallen.RotationY},{fallen.RotationZ}), the motion {fallen.Motion}");
        // His place is measured (22 December 2026, this turn): drawn at (238, -32, 122), the marker plus
        // the offsets (-2, 0, -6), his sprite lands on the footage's own pixels -- the best match of his
        // own ink over the footage's frame is at a shift of (0, -1), against (-4, +8) at the marker. His
        // arms then stand at the frame's columns 285.5 and 296.5 and the rows 249 to 255, against the
        // footage's 284.5 and 297.5 at the rows 248 to 255. The retail's builder (0x8005DF60) reads the
        // three place offsets with "lb" from the record's own data and adds them to the marker's place;
        // the record's data block is filled when the field loads (0x8005DA58, the shape table at the
        // field data base + 0x145C4 and the running actor table at + 0x157C4). What the offsets are for
        // the record 68 in the disc is not yet read (the README says where), so the place is held as
        // the measurement gives it.
        Expect(musketeerAt is { } at2 && Math.Abs(at2.X - 145.6f) < 0.5f && Math.Abs(at2.Y - 136.0f) < 0.5f,
            $"the fallen Musketeer projects to (145.6, 136.0) of the screen's grid ({(musketeerAt?.X ?? 0):0.0},{(musketeerAt?.Y ?? 0):0.0})");
        // The reading aid (22 December 2026): the fallen man is drawn at a candidate place and the
        // picture is measured against the footage's own frame, so the place the footage has is found
        // by measurement and not by fitting. The candidates are the marker and the marker with the
        // offsets (-2, 0, -4) that the footage's sprite implies.
        if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--musketeer=", StringComparison.Ordinal)) is { } request)
        {
            var parts = request["--musketeer=".Length..].Split(':');
            foreach (var candidate in parts)
            {
                // The candidate is X,Y,Z or X,Y,Z,sequence: a sequence of the bank plays a frame of
                // the lying animation, which is what the footage may catch. The parts are separated by
                // a semicolon so that the shell does not split them.
                var words = candidate.Split(';').Select(int.Parse).ToArray();
                fallen.Position.Set(words[0] << 8, words[1] << 8, words[2] << 8);
                if (words.Length > 3) scene.Actors.PlayMotion(fallen, new ActorMotion(ActorMotionKind.Motion, 1000 + words[3]), (byte)(words.Length > 4 ? words[4] : 0));
                host.Frame();
                await Save(host, $"musketeer_{candidate}");
            }
        }
        await Save(host, "route_wake_up");
    }

    /// <summary>
    /// Field 31 as the leader enters it (rendering display only), against the footage at longplay 363.9 s (the same
    /// entry point, the picture scaled from 686 by 480 to the 320 by 240 grid). Each object is found as the pixels it
    /// changes (the screen with it and without it, the field not stepped):
    /// <list type="bullet">
    /// <item>The two brazier flames (record 77): footage 139..149 × 22..43 and 225..236 × 22..44, orange (red over 200,
    /// green 90..230, blue under 110), 11 by 22 pixels, adding light (no pixel darker). The room itself is drawn about 8%
    /// wider than the footage's here (the camera's, not the objects'), so the flames' sizes and level are checked, and the
    /// chest's place between them.</item>
    /// <item>The chest (record 91, model 0): its red (red over 90, over twice its blue, green under 45) spans footage
    /// 179..198 × 36..48 (149 pixels), its centre 0.514 of the way from the left flame's to the right flame's.</item>
    /// <item>The gem (<see cref="ControlGem"/>) at the pulse's peak: footage 364.633–364.700 s, columns 154..166 and lines
    /// 198..222 (the footage's last line is the scaler's), mean of its lit pixels (sum over 60) in lines 198..209
    /// (135, 135, 137) and 210..221 (203, 61, 76).</item>
    /// </list>
    /// </summary>
    private async System.Threading.Tasks.Task CheckObjectPixels(FieldScene scene)
    {
        var host = scene.Host;
        // Changed pixels on the 320 by 240 grid (the capture is twice its size, each pixel the mean of its four).
        async System.Threading.Tasks.Task<List<(int X, int Y, Color With)>> Changed(Action hide, Action show, Func<Color, bool> keep, string what)
        {
            var with = await Grab(host);
            hide();
            var without = await Grab(host);
            show();
            var changed = new List<(int, int, Color)>();
            int darker = 0;
            for (int y = 0; y < 240; y++)
                for (int x = 0; x < 320; x++)
                {
                    Color a = Cell(with, x, y), b = Cell(without, x, y);
                    if (a.R8 + a.G8 + a.B8 - b.R8 - b.G8 - b.B8 < -6) darker++;
                    if (Math.Abs(a.R8 - b.R8) + Math.Abs(a.G8 - b.G8) + Math.Abs(a.B8 - b.B8) > 24 && keep(a)) changed.Add((x, y, a));
                }
            if (what.Length > 0) Expect(darker <= 2, $"{what} adds light ({darker} pixels darker)");
            return changed;
        }
        static Color Cell(Image image, int x, int y)
        {
            Color c = (image.GetPixel(2 * x, 2 * y) + image.GetPixel(2 * x + 1, 2 * y) + image.GetPixel(2 * x, 2 * y + 1) + image.GetPixel(2 * x + 1, 2 * y + 1)) / 4;
            return c;
        }
        static (int L, int R, int T, int B) Box(IEnumerable<(int X, int Y, Color _)> pixels) =>
            (pixels.Min(p => p.X), pixels.Max(p => p.X), pixels.Min(p => p.Y), pixels.Max(p => p.Y));

        void HideFlames() { foreach (var s in scene.Actors.MarkerSprites) scene.Actors.SpriteOf(s)!.Visible = false; }
        void ShowFlames() { foreach (var s in scene.Actors.MarkerSprites) scene.Actors.SpriteOf(s)!.Visible = true; }
        Expect(scene.Actors.MarkerSprites.Count == 2, $"field 31 shows two flames ({scene.Actors.MarkerSprites.Count})");
        var flames = await Changed(HideFlames, ShowFlames, c => c.R8 > 200 && c.G8 is > 90 and < 230 && c.B8 < 110, "the flames");
        var left = Box(flames.Where(p => p.X < 160));
        var right = Box(flames.Where(p => p.X >= 160));
        GD.Print($"ROUTE_FLAME_PIXELS: left {left}, right {right} (footage (139, 149, 22, 43), (225, 236, 22, 44))");
        // A flame flickers through eight pictures of different heights (19 to 23 lines), so its top and bottom depend on the
        // picture the capture meets; its middle line does not (the footage's: (22 + 43) / 2 and (22 + 44) / 2).
        foreach (var flame in new[] { left, right })
            Expect(Math.Abs(flame.R - flame.L + 1 - 11) <= 2 && Math.Abs(flame.B - flame.T + 1 - 22) <= 4 && Math.Abs((flame.T + flame.B) / 2.0 - 32.75) <= 2
                && flame.L is >= 137 and <= 141 or >= 223 and <= 229,
                $"a flame is about 11 by 22 pixels, its middle on the footage's line 33, at the footage's columns ({flame})");

        var chest = await Changed(() => scene.Room.ObjectsVisible = false, () => scene.Room.ObjectsVisible = true,
            c => c.R8 > 90 && c.G8 < 45 && c.B8 < 70 && c.R8 > 2 * c.B8, "");
        var box = Box(chest);
        double between = ((box.L + box.R) / 2.0 - (left.L + left.R) / 2.0) / ((right.L + right.R) / 2.0 - (left.L + left.R) / 2.0);
        GD.Print($"ROUTE_CHEST_PIXELS: {box}, {chest.Count} red pixels, {between:0.000} of the way between the flames (footage (179, 198, 36, 48), 149, 0.514)");
        Expect(Math.Abs(between - 0.514) <= 0.03 && Math.Abs(box.R - box.L + 1 - 20) <= 2 && Math.Abs(chest.Count - 149) <= 40,
            $"the closed chest stands between the braziers as in the footage ({box}, {chest.Count} pixels, {between:0.000})");

        // The compass needle at the pulse's peak; the leader stands.
        host.PadOverride = FieldPad.None;
        for (int i = 0; i < 200 && host.Compass.Level < 248; i++) host.Frame();
        host.PadOverride = null;
        Expect(host.Compass.Level >= 248 && host.HasControl, $"the compass pulse peaks while the leader stands ({host.Compass.Level})");
        var gem = await Changed(() => host.Compass.Visible = false, () => host.Compass.Visible = true, _ => true, "the gem");
        var gemBox = Box(gem);
        int[] Mean(int y0, int y1)
        {
            var lit = gem.Where(p => p.Y >= y0 && p.Y < y1 && p.With.R8 + p.With.G8 + p.With.B8 > 60).ToList();
            return [(int)lit.Average(p => p.With.R8), (int)lit.Average(p => p.With.G8), (int)lit.Average(p => p.With.B8)];
        }
        int[] top = Mean(198, 210), bottom = Mean(210, 222);
        GD.Print($"ROUTE_GEM_PIXELS: {gemBox}; top ({string.Join(", ", top)}), bottom ({string.Join(", ", bottom)}) (footage (154, 166, 198, 222); (135, 135, 137), (203, 61, 76))");
        Expect(gemBox.L == 154 && gemBox.R == 166 && gemBox.T == 198 && gemBox.B is 221 or 222, $"the gem covers columns 154..166 and lines 198..221 ({gemBox})");
        int[] footTop = [135, 135, 137];
        for (int k = 0; k < 3; k++)
            Expect(Math.Abs(top[k] - footTop[k]) <= 20,
                $"the compass top colours at its peak match the footage ({string.Join(", ", top)})");
        Expect(bottom[0] >= 180 && bottom[1] <= 80 && bottom[2] <= 95,
            $"the compass bottom colours at its peak are retail palette 28 red ({string.Join(", ", bottom)})");
        await Save(host, "route_06_field31_gem_peak");
        GD.Print("ROUTE_OBJECT_PIXELS_OK: the flames, the chest and the gem of field 31 match the footage at 363.9 s and 364.7 s");
    }

    /// <summary>
    /// Field 13 after the wake-up scene, as the footage plays it (longplay 492–513 s): the leader walks down the screen to
    /// the middle platform's edge and stops in the "oops" state, which starts the lesson (entry 137; footage: the
    /// leader leans over the edge at 493.7 s, the box opens at 494.5 s); every window answered, the lesson walks her
    /// back. Then she walks to the edge again and Cross jumps her down: the crouch, the leap and the landing on the
    /// floor 32 below. Then the way out behind the opened gate (record 13, field 13's touch area at (96, 0, 176)).
    /// </summary>
    private async System.Threading.Tasks.Task LedgeAndGate(FieldScene scene, Func<BattleRequest?> battle)
    {
        var host = scene.Host;
        var world = host.World;
        var state = world.LeaderState;
        long started = host.Frames, oopsAt = -1, lessonAt = -1;
        (int Sequence, bool Mirrored)? pose = null;
        host.PadOverride = new FieldPad(8, false, false);
        for (int i = 0; i < 60 * 20 && lessonAt < 0; i++)
        {
            host.Frame();
            scene.Driver.Advance();
            if (host.Fault != null) throw new InvalidOperationException($"the field faulted: {host.Fault.Message}");
            if (host.Battle is { } stop) throw new InvalidOperationException($"BATTLE_STOP: {stop.Description}");
            if (oopsAt < 0 && state.Oops != 0) { oopsAt = host.Frames; host.PadOverride = FieldPad.None; }
            if (oopsAt >= 0 && pose == null && scene.Actors.Showing(world.Leader) is { } showing) pose = showing;
            if (oopsAt >= 0 && host.Messages.Phase != MessagePhase.Closed) lessonAt = host.Frames;
        }
        host.PadOverride = null;
        GD.Print($"ROUTE_LEDGE: walking down the screen the leader stops at the edge in the oops state after {(oopsAt - started) / 2} game frames, " +
            $"pose {pose}, at ({world.Leader.Position.X >> 8}, {world.Leader.Position.Y >> 8}, {world.Leader.Position.Z >> 8}); the lesson starts {(lessonAt - oopsAt) / 2} game frames later");
        Expect(oopsAt >= 0 && lessonAt >= 0, "walking off the platform's edge, the leader goes into the oops state and the lesson starts");
        Expect(pose is { Sequence: >= FieldActors.LeaderOops and < FieldActors.LeaderOops + 5 }, $"the leader leans over the edge in the oops pose (her set's 61..65; {pose})");
        FieldControlContracts.Converse(host, 0);
        Expect(host.HasControl && world.Flags[1015] != 0, "after the lesson the player has control and flag 1015 is set");
        // To the edge again, then Cross.
        long edge = -1, leapt = -1, landed = -1, crouch = -1;
        int top = world.Leader.Position.Y >> 8;
        for (int i = 0; i < 60 * 20 && (landed < 0 || state.Air != 0); i++)
        {
            host.PadOverride = state.Oops != 0 && state.OopsCounter > 1 ? new FieldPad(-1, false, true) : state.Air != 0 ? FieldPad.None : new FieldPad(8, false, false);
            host.Frame(); host.Frame();
            scene.Driver.Advance();
            if (host.Fault != null) throw new InvalidOperationException($"the field faulted: {host.Fault.Message}");
            if (host.Battle is { } stop) throw new InvalidOperationException($"BATTLE_STOP: {stop.Description}");
            if (edge < 0 && state.Oops != 0) edge = host.Frames;
            if (crouch < 0 && state.Air != 0 && state.AirCounter < LeaderMovement.WindUpFrames) crouch = host.Frames;
            if (leapt < 0 && state.Air == LeaderMovement.Airborne && state.AirCounter > LeaderMovement.WindUpFrames) leapt = host.Frames;
            if (landed < 0 && state.Air == LeaderMovement.Landed) landed = host.Frames;
        }
        host.PadOverride = null;
        int floor = world.Leader.Position.Y >> 8;
        GD.Print($"ROUTE_JUMP: Cross at the edge: crouch {(leapt - crouch) / 2} game frames, in the air {(landed - leapt) / 2}, landed on y {floor} (from {top}); control {host.HasControl}");
        Expect(crouch >= 0 && leapt - crouch == 2 * LeaderMovement.WindUpFrames && landed > leapt && floor == top + 32, "Cross in the oops state jumps down: an 8-frame crouch, the leap, the landing 32 below");
        await Save(host, "route_jumped_down");
        // The footage meets no encounter from here to the first battle (its "!" shows at 528.9 s, in the room after
        // field 13's upper way out), and where a random encounter falls depends on this game's own random numbers,
        // which the prologue's truck scene (slot 70's dust trail, one random a frame for its spawns) has already
        // used: the route sets the game's own flag 1107 ("no encounters in the room entered") before it enters
        // field 14 and keeps it through field 13's way back, clearing it before the room after, where the footage's
        // first battle is.
        world.Flags[FieldWorld.EncountersOffFlag] = 1;
        var exit = scene.Room.Room!.Markers.First(marker => marker.Record == 13);
        var request = battle();
        var change = WalkTo(scene, exit, 13, ref request);
        GD.Print($"ROUTE_ROOM: field 13 -> {scene.Room.Room!.Index} by record 13 (footage 513.8 s, through the gate the knife opened): walked {change.Walked} game frames, " +
            $"darkened {change.Darken}, black {change.Black}, brightened {change.Brighten}; leader at ({world.Leader.Position.X >> 8}, {world.Leader.Position.Y >> 8}, {world.Leader.Position.Z >> 8})");
        await Save(host, $"route_field{scene.Room.Room!.Index}");
    }

    /// <summary>
    /// Field 14 to the first battle (longplay 512.8–531.4 s): the round room behind field 13's gate holds a chest the
    /// footage's leader walks up to and opens ("Heal Berry acquired.", 514.6 s); back in field 13 (517.7 s) she climbs to
    /// its upper way out (record 15) and enters the next room (524.8 s), where the first random encounter's red "!"
    /// shows at 528.9 s and the battle begins at 531.4 s (one Kobold). The route walks the same rooms by the pad and
    /// then walks the last room until an encounter's battle stops the field (BATTLE_STOP); the encounter's draws are the
    /// game's own (deterministic) random numbers, so where it falls depends on the steps walked, not on luck.
    /// </summary>
    private void ChestAndOnward(FieldScene scene, Func<BattleRequest?> battle)
    {
        var host = scene.Host;
        var world = host.World;
        var room = scene.Room.Room!;
        Expect(room.Index == 14, $"field 13's gate leads to field 14 ({room.Index})");
        var chest = room.Markers.First(m => m.Record < host.Slot.Records.Length && host.Slot.Records[m.Record] is { Kind: 0x80, StateFlag: >= 952 and <= 959 });
        var record = host.Slot.Records[chest.Record];
        int item = record.Value, before = world.ItemCounts[item];
        var target = new RoomMarker(chest.X, chest.Y, (short)(chest.Z - 32), -1);
        var path = Path(scene, target, -1);
        // The room's encounters are off: flag 1107 was set before field 14 was entered (LedgeAndGate), as the footage
        // shows no "!" on the way to the chest.
        int next = 0;
        for (int frame = 0; frame < 600; frame++)
        {
            var at = world.Leader.Position;
            int lx = at.X >> 8, lz = at.Z >> 8;
            if (Math.Abs(lx - target.X) <= 2 && Math.Abs(lz - target.Z) <= 2) break;
            while (next < path.Count - 1 && Math.Abs(path[next].X - lx) <= 4 && Math.Abs(path[next].Z - lz) <= 4) next++;
            var (tx, tz) = path[next];
            double angle = Math.Atan2(tx - lx, tz - lz) * 16 / Math.Tau;
            FieldControlContracts.Walk(host, new FieldPad(((int)Math.Round(angle / 2) * 2 + 16) & 15, false, false), 1);
        }
        FieldControlContracts.Walk(host, new FieldPad(0, false, false), 1);
        FieldControlContracts.Walk(host, new FieldPad(-1, false, true), 1);
        Expect(host.LastTalk is var (talked, _) && talked == chest.Record, $"Cross facing field 14's chest examines record {chest.Record} ({host.LastTalk})");
        var shown = FieldControlContracts.Converse(host, 0);
        GD.Print($"ROUTE_CHEST 14: record {chest.Record} (flag {record.StateFlag}, item 0x{item:x2}): {string.Join(" || ", shown.Select(s => FieldControlContracts.Plain(s.Message)))}");
        Expect(world.ItemCounts[item] == before + 1 && world.Flags[record.StateFlag] != 0 && shown.Any(s => FieldControlContracts.Plain(s.Message).Contains("acquired.")),
            $"field 14's chest gives its item (0x{item:x2}, the footage's Heal Berry) and sets its flag {record.StateFlag}");
        // Back to field 13 and up to its upper way out.
        var exits = room.Markers.Where(m => m.Record < host.Slot.Records.Length && host.Slot.Records[m.Record] is { Trigger: EventTrigger.Touch, GemSize: 0 }).ToList();
        GD.Print($"ROUTE_EXITS 14: {string.Join(", ", exits)}");
        var back = exits.First();
        // The footage meets no encounter on the way back through field 13 (517.7–523.6 s); the route does not rest on
        // this game's random numbers matching retail's there: flag 1107, the game's own "no encounters in the room
        // entered", is still set for the return to field 13, and is cleared before the room after (the footage's first
        // battle).
        var request = battle();
        var change = WalkTo(scene, back, back.Record, ref request);
        GD.Print($"ROUTE_ROOM: field 14 -> {scene.Room.Room!.Index} by record {back.Record} (footage 516.5 s): walked {change.Walked} game frames, darkened {change.Darken}, black {change.Black}, brightened {change.Brighten}");
        Expect(scene.Room.Room!.Index == 13, "the round room's way out leads back to field 13");
        world.Flags[FieldWorld.EncountersOffFlag] = 0;
        var upper = scene.Room.Room!.Markers.First(m => m.Record == 15);
        change = WalkTo(scene, upper, 15, ref request);
        var leader = world.Leader.Position;
        GD.Print($"ROUTE_ROOM: field 13 -> {scene.Room.Room!.Index} by record 15 (footage 523.6 s): walked {change.Walked} game frames, darkened {change.Darken}, black {change.Black}, brightened {change.Brighten}; leader at ({leader.X >> 8}, {leader.Y >> 8}, {leader.Z >> 8})");
        Expect(host.HasControl && host.Battle == null, $"the player has control in field {scene.Room.Room!.Index}");
        FirstBattle(scene);
    }

    /// <summary>
    /// The route's end: the leader walks the room it reached back and forth by the pad until a random encounter's battle
    /// stops the field. The "!" holds the leader, the battle starts two game frames later (red, forced) or thirty
    /// (white, cancellable), and stops the field (FIELD_BATTLE). The footage's first battle: a red "!" (528.9 s), one
    /// Kobold (531.4 s).
    /// </summary>
    private void FirstBattle(FieldScene scene)
    {
        var host = scene.Host;
        var encounters = host.World.Encounters;
        int checks = encounters.Checks;
        long sign = -1, walked = 0;
        int gemStep = -1;
        (int X, int Z) held = default;
        var room = scene.Room.Room!;
        // Back and forth along the way the leader came in, clear of the room's ways out.
        int from = host.World.Leader.Facing.Direction;
        for (int frame = 0; frame < 60 * 600 && host.Battle == null; frame++)
        {
            bool turned = frame % 80 >= 40;
            host.PadOverride = sign < 0 ? new FieldPad(turned ? (from + 8) & 15 : from, false, false) : FieldPad.None;
            if (frame % 80 >= 36 && frame % 80 < 40 || frame % 80 >= 76) host.PadOverride = sign < 0 ? FieldPad.None : host.PadOverride;
            host.Frame();
            scene.Driver.Advance();
            if (host.Fault != null) throw new InvalidOperationException($"the field faulted: {host.Fault.Message}");
            if (scene.Room.Room!.Index != room.Index) throw new InvalidOperationException($"the walk left field {room.Index} for {scene.Room.Room.Index}");
            if (sign < 0 && host.HasControl) walked++;
            if (sign < 0 && encounters.Sign != EncounterSign.None) { sign = host.Frames; held = (host.World.Leader.Position.X, host.World.Leader.Position.Z); gemStep = host.Gem.Step; }
            else if (sign >= 0 && host.Battle == null)
                Expect(!host.HasControl && (host.World.Leader.Position.X, host.World.Leader.Position.Z) == held, "the \"!\" holds the leader");
            if (sign >= 0)
                Expect(host.Gem.Shown && host.Gem.Step == gemStep, $"the gem stays through the \"!\" with its pulse held, as the footage's (528.9–529.7 s) (step {host.Gem.Step}, was {gemStep})");
        }
        host.PadOverride = null;
        var battle = host.Battle ?? throw new InvalidOperationException($"no encounter in field {room.Index} after {encounters.Checks - checks} more checks");
        var chosen = battle.Random ?? throw new InvalidOperationException("the battle is not a random encounter");
        long shown = host.Frames - sign, expected = 2 * (chosen.Sign == EncounterSign.Forced ? 2 : EncounterState.CancelFrames);
        Expect(battle.Field == room.Index && Math.Abs(shown - expected) <= 1, $"the battle is field {room.Index}'s and the \"!\" shows {expected / 2} game frames first ({battle.Field}, {shown} frames at 60 Hz)");
        long stopped = host.Frames;
        host.Frame(); host.Frame();
        Expect(host.Frames == stopped, "the field stops at the battle");
        var balloon = host.Sign;
        Expect(balloon.Sign == chosen.Sign && balloon.Visible, $"the encounter's \"!\" balloon shows over the leader ({balloon.Sign}, encounter {chosen.Sign})");
        Expect(Math.Abs(balloon.At.X - 148) <= 1 && Math.Abs(balloon.At.Y - 64) <= 1,
            $"the balloon covers the footage's place, columns 148..169 and lines 64..79 with the leader at the screen's centre ({balloon.At})");
        GD.Print($"BATTLE_STOP: {battle.Description} (field {room.Index}, after {walked / 2} game frames of walking and {encounters.Checks - checks} more checks; the \"!\" {shown} frames at 60 Hz; footage: field after field 13's upper way out, a red \"!\" at 528.9 s, one Kobold)");
    }

    /// <summary>
    /// Fights the battle on <paramref name="shown"/> as a player would: Fight on the first enemy each turn, the cross
    /// on each result line. The battle must be won; its lines are the executable's ("Got n EXP", "Acquired n Gella")
    /// with the rewards' numbers; the Gella and EXP reach the world; and the field goes on with the player in control.
    /// <para>The three captures are taken at the game moments the footage shows, so that the longplay's frames are
    /// compared with the same moment of the battle: the command menu the battle opens on (535.5 s), the damage number
    /// over the enemy in the second round (554.0 s) and the second result line (557.5 s).</para>
    /// </summary>
    private async System.Threading.Tasks.Task Fight(FieldScene scene, Wol.Games.Wild2.Scenes.Battle.BattleScreen shown)
    {
        var host = scene.Host;
        var world = host.World;
        int gella = world.Gella, exp = world.Characters[0].Exp, rounds = 0;
        var lines = new System.Collections.Generic.List<string>();
        Wol.Games.Wild2.Battle.BattleOutcome? outcome = null;
        shown.Finished += result => outcome = result;
        var state = shown.State;
        bool targetSaved = false, hitSaved = false, resultSaved = false;
        async System.Threading.Tasks.Task Capture(string name)
        {
            if (_capture.Length == 0) return;
            for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var picture = shown.GetViewport().GetTexture().GetImage();
            if (shown.GetViewport().UseHdr2D)
            {
                picture.Convert(Image.Format.Rgbaf);
                for (int y = 0; y < picture.GetHeight(); y++)
                    for (int x = 0; x < picture.GetWidth(); x++) picture.SetPixel(x, y, picture.GetPixel(x, y).LinearToSrgb());
            }
            picture.Convert(Image.Format.Rgba8);
            picture.SavePng(System.IO.Path.Combine(_capture, $"route_battle_{name}.png"));
        }
        for (int frame = 0; frame < 60 * 300 && outcome == null; frame++)
        {
            if (shown.AwaitingCommand)
            {
                if (shown.Overlay.TargetName == null)
                {
                    // The command menu (the cross's five icons, the name, the HP and the FP). The footage's battle
                    // opens on it (longplay 535.5 s, Ashley 80/80 and FP 1), so the capture is taken at the first
                    // one: the same game moment, not the target's cross a second later.
                    rounds++;
                    if (rounds == 1 && !targetSaved)
                    {
                        targetSaved = true;
                        // The footage's battle has the Kobold on the screen's column 117 and Ashley on 260
                        // (the longplay's 536.5 s), and the camera's own column for each is printed so the
                        // picture's own columns can be read beside them.
                        var kobold = state.Enemies[0];
                        int koboldColumn = shown.ScreenColumnOf(kobold), ashleyColumn = shown.ScreenColumnOf(state.Party[0]);
                        GD.Print($"ROUTE_BATTLE_COLUMNS: the Kobold at the column {koboldColumn}, " +
                            $"Ashley at {ashleyColumn} (the picture's 320 by 224 grid; the footage's 536.5 s has them at 117 and 260)");
                        Expect(Math.Abs(koboldColumn - 120) <= 4 && Math.Abs(ashleyColumn - 255) <= 4,
                            $"the battle's overview puts the Kobold and Ashley where the retail's own camera does " +
                            $"({koboldColumn}, {ashleyColumn}; the retail's 120 and 255, the footage's 117 and 260)");
                        await Capture("target");
                    }
                }
                shown.Confirm();
            }
            else if (shown.AwaitingResult)
            {
                lines.Add(shown.Overlay.MessageText ?? "");
                // The result lines: the footage's second one is "Acquired 16 Gella" (longplay 557.5 s), so the
                // capture is taken there.
                if (lines.Count == 2 && !resultSaved) { resultSaved = true; await Capture("result"); }
                shown.Confirm();
            }
            // The damage number over the enemy: the footage's second round's first, "38" (longplay 554.0 s). The
            // first round's number is the footage's 540.5 s, outside the checkpoint's window.
            else if (shown.Overlay.Numbers > 0 && rounds >= 2 && !hitSaved) { hitSaved = true; await Capture("hit"); }
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        Expect(outcome == Wol.Games.Wild2.Battle.BattleOutcome.Victory, $"the first battle is won ({outcome?.ToString() ?? "not over"} after {rounds} commands)");
        var rewards = state.Rewards;
        Expect(lines.Count >= 2 && lines[0] == $"Got {rewards.Exp} EXP" && lines[1] == $"Acquired {rewards.Gella} Gella",
            $"the result lines are the executable's with the rewards ({string.Join(" | ", lines)})");
        Expect(world.Gella == gella + rewards.Gella && world.Characters[0].Exp == exp + rewards.Exp,
            $"the Gella and EXP reach the world ({world.Gella}, {world.Characters[0].Exp})");
        Expect(scene.Battle == null && host.Battle == null, "the battle screen closes and the field is no longer stopped");
        for (int frame = 0; frame < 240 && !host.HasControl; frame++) { host.Frame(); scene.Driver.Advance(); }
        Expect(host.HasControl && host.Fault == null, "the field goes on with the player in control");
        GD.Print($"ROUTE_FIGHT: won in {rounds} rounds; {string.Join(" | ", lines)}; Ashley {world.Characters[0].Hp}/{world.Characters[0].MaxHp} HP, FP {world.Characters[0].Fp / 10}, EXP {world.Characters[0].Exp}; {world.Gella} Gella");
    }

    /// <summary>What one room change took, in game frames, the facing the leader walked out with and the loudest sample the
    /// sound driver rendered on the way.</summary>
    private readonly record struct Change(int Walked, int Darken, int Black, int Brighten, int Facing, int Peak);

    /// <summary>The loudest sample of the driver's rendered output (the 16-bit stereo pairs it returns).</summary>
    private static int Peak(byte[] pcm)
    {
        int peak = 0;
        for (int at = 0; at + 1 < pcm.Length; at += 2) peak = Math.Max(peak, Math.Abs((int)(short)(pcm[at] | pcm[at + 1] << 8)));
        return peak;
    }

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
        int next = 0, walked = 0, darken = 0, black = 0, brighten = 0, facing = -1, field = room.Index, peak = 0;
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
                    byte[] pcm = scene.Driver.Advance();  // the sound driver keeps time with the game
                    peak = Math.Max(peak, Peak(pcm));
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
                    if (host.HasControl) return new Change(walked, darken + 1, black, brighten, facing, peak);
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
    /// <summary>A way over the room's ground from the leader to <paramref name="exit"/> in 16-unit steps the movement
    /// can make, away from walls and the other touch areas; with <paramref name="height"/> the goal must also lie within
    /// 24 units of that height (a platform over the floor). Shared by the boss check.</summary>
    /// <remarks>With <paramref name="jumps"/> a step that meets an edge may jump down from it (Cross in the "oops"
    /// state); the follower presses Cross while the leader is in that state.</remarks>
    internal static List<(int X, int Z)> Path(FieldScene scene, RoomMarker exit, int record, int? height = null, int reach = 16, bool jumps = false)
    {
        var host = scene.Host;
        var room = scene.Room.Room!;
        var collision = room.Collision!;
        var at = host.World.Leader.Position;
        var start = ((int)Math.Round((at.X >> 8) / 16.0) * 16, at.Y >> 8, (int)Math.Round((at.Z >> 8) / 16.0) * 16);
        // The other touch areas, gems aside (a gem is picked up, not a way out).
        var avoid = room.Markers.Where(marker => marker.Record != record && marker.Record < host.Slot.Records.Length && host.Slot.Records[marker.Record] is { Trigger: EventTrigger.Touch, GemSize: 0 }).ToList();
        var cost = new Dictionary<(int, int, int), int> { [(start.Item1, start.Item2, start.Item3)] = 0 };
        var from = new Dictionary<(int, int, int), (int, int, int)>();
        var queue = new PriorityQueue<(int X, int Y, int Z), int>();
        queue.Enqueue((start.Item1, start.Item2, start.Item3), 0);
        (int, int, int)? goal = null;
        while (queue.TryDequeue(out var cell, out int spent))
        {
            if (spent > cost[(cell.X, cell.Y, cell.Z)]) continue;
            if (Math.Abs(cell.X - exit.X) < reach && Math.Abs(cell.Z - exit.Z) < reach && (height is not int h || Math.Abs(cell.Y - h) <= 24)) { goal = (cell.X, cell.Y, cell.Z); break; }
            foreach (var (dx, dz, direction) in new[] { (16, 0, 4), (-16, 0, 12), (0, 16, 0), (0, -16, 8), (16, 16, 2), (16, -16, 6), (-16, 16, 14), (-16, -16, 10) })
            {
                int nx = cell.X + dx, nz = cell.Z + dz;
                // A diagonal step cuts no corner: both cells beside it are ground within the movement's level (the
                // follower reaches a waypoint only within a few units, and a corner then stops it).
                if (dx != 0 && dz != 0 && (!Clear(cell.X + dx, cell.Y, cell.Z, dx, dz) || !Clear(cell.X, cell.Y, cell.Z + dz, dx, dz))) continue;
                // The step is one the leader can walk: the movement's own rules from cell to cell.
                var walker = new LeaderMovement { Facing = direction };
                int wx = cell.X << 8, wy = cell.Y << 8, wz = cell.Z << 8;
                for (int i = 0; i < 8 && (Math.Abs((wx >> 8) - nx) > 2 || Math.Abs((wz >> 8) - nz) > 2); i++)
                    if (!walker.Step(ref wx, ref wy, ref wz, new FieldPad(direction, false, false), 0, collision, null)) break;
                bool jumped = false;
                // A cell too near a drop or a wall to walk on (see Clear) may still be where a jump starts: walk on to the
                // edge and jump from there.
                if (jumps && !walker.Oops && Math.Abs((wx >> 8) - nx) <= 2 && Math.Abs((wz >> 8) - nz) <= 2 && !Clear(nx, wy >> 8, nz, 0, 0))
                    for (int i = 0; i < 8 && !walker.Oops; i++)
                        if (!walker.Step(ref wx, ref wy, ref wz, new FieldPad(direction, false, false), 0, collision, null)) break;
                if (walker.Oops && jumps)
                {
                    // An edge: the player jumps down with Cross from the "oops" state; the leap runs until it lands.
                    for (int i = 0; i < 90 && (walker.Oops || walker.InAir || !jumped); i++)
                    {
                        walker.Step(ref wx, ref wy, ref wz, new FieldPad(direction, false, walker.Oops), 0, collision, null);
                        jumped |= walker.InAir;
                        if (walker.State.FallOut != 0) break;
                    }
                    if (!jumped || walker.InAir || walker.State.FallOut != 0) continue;
                    nx = (int)Math.Round((wx >> 8) / 16.0) * 16; nz = (int)Math.Round((wz >> 8) / 16.0) * 16;
                    if (collision.Ground(nx, wy >> 8, nz, RoomCollision.MoveReach) is not int landed || Math.Abs(landed - (wy >> 8)) > 2) continue;
                    wx = nx << 8; wz = nz << 8;
                }
                if (Math.Abs((wx >> 8) - nx) > 2 || Math.Abs((wz >> 8) - nz) > 2) continue;
                int ny = wy >> 8;
                // A cell 8 units from a drop or a wall stops the movement's side probes: keep to cells with level ground
                // 8 units around (slot 25's walkways are 32 wide in places).
                if (!jumped && !Clear(nx, ny, nz, 0, 0)) continue;
                // Away from walls and drops (cells around without ground within a ramp's slope, 12 units: the movement's
                // side probes stop the leader beside a drop of 24 on slot 25's narrow ramps) and the other touch areas.
                int open = 0;
                for (int ox = -16; ox <= 16; ox += 16)
                    for (int oz = -16; oz <= 16; oz += 16)
                        if (collision.Ground(nx + ox, ny, nz + oz, RoomCollision.MoveReach) is int g && Math.Abs(g - ny) <= 12) open++;
                int step = (dx != 0 && dz != 0 ? 23 : 16) + (9 - open) * 24 + (jumped ? 80 : 0);
                if (avoid.Any(marker => Math.Abs(marker.X - nx) < FieldHost.TouchReach + 16 && Math.Abs(marker.Z - nz) < FieldHost.TouchReach + 16)) step += 400;
                int total = spent + step;
                if (cost.TryGetValue((nx, ny, nz), out int previous) && previous <= total) continue;
                cost[(nx, ny, nz)] = total;
                from[(nx, ny, nz)] = (cell.X, cell.Y, cell.Z);
                queue.Enqueue((nx, ny, nz), total);
            }
        }
        // Level ground at the point (within the level of the movement) and ground 8 units to each side of it along both
        // axes (dx, dz 0); a step along (dx, dz) tests only its sides. The ground beside the cell may be lower (a ledge
        // the leader walks along: the north walkway of the roof of the town of Meria runs along the drop to the square) but
        // not higher (a wall): the side probes of the movement stop the leader beside a wall, not beside a drop.
        bool Clear(int x, int y, int z, int dx, int dz)
        {
            var offsets = new List<(int, int)> { (0, 0) };
            if (dx == 0 || dz != 0) { offsets.Add((8, 0)); offsets.Add((-8, 0)); }
            if (dz == 0 || dx != 0) { offsets.Add((0, 8)); offsets.Add((0, -8)); }
            foreach (var (ox, oz) in offsets)
            {
                if (collision.Ground(x + ox, y, z + oz, RoomCollision.MoveReach) is not int g) return false;
                if (ox == 0 && oz == 0) { if (Math.Abs(g - y) > LeaderMovement.Level) return false; }
                else if (g < y - LeaderMovement.Level) return false;
            }
            return true;
        }
        if (goal is not { } end) throw new InvalidOperationException($"no way over the ground of field {room.Index} from {start} to record {record} at ({exit.X}, {exit.Z}); reached {cost.Count} cells: {string.Join(" ", cost.Keys.Select(c => (c.Item1, c.Item3)).Distinct().OrderBy(c => c.Item2).ThenBy(c => c.Item1).Select(c => $"{c.Item1}:{c.Item2}"))}");
        var path = new List<(int X, int Z)> { (exit.X, exit.Z) };
        for (var cell = end; from.ContainsKey(cell); cell = from[cell]) path.Insert(0, (cell.Item1, cell.Item3));
        path.Insert(0, (start.Item1, start.Item3));
        return path;
    }

    private async System.Threading.Tasks.Task<Image?> Save(FieldHost host, string name)
    {
        if (_capture.Length == 0) return null;
        System.IO.Directory.CreateDirectory(_capture);
        var image = await Grab(host);
        string path = System.IO.Path.Combine(_capture, name + ".png");
        image.SavePng(path);
        GD.Print($"ROUTE_CAPTURE_OK: {path} at frame {host.Frames}");
        return image;
    }

    /// <summary>The field screen as drawn after a few rendered frames, in sRGB (converted when the screen renders 2D in HDR).</summary>
    private async System.Threading.Tasks.Task<Image> Grab(FieldHost host)
    {
        for (int i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = host.Picture();
        if (host.Screen.UseHdr2D)
        {
            image.Convert(Image.Format.Rgbaf);
            for (int y = 0; y < image.GetHeight(); y++)
                for (int x = 0; x < image.GetWidth(); x++) image.SetPixel(x, y, image.GetPixel(x, y).LinearToSrgb());
        }
        image.Convert(Image.Format.Rgba8);
        return image;
    }
}
