// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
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
/// keeps the leader at one screen point in every walking and dashing frame of the Withered Ruins. A script's step list
/// moves the leader with the camera where the script put it: the footage's town of Meria holds its view of the square
/// while the leader walks out of the bakery to the orphans (longplay 5641 to 5645 s, the camera's focus at (1232, -32,
/// 784) the whole while).</para>
/// <para><b>A script's walk.</b> A step list on the leader is its input, and it moves at the speed its actor record holds
/// (opcode 0x19's speed), not at the player's walk speed (<see cref="LeaderMovement"/>): the footage's town of Meria has
/// the leader walk out of the bakery at two units a tick and stop at the doorstep at (1229, -32, 802), which the walk
/// at that speed reaches (1232, -32, 804).</para>
/// <para><b>Talk</b> (Cross newly pressed with control): the nearest actor of the table with a talk record
/// (<see cref="EventTrigger.Talk"/>), shown, or marker of such a record (objects the room places but no actor shows),
/// within <see cref="TalkReach"/> units and 45° of the leader's facing; its record's entry is requested as an event with
/// the actor as the running actor, the record as the running record and the talk flag (<see cref="FieldWorld.TalkFlag"/>). <b>Touch</b>: a marker of a touch record (<see cref="EventTrigger.Touch"/>) whose
/// square of half-side <see cref="TouchReach"/> the leader enters (it was outside the frame before; standing inside when
/// control starts does not count); its entry is requested. The reach, the angle and the square are not established (the
/// executable's tests were not read); they fit the ruins' corridors (64 units wide, their exits' markers at the ends).</para>
/// </remarks>
public partial class FieldHost
{
    /// <summary>How far ahead the leader talks to an actor or object (whole field units).</summary>
    public const int TalkReach = 32;
    /// <summary>How far ahead the leader's point that meets an actor's box lies (whole field units; not established,
    /// the movement's own probes reach 16 ahead).</summary>
    public const int ProbeReach = 16;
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
    /// <summary>Frames the player has left the pad alone under control (the Screensaver's count).</summary>
    public int IdleFrames { get; set; }

    /// <summary>True on the game frames the player has control (see the remarks).</summary>
    public bool HasControl { get; private set; }

    /// <summary>The record and the actor (table index, −1 none) of the last talk, for the checks.</summary>
    public (int Record, int Actor)? LastTalk { get; private set; }
    /// <summary>The record of the last touch area entered, for the checks.</summary>
    public int? LastTouch { get; private set; }

    /// <summary>The touch areas the leader stands in, by marker (a record may have several: slot 23's gem 139 has ten).</summary>
    private readonly HashSet<(int Record, int X, int Y, int Z)> _inside = new();
    private bool _confirmHeld, _toolHeld, _hadControl;

    /// <summary>The pad now: <see cref="PadOverride"/>, else the d-pad, the Dash action (System's Controller; the
    /// cross by default), Cross and Square (the tool).</summary>
    private FieldPad ReadPad()
    {
        if (PadOverride is { } pad) return pad;
        int direction = FieldPad.FromButtons(Input.IsActionPressed("ps_up"), Input.IsActionPressed("ps_down"),
            Input.IsActionPressed("ps_left"), Input.IsActionPressed("ps_right"));
        bool cross = Input.IsActionPressed("ps_cross");
        bool pressed = cross && !_confirmHeld;
        _confirmHeld = cross;
        bool square = Input.IsActionPressed("ps_square");
        bool tool = square && !_toolHeld;
        _toolHeld = square;
        // Dash: its own action (System's Controller; the retail default is the cross, 0x800EBC10).
        Wol.Games.Wild2.Runtime.PadMap.Ensure();
        return new FieldPad(direction, Input.IsActionPressed("wa2_dash"), pressed, tool);
    }

    private bool ControlAllowed() =>
        ControlEnabled && _fieldStarted && (_event < 0 || Runtime.Status(_event) is FlowStatus.Complete or FlowStatus.Cancelled)
        && InitIdle
        && World.EventRequests.Count == 0 && Messages.Phase == MessagePhase.Closed && _systemScreen == null && !FadeRunning
        && _waits.Count == 0 && _handOver == null && _transition == null && World.Encounters.Sign == EncounterSign.None && Battle == null
        && !Movement.InAir;

