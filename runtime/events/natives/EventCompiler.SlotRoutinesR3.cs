// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Engine.Flow;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition R3 (fingerprints ≡ 3 mod 5): single-slot native routines. Each behaviour was established by reading the
/// routine's code (the user's allowed last resort) and is written independently; the evidence is on each binding or on
/// the state owner it calls.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>Where slot 62's actor chain table lies in its image (the launcher's and its handler's base address).</summary>
    private const uint Slot62ActorChain = 0x8014EED4;

    /// <summary>
    /// Slot 62's chain launcher (task, key): see <see cref="FieldOverlay.StartActorChain"/>. The table is the slot data's,
    /// read here once per call site and copied into the overlay on first use; the routine exists only in slot 62.
    /// </summary>
    [EventNative("slot62.actor_chain", 0x524389587f6c4357)]
    private void Slot62ActorChainLauncher(EventNativeCall call)
    {
        if (Slot.Index != 62) throw Fail(EventFault.BadOperand, $"the actor chain launcher is linked at slot 62's table, not in slot {Slot.Index}");
        var table = FieldOverlay.ReadActorChain(Slot, Slot62ActorChain);
        NativeEffect(call, 2, (world, a) => world.Overlay.StartActorChain(world, table, a[0], a[1]));
    }

    /// <summary>Slot 27's actor_yaw_to_block(actor, block): see <see cref="FieldOverlay.CopyYawToBlock"/>; the value goes to the result register.</summary>
    [EventNative("slot27.actor_yaw_to_block", 0x195f67b1cd53c8e1)]
    private void Slot27ActorYawToBlock(EventNativeCall call) => NativeValue(call, 2, (world, a) => world.Overlay.CopyYawToBlock(world, a[0], a[1]));

    /// <summary>Slots 38 and 118: actor_place_from_or_leader(from, to, dx, dy, dz) (unlike C0219, -1 names the leader on either side; the value is returned): see <see cref="FieldWorld.PlaceActorFrom"/>; its value goes to the result register.</summary>
    [EventNative("actor.place_from_or_leader", 0x8763f877cacf7100)]
    private void ActorPlaceFromOrLeader(EventNativeCall call) => NativeValue(call, 5, (world, a) => world.PlaceActorFrom(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>leader_quarter(actor): see <see cref="FieldWorld.LeaderQuarter"/>; the value goes to the result register.</summary>
    [EventNative("leader.quarter", 0x8fab4bc391570bdd)]
    private void LeaderQuarter(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.LeaderQuarter(a[0]));

    /// <summary>Slot 65's leader_in_actor_box(actor, mx, my, mz): see <see cref="FieldWorld.LeaderInActorBox"/>.</summary>
    [EventNative("slot65.leader_in_actor_box", 0x835439feab5dc088)]
    private void LeaderInActorBox(EventNativeCall call) => NativeValue(call, 4, (world, a) => world.LeaderInActorBox(a[0], a[1], a[2], a[3]));

    /// <summary>
    /// Slot 24's render_point_a(x, y, z): see <see cref="FieldWorld.PlaceRenderPointA"/>. Script context: slot 24 (in the
    /// opening) calls it with (-1, -60) and with fixed points such as (-200, -50, 350).
    /// </summary>
    [EventNative("slot24.render_point_a", 0x3cf54d55fc1ff9f9)]
    private void RenderPointA(EventNativeCall call) => NativeValue(call, 3, (world, a) => world.PlaceRenderPointA(a[0], a[1], a[2]));

    /// <summary>spoke_effect(task, count, data): see <see cref="FieldOverlay.StartSpokes"/>.</summary>
    [EventNative("effect.spokes", 0x80c74f651f3f6560)]
    private void SpokeEffect(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartSpokes(world, a[0], a[1], a[2]));

    /// <summary>sparkle_effect(task, mode, r, g, b): see <see cref="FieldOverlay.StartSparkles"/>.</summary>
    [EventNative("effect.sparkles", 0xd095bd6e8ff01af3)]
    private void SparkleEffect(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.StartSparkles(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 24's hinge(task): see <see cref="FieldOverlay.StartHinge"/>.</summary>
    [EventNative("slot24.hinge", 0xe6417d53cb715185)]
    private void Slot24Hinge(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartHinge(world, a[0]));

    /// <summary>Slot 92's level_task(task, mode): see <see cref="FieldOverlay.StartLevelPair"/>.</summary>
    [EventNative("slot92.level_task", 0x44867a7de3351b20)]
    private void Slot92LevelTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartLevelPair(a[0], a[1]));

    /// <summary>
    /// vram_copy_task with two words (task, a, row): <see cref="FieldOverlay.StartClutTaskTwoWords"/>; when it starts the
    /// task the stage marks colour-table row 480 + row semi-transparent where not 0
    /// (<see cref="ClutOperation.SetSemiTransparentOpaque"/>: the routine reads the 256 colours back, ORs 0x8000 into each
    /// that is not 0 and loads them back, waiting for the GPU after each transfer).
    /// </summary>
    [EventNative("display.clut_task_two_words", 0x2e73a42ad92c65e0)]
    private void ClutTaskTwoWords(EventNativeCall call) => Emit(new Instruction(world =>
    {
        var a = call.Evaluate(world, 3);
        bool started = world.Overlay.StartClutTaskTwoWords(world, a[0], a[1], a[2]) >= 0;
        var edit = ClutEdit.Row((short)a[2], ClutOperation.SetSemiTransparentOpaque);
        return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
        {
            if (started) stage.EditClut(edit);
        });
    }));

    /// <summary>Slot 49's actor_flag_bit(actor, bit): see <see cref="FieldWorld.SetActorFlagBit"/>; its value goes to the result register.</summary>
    [EventNative("slot49.actor_flag_bit", 0x352061bca734badf)]
    private void ActorFlagBit(EventNativeCall call) => NativeValue(call, 2, (world, a) => world.SetActorFlagBit(a[0], a[1]));

    /// <summary>Slot 22's clear_actor_21(): see <see cref="FieldWorld.ClearActor21"/>; its value goes to the result register.</summary>
    [EventNative("slot22.clear_actor_21", 0xb7f9b129cd642141)]
    private void Slot22ClearActor21(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.ClearActor21());

    /// <summary>Slot 65's once_task(task): see <see cref="FieldOverlay.StartSlot65Once"/>.</summary>
    [EventNative("slot65.once_task", 0xa3b71a501b137413)]
    private void Slot65OnceTask(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot65Once(world, a[0]));

    /// <summary>Slot 17's value_task(task, value): see <see cref="FieldOverlay.StartSlot17Value"/>.</summary>
    [EventNative("slot17.value_task", 0xbc0762cc17718b4c)]
    private void Slot17ValueTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot17Value(a[0], a[1]));

    /// <summary>Slot 47's actor_entry(task, actor, a, b): see <see cref="FieldOverlay.AddSlot47Entry"/>.</summary>
    [EventNative("slot47.actor_entry", 0x93eca425699f4f2e)]
    private void Slot47ActorEntry(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.AddSlot47Entry(world, a[0], a[1], a[2], a[3]));

    /// <summary>Slot 51's record_task(task, a, b): see <see cref="FieldOverlay.StartSlot51Record"/>.</summary>
    [EventNative("slot51.record_task", 0x2322636d07e097a9)]
    private void Slot51RecordTask(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartSlot51Record(a[0], a[1], a[2]));

    /// <summary>Slot 72's word_task(task, a, b, c, d): see <see cref="FieldOverlay.StartSlot72Words"/>.</summary>
    [EventNative("slot72.word_task", 0xcef2d85497091de7)]
    private void Slot72WordTask(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartSlot72Words(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 84's restart(task): see <see cref="FieldOverlay.RestartSlot84"/>; its value goes to the result register.</summary>
    [EventNative("slot84.restart", 0x087f2f12fc7c55c5)]
    private void Slot84Restart(EventNativeCall call)
    {
        if (Slot.Index != 84) throw Fail(EventFault.BadOperand, $"the restart routine returns slot 84's record addresses, not slot {Slot.Index}'s");
        NativeValue(call, 1, (world, a) => world.Overlay.RestartSlot84(a[0]));
    }
}
