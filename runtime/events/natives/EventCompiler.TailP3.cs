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

    /// <summary>C0103 task_circle_tables(task): see <see cref="FieldOverlay.StartCircleTables"/>.</summary>
    [EventNative("task.circle_tables", 0xe1861cf852aee2c4)]
    private void TaskCircleTables(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartCircleTables(a[0]));

    /// <summary>C0083 effect_ring(task, data): see <see cref="FieldOverlay.StartEffectRing"/>.</summary>
    [EventNative("effect.ring", 0xaa05dd50e3568ce0)]
    private void EffectRing(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) => world.Overlay.StartEffectRing(slot, a[0], a[1]));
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
    /// C0116 character_mark(n, b): sets bit 28 + b of character n's <see cref="FieldCharacter.Mark"/> (17 reached sites in
    /// 13 slots, n 0..5, b 1..3).
    /// </summary>
    [EventNative("character.mark", 0xb8565048c68472ca)]
    private void CharacterMark(EventNativeCall call) =>
        NativeEffect(call, 2, (world, a) => world.Characters[a[0]].Mark |= 1u << ((a[1] + 28) & 31));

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

    /// <summary>C0128 actor_set_box_offset(actor, x, y, z): <see cref="FieldActor.BoxOffsetX"/>, y and z (slot 58, 16 reached sites).</summary>
    [EventNative("actor.set_box_offset", 0x33786661eaa192fc)]
    private void ActorSetBoxOffset(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.BoxOffsetX = (sbyte)a[1]; actor.BoxOffsetY = (sbyte)a[2]; actor.BoxOffsetZ = (sbyte)a[3];
    });

    /// <summary>C0162 character_word(n, k): character n's <see cref="FieldCharacter.Words"/>[k], sign-extended, to the result register (slot 27, 10 reached sites).</summary>
    [EventNative("character.word", 0x156746ff1e9738e8)]
    private void CharacterWord(EventNativeCall call) => NativeValue(call, 2, (world, a) => world.Characters[a[0]].Words[a[1]]);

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

    /// <summary>C0079 actor_burst(task, actor): see <see cref="FieldOverlay.StartBurst"/>.</summary>
    [EventNative("slot35.burst", 0x5dd1c7ade2af4c25)]
    private void ActorBurst(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartBurst(world, a[0], a[1]));

    /// <summary>
    /// name_card(task, picture): <see cref="FieldOverlay.StartNameCard"/>. The 31 fingerprints are copies of one
    /// launcher linked into different slots (6 and 30 others), the code the same apart from link addresses: each was
    /// checked by listing its constants and stores (flag 1017, the running-task test, a free record, then 0, 0, 0, 1, 88,
    /// 32 and the picture into the card's block), read as the user's allowed last resort. Every copy's block is the one
    /// the slot's name card handler (0x5d5b1e1019f17ccf) reads.
    /// </summary>
    [EventNative("name_card",
        0x6fcc76795a40639c, 0xf89f703e092cf5ec, 0xbd77378ada5a3af3, 0xb5ec178832639c18, 0xd336bb4298f71449, 0xc1693bfdaa823895,
        0xafc361dc8729ccfd, 0xcbd53ac768925a39, 0x631795fb49f1a2cf, 0x1ac1bc5e3f459300, 0xd1f7583ffc17c4ed, 0x32b9636ca72e5c3f,
        0xdb92a60dc8316560, 0xe6a8d130b9f13a47, 0x4e9940e555bf7c1f, 0x64343b141c39e9ec, 0xd53a6a5f5ba488ca, 0x3e71e633e55d3cf7,
        0xaace510f7aafd9d0, 0x533e3b4fd3037c8a, 0xeba57638bf5106f7, 0x981458c5ae99957e, 0x0d026a1c2feb7bfa, 0xd2c5770001b39f5e,
        0x31c56d709ad26147, 0x8286e1b0c8c699f8, 0xc6152616820b86a0, 0xa738029ce0664ca6, 0x6386b040e2ee395f, 0xe5f890d2a8c2b5e1,
        0x82a7ee2f5e2479dd,
        // 18 more copies (slots 1, 4, 9, 17, 19, 22, 23, 25, 26, 29, 33, 40, 45, 48, 62, 76, 83, 84), checked the same way by
        // partition R3; every one of those slots runs the name card handler as one of its tasks.
        0x247e6e9d01d5da07, 0x74bc378d153eada2, 0x72b495a0f4d5b9b7, 0x6324bae2344e64ec, 0x63b29460d3e090b7, 0x60e6fcf3b9a1e5e8,
        0x817b1eaa544ad965, 0x9837f00e5961d03a, 0x83c09b9ec825a22b, 0xdbb35633ca5c4b8b, 0x254c5cb5ff59e3c4, 0xaea7713154c21d8f,
        0x71c8f57c17679e70, 0xdac6ec92c3239524, 0x1f65676392d32ae1, 0x6d6cc2e611dcdd0e, 0xee91ba9cd2d4e534, 0x81f46ce10f9a8023,
        // 15 copies checked by partition R1 (the flag 1017 test, the start, the card block and the picture)
        0x454b913dd85b00c7, 0xeab89b24deea26f3, 0x54a59c64bc1a91a7, 0x64e617a75891e87e, 0xcbe48649212e4d7a, 0x2b6f5beb4b2dfdad, 0xf6a9cfd1af1bc06f, 0x78dfea5bda75fcce, 0x60c507116ef425da, 0xba12787ee3ef861f, 0xe10aa906a8b9de6f, 0xa33f37616679a9b5, 0xb448a35c5e73d665, 0xe702b4a295519d4a, 0x54fad8a012ee62ca,
        // 10 copies checked by partition R2 the same way
        0xe097b34d7157d1d9, 0x9704072d3200b248, 0xb193126fede5a927, 0x1a2605d577ffa18c, 0xccf423b26fa235c8, 0x6644a1b1d49134e6, 0x1a0537ae9f1463b8, 0x28bbc2a438e4eb99, 0x440d6e93fd2f2340, 0x50f96e435f1c9a1d)]
    private void NameCardLauncher(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartNameCard(world, a[0], a[1]));

    /// <summary>C0024 leader_touched_word(): see <see cref="FieldWorld.LeaderTouchedWord"/>; the value goes to the result register.</summary>
    [EventNative("leader.touched_word", 0x9b69d3e6875016c8)]
    private void LeaderTouchedWord(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.LeaderTouchedWord());

    /// <summary>C0259 leader_byte_15_to_var0(): var[0] = partition 2's <see cref="FieldWorld.LeaderByte15"/> (signed).</summary>
    [EventNative("leader.byte15_to_var0", 0x8202c180f4cacf3e)]
    private void LeaderByte15ToVar0(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Variables[0] = world.LeaderByte15);

    /// <summary>C0263 game_word_0_clear(): <see cref="FieldWorld.GameWord0"/> = 0.</summary>
    [EventNative("game.word0_clear", 0x9c73775733c5b5e8)]
    private void GameWord0Clear(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.GameWord0 = 0);

    /// <summary>
    /// C0326 party_set_first(member): the byte G+0x20 + 6 × scenario, the first place of the current scenario's party
    /// (<see cref="FieldWorld.PartyMembers"/>), becomes the member (8 bits). The routine writes nothing else (no reload request). Slot 32 passes 0, 9 and 10.
    /// </summary>
    [EventNative("party.set_first", 0xcdad08e9adfa0786)]
    private void PartySetFirst(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.PartyMembers[world.Scenario * FieldWorld.PartySize] = (sbyte)a[0]);

    /// <summary>C0405 actor_clear_49(actor): partition 1's <see cref="FieldActor.Byte49"/> = 0; the actor id is taken as 16 bits.</summary>
    [EventNative("actor.clear_49", 0x30063cbf797d4873)]
    private void ActorClearByte49(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Actor((short)a[0]).Byte49 = 0);
}