    /// <summary>What keeps the player from control now (the terms of <see cref="ControlAllowed"/> that fail), for checks
    /// and fault reports; empty when nothing does.</summary>
    public string ControlBlockers
    {
        get
        {
            var reasons = new System.Collections.Generic.List<string>();
            if (!ControlEnabled) reasons.Add("control disabled");
            if (!_fieldStarted) reasons.Add("field not started");
            if (_event >= 0 && Runtime.Status(_event) is not (FlowStatus.Complete or FlowStatus.Cancelled)) reasons.Add($"event program {_event} running ({Runtime.Status(_event)})");
            if (!InitIdle) reasons.Add($"init program running ({Runtime.Status(_initProgram)})");
            if (World.EventRequests.Count > 0) reasons.Add($"{World.EventRequests.Count} event requests");
            if (Messages.Phase != MessagePhase.Closed) reasons.Add($"message {Messages.Phase}");
            if (_systemScreen != null) reasons.Add("system screen");
            if (FadeRunning) reasons.Add("fade");
            if (_waits.Count > 0) reasons.Add($"waits: {string.Join(", ", _waits.Select(wait => wait.ToString()))}");
            if (_handOver != null) reasons.Add("hand-over");
            if (_transition != null) reasons.Add("transition");
            if (Battle != null) reasons.Add("battle");
            if (Movement.InAir) reasons.Add("in air");
            return string.Join("; ", reasons);
        }
    }

    /// <summary>The game flags the movement obeys (see <see cref="LeaderRules"/>).</summary>
    private LeaderRules Rules => new(World.Flags[1015] != 0, World.Flags[971] != 0, World.Flags[982] != 0, Terrain: OnWorldMap);

