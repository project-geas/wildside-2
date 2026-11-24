// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Native routines of the fourth partition (fingerprints ≡ 3 mod 5): task launchers whose state and handlers live in
/// <c>FieldOverlay.TailP3.cs</c>, and plain actor and overlay setters. Each behaviour was established by reading the
/// routine's code (the user's allowed last resort) and is written independently; survey clusters are named for
/// cross-reference.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>C0534 cam_chase_actor(task, actor, frames, mode, dx, dy, dz): see <see cref="FieldOverlay.ChaseCamera"/>.</summary>
    [EventNative("camera.chase_actor", 0x6339131d9edf10ca)]
    private void CameraChaseActor(EventNativeCall call) =>
        NativeEffect(call, 7, (world, a) => world.Overlay.ChaseCamera(world, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));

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

    /// <summary>C0080 task_level(task, direction): see <see cref="FieldOverlay.StartLevelTask"/>.</summary>
    [EventNative("task.level", 0x58b8978c8f194d55)]
    private void TaskLevel(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartLevelTask(a[0], a[1]));

    /// <summary>C0060 effect_level(value): <see cref="FieldOverlay.EffectLevel"/> = value (32 bits).</summary>
    [EventNative("overlay.effect_level", 0xa8d663ac6e3c2193)]
    private void EffectLevel(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.EffectLevel = a[0]);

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

    /// <summary>C0100 cam_shift(task, dx, dy, dz, frames): see <see cref="FieldOverlay.ShiftCamera"/>.</summary>
    [EventNative("camera.shift", 0x7121b75c4f03c50d)]
    private void CameraShift(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.ShiftCamera(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>C0089 actor_hop(task, actor, height, count, frames): see partition 2's <see cref="FieldOverlay.StartHop"/>, which the launcher's code matches (read as the user's allowed last resort).</summary>
    [EventNative("actor.hop", 0x7c03ad199a587c84)]
    private void ActorHop(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.StartHop(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>C0103 task_circle_tables(task): see <see cref="FieldOverlay.StartCircleTables"/>.</summary>
    [EventNative("task.circle_tables", 0xe1861cf852aee2c4)]
    private void TaskCircleTables(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartCircleTables(a[0]));

    /// <summary>C0083 effect_ring(task, data): see <see cref="FieldOverlay.StartRing"/>.</summary>
    [EventNative("effect.ring", 0xaa05dd50e3568ce0)]
    private void EffectRing(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) => world.Overlay.StartRing(slot, a[0], a[1]));
    }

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
    /// C0116 character_mark(n, b): sets bit 28 + b of <see cref="FieldWorld.CharacterMarks"/>[n] (17 reached sites in
    /// 13 slots, n 0..5, b 1..3).
    /// </summary>
    [EventNative("character.mark", 0xb8565048c68472ca)]
    private void CharacterMark(EventNativeCall call) =>
        NativeEffect(call, 2, (world, a) => world.CharacterMarks[a[0]] |= 1u << ((a[1] + 28) & 31));

    /// <summary>
    /// C0113 leader_hit_10() (slot 27, 18 reached sites): when partition 2's <see cref="FieldWorld.HitRequest"/> is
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

    /// <summary>C0120, slot 4's story routine (17 reached sites, no arguments): see <see cref="FieldWorld.ClearStoryWord1E"/>.</summary>
    [EventNative("story.slot4_clear_1e", 0x09ef22dee56f8e0c)]
    private void StorySlot4Clear1E(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.ClearStoryWord1E());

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

    /// <summary>C0123: clears <see cref="FieldOverlay.EntryBytes12"/> (slot 28, 16 reached sites).</summary>
    [EventNative("overlay.clear_entries_12", 0x71af8681140bb6e5)]
    private void ClearEntries12(EventNativeCall call) => NativeEffect(call, 0, (world, _) => System.Array.Clear(world.Overlay.EntryBytes12));

    /// <summary>C0231: clears <see cref="FieldOverlay.EntryBytes22"/> (slot 43, 6 reached sites).</summary>
    [EventNative("overlay.clear_entries_22", 0x2e70c3cfbbdb12a4)]
    private void ClearEntries22(EventNativeCall call) => NativeEffect(call, 0, (world, _) => System.Array.Clear(world.Overlay.EntryBytes22));

    /// <summary>C0128 actor_set_tint_24(actor, r, g, b): <see cref="FieldActor.Tint24Red"/>, green and blue (slot 58, 16 reached sites).</summary>
    [EventNative("actor.set_tint_24", 0x33786661eaa192fc)]
    private void ActorSetTint24(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.Tint24Red = (byte)a[1]; actor.Tint24Green = (byte)a[2]; actor.Tint24Blue = (byte)a[3];
    });

    /// <summary>C0162 character_word(n, k): <see cref="FieldWorld.CharacterWords"/>[n, k], sign-extended, to the result register (slot 27, 10 reached sites).</summary>
    [EventNative("character.word", 0x156746ff1e9738e8)]
    private void CharacterWord(EventNativeCall call) => NativeValue(call, 2, (world, a) => world.CharacterWords[a[0], a[1]]);

    /// <summary>C0121 actor_sprite(task, actor, layer, sprites): see <see cref="FieldOverlay.AttachSprite"/>.</summary>
    [EventNative("actor.sprite", 0x0de51c0917d92ce6)]
    private void ActorSprite(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 4, (world, a) => world.Overlay.AttachSprite(slot, a[0], a[1], a[2], a[3]));
    }

    /// <summary>C0169 tint_save(task): see <see cref="FieldOverlay.SaveTints"/>.</summary>
    [EventNative("actor.save_tints", 0x50cbce55d6eb1fea)]
    private void ActorSaveTints(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.SaveTints(world, a[0]));

    /// <summary>C0203 leader_place_at_actor(actor, dx, dy, dz): see <see cref="FieldWorld.PlaceLeaderAt"/>.</summary>
    [EventNative("leader.place_at_actor", 0xb43b7c1f0c098ba9)]
    private void LeaderPlaceAtActor(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.PlaceLeaderAt(a[0], a[1], a[2], a[3]));

    /// <summary>C0079 actor_burst(task, actor): see <see cref="FieldOverlay.StartBurst"/>.</summary>
    [EventNative("slot35.burst", 0x5dd1c7ade2af4c25)]
    private void ActorBurst(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartBurst(world, a[0], a[1]));

    /// <summary>
    /// name_card(task, picture), slot 6 (2 reached sites, task 7 picture 6): partition 2's
    /// <see cref="FieldOverlay.StartNameCard"/>. The launcher's code (read as the user's allowed last resort) tests flag
    /// 1017, looks for the running task, takes a free record, and stores phase 0, hold 0, columns 0 and 1, top 88, x 32
    /// and the picture, as that method does.
    /// </summary>
    [EventNative("name_card", 0x6fcc76795a40639c)]
    private void NameCardLauncher(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartNameCard(world, a[0], a[1]));

    /// <summary>C0024 leader_touched_word(): see <see cref="FieldWorld.LeaderTouchedWord"/>; the value goes to the result register.</summary>
    [EventNative("leader.touched_word", 0x9b69d3e6875016c8)]
    private void LeaderTouchedWord(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.LeaderTouchedWord());

    /// <summary>C0259 leader_byte_15_to_var0(): var[0] = partition 2's <see cref="FieldWorld.LeaderByte15"/> (signed).</summary>
    [EventNative("leader.byte15_to_var0", 0x8202c180f4cacf3e)]
    private void LeaderByte15ToVar0(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Variables[0] = world.LeaderByte15);

    /// <summary>C0263 game_word_0_clear(): <see cref="FieldWorld.GameWord00"/> = 0.</summary>
    [EventNative("game.word0_clear", 0x9c73775733c5b5e8)]
    private void GameWord0Clear(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.GameWord00 = 0);

    /// <summary>
    /// C0326 party_set_first(member): the byte G+0x20 + 6 × scenario, the first place of the current scenario's party
    /// (<see cref="FieldWorld.PartyMembers"/>), becomes the member (8 bits). The routine writes nothing else (no reload request). Slot 32 passes 0, 9 and 10.
    /// </summary>
    [EventNative("party.set_first", 0xcdad08e9adfa0786)]
    private void PartySetFirst(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.PartyMembers[world.Scenario * FieldWorld.PartySize] = (sbyte)a[0]);

    /// <summary>C0373 task_toggle_clear(task): toggles the task; starting clears record word +0x04 (<see cref="FieldOverlay.RecordWords"/>).</summary>
    [EventNative("task.toggle_clear", 0xe811990b821f82bd)]
    private void TaskToggleClear(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        int record = world.Overlay.ToggleTask(a[0]);
        if (record >= 0) world.Overlay.RecordWords[record, 2] = 0;
    });

    /// <summary>C0405 actor_clear_49(actor): partition 1's <see cref="FieldActor.Byte49"/> = 0; the actor id is taken as 16 bits.</summary>
    [EventNative("actor.clear_49", 0x30063cbf797d4873)]
    private void ActorClearByte49(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Actor((short)a[0]).Byte49 = 0);
}
