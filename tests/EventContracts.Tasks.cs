// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Tests;

/// <summary>Checks of the task system: the launchers and handlers on synthetic state, and the retail handler tables.</summary>
public partial class EventContracts
{
    /// <summary>A synthetic slot whose image holds <paramref name="data"/> at offset 0x1000 (script address 0x6000).</summary>
    private static EventSlot DataSlot(params short[] data)
    {
        var image = Main().B(0x00).Slot(0x2000).Image.ToArray();
        for (int i = 0; i < data.Length; i++) BinaryPrimitives.WriteInt16LittleEndian(image.AsSpan(0x1000 + 2 * i), data[i]);
        return new EventSlot(7, image);
    }

    private void TaskChecks()
    {
        // cam_rotate_frames: a queue of keyframes; the shorter pitch way; 4095 wraps.
        var world = new FieldWorld();
        var overlay = world.Overlay; var camera = world.Camera;
        camera.SetAngles(100, 0, 500, 0);
        world.Variables[0] = 7;
        overlay.RotateCamera(camera, 3, 200, -1, 600, 4, 0);
        overlay.RotateCamera(camera, 3, -1, 1000, -1, 2, 0);
        Expect(overlay.Tasks[0] == 3 && overlay.Tasks[1] == 0 && overlay.RotationPending == 2, "rotate_frames starts its task once and queues keyframes");
        overlay.CameraRotateHandler(world, 0);
        Expect(camera is { PitchTarget: 125, DistanceTarget: 525, YawTarget: 0 }, "a keyframe steps the targets by (end - start) / frames");
        for (int i = 0; i < 3; i++) overlay.CameraRotateHandler(world, 0);
        Expect(camera is { PitchTarget: 200, DistanceTarget: 600 } && overlay.CameraRotateHandler(world, 0) && overlay.RotationIndex == 1,
            "after its frames the keyframe ends on its end values and the next one plays");
        overlay.CameraRotateHandler(world, 0);
        Expect(camera.YawTarget == 500, "the second keyframe starts at the first one's end; mode 0 turns upwards");
        overlay.CameraRotateHandler(world, 0);
        Expect(!overlay.CameraRotateHandler(world, 0) && camera.YawTarget == 1000 && world.Variables[0] == 0, "the last keyframe ends the task and clears var[0]");
        world = new FieldWorld(); overlay = world.Overlay; camera = world.Camera;
        camera.SetAngles(10, 0, 0, 0);
        overlay.RotateCamera(camera, 1, 4000, -1, -1, 1, 0);
        overlay.CameraRotateHandler(world, 0);
        Expect(camera is { PitchTarget: 4001, PitchApplied: 4106 }, "pitch takes the way through 4095 below the end and wraps the applied pitch");

        // cam_rotate_speed: a blend by a step, holding bit 0.
        world = new FieldWorld(); overlay = world.Overlay; camera = world.Camera;
        camera.SetAngles(0, 100, 1000, 0);
        overlay.EaseCamera(camera, 2, 1024, -1, -1, 1024, 0);
        Expect(overlay.Tasks[0] == 2 && overlay.Bit(FieldOverlay.EaseBit) == 1, "rotate_speed starts its task and sets bit 0");
        overlay.CameraEaseHandler(world, 0); overlay.CameraEaseHandler(world, 0);
        Expect(camera is { PitchTarget: 256, PitchApplied: 0, YawTarget: 100 }, "the target blends by the step; the applied value is left to easing");
        overlay.CameraEaseHandler(world, 0); overlay.CameraEaseHandler(world, 0);
        Expect(!overlay.CameraEaseHandler(world, 0) && camera.PitchTarget == 1024 && overlay.Bit(0) == 0 && overlay.Tasks[0] == 0, "at 4096 it ends on the end value and clears bit 0");
        camera.SetEase(1, 0);
        overlay.EaseCamera(camera, 2, -1, 4000, -1, 4096, 2);
        Expect(overlay.EaseEndYaw == -96, "mode 2 moves the end by 4096 when that is closer");
        overlay.CameraEaseHandler(world, 0);
        Expect(camera is { YawTarget: 100, YawApplied: 100 }, "a camera that follows at once gets the applied value too");
        overlay.EaseCamera(camera, 2, 0, 0, 0, 1, 0);
        Expect(overlay.Tasks[0] == 0, "a second call stops the task");

        // cam_move_frames: linear and eased moves of the focus; var[1] at the end.
        world = new FieldWorld(); overlay = world.Overlay; camera = world.Camera;
        world.Variables[1] = 7;
        overlay.MoveCamera(camera, 5, 4, 0, 0, 2, 0);
        overlay.CameraMoveHandler(world, 0); overlay.CameraMoveHandler(world, 0);
        Expect(camera.FocusTarget.X == 512 && camera.FocusApplied.X == 512, "a linear move blends by 4096 / frames and applies the focus");
        Expect(!overlay.CameraMoveHandler(world, 0) && camera.FocusTarget.X == 1024 && world.Variables[1] == 0, "the move ends on its end point and clears var[1]");
        overlay.Tasks[0] = 0;
        overlay.MoveCamera(camera, 5, 0, 8, 0, 2, 3);
        overlay.CameraMoveHandler(world, 0); overlay.CameraMoveHandler(world, 0);
        Expect(camera.FocusTarget.Y == (int)Math.Round(Math.Sin(Math.PI / 4) * 4096) * 2048 / 4096, "mode 3 eases along a quarter sine to an absolute point");

        // cam_move_curve: to an actor at a step; the last frame stops short.
        world = new FieldWorld(); overlay = world.Overlay; camera = world.Camera;
        world.Leader.Position.Set(2560, 0, 0);
        overlay.GlideCamera(world, 6, 0, 0, 0, 0, 2048, 0);
        overlay.CameraGlideHandler(world, 0);
        Expect(overlay.CameraGlideHandler(world, 0) == false && camera.FocusTarget.X == 1280 && world.Variables[0] == 0,
            "move_curve ends once t reaches 4096, its last focus the one for the previous t");

        // Tracking without an offset.
        world = new FieldWorld(); overlay = world.Overlay;
        world.Leader.Position.Set(5, 6, 7);
        overlay.TrackCameraSimply(4, 0);
        Expect(overlay.Tasks[0] == 4 && overlay.CameraTrackSimpleHandler(world, 0) && world.Camera.FocusTarget.Z == 7 && world.Camera.FocusApplied.Z == 0,
            "track_actor_simple eases toward its actor");

        // screen_shake.
        world = new FieldWorld(); overlay = world.Overlay;
        overlay.Shake(world, 1, 3, -2);
        overlay.ShakeHandler(world, 0);
        Expect(world is { DisplayX: 3, DisplayY: -2 }, "a shake moves the display offset");
        overlay.ShakeHandler(world, 0); overlay.ShakeHandler(world, 0);
        Expect(world is { DisplayX: 3, DisplayY: -2 }, "and back every other frame");
        overlay.Shake(world, 1, 0, 0);
        Expect(world is { DisplayX: 0, DisplayY: 0 } && overlay.Tasks[0] == 0, "stopping a shake resets the offset");

        // task_start_data: byte sequences with loops.
        world = new FieldWorld(); overlay = world.Overlay;
        var slot = DataSlot(125 << 8 | 5, 126 << 8 | 1);
        world.Variables[0] = 7;
        overlay.ShakePattern(slot, 2, 0x6000, 0);
        var seen = new List<int>();
        bool going = true;
        while (going && seen.Count < 10) { going = overlay.ShakePatternHandler(world, 0); seen.Add(world.DisplayX); }
        Expect(seen.SequenceEqual([5, 5, 0]) && world.Variables[0] == 0, "125 n repeats from the mark n times; 126 ends the channel and the task: " + string.Join(",", seen));

        // actor_arc_move.
        world = new FieldWorld(); overlay = world.Overlay;
        world.Actors.AddRange([new FieldActor { Id = 1 }, new FieldActor { Id = 3, Flags50 = 0x4000 }]);
        world.Actors[1].Position.Set(2560, 0, 0);
        slot = DataSlot(-1, -1, -1, 8, 0, 0);
        overlay.ArcMove(world, slot, 2, 3, 1024, 1, 0x6000, 0x6006);
        Expect(overlay.Tasks[0] == 2 && world.Actors[1].Flags50 == 0x4200, "an arc starts its task and marks the actor");
        var heights = new List<int>();
        for (int i = 0; i < 5; i++) { overlay.ArcHandler(world, 0); heights.Add(world.Actors[1].Position.Y); }
        Expect(heights.SequenceEqual([-256, -384, -384, -256, 0]) && world.Actors[1].Position.X == 18 << 8 && world.Actors[1].Flags50 == 0x4000,
            "the actor rises and falls to the end point relative to it: " + string.Join(",", heights));
        Expect(!overlay.ArcHandler(world, 0) && world.Variables[0] == 0, "the task ends the frame after the last jump");

        // The runner: a running id with no handler behaviour faults.
        world = new FieldWorld();
        world.Overlay.StartTask(9);
        try { world.Overlay.RunTasks(world, DataSlot()); Expect(false, "an id without a handler faults"); }
        catch (InvalidOperationException error) { Expect(error.Message.Contains("id 9"), error.Message); }
        world.Overlay.Tasks[0] = 0;
        world.Overlay.Draws.Add(new FieldGlow(1, 2, 3));
        world.Overlay.RunTasks(world, DataSlot());
        Expect(world.Overlay.Draws.Count == 0, "a frame's task draws start empty");

        // The event service: at most four requests wait; starting one clears the event flags, sets its flag and its actor.
        world = new FieldWorld();
        for (int entry = 1; entry <= 5; entry++) world.RequestEvent(entry, -1, -1);
        Expect(world.EventRequests.Count == FieldWorld.EventQueueLength && world.EventRequests.Peek().Entry == 1, "the event service queues four requests and drops the fifth");
        world.Flags[960] = 1; world.Flags[973] = 1; world.Flags[965] = 1;
        world.StartEvent(40, 3);
        Expect(world.Flags[960] == 0 && world.Flags[973] == 0 && world.Flags[965] == 1 && world.Flags[40] == 1 && world.RunningActor == 3,
            "an event's start clears flags 960-964, 969, 972 and 973, sets its flag and runs as its actor");
    }

