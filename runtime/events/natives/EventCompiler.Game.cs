// SPDX-License-Identifier: AGPL-3.0-only

using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Native routines over the game-state block: the sound-data pair and the party. Each behaviour was established by
/// reading the routine's code (the user's allowed last resort) and is written independently.
/// </summary>
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;
using System.Buffers.Binary;
using System;
using Wol.Engine.Flow;
public sealed partial class EventCompiler
{
    /// <summary>C0005 set_music_a(id): <see cref="FieldWorld.EffectBank"/> (G+0x0A) = id as a signed half-word.</summary>
    [EventNative("set_music_a", 0x5881c8a80eca39d5)]
    private void SetSoundDataA(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.EffectBank = (short)a[0]);

    /// <summary>C0009 set_music_pair(a, b): <see cref="FieldWorld.EffectBank"/> (G+0x0A) = a, <see cref="FieldWorld.MusicBank"/> (G+0x08) = b, as signed half-words.</summary>
    [EventNative("set_music_pair", 0x92adecd03c584ace)]
    private void SetSoundDataPair(EventNativeCall call) => NativeEffect(call, 2, (world, a) =>
    {
        world.EffectBank = (short)a[0];
        world.MusicBank = (short)a[1];
    });

    /// <summary>C0040 party_has(member): see <see cref="FieldWorld.PartyHas"/>.</summary>
    [EventNative("party_has", 0x4d9e3b93015ffae4)]
    private void PartyHas(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.PartyHas(a[0]));
}

public sealed partial class EventCompiler
{
    /// <summary>game.word0(value), 5 sites in 2 slots: see <see cref="FieldWorld.GameWord0"/>.</summary>
    [EventNative("game.word0", 0x9b3c960c6b3edfb5)]
    private void GameWord0(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.GameWord0 = a[0]);

    /// <summary>field_word_5e(): the "oops" facing, field state +0x5E (<see cref="LeaderState.OopsFacing"/>), to the result register. Slots 23..25.</summary>
    [EventNative("field.word_5e", 0x4d8dbf8664d265ca)]
    private void FieldWord5E(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.LeaderState.OopsFacing);

    /// <summary>C0028 room_change_parameters(a, b): <see cref="FieldWorld.BattleEffectsImage"/> = a, <see cref="FieldWorld.BattleMusicImage"/> = b (16 bits each). 99 sites in 51 slots.</summary>
    [EventNative("room_change_parameters", 0xc05e53435a386090)]
    private void RoomChangeParameters(EventNativeCall call) => NativeEffect(call, 2, (world, a) =>
    {
        world.BattleEffectsImage = (short)a[0];
        world.BattleMusicImage = (short)a[1];
    });

    /// <summary>C0214 var_from_leader_15(i): var[i] (i taken as 16 bits) = <see cref="FieldWorld.LeaderByte15"/>, sign-extended. 7 sites in 5 slots.</summary>
    [EventNative("var_from_leader_15", 0x1739cc3c066ce7d5)]
    private void VariableFromLeader15(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Variables[(short)a[0]] = world.LeaderByte15);

    /// <summary>
    /// C0116 character_mark(n, b): character n learns force ability b (bit 28 + b of <see cref="FieldCharacter.Mark"/>;
    /// 17 reached sites in 13 slots, n 0..5, b 1..3).
    /// </summary>
    [EventNative("character.mark", 0xb8565048c68472ca)]
    private void CharacterMark(EventNativeCall call) =>
        NativeEffect(call, 2, (world, a) => world.Characters[a[0]].Mark |= 1u << ((a[1] + 28) & 31));

    /// <summary>C0120, slot 4's story routine (17 reached sites, no arguments): see <see cref="FieldWorld.ClearStoryWord1E"/>.</summary>
    [EventNative("story.slot4_clear_1e", 0x09ef22dee56f8e0c)]
    private void StorySlot4Clear1E(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.ClearStoryWord1E());

    /// <summary>C0162 character_word(n, k): character n's <see cref="FieldCharacter.Words"/>[k], sign-extended, to the result register (slot 27, 10 reached sites).</summary>
    [EventNative("character.word", 0x156746ff1e9738e8)]
    private void CharacterWord(EventNativeCall call) => NativeValue(call, 2, (world, a) => world.Characters[a[0]].Words[a[1]]);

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

    /// <summary>C0025 test_clear_pending() (16 sites): see <see cref="FieldWorld.TakePending"/>.</summary>
    [EventNative("field.take_pending", 0x7d4d97b5bc3d0939)]
    private void TakePending(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.TakePending());

    /// <summary>C0151() (slot 3, 12 sites): see <see cref="FieldWorld.StartFieldState64"/>.</summary>
    [EventNative("field.state_64", 0x80edd34bac818450)]
    private void FieldState64(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.StartFieldState64());

