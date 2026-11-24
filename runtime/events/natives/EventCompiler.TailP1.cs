// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Engine.Flow;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-1 native routines (fingerprint % 5 == 1). Each behaviour was established by reading the routine's code
/// (the user's allowed last resort; local disassembly of the installed slots), written independently, and checked
/// against the scripts that call it. Task launchers keep their state on <see cref="FieldOverlay"/>
/// (<c>FieldOverlay.TailP1.cs</c>). A routine whose return register holds only an address or a leftover value leaves
/// the result register unchanged, as the shared bindings do.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>actor_fade(task, actor): see <see cref="FieldOverlay.FadeActor"/>. 61 sites in slots 30, 56 and 84.</summary>
    [EventNative("actor.fade", 0xaeb3f82217c854db)]
    private void ActorFade(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.FadeActor(a[0], a[1]));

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

    /// <summary>drift_velocity(x, y, z): see <see cref="FieldOverlay.SetDrift"/>. 35 sites in slot 22.</summary>
    [EventNative("slot22.drift_velocity", 0x1240ec35be5efeb1)]
    private void DriftVelocity(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.SetDrift(a[0], a[1], a[2]));

    /// <summary>drift_toggle(task, fast, step): see <see cref="FieldOverlay.ToggleDrift"/>. 12 sites in slot 22.</summary>
    [EventNative("slot22.drift_toggle", 0x3d27937cc578377b)]
    private void DriftToggle(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.ToggleDrift(a[0], a[1], a[2]));

    /// <summary>burst(task, actor, dx, dy, dz): see <see cref="FieldOverlay.StartBurst"/>. 17 sites in slot 27.</summary>
    [EventNative("slot27.burst", 0x05e039728dd90ec2)]
    private void Burst(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartBurst(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>ring_toggle(task, actor, red, green, blue): see <see cref="FieldOverlay.ToggleRings"/>. Slots 56..59.</summary>
    [EventNative("ring.toggle", 0x6884db449835afc6)]
    private void RingToggle(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.ToggleRings(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>pulse_toggle(task): see <see cref="FieldOverlay.TogglePulse"/>. Slots 10, 17 and 49.</summary>
    [EventNative("pulse.toggle", 0xb5fcc2c6cf63c873)]
    private void PulseToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.TogglePulse(world, a[0]));

    /// <summary>effect_add(task, actor): see <see cref="FieldOverlay.AddEffectActor"/>. 12 sites in slot 80.</summary>
    [EventNative("slot80.effect_add", 0x953fe4c81773a5df)]
    private void EffectAdd(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.AddEffectActor(world, a[0], a[1]));

    /// <summary>
    /// actor_flag50_4000(actor): sets bit 0x4000 of the actor's <see cref="FieldActor.Flags50"/> (the guard bit the arc
    /// jumps test). Slots 4, 15 and 77, one call per actor (for example actors 42..46 in slot 4).
    /// </summary>
    [EventNative("actor.flag50_set_4000", 0xca90845887f1acb6)]
    private void ActorFlag50Set4000(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.Flags50 |= 0x4000;
    });

    /// <summary>
    /// leader_restore_mark(): the leader's position becomes the overlay's saved point (<see cref="FieldOverlay.LeaderMarkX"/>
    /// …, whole units, shifted left by 8). The point is saved by a sibling routine (fingerprint 0xfa6c38f9517d5fc4, slot
    /// 15 +0x80152754) from the leader's position rounded toward zero. 10 slots.
    /// </summary>
    [EventNative("leader.restore_mark", 0xedcec58e105a631d)]
    private void LeaderRestoreMark(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
        world.Leader.Position.Set(world.Overlay.LeaderMarkX << 8, world.Overlay.LeaderMarkY << 8, world.Overlay.LeaderMarkZ << 8));

    /// <summary>
    /// palette_task_toggle(task): see <see cref="FieldOverlay.TogglePaletteTask"/>; when the palette edit is due the stage
    /// applies <see cref="FieldOverlay.TranslucentPalette"/>. 11 sites in slot 30 (task 2).
    /// </summary>
    [EventNative("slot30.palette_task", 0x80c961a6eb274ebb)]
    private void PaletteTask(EventNativeCall call) => Emit(new Instruction(world =>
    {
        bool edits = world.Overlay.TogglePaletteTask(world, call.Evaluate(world, 1)[0]);
        return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
        {
            if (edits) stage.EditClut(FieldOverlay.TranslucentPalette);
        });
    }));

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
    /// actor_shade_red(actor, red): the actor's <see cref="FieldActor.ShadeRed"/> (model +0x04). Script context: slot 33
    /// steps actor 48 through 255, 224, 192 and 160.
    /// </summary>
    [EventNative("actor.shade_red", 0x3b2408d6e6ff714c)]
    private void ActorShadeRed(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Actor(a[0]).ShadeRed = (byte)a[1]);

    /// <summary>
    /// actor_index(id): the actor table index the shared lookup finds for the id (the highest index from count-1 down
    /// to 1 with that id, otherwise 0), to the result register. Slot 59, ids 156..163.
    /// </summary>
    [EventNative("actor.index", 0xb1a8f67bc5749ea1)]
    private void ActorIndex(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.Actors.IndexOf(world.Actor(a[0])));

    /// <summary>
    /// actor_clear_box_height(actor): the actor's <see cref="FieldActor.BoxSizeY"/> (entry +0x28) becomes 0. Slot 3,
    /// actors 20, 22, 63 and 64.
    /// </summary>
    [EventNative("actor.clear_box_height", 0xb6e2ff5e205658ad)]
    private void ActorClearBoxHeight(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Actor(a[0]).BoxSizeY = 0);

    /// <summary>actor_set_byte49(actor, value): the actor's <see cref="FieldActor.Byte49"/>. Slot 62 sets it to 1 on actors 124..127.</summary>
    [EventNative("actor.set_byte49", 0xedf336de05d0306d)]
    private void ActorSetByte49(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Actor(a[0]).Byte49 = (byte)a[1]);

    /// <summary>field_word_5e(): <see cref="FieldWorld.FieldWord5E"/> (sign-extended) to the result register. Slots 23..25.</summary>
    [EventNative("field.word_5e", 0x4d8dbf8664d265ca)]
    private void FieldWord5E(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.FieldWord5E);

    /// <summary>
    /// clear_palette_rows(n): VRAM rows 480 + n and 481 + n, x 0..255, are filled with 0x8000 (black with the
    /// semi-transparency bit), a <see cref="ClutOperation.Fill"/>. Slots 19, 27, 66 and 78 call it with 0 or 1.
    /// </summary>
    [EventNative("vram.clear_palette_rows", 0x72e5b438d6e8273e)]
    private void ClearPaletteRows(EventNativeCall call) => Emit(new Instruction(world =>
    {
        var fill = new ClutEdit(0, ClutEdit.FirstRow + call.Evaluate(world, 1)[0], 256, 2, ClutOperation.Fill, 0x8000);
        return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.EditClut(fill));
    }));

    /// <summary>task_start_counted(id): see <see cref="FieldOverlay.StartCounted"/>.</summary>
    [EventNative("task.start_counted", 0x1d3326f2503e25b1)]
    private void TaskStartCounted(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartCounted(a[0]));

    /// <summary>task_toggle_values(id, a, b): see <see cref="FieldOverlay.ToggleWithValues"/>.</summary>
    [EventNative("task.toggle_values", 0xc39d567f03be85a0)]
    private void TaskToggleValues(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.ToggleWithValues(a[0], a[1], a[2]));

    /// <summary>slot66_add(task, actor, value): see <see cref="FieldOverlay.AddSlot66Actor"/>.</summary>
    [EventNative("slot66.add_actor", 0x618bf649eed26543)]
    private void Slot66AddActor(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.AddSlot66Actor(a[0], a[1], a[2]));

    /// <summary>
    /// slot31_dim_unlit(): for each (story flag, actor) of (253, 131), (254, 132), (255, 133), (257, 134), (252, 135) and
    /// (251, 136) whose flag is clear, the actor's <see cref="FieldActor.ShadeCode"/> gains bit 0x20 and its shade colour
    /// becomes 64, 64, 64. Six sites in slot 31.
    /// </summary>
    [EventNative("slot31.dim_unlit", 0x203c8c37b969eb59)]
    private void Slot31DimUnlit(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        foreach (var (flag, id) in Slot31Lamps)
        {
            if (world.Flags[flag] != 0) continue;
            var actor = world.Actor(id);
            actor.ShadeCode |= 0x20;
            actor.ShadeRed = actor.ShadeGreen = actor.ShadeBlue = 64;
        }
    });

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

    /// <summary>slot73_toggle(task, mode): see <see cref="FieldOverlay.ToggleSlot73"/>.</summary>
    [EventNative("slot73.toggle", 0x8c5e1898bb7aeae4)]
    private void Slot73Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot73(a[0], a[1]));
}
