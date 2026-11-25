// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// Player control: the leader under the pad (<see cref="LeaderMovement"/>, through the room's collision), the camera
/// following it, Cross on an actor or object (talk) and walking into a touch area, both started as events through the
/// executable's event service (<see cref="FieldWorld.RequestEvent"/>); and the room's record actors placed at their markers.
/// </summary>
/// <remarks>
/// <para><b>When the player has control.</b> Once a game frame, after the tasks and the event service: the player has
/// control when <see cref="ControlEnabled"/> is set, entry 0 has started, no event runs (entry 0 or the last requested
/// event has ended) and none is queued, no message window is open, no game screen, fade or field transition runs, and nothing waits.
/// Retail takes control away while an event runs: the footage's leader stands still through every conversation and
/// moves again on the frame its window has closed. A scripted dash (<see cref="FieldWorld.Dash"/> mode 1 with length
/// 4096, as player.dash and player.dash_forward start it) moves the leader without control and ends its mode when it ends.</para>
/// <para><b>Camera.</b> While the leader moves under control or dashes, and the camera is not held
/// (<see cref="FieldWorld.CameraHeld"/>), the camera's focus is the leader's position, target and applied: the footage
/// keeps the leader at one screen point in every walking and dashing frame of the Withered Ruins.</para>
/// <para><b>Talk</b> (Cross newly pressed with control): the nearest actor of the table with a talk record
/// (<see cref="EventTrigger.Talk"/>), shown, or marker of such a record (objects the room places but no actor shows),
/// within <see cref="TalkReach"/> units and 45° of the leader's facing; its record's entry is requested as an event with
/// the actor as the running actor. <b>Touch</b>: a marker of a touch record (<see cref="EventTrigger.Touch"/>) whose
/// square of half-side <see cref="TouchReach"/> the leader enters (it was outside the frame before; standing inside when
/// control starts does not count); its entry is requested. The reach, the angle and the square are not established (the
/// executable's tests were not read); they fit the ruins' corridors (64 units wide, their exits' markers at the ends).</para>
/// </remarks>
public partial class FieldHost
{
    /// <summary>How far ahead the leader talks to an actor or object (whole field units).</summary>
    public const int TalkReach = 32;
    /// <summary>The half side of a touch area's square around its marker (whole field units).</summary>
    public const int TouchReach = 32;

    /// <summary>The leader's movement rules and state.</summary>
    public LeaderMovement Movement { get; } = new();

    /// <summary>
    /// Whether the player may take control when the field allows it (see the remarks); true by default. The game sets it
    /// false around screens of its own; checks use it to hold the leader.
    /// </summary>
    public bool ControlEnabled { get; set; } = true;

    /// <summary>
    /// The pad for the next game frames, replacing the input actions while set (checks drive the field with it). Its
    /// <see cref="FieldPad.Confirm"/> counts as a press on each game frame it is set.
    /// </summary>
    public FieldPad? PadOverride { get; set; }

    /// <summary>True on the game frames the player has control (see the remarks).</summary>
    public bool HasControl { get; private set; }

    /// <summary>The record and the actor (table index, −1 none) of the last talk, for the checks.</summary>
    public (int Record, int Actor)? LastTalk { get; private set; }
    /// <summary>The record of the last touch area entered, for the checks.</summary>
    public int? LastTouch { get; private set; }

    private readonly HashSet<int> _inside = new();
    private bool _confirmHeld, _hadControl;

    /// <summary>The pad now: <see cref="PadOverride"/>, else the d-pad, Circle (dash) and Cross.</summary>
    private FieldPad ReadPad()
    {
        if (PadOverride is { } pad) return pad;
        int direction = FieldPad.FromButtons(Input.IsActionPressed("ps_up"), Input.IsActionPressed("ps_down"),
            Input.IsActionPressed("ps_left"), Input.IsActionPressed("ps_right"));
        bool cross = Input.IsActionPressed("ps_cross");
        bool pressed = cross && !_confirmHeld;
        _confirmHeld = cross;
        return new FieldPad(direction, Input.IsActionPressed("ps_circle"), pressed);
    }