    /// <summary>One game frame of player control (see the remarks), after the tasks and the event service.</summary>
    private void ControlFrame()
    {
        var leader = World.Leader;
        var dash = World.Dash;
        Movement.State = World.LeaderState;
        // The pad is read every frame, so a Cross held from a closing window is not a new press.
        var read = ReadPad();
        if (dash.Mode != 0 && dash.Length != 0 && !Movement.ScriptedDash && !Movement.InAir && !_dashInAir) Movement.StartScriptedDash(dash.Direction);
        var listed = ListedInput();
        bool scripted = Movement.ScriptedDash || listed != null;
        // A leap or a fall runs on its own, with or without control.
        bool flying = Movement.InAir;
        HasControl = !scripted && ControlAllowed();
        // The Screensaver's idle count (gp+0x29C, 0x8002A390): frames under control with no button held while a saver is
        // chosen; any button, or no control, starts it again (0x8002BB54).
        bool idle = HasControl && World.Settings[FieldWorld.ScreensaverSetting] != 0
            && (PadOverride is { } overridden ? overridden == FieldPad.None : !Input.IsAnythingPressed());
        IdleFrames = idle ? IdleFrames + 1 : 0;
        if (!HasControl && !scripted && !flying)
        {
            if (_hadControl) Movement.Stop();
            _hadControl = false;
            FallOutFrame();
            return;
        }
        if (HasControl && !_hadControl)
        {
            // Control starts: the leader's facing is the movement's, and the areas it stands in do not fire.
            if (leader.Facing.Kind == ActorFacingKind.Direction) Movement.Facing = leader.Facing.Direction;
            // Scripts' moves leave the leader at their own height: slot 23's wake-up scene walks Ashley to y -16 on
            // field 13's platform, whose floor is at -32. She stands on the ground within reach when control starts
            // (inferred: in the footage she walks on from there, 492 s; the executable's handling was not read).
            if (_room.Room?.Collision?.Ground(leader.Position.X >> 8, leader.Position.Y >> 8, leader.Position.Z >> 8, RoomCollision.MoveReach) is int ground
                && Math.Abs(ground - (leader.Position.Y >> 8)) <= RoomCollision.MoveReach)
                leader.Position.Y = ground << 8;
            // The areas the leader stands in do not fire when the control starts: the room's init placed the
            // leader there (the areas are marked when the room loads, SeedTouchAreas). A fall into an area is
            // different: the leader entered it, and it fires when the control comes back.
        }
        _hadControl = HasControl;
        bool wasOops = Movement.Oops;
        var pad = HasControl ? read : listed is { TurnOnly: false } input ? new FieldPad(input.Direction, false, input.Cross) : FieldPad.None;
        int px = leader.Position.X, py = leader.Position.Y, pz = leader.Position.Z;
        var collision = _room.Room?.Collision;
        if (listed is { TurnOnly: true, Direction: >= 0 } turn) Movement.Facing = turn.Direction;
        // A step list's and a scripted dash's directions are the field's (yaw 0), not the screen's. The dash's is inferred
        // from the footage (clip 3:35 of Lilka's prologue): slot 25's dash 8, under camera yaw 1024, takes Lilka south off
        // block 55 onto block 61 beside small Switchblock 65, where she has control.
        // A script's step list moves the leader at the speed its actor record holds (opcode 0x19), not at the
        // player's walk speed: the footage's town of Meria (longplay 5641 to 5644.5 s) has him walk out of the bakery
        // to the orphans at the two units a tick slot 3's 0x19 (+0x079BD) gives him.
        Movement.Step(ref px, ref py, ref pz, pad, listed != null || Movement.ScriptedDash ? 0 : World.Camera.YawApplied, collision, Obstacle, Rules with { Scripted = listed != null || Movement.ScriptedDash }, listed != null ? leader.Speed : 0);
        _stepped = HasControl && (px != leader.Position.X || pz != leader.Position.Z);
        leader.Position.Set(px, py, pz);
        var state = World.LeaderState;
        int? faced = state.Air != 0 ? state.AirDirection : state.Oops != 0 ? state.OopsFacing : null;
        if (faced is int over) leader.Facing = new ActorFacing(ActorFacingKind.Direction, over & 15);
        else if (listed is { TurnOnly: true, Direction: >= 0 }) leader.Facing = new ActorFacing(ActorFacingKind.Direction, Movement.Facing);
        else if (Movement.Speed > 0 || pad.Direction >= 0) leader.Facing = new ActorFacing(ActorFacingKind.Direction, Movement.Facing);
        if (Movement.Sound != LeaderSound.None)
            foreach (var (sound, effect) in new[] { (LeaderSound.Oops, 2), (LeaderSound.Jump, 3), (LeaderSound.Land, 4) })
                if ((Movement.Sound & sound) != 0) PlaySound(effect, LeaderEffectOptions);
        // A dash that leaves the ground keeps its mode until the leader has landed: slot 23's entry 8 starts a dash as
        // Ashley hangs above field 13 and polls its mode while the screen brightens (16 frames, footage 439.77 s).
        if (Movement.InAir) { if (dash.Mode != 0) _dashInAir = true; }
        else if (_dashInAir) { _dashInAir = false; dash.Mode = 0; }
        else if (scripted)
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
        // The camera follows the leader while the leader moves under the player's control or dashes. A script's
        // step list moves him with the camera where the script put it: the footage's town of Meria (longplay 5641 s)
        // holds the camera on the square while the leader walks out of the bakery to the orphans, and the picture
        // does not move over the walk.
        if (listed == null && (World.FieldMode & FieldWorld.CameraHeld) == 0) World.Camera.Focus(px, py, pz, 0);
        FallOutFrame();
        if (!HasControl || wasOops || Movement.Oops || Movement.InAir) return;
        if (PadOverride == null)
        {
            if ((World.FieldMode & FieldWorld.CameraHeld) == 0)
            {
                if (Input.IsActionPressed("ps_l1")) World.Camera.YawTarget = World.Camera.YawApplied = (short)(World.Camera.YawTarget - 64);
                if (Input.IsActionPressed("ps_r1")) World.Camera.YawTarget = World.Camera.YawApplied = (short)(World.Camera.YawTarget + 64);
            }
            bool start = Input.IsActionPressed("ps_start");
            if (start && !_startHeld && World.FieldBlock78Word04 == 0) CycleLeader();
            _startHeld = start;
            bool l2 = Input.IsActionPressed("ps_l2"), r2 = Input.IsActionPressed("ps_r2");
            if (l2 && !_l2Held && World.FieldBlock78Word04 == 0 && !OnWorldMap) CycleTool(-1);
            if (r2 && !_r2Held && World.FieldBlock78Word04 == 0 && !OnWorldMap) CycleTool(1);
            _l2Held = l2; _r2Held = r2;
            bool select = Input.IsActionPressed("ps_select");
            if (select && !_selectHeld && OnWorldMap)
                World.Settings[MapCompassSetting] = (byte)(World.Settings[MapCompassSetting] == 0 ? 1 : 0);
            _selectHeld = select;
        }
        // On the world map the button searches once a press (the radar runs its course before the next).
        if (pad.Tool && OnWorldMap) { if (!_searchHeld) Search(); }
        else if (pad.Tool) UseTool();
        _searchHeld = pad.Tool;
        if (pad.Confirm && TalkTarget() is var (talked, actor)) { LastTalk = (talked, actor); World.RequestEvent(Slot.Records[talked].Entry, FieldWorld.TalkFlag, actor, Slot.Records[talked]); return; }
        foreach (var area in Areas(EventTrigger.Touch))
        {
            bool inside = InArea(area.Record, area.X, area.Y, area.Z);
            if (inside && _inside.Add(area)) { LastTouch = area.Record; World.RequestEvent(Slot.Records[area.Record].Entry, -1, -1, Slot.Records[area.Record]); }
            else if (!inside) _inside.Remove(area);
        }
    }

    /// <summary>The 0x1C options of the leader's sounds: the executable asks for effects 2, 3 and 4 with option 0x10.</summary>
    public const int LeaderEffectOptions = 0x10;

