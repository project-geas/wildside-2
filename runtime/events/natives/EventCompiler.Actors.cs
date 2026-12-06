// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Native actor routines: synchronous changes of an entry of <see cref="FieldWorld.Actors"/>, found with
/// <see cref="FieldWorld.Actor"/>. Each behaviour was established by reading the routine's code (the user's allowed
/// last resort) and is written independently. Survey clusters are named for cross-reference.
/// </summary>
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;
using System.Buffers.Binary;
using System;
using Wol.Engine.Flow;
public sealed partial class EventCompiler
{
    /// <summary>C0010 actor_set_box_size(actor, x, y, z): the three bytes of <see cref="FieldActor.BoxSizeX"/>….</summary>
    [EventNative("actor_set_box_size", 0x8886af31ce4d7f98)]
    private void ActorSetBoxSize(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.BoxSizeX = (byte)a[1]; actor.BoxSizeY = (byte)a[2]; actor.BoxSizeZ = (byte)a[3]; actor.BoxFromShape = false;
    });

    /// <summary>C0013 actor_set_motion(actor, motion): <see cref="FieldActor.Motion"/> (16 bits).</summary>
    [EventNative("actor_set_motion", 0x1d5b7126896edbf3)]
    private void ActorSetMotion(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Actor(a[0]).Motion = (short)a[1]);

    /// <summary>C0017 actor_set_rotation(actor, x, y, z): see <see cref="FieldActor.SetRotation"/>.</summary>
    [EventNative("actor_set_rotation", 0x04a897237d28b131)]
    private void ActorSetRotation(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Actor(a[0]).SetRotation(a[1], a[2], a[3]));

    /// <summary>
    /// C0020 actor_set_anim(actor, anim): see <see cref="FieldActor.SetAnimation"/>. The retail's routine (slot 23,
    /// 0x8014D63C) writes the number at the model's +0x02 and clears the model's +0x21, and nothing else.
    /// </summary>
    [EventNative("actor_set_anim", 0xe6f1146283c70b46)]
    private void ActorSetAnimation(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Actor(a[0]).SetAnimation(a[1]));

    /// <summary>C0027 actor_copy_position(from, to): copies a position; see <see cref="FieldWorld.PositionOf"/> for -1.</summary>
    [EventNative("actor_copy_position", 0x0e04f2d27e6c59b5)]
    private void ActorCopyPosition(EventNativeCall call) => NativeEffect(call, 2, (world, a) =>
    {
        var from = world.PositionOf(a[0]);
        world.PositionOf(a[1]).CopyFrom(from);
    });

    /// <summary>C0030 actor_change_flags(actor, set, low, high, word50): see <see cref="FieldActor.ChangeFlags"/>; the actor id is taken as 16 bits.</summary>
    [EventNative("actor_change_flags", 0xe6301765f35bd75a)]
    private void ActorChangeFlags(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Actor((short)a[0]).ChangeFlags(a[1], a[2], a[3], a[4]));
}

public sealed partial class EventCompiler
{
    /// <summary>Slot 53 actor.mark_69(actor), 48 sites: entry +0x48 of the actor becomes 69.</summary>
    [EventNative("actor.mark_69", 0x1126bb0086eaa0be)]
    private void ActorMark69(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Actor((short)a[0]).Byte48 = 69);