    private bool ControlAllowed() =>
        ControlEnabled && _fieldStarted && (_event < 0 || Runtime.Status(_event) is FlowStatus.Complete or FlowStatus.Cancelled)
        && World.EventRequests.Count == 0 && Messages.Phase == MessagePhase.Closed && _systemScreen == null && !FadeRunning
        && _waits.Count == 0 && _handOver == null && _transition == null;

    /// <summary>One game frame of player control (see the remarks), after the tasks and the event service.</summary>
    private void ControlFrame()
    {
        var leader = World.Leader;
        var dash = World.Dash;
        // The pad is read every frame, so a Cross held from a closing window is not a new press.
        var read = ReadPad();
        if (dash.Mode != 0 && dash.Length != 0 && !Movement.ScriptedDash) Movement.StartScriptedDash(dash.Direction);
        bool scripted = Movement.ScriptedDash;
        HasControl = !scripted && ControlAllowed();
        if (!HasControl && !scripted)
        {
            if (_hadControl) Movement.Stop();
            _hadControl = false;
            return;
        }
        if (HasControl && !_hadControl)
        {
            // Control starts: the leader's facing is the movement's, and the areas it stands in do not fire.
            if (leader.Facing.Kind == ActorFacingKind.Direction) Movement.Facing = leader.Facing.Direction;
            _inside.Clear();
            foreach (var (record, x, y, z) in Areas(EventTrigger.Touch)) if (InArea(x, y, z)) _inside.Add(record);
        }
        _hadControl = HasControl;
        var pad = HasControl ? read : FieldPad.None;
        int px = leader.Position.X, py = leader.Position.Y, pz = leader.Position.Z;
        var collision = _room.Room?.Collision;
        Movement.Step(ref px, ref py, ref pz, pad, World.Camera.YawApplied, collision, Obstacle);
        leader.Position.Set(px, py, pz);
        if (Movement.Speed > 0 || pad.Direction >= 0) leader.Facing = new ActorFacing(ActorFacingKind.Direction, Movement.Facing);
        if (Movement.Oops) World.LeaderOops = 1;
        if (scripted)
        {
            if (!Movement.ScriptedDash) dash.Mode = 0;
        }
        else
        {
            dash.Mode = Movement.Dashing ? 1 : 0;
            dash.Speed = Movement.Dashing ? 8 : 0;
            dash.Length = 0;
            if (pad.Direction >= 0) dash.Direction = pad.Direction;
        }
        if ((World.FieldMode & FieldWorld.CameraHeld) == 0) World.Camera.Focus(px, py, pz, 0);
        if (!HasControl) return;
        if (pad.Confirm && TalkTarget() is var (talked, actor)) { LastTalk = (talked, actor); World.RequestEvent(Slot.Records[talked].Entry, -1, actor); return; }
        foreach (var (record, x, y, z) in Areas(EventTrigger.Touch))
        {
            bool inside = InArea(x, y, z);
            if (inside && _inside.Add(record)) { LastTouch = record; World.RequestEvent(Slot.Records[record].Entry, -1, -1); }
            else if (!inside) _inside.Remove(record);
        }
    }

    /// <summary>Whether the leader stands in the touch square around (x, y, z), whole units.</summary>
    private bool InArea(int x, int y, int z)
    {
        var at = World.Leader.Position;
        return Math.Abs((at.X >> 8) - x) < TouchReach && Math.Abs((at.Z >> 8) - z) < TouchReach && Math.Abs((at.Y >> 8) - y) <= RoomCollision.MoveReach;
    }

