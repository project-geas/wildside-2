// SPDX-License-Identifier: AGPL-3.0-only
using System.Collections.Generic;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Party natives: the rest that heals the party, the entered names and the per-scenario progress words.
/// Their state is in <c>FieldWorld.Party.cs</c>.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>
    /// <c>party_rest()</c>: the party rests (<see cref="FieldWorld.RestParty"/>). Established from the routine's code (the user's allowed last
    /// resort); script context: after "It's important to carry out your mission" the Health Official in the Withered
    /// Ruins (slot 23 +0x2AD9, +0x390F) calls it and the screen flashes, and slot 1 +0x3C32 calls it after the inn has
    /// taken its fee ("You don't seem to have enough money" is the other branch).
    /// </summary>
    [EventNative("party.rest", 0x64371667591e67ca)]
    private void PartyRest(EventNativeCall call)
    {
        if (FieldWorld.RestTable(Slot.Index) is null)
            throw Fail(EventFault.BadOperand, $"slot {Slot.Index} calls the rest routine but its rest table is not known");
        var slot = Slot;
        NativeEffect(call, 0, (world, _) => world.RestParty(slot));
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
        var image = Slot.Image;
        NativeValue(call, 2, (world, a) => world.NameEquals(a[0], image.Span[EventSlot.OffsetOf((ushort)a[1])..]) ? 1 : 0);
    }

    /// <summary>
    /// <c>scenario_mark(first, second)</c>: stores the two half-words for the current scenario
    /// (<see cref="FieldWorld.MarkScenario"/>). Established from the routine's code (the user's allowed last resort).
    /// Every retail call sits next to set_music_pair: slot 72 +0x280E and +0x29B5 follow music pair (250, 251) with
    /// (0x8046, 253), slot 1 +0x6BC9 and +0x6D5C follow (0x21, 0x24) with (1, 0x8020) and (1, 32), and slot 24 +0x45AB
    /// stores (24, 0x8046) just before music pair (59, 366).
    /// </summary>
    [EventNative("scenario.mark", 0x295456f26e4e691b)]
    private void ScenarioMark(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.MarkScenario(a[0], a[1]));
}