    /// <summary>
    /// The task part of the gate: every slot's handler table; for the launcher call sites with a constant id, the
    /// handlers their ids select and whether they have a behaviour. <c>--task-handlers=FILE</c> also writes every
    /// handler with its fingerprint.
    /// </summary>
    private static void TaskGate(RetailInstallation installation, IReadOnlyCollection<EventNativeSite> resolved)
    {
        var lines = new List<string> { "slot\tid\taddress\tfingerprint\tbehaviour" };
        int slots = EventSlot.Count(installation), tables = 0, entries = 0, nulls = 0, named = 0;
        var launchers = new HashSet<string> { "cam_track_actor", "cam_track_actor_simple", "cam_rotate_frames", "cam_rotate_speed", "cam_move_frames",
            "cam_move_curve", "screen_shake", "task_start_data", "actor_arc_move", "task_toggle", "task_start_inline" };
        var outcome = new Dictionary<string, (int Behaviour, int None, int Dynamic)>();
        var bySlot = resolved.GroupBy(site => site.Slot).ToDictionary(group => group.Key, group => group.ToList());
        for (int index = 0; index < slots; index++)
        {
            var slot = EventSlot.Read(installation, index);
            var handlers = slot.TaskHandlers;
            if (handlers.Length > 0) tables++;
            for (int i = 0; i < handlers.Length; i++)
            {
                entries++;
                if (handlers[i] == 0) { nulls++; continue; }
                ulong? fingerprint = slot.NativeFingerprint(handlers[i]);
                string? name = fingerprint is { } known ? FieldOverlay.TaskHandlerName(known) : null;
                if (name != null) named++;
                lines.Add($"{index}\t{i + 1}\t0x{handlers[i]:X8}\t{(fingerprint is { } f ? $"0x{f:x16}" : "-")}\t{name ?? "-"}");
            }
            foreach (var site in bySlot.GetValueOrDefault(index) ?? [])
            {
                string launcher = EventCompiler.NativeName(site.Fingerprint!.Value)!;
                if (!launchers.Contains(launcher)) continue;
                var bytes = slot.Image.Span[(site.Offset + 6)..];
                var counts = outcome.GetValueOrDefault(launcher);
                if (bytes[0] != 0x10) counts.Dynamic++;
                else if (FieldOverlay.TaskHandlerFingerprint(slot, BinaryPrimitives.ReadInt16LittleEndian(bytes[1..])) is { } handler
                         && FieldOverlay.TaskHandlerName(handler) != null) counts.Behaviour++;
                else counts.None++;
                outcome[launcher] = counts;
            }
        }
        GD.Print($"TASK_GATE: {tables} slots with a task handler table, {entries} entries ({nulls} unused), {named} with a behaviour");
        foreach (var (launcher, counts) in outcome.OrderByDescending(pair => pair.Value.Behaviour + pair.Value.None))
            GD.Print($"  {launcher,-24} sites: {counts.Behaviour,4} start a handler with a behaviour, {counts.None,4} one without, {counts.Dynamic,3} a computed id");
        if (named < 300) throw new InvalidOperationException($"only {named} handler table entries have a behaviour; a handler fingerprint list is wrong");
        if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--task-handlers=", StringComparison.Ordinal)) is { } dump)
            System.IO.File.WriteAllLines(dump["--task-handlers=".Length..], lines);
    }
}