    /// <summary>The room's markers of the running slot's records with the given trigger.</summary>
    private IEnumerable<(int Record, int X, int Y, int Z)> Areas(EventTrigger trigger)
    {
        if (_room.Room is not { } room) yield break;
        foreach (var marker in room.Markers)
            if (marker.Record < Slot.Records.Length && Slot.Records[marker.Record].Trigger == trigger)
                yield return (marker.Record, marker.X, marker.Y, marker.Z);
    }

    /// <summary>Whether a whole-unit point lies in another shown actor's box (<see cref="FieldActor.BoxSizeX"/>, <see cref="FieldActor.BoxSizeZ"/>).</summary>
    private bool Obstacle(int x, int z)
    {
        foreach (var actor in World.Actors)
        {
            if (ReferenceEquals(actor, World.Leader) || actor.BoxSizeX == 0 || actor.BoxSizeZ == 0 || !_actors.Shown(actor)) continue;
            if (Math.Abs(x - (actor.Position.X >> 8)) * 2 < actor.BoxSizeX && Math.Abs(z - (actor.Position.Z >> 8)) * 2 < actor.BoxSizeZ) return true;
        }
        return false;
    }

    /// <summary>The talk record (and actor table index, −1 for a marker) the leader faces within reach, nearest first.</summary>
    private (int Record, int Actor)? TalkTarget()
    {
        var at = World.Leader.Position;
        int lx = at.X >> 8, lz = at.Z >> 8;
        double facing = Movement.Facing * Math.Tau / 16;
        (int, int)? best = null;
        double bestDistance = double.MaxValue;
        void Consider(int record, int actor, int x, int z)
        {
            double dx = x - lx, dz = z - lz, distance = Math.Sqrt(dx * dx + dz * dz);
            if (distance > TalkReach || distance >= bestDistance) return;
            double off = Math.Abs(Math.IEEERemainder(Math.Atan2(dx, dz) - facing, Math.Tau));
            if (distance > 0 && off > Math.PI / 4) return;
            best = (record, actor); bestDistance = distance;
        }
        for (int i = 0; i < World.Actors.Count; i++)
        {
            var actor = World.Actors[i];
            if (ReferenceEquals(actor, World.Leader) || actor.Id >= Slot.Records.Length || Slot.Records[actor.Id].Trigger != EventTrigger.Talk || !_actors.Shown(actor)) continue;
            Consider(actor.Id, i, actor.Position.X >> 8, actor.Position.Z >> 8);
        }
        foreach (var (record, x, _, z) in Areas(EventTrigger.Talk))
            if (!World.Actors.Exists(actor => actor.Id == record && !ReferenceEquals(actor, World.Leader))) Consider(record, -1, x, z);
        return best;
    }

    /// <summary>
    /// The room's record actors: each marker of the running slot whose record is an actor (kind bit 6) with a motion and
    /// is not in the table yet joins it at the marker, on the ground there, shown. Retail shows them without a script:
    /// slot 23's init and entry 0 never place the four Musketeers the footage shows in the ruins' entrance (records
    /// 60–63, at markers 60–63). Called when a room is entered and when a slot takes over.
    /// </summary>
    private void PlaceRecordActors()
    {
        if (_room.Room is not { } room || Slot == null) return;
        foreach (var marker in room.Markers)
        {
            if (marker.Record >= Slot.Records.Length) continue;
            var record = Slot.Records[marker.Record];
            if ((record.Kind & 0x40) == 0 || record.Model < 0 || World.Actors.Exists(actor => actor.Id == marker.Record && !ReferenceEquals(actor, World.Leader))) continue;
            int y = room.Collision?.Ground(marker.X, marker.Y, marker.Z, RoomCollision.MoveReach) ?? marker.Y;
            var added = new FieldActor { Id = (byte)marker.Record };
            added.Position.Set(marker.X << 8, y << 8, marker.Z << 8);
            World.Actors.Add(added);
            _actors.Add(added, record);
            _actors.Show(added, true);
        }
    }
}