    /// <summary>The fall that darkens the screen (see <see cref="FallOutFrame"/>): subtracted white, 8 a frame.</summary>
    private static readonly ScreenFade FallOutFade = new(new ScreenColor(0, 0, 0), new ScreenColor(255, 255, 255), ScreenBlend.Subtract, 8);

    /// <summary>The fall's darkening level at which the room restarts (the fade routine's progress byte reaching 0x80).</summary>
    private const int FallOutRestartLevel = 128;

    /// <summary>Raised when a fall out of the room restarts it, with the field number.</summary>
    public event Action<int>? FellOut;

    private bool _fallFade, _dashInAir, _searchHeld, _startHeld, _l2Held, _r2Held, _selectHeld;
    private int _shownLeader = -1;

    /// <summary>Reloads the leader's sprite bank and VRAM palette row 479 whenever <see cref="FieldWorld.PartyLeaders"/>
    /// changes (via Start leader cycle, Form screen, or a mid-room script swap).</summary>
    private void RefreshLeaderSprite()
    {
        int leader = World.PartyLeaders[World.Scenario];
        if (leader == _shownLeader || _room.Room is not { } room || Content == null) return;
        _shownLeader = leader;
        var record = Content.Character(Math.Clamp(leader, 0, CharacterRecord.Count - 1));
        if (_room.LiveVram is { } liveVram)
            for (int i = 0; i < record.Palettes.Length; i++) liveVram[i, CharacterRecord.PaletteRow] = record.Palettes[i];
        _banks = new ActorMotionBanks(room, record, _banks, _room.LiveVram);
        _actors.SwapLeaderBank(_banks);
    }

    /// <summary>Raised when the player cycles the field leader (Start) or active tool (L2/R2): (character, tool or -1).</summary>
    public event Action<int, int>? ToolChanged;

    /// <summary>Cycles the field leader among the active scenario's party members (Start button, ChangeCharacter).</summary>
    public void CycleLeader()
    {
        int baseIndex = World.Scenario * FieldWorld.PartySize;
        int current = World.PartyLeaders[World.Scenario];
        var active = new System.Collections.Generic.List<int>();
        for (int i = 0; i < FieldWorld.PartySize; i++)
        {
            int member = World.PartyMembers[baseIndex + i];
            if (member >= 0 && member < World.Characters.Length && !active.Contains(member)) active.Add(member);
        }
        if (active.Count < 2) return;
        int next = active[(active.IndexOf(current) + 1) % active.Count];
        World.PartyLeaders[World.Scenario] = next;
        RefreshLeaderSprite();
        if (!OnWorldMap)
        {
            int tool = World.Characters[next].CurrentTool;
            ToolChanged?.Invoke(next, tool == FieldWorld.NoTool ? -1 : tool);
        }
    }

    /// <summary>Cycles the current leader's equipped tool (<see cref="FieldCharacter.ByteA1"/>) through owned tools (L2/R2).</summary>
    public void CycleTool(int step)
    {
        int leader = World.PartyLeaders[World.Scenario];
        if (leader < 0 || leader >= World.Characters.Length) return;
        var character = World.Characters[leader];
        int cur = Math.Clamp((int)character.ByteA1, 0, FieldCharacter.ToolPlaces - 1);
        for (int i = 1; i <= FieldCharacter.ToolPlaces; i++)
        {
            int candidate = ((cur + step * i) % FieldCharacter.ToolPlaces + FieldCharacter.ToolPlaces) % FieldCharacter.ToolPlaces;
            if (character.Tool(candidate) != FieldWorld.NoTool)
            {
                character.ByteA1 = (byte)candidate;
                ToolChanged?.Invoke(leader, character.Tool(candidate));
                return;
            }
        }
    }

