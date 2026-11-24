// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Formats;
using Wol.Games.Wild2.Installation;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Scenes;
using Wol.Games.Wild2.Scenes.Field;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// The field host on slot 70, Ashley's opening, from its init script through the truck briefing's first five
/// messages, on recording room, actor and camera seams. The host runs frame by frame; Cross is pressed when each page
/// has been up as long as it was in the reference footage, and every window's outline, every page and every close are
/// timed against the footage's beats (longplay seconds, converted to 60 Hz frames from the first window's outline).
/// The messages are identified by their offsets in the installed slot, decoded here, so no disc text is in the check.
/// Arguments: <c>--install-root=</c>; <c>--capture=DIR</c> (on a rendering display) saves the first page of the first
/// window and the frame the footage shows, for comparison.
/// </summary>
public partial class FieldContracts : Node
{
    /// <summary>One window of the footage: the message's offset in slot 70, its outline's first frame, and each page's
    /// appearance and the button that left it, in longplay seconds (beats of the truck briefing, A2).</summary>
    private sealed record Beat(int Offset, double Outline, (double Shown, double Button)[] Pages, string Gap);

    private static readonly Beat[] Briefing =
    [
        new(0x1931, 207.417, [(207.85, 210.567), (210.733, 214.2), (214.367, 217.05)], "fade-in, 0x0E 20"),
        new(0x19F6, 218.05, [(218.45, 222.2)], "0x04, 0x0E 20"),
        new(0x1A51, 223.067, [(223.5, 227.883)], "0x04, motion, 0x0E -4 (motion end), 0x0E 8"),
        new(0x1AB7, 228.483, [(228.917, 231.683), (231.85, 232.85)], "0x04"),
        new(0x1B16, 233.483, [(233.933, 236.133)], "0x04, 0x0E -13 (steps)"),
    ];
    private const int Tolerance = 2;

