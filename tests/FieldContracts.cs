// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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
/// The field as the game runs it (<see cref="FieldScene"/>: the host with the room view, the camera rig, the actor
/// layer and the name entry) on Ashley's prologue, slot 70, from its init script through the truck briefing, Musketeer
/// B's name entry (the default name kept, as in the footage), the Commander's reprimand and the camp's charge order,
/// to the hand-over to slot 23 at field 7, the Withered Ruins entrance. The host runs frame by frame; Cross is pressed
/// when each page has been up as long as it was in the reference footage, and every window's outline, page and close,
/// the name entry and the gaps between them are timed against the footage's beats (longplay seconds from the timed
/// footage log, beats.json, converted to 60 Hz frames). The messages are identified by their offsets in the installed
/// slot, decoded here, so no disc text is in the check. Arguments: <c>--install-root=</c>; <c>--capture=DIR</c> (on a
/// rendering display) saves the first window's first page with the actors and the room, the name entry, and the ruins
/// at longplay 278 s (timed from the ruins' fade-in) with the name card, for comparison with the footage. After the
/// hand-over, slot 23's entry 0 runs on field 7 to the point where the player takes control (CheckRuinsEntrance).
/// </summary>
public partial class FieldContracts : Node
{
    /// <summary>One window of the footage: the message's offset in slot 70, its outline's first frame, and each page's
    /// appearance and the button that left it, in longplay seconds.</summary>
    private sealed record Beat(int Offset, double Outline, (double Shown, double Button)[] Pages, string Gap, int GapTolerance = Tolerance);

    private static readonly Beat[] Briefing =
    [
        new(0x1931, 207.417, [(207.85, 210.567), (210.733, 214.2), (214.367, 217.05)], "fade-in, 0x0E 20"),
        new(0x19F6, 218.05, [(218.45, 222.2)], "0x04, 0x0E 20"),
        // Motion 4001 (field 249 bank 4) is 2 + 2 ticks to its holding key; its end is seen at the tick boundary after
        // the actors' step, which leaves this gap 3 frames longer than the footage's.
        new(0x1A51, 223.067, [(223.5, 227.883)], "0x04, motion 4001 mode 1, 0x0E -4 (motion end), 0x0E 8", 4),
        new(0x1AB7, 228.483, [(228.917, 231.683), (231.85, 232.85)], "0x04"),
        new(0x1B16, 233.483, [(233.933, 236.133)], "0x04, 0x0E -13 (steps)"),
        new(0x1B44, 240.083, [(240.517, 243.45), (243.617, 246.0)], "fade-out, name entry, fade-in, 0x0E 10"),
        new(0x1C75, 252.3, [(252.7, 256.517), (256.683, 260.117), (260.283, 265.3), (265.467, 267.383)],
            "fade-out, black, field 253 (the camp), fade-in"),
    ];
    /// <summary>
    /// The camp's fade-in starts at 250.167 s: the footage's picture is black from 246.7 s and its brightness first
    /// rises at 250.2 s, and the 0x15 fade (step 4, 64 ticks) ends at the window's outline at 252.3 s. The black
    /// before it is about 3.5 s in the footage, where the script waits 0x0E 60 (62 frames) after its fade-out: the rest
    /// is the disc load of field 253, which the installation does not need, so the gap to +0x1C75 is timed from the
    /// fade-in.
    /// </summary>
    private const double CampFadeIn = 250.167;
    /// <summary>The name entry for Musketeer B: on screen from 237.617 s, OK chosen at 239.383 s.</summary>
    private const double NameEntryShown = 237.617, NameEntryOk = 239.383;
    /// <summary>The camp fades out at 269.433 s; the Withered Ruins entrance (slot 23, field 7) fades in at 276.55 s.</summary>
    private const double CampFadeOut = 269.433, RuinsFadeIn = 276.55;
    private const int Tolerance = 2;
    /// <summary>The name entry's first frame in the longplay's 45th minute (a name is typed, so its picture is its own).</summary>
    private const long NameEntryFrame = 1971;

    private string _capture = "";
    /// <summary>Each task draw kind the run met, by slot, with the number of 60 Hz frames it was drawn in (counted per draw).</summary>
    private readonly Dictionary<string, int> _drawFrames = new();
    private int _checks;

    public override void _Ready()
    {
        foreach (string argument in OS.GetCmdlineUserArgs())
            if (argument.StartsWith("--capture=", StringComparison.Ordinal)) _capture = argument["--capture=".Length..];
        try
        {
            var content = GetNode<RetailContent>("/root/RetailContent");
            if (!content.Installed) throw new InvalidOperationException(content.Failure);
            if (_capture.Length == 0) { Run(content); GetTree().Quit(0); }
            else { CallDeferred(MethodName.CaptureLoop); }
        }
        catch (Exception error) { Fail(error.ToString()); }
    }

    private void Fail(string message)
    {
        GD.PrintErr("FIELD_CONTRACTS_FAILED: " + message);
        GetTree().Quit(1);
    }

    private void Expect(bool condition, string what)
    {
        _checks++;
        if (!condition) throw new InvalidOperationException(what);
    }