    /// <summary>
    /// A fall out of the room (<see cref="LeaderState.FallOut"/>), as the executable's field code runs it (0x800565F4,
    /// read as the user's allowed last resort): on the fall's 15th frame (its count reaching
    /// <see cref="LeaderMovement.FallOutFadeFrame"/>) the screen starts to darken, white subtracted 8 a frame; once the
    /// fade is half done (its level 128, 16 frames later: the executable waits on the fade routine's progress byte
    /// reaching 0x80) the leader goes back where it entered the room, turned as it entered, flag 966 is raised
    /// (<see cref="FieldWorld.StartWithFlag"/>: 962, 963, 966, 967, 970, 975 and 979 cleared, 966 set), and the room
    /// restarts on a black screen: it loads again and the slot's init script runs (slot 23's init starts entry 8 when
    /// flag 966 is set in field 12: the fall into field 13).
    /// Footage (longplay, field 12's pit): Ashley flails and drops out of sight from 436.77 s; the brightest pixel falls
    /// by 8 a frame from 437.23 s (14 frames later) and the screen is black at 437.77 s, 16 frames after that, with the
    /// brightest pixel still at 122. Not established: what brightens the screen after a restart no script handles; the
    /// fall's darkening is undone here at its own rate.
    /// </summary>
    private void FallOutFrame()
    {
        if (_fallRestart && InitIdle && !_roomInit)
        {
            _fallRestart = false;
            if (_fadeCommand == (FallOutFade with { Step = 255 })) Fade(FallOutFade with { From = FallOutFade.To, To = FallOutFade.From });
        }
        var state = World.LeaderState;
        if (state.FallOut == 0) return;
        if (!_fallFade && state.FallFrames >= LeaderMovement.FallOutFadeFrame + 1)
        {
            _fallFade = true;
            Fade(FallOutFade);
            return;
        }
        if (!_fallFade || _fadeRed < FallOutRestartLevel || _room.Room is not { } room) return;
        _fallFade = false;
        Fade(FallOutFade with { Step = 255 });
        state.ClearAir(); state.ClearOops();
        Movement.Stop();
        var entered = _roomEntry;
        LoadField(new FieldEntry(null, room.Index, new ActorCoordinate(ActorCoordinateKind.Value, entered.X >> 8),
            new ActorCoordinate(ActorCoordinateKind.Value, entered.Y >> 8), new ActorCoordinate(ActorCoordinateKind.Value, entered.Z >> 8), _roomFacing),
            fellOut: true);
        FieldLoaded?.Invoke(room.Index);
        FellOut?.Invoke(room.Index);
        _fallRestart = true;
    }

    /// <summary>Set by a fall's restart; the frame after the init has run, a darkening no script took over is undone.</summary>
    private bool _fallRestart;

    /// <summary>
    /// The leader's scripted input from its step list (opcode 0x1B on actor 0), or null when it runs none or is between
    /// items: the running item's low nibble is a field direction (<see cref="ActorFacing.FromMask"/>, −1 for none) the
    /// leader walks under the movement rules, as under the pad, and bit 4 of its code turns it that way without walking.
    /// </summary>
    /// <remarks>
    /// Established from slot 23's ledge lesson (entry 137) and the footage. Its list picks per facing var[4]
    /// (<see cref="LeaderState.OopsFacing"/>) the code of that direction (facing 0: 0x01, 2: 0x09, 4: 0x08, … 14: 0x05,
    /// the mask of <see cref="ActorFacing.FromMask"/>), held 32 ticks and repeated while the narration is up: in the
    /// footage (longplay 494.5–505 s) Ashley stays at the platform's edge throughout, so the push goes through the
    /// collision rather than moving her off. After it (+0x02183) the list for facing f is the opposite direction for 16
    /// ticks, then f with bit 4 (0x11 for 0, 0x19 for 2, …) for 8: the footage's Ashley walks 16 game frames away from the
    /// edge, then stands 8 turned back towards it before the player has control. Slot 70 +0x01DE6 (0x11, 0x19, 0x18:
    /// Ashley looking round in the truck) fits the same reading. The directions are the field's, not the camera's: the
    /// lesson pushes towards the edge with the camera turned by its own yaw.
    /// </remarks>
    /// <summary>The step of a list the leader is running now (code and heading), for the checks.</summary>
    public string? LeaderStep => _stepRuns.TryGetValue(World.Leader, out var run) && run.Ran is { } step ? $"code 0x{step.Code:X2} heading 0x{step.Heading:X2}" : null;

    /// <summary>The leader's running step list's state, for a stalled wait's dump: null when it runs none.</summary>
    public string? LeaderStepRun => _stepRuns.TryGetValue(World.Leader, out var run)
        ? $"item {run.Item}/{run.List.Steps.Count} ticksLeft {run.TicksLeft} moving {(run.Moving is null ? "no" : $"0x{run.Moving.Code:X2}")} stopAtEnd {run.StopAtEnd}"
        : null;

    /// <summary>
    /// The leader's input from its running step list (0x80056384): bit 0x10 turns the leader to the low nibble's
    /// facing (0x800EB848[code &amp; 0xF]) without walking; otherwise the pad bits are <c>code &amp; 0xCF</c> (low nibble
    /// d-pad, 0x40 tool, 0x80 Cross).
    /// </summary>
    private (int Direction, bool TurnOnly, bool Cross)? ListedInput()
    {
        if (!_stepRuns.TryGetValue(World.Leader, out var run) || run.Ran is not { } step) return null;
        int direction = ActorFacing.FromMask(step.Heading) is { Kind: ActorFacingKind.Direction } heading ? heading.Direction : -1;
        return (direction, (step.Code & 0x10) != 0, (step.Code & 0x80) != 0);
    }