    private string _capture = "";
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
            else CallDeferred(MethodName.Capture);
        }
        catch (Exception error) { Fail(error.Message); }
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

    // ---- recording seams --------------------------------------------------------------------------------------------

    /// <summary>A room that records what it is told and stands on flat ground.</summary>
    private sealed class Room : IFieldRoom
    {
        public readonly List<string> Calls = new();
        public void Enter(in FieldEntry entry) => Calls.Add($"enter {entry.Field}");
        public void Change(in RoomChange change) => Calls.Add($"room {change.Room}");
        public void SetTileAnimation(in TileAnimation animation) => Calls.Add($"tiles {animation.Index}");
        public void UseMarker(in FieldMarker marker) => Calls.Add($"marker {marker.Marker}");
        public void EditClut(in ClutEdit edit) => Calls.Add("clut");
        public int GroundHeight(int x, int y, int z, int mode) => 0;
    }

    /// <summary>Actors whose motions end at once and that hold no scene or world objects.</summary>
    private sealed class Actors : IFieldActors
    {
        public readonly List<string> Calls = new();
        public void Add(FieldActor actor, EventRecord? record) => Calls.Add($"add {actor.Id} model {record?.Model}");
        public void Show(FieldActor actor, bool shown) => Calls.Add($"show {actor.Id} {shown}");
        public void PlayMotion(FieldActor actor, ActorMotion motion, int mode) => Calls.Add($"motion {actor.Id} {motion.Id}");
        public void RestartMotion(FieldActor actor) { }
        public void ToggleMotionPause(FieldActor actor) { }
        public bool MotionEnded(FieldActor actor) => true;
        public void StartGuidedMove(in GuidedMove move) { }
        public bool GuidedMoveRunning => false;
        public void SetSceneObjectRate(in SceneObjectRate rate) { }
        public void PlaySceneObjectAnimation(in SceneObjectAnimation animation) { }
        public bool SceneObjectDone(int id) => true;
        public void RequestSharedAnimations(int set) { }
        public bool SharedAnimationsLoaded => true;
        public void PlaceWorldObject(in WorldObject placement) { }
        public void Frame(FieldWorld world, IFieldCamera camera) { }
    }

    /// <summary>A camera that keeps its yaw within a turn, whose applied values take their targets at once and that projects nothing.</summary>
    private sealed class Camera : IFieldCamera
    {
        public void Frame(FieldCamera camera)
        {
            camera.YawTarget &= 0xFFF;
            camera.DistanceApplied = camera.DistanceTarget; camera.PitchApplied = camera.PitchTarget; camera.YawApplied = camera.YawTarget;
            camera.FocusApplied.CopyFrom(camera.FocusTarget); camera.AuxiliaryApplied.CopyFrom(camera.AuxiliaryTarget);
        }

        public Vector2? Project(int x, int y, int z) => null;
    }

    // ---- the run ------------------------------------------------------------------------------------------------------

    /// <summary>What the window did, frame by frame: (frame, event, message offset or -1, page).</summary>
    private readonly List<(long Frame, string Event, int Offset, int Page)> _timeline = new();

    private (FieldHost Host, EventSlot Slot) Start(RetailContent content)
    {
        var slot = EventSlot.Read(new RetailInstallation(content.GlobalRoot), 70);
        var host = new FieldHost { Manual = true };
        AddChild(host);
        host.Attach(new Room(), new Actors(), new Camera(), null);
        host.Load(slot, new FieldWorld(), new WindowArt(content.Title, content.MenuSkin));
        return (host, slot);
    }

    /// <summary>The offset in the slot of the message the window shows, matched by its decoded text.</summary>
    private static int OffsetOf(EventSlot slot, FieldMessage? message)
    {
        if (message == null) return -1;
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

    /// <summary>Runs frames until the fifth window has closed, pressing Cross after each page's footage dwell.</summary>
    private void Drive(FieldHost host, EventSlot slot, Func<long, bool>? stop = null)
    {
        var phase = MessagePhase.Closed;
        ScreenFade? fade = null;
        int page = -1;
        bool awaiting = false;
        long pressAt = -1;
        int box = -1;
        for (long limit = 0; limit < 60 * 120; limit++)
        {
            if (stop?.Invoke(host.Frames) == true) return;
            if (pressAt >= 0 && host.Frames >= pressAt)
            {
                pressAt = -1;
                Expect(host.Messages.Press(new InputEventAction { Action = "ps_cross", Pressed = true }), $"Cross is taken at frame {host.Frames}");
                _timeline.Add((host.Frames, "button", OffsetOf(slot, host.Messages.Message), host.Messages.PageIndex));
            }
            host.Frame();
            if (host.Fault != null) throw new InvalidOperationException($"the field faulted at frame {host.Frames}: {host.Fault.Message}");
            if (host.FadeCommand != fade)
            {
                fade = host.FadeCommand;
                _timeline.Add((host.Frames, fade is { } f ? $"fade {f.From.Red}->{f.To.Red}/{f.Step}" : "fade off", -1, -1));
            }
            var window = host.Messages;
            if (window.Phase != phase)
            {
                if (window.Phase == MessagePhase.Opening) box++;
                _timeline.Add((host.Frames, window.Phase.ToString().ToLowerInvariant(), OffsetOf(slot, window.Message), -1));
                phase = window.Phase;
                if (phase == MessagePhase.Closed && box == Briefing.Length - 1) return;
            }
            if (window.PageShown != page)
            {
                page = window.PageShown;
                if (page >= 0) _timeline.Add((host.Frames, "page", OffsetOf(slot, window.Message), page));
            }
            if (window.AwaitingButton && !awaiting && box >= 0 && box < Briefing.Length)
            {
                var beat = Briefing[box];
                int index = Math.Max(0, window.PageIndex);
                if (index < beat.Pages.Length)
                {
                    var (shown, button) = beat.Pages[index];
                    long shownAt = _timeline.Last(e => e.Event == "page").Frame;
                    pressAt = shownAt + Frames(button - shown);
                }
            }
            awaiting = window.AwaitingButton;
        }
        foreach (var entry in _timeline) GD.Print($"  frame {entry.Frame,5}  {entry.Event,-9} +0x{entry.Offset:X4} {entry.Page}");
        throw new InvalidOperationException($"the briefing did not reach its fifth window's close in two minutes: entry 0 is {host.Runtime.Status(0)} at instruction {host.Runtime.Instruction(0)}, waits {string.Join(", ", host.Waits.Select(w => w.Kind))}, window {host.Messages.Phase}, fade {host.FadeColour}");
    }

    private static long Frames(double seconds) => (long)Math.Round(seconds * 60);

    private void Run(RetailContent content)
    {
        var (host, slot) = Start(content);
        Drive(host, slot);
        foreach (var entry in _timeline) GD.Print($"  frame {entry.Frame,5}  {entry.Event,-9} {(entry.Offset >= 0 ? $"+0x{entry.Offset:X4}" : "-"),-8} {(entry.Page >= 0 ? $"page {entry.Page + 1}" : "")}");

        // The truck's drive: from its fade-in to its fade-out, the drive's waits (the fade, 0x0E 120, the camera orbit's
        // 448 frames that clear var[0]) against the footage's 182.8 s to 201.767 s. Within 15 frames: the footage times
        // the fades by brightness, and the room load after it is the room node's.
        var fades = _timeline.Where(e => e.Event.StartsWith("fade ", StringComparison.Ordinal) && e.Event != "fade off").ToList();
        Expect(fades.Count >= 4, "the drive fades in and out and the interior fades in");
        long drive = fades[2].Frame - fades[1].Frame, footageDrive = Frames(201.767 - 182.8);
        Expect(Math.Abs(drive - footageDrive) <= 15, $"the truck's drive lasts {drive} frames from fade-in to fade-out; the footage shows {footageDrive}");
        GD.Print($"FIELD_DRIVE: {drive} frames from the exterior's fade-in to its fade-out (footage {footageDrive})");

        // The windows open in the footage's order.
        var outlines = _timeline.Where(e => e.Event == "opening").ToList();
        Expect(outlines.Count == Briefing.Length && outlines.Select(e => e.Offset).SequenceEqual(Briefing.Select(b => b.Offset)),
            "the five windows open in the footage's order: " + string.Join(", ", outlines.Select(e => $"+0x{e.Offset:X4}")));

        // Each window's pages and close, and the gap to the next window, against the footage, from its own outline.
        long origin = outlines[0].Frame;
        for (int box = 0; box < Briefing.Length; box++)
        {
            var beat = Briefing[box];
            long outline = outlines[box].Frame;
            var pages = _timeline.Where(e => e.Event == "page" && e.Offset == beat.Offset).ToList();
            var buttons = _timeline.Where(e => e.Event == "button" && e.Offset == beat.Offset).ToList();
            Expect(pages.Count == beat.Pages.Length && buttons.Count == beat.Pages.Length, $"+0x{beat.Offset:X4} shows {beat.Pages.Length} pages, each left by Cross");
            for (int i = 0; i < beat.Pages.Length; i++)
            {
                long expected = i == 0 ? Frames(beat.Pages[0].Shown - beat.Outline) : Frames(beat.Pages[i].Shown - beat.Pages[i - 1].Button);
                long actual = pages[i].Frame - (i == 0 ? outline : buttons[i - 1].Frame);
                Expect(Math.Abs(actual - expected) <= Tolerance,
                    $"+0x{beat.Offset:X4} page {i + 1} appears {actual} frames after its {(i == 0 ? "outline" : "button")}; the footage shows {expected}");
            }
            if (box + 1 < Briefing.Length)
            {
                var next = Briefing[box + 1];
                long expected = Frames(next.Outline - beat.Pages[^1].Button);
                long actual = outlines[box + 1].Frame - buttons[^1].Frame;
                // The recording actors end motions at once; the footage's motion before +0x1A51 takes the rest.
                bool motion = next.Gap.Contains("motion end", StringComparison.Ordinal);
                Expect(motion ? actual <= expected : Math.Abs(actual - expected) <= Tolerance,
                    $"+0x{next.Offset:X4}'s outline starts {actual} frames after +0x{beat.Offset:X4}'s last button ({next.Gap}); the footage shows {expected}");
                GD.Print($"FIELD_GAP: +0x{beat.Offset:X4} -> +0x{next.Offset:X4}: {actual} frames (footage {expected}; {next.Gap})");
            }
            GD.Print($"FIELD_WINDOW: +0x{beat.Offset:X4} outline at {outline - origin} (footage {Frames(beat.Outline - Briefing[0].Outline)})");
        }
        GD.Print($"FIELD_CONTRACTS_OK: {_checks} checks; slot 70 from its init through five windows, timed against the footage within {Tolerance} frames");
    }

    // ---- capture --------------------------------------------------------------------------------------------------------

    /// <summary>On a rendering display: runs to the first window's first page and saves the screen.</summary>
    private async void Capture()
    {
        try
        {
            var content = GetNode<RetailContent>("/root/RetailContent");
            var (host, slot) = Start(content);
            // Stop once the first page has been fully drawn for a few frames (the footage frame t208 is mid-page).
            Drive(host, slot, frame => host.Messages.Phase == MessagePhase.Open && host.Messages.PageIndex == 0 && host.Messages.AwaitingButton);
            for (int i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            System.IO.Directory.CreateDirectory(_capture);
            var image = host.Screen.GetTexture().GetImage();
            image.Convert(Image.Format.Rgba8);
            image.SavePng(System.IO.Path.Combine(_capture, "field_first_window.png"));
            GD.Print($"FIELD_CAPTURE_OK: {System.IO.Path.Combine(_capture, "field_first_window.png")} at frame {host.Frames}");
            GetTree().Quit(0);
        }
        catch (Exception error) { Fail(error.Message); }
    }
}