    // ---- the run ------------------------------------------------------------------------------------------------------

    /// <summary>What happened, frame by frame: (frame, event, message offset or -1, page).</summary>
    private readonly List<(long Frame, string Event, int Offset, int Page)> _timeline = new();

    private FieldScene Start(RetailContent content)
    {
        var scene = new FieldScene();
        AddChild(scene);
        scene.Host.Manual = true;
        scene.Host.OutputSize = new Vector2I(640, 480);  // the pixel checks compare the original 640 by 480 picture
        scene.Host.SlotEntered += slot => _timeline.Add((scene.Host.Frames, $"slot {slot}", -1, -1));
        scene.Host.BattleRequested += battle => _timeline.Add((scene.Host.Frames, $"battle {battle.Formation}", -1, -1));
        scene.Host.Framed += () =>
        {
            foreach (var draw in scene.Host.World.Overlay.Draws)
            {
                string kind = $"slot {scene.Host.Slot.Index} {draw.GetType().Name}";
                _drawFrames[kind] = _drawFrames.GetValueOrDefault(kind) + 1;
            }
        };
        scene.Begin(content.Prologues[(int)Protagonist.Ashley]);
        return scene;
    }

    /// <summary>The offset in the slot of the message the window shows, matched by its decoded text.</summary>
    private static int OffsetOf(EventSlot slot, FieldMessage? message)
    {
        if (message == null || slot.Index != 70) return -1;
        foreach (var beat in Briefing)
        {
            var bytes = slot.Image.Span[(beat.Offset + 1)..];
            var text = MessageText.Decode(bytes[..bytes.IndexOf((byte)0)]);
            if (Same(text, message.Text)) return beat.Offset;
        }
        return -1;
    }

    private static bool Same(MessageText a, MessageText b) =>
        a.Ending == b.Ending && a.Pages.Length == b.Pages.Length && a.Pages.Zip(b.Pages).All(pair =>
            pair.First.Advance == pair.Second.Advance && pair.First.Lines.Length == pair.Second.Lines.Length &&
            pair.First.Lines.Zip(pair.Second.Lines).All(lines => lines.First.Runs.SequenceEqual(lines.Second.Runs)));

    private static readonly InputEventAction Cross = new() { Action = "ps_cross", Pressed = true }, StartButton = new() { Action = "ps_start", Pressed = true };

    /// <summary>
    /// Runs frames, pressing Cross after each page's footage dwell and choosing OK on the name entry after the footage's
    /// dwell, until <paramref name="stop"/> holds (or the time limit, which fails).
    /// </summary>
    private void Drive(FieldScene scene, Func<bool> stop, int seconds, bool stopOnFault = false)
    {
        var host = scene.Host;
        var phase = host.Messages.Phase;
        ScreenFade? fade = host.FadeCommand;
        int page = host.Messages.PageShown, box = -1;
        bool awaiting = false, naming = false;
        long pressAt = -1, okAt = -1, startAt = -1;
        for (long limit = 0; limit < 60L * seconds; limit++)
        {
            if (stop()) return;
            if (pressAt >= 0 && host.Frames >= pressAt)
            {
                pressAt = -1;
                Expect(host.Messages.Press(Cross), $"Cross is taken at frame {host.Frames}");
                _timeline.Add((host.Frames, "button", OffsetOf(host.Slot, host.Messages.Message), host.Messages.PageIndex));
            }
            if (startAt >= 0 && host.Frames >= startAt)
            {
                startAt = -1;
                Expect(scene.NameEntry.Press(StartButton) && scene.NameEntry.Entry?.Selected == NameEntryButton.Ok, "Start takes the cursor to OK");
            }
            if (okAt >= 0 && host.Frames >= okAt)
            {
                okAt = -1;
                Expect(scene.NameEntry.Press(Cross) && scene.NameEntry.Entry == null, $"OK closes the name entry at frame {host.Frames}");
                _timeline.Add((host.Frames, "name ok", -1, -1));
            }
            host.Frame();
            if (host.Fault != null && stopOnFault) return;
            if (host.Fault != null) { Dump(); throw new InvalidOperationException($"the field faulted at frame {host.Frames} in slot {host.Slot.Index}: {host.Fault.Message}"); }
            if (host.FadeCommand != fade)
            {
                fade = host.FadeCommand;
                _timeline.Add((host.Frames, fade is { } f ? $"fade {f.From.Red}->{f.To.Red}/{f.Step}" : "fade off", -1, -1));
            }
            if (scene.NameEntry.Shown && scene.NameEntry.Entry is { } entry && !naming)
            {
                _timeline.Add((host.Frames, "name entry", entry.Index, (int)entry.Bank));
                // The player keeps the default name: the cursor starts on A (footage 238.5 s), goes to OK (239.3 s), and
                // OK is chosen after the footage's dwell.
                Expect(entry.Selected == NameEntryButton.Letter && entry.Row == 0 && entry.Column == 0, "the cursor starts on A");
                startAt = host.Frames + Frames(239.0 - NameEntryShown);
                okAt = host.Frames + Frames(NameEntryOk - NameEntryShown);
            }
            naming = scene.NameEntry.Shown;
            var window = host.Messages;
            if (window.Phase != phase)
            {
                int offset = OffsetOf(host.Slot, window.Message);
                if (window.Phase == MessagePhase.Opening && offset >= 0) box = Array.FindIndex(Briefing, b => b.Offset == offset);
                _timeline.Add((host.Frames, window.Phase.ToString().ToLowerInvariant(), offset, -1));
                phase = window.Phase;
            }
            if (window.PageShown != page)
            {
                page = window.PageShown;
                if (page >= 0) _timeline.Add((host.Frames, "page", OffsetOf(host.Slot, window.Message), page));
            }
            if (window.AwaitingButton && !awaiting)
            {
                long shownAt = _timeline.Last(e => e.Event == "page").Frame;
                int index = Math.Max(0, window.PageIndex);
                if (box >= 0 && index < Briefing[box].Pages.Length && OffsetOf(host.Slot, window.Message) == Briefing[box].Offset)
                {
                    var (shown, button) = Briefing[box].Pages[index];
                    pressAt = shownAt + Frames(button - shown);
                }
                else pressAt = shownAt + 60; // a window the footage log does not time: a second's read
            }
            awaiting = window.AwaitingButton;
        }
        Dump();
        throw new InvalidOperationException($"the run did not reach its end in {seconds} s: slot {host.Slot.Index}, entry 0 is {host.Runtime.Status(0)} at instruction {host.Runtime.Instruction(0)}, waits {string.Join(", ", host.Waits.Select(w => w.Kind))}, window {host.Messages.Phase}, fade {host.FadeColour}");
    }

