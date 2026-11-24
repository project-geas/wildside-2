// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Engine.Flow;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-2 native routines (fingerprints ≡ 2 mod 5). Each behaviour was established by reading the routine's code
/// (the user's allowed last resort, local disassembly of the slot routine only) and checked against the scripts that
/// call it; it is written independently. Survey clusters are named for cross-reference.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>C0028 room_change_parameters(a, b): <see cref="FieldWorld.RoomChangeA"/> = a, <see cref="FieldWorld.RoomChangeB"/> = b (16 bits each). 99 sites in 51 slots.</summary>
    [EventNative("room_change_parameters", 0xc05e53435a386090)]
    private void RoomChangeParameters(EventNativeCall call) => NativeEffect(call, 2, (world, a) =>
    {
        world.RoomChangeA = (short)a[0];
        world.RoomChangeB = (short)a[1];
    });

    /// <summary>C0052 actor_clear_flag50_4000(actor): clears bit 0x4000 of <see cref="FieldActor.Flags50"/>. 49 sites in 23 slots.</summary>
    [EventNative("actor_clear_flag50_4000", 0x5ef42cae785fe75f)]
    private void ActorClearFlag4000(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.Flags50 = (ushort)(actor.Flags50 & ~0x4000);
    });

    /// <summary>C0061 actor_push_position(actor): see <see cref="FieldOverlay.PushPosition"/>. 38 sites in 7 slots.</summary>
    [EventNative("actor_push_position", 0x04bcfb2fa01403bd)]
    private void ActorPushPosition(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.PushPosition(world.Actor(a[0])));

    /// <summary>C0095 task_toggle_clear(id): see <see cref="FieldOverlay.ToggleTaskClearing"/>. 23 sites in 4 slots.</summary>
    [EventNative("task_toggle_clear", 0x1f0c037adbe3df5f)]
    private void TaskToggleClearing(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleTaskClearing(a[0]));

    /// <summary>C0105 task_start_param(id, parameter): see <see cref="FieldOverlay.StartTaskWithParameter"/>. 18 sites in 9 slots.</summary>
    [EventNative("task_start_param", 0xcfa631cd7d1d1820)]
    private void TaskStartParameter(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartTaskWithParameter(a[0], a[1]));

    /// <summary>C0075 actor_turn_start(task, actor, direction): see <see cref="FieldOverlay.StartTurn"/>. 28 sites in 2 slots.</summary>
    [EventNative("actor_turn_start", 0xbfc1cd4efa3bcb67)]
    private void ActorTurnStart(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartTurn(a[0], a[1], a[2]));

    /// <summary>C0045 actor_sequence(task, actor, a, b, c): see <see cref="FieldOverlay.StartActorSequence"/>. 56 sites in 11 slots.</summary>
    [EventNative("actor_sequence", 0x1c93d296cec2e747)]
    private void ActorSequence(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.StartActorSequence(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>C0394 actor_arc_clear(): see <see cref="FieldOverlay.ClearJumps"/>. Same jump array as actor_arc_move in slots 3 and 4.</summary>
    [EventNative("actor_arc_clear", 0x7bcb096002118950)]
    private void ActorArcClear(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.ClearJumps());

    /// <summary>C0109 render_mode_set(): see <see cref="FieldWorld.Render17D"/>; the routine reads no argument.</summary>
    [EventNative("render_mode_set", 0xa7589940ecb0984c)]
    private void RenderModeSet(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        world.Render15136 = 2; world.Render17E = 1; world.Render17D = 5;
    });

    /// <summary>C0214 var_from_leader_15(i): var[i] (i taken as 16 bits) = <see cref="FieldWorld.LeaderByte15"/>, sign-extended. 7 sites in 5 slots.</summary>
    [EventNative("var_from_leader_15", 0x1739cc3c066ce7d5)]
    private void VariableFromLeader15(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Variables[(short)a[0]] = world.LeaderByte15);

    /// <summary>
    /// C0044 actors_settle_in_box(actor), slot 49 only (58 sites, ids 103..128): the box is the actor's position in whole
    /// units, less half of its bytes +0x27 (width in x) and +0x29 (depth in z), extending by those bytes (the bytes
    /// actor_set_tint writes: their reading as a size here is the routine's own). The leader, and then each actor with id
    /// 192..195 as the lookup finds it (an id that is not there names entry 0), whose whole-unit x and z lie strictly
    /// inside the box is put on the ground: y = <see cref="IFieldStage.GroundHeight"/>(x, y - 256, z, 8) &lt;&lt; 8.
    /// Positions are divided toward zero. The ground is the stage's, so this is a presented command.
    /// </summary>
    [EventNative("actors_settle_in_box", 0xba15f9d1cf2f28da)]
    private void ActorsSettleInBox(EventNativeCall call)
    {
        NativeArguments(call, 1);
        var actor = call.Arguments[0];
        Emit(new Instruction(world =>
        {
            int id = actor(world);
            return new EventCommand((IFieldStage stage, FieldWorld w, in PresentationReceipt _) => SettleInBox(stage, w, id));
        }));
    }

    internal static void SettleInBox(IFieldStage stage, FieldWorld world, int id)
    {
        var box = world.Actor(id);
        int left = box.Position.X / 256 - (box.TintRed >> 1), near = box.Position.Z / 256 - (box.TintBlue >> 1);
        Settle(world.Leader.Position);
        for (int other = 192; other < 196; other++) Settle(world.Actor(other).Position);

        void Settle(FieldPoint point)
        {
            int x = point.X / 256, z = point.Z / 256;
            if (left < x && x < left + box.TintRed && near < z && z < near + box.TintBlue)
                point.Y = stage.GroundHeight(x, point.Y / 256 - 256, z, 8) << 8;
        }
    }

    /// <summary>C0085 fireball_add(task, x0, y0, z0, x1, y1, z1): see <see cref="FieldOverlay.AddFireball"/>. 26 sites in slot 56.</summary>
    [EventNative("fireball_add", 0x36187811587328e0)]
    private void FireballAdd(EventNativeCall call) =>
        NativeEffect(call, 7, (world, a) => world.Overlay.AddFireball(world, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));

    /// <summary>
    /// C0086 palette_mask_toggle(task): see <see cref="FieldOverlay.TogglePalettePulse"/>; when it starts the task,
    /// the routine masks the palettes <see cref="FieldOverlay.PulsePalettes"/> (<see cref="IFieldStage.MaskPalettes"/>).
    /// Video memory is the stage's, so the call is a presented command.
    /// </summary>
    [EventNative("palette_mask_toggle", 0x164274dd5ceb5b63)]
    private void PaletteMaskToggle(EventNativeCall call)
    {
        NativeArguments(call, 1);
        var task = call.Arguments[0];
        Emit(new Instruction(world =>
        {
            int id = task(world);
            return new EventCommand((IFieldStage stage, FieldWorld w, in PresentationReceipt _) =>
            {
                if (w.Overlay.TogglePalettePulse(id)) stage.MaskPalettes(FieldOverlay.PulsePalettes);
            });
        }));
    }

    /// <summary>C0139 object_show(index): see <see cref="FieldOverlay.ShowObject"/>. 14 sites in 4 slots.</summary>
    [EventNative("object_show", 0x1324b73d5cfae2af)]
    private void ObjectShow(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ShowObject(a[0], true));

    /// <summary>C0087 object_hide(index): see <see cref="FieldOverlay.ShowObject"/>. 25 sites in 5 slots.</summary>
    [EventNative("object_hide", 0x8d346c2ba675b36a)]
    private void ObjectHide(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ShowObject(a[0], false));
}