    /// <summary>actor_hop_counted(task, actor, height, count, frames), 47 sites in 11 slots: see <see cref="FieldOverlay.StartCountedHop"/>.</summary>
    [EventNative("actor.hop_counted", 0x99b7a770e504c429)]
    private void ActorHopCounted(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.StartCountedHop(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>actor_pop_position(actor), 38 sites in 7 slots: see <see cref="FieldOverlay.PopPosition"/>.</summary>
    [EventNative("actor.pop_position", 0xf6e88b314388d021)]
    private void ActorPopPosition(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.PopPosition(world.Actor((short)a[0])));

    /// <summary>actor_move(task, actor, x, y, z, speed, absolute), 33 sites in 14 slots: see <see cref="FieldOverlay.StartMove"/>.</summary>
    [EventNative("actor.move", 0xa700b4aa82008a1e)]
    private void ActorMove(EventNativeCall call) =>
        NativeEffect(call, 7, (world, a) => world.Overlay.StartMove(world, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));

    /// <summary>
    /// actor_hide_flag(actor, clear), 18 sites in 6 slots: flags +0x50 bit 0x40 of the actor is set when
    /// <c>clear</c> is 0 and cleared otherwise.
    /// </summary>
    [EventNative("actor.flag50_40", 0xa959ca86a0e0de9b)]
    private void ActorFlag40(EventNativeCall call) =>
        NativeEffect(call, 2, (world, a) => world.Actor((short)a[0]).MarkFlag40(a[1]));

    /// <summary>actor_mark_200(actor), 18 sites in 6 slots: sets flags +0x50 bit 0x200 of the actor (the bit the jump routines also set).</summary>
    [EventNative("actor.flag50_200", 0xbf602017f21ed927)]
    private void ActorFlag200(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Actor((short)a[0]).Flags50 |= 0x200);

    /// <summary>leader_save_position(), 11 sites in 10 slots: see <see cref="FieldOverlay.SaveLeaderPosition"/>.</summary>
    [EventNative("leader.save_position", 0xfa6c38f9517d5fc4)]
    private void SaveLeaderPosition(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.SaveLeaderPosition(world));

    /// <summary>colour_fade(task, actor, red, green, blue, frames), 21 sites in 8 slots: see <see cref="FieldOverlay.StartScaledColourFade"/>.</summary>
    [EventNative("actor.colour_fade", 0xca3a03352cb49d49)]
    private void ScaledColourFade(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.StartScaledColourFade(world, a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>Slot 28 routine(i), 3 sites: var[i] = the leader record's byte +0x15, sign-extended (<see cref="FieldWorld.LeaderByte15"/>).</summary>
    [EventNative("leader.record15_to_var", 0x80d9871fd829465c)]
    private void LeaderRecordToVariable(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Variables[a[0]] = world.LeaderByte15);

    /// <summary>Slot 30 routine(), 2 sites: returns the leader record's byte +0x15, sign-extended.</summary>
    [EventNative("leader.record15", 0x1ec347a661693ec2)]
    private void LeaderByte15(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.LeaderByte15);

    /// <summary>actor_fade(task, actor): see <see cref="FieldOverlay.FadeActor"/>. 61 sites in slots 30, 56 and 84.</summary>
    [EventNative("actor.fade", 0xaeb3f82217c854db)]
    private void ActorFade(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.FadeActor(a[0], a[1]));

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

    /// <summary>
    /// C0044 actors_settle_in_box(actor), slot 49 only (58 sites, ids 103..128): the box is the actor's position in whole
    /// units, less half of its box size in x (<see cref="FieldActor.BoxSizeX"/>, +0x27) and z (+0x29), extending by
    /// those sizes. The leader, and then each actor with id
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

    /// <summary>C0139 object_show(index): see <see cref="FieldOverlay.ShowObject"/>. 14 sites in 4 slots.</summary>
    [EventNative("object_show", 0x1324b73d5cfae2af)]
    private void ObjectShow(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ShowObject(a[0], true));

    /// <summary>C0087 object_hide(index): see <see cref="FieldOverlay.ShowObject"/>. 25 sites in 5 slots.</summary>
    [EventNative("object_hide", 0x8d346c2ba675b36a)]
    private void ObjectHide(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ShowObject(a[0], false));

    /// <summary>
    /// C0047 and C0082 actor_colour_fade(task, actor, colours, step): see <see cref="FieldOverlay.FadeColour"/>. The two
    /// codings differ only in how many fades the slot links: 6 (C0047, 51 reached sites) or 32 (C0082, 26).
    /// </summary>
    [EventNative("actor.colour_fade_6", 0x9c53614747048328)]
    private void ActorColourFadeSix(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 4, (world, a) => world.Overlay.FadeColour(slot, 6, a[0], a[1], a[2], a[3]));
    }

    /// <inheritdoc cref="ActorColourFadeSix"/>
    [EventNative("actor.colour_fade_32", 0x28c7f2e6093d51dd)]
    private void ActorColourFadeThirtyTwo(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 4, (world, a) => world.Overlay.FadeColour(slot, FieldOverlay.ColourFadeCapacity, a[0], a[1], a[2], a[3]));
    }

    /// <summary>C0056 actor_sequence(task, actor, mode, data): see <see cref="FieldOverlay.SequenceActorTask"/>.</summary>
    [EventNative("actor.sequence", 0xf672ba4708449222)]
    private void ActorSequenceTask(EventNativeCall call) =>
        NativeEffect(call, 4, (world, a) => world.Overlay.SequenceActorTask(a[0], a[1], a[2], a[3]));

    /// <summary>C0066 actor_turn(task, actor, axis, angle, frames): see <see cref="FieldOverlay.TurnActorModel"/>.</summary>
    [EventNative("actor.turn", 0x718a35129bd49b31)]
    private void ActorTurn(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.TurnActorModel(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>
    /// C0059 actor_model_offset(actor, x, y, z): <see cref="FieldActor.ModelOffsetX"/>, Y and Z (16 bits each). Slot 44
    /// writes it 40 times, one axis per call.
    /// </summary>
    [EventNative("actor.model_offset", 0xf3661c6c71e25b9d)]
    private void ActorModelOffset(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.ModelOffsetX = (short)a[1]; actor.ModelOffsetY = (short)a[2]; actor.ModelOffsetZ = (short)a[3];
    });

    /// <summary>
    /// C0092 actor_entry_4a(actor, value): clears <see cref="FieldActor.Byte49"/> and sets <see cref="FieldActor.Word4A"/>
    /// (16 bits). Slot 34 calls it 24 times with pairs such as (64, 70) and (66, 40).
    /// </summary>
    [EventNative("actor.entry_4a", 0xa442dd95f95a279b)]
    private void ActorWord4A(EventNativeCall call) => NativeEffect(call, 2, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.Byte49 = 0; actor.Word4A = (short)a[1];
    });

    /// <summary>
    /// C0113 leader_hit_10() (slot 27, 18 reached sites): when <see cref="FieldWorld.HitRequest"/> is
    /// clear, makes a hit request of 10 (1, -1, 10, as the fireball's test does with 100) and returns 10; otherwise
    /// returns 1 (the routine's v0, which the result register takes).
    /// </summary>
    [EventNative("leader.hit_10", 0x343ea1fb79976590)]
    private void LeaderHit10(EventNativeCall call) => NativeValue(call, 0, (world, _) =>
    {
        if (world.HitRequest != 0) return 1;
        world.HitRequest = 1; world.HitByte1 = -1; world.HitAmount = 10;
        return 10;
    });

    /// <summary>C0157 actor_lever_turn(task, actor): see <see cref="FieldOverlay.TurnLever"/>.</summary>
    [EventNative("actor.lever_turn", 0xffdf1e99e532b8c7)]
    private void ActorLeverTurn(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.TurnLever(a[0], a[1]));

    /// <summary>C0206 actor_pair_swing(task, first, second, direction): see <see cref="FieldOverlay.SwingPair"/>.</summary>
    [EventNative("actor.pair_swing", 0x5adf2619d2dfa365)]
    private void ActorPairSwing(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.SwingPair(a[0], a[1], a[2], a[3]));

    /// <summary>C0209 actor_body_fade(task, actor, mode): see <see cref="FieldOverlay.FadeBody"/>.</summary>
    [EventNative("actor.body_fade", 0x10f3663084feeeb9)]
    private void ActorBodyFade(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.FadeBody(a[0], a[1], a[2]));

    /// <summary>C0216 order_bit(n): see <see cref="FieldWorld.TestOrderBit"/>.</summary>
    [EventNative("order.bit", 0xe41f3a2ccae13ec6)]
    private void OrderBit(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.TestOrderBit(a[0]));

    /// <summary>C0128 actor_set_box_offset(actor, x, y, z): <see cref="FieldActor.BoxOffsetX"/>, y and z (slot 58, 16 reached sites).</summary>
    [EventNative("actor.set_box_offset", 0x33786661eaa192fc)]
    private void ActorSetBoxOffset(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.BoxOffsetX = (sbyte)a[1]; actor.BoxOffsetY = (sbyte)a[2]; actor.BoxOffsetZ = (sbyte)a[3];
    });

    /// <summary>C0121 actor_sprite(task, actor, layer, sprites): see <see cref="FieldOverlay.AttachSprite"/>.</summary>
    [EventNative("actor.sprite", 0x0de51c0917d92ce6)]
    private void ActorSprite(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 4, (world, a) => world.Overlay.AttachSprite(slot, a[0], a[1], a[2], a[3]));
    }

