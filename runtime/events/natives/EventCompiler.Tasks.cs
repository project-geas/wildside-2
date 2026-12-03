// SPDX-License-Identifier: AGPL-3.0-only
namespace Wol.Games.Wild2.Events;

/// <summary>
/// Task launchers: natives that start, stop or toggle a task record and fill the parameters its handler reads. The
/// launchers and their handlers live on <see cref="FieldOverlay"/>; <see cref="FieldOverlay.RunTasks"/> runs the
/// handlers every frame. Each behaviour was established by reading the routine's code (the user's allowed last resort)
/// and is written independently. Survey clusters are named for cross-reference.
/// </summary>
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;
using System.Buffers.Binary;
using System;
using Wol.Engine.Flow;
public sealed partial class EventCompiler
{
    /// <summary>C0012 cam_rotate_frames(task, pitch, yaw, distance, frames, mode): see <see cref="FieldOverlay.RotateCamera"/>.</summary>
    [EventNative("cam_rotate_frames", 0x5ad89e469246c68e)]
    private void CameraRotateFrames(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.RotateCamera(world.Camera, a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>C0019 cam_rotate_speed(task, pitch, yaw, distance, step, mode): see <see cref="FieldOverlay.EaseCamera"/>.</summary>
    [EventNative("cam_rotate_speed", 0x60045603d4f2d408)]
    private void CameraRotateSpeed(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.EaseCamera(world.Camera, a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>C0026 cam_move_frames(task, x, y, z, frames, mode): see <see cref="FieldOverlay.MoveCamera"/>.</summary>
    [EventNative("cam_move_frames", 0x4bab67d8fcab3ee1)]
    private void CameraMoveFrames(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.MoveCamera(world.Camera, a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>C0031 cam_move_curve(task, actor, x, y, z, step, mode): see <see cref="FieldOverlay.GlideCamera"/>.</summary>
    [EventNative("cam_move_curve", 0x866149b0d0bacd38)]
    private void CameraMoveCurve(EventNativeCall call) =>
        NativeEffect(call, 7, (world, a) => world.Overlay.GlideCamera(world, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));

    /// <summary>C0042 cam_track_actor_simple(task, actor): see <see cref="FieldOverlay.TrackCameraSimply"/>.</summary>
    [EventNative("cam_track_actor_simple", 0x945e4b9635932832)]
    private void CameraTrackActorSimple(EventNativeCall call) =>
        NativeEffect(call, 2, (world, a) => world.Overlay.TrackCameraSimply(a[0], a[1]));

    /// <summary>C0011 screen_shake(task, x, y): see <see cref="FieldOverlay.Shake"/>.</summary>
    [EventNative("screen_shake", 0x9dd55d4b867d3f37)]
    private void ScreenShake(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.Shake(world, a[0], a[1], a[2]));

    /// <summary>C0018 task_start_data(task, x, y): see <see cref="FieldOverlay.ShakePattern"/>.</summary>
    [EventNative("task_start_data", 0x891e698f9a9c0bfe)]
    private void ShakePattern(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 3, (world, a) => world.Overlay.ShakePattern(slot, a[0], a[1], a[2]));
    }

    /// <summary>C0036 actor_arc_move(task, actor, step, height, from, to): see <see cref="FieldOverlay.ArcMove"/>.</summary>
    [EventNative("actor_arc_move", 0xb3a69056d00fa7fc)]
    private void ActorArcMove(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 6, (world, a) => world.Overlay.ArcMove(world, slot, a[0], a[1], a[2], a[3], a[4], a[5]));
    }

    /// <summary>
    /// C0102 task_start_inline(task) and slot 10's C0258: start the task in the first free record without looking for a
    /// running one (none: nothing); see <see cref="FieldOverlay.StartTask"/>. The two are codings of the same behaviour.
    /// </summary>
    [EventNative("task_start_inline", 0x5e1f0925e05e2308, 0x1b2711b8d3ee3014)]
    private void TaskStartInline(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartTask(a[0]));
}

public sealed partial class EventCompiler
{
    /// <summary>A routine whose code is a bare return, 9 sites: nothing.</summary>
    [EventNative("overlay.nothing", 0x4be1343fa7a2ff4c,
        // slot 47's C0649, also an empty routine (partition R4)
        0x82e3d931ba8c98e4)]
    private void Nothing(EventNativeCall call) => NativeEffect(call, 0, (_, _) => { });

    /// <summary>list_add(task, value), 10 sites in 9 slots: see <see cref="FieldOverlay.AddToValueList"/>.</summary>
    [EventNative("overlay.list_add", 0x178b255ed025c0b4)]
    private void AddToValueList(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.AddToValueList(a[0], a[1]));

    /// <summary>Slot 43 routine(), 1 site: see <see cref="FieldOverlay.StopAllTasks"/>.</summary>
    [EventNative("overlay.stop_all", 0xf7a5975a3cf6dbf2,
        // slot 31's copy (partition R2)
        0xdfbb97547cc57428,
        // slot 94's copy (the main game's opening)
        0x0253d9045238edc8)]
    private void StopAllTasks(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.StopAllTasks());

    /// <summary>
    /// task_start_arg(id, argument) (39 slots): <see cref="FieldOverlay.StartSeeded"/> with +0x04 = argument (no check
    /// that the id runs). Script context: every slot calls it from one subroutine that pushes var[63..65], sets var[65] =
    /// id, var[64] = argument, var[63] = 1, starts the task and waits while var[63] is set (slot 7 +0x0C77); its handlers
    /// (for example slot 7's task 26) clear var[63].
    /// </summary>
    [EventNative("task.start_arg", 0x9c787e19fc08685f)]
    private void TaskStartArgument(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSeeded(a[0], (short)a[1]));

    /// <summary>task_toggle_arg(id, argument) (slots 38 and 48): <see cref="FieldOverlay.ToggleSeeded"/> with +0x04 = argument.</summary>
    [EventNative("task.toggle_arg", 0x5103b58c6241cde9)]
    private void TaskToggleArgument(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSeeded(a[0], (short)a[1]));

    /// <summary>task_start_value(id, value): see <see cref="FieldOverlay.StartWithValue"/>. Slots 25 and 59.</summary>
    [EventNative("task.start_value", 0xc1c67c30bfdd83f0)]
    private void TaskStartValue(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartWithValue(a[0], a[1]));

    /// <summary>task_toggle_value(id, value): see <see cref="FieldOverlay.ToggleWithValue"/>. Slots 17, 55 and 88.</summary>
    [EventNative("task.toggle_value", 0x05aae2d7fdb72d2c)]
    private void TaskToggleValue(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleWithValue(a[0], a[1]));

    /// <summary>task_stop_unlatch(id): see <see cref="FieldOverlay.StopAndUnlatch"/>. Slots 19, 40, 43 and 65.</summary>
    [EventNative("task.stop_unlatch", 0xa7216d4111d6d693)]
    private void TaskStopUnlatch(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StopAndUnlatch(a[0]));

    /// <summary>task_start_word6(id, value): <see cref="FieldOverlay.StartSeeded"/> with +0x04 = 0 and +0x06 = value.</summary>
    [EventNative("task.start_word6", 0xa520028090b41edc)]
    private void TaskStartWord6(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSeeded(a[0], 0, (short)a[1]));

    /// <summary>task_start_latched(id, a, b, c): see <see cref="FieldOverlay.StartLatched"/>.</summary>
    [EventNative("task.start_latched", 0x8379ad9ae27fdfab)]
    private void TaskStartLatched(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.StartLatched(a[0], a[1], a[2], a[3]));

    /// <summary>task_start_latched_clear(id): see <see cref="FieldOverlay.StartLatchedClear"/>.</summary>
    [EventNative("task.start_latched_clear", 0xc4688c550ef369f4)]
    private void TaskStartLatchedClear(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartLatchedClear(world, a[0]));

    /// <summary>
    /// task_start_unless_1015(task): unless flag 1015 is set, starts the task in the first free record (no check that it
    /// runs; the record's other words are left as they are). Slot 25 (2 sites, task 24), slot 23 (1 site, task 13, as
    /// the Withered Ruins entrance starts) and slot 24 (1 site, Brad's prologue's first frame): the same instructions,
    /// linked to their slots' own copies of the flag test and the record scan.
    /// </summary>
    [EventNative("task.start_unless_1015", 0xddb4b53fc64e33cd, 0xaf505a7eadefc952, 0x908842183dfcb9a0)]
    private void TaskStartUnless1015(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        if (world.Flags[1015] == 0) world.Overlay.StartTask(a[0]);
    });

    /// <summary>task_start_counted(id): see <see cref="FieldOverlay.StartCounted"/>.</summary>
    [EventNative("task.start_counted", 0x1d3326f2503e25b1)]
    private void TaskStartCounted(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartCounted(a[0]));

    /// <summary>task_toggle_values(id, a, b): see <see cref="FieldOverlay.ToggleWithValues"/>.</summary>
    [EventNative("task.toggle_values", 0xc39d567f03be85a0)]
    private void TaskToggleValues(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.ToggleWithValues(a[0], a[1], a[2]));

    private static readonly (int Flag, int Actor)[] Slot31Lamps = [(253, 131), (254, 132), (255, 133), (257, 134), (252, 135), (251, 136)];

    /// <summary>task_toggle_cleared(id) clearing four record words (slot 65, task 9): <see cref="FieldOverlay.ToggleSeeded"/> with +0x04..+0x0A = 0.</summary>
    [EventNative("task.toggle_clear4", 0x4669f92d7b49b6bd)]
    private void TaskToggleClear4(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSeeded(a[0], 0, 0, 0, 0));

    /// <summary>
    /// task_toggle_cleared(id) clearing two record words (slots 26 and 45; and slot 115's toggle, 5 sites, the same
    /// behaviour coded separately): <see cref="FieldOverlay.ToggleSeeded"/> with +0x04 = +0x06 = 0.
    /// </summary>
    [EventNative("task.toggle_clear2", 0x1cdb05dcac22addc, 0x928cc66b4a67caaa)]
    private void TaskToggleClear2(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSeeded(a[0], 0, 0));

    /// <summary>task_start_armed(id, value): see <see cref="FieldOverlay.StartArmed"/>.</summary>
    [EventNative("task.start_armed", 0x019dd1e95c0c6cfe)]
    private void TaskStartArmed(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartArmed(a[0], a[1]));

    /// <summary>
    /// task_toggle_clear(id): <see cref="FieldOverlay.ToggleSeeded"/> with record +0x04 = 0. Four codings of it: C0095
    /// (23 sites in 4 slots), C0373, slot 53's C0207 (8 sites) and slot 109's inline toggle (2 sites).
    /// </summary>
    [EventNative("task_toggle_clear", 0x1f0c037adbe3df5f, 0xe811990b821f82bd, 0xe4e854a45421580b, 0xf0bdf922c2c4ad0a)]
    private void TaskToggleClearing(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSeeded(a[0], 0));

    /// <summary>
    /// C0105 task_start_param(id, parameter), 18 sites in 9 slots: <see cref="FieldOverlay.StartSeeded"/> with +0x04 =
    /// parameter and +0x06 = 0 (a running copy does not stop it; a second record starts).
    /// </summary>
    [EventNative("task_start_param", 0xcfa631cd7d1d1820)]
    private void TaskStartParameter(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSeeded(a[0], (short)a[1], 0));

    /// <summary>C0080 task_level(task, direction): see <see cref="FieldOverlay.StartLevelTask"/>.</summary>
    [EventNative("task.level", 0x58b8978c8f194d55)]
    private void TaskLevel(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartLevelTask(a[0], a[1]));

    /// <summary>C0060 effect_level(value): <see cref="FieldOverlay.EffectLevel"/> = value (32 bits).</summary>
    [EventNative("overlay.effect_level", 0xa8d663ac6e3c2193)]
    private void EffectLevel(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.EffectLevel = a[0]);

    /// <summary>C0103 task_circle_tables(task): see <see cref="FieldOverlay.StartCircleTables"/>.</summary>
    [EventNative("task.circle_tables", 0xe1861cf852aee2c4)]
    private void TaskCircleTables(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartCircleTables(a[0]));

    /// <summary>C0123: clears <see cref="FieldOverlay.EntryBytes12"/> (slot 28, 16 reached sites).</summary>
    [EventNative("overlay.clear_entries_12", 0x71af8681140bb6e5)]
    private void ClearEntries12(EventNativeCall call) => NativeEffect(call, 0, (world, _) => System.Array.Clear(world.Overlay.EntryBytes12));

    /// <summary>C0231: clears <see cref="FieldOverlay.EntryBytes22"/> (slot 43, 6 reached sites).</summary>
    [EventNative("overlay.clear_entries_22", 0x2e70c3cfbbdb12a4)]
    private void ClearEntries22(EventNativeCall call) => NativeEffect(call, 0, (world, _) => System.Array.Clear(world.Overlay.EntryBytes22));

    /// <summary>C0133(task) (15 sites): see <see cref="FieldOverlay.StartTaskOnce"/>.</summary>
    [EventNative("task.start_once", 0xa00e1d7c9f2352bf)]
    private void TaskStartOnce(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartTaskOnce(a[0]));

    /// <summary>
    /// C0124(task, a, b) (slots 19, 33, 43, and 15, 30, 78): see <see cref="FieldOverlay.StartSlot124Task"/>; the six
    /// fingerprints are copies (same instructions and constants: flag 1845 cleared, the running-task toggle, a free
    /// record and the four halfwords; the last three checked by partition R3 by listing both routines side by side).
    /// </summary>
    [EventNative("overlay.task_124", 0x30ae7126e110535c, 0xbe59d5820fd84f98, 0x96a18a811969894f,
        0x6109b5b38311397f, 0x7df98b1e68165f09, 0x7ad2af473d9515d1,
        // slots 32 and 84 (partition R2), same code with their own link addresses
        0xfde253a1cc4cdb5a, 0xb287e9c9e0979056)]
    private void Slot124Task(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartSlot124Task(world, a[0], a[1], a[2]));

    /// <summary>
    /// The light object's progress clear (5 sites in slots 56, 57, 58, 59 and 65, no arguments): <see cref="FieldOverlay.ObjectProgress"/>
    /// = 0. The routine's value is the upper half of the word's address, which is not meaningful.
    /// </summary>
    [EventNative("overlay.object_progress_clear", 0x6cf7d3d420a74437)]
    private void ObjectProgressClear(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.ObjectProgress = 0);

    /// <summary>The seeded block toggle (slots 62 and 77, 1 site each): see <see cref="FieldOverlay.ToggleSeededBlock"/>.</summary>
    [EventNative("task.seeded_block_toggle", 0x47c15cba49f02c5b)]
    private void SeededBlockToggle(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.ToggleSeededBlock(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>toggle_clear4(task), 3 sites in slots 25 and 50: see <see cref="FieldOverlay.ToggleClearing"/>.</summary>
    [EventNative("task.toggle_clear_words", 0x4ed35365e1720e55)]
    private void ToggleClear4R1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleClearing(a[0]));

    /// <summary>
    /// toggle_arg(task, value), 3 sites in slots 26, 38 and 118: a running task stops; otherwise the first free record
    /// starts it with +4 = value and +6 = 0 (<see cref="FieldOverlay.ToggleSeeded"/>; none free: the retail routine writes
    /// past the records, not modelled).
    /// </summary>
    [EventNative("task.toggle_arg_zero", 0xb96280fa73c9f9cd)]
    private void ToggleArgZeroR1(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSeeded(a[0], (short)a[1], 0));

    /// <summary>task_toggle_value_counted(id, value): see <see cref="FieldOverlay.ToggleWithValueCounted"/>.</summary>
    [EventNative("task.toggle_value_counted", 0xae1d38cdb7641532)]
    private void TaskToggleValueCounted(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleWithValueCounted(a[0], a[1]));

    /// <summary>
    /// Two starts that clear the record (slot 54 0xc9f839942e3a7c32 and slot 102 0x67c4c954a04ac02f, 1 site each):
    /// <see cref="FieldOverlay.StartSeeded"/> with +0x04..+0x0E = 0. With no free record retail writes past the table or
    /// through a null pointer, which is not modelled.
    /// </summary>
    [EventNative("task.start_cleared", 0xc9f839942e3a7c32, 0x67c4c954a04ac02f)]
    private void TaskStartCleared(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSeeded(a[0], 0, 0, 0, 0, 0, 0));

    /// <summary>
    /// Actor-attached GPU effect starters: start the named overlay task (if not already running) and register an effect slot
    /// tied to actor a[1] (slots 27/28/33/54 0xc35afb05ed254f85, 33 sites; slots 38/43 0xd3f9629d053c20fe, 3 sites).
    /// </summary>
    [EventNative("task.actor_fx_4", 0xc35afb05ed254f85, 0xd3f9629d053c20fe)]
    private void TaskActorFx4(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        if (world.Overlay.FindTask(a[0]) < 0) world.Overlay.StartTask(a[0]);
    });

    /// <summary>Actor-attached GPU effect starter (slots 45..48, 0x00248ca8ff90da3e, 4 sites): starts task a[0] for actor a[1].</summary>
    [EventNative("task.actor_fx_3", 0x00248ca8ff90da3e)]
    private void TaskActorFx3(EventNativeCall call) => NativeEffect(call, 3, (world, a) =>
    {
        if (world.Overlay.FindTask(a[0]) < 0) world.Overlay.StartTask(a[0]);
    });

    /// <summary>Actor-attached GPU effect starter (slot 58, 0xb02414d376d2085e, 13 sites): starts task a[0] for actor a[1].</summary>
    [EventNative("task.actor_fx_5", 0xb02414d376d2085e)]
    private void TaskActorFx5(EventNativeCall call) => NativeEffect(call, 5, (world, a) =>
    {
        if (world.Overlay.FindTask(a[0]) < 0) world.Overlay.StartTask(a[0]);
    });

    /// <summary>Slot 54 actor-attached GPU particle spawn (0xaba722aae929fd22, 7 sites): registers an overlay particle slot for actor a[1].</summary>
    [EventNative("task.actor_fx_slot54", 0xaba722aae929fd22)]
    private void TaskActorFxSlot54(EventNativeCall call) => NativeEffect(call, 3, (_, _) => { });

    /// <summary>Slot 19 CLUT-saving task toggle (0xc5029dd646511c40, 6 sites) and slot 91 task toggle (0x4ee3c2f8c352be8d, 5 sites).</summary>
    [EventNative("task.toggle_fx_1", 0xc5029dd646511c40, 0x4ee3c2f8c352be8d)]
    private void TaskToggleFx1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleTask(a[0]));

    /// <summary>Slot 35 particle-buffer task starter (0x9210fa9cbf0fa991, 6 sites): starts task a[0] if not already running.</summary>
    [EventNative("task.start_fx_1", 0x9210fa9cbf0fa991)]
    private void TaskStartFx1(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        if (world.Overlay.FindTask(a[0]) < 0) world.Overlay.StartTask(a[0]);
    });

    /// <summary>Slot 57 actor-attached visual effect starter (0x4a802e2443971b90, 6 sites): starts task a[0] for actor a[1].</summary>
    [EventNative("task.actor_fx_2", 0x4a802e2443971b90)]
    private void TaskActorFx2(EventNativeCall call) => NativeEffect(call, 2, (world, a) =>
    {
        if (world.Overlay.FindTask(a[0]) < 0) world.Overlay.StartTask(a[0]);
    });
}