    /// <summary>
    /// C0324(a, b) (slot 35, 4 sites) and its copy C0717 (slot 39, 1 site): 1 when the zero-terminated byte strings at the two script addresses (expression
    /// 0x15) have the same length and bytes, otherwise 0. A string that runs past the slot's valid image is rejected.
    /// </summary>
    [EventNative("slot.strings_equal", 0x9b5be2b42869a651, 0x10f0ba290610f6b2)]
    private void StringsEqual(EventNativeCall call)
    {
        var slot = Slot;
        NativeValue(call, 2, (_, a) => Text(a[0]).SequenceEqual(Text(a[1])) ? 1 : 0);

        System.ReadOnlySpan<byte> Text(int address)
        {
            int start = EventSlot.OffsetOf((ushort)address);
            if (start < EventSlot.ScriptStart || start >= slot.ValidLength)
                throw new System.InvalidOperationException($"C0324: string {address:X4} lies outside slot {slot.Index}'s valid image");
            var bytes = slot.Image.Span[start..slot.ValidLength];
            int length = bytes.IndexOf((byte)0);
            if (length < 0) throw new System.InvalidOperationException($"C0324: string {address:X4} is not terminated in slot {slot.Index}");
            return bytes[..length];
        }
    }

    /// <summary>
    /// C0341(character, value) (slot 39, 4 sites): saves the character's <see cref="FieldCharacter.ByteA1"/> in
    /// <see cref="FieldOverlay.SavedCharacterByte"/> and stores the low byte of the value there.
    /// </summary>
    [EventNative("game.swap_record_byte", 0x317e55d9efa1dd56)]
    private void SwapRecordByte(EventNativeCall call) => NativeEffect(call, 2, (world, a) =>
    {
        var character = world.Characters[a[0]];
        world.Overlay.SavedCharacterByte = character.ByteA1;
        character.ByteA1 = (byte)a[1];
    });