    /// <summary>
    /// Marks the touch areas the leader stands in as already entered, so that a room's init (which places the
    /// leader in one) does not fire them. The marking is done when the room loads and when a slot takes over: a
    /// leader that falls into an area enters it, and the area fires when the control comes back.
    /// </summary>
    public void SeedTouchAreas()
    {
        _inside.Clear();
        foreach (var area in Areas(EventTrigger.Touch)) if (InArea(area.Record, area.X, area.Y, area.Z)) _inside.Add(area);
    }

    /// <summary>Whether the leader is in a touch area: in its square (<see cref="TouchReach"/>) and on its level.</summary>
    /// <remarks>The area's own box (section 2) says how far its trigger reaches: a touch area may stand above the ground
    /// it covers (the town of Meria's roof: the area 118 at 80 units above the roof's deck, its box 128 tall), and the
    /// leader's level is then within the box's height of the marker. The reach is never shorter than the movement's.</remarks>
    private bool InArea(int record, int x, int y, int z)
    {
        var at = World.Leader.Position;
        if (Math.Abs((at.X >> 8) - x) >= TouchReach || Math.Abs((at.Z >> 8) - z) >= TouchReach) return false;
        int reach = Math.Max(RoomCollision.MoveReach, (int)(_room.Room?.Shape(record).SizeY ?? 0));
        return Math.Abs((at.Y >> 8) - y) <= reach;
    }

    /// <summary>
    /// The examined spot whose box holds the point (whole units), or null. An area record (no actor or object bit, no
    /// model) that is not a touch area, at a marker of the room, with a box in the room's record shapes
    /// (<see cref="RecordShape"/>), is a spot the leader examines with Cross or strikes with a tool. Inferred from the
    /// data: slot 24's record 76, an area with a 48 × 32 × 32 box beside field 69's log, holds the entry that says "This
    /// is an old support column." and, struck with the Kick Boots (var[11] = 3), sends Brad across the gorge (the
    /// footage shows him examine it, then ride across, longplay ~42:30). The executable's tests for these spots were not read.
    /// </summary>
    private int? ExaminedArea(int x, int y, int z)
    {
        if (_room.Room is not { } room || Slot == null) return null;
        foreach (var marker in room.Markers)
        {
            if (marker.Record <= 0 || marker.Record >= Slot.Records.Length) continue;
            var record = Slot.Records[marker.Record];
            if (record.Trigger != EventTrigger.None || record.Model >= 0 || (record.Kind & 0xC0) != 0) continue;
            var shape = room.Shape(marker.Record);
            if (shape.SizeX == 0 || shape.SizeZ == 0) continue;
            if (Math.Abs(x - marker.X - shape.BoxOffsetX) * 2 <= shape.SizeX && Math.Abs(z - marker.Z - shape.BoxOffsetZ) * 2 <= shape.SizeZ
                && Math.Abs(y - marker.Y - shape.BoxOffsetY) <= Math.Max((int)shape.SizeY, 16))
                return marker.Record;
        }
        return null;
    }

    /// <summary>The room's markers of the running slot's records with the given trigger.</summary>
    private IEnumerable<(int Record, int X, int Y, int Z)> Areas(EventTrigger trigger)
    {
        if (_room.Room is not { } room) yield break;
        foreach (var marker in room.Markers)
            // A taken gem is no longer placed (its actor inactive), so it is no area either (FieldHost.Gems.cs).
            if (marker.Record < Slot.Records.Length && Slot.Records[marker.Record].Trigger == trigger
                && (Slot.Records[marker.Record].GemSize == 0 || GemShown(marker)))
                yield return (marker.Record, marker.X, marker.Y, marker.Z);
    }

    /// <summary>
    /// Gives a record's actor its box from the room's record shapes (<see cref="RecordShape"/>), as the executable's actor
    /// builder does. The shape's position offset is the actor's place (see <see cref="PlaceRecordActors"/>): the room's
    /// markers are the records' places, and the retail's actor stands where the shape says.
    /// </summary>
    private void TakeShape(FieldActor actor)
    {
        if (_room.Room is not { } room) return;
        var shape = room.Shape(actor.Id);
        if (shape.SizeX == 0 && shape.SizeZ == 0) return;
        actor.BoxOffsetX = shape.BoxOffsetX; actor.BoxOffsetY = shape.BoxOffsetY; actor.BoxOffsetZ = shape.BoxOffsetZ;
        actor.BoxSizeX = shape.SizeX; actor.BoxSizeY = shape.SizeY; actor.BoxSizeZ = shape.SizeZ;
        actor.BoxFromShape = true;
    }