    private void Dump()
    {
        foreach (var entry in _timeline)
            GD.Print($"  frame {entry.Frame,5}  {entry.Event,-12} {(entry.Offset >= 0 ? $"+0x{entry.Offset:X4}" : "-"),-8} {(entry.Page >= 0 ? $"page {entry.Page + 1}" : "")}");
    }

    private static long Frames(double seconds) => (long)Math.Round(seconds * 60);

    private void Run(RetailContent content)
    {
        var scene = Start(content);
        var host = scene.Host;
        Expect(host.Slot.Index == 70 && FieldWorld.NameText(host.World.CharacterNames[0]) == Encoding.ASCII.GetString(content.DefaultNames.CharacterNames[0])
            && content.DefaultNames.CharacterNames.Count == 8 && content.DefaultNames.PersonNames.Count == 13,
            "slot 70 loads with the eight character and thirteen person names of UTIL.OVR");
        bool ruins = false;
        host.SlotEntered += slot => ruins |= slot == 23;
        Drive(scene, () => ruins, 150, stopOnFault: true);
        Dump();
        CheckDrive();
        CheckWindows();
        CheckNameEntry(host, content);
        Expect(ruins, $"slot 70 runs through the camp to slot 23 (stopped in slot {host.Slot.Index}: {host.Fault?.Message ?? "no fault"})");

        // The hand-over to slot 23 at field 7.
        var handOver = _timeline.Last(e => e.Event == "slot 23").Frame;
        Expect(scene.Room.Room is { Index: 7 } && host.World.Leader.Position.X == 288 << 8 && host.World.Leader.Position.Z == 96 << 8,
            $"slot 70's 0x0D hands over to slot 23 in field 7 with Ashley at (288, -16, 96): field {scene.Room.Room?.Index}, leader ({host.World.Leader.Position.X >> 8}, {host.World.Leader.Position.Z >> 8})");
        Expect(scene.Driver.Failure.Length == 0 && scene.Sound.MusicEntry == 9 && scene.Sound.EffectEntry == 8 && scene.Driver.Playing(scene.Sound.MusicHandle),
            $"field 7's room entry loads set_music_pair(8, 9) and replays the current music, the ruins theme, on the retail driver (music {scene.Sound.MusicEntry}, effects {scene.Sound.EffectEntry}) {scene.Driver.Failure}");
        long origin = _timeline.First(e => e.Event == "opening").Frame;
        long fadeOut = Frames(CampFadeOut - Briefing[0].Outline), fadeIn = Frames(RuinsFadeIn - Briefing[0].Outline);
        GD.Print($"FIELD_HANDOVER: slot 23, field 7 at frame {handOver - origin} from the first outline; in the footage the camp fades out at {fadeOut} and the ruins fade in at {fadeIn}");
        Expect(handOver - origin >= fadeOut && handOver - origin <= fadeIn + 30, "the hand-over falls between the camp's fade-out and the ruins' fade-in of the footage");

        CheckCampBriefing(content);
        CheckRuinsEntrance(scene);
    }