    /// <summary>
    /// C0317() (slot 53, 4 sites): for each of the current scenario's six party places in order, a member that is not
    /// -1 is stored in var[0]; so var[0] ends as the last member, and is left alone when the party is empty.
    /// </summary>
    [EventNative("party.last_member_to_var0", 0x8746171988c998ed)]
    private void PartyLastMember(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        for (int i = 0; i < FieldWorld.PartySize; i++)
            if (world.PartyMembers[world.Scenario * FieldWorld.PartySize + i] is var member && member != -1) world.Variables[0] = member;
    });

    /// <summary>
    /// C0288() (slot 53, 4 sites): the first of the first scenario's party places 0..4 that holds a member (not
    /// negative). When none does, the routine returns the address it computed last, G + 0x25 (G at 0x8011A6F0).
    /// </summary>
    [EventNative("party.first_member", 0xc0c401e49971b375)]
    private void PartyFirstMember(EventNativeCall call) => NativeValue(call, 0, (world, _) =>
    {
        for (int i = 0; i < 5; i++)
            if (world.PartyMembers[i] >= 0) return world.PartyMembers[i];
        return FieldWorld.GameStateAddress + 0x25;
    });

    /// <summary>
    /// C0104 room_actors_3(), slot 3 (19 sites): when flag 110 is set: with flag 111, actor 85's
    /// <see cref="FieldActor.Word1E"/> is cleared; otherwise by the scenario's second progress half-word (<see cref="ScenarioMark.Second"/>, signed):
    /// 197 clears actor 86's, 200 actor 60's, and 186 places three actors at fixed points (field units × 256):
    /// (0x50800, -8192, 0x32800), (0x4C000, -8192, 0x30800) and (0x4F000, -8192, 0x30000). The three actor ids are a
    /// table of three halfwords in the slot's data, whose address the routine builds with its second and sixth
    /// instructions (lui, addiu); they are read from the installed slot when the call is compiled.
    /// </summary>
    [EventNative("room_actors_3", 0x342c5c08d803aa07)]
    private void RoomActors3(EventNativeCall call)
    {
        var image = Slot.Image.Span;
        uint lui = BinaryPrimitives.ReadUInt32LittleEndian(image[(int)(call.Address + 4 - EventSlot.Base)..]);
        uint addiu = BinaryPrimitives.ReadUInt32LittleEndian(image[(int)(call.Address + 0x14 - EventSlot.Base)..]);
        if (lui >> 26 != 15 || addiu >> 26 != 9) throw Fail(EventFault.BadOperand, $"room_actors_3 at {call.Address:X8} does not build its table address");
        int table = (int)(unchecked((lui << 16) + (uint)(short)addiu) - EventSlot.Base);
        if (table < EventSlot.ScriptStart || table + 6 > Slot.ValidLength) throw Fail(EventFault.BadOperand, "room_actors_3's table lies outside the slot's valid image");
        short first = BinaryPrimitives.ReadInt16LittleEndian(image[table..]), second = BinaryPrimitives.ReadInt16LittleEndian(image[(table + 2)..]),
            third = BinaryPrimitives.ReadInt16LittleEndian(image[(table + 4)..]);
        NativeEffect(call, 0, (world, _) =>
        {
            if (world.Flags[110] == 0) return;
            if (world.Flags[111] != 0) { world.Actor(85).Word1E = 0; return; }
            switch ((short)world.ScenarioProgress[world.Scenario].Second)
            {
                case 197: world.Actor(86).Word1E = 0; break;
                case 200: world.Actor(60).Word1E = 0; break;
                case 186:
                    world.Actor(first).Position.Set(0x50800, -8192, 0x32800);
                    world.Actor(second).Position.Set(0x4C000, -8192, 0x30800);
                    world.Actor(third).Position.Set(0x4F000, -8192, 0x30000);
                    break;
            }
        });
    }

    /// <summary>
    /// Slot 4's fountain story routine (18 sites, no arguments): see <see cref="FieldWorld.Slot4Fountain"/>. Its three
    /// actor ids are the three halfwords of slot 4's data at 0x80152C84, which the routine copies before it runs (as
    /// does <c>story.slot4_clear_1e</c>); they are read from the installed slot here.
    /// </summary>
    [EventNative("story.slot4_fountain", 0xa84be545ebcebdc9)]
    private void Slot4Fountain(EventNativeCall call)
    {
        const uint table = 0x80152C84;
        if (Slot.Index != 4 || !Slot.Contains(table + 5))
            throw Fail(EventFault.BadOperand, $"the slot 4 fountain routine is linked in slot {Slot.Index}, whose actor table is not established");
        var bytes = Slot.Image.Span[(int)(table - EventSlot.Base)..];
        short[] actors = [BinaryPrimitives.ReadInt16LittleEndian(bytes), BinaryPrimitives.ReadInt16LittleEndian(bytes[2..]), BinaryPrimitives.ReadInt16LittleEndian(bytes[4..])];
        NativeEffect(call, 0, (world, _) => world.Slot4Fountain(actors));
    }

    /// <summary>scenario.mark_with_leader_words(first, second, a, b, c, d): see <see cref="FieldWorld.MarkWithLeaderWords"/>. 3 sites.</summary>
    [EventNative("scenario.mark_with_leader_words", 0x310b6da4bf38a1f6)]
    private void MarkWithLeaderWords(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.MarkWithLeaderWords(a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>
    /// character.restore_byte_a1(character) (3 sites in slots 39, 49 and 61): the character's
    /// <see cref="FieldCharacter.ByteA1"/> takes back <see cref="FieldOverlay.SavedCharacterByte"/>, which
    /// <c>game.swap_record_byte</c> saved. The routine's value is an address and not meaningful.
    /// </summary>
    [EventNative("character.restore_byte_a1", 0x249c92794248ace9)]
    private void RestoreCharacterByte(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Characters[a[0]].ByteA1 = world.Overlay.SavedCharacterByte);

    /// <summary>set_party(a, b, c, d, e, f), 5 sites in slots 7, 39, 40 and 69: see <see cref="FieldWorld.SetScenarioParty"/>.</summary>
    [EventNative("party.set_scenario", 0x68bf5afb88869f65)]
    private void SetScenarioPartyR1(EventNativeCall call) => NativeEffect(call, 6, (world, a) => world.SetScenarioParty(a));

    /// <summary>
    /// party_first_to_var(i), 3 sites in slots 32, 49 and 53: var[i] = 0 when the first place of the current scenario's
    /// list (<see cref="FieldWorld.PartyMembers"/>) is 0 (Ashley), otherwise 1 (an empty place, -1, gives 1 too).
    /// </summary>
    [EventNative("party.first_to_var", 0x269415ea186815c4)]
    private void PartyFirstToVariableR1(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Variables[a[0]] = world.PartyMembers[world.Scenario * FieldWorld.PartySize] != 0 ? 1 : 0);

    /// <summary>C0482() (slot 33, 2 sites): see <see cref="FieldWorld.RequestFieldHit"/>.</summary>
    [EventNative("field.hit_request_level", 0x14bf4d5385e98b4e)]
    private void FieldHitRequest(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.RequestFieldHit());

    /// <summary>C0588() (slot 0, 1 site): <see cref="FieldWorld.GameByte96C"/> = 99.</summary>
    [EventNative("game.byte_96c_99", 0x81d1423f436f9c7b)]
    private void GameByte96C99(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.GameByte96C = 99);

    /// <summary>C0657() (slot 0, 1 site): <see cref="FieldWorld.GameByte96C"/> = 4.</summary>
    [EventNative("game.byte_96c_4", 0xe12b5b7bab5d6f11)]
    private void GameByte96C4(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.GameByte96C = 4);

    /// <summary>C0578() (slot 27, 1 site): the field colour (<see cref="FieldWorld.FieldRed"/>…, G+0x818 block +0x29..+0x2B) becomes black.</summary>
    [EventNative("field.colour_black", 0x670157c8f79ce213)]
    private void FieldColourBlack(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.FieldRed = world.FieldGreen = world.FieldBlue = 0);

    /// <summary>C0514() (slot 35, 2 sites): <see cref="FieldWorld.LatchFieldState54"/> with the value 8 built in; the routine's v0 is not kept.</summary>
    [EventNative("field.state_54_start", 0xe9e69e39e7c11353)]
    private void FieldState54Start(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.LatchFieldState54(8));
}