    /// <summary>C0169 box_size_save(task): see <see cref="FieldOverlay.SaveBoxSizes"/>.</summary>
    [EventNative("actor.save_box_sizes", 0x50cbce55d6eb1fea)]
    private void ActorSaveBoxSizes(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.SaveBoxSizes(world, a[0]));

    /// <summary>C0203 leader_place_at_actor(actor, dx, dy, dz): see <see cref="FieldWorld.PlaceLeaderAt"/>.</summary>
    [EventNative("leader.place_at_actor", 0xb43b7c1f0c098ba9)]
    private void LeaderPlaceAtActor(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.PlaceLeaderAt(a[0], a[1], a[2], a[3]));

    /// <summary>C0024 leader_touched_word(): see <see cref="FieldWorld.LeaderTouchedWord"/>; the value goes to the result register.</summary>
    [EventNative("leader.touched_word", 0x9b69d3e6875016c8)]
    private void LeaderTouchedWord(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.LeaderTouchedWord());

    /// <summary>C0259 leader_byte_15_to_var0(): var[0] = <see cref="FieldWorld.LeaderByte15"/> (signed).</summary>
    [EventNative("leader.byte15_to_var0", 0x8202c180f4cacf3e)]
    private void LeaderByte15ToVar0(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Variables[0] = world.LeaderByte15);

