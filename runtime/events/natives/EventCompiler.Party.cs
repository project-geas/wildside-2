// SPDX-License-Identifier: AGPL-3.0-only
using System.Collections.Generic;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Party natives: membership, the rest that heals the party, the entered names and the per-scenario progress words.
/// Their state is in <c>FieldWorld.Party.cs</c>.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>
    /// <c>party_has(character)</c>: 1 when the character is in one of the six party places, otherwise 0.
    /// Established from the routine's code (the user's allowed last resort): it compares the six signed party bytes
    /// with the argument and returns 1 at the first match. Script context agrees: slot 2 +0x3530 and +0x3554 ask for
    /// characters 0 and 1 and add cell 97 or 98 of bank 0x22 into var[0] only when the answer is non-zero.
    /// </summary>
    [EventNative("party.has", 0x4d9e3b93015ffae4)]
    private void PartyHas(EventNativeCall call)
    {
        NativeArguments(call, 1);
        var character = call.Arguments[0];
        Effect(world => world.Result = world.InParty(character(world)) ? 1 : 0);
    }

    /// <summary>
    /// Where each slot that calls the rest routine keeps the routine's rest table (100 bytes: five rows of twenty).
    /// Every slot links its own copy of the table, at its own place; these offsets were read from each routine's
    /// address constants (the user's allowed last resort) and each was checked to hold the same 100 bytes. The table
    /// itself is read from the installed slot, never committed.
    /// </summary>
    private static readonly Dictionary<int, int> RestTables = new()
    {
        [1] = 0xC978, [3] = 0x121FC, [4] = 0x14158, [6] = 0x150DC, [7] = 0x1450C, [8] = 0x13DA0, [9] = 0x14128,
        [10] = 0x148B4, [11] = 0x14788, [12] = 0x10218, [13] = 0xB898, [15] = 0xF0EC, [16] = 0x12710, [17] = 0x14A20,
        [18] = 0xB844, [20] = 0xC2D0, [23] = 0xC0C8, [25] = 0xC0BC, [27] = 0x116E4, [62] = 0xA528, [74] = 0xAB64,
        [113] = 0x95F4,
    };

    /// <summary>
    /// <c>party_rest()</c>: every one of the six character records rests (<see cref="FieldCharacter.Rest"/>), in record
    /// order, one draw of the random generator each. Established from the routine's code (the user's allowed last
    /// resort); script context: after "It's important to carry out your mission" the Health Official in the Withered
    /// Ruins (slot 23 +0x2AD9, +0x390F) calls it and the screen flashes, and slot 1 +0x3C32 calls it after the inn has
    /// taken its fee ("You don't seem to have enough money" is the other branch).
    /// </summary>
    [EventNative("party.rest", 0x64371667591e67ca)]
    private void PartyRest(EventNativeCall call)
    {
        NativeArguments(call, 0);
        if (!RestTables.TryGetValue(Slot.Index, out int at))
            throw Fail(EventFault.BadOperand, $"slot {Slot.Index} calls the rest routine but its rest table is not known");
        var table = Slot.Image.Slice(at, FieldCharacter.RestRows * FieldCharacter.RestColumns);
        Effect(world =>
        {
            foreach (var character in world.Characters) character.Rest(table.Span, world.NextRandom(0x8000));
        });
    }

    /// <summary>
    /// <c>name_equals(name, text)</c>: 1 when entered name <c>name</c> is exactly the zero-terminated text at script
    /// address <c>text</c>, otherwise 0. Established from the routine's code (the user's allowed last resort): a byte
    /// compare against the 17-byte name records up to the text's terminator, then the terminators. Script context:
    /// slot 2 +0x61C1 runs the "Enter the dog's name" entry and then compares name 7 with the empty text at +0x18B0,
    /// branching to ask again.
    /// </summary>
    [EventNative("name.equals", 0xa3c713a15a0a3bc3)]
    private void NameEquals(EventNativeCall call)
    {
        NativeArguments(call, 2);
        var name = call.Arguments[0];
        var text = call.Arguments[1];
        var image = Slot.Image;
        Effect(world => world.Result = world.NameEquals(name(world), image.Span[EventSlot.OffsetOf((ushort)text(world))..]) ? 1 : 0);
    }

    /// <summary>
    /// <c>scenario_mark(first, second)</c>: stores the two half-words for the current scenario
    /// (<see cref="FieldWorld.MarkScenario"/>). Established from the routine's code (the user's allowed last resort).
    /// Every retail call sits next to set_music_pair: slot 72 +0x280E and +0x29B5 follow music pair (250, 251) with
    /// (0x8046, 253), slot 1 +0x6BC9 and +0x6D5C follow (0x21, 0x24) with (1, 0x8020) and (1, 32), and slot 24 +0x45AB
    /// stores (24, 0x8046) just before music pair (59, 366).
    /// </summary>
    [EventNative("scenario.mark", 0x295456f26e4e691b)]
    private void ScenarioMark(EventNativeCall call)
    {
        NativeArguments(call, 2);
        var first = call.Arguments[0];
        var second = call.Arguments[1];
        Effect(world => world.MarkScenario(first(world), second(world)));
    }
}
