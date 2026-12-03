// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;
using System.Buffers.Binary;
using Wol.Engine.Flow;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The native routines of slots 0 to 29 (named slotN.*), in slot order. Each binding names the behaviour's fingerprints
/// and was established by reading the routine's code (the user's allowed last resort) unless its doc comment says
/// otherwise.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>Slot 0 routine(mode), 2 sites: <see cref="FieldWorld.FieldStateCC"/> = mode, <see cref="FieldWorld.FieldStateCE"/> = 0.</summary>
    [EventNative("slot0.field_mode", 0xe4baabeb656922dc)]
    private void Slot0FieldMode(EventNativeCall call) => NativeEffect(call, 1, (world, a) => { world.FieldStateCC = (short)a[0]; world.FieldStateCE = 0; });

    /// <summary>
    /// Slot 0's camera save(i), 1 site (+0x0240F, before Brad's first look round the world map): var[i..i+2] = the
    /// camera's second target vector (<see cref="FieldCamera.AuxiliaryTarget"/>, +0x84..+0x8C, whole words), var[i+3..i+5]
    /// = its focus target (+0x34..+0x3C) in whole field units, var[i+6], var[i+7] = its pitch and yaw targets (+0xA4,
    /// +0xA6) and var[i+8] = halfword +0xA8, which is not modelled and reads 0.
    /// </summary>
    [EventNative("slot0.camera_to_vars", 0x3cddf1e0967250a9)]
    private void Slot0CameraToVars(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var camera = world.Camera; int i = a[0];
        world.Variables[i] = camera.AuxiliaryTarget.X; world.Variables[i + 1] = camera.AuxiliaryTarget.Y; world.Variables[i + 2] = camera.AuxiliaryTarget.Z;
        world.Variables[i + 3] = camera.FocusTarget.X / 256; world.Variables[i + 4] = camera.FocusTarget.Y / 256; world.Variables[i + 5] = camera.FocusTarget.Z / 256;
        world.Variables[i + 6] = camera.PitchTarget; world.Variables[i + 7] = camera.YawTarget; world.Variables[i + 8] = 0;
    });

    /// <summary>Slot 0 routine(), 1 site: var[0] = <see cref="FieldWorld.LeaderByte15"/> (as a byte) with bit 0 cleared.</summary>
    [EventNative("slot0.leader_byte15_even", 0x36422a2faeb32f7f)]
    private void Slot0LeaderByte15(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Variables[0] = (byte)world.LeaderByte15 & 0xFE);

    /// <summary>Slot 0 routine(), 1 site: var[0] = 1 when the leader stands west of x = 8736 (its x / 256, rounded toward zero), otherwise 0.</summary>
    [EventNative("slot0.leader_west", 0x168e33dea4066526)]
    private void Slot0LeaderWest(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Variables[0] = world.Leader.Position.X / 256 < 0x2220 ? 1 : 0);

    /// <summary>Slot 2's particle start(task), 1 site: see <see cref="FieldOverlay.StartSlot2Particles"/>.</summary>
    [EventNative("slot2.particles", 0xc4b994b7a519338e)]
    private void Slot2Particles(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot2Particles(world, a[0]));

    /// <summary>Slot 2's glow start(task, b), 1 site: see <see cref="FieldOverlay.StartSlot2Glow"/>.</summary>
    [EventNative("slot2.glow", 0xbbf02405e63f95e2)]
    private void Slot2Glow(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot2Glow(world, a[0], a[1]));

    /// <summary>Slot 2's palette start(task, a, b, c), 1 site: see <see cref="FieldOverlay.StartSlot2Palette"/>; the stage backs the rows up.</summary>
    [EventNative("slot2.palette", 0xad6413b67c15fcaf)]
    private void Slot2Palette(EventNativeCall call)
    {
        NativeArguments(call, 4);
        Emit(new Instruction(world =>
        {
            var a = call.Evaluate(world, 4);
            var backup = world.Overlay.StartSlot2Palette(a[0], a[1], a[2], a[3]);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
            {
                if (backup is { } edit) stage.EditClut(edit);
            });
        }));
    }

    /// <summary>Slot 1 routine(x, y, z), 2 sites: <see cref="FieldWorld.FieldStateCC"/> = 2 and the leader stands at (x, y, z) map units.</summary>
    [EventNative("slot1.place_leader", 0xe07a77a323f42420)]
    private void Slot1PlaceLeader(EventNativeCall call) =>
        NativeEffect(call, 3, (world, a) => world.PlaceLeader(a[0], a[1], a[2]));

    /// <summary>Slot 1 toggle(task, value), 4 sites: see <see cref="FieldOverlay.ToggleSlot1Task"/>.</summary>
    [EventNative("slot1.toggle", 0xc3194d9898d48365)]
    private void Slot1Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot1Task(a[0], a[1]));

    /// <summary>C0171(task, keyA, keyB, red, green, blue, value) (slot 1, 10 sites): see <see cref="FieldOverlay.StartStrips"/>.</summary>
    [EventNative("slot1.strip_task", 0xa7729f1d51d6d87c)]
    private void StripTask(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 7, (world, a) => world.Overlay.StartStrips(slot, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));
    }

    /// <summary>Slot 2's task 8 start (1 site): see <see cref="FieldOverlay.StartSlot2Task"/>.</summary>
    [EventNative("slot2.task8_start", 0x166845c98c73f513)]
    private void Slot2Start(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.StartSlot2Task(a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>Slot 3 actor motion(actor, motion), 3 sites: model +0x00 (<see cref="FieldActor.Motion"/>) of the actor (id taken as 16 bits).</summary>
    [EventNative("slot3.actor_motion", 0x95ec54b4db7b48fc)]
    private void Slot3ActorMotion(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Actor(EventActor.WithId((short)a[0])).Motion = (short)a[1]);

    /// <summary>Slot 3's task 18 toggle (2 sites, task 18): see <see cref="FieldOverlay.ToggleSlot3Task"/>.</summary>
    [EventNative("slot3.task18_toggle", 0x43c08f200c819218)]
    private void Slot3Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot3Task(a[0]));

    /// <summary>slot3.ramp(task, rising, frames, hold): see <see cref="FieldOverlay.ToggleRamp"/>. 8 sites.</summary>
    [EventNative("slot3.ramp", 0x7e313eb3fd6c696e,
        // slot 41's copy (only link addresses differ)
        0x65d379b856d8df5f)]
    private void Slot3Ramp(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.ToggleRamp(a[0], a[1], a[2], a[3]));

    /// <summary>Slot 3's latch_54(value): see <see cref="FieldWorld.LatchFieldState54"/>; its value goes to the result register.</summary>
    [EventNative("slot3.latch_54", 0xa672f6274649a2da)]
    private void Slot3Latch54(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.LatchFieldState54(a[0]));

    /// <summary>slot3.box_clear(actor) (1 site, actor 48): the actor's box sizes become 0. Its value is an address and not meaningful.</summary>
    [EventNative("slot3.box_clear", 0x604916a800ed8df5)]
    private void Slot3BoxClear(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.BoxSizeX = 0; actor.BoxSizeY = 0; actor.BoxSizeZ = 0; actor.BoxFromShape = false;
    });

    /// <summary>slot3.box_61() (1 site): actor 61's box sizes become 16, 32, 16 and its box offset 0, 0, 0. Its value is an address and not meaningful.</summary>
    [EventNative("slot3.box_61", 0xc3535f375dfaf4bb)]
    private void Slot3Box61(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        var actor = world.Actor(61);
        actor.BoxSizeX = 16; actor.BoxSizeZ = 16; actor.BoxSizeY = 32; actor.BoxFromShape = false;
        actor.BoxOffsetX = 0; actor.BoxOffsetY = 0; actor.BoxOffsetZ = 0;
    });

    /// <summary>slot3.task_word4(task, value) (1 site): starts task with RecordWords[2] = value, words 3..4 = 0.</summary>
    [EventNative("slot3.task_word4", 0xb6bfca59e87fb4e1)]
    private void Slot3TaskWord4(EventNativeCall call) => NativeEffect(call, 2, (world, a) =>
    {
        int record = world.Overlay.StartTask(a[0]);
        if (record < 0) return;
        world.Overlay.RecordWords[record, 2] = (short)a[1];
        world.Overlay.RecordWords[record, 3] = 0;
        world.Overlay.RecordWords[record, 4] = 0;
    });

    /// <summary>slot3.task_lerp(task, x0, y0, z0, x1, y1, z1, frames) (1 site): starts task with 3-axis lerp step.</summary>
    [EventNative("slot3.task_lerp", 0x3c07f463baa8a7b9)]
    private void Slot3TaskLerp(EventNativeCall call) => NativeEffect(call, 8, (world, a) =>
    {
        int record = world.Overlay.StartTask(a[0]);
        if (record < 0) return;
        int frames = Math.Max(1, a[7]);
        world.Overlay.RecordWords[record, 2] = (short)((a[4] - a[1]) / frames);
        world.Overlay.RecordWords[record, 3] = (short)((a[5] - a[2]) / frames);
        world.Overlay.RecordWords[record, 4] = (short)frames;
    });

    /// <summary>slot3.ramp_direction(flag) (slots 3, 4, 41, 118, 5 sites): reverses or sets the active ramp task's direction word (+0x08).</summary>
    [EventNative("slot3.ramp_direction", 0xa2affda205097592)]
    private void Slot3RampDirection(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        for (int i = 0; i < world.Overlay.Tasks.Length; i++)
        {
            if (world.Overlay.Tasks[i] == 0) continue;
            world.Overlay.RecordWords[i, 4] = (short)a[0];
            break;
        }
    });

    /// <summary>slot3.actor51_darken() (1 site): marks actor 51's model darkened/semi-transparent (byte +7 = 0x21, RGB 0).</summary>
    [EventNative("slot3.actor51_darken", 0x164ffc68c26c9510)]
    private void Slot3Actor51Darken(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        world.Actor(51).Flags |= 0x21u;
    });

    /// <summary>slot3.actor51_restore() (1 site): restores actor 51's model tint (byte +7 = 0, RGB 128) and clears camera mode.</summary>
    [EventNative("slot3.actor51_restore", 0x1222f2fd6ed7b53a)]
    private void Slot3Actor51Restore(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        world.Actor(51).Flags &= ~0x21u;
    });

    /// <summary>
    /// Slot 3's task toggle (0x801524B0; 2 sites, both (4, 0, 0, 0)): the record running that id is cleared; otherwise
    /// the first free record takes the id and the three halfwords at +0x04, +0x06 and +0x08 (see
    /// <see cref="FieldOverlay.ToggleSeeded"/>). The script toggles task 4, the picture's cover, around a screen fade:
    /// slot 3 +0x07634 starts it and +0x07653 stops it again.
    /// </summary>
    [EventNative("slot3.task_toggle", 0x20ad8333a217bb4a)]
    private void Slot3TaskToggle(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
        world.Overlay.ToggleSeeded(a[0], (short)a[1], (short)a[2], (short)a[3]));

    /// <summary>Slot 4's task 14 toggle (1 site, (14, 1, 60, 10)): see <see cref="FieldOverlay.ToggleSlot4Task"/>.</summary>
    [EventNative("slot4.task14_toggle", 0x0bc68a1986836a11)]
    private void Slot4Toggle(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.ToggleSlot4Task(a[0], a[1], a[2], a[3]));

    /// <summary>Slot 4's task 1 toggle (2 sites): see <see cref="FieldOverlay.ToggleSlot4Points"/>.</summary>
    [EventNative("slot4.points_toggle", 0x471bfca04a115275)]
    private void Slot4PointsToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot4Points(world, a[0]));

    /// <summary>Slot 5 flags_inverted(actor, clear, low, high, word50), 5 sites: see <see cref="FieldActor.ChangeFlagsInverted"/> (the actor by id, 16 bits).</summary>
    [EventNative("slot5.flags_inverted", 0xa71ca5d4c9677fad)]
    private void Slot5FlagsInvertedR1(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Actor((short)a[0]).ChangeFlagsInverted(a[1], a[2], a[3], a[4]));

    /// <summary>C0279(task, a, b, c, d) (slot 6, 5 sites): see <see cref="FieldOverlay.StartSlot6Task"/>.</summary>
    [EventNative("slot6.task", 0xcb461170f45abe6c)]
    private void Slot6Task(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartSlot6Task(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 7's task 30 start (1 site): see <see cref="FieldOverlay.StartSlot7Task"/>.</summary>
    [EventNative("slot7.task30_start", 0x12cdc206929b0f4c)]
    private void Slot7Start(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartSlot7Task(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>
    /// Slot 14 actor_flags(actor, clear, low, high, word50), 5 sites: a variant of <c>actor_change_flags</c> where a
    /// non-zero low byte of <c>clear</c> clears and 0 sets. Setting ors <c>high &lt;&lt; 16 | (s16)low</c> into flags
    /// +0x4C; clearing removes <c>low &lt;&lt; 16 | (s16)high</c>, the halves the other way round, as the code does.
    /// Both change flags +0x50 by <c>word50</c>.
    /// </summary>
    [EventNative("slot14.actor_flags", 0xd3f254ceee3f7d33)]
    private void Slot14ActorFlags(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Actor(EventActor.WithId((short)a[0])).ChangeFlagsSwapped(a[1], a[2], a[3], a[4]));

    /// <summary>Slot 14 room_setup(), 6 sites: see <see cref="FieldWorld.Slot14RoomSetup"/>.</summary>
    [EventNative("slot14.room_setup", 0x230a2b89c7810319)]
    private void Slot14RoomSetupR1(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Slot14RoomSetup());

    /// <summary>C0249(task, a, b, c, d) (slot 15, 6 sites): see <see cref="FieldOverlay.StartSlot15Task"/>.</summary>
    [EventNative("slot15.task", 0x7b8060004c1931d4)]
    private void Slot15Task(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartSlot15Task(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>C0484(task, actor, dx, dy, dz, value) (slot 15, 2 sites): see <see cref="FieldOverlay.StartSlot15Effect"/>.</summary>
    [EventNative("slot15.effect_task", 0xe38dde7703397305)]
    private void Slot15EffectTask(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.StartSlot15Effect(world, a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>C0624() (slot 15, 1 site): actor 59's <see cref="FieldActor.ShadeCode"/> (model +0x07) becomes 0.</summary>
    [EventNative("slot15.actor59_shade_code", 0x656785f2a472a50c)]
    private void Slot15ShadeCode(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Actor(59).ShadeCode = 0);

    /// <summary>C0158(task, actor, x, y, z) (slot 16, 10 sites): see <see cref="FieldOverlay.StartMarker"/>.</summary>
    [EventNative("slot16.marker_task", 0xdc3c430283c7b5f9)]
    private void MarkerTask(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartMarker(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>C0352(task, actor) (slot 16, 3 sites): see <see cref="FieldOverlay.StartSlot16Task"/>.</summary>
    [EventNative("slot16.task", 0xfd62c08b0416e3ef)]
    private void Slot16Task(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot16Task(world, a[0], a[1]));

    /// <summary>Slot 17 toggle(task, value), 4 sites: see <see cref="FieldOverlay.ToggleSlot17Task"/>.</summary>
    [EventNative("slot17.toggle", 0x06a9d53fb3dde1ef)]
    private void Slot17Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot17Task(world, a[0], a[1]));

    /// <summary>Slot 17's flake toggle (21 sites, task 20): see <see cref="FieldOverlay.ToggleFlakes"/>.</summary>
    [EventNative("slot17.flakes_toggle", 0xabce37d021f3316e)]
    private void FlakesToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleFlakes(world, a[0]));

    /// <summary>slot17.actor_task(task, actor): see <see cref="FieldOverlay.StartSlot17Actor"/>. 4 sites.</summary>
    [EventNative("slot17.actor_task", 0x920ccea43aff25cc)]
    private void Slot17ActorTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot17Actor(world, a[0], a[1]));

    /// <summary>Slot 17's value_task(task, value): see <see cref="FieldOverlay.StartSlot17Value"/>.</summary>
    [EventNative("slot17.value_task", 0xbc0762cc17718b4c)]
    private void Slot17ValueTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot17Value(a[0], a[1]));

    /// <summary>Slot 18's task 2 start (1 site): see <see cref="FieldOverlay.StartSlot18Task"/>.</summary>
    [EventNative("slot18.task2_start", 0x812ddf5e8eda82c7)]
    private void Slot18Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot18Task(a[0]));

    /// <summary>Slot 19 toggle(task), 4 sites: see <see cref="FieldOverlay.ToggleSlot19Task"/>.</summary>
    [EventNative("slot19.toggle", 0x351f93492a129a57)]
    private void Slot19Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot19Task(a[0]));

    /// <summary>Slot 19 routine(task, angle), 2 sites: see <see cref="FieldOverlay.StartSlot19AngleTask"/>; its comparison is the result.</summary>
    [EventNative("slot19.task", 0x5505cf5f7aa0677b)]
    private void Slot19AngleTask(EventNativeCall call) => NativeValue(call, 2, (world, a) => world.Overlay.StartSlot19AngleTask(world, a[0], a[1]));

    /// <summary>Slot 19 routine(task), 1 site: a running task stops and var[0] = 1; otherwise var[0] = 0.</summary>
    [EventNative("slot19.stop_to_var", 0x12dc04a4eba73545)]
    private void Slot19StopToVariable(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        int record = world.Overlay.FindTask(a[0]);
        if (record >= 0) world.Overlay.Tasks[record] = 0;
        world.Variables[0] = record >= 0 ? 1 : 0;
    });

    /// <summary>C0513(task) (slot 19, 2 sites): see <see cref="FieldOverlay.StartSlot19Task"/>.</summary>
    [EventNative("slot19.task", 0xe1d589590dd6b89a)]
    private void Slot19Task(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot19Task(world, a[0]));

    /// <summary>
    /// Slot 19's routine 0xb9084d5ef4afd5c2 (1 site, actor 95): var[0] = 0; then, unless the leader's byte +0x15
    /// (<see cref="FieldWorld.LeaderByte15"/>) is 4 or 12, var[0] = 10 when the actor's z is below the leader's and 11
    /// otherwise. The routine's value is not meaningful.
    /// </summary>
    [EventNative("slot19.leader_side", 0xb9084d5ef4afd5c2)]
    private void Slot19LeaderSide(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        world.Variables[0] = 0;
        if (world.LeaderByte15 is 4 or 12) return;
        world.Variables[0] = actor.Position.Z < world.Leader.Position.Z ? 10 : 11;
    });

    /// <summary>C0571(task) (slot 19, 2 sites): see <see cref="FieldOverlay.StartSlot19Entries"/>.</summary>
    [EventNative("slot19.entries_task", 0x9169477e59c3f869)]
    private void Slot19Entries(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot19Entries(a[0]));

    /// <summary>slot11.count_spells() (1 site, 0x801550F8): counts bound non-empty entries in the spell/tool list.</summary>
    [EventNative("slot11.count_spells", 0x151d3db8675952ca)]
    private void Slot11CountSpells(EventNativeCall call) => NativeValue(call, 0, (world, _) =>
    {
        int n = 0;
        foreach (byte b in world.Spells) if (b != 0xFF) n++;
        return n;
    });

    /// <summary>slot27.leader_west_120() (1 site, 0x8014D70C): returns 1 when leader X / 256 &lt; 120, else 0.</summary>
    [EventNative("slot27.leader_west_120", 0xf35c5d66e465a732)]
    private void Slot27LeaderWest120(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.Leader.Position.X / 256 < 120 ? 1 : 0);

    /// <summary>slot27.box_y_116() (1 site, 0x8014C798): sets actor 116's BoxSizeY to 9.</summary>
    [EventNative("slot27.box_y_116", 0x5dbd9169000bcc7c)]
    private void Slot27BoxY116(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        var actor = world.Actor(116);
        actor.BoxSizeY = 9; actor.BoxFromShape = false;
    });

    /// <summary>slot17.motion_bounds(actor, a, b) (2 sites, 0x80154E48): sets motion player +32/+34 halfwords.</summary>
    [EventNative("slot17.motion_bounds", 0x850d81510d8b97a7)]
    private void Slot17MotionBounds(EventNativeCall call) => NativeEffect(call, 3, (world, a) => { _ = world.Actor((short)a[0]); });

    /// <summary>slot22.activate_actor21() (2 sites, 0x8014B73C): sets Word1E = 3 on every actor with id 21.</summary>
    [EventNative("slot22.activate_actor21", 0x55802385a3450571)]
    private void Slot22ActivateActor21(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        for (int i = world.Actors.Count - 1; i > 0; i--)
            if (world.Actors[i].Id == 21) world.Actors[i].Word1E = 3;
    });

    /// <summary>slot14.clear_box(actor) (2 sites, 0x80150C4C): clears actor's BoxSizeX, BoxSizeY and BoxSizeZ to 0.</summary>
    [EventNative("slot14.clear_box", 0xa402418f975a2d67)]
    private void Slot14ClearBox(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(EventActor.WithId((short)a[0]));
        actor.BoxSizeX = actor.BoxSizeY = actor.BoxSizeZ = 0; actor.BoxFromShape = false;
    });

    /// <summary>slot7.shade_code_1(actor) (1 site, 0x80152BA8): sets actor's ShadeCode to 1.</summary>
    [EventNative("slot7.shade_code_1", 0xd151d55316dc1d38)]
    private void Slot7ShadeCode1(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Actor(EventActor.WithId((short)a[0])).ShadeCode = 1);

    /// <summary>slot19.arm_hit_request(kind) (1 site, 0x8014BF1C): arms env+0x98 hit/flash block with kind and duration 50.</summary>
    [EventNative("slot19.arm_hit_request", 0x0c15206eb2527248)]
    private void Slot19ArmHitRequest(EventNativeCall call) =>
        NativeEffect(call, 1, (world, _) => world.ArmHitRequest());

    /// <summary>slot13.party_count_to_var1() (1 site, 0x8014D00C): counts active party members in the current scenario into var[1].</summary>
    [EventNative("slot13.party_count_to_var1", 0x625c754c8dfa6c40)]
    private void Slot13PartyCountToVar1(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        int count = 0;
        for (int i = 0; i < FieldWorld.PartySize; i++)
            if (world.PartyMembers[world.Scenario * FieldWorld.PartySize + i] >= 0) count++;
        world.Variables[1] = count;
    });

    /// <summary>
    /// slot19.field_state_64() (1 site; its three arguments are not read): the leader falls out of the room in the
    /// direction <see cref="FieldWorld.LeaderByte15"/> without the crouch (<see cref="FieldWorld.LeaderState"/> +0x64 = 1,
    /// +0x6C = 1, +0x6A = 8, +0x66).
    /// </summary>
    [EventNative("slot19.field_state_64", 0x7f612cd3d35e3b63)]
    private void Slot19FieldState64(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        var leader = world.LeaderState;
        leader.Air = Wol.Games.Wild2.Field.LeaderMovement.Airborne; leader.FallOut = 1; leader.FallFrames = 0;
        leader.AirCounter = Wol.Games.Wild2.Field.LeaderMovement.WindUpFrames; leader.AirDirection = world.LeaderByte15;
    });

    /// <summary>C0098(task, actor, x, y, z, step) (slot 21, 21 sites): see <see cref="FieldOverlay.StartSlot21Turn"/>.</summary>
    [EventNative("slot21.turn_task", 0xf421791073a265b1)]
    private void TurnTask(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.StartSlot21Turn(world, a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>C0164(task, actor) (slot 21, 10 sites): see <see cref="FieldOverlay.StartActorObject"/>.</summary>
    [EventNative("slot21.actor_object_task", 0xbcf448550d39b80b)]
    private void ActorObjectTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartActorObject(world, a[0], a[1]));

    /// <summary>Slot 22 routine(actor), 2 sites: var[0] = 1 when the actor's x is below the leader's, otherwise 0.</summary>
    [EventNative("slot22.left_of_leader", 0xfad41f8eef19071d)]
    private void Slot22LeftOfLeader(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.LeftOfLeaderToVariable(world.Actor(EventActor.WithId((short)a[0]))));

    /// <summary>drift_velocity(x, y, z): see <see cref="FieldOverlay.SetDrift"/>. 35 sites in slot 22.</summary>
    [EventNative("slot22.drift_velocity", 0x1240ec35be5efeb1)]
    private void DriftVelocity(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.SetDrift(a[0], a[1], a[2]));

    /// <summary>drift_toggle(task, fast, step): see <see cref="FieldOverlay.ToggleDrift"/>. 12 sites in slot 22.</summary>
    [EventNative("slot22.drift_toggle", 0x3d27937cc578377b)]
    private void DriftToggle(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.ToggleDrift(a[0], a[1], a[2]));

    /// <summary>Slot 22's clear_actor_21(): see <see cref="FieldWorld.ClearActor21"/>; its value goes to the result register.</summary>
    [EventNative("slot22.clear_actor_21", 0xb7f9b129cd642141)]
    private void Slot22ClearActor21(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.ClearActor21());

    /// <summary>Slot 23 throw_knife(task) (0x8014B7A0, 1 site: entry 68 +0x03560): see <see cref="FieldOverlay.StartSlot23Knife"/>.</summary>
    [EventNative("slot23.throw_knife", 0x47ec4df78b7ccc67)]
    private void Slot23ThrowKnife(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot23Knife(world, a[0]));

    /// <summary>Slot 24 start(task, value), 1 site: see <see cref="FieldOverlay.StartSlot24WordTask"/>.</summary>
    [EventNative("slot24.start", 0x78718fcfc7cf79c8)]
    private void Slot24Start(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot24WordTask(a[0], a[1]));

    /// <summary>C0189(task, value) (slot 24, 8 sites): see <see cref="FieldOverlay.StartSlot24Sway"/>; the routine at
    /// 0x8014C548 is sway X's, the one at 0x8014C400 sway Z's (the same code over their own globals).</summary>
    [EventNative("slot24.task", 0x76bc6b3c723971e3)]
    private void Slot24Task(EventNativeCall call)
    {
        bool z = call.Address switch
        {
            0x8014C400 => true,
            0x8014C548 => false,
            _ => throw Fail(EventFault.BadOperand, $"slot24.task at {call.Address:X8} is neither sway launcher"),
        };
        NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot24Sway(z ? world.Overlay.Slot24SwayZ : world.Overlay.Slot24SwayX, a[0], a[1]));
    }

    /// <summary>
    /// Slot 24's drifting actors toggle (4 sites, task 22): see <see cref="FieldOverlay.ToggleDriftingActors"/>; when it
    /// starts the task the stage makes colour-table row 4 semi-transparent (<see cref="ClutOperation.SetSemiTransparentOpaque"/>:
    /// the routine stores the row, ORs 0x8000 into every colour that is not 0 and loads it back).
    /// </summary>
    [EventNative("slot24.drifting_actors_toggle", 0x4c4136b03c694046)]
    private void DriftingActorsToggle(EventNativeCall call)
    {
        NativeArguments(call, 1);
        Emit(new Instruction(world =>
        {
            bool started = world.Overlay.ToggleDriftingActors(world, call.Evaluate(world, 1)[0]);
            var edit = ClutEdit.Row(4, ClutOperation.SetSemiTransparentOpaque);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
            {
                if (started) stage.EditClut(edit);
            });
        }));
    }

    /// <summary>
    /// Slot 24's sepia toggle(task) (12 sites): when no record runs <paramref name="call"/>'s task it starts it in the first
    /// free record, backs colour-table lines 479..495 up to lines 448..464 and turns them to one hue
    /// (<see cref="ClutOperation.Monotone"/>, hue 21 and saturation 31: sepia); when a record runs it, it frees the record
    /// and copies the backup back. With no free record it does nothing. Code read as the user's allowed last resort.
    /// </summary>
    [EventNative("slot24.sepia_toggle", 0x587e7351d3afcadc)]
    private void SepiaToggle(EventNativeCall call)
    {
        NativeArguments(call, 1);
        Emit(new Instruction(world =>
        {
            int task = call.Evaluate(world, 1)[0];
            ClutEdit[] edits;
            if (world.Overlay.FindTask((short)task) is var running and >= 0)
            {
                world.Overlay.Tasks[running] = 0;
                edits = [new ClutEdit(0, SepiaLine, 256, SepiaLines, ClutOperation.CopyRows, SourceY: SepiaBackupLine)];
            }
            else if (world.Overlay.StartTask(task) >= 0)
                edits = [new ClutEdit(0, SepiaBackupLine, 256, SepiaLines, ClutOperation.CopyRows, SourceY: SepiaLine),
                    new ClutEdit(0, SepiaLine, 256, SepiaLines, ClutOperation.Monotone, Hue: 21, Saturation: 31)];
            else edits = [];
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
            {
                foreach (var edit in edits) stage.EditClut(edit);
            });
        }));
    }

    private const int SepiaLine = 479, SepiaBackupLine = 448, SepiaLines = 17;

    /// <summary>Slot 25's palette pulse launcher(task) (2 copies, tasks 11 and 15): see <see cref="FieldOverlay.StartSlot25Pulse"/>.
    /// Code read as the user's allowed last resort.</summary>
    [EventNative("slot25.pulse_start", 0x64658cbe538065bd)]
    private void Slot25PulseStart(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot25Pulse(a[0]));

    /// <summary>Slot 25's task 14 launcher(task) (1 site, task 14): see <see cref="FieldOverlay.StartSlot25Mark"/>. Code read
    /// as the user's allowed last resort.</summary>
    [EventNative("slot25.mark_start", 0x98a6caffcbf98b08)]
    private void Slot25MarkStart(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot25Mark(world, a[0]));

    /// <summary>Slot 23's flash launcher(task, hue, saturation, speed, row, x, width) (1 site, (8, 30, 1000, 256, 2, 3, 1)):
    /// see <see cref="FieldOverlay.StartSlot23Flash"/>; the stage backs the run up. Code read as the user's allowed last
    /// resort.</summary>
    [EventNative("slot23.flash_start", 0x3db49923f9546713)]
    private void Slot23FlashStart(EventNativeCall call)
    {
        NativeArguments(call, 7);
        Emit(new Instruction(world =>
        {
            var a = call.Evaluate(world, 7);
            var backup = world.Overlay.StartSlot23Flash(a[0], a[1], a[2], a[3], a[4], a[5], a[6]);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
            {
                if (backup is { } edit) stage.EditClut(edit);
            });
        }));
    }

    /// <summary>Slot 1's actor 85 toggle(task) (2 sites): see <see cref="FieldOverlay.ToggleSlot1Actor85"/>. Code read as
    /// the user's allowed last resort.</summary>
    [EventNative("slot1.actor85_toggle", 0xd01e6c04380b0694)]
    private void Slot1Actor85Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot1Actor85(world, a[0]));

    /// <summary>Slot 24's angle task(task) (2 sites, task 17): see <see cref="FieldOverlay.StartSlot24AngleTask"/>. Code
    /// read as the user's allowed last resort.</summary>
    [EventNative("slot24.angle_task", 0xba41bdc7fecafeab)]
    private void Slot24AngleTask(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot24AngleTask(world, a[0]));

    /// <summary>Slot 24's render point B(x, y, z) (2 sites, (-1, -60, 200)): <see cref="FieldWorld.PlaceRenderPointB"/>
    /// with render anchor 1; its value goes to the result register. Code read as the user's allowed last resort.</summary>
    [EventNative("slot24.render_point_b", 0x6fab6e3adcaede6e)]
    private void Slot24RenderPointB(EventNativeCall call) => NativeValue(call, 3, (world, a) => world.PlaceRenderPointB(a[0], a[1], a[2], 1));

    /// <summary>
    /// Slot 24's point from actor(point) (2 sites, script points 0xA4BC and 0xA4CC, which the actor_arc_move calls after
    /// them take as their targets): writes the position of actor 77 (<see cref="FieldWorld.Actor(int)"/>), in whole field
    /// units, raised by 80 in y and 16 in z, into the three halfwords at the script address
    /// (<see cref="FieldOverlay.WriteScriptPoint"/>). Returns a pointer in retail, which is not meaningful. Code read as
    /// the user's allowed last resort.
    /// </summary>
    [EventNative("slot24.point_from_actor", 0xe386b299b02d4bbb)]
    private void Slot24PointFromActor(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 1, (world, a) =>
        {
            var position = world.Actor(77).Position;
            world.Overlay.WriteScriptPoint(slot, a[0], (short)(position.X / 256), (short)(position.Y / 256 + 80), (short)(position.Z / 256 + 16));
        });
    }

    /// <summary>
    /// Slot 24's render_point_a(x, y, z): see <see cref="FieldWorld.PlaceRenderPointA"/>. Script context: slot 24 (in the
    /// opening) calls it with (-1, -60) and with fixed points such as (-200, -50, 350).
    /// </summary>
    [EventNative("slot24.render_point_a", 0x3cf54d55fc1ff9f9)]
    private void RenderPointA(EventNativeCall call) => NativeValue(call, 3, (world, a) => world.PlaceRenderPointA(a[0], a[1], a[2], 1, 200));

    /// <summary>Slot 24's hinge(task): see <see cref="FieldOverlay.StartHinge"/>.</summary>
    [EventNative("slot24.hinge", 0xe6417d53cb715185)]
    private void Slot24Hinge(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartHinge(world, a[0]));

    /// <summary>C0556(task) (slot 24, 2 sites): see <see cref="FieldOverlay.StartSlot24Task"/>.</summary>
    [EventNative("slot24.flagged_task", 0x14b64d25b409b107)]
    private void Slot24FlaggedTask(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot24Task(a[0]));

    /// <summary>slot24.block78_clear() (1 site): see <see cref="FieldWorld.ClearFieldBlock78"/>.</summary>
    [EventNative("slot24.block78_clear", 0x89eaa117f95d502d)]
    private void Slot24Block78Clear(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.ClearFieldBlock78());

    /// <summary>Slot 25 routine(), 2 sites: clears <see cref="FieldOverlay.Slot25Bytes"/>.</summary>
    [EventNative("slot25.clear", 0xdae79e72dca0e591)]
    private void Slot25Clear(EventNativeCall call) => NativeEffect(call, 0, (world, _) => System.Array.Clear(world.Overlay.Slot25Bytes));

    /// <summary>Slot 26 routine(task, value), 7 sites: see <see cref="FieldOverlay.AddSlot26Group"/>.</summary>
    [EventNative("slot26.group", 0x64ae41d116014019)]
    private void Slot26Group(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.AddSlot26Group(a[0], a[1]));

    /// <summary>C0114(task, actor, mode, red, green, blue, frames) (slot 26, 17 sites): see <see cref="FieldOverlay.StartColourFade"/>.</summary>
    [EventNative("slot26.colour_fade_task", 0x62ec7513c3848dd8)]
    private void ColourFadeTask(EventNativeCall call) =>
        NativeEffect(call, 7, (world, a) => world.Overlay.StartColourFade(world, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));

    /// <summary>C0260(bits) (slots 26 and 31, 5 sites, bits 1, 2 and 4): ORs the low byte into <see cref="FieldOverlay.SetBitsByte"/>.</summary>
    [EventNative("slot26.set_bits", 0x450895906c8bb23b)]
    private void Slot26SetBits(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.SetBitsByte |= (byte)a[0]);

    /// <summary>slot26.group_release(value): see <see cref="FieldOverlay.ReleaseSlot26Group"/>; it returns 0. 7 sites.</summary>
    [EventNative("slot26.group_release", 0xd81c05327eeac4d9)]
    private void Slot26GroupRelease(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.Overlay.ReleaseSlot26Group(a[0]));

    /// <summary>Slot 26 add(task, actor, a, b), 3 sites: see <see cref="FieldOverlay.AddSlot26"/>.</summary>
    [EventNative("slot26.add", 0xe29386f35745521c)]
    private void Slot26AddR1(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.AddSlot26(world, a[0], a[1], a[2], a[3]));

    /// <summary>slot26.actor_tint(actor, r, g, b) (1 site, 0x8014D7F0): sets actor model shade to (r, g, b, 32).</summary>
    [EventNative("slot26.actor_tint", 0xb6b3b278a598fee7)]
    private void Slot26ActorTint(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        actor.ShadeRed = (byte)a[1];
        actor.ShadeGreen = (byte)a[2];
        actor.ShadeBlue = (byte)a[3];
        actor.ShadeCode = 32;
    });

    /// <summary>Slot 27 yaw task(task, actor), 18 sites: see <see cref="FieldOverlay.StartYawTask"/>.</summary>
    [EventNative("slot27.yaw_task", 0x4e0788b5d2f211ea)]
    private void StartYawTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartYawTask(world, a[0], a[1]));

    /// <summary>burst(task, actor, dx, dy, dz): see <see cref="FieldOverlay.StartBurst"/>. 17 sites in slot 27.</summary>
    [EventNative("slot27.burst", 0x05e039728dd90ec2)]
    private void Burst(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartBurst(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 27's task 10 toggle (2 sites): see <see cref="FieldOverlay.ToggleSlot27Task"/>.</summary>
    [EventNative("slot27.task10_toggle", 0xf05985965a6802f7)]
    private void Slot27Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot27Task(world, a[0]));

    /// <summary>Slot 27's actor_yaw_to_block(actor, block): see <see cref="FieldOverlay.CopyYawToBlock"/>; the value goes to the result register.</summary>
    [EventNative("slot27.actor_yaw_to_block", 0x195f67b1cd53c8e1)]
    private void Slot27ActorYawToBlock(EventNativeCall call)
    {
        var slot = Slot;
        NativeValue(call, 2, (world, a) => world.Overlay.CopyYawToBlock(world, slot, a[0], a[1]));
    }

    /// <summary>slot27.actor_box(actor, x, y, z) (1 site): the actor's box sizes take the low bytes and bits 0x10001 of its <see cref="FieldActor.Flags"/> are set. Its value is not meaningful.</summary>
    [EventNative("slot27.actor_box", 0x7a92c1bb6102ea42)]
    private void Slot27ActorBox(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.BoxSizeX = (byte)a[1]; actor.BoxSizeY = (byte)a[2]; actor.BoxSizeZ = (byte)a[3]; actor.BoxFromShape = false;
        actor.Flags |= 0x10001;
    });

    /// <summary>
    /// C0107(step) (slot 28, 18 sites, steps 1..8): a room-state routine. Step 2 sets story flag 51, 4 sets 53, 7 sets
    /// 56 and 8 sets 55. Step 3 sets flag 52; then, when flag 53 is set, clears <see cref="FieldActor.Word1E"/> of
    /// actors 43, 44, 45, 31, 34 and 35, and of actors 30, 32 and 33 when flags 57, 58 and 59 are set; when flag 53 is
    /// clear it clears flags 57, 58 and 59 instead. Step 5 moves actor 50 to x 0x11000, z 0xD000 when flag 62 is set,
    /// actor 53 to 0xF000, 0x5000 when flag 63 is, and actor 56 to 0x17000, 0x5000 when flag 64 is. Other steps do
    /// nothing. Established from the routine's code (the user's allowed last resort); actors 31, 34 and 35 come from a
    /// three-halfword table in the slot's data.
    /// </summary>
    [EventNative("slot28.room_step", 0x7cd79a2072b864f1)]
    private void Slot28RoomStep(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        switch ((short)(a[0] - 2))
        {
            case 0: world.Flags[51] = 1; break;
            case 1:
                world.Flags[52] = 1;
                if (world.Flags[53] != 0)
                {
                    foreach (int id in (ReadOnlySpan<int>)[43, 31, 44, 34, 45, 35]) world.Actor(id).Word1E = 0;
                    if (world.Flags[57] != 0) world.Actor(30).Word1E = 0;
                    if (world.Flags[58] != 0) world.Actor(32).Word1E = 0;
                    if (world.Flags[59] != 0) world.Actor(33).Word1E = 0;
                }
                else world.Flags[57] = world.Flags[58] = world.Flags[59] = 0;
                break;
            case 2: world.Flags[53] = 1; break;
            case 3:
                if (world.Flags[62] != 0) { var p = world.Actor(50).Position; p.X = 0x11000; p.Z = 0xD000; }
                if (world.Flags[63] != 0) { var p = world.Actor(53).Position; p.X = 0xF000; p.Z = 0x5000; }
                if (world.Flags[64] != 0) { var p = world.Actor(56).Position; p.X = 0x17000; p.Z = 0x5000; }
                break;
            case 5: world.Flags[56] = 1; break;
            case 6: world.Flags[55] = 1; break;
        }
    });

    /// <summary>slot28.toggle(task): see <see cref="FieldOverlay.ToggleSlot28"/>. 4 sites.</summary>
    [EventNative("slot28.toggle", 0x46b18bf99ec6de4a)]
    private void Slot28Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot28(a[0]));

    /// <summary>slot28.leader_in_box(actor): see <see cref="FieldWorld.LeaderInBox"/>; to the result register. 3 sites.</summary>
    [EventNative("slot28.leader_in_box", 0xcb5e8dbadd192aaf)]
    private void Slot28LeaderInBox(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.LeaderInBox(a[0]));

    /// <summary>
    /// slot28.switch_direction(actor) (3 sites, 0x8014C6F8): for switch actors 50, 53, 56 (flags 62, 63, 64), checks
    /// whether the leader's facing (<see cref="FieldWorld.LeaderByte15"/>) matches the direction for the switch's
    /// current flag state; if so, toggles that flag and returns 1, else 0.
    /// </summary>
    [EventNative("slot28.switch_direction", 0xa3eee36da979b708)]
    private void Slot28SwitchDirection(EventNativeCall call) => NativeValue(call, 1, (world, a) =>
    {
        byte dir = (byte)world.LeaderByte15;
        int flag;
        bool match;
        switch (a[0])
        {
            case 50:
                flag = 62;
                match = world.Flags[flag] != 0 ? dir is 2 or 4 : dir is 12 or 14;
                break;
            case 53:
                flag = 63;
                match = world.Flags[flag] != 0 ? dir is 8 or 10 : dir is 0 or 2;
                break;
            case 56:
                flag = 64;
                match = world.Flags[flag] != 0 ? dir is 6 or 8 : dir is 0 or 14;
                break;
            default:
                return 0;
        }
        if (!match) return 0;
        world.Flags[flag] = world.Flags[flag] != 0 ? 0 : 1;
        return 1;
    });

    /// <summary>Slot 28 start(task, actor, unused), 3 sites: see <see cref="FieldOverlay.StartSlot28"/>.</summary>
    [EventNative("slot28.start", 0x4dd9e413c24f4756)]
    private void Slot28StartR1(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot28(a[0], a[1]));

    /// <summary>
    /// C0172(actor) (slot 28, 9 sites, actors 41..49, opcode 0x12): the block routine of slot 28's room. It returns 1
    /// when the actor's push reached a target this call, otherwise 0. By the current scenario's second progress
    /// halfword (<see cref="ScenarioMark.Second"/>), with "meets" meaning the actor's box meets the target's with a
    /// margin of 8 (<see cref="FieldActor.Touches"/>) and "fires" meaning slot 28's emitter (task 4,
    /// <see cref="FieldOverlay.StartSlot28Emitter"/>) starts pattern 0 at the target:
    /// <list type="bullet">
    /// <item>174 / 177 / 179: when the actor meets actor 28 / 29 / 36, it fires there and the target's
    /// <see cref="FieldActor.Word1E"/> is cleared (179 also sets flag 54).</item>
    /// <item>178: for each of actors 30..35 the actor meets whose <see cref="FieldActor.Word1E"/> is not 0, it fires and
    /// clears it; actors 30, 32 and 33 also set flags 57, 58 and 59.</item>
    /// <item>181: as 178 for actors 37 and 38, with no flags.</item>
    /// <item>183: for actors 39 and 40 the actor meets, the target's word is cleared, and the first time (flags 60 and
    /// 61) it fires and sets the flag.</item>
    /// </list>
    /// Then, in every case, the emitter starts pattern 1 at the actor itself and the actor's
    /// <see cref="FieldActor.Word1E"/> is cleared. The emitter's two patterns are read from the installed slot: the
    /// routine calls the emitter at +0x3D0, whose lui/addiu pairs at +0x28 and +0x150 build the pattern table and the
    /// offset table.
    /// </summary>
    [EventNative("slot28.block_push", 0x6fcb84eb8de93213)]
    private void Slot28BlockPush(EventNativeCall call)
    {
        uint emitter = Slot.CallTarget(call.Address + 0x3D0);
        var patterns = new FieldOverlay.EmitterPattern[2];
        for (int kind = 0; kind < patterns.Length; kind++)
        {
            var image = Slot.Image.Span;
            int entry = Slot.BuiltAddress(emitter + 0x28, emitter + 0x2C, 12 * (kind + 1)) + 12 * kind;
            short count = BinaryPrimitives.ReadInt16LittleEndian(image[entry..]);
            int first = Slot.BuiltAddress(emitter + 0x150, emitter + 0x154, 0) + BinaryPrimitives.ReadInt16LittleEndian(image[(entry + 8)..]);
            int length = 3 * Math.Max((int)count, 0);
            if (first < EventSlot.ScriptStart || first + length > EventSlot.Size) throw Fail(EventFault.BadOperand, $"slot28.block_push: pattern {kind}'s offsets lie outside the image");
            var offsets = new sbyte[length];
            for (int i = 0; i < length; i++) offsets[i] = (sbyte)image[first + i];
            patterns[kind] = new FieldOverlay.EmitterPattern(count, offsets);
        }
        NativeValue(call, 1, (world, a) =>
        {
            var overlay = world.Overlay;
            var pusher = world.Actor(a[0]);
            int reached = 0;
            switch ((short)world.ScenarioProgress[world.Scenario].Second)
            {
                case 174: Single(28, 0); break;
                case 177: Single(29, 0); break;
                case 179: Single(36, 54); break;
                case 178:
                    for (int i = 0; i < 6; i++)
                        if (Guarded(30 + i)) { int flag = i switch { 0 => 57, 2 => 58, 3 => 59, _ => 0 }; if (flag != 0) world.Flags[flag] = 1; }
                    break;
                case 181: Guarded(37); Guarded(38); break;
                case 183:
                    for (int i = 0; i < 2; i++)
                    {
                        var target = world.Actor(39 + i);
                        if (!pusher.Touches(target, 8)) continue;
                        target.Word1E = 0; reached = 1;
                        if (world.Flags[60 + i] != 0) continue;
                        world.Flags[60 + i] = 1;
                        Fire(39 + i, 0);
                    }
                    break;
            }
            Fire(a[0], 1);
            pusher.Word1E = 0;
            return reached;

            void Fire(int actor, int pattern) => overlay.StartSlot28Emitter(world, 4, actor, pattern, patterns[pattern]);

            void Single(int actor, int flag)
            {
                var target = world.Actor(actor);
                if (!pusher.Touches(target, 8)) return;
                Fire(actor, 0);
                target.Word1E = 0;
                if (flag != 0) world.Flags[flag] = 1;
                reached = 1;
            }

            bool Guarded(int actor)
            {
                var target = world.Actor(actor);
                if (!pusher.Touches(target, 8) || target.Word1E == 0) return false;
                Fire(actor, 0);
                target.Word1E = 0;
                reached = 1;
                return true;
            }
        });
    }

    /// <summary>C0177(task, actor) (slot 28, 9 sites): see <see cref="FieldOverlay.StartSlot28Burst"/>.</summary>
    [EventNative("slot28.burst", 0xa820aa9843c1b312)]
    private void Slot28Burst(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot28Burst(world, a[0], a[1]));

    /// <summary>
    /// C0084(task, source, x, y, z) (12 slots, 26 sites): stops the task when it runs; otherwise, when a record is free,
    /// starts it, frees the 48 entries and stores the parameters, as <see cref="FieldOverlay.StartParticleField"/> on
    /// <see cref="FieldOverlay.ParticleTaskField"/>.
    /// </summary>
    [EventNative("slot29.particle_task", 0xad2ae2d82a687e2d)]
    private void ParticleTask(EventNativeCall call) => NativeEffect(call, 5, (world, a) =>
        world.Overlay.StartParticleField(world.Overlay.ParticleTaskField, negateRunning: false, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>
    /// slot14.clut_task(task) (1 site, 0x80151220): starts the task in the first free record with record words
    /// (272, -56, 80, 0, 0) and sets semi-transparent opaque on CLUT rows 0..3.
    /// </summary>
    [EventNative("slot14.clut_task", 0x84a4404df5c4e2b6)]
    private void Slot14ClutTask(EventNativeCall call) => Emit(new Instruction(world =>
    {
        var a = call.Evaluate(world, 1);
        int record = world.Overlay.StartTask(a[0]);
        if (record >= 0)
        {
            world.Overlay.RecordWords[record, 2] = 272;
            world.Overlay.RecordWords[record, 3] = -56;
            world.Overlay.RecordWords[record, 4] = 80;
            world.Overlay.RecordWords[record, 5] = 0;
            world.Overlay.RecordWords[record, 6] = 0;
        }
        return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
        {
            for (int row = 0; row < 4; row++)
                stage.EditClut(ClutEdit.Row(row, ClutOperation.SetSemiTransparentOpaque));
        });
    }));

    /// <summary>
    /// slot19.leader_near_actors() (1 site, 0x8014C250): sets var[0] = 2 if the leader stands within half the box size
    /// plus 12 map units of any of actors 64, 65 or 69 in both X and Z, else 0.
    /// </summary>
    [EventNative("slot19.leader_near_actors", 0x5c15b2d8cdb4132e)]
    private void Slot19LeaderNearActors(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        foreach (int id in (ReadOnlySpan<int>)[64, 65, 69])
        {
            var actor = world.Actor(id);
            int dx = Math.Abs((world.Leader.Position.X - actor.Position.X) >> 8);
            if (dx - (actor.BoxSizeX >> 1) - 12 >= 0) continue;
            int dz = Math.Abs((world.Leader.Position.Z - actor.Position.Z) >> 8);
            if (dz - (actor.BoxSizeZ >> 1) - 12 >= 0) continue;
            world.Variables[0] = 2;
            return;
        }
        world.Variables[0] = 0;
    });
}