    /// <summary>
    /// The camp's briefing (slot 70's field 253): the Commander's third mission is one sentence over two rows in the
    /// footage, and the window's lines are six frames apart (FieldMessage.LineInterval), so the picture the checkpoint
    /// compares is taken after the third line has been drawn. The text is the disc's own: STG/STGEVT.BIN holds
    /// "Our 3rd mission is to rush into the" then 0x0D and " ruins where the hostage is held." -- the break is the
    /// line's end and the space that follows it belongs to the next line.
    /// </summary>
    private void CheckCampBriefing(RetailContent content)
    {
        var slot = EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), 70);
        var image = slot.Image.Span;
        int at = image.IndexOf(System.Text.Encoding.ASCII.GetBytes("Our 3rd mission"));
        Expect(at >= 0, "slot 70's image holds the Commander's third mission");
        if (at < 0) return;
        // The text's own bytes: the two rows of the mission (the speaker's name is a separate line of the window).
        var bytes = image[at..];
        var text = MessageText.Decode(bytes[..bytes.IndexOf((byte)0)]);
        Expect(text.Pages.Length >= 1, "the Commander's third mission decodes");
        var lines = text.Pages[0].Lines;
        static string Glyphs(MessageLine line) => string.Concat(line.Runs.OfType<MessageGlyphs>().Select(run => run.Text));
        Expect(lines.Length == 2 && Glyphs(lines[0]).Trim() == "Our 3rd mission is to rush into the"
            && Glyphs(lines[1]).Trim() == "ruins where the hostage is held.",
            $"the Commander's third mission is two rows ({lines.Length}): '{Glyphs(lines[0])}' and '{Glyphs(lines[1])}'");
    }

    /// <summary>
    /// The ruins' fade-in starts at 276.317 s (the picture's first brightness at 276.333 s; full at 276.833 s, 30
    /// frames). The name card's first lit column (screen x 80 of 320) shows at 276.867 s, and the last text column (x
    /// 241) leaves at 280.933 s, when the card has wiped away. Measured on the footage's frames (bright pixels in the
    /// card's rows).
    /// </summary>
    private const double RuinsFadeStart = 276.317, RuinsFadeEnd = 276.833, RuinsCardShown = 276.867, RuinsCardGone = 280.933;
    /// <summary>The screen columns (of 320) where the footage's card text starts and ends.</summary>
    private const int CardTextLeft = 80, CardTextRight = 241;

    /// <summary>
    /// Slot 23's entry 0 at field 7, from the hand-over: the oops lesson's watch starts (flag 1015 is clear), the
    /// fade-in from black, the area's name card and the fade's removal, timed against the footage from the fade's
    /// start; then entry 0 has ended and no event runs, and the field waits for the player (the leader's movement and
    /// talk, which tests/field_control_contracts.tscn drives): FIELD_STOP.
    /// </summary>
    private void CheckRuinsEntrance(FieldScene scene)
    {
        var host = scene.Host;
        var world = host.World;
        Expect(host.Fault == null && host.Slot.Index == 23, $"slot 23 runs on field 7 ({host.Fault?.Message ?? "no fault"})");
        long fadeStart = -1, fadeEnd = -1, cardShown = -1, cardGone = -1, entryEnd = -1, watchStarted = -1;
        var card = world.Overlay.NameCard;
        for (int i = 0; i < 60 * 20 && host.Fault == null; i++)
        {
            host.Frame();
            if (watchStarted < 0 && world.Overlay.FindTask(13) >= 0) watchStarted = host.Frames;
            if (fadeStart < 0 && host.FadeCommand is { From.Red: 255, To.Red: 0, Step: > 0 and < 255 }) fadeStart = host.Frames;
            if (fadeStart >= 0 && fadeEnd < 0 && !host.FadeRunning) fadeEnd = host.Frames;
            bool cardRuns = world.Overlay.FindTask(9) >= 0;
            if (cardShown < 0 && cardRuns && card.Phase == 0 && card.X + card.Right > CardTextLeft) cardShown = host.Frames;
            if (cardShown >= 0 && cardGone < 0 && (!cardRuns || card.Phase == 1 && card.X + card.Left > CardTextRight)) cardGone = host.Frames;
            if (entryEnd < 0 && host.Runtime.Status(0) == FlowStatus.Complete) entryEnd = host.Frames;
            if (entryEnd >= 0 && cardGone >= 0 && !cardRuns) break;
        }
        if (host.Battle is { } battle) throw new InvalidOperationException($"BATTLE_STOP: slot {host.Slot.Index} at frame {host.Frames}: {battle.Description}");
        if (host.Fault != null)
        {
            GD.Print($"FIELD_STOP: slot {host.Slot.Index} at frame {host.Frames}: {host.Fault.Message.Split('\n')[0]}");
            throw new InvalidOperationException($"slot 23 faulted at the ruins' entrance: {host.Fault.Message}");
        }
        Expect(watchStarted >= 0 && world.Flags[1015] == 0, "entry 0 starts the oops lesson's watch (task 13) with flag 1015 clear");
        Expect(fadeStart >= 0 && fadeEnd >= 0 && cardShown >= 0 && cardGone >= 0 && entryEnd >= 0,
            $"the ruins fade in, the name card shows and wipes away and entry 0 ends (fade {fadeStart}..{fadeEnd}, card {cardShown}..{cardGone}, entry 0 end {entryEnd})");
        long fading = fadeEnd - fadeStart, footageFade = Frames(RuinsFadeEnd - RuinsFadeStart);
        long shown = cardShown - fadeStart, footageShown = Frames(RuinsCardShown - RuinsFadeStart);
        long gone = cardGone - fadeStart, footageGone = Frames(RuinsCardGone - RuinsFadeStart);
        GD.Print($"FIELD_RUINS_FADE: the fade-in lasts {fading} frames (footage {footageFade})");
        GD.Print($"FIELD_RUINS_CARD: the name card's text shows {shown} frames after the fade starts (footage {footageShown}) and is gone after {gone} (footage {footageGone})");
        Expect(Math.Abs(fading - footageFade) <= 4, $"the ruins' fade-in lasts {fading} frames; the footage shows {footageFade}");
        Expect(Math.Abs(shown - footageShown) <= 4, $"the name card's text shows {shown} frames after the fade starts; the footage shows {footageShown}");
        Expect(Math.Abs(gone - footageGone) <= 10, $"the name card's text is gone {gone} frames after the fade starts; the footage shows {footageGone}");
        Expect(host.FadeCommand == null && host.Messages.Phase == MessagePhase.Closed && world.EventRequests.Count == 0,
            "entry 0 removes the fade and leaves no window and no event request");

        // What runs now: the oops watch and the field's own tasks; no event. From here the footage's player walks
        // (278.2 s) and talks to the Musketeers: the field waits for the player.
        var running = Enumerable.Range(0, host.Script.Programs.Length).Where(p => host.Runtime.Status(p) is not (FlowStatus.Complete or FlowStatus.Cancelled or FlowStatus.Idle))
            .Select(p => $"{p}:{host.Runtime.Status(p)}").ToList();
        var tasks = Enumerable.Range(0, FieldOverlay.TaskCount).Where(r => world.Overlay.Tasks[r] != 0)
            .Select(r => $"{world.Overlay.Tasks[r]}:{FieldOverlay.TaskHandlerName(FieldOverlay.TaskHandlerFingerprint(host.Slot, world.Overlay.Tasks[r]) ?? 0) ?? "?"}").ToList();
        Expect(world.Overlay.FindTask(13) >= 0 && host.Waits.Count == 0, "the oops watch runs and nothing waits");
        GD.Print($"FIELD_STOP: slot 23 at frame {host.Frames}: entry 0 ended at frame {entryEnd} (+0x0231D) after the name card; no event runs "
            + $"(programs not ended: [{string.Join(", ", running)}]; tasks [{string.Join(", ", tasks)}]); the field waits for the player's control "
            + "(leader movement and talk; footage 278.2 s); the pad drives it from here (field_control_contracts).");

        // The watch's path, with the leader's "oops" state set by hand as the movement code would at a ledge: it requests
        // entry 137, the lesson, which opens its narration window (slot 23 +0x01FBA).
        world.LeaderState.Oops = 1;
        for (int i = 0; i < 60 * 5 && host.Fault == null && host.Messages.Phase != MessagePhase.Open; i++) host.Frame();
        Expect(host.Fault == null && world.Overlay.FindTask(13) < 0 && host.Runtime.Status(137) != FlowStatus.Idle && host.Messages.Phase == MessagePhase.Open,
            $"an oops ends the watch and starts entry 137, whose narration opens (fault {host.Fault?.Message ?? "none"}, entry 137 {host.Runtime.Status(137)}, window {host.Messages.Phase})");
        GD.Print($"FIELD_OOPS: with the oops state set, the watch starts entry 137 and its lesson window is open at frame {host.Frames}");
        // Every task draw the opening makes has a renderer (FieldHost.TaskDrawLayer): the truck's shadow and dust in slot
        // 70, the name card in slot 23.
        GD.Print($"FIELD_DRAWS: {string.Join(", ", _drawFrames.Select(d => $"{d.Key} ({d.Value}){(FieldHost.TaskDrawLayer.Renders(KindOf(d.Key)) ? "" : " UNDRAWN")}"))}");
        Expect(_drawFrames.Count > 0 && _drawFrames.Keys.All(k => FieldHost.TaskDrawLayer.Renders(KindOf(k))), "every task draw the opening makes is rendered");
        GD.Print($"FIELD_CONTRACTS_OK: {_checks} checks; slot 70 from its init through the briefing, the name entry and the camp to slot 23's field 7, and field 7's entrance with its name card, timed against the footage; stopped where the player takes control (see FIELD_STOP)");
    }

    /// <summary>A sample draw of a kind named in <see cref="_drawFrames"/>, for <see cref="FieldHost.TaskDrawLayer.Renders"/>.</summary>
    private static TaskDraw KindOf(string key) => key[(key.LastIndexOf(' ') + 1)..] switch
    {
        nameof(OverlayQuad) => new OverlayQuad(default, default, default, default, 0, 0, false),
        nameof(TaskPrimitive) => new TaskPrimitive(TaskPrimitiveKind.Rectangle, 0, 0, 0, 0, default, null),
        nameof(TaskFieldQuad) => new TaskFieldQuad(default, default, default, default, null, TaskQuadDepth.Average, 0),
        nameof(TaskDustPuff) => new TaskDustPuff(0, 0, 0, new ScreenColor(0, 0, 0)),
        _ => new UnknownDraw(),
    };

    private sealed record UnknownDraw : TaskDraw;

    /// <summary>The truck's drive: from its fade-in to its fade-out against the footage's 182.8 s to 201.767 s, within 15 frames.</summary>
    private void CheckDrive()
    {
        var fades = _timeline.Where(e => e.Event.StartsWith("fade ", StringComparison.Ordinal) && e.Event != "fade off").ToList();
        Expect(fades.Count >= 3, "the drive fades in and out and the interior fades in");
        // The exterior's fade-in is the first fade from black, its fade-out the next fade to black.
        int fadeIn = fades.FindIndex(e => e.Event.StartsWith("fade 255->0", StringComparison.Ordinal));
        int fadeOut = fades.FindIndex(fadeIn + 1, e => e.Event.StartsWith("fade 0->255", StringComparison.Ordinal));
        long drive = fades[fadeOut].Frame - fades[fadeIn].Frame, footageDrive = Frames(201.767 - 182.8);
        GD.Print($"FIELD_DRIVE: {drive} frames from the exterior's fade-in to its fade-out (footage {footageDrive})");
        Expect(Math.Abs(drive - footageDrive) <= 15, $"the truck's drive lasts {drive} frames from fade-in to fade-out; the footage shows {footageDrive}");
    }

    /// <summary>Each window's pages and close, and the gap to the next window, against the footage, from its own outline.</summary>
    private void CheckWindows()
    {
        var outlines = _timeline.Where(e => e.Event == "opening" && e.Offset >= 0).ToList();
        var reached = Briefing.Take(outlines.Count).ToArray();
        Expect(outlines.Count >= 6 && outlines.Select(e => e.Offset).SequenceEqual(reached.Select(b => b.Offset)),
            "the windows open in the footage's order: " + string.Join(", ", outlines.Select(e => $"+0x{e.Offset:X4}")));
        long origin = outlines[0].Frame;
        for (int box = 0; box < reached.Length; box++)
        {
            var beat = Briefing[box];
            long outline = outlines[box].Frame;
            var pages = _timeline.Where(e => e.Event == "page" && e.Offset == beat.Offset).ToList();
            var buttons = _timeline.Where(e => e.Event == "button" && e.Offset == beat.Offset).ToList();
            Expect(pages.Count == beat.Pages.Length && buttons.Count == beat.Pages.Length, $"+0x{beat.Offset:X4} shows {beat.Pages.Length} pages, each left by Cross");
            GD.Print($"FIELD_WINDOW: +0x{beat.Offset:X4} outline at {outline - origin} (footage {Frames(beat.Outline - Briefing[0].Outline)})");
            for (int i = 0; i < beat.Pages.Length; i++)
            {
                long expected = i == 0 ? Frames(beat.Pages[0].Shown - beat.Outline) : Frames(beat.Pages[i].Shown - beat.Pages[i - 1].Button);
                long actual = pages[i].Frame - (i == 0 ? outline : buttons[i - 1].Frame);
                Expect(Math.Abs(actual - expected) <= Tolerance,
                    $"+0x{beat.Offset:X4} page {i + 1} appears {actual} frames after its {(i == 0 ? "outline" : "button")}; the footage shows {expected}");
            }
            if (box + 1 < reached.Length)
            {
                var next = Briefing[box + 1];
                long expected = Frames(next.Outline - beat.Pages[^1].Button);
                long actual = outlines[box + 1].Frame - buttons[^1].Frame;
                GD.Print($"FIELD_GAP: +0x{beat.Offset:X4} -> +0x{next.Offset:X4}: {actual} frames (footage {expected}; {next.Gap})");
                if (next.Offset == 0x1B44) continue; // timed through the name entry (CheckNameEntry)
                if (next.Offset == 0x1C75)
                {
                    long fadeIn = _timeline.Last(e => e.Event.StartsWith("fade 255->0", StringComparison.Ordinal) && e.Frame < outlines[box + 1].Frame).Frame;
                    long fromFadeIn = outlines[box + 1].Frame - fadeIn, expectedFromFadeIn = Frames(next.Outline - CampFadeIn);
                    GD.Print($"FIELD_CAMP: +0x1C75's outline {fromFadeIn} frames after the camp's fade-in starts (footage {expectedFromFadeIn}); "
                        + $"{actual - fromFadeIn} frames from +0x1B44's last button to the fade-in (footage {expected - expectedFromFadeIn}, with the disc load)");
                    Expect(Math.Abs(fromFadeIn - expectedFromFadeIn) <= 5,
                        $"+0x1C75's outline starts {fromFadeIn} frames after the camp's fade-in starts; the footage shows {expectedFromFadeIn}");
                    continue;
                }
                Expect(Math.Abs(actual - expected) <= next.GapTolerance,
                    $"+0x{next.Offset:X4}'s outline starts {actual} frames after +0x{beat.Offset:X4}'s last button ({next.Gap}); the footage shows {expected}");
            }
        }
    }

    /// <summary>Musketeer B's name entry: character 0, opened and closed on the footage's beats, the default name kept.</summary>
    private void CheckNameEntry(FieldHost host, RetailContent content)
    {
        var open = _timeline.Single(e => e.Event == "name entry");
        var ok = _timeline.Single(e => e.Event == "name ok");
        Expect(open.Offset == 0 && open.Page == (int)NameBank.Character, "slot 70's name entry names character 0 (Ashley as Musketeer B)");
        long lastButton = _timeline.Last(e => e.Event == "button" && e.Offset == 0x1B16).Frame;
        long toOpen = open.Frame - lastButton, expectedOpen = Frames(NameEntryShown - 236.133);
        long outline = _timeline.First(e => e.Event == "opening" && e.Offset == 0x1B44).Frame;
        long toOutline = outline - ok.Frame, expectedOutline = Frames(Briefing[5].Outline - NameEntryOk);
        GD.Print($"FIELD_NAME_ENTRY: opens {toOpen} frames after +0x1B16's button (footage {expectedOpen}); OK after {ok.Frame - open.Frame}; +0x1B44's outline {toOutline} frames after OK (footage {expectedOutline})");
        // The field's fade to black before the screen takes 20 frames here and 5 in the footage, and the window's release
        // runs before it: the screen opens up to 30 frames late (reported in FIELD_NAME_ENTRY).
        Expect(Math.Abs(toOpen - expectedOpen) <= 30, $"the name entry opens {toOpen} frames after +0x1B16's button; the footage shows {expectedOpen}");
        // After OK the field fades back in over 20 frames where the footage cuts in: up to 10 frames late.
        Expect(Math.Abs(toOutline - expectedOutline) <= 10, $"+0x1B44's outline starts {toOutline} frames after OK; the footage shows {expectedOutline}");
        Expect(FieldWorld.NameText(host.World.CharacterNames[0]) == Encoding.ASCII.GetString(content.DefaultNames.CharacterNames[0]),
            "the kept name is the default, stored as character 0's name");
    }

    // ---- capture --------------------------------------------------------------------------------------------------------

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

    private async System.Threading.Tasks.Task<Image> SaveScreen(FieldHost host, string name)
    {
        System.IO.Directory.CreateDirectory(_capture);
        var image = await Grab(host);
        image.SavePng(System.IO.Path.Combine(_capture, name + ".png"));
        GD.Print($"FIELD_CAPTURE_OK: {System.IO.Path.Combine(_capture, name + ".png")} at frame {host.Frames}");
        return image;
    }

    /// <summary>
    /// Longplay 279.5 s: the Withered Ruins name card fully revealed and holding. The footage's picture there is the 320
    /// by 240 screen scaled to the whole 686 by 480 frame (its picture reaches both edges); the card's text (pixels with
    /// every channel above 200 in lines 75..150) spans frame columns 180..504 and lines 212..258, that is screen x
    /// 84..235 and lines 106..129, and its brightest pixels are white (255, 255, 255 the most common colour).
    /// </summary>
    private const double RuinsCardFull = 279.5;
    private const int CardFootageLeft = 84, CardFootageRight = 235, CardFootageTop = 106, CardFootageBottom = 129;

    /// <summary>
    /// The name card from pixels: the screen with the task draws and without them (the screen layer hidden for one
    /// rendered frame, the field not stepped), so the card is the pixels it changed. Its text (every channel above 200)
    /// must lie where the footage shows it, within 2 screen pixels, and be white there; it adds light (no channel darker).
    /// </summary>
    private async System.Threading.Tasks.Task CheckCardPixels(FieldHost host)
    {
        var card = host.World.Overlay.NameCard;
        Expect(host.World.Overlay.FindTask(9) >= 0 && card.Phase == 0 && card.Right >= 225,
            $"the name card holds fully revealed at longplay {RuinsCardFull} s (phase {card.Phase}, columns {card.Left}..{card.Right})");
        var with = await SaveScreen(host, "field_ruins_card");
        host.TaskDraws.Visible = false;
        var without = await SaveScreen(host, "field_ruins_nocard");
        host.TaskDraws.Visible = true;
        int left = int.MaxValue, right = -1, top = int.MaxValue, bottom = -1, changed = 0, darker = 0, white = 0, text = 0;
        for (int y = 0; y < with.GetHeight(); y++)
            for (int x = 0; x < with.GetWidth(); x++)
            {
                Color a = with.GetPixel(x, y), b = without.GetPixel(x, y);
                if (a.R8 < b.R8 - 2 || a.G8 < b.G8 - 2 || a.B8 < b.B8 - 2) darker++;
                if (a.R8 + a.G8 + a.B8 - b.R8 - b.G8 - b.B8 <= 24) continue;
                changed++;
                if (Math.Min(a.R8, Math.Min(a.G8, a.B8)) <= 200) continue;
                text++;
                if (a.R8 >= 250 && a.G8 >= 250 && a.B8 >= 250) white++;
                left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = Math.Max(bottom, y);
            }
        // Screen pixels of the 320 by 240 grid (the capture is twice its size).
        int l = left / 2, r = right / 2, t = top / 2, bt = bottom / 2;
        GD.Print($"FIELD_RUINS_CARD_PIXELS: the card changes {changed} pixels; its text ({text} pixels, {white} white) spans x {l}..{r}, lines {t}..{bt} "
            + $"(footage x {CardFootageLeft}..{CardFootageRight}, lines {CardFootageTop}..{CardFootageBottom}); {darker} pixels darker");
        Expect(text > 1000 && white > text / 4, $"the name card's text is drawn white over the ruins ({text} text pixels, {white} white)");
        Expect(darker == 0, $"the card is additive: {darker} pixels are darker with it");
        Expect(Math.Abs(l - CardFootageLeft) <= 2 && Math.Abs(r - CardFootageRight) <= 2 && Math.Abs(t - CardFootageTop) <= 2 && Math.Abs(bt - CardFootageBottom) <= 2,
            $"the name card's text spans x {l}..{r}, lines {t}..{bt}; the footage shows x {CardFootageLeft}..{CardFootageRight}, lines {CardFootageTop}..{CardFootageBottom}");
        GD.Print($"FIELD_CAPTURE_CARD_OK: {_checks} checks");
    }

    /// <summary>Prints the room, the camera and every actor's sprite, for comparing a capture with the footage.</summary>
    private static void Describe(FieldScene scene)
    {
        var world = scene.Host.World;
        var camera = world.Camera;
        GD.Print($"FIELD_VIEW: field {scene.Room.Room?.Index}, camera focus ({camera.FocusApplied.X >> 8}, {camera.FocusApplied.Y >> 8}, {camera.FocusApplied.Z >> 8}) pitch {camera.PitchApplied} yaw {camera.YawApplied} distance {camera.DistanceApplied}");
        foreach (var actor in world.Actors)
        {
            var sprite = scene.Actors.SpriteOf(actor);
            string shown = sprite != null && sprite.Visible ? sprite.Position.ToString() : "hidden";
            GD.Print($"FIELD_VIEW: actor {actor.Id} at ({actor.Position.X >> 8}, {actor.Position.Y >> 8}, {actor.Position.Z >> 8}) facing {actor.Facing}, shows {scene.Actors.Showing(actor)?.ToString() ?? "nothing"}, sprite {shown}");
        }
    }

    /// <summary>
    /// On a rendering display: the first window's first page with the truck interior, the actors and the camera live;
    /// the name entry 53 frames after it opens (longplay 238.5 s); the Withered Ruins at longplay 278 s. With
    /// <c>--capture=DIR</c> a picture is written as each moment is reached, named for the longplay second it lands on:
    /// the route from the title through the prologues (FieldContracts.Run) and the census's own marks
    /// (tools/longplay_census.py).
    /// </summary>
    private async void CaptureLoop()
    {
        try
        {
            var content = GetNode<RetailContent>("/root/RetailContent");
            var scene = Start(content);
            AddChild(scene);
            var host = scene.Host;
            // The moments to capture, in the order the run reaches them: the longplay second and the picture's name.
            foreach ((long at, string name) in new[] { (188L, "field_truck"), (212L, "field_briefing"), (238L, "field_name_entry"), (253L, "field_camp"), (282L, "field_ruins") })
            {
                if (at < 200)
                {
                    // The truck's drive: the footage's exterior runs from 186.4 s to 205.5 s (the truck seen
                    // from above on the dirt road with its dust wake, the camera orbiting to its side and in on
                    // the cab) and the picture fades out to black at 205.5 s; the truck's INTERIOR fades in from
                    // 207 s and the briefing's first page is drawn from 207.85 s. The checkpoint's picture is the
                    // interior with the Commander's briefing over the party, so the capture stops once that
                    // first page has been fully drawn.
                    Drive(scene, () => host.Messages.Phase == MessagePhase.Open && host.Messages.PageIndex == 0 && host.Messages.AwaitingButton
                        && OffsetOf(host.Slot, host.Messages.Message) == 0x1931, 90);
                }
                else if (at < 236)
                {
                    Drive(scene, () => host.Messages.Phase == MessagePhase.Open && host.Messages.PageIndex == 0 && host.Messages.AwaitingButton
                        && OffsetOf(host.Slot, host.Messages.Message) == 0x19F6, 60);
                }
                else if (at < 250)
                {
                    // The name entry: stop 53 frames after it opens (longplay 238.5 s).
                    long opened = -1;
                    Drive(scene, () => { if (scene.NameEntry.Shown && opened < 0) opened = host.Frames; return opened >= 0 && host.Frames >= opened + 53; }, 60);
                }
                else if (at < 270)
                {
                    // The camp: stop once its line-up window has been fully drawn, which is the moment the
                    // footage holds (longplay 256.8 s: the commander's two lines over the camp).
                    Drive(scene, () => host.Messages.Phase == MessagePhase.Open && host.Messages.PageIndex == 0 && host.Messages.AwaitingButton
                        && OffsetOf(host.Slot, host.Messages.Message) == 0x1C75, 90);
                }
                else
                {
                    // The ruins: run to the hand-over to slot 23, then to the first frame the player has control.
                    bool ruins = false;
                    host.SlotEntered += slot => ruins |= slot == 23;
                    Drive(scene, () => ruins, 150, stopOnFault: true);
                    FieldControlContracts.ToControl(scene);
                }
                await SaveScreen(host, name + ".t" + at);
            }
            GetTree().Quit(0);
        }
        catch (Exception error) { Fail(error.ToString()); }
    }
}