    /// <summary>C0405 actor_clear_49(actor): <see cref="FieldActor.Byte49"/> = 0; the actor id is taken as 16 bits.</summary>
    [EventNative("actor.clear_49", 0x30063cbf797d4873)]
    private void ActorClearByte49(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Actor((short)a[0]).Byte49 = 0);

    /// <summary>C0016 actor_effect_task(task, actor): see <see cref="FieldOverlay.StartRing"/>. 213 sites in 38 slots.</summary>
    [EventNative("actor.ring_task", 0xc7e16b49eb58e2ba)]
    private void ActorRingTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartRing(world, a[0], a[1]));

    private void ClutTask(EventNativeCall call, bool pool)
    {
        Emit(new Instruction(world =>
        {
            var a = call.Evaluate(world, 3);
            bool started = (pool ? world.Overlay.StartClutPoolTask(world, a[0], a[1], a[2]) : world.Overlay.StartClutTask(world, a[0], a[1], a[2])) >= 0;
            var edit = ClutEdit.Row((short)a[2], ClutOperation.SetSemiTransparentOpaque);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
            {
                if (started) stage.EditClut(edit);
            });
        }));
    }

    /// <summary>
    /// C0021 self_actor_flags(): bit 0x20 of the running actor's <see cref="FieldActor.Flags"/> (0x20 or 0). The routine
    /// indexes the actor table with the script context's running actor index, which is -1 while no actor's script
    /// runs (the flag is 0 then). 57 sites.
    /// </summary>
    [EventNative("actor.running_flag_20", 0xdbf538c97933a5a1)]
    private void RunningActorFlag20(EventNativeCall call) =>
        NativeValue(call, 0, (world, _) => (int)((world.Actor(EventActor.Current)?.Flags ?? 0) & 0x20));

    /// <summary>
    /// C0050(actor) (slot 39, 50 sites over actors 73..82): the looked-up actor's <see cref="FieldActor.Entry2A"/> becomes
    /// 0, its <see cref="FieldActor.MotionCounter12"/> goes up by one, and the flag its object names
    /// (<see cref="FieldActor.ObjectFlag"/>) is set unless that is -1. Returns nothing meaningful.
    /// </summary>
    [EventNative("actor.mark_counted", 0x298f3e08919a102d)]
    private void ActorMarkCounted(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.Entry2A = 0;
        actor.MotionCounter12++;
        if (actor.ObjectFlag != -1) world.Flags[actor.ObjectFlag] = 1;
    });

    /// <summary>
    /// C0077 actor_model_colour(actor, red, green, blue) with -1 for the field (28 sites): the field's colour bytes
    /// (<see cref="FieldWorld.FieldRed"/>…, G+0x818 block +0x29..+0x2B) for actor -1, otherwise the looked-up actor's
    /// model colour bytes (motion player +0x1D..+0x1F). The same state as <c>actor.model_colour</c>, whose routine names
    /// the field with 0 instead. Script context: slot 3 passes (-1, 32, 32, 32) and (-1, 0, 0, 0).
    /// </summary>
    [EventNative("actor.model_colour_field_minus_one", 0xaf88f30fae4bbbf9)]
    private void ActorModelColourFieldMinusOne(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        if (a[0] == -1) { world.FieldRed = (byte)a[1]; world.FieldGreen = (byte)a[2]; world.FieldBlue = (byte)a[3]; return; }
        var actor = world.Actor(a[0]);
        actor.ModelRed = (byte)a[1]; actor.ModelGreen = (byte)a[2]; actor.ModelBlue = (byte)a[3];
    });

    /// <summary>
    /// C0208(actor) (slot 59, 8 sites, actor 222): the looked-up actor's bytes +0x20 and +0x21 become the field state's
    /// byte +0x00 (<see cref="FieldWorld.FieldState00"/>).
    /// </summary>
    [EventNative("actor.copy_field_byte", 0x35944ce052d5c5f1)]
    private void ActorCopyFieldByte(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.Entry20 = actor.Entry21 = world.FieldState00;
    });

    /// <summary>
    /// C0219(reference, actor, dx, dy, dz) (slot 4, 7 sites, for example (47, 49, 18, -16, 16)): the second actor's
    /// position becomes the first's plus the offsets taken as 16 bits and shifted left by 8. Both are found with the
    /// actor lookup (ids as 16 bits; no leader special case, unlike <c>actor.place_at</c>).
    /// </summary>
    [EventNative("actor.place_from", 0xa714ac8480f06432)]
    private void ActorPlaceFrom(EventNativeCall call) => NativeEffect(call, 5, (world, a) =>
    {
        var from = world.Actor((short)a[0]).Position;
        world.Actor((short)a[1]).Position.Set(from.X + ((short)a[2] << 8), from.Y + ((short)a[3] << 8), from.Z + ((short)a[4] << 8));
    });

    /// <summary>C0226(actor, x, y, z) (slot 57, 6 sites): the looked-up actor's <see cref="FieldActor.BoxOffsetX"/>, Y and Z (bytes).</summary>
    [EventNative("actor.set_offset", 0x14b010562bae3a51)]
    private void ActorSetOffset(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        actor.BoxOffsetX = (sbyte)a[1]; actor.BoxOffsetY = (sbyte)a[2]; actor.BoxOffsetZ = (sbyte)a[3];
    });

    /// <summary>C0333(actor, mask) (slot 30, 4 sites): clears <paramref name="call"/>'s mask bits from the looked-up actor's <see cref="FieldActor.Flags"/>.</summary>
    [EventNative("actor.clear_flags", 0x1f70ca2acefc58ab)]
    private void ActorClearFlagWord(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Actor((short)a[0]).Flags &= ~(uint)a[1]);

    /// <summary>
    /// C0300(actor, point) (slot 38, 4 sites): var[0] = 1 when the looked-up actor stands within 32 map units along x and
    /// 48 along z of the point (two halfwords x, z at the script address), comparing whole map units (rounded towards
    /// zero); otherwise var[0] = 0.
    /// </summary>
    [EventNative("actor.near_point", 0xd3ae10f3bae86632)]
    private void ActorNearPoint(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) =>
        {
            int offset = EventSlot.OffsetOf((ushort)a[1]);
            if (offset < EventSlot.ScriptStart || offset + 4 > slot.ValidLength)
                throw new System.InvalidOperationException($"C0300: point {a[1]:X4} lies outside slot {slot.Index}'s valid image");
            short x = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(slot.Image.Span[offset..]);
            short z = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(slot.Image.Span[(offset + 2)..]);
            var position = world.Actor(a[0]).Position;
            world.Variables[0] = System.Math.Abs(position.X / 256 - x) < 32 && System.Math.Abs(position.Z / 256 - z) < 48 ? 1 : 0;
        });
    }

    /// <summary>
    /// C0320(actor, target) (slot 31, 4 sites, actors 110..115 towards 117): turns the actor towards the target: with
    /// d the target's position minus the actor's in whole map units (each rounded towards zero, then 16 bits), its
    /// <see cref="FieldActor.RotationY"/> becomes atan2(-dz, dx) - 1024 (<see cref="FieldWorld.Atan2"/>).
    /// </summary>
    [EventNative("actor.face_actor", 0xe8234e150e8cd71d)]
    private void ActorFaceActor(EventNativeCall call) => NativeEffect(call, 2, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        var target = world.Actor((short)a[1]).Position;
        short dx = (short)(target.X / 256 - actor.Position.X / 256), dz = (short)(target.Z / 256 - actor.Position.Z / 256);
        actor.RotationY = (short)(FieldWorld.Atan2(-dz, dx) - 1024);
    });

    /// <summary>
    /// C0364(actor, x, y, z) (slot 45, 3 sites, for example (75, 3072, 3072, 3072)): the looked-up actor's
    /// <see cref="FieldActor.ScaleX"/>, Y and Z, stored as three separate halfwords (unlike <c>actor.scale</c>).
    /// </summary>
    [EventNative("actor.scale_axes", 0xbe0aa3f490edcd1a)]
    private void ActorScaleAxes(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        actor.ScaleX = (short)a[1]; actor.ScaleY = (short)a[2]; actor.ScaleZ = (short)a[3];
    });

    /// <summary>
    /// actor_hop(task, actor, height, count, frames) (slots 6 and 24, 25 sites, for example (4, 42, 12, 3, 8)): see
    /// <see cref="FieldOverlay.StartHop"/>. Argument order checked against the
    /// launcher's code: a2 is negated and shifted into the amplitude, a3 is the count, the fifth argument divides 2048.
    /// </summary>
    [EventNative("actor.hop", 0x7c03ad199a587c84)]
    private void ActorHop(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartHop(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>C0136 actor_set_flags(actor, word, word50): ORs into <see cref="FieldActor.Flags"/> and <see cref="FieldActor.Flags50"/>; the actor id is taken as 16 bits. 14 sites.</summary>
    [EventNative("actor_set_flags", 0x3bd1f10f9af4b2cf)]
    private void ActorSetFlags(EventNativeCall call) => NativeEffect(call, 3, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        actor.Flags |= (uint)a[1];
        actor.Flags50 = (ushort)(actor.Flags50 | a[2]);
    });

    /// <summary>C0144 actor_clear_flags(actor, word, word50): clears those bits; the counterpart of actor_set_flags. 13 sites.</summary>
    [EventNative("actor_clear_flags", 0x91715113cdb4ac93)]
    private void ActorClearFlags(EventNativeCall call) => NativeEffect(call, 3, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        actor.Flags &= ~(uint)a[1];
        actor.Flags50 = (ushort)(actor.Flags50 & ~a[2]);
    });

    /// <summary>
    /// C0213 actor_mark_arc(actor): sets the arc mark (flag 0x200 of <see cref="FieldActor.Flags50"/>) on an actor that
    /// has the guard bit 0x4000, as actor_arc_move does (see <see cref="FieldOverlay.ArcMove"/>). 7 sites.
    /// </summary>
    [EventNative("actor_mark_arc", 0xa8a1c55612503b85)]
    private void ActorMarkArc(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        if ((actor.Flags50 & 0x4000) != 0) actor.Flags50 |= 0x200;
    });

    /// <summary>C0269 actor_clear_box_size(actor): the actor's box size (<see cref="FieldActor.BoxSizeX"/>…) to 0. 5 sites; its copy C0623 (slot 5, 1 site, actor 70) does the same.</summary>
    [EventNative("actor_clear_box_size", 0xe44fc85712b27b59, 0x52ab3774f2423031)]
    private void ActorClearBoxSize(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.BoxSizeX = actor.BoxSizeY = actor.BoxSizeZ = 0; actor.BoxFromShape = false;
    });

    /// <summary>
    /// C0118 actor_restore_colour(actor), slot 57 (17 sites, ids 64..80): the model colour the fade lowers
    /// (<see cref="FieldActor.ShadeRed"/>…) back to 128 each with its flags cleared, and entry bytes +0x59 and +0x4A
    /// cleared.
    /// </summary>
    [EventNative("actor_restore_colour", 0x66e8afb94cb8eeaa)]
    private void ActorRestoreColour(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.Byte59 = 0; actor.Word4A = 0;
        actor.ShadeRed = actor.ShadeGreen = actor.ShadeBlue = 128; actor.ShadeCode = 0;
    });

    /// <summary>C0138 actor_set_48(actor), slot 65 (14 sites): entry byte +0x48 = 84.</summary>
    [EventNative("actor_set_48", 0x388a7a1dd185a9c9)]
    private void ActorSet48(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Actor(a[0]).Byte48 = 84);

    /// <summary>C0252 actor_clear_49(actor), slot 65 (6 sites): entry bytes +0x49 and +0x59 and halfword +0x4A to 0.</summary>
    [EventNative("actor_clear_49", 0xdb45fc6970392ad8)]
    private void ActorClear49(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.Byte49 = 0; actor.Word4A = 0; actor.Byte59 = 0;
    });

    /// <summary>C0210 order_record(piece): see <see cref="FieldWorld.RecordOrder"/>.</summary>
    [EventNative("order_record", 0x2ed4870e3a8af1bc)]
    private void OrderRecord(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.RecordOrder(a[0]));

    /// <summary>actor_lift(task, actor, height, frames, absolute), 6 sites in slots 35 and 38: see <see cref="FieldOverlay.StartLift"/>.</summary>
    [EventNative("actor.lift", 0x422bff12b7eeee91)]
    private void ActorLiftR1(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartLift(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>swirl_toggle(task, x, y, z), 6 sites in slots 15 and 33: see <see cref="FieldOverlay.ToggleSwirl"/>.</summary>
    [EventNative("swirl.toggle", 0x33b4a07b639303da)]
    private void SwirlToggleR1(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.ToggleSwirl(world, a[0], a[1], a[2], a[3]));

    /// <summary>actor_swirl(task, actor, dx, dy, dz, e, f), 3 sites in slot 66: see <see cref="FieldOverlay.ToggleActorSwirl"/>.</summary>
    [EventNative("swirl.actor_toggle", 0x088d4b779de31f8a)]
    private void ActorSwirlR1(EventNativeCall call) =>
        NativeEffect(call, 7, (world, a) => world.Overlay.ToggleActorSwirl(world, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));

    /// <summary>Slots 38 and 118: actor_place_from_or_leader(from, to, dx, dy, dz) (unlike C0219, -1 names the leader on either side; the value is returned): see <see cref="FieldWorld.PlaceActorFrom"/>; its value goes to the result register.</summary>
    [EventNative("actor.place_from_or_leader", 0x8763f877cacf7100)]
    private void ActorPlaceFromOrLeader(EventNativeCall call) => NativeValue(call, 5, (world, a) => world.PlaceActorFrom(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>leader_quarter(actor): see <see cref="FieldWorld.LeaderQuarter"/>; the value goes to the result register.</summary>
    [EventNative("leader.quarter", 0x8fab4bc391570bdd)]
    private void LeaderQuarter(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.LeaderQuarter(a[0]));
}