    /// <summary>Whether a whole-unit point lies in another shown actor's box (<see cref="FieldActor.BoxSizeX"/>, <see cref="FieldActor.BoxSizeZ"/>).
    /// Objects are left out: they are the collision's solids (<see cref="UpdateSolids"/>), walls or ground by height.</summary>
    private bool Obstacle(int x, int z)
    {
        foreach (var actor in World.Actors)
        {
            if (ReferenceEquals(actor, World.Leader) || actor.BoxSizeX == 0 || actor.BoxSizeZ == 0 || !_actors.Shown(actor)) continue;
            // A box from the room's record shapes is the one talks and strikes meet; how the executable's movement
            // meets actors is not established, and slot 23's actor 68 has one on Ashley's ledge path in field 13.
            if (actor.BoxFromShape) continue;
            if (Slot != null && actor.Id < Slot.Records.Length && (Slot.Records[actor.Id].Kind & 0x80) != 0) continue;
            // The leader's own level must be within the box's height of the actor's: an actor on a ledge below does not stop it.
            if (Math.Abs((World.Leader.Position.Y >> 8) - (actor.Position.Y >> 8) - actor.BoxOffsetY) >= Math.Max(8, (int)actor.BoxSizeY)) continue;
            if (Math.Abs(x - (actor.Position.X >> 8) - actor.BoxOffsetX) * 2 < actor.BoxSizeX && Math.Abs(z - (actor.Position.Z >> 8) - actor.BoxOffsetZ) * 2 < actor.BoxSizeZ) return true;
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
        // The executable talks to the actor the leader's movement is in contact with (its record +0x20, 0x80078F74),
        // the one whose box it runs into; here, an actor whose box holds the point ProbeReach ahead comes first: slot 1's
        // villager behind field 40's counter has his box on the counter (RecordShape).
        int px = lx + (int)Math.Round(ProbeReach * Math.Sin(facing)), pz = lz + (int)Math.Round(ProbeReach * Math.Cos(facing));
        for (int i = 0; i < World.Actors.Count; i++)
        {
            var actor = World.Actors[i];
            if (ReferenceEquals(actor, World.Leader) || actor.Id >= Slot.Records.Length || Slot.Records[actor.Id].Trigger != EventTrigger.Talk || !_actors.Shown(actor)) continue;
            if ((Slot.Records[actor.Id].Kind & 0x80) != 0 && actor.Word1E == 0) continue;
            if (Math.Abs((at.Y >> 8) - (actor.Position.Y >> 8)) > 48) continue;
            if (actor.BoxSizeX != 0 && actor.BoxSizeZ != 0
                && Math.Abs(px - (actor.Position.X >> 8) - actor.BoxOffsetX) * 2 <= actor.BoxSizeX && Math.Abs(pz - (actor.Position.Z >> 8) - actor.BoxOffsetZ) * 2 <= actor.BoxSizeZ)
                return (actor.Id, i);
            Consider(actor.Id, i, actor.Position.X >> 8, actor.Position.Z >> 8);
        }
        foreach (var (record, x, y, z) in Areas(EventTrigger.Talk))
            if (Math.Abs((at.Y >> 8) - y) <= 48 && !World.Actors.Exists(actor => actor.Id == record && !ReferenceEquals(actor, World.Leader))) Consider(record, -1, x, z);
        if (best != null) return best;
        // An examined spot: an area record that is no touch area, with a box in the room's record shapes, whose box holds
        // the point ahead (see ExaminedArea).
        return ExaminedArea(px, at.Y >> 8, pz) is int spot ? (spot, -1) : null;
    }

    /// <summary>Whether the actor is shown on the field (the game's opcodes 0x17 and 0x18).</summary>
    public bool ActorShown(FieldActor actor) => _actors.Shown(actor);

    /// <summary>The flag a field item use on a spot sets for the spot's program (cleared again when an event starts).</summary>
    public const int ItemUseFlag = 962;
    /// <summary>The variable a field item use on a spot sets to the item.</summary>
    public const int ItemUseVariable = 11;

    /// <summary>
    /// The field menu's item use on the spot the leader stands at (the executable's item use, 0x8008AF90, and its
    /// target test at 0x8008B0E8, read as the user's allowed last resort): var[11] = the item and the spot's program
    /// starts with the flag <see cref="ItemUseFlag"/>. The item is not spent here: the spot's own program takes it (the
    /// Gate Bridge's gate takes the Bridge Key, slot 0's entry 39).
    /// </summary>
    /// <remarks>The target is the one the Cross button speaks to (<see cref="TalkTarget"/>), and its record's flags
    /// (+0x08) must hold bit 0x4000: the world map's places and the two gates have it (0x4000), its signs and its
    /// treasures have 0x2000.</remarks>
    public bool UseItemOnSpot(int item)
    {
        if (Slot == null || item < 0 || item >= FieldWorld.ItemNumbers) return false;
        if (World.ItemCounts[item] == 0) return false;
        if (TalkTarget() is not var (record, actor)) return false;
        var target = Slot.Records[record];
        if ((target.Flags & 0x4000) == 0) return false;
        World.Variables[ItemUseVariable] = item;
        World.RequestEvent(target.Entry, ItemUseFlag, actor, target);
        return true;
    }

    /// <summary>
    /// The room's record actors: each marker of the running slot whose record is an actor (kind bit 6) with a motion and
    /// is not in the table yet joins it at the marker, on the ground there, shown. Retail shows them without a script:
    /// slot 23's init and entry 0 never place the four Musketeers the footage shows in the ruins' entrance (records
    /// 60–63, at markers 60–63). Called when a room is entered and when a slot takes over.
    /// An object with a model (kind bit 7: a chest) joins the table the same way, at its first marker: the game's
    /// objects are entries of the actor table (an entry's object word +0x02 is the record's +0x02 flag,
    /// <see cref="FieldActor.ObjectFlag"/>), and the chests' routine asks the running actor's flags (C0021, slot 23
    /// +0x0D57), so a chest examined is the running actor. Its model is drawn by the room (FieldHost.Objects.cs), not
    /// as a sprite.
    /// </summary>
    private void PlaceRecordActors()
    {
        if (_room.Room is not { } room || Slot == null) return;
        foreach (var marker in room.Markers)
        {
            if (marker.Record >= Slot.Records.Length) continue;
            var record = Slot.Records[marker.Record];
            if ((record.Kind & 0xC0) == 0 || record.Model < 0 || World.Actors.Exists(actor => actor.Id == marker.Record && !ReferenceEquals(actor, World.Leader))) continue;
            // The retail's actor builder (0x8005DF60) puts the actor at the record's place plus the record's
            // own place offsets (gameplay/field/RecordShape.cs): the headquarters' third floor's door sign
            // (slot 7's record 125) is 16 units north of its marker, at the door itself. The offsets are
            // the shape's first three bytes, read with "lb" as signed bytes.
            var shape = room.Shape(marker.Record);
            int placeX = marker.X + shape.OffsetX, placeY = marker.Y + shape.OffsetY, placeZ = marker.Z + shape.OffsetZ;
            // The fallen Musketeer (slot 23's record 68, field 13) is the one record whose place the
            // footage settles and the retail's own tables do not: the footage has him at (238, -32, 122),
            // the marker plus the offsets (-2, 0, -6), and drawn there his sprite lands on the footage's
            // own pixels (the best match of his ink over the footage's frame is at a shift of (0, -1),
            // against (-4, +8) at the marker). The executable's rule reads the offsets from the record
            // shape's first three bytes (0x8005DF60), and the shape's entry for this record gives
            // (0, 0, 0), so the retail's own place is the marker's, (240, -32, 128). The rule is read to
            // its end and no other step in it moves an actor's x or z: the scene never moves him (no setup
            // of actor 68 and no 0x1F of him anywhere in slot 23), and the ground query the placement
            // calls (0x80060CE0) returns only a height. So the (-2, 0, -6) is not in the placement, and
            // the place the footage has is held here. The aid (the route test's
            // --musketeer=X;Y;Z[:sequence][:mode]:...) measures a candidate against the footage's frame.
            if (marker.Record == 68 && room.Index == 13) { placeX = 238; placeZ = 122; }
            // An actor stands on the ground at its place; an object stays at its place's height (its base): slot 25's
            // blocks stand on each other and on the pillars (block 55 at -272, 32 high, carries Lilka at -304).
            int y = (record.Kind & 0x80) != 0 ? placeY : room.Collision?.Ground(placeX, placeY, placeZ, RoomCollision.MoveReach) ?? placeY;
            var added = new FieldActor { Id = (byte)marker.Record, ObjectFlag = (record.Kind & 0x80) != 0 ? record.HideFlag : (short)-1 };
            // An object is active (+0x1E) unless its +0x02 flag is already set as it joins: an opened gate stays away.
            if ((record.Kind & 0x80) != 0) added.Word1E = (short)(record.HideFlag >= 0 && World.Flags[record.HideFlag] != 0 ? 0 : 1);
            // An object moves a field unit a tick under a step list (inferred: slot 25's switch 80 slides block 81 for 96
            // ticks from field 89's first column into the gap of its second, 96 units east).
            if ((record.Kind & 0x80) != 0) added.Speed = 1 << 8;
            added.Position.Set(placeX << 8, y << 8, placeZ << 8);
            if ((record.Kind & 0x40) != 0 && (record.Kind & 0x80) == 0)
                added.Facing = new ActorFacing(ActorFacingKind.Direction, 8);
            TakeShape(added);
            World.Actors.Add(added);
            _actors.Add(added, record);
            _actors.Show(added, true);
        }
    }
}
