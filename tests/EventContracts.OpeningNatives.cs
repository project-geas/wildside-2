// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Synthetic checks of the opening chapters' native behaviours (party, player dash, actor pose), with test values
/// written here, no disc bytes; and the per-slot native coverage of the opening slots in the gate.
/// </summary>
public partial class EventContracts
{
    /// <summary>The opening slots in roadmap order: Ashley 70, 23, 72; Brad 24; Lilka 1, 25; T'Bok 2.</summary>
    private static readonly int[] OpeningSlots = [70, 23, 72, 24, 1, 25, 2];

    /// <summary>A stage that answers keyframe lengths from a list and rejects every other member.</summary>
    public class KeyframeStage : DispatchProxy
    {
        public int[] Lengths = [];

        protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name == nameof(IFieldStage.ActorKeyframeFrames)
            ? Lengths[(int)args![1]!]
            : throw new InvalidOperationException($"the keyframe stage does not implement {method?.Name}");
    }

    private void OpeningNatives()
    {
        // Party places are signed bytes of bank 0x22; membership looks at places 0..5 only.
        var world = new FieldWorld();
        for (int place = 0; place < FieldWorld.PartyPlaces; place++) world.Cells22[place] = 255;
        world.Cells22[3] = 2; world.Cells22[6] = 4;
        Expect(world.PartyMember(0) == -1 && world.PartyMember(3) == 2, "a party place reads as a signed byte");
        Expect(world.InParty(2) && world.InParty(-1) && !world.InParty(4) && !world.InParty(0), "membership looks at the six places only");

        // Names compare exactly, terminator included.
        "Rex"u8.CopyTo(world.Names[7]);
        Expect(world.NameEquals(7, "Rex\0"u8) && world.NameEquals(7, "Rex"u8), "a name equals its own text");
        Expect(!world.NameEquals(7, "Re\0"u8) && !world.NameEquals(7, "Rexy\0"u8) && !world.NameEquals(7, "\0"u8), "a prefix, a longer text or an empty text differs");
        Expect(world.NameEquals(6, "\0"u8), "an empty name equals the empty text");
        try { world.NameEquals(16, "\0"u8); Expect(false, "a name outside the bank faults"); }
        catch (IndexOutOfRangeException) { Expect(true, "a name outside the bank faults"); }

        // A rest heals, clears status and rolls the rest level from its row; the keeper stops it falling.
        var table = new byte[FieldCharacter.RestRows * FieldCharacter.RestColumns];
        for (int i = 0; i < table.Length; i++) table[i] = (byte)(i % FieldCharacter.RestColumns % FieldCharacter.RestRows);
        var character = new FieldCharacter { Hp = 3, MaxHp = 120, Status = 9, RestLevel = 2 };
        character.Rest(table, 7 << 4);
        Expect(character.Hp == 120 && character.Status == 0 && character.RestLevel == 2, $"a rest heals and reads table[2*20 + 7] (got {character.RestLevel})");
        character.Rest(table, 21 << 4);
        Expect(character.RestLevel == 1, $"the column is (random >> 4) % 20 (got {character.RestLevel})");
        character.Keeper = FieldCharacter.RestKeeper; character.RestLevel = 4;
        character.Rest(table, 0);
        Expect(character.RestLevel == 4, "with the keeper a lower roll keeps the level");
        character.RestLevel = 1;
        character.Rest(table, 3 << 4);
        Expect(character.RestLevel == 3, "with the keeper a higher roll still raises the level");

        // Scenario marks store half-words for the current scenario only.
        world.Scenario = 2;
        world.MarkScenario(0x8046, 253);
        Expect(world.ScenarioProgress[2].First == 0x8046 && world.ScenarioProgress[2].Second == 253 && world.ScenarioProgress[0].First == 0,
            "a mark goes to the current scenario as half-words");
        world.Scenario = 4;
        try { world.MarkScenario(1, 2); Expect(false, "a scenario outside the four faults"); }
        catch (IndexOutOfRangeException) { Expect(true, "a scenario outside the four faults"); }

        // A scripted dash.
        world.Dash.Start(12);
        Expect(world.Dash is { Mode: 1, Direction: 12, Length: 4096, Speed: 8, Phase: 0 }, "a scripted dash starts with mode 1, length 4096 and speed 8");

        // Animation offsets walk the keyframe lengths.
        var stage = DispatchProxy.Create<IFieldStage, KeyframeStage>();
        ((KeyframeStage)(object)stage).Lengths = [10, 5, 20];
        Expect(EventCompiler.AnimationOffset(stage, 3, 0) == (0, null), "no offset: keyframe 0, frames left untouched");
        Expect(EventCompiler.AnimationOffset(stage, 3, 4) == (0, 6), "an offset inside the first keyframe");
        Expect(EventCompiler.AnimationOffset(stage, 3, 10) == (0, 0), "an offset at the end of a keyframe stays in it");
        Expect(EventCompiler.AnimationOffset(stage, 3, 13) == (1, 2), "an offset into the second keyframe");
        Expect(EventCompiler.AnimationOffset(stage, 3, 30) == (2, 5), "an offset into the third keyframe");

        // Sides compare whole map units, rounded towards zero.
        Expect(EventCompiler.Quadrant(new FieldPosition(0, 0, 0), new FieldPosition(256, 0, 256)) == 3, "player at higher x and z");
        Expect(EventCompiler.Quadrant(new FieldPosition(0, 0, 0), new FieldPosition(255, 0, -255)) == 0, "less than a unit apart is the same unit");
        Expect(EventCompiler.Quadrant(new FieldPosition(-300, 0, 600), new FieldPosition(-10, 0, 0)) == 2, "negative positions round towards zero");

        // The behaviours are registered under their names.
        Expect(EventCompiler.NativeName(0x4d9e3b93015ffae4) == "party.has" && EventCompiler.NativeName(0xca32e7023c7efac1) == "actor.place_at"
            && EventCompiler.NativeName(0x1629ae34f17883ae) == "actor.place_at", "the opening natives are bound by fingerprint");
    }

    /// <summary>Prints, per opening slot, the native call sites resolved and the routines still unresolved.</summary>
    private static void OpeningCoverage(IReadOnlyCollection<EventNativeSite> unresolved, IReadOnlyCollection<EventNativeSite> resolved)
    {
        GD.Print("EVENT_GATE: opening slots (resolved sites / sites, unresolved routines):");
        foreach (int slot in OpeningSlots)
        {
            int done = resolved.Count(site => site.Slot == slot);
            var open = unresolved.Where(site => site.Slot == slot).ToArray();
            GD.Print($"  slot {slot,3}: {done,3} / {done + open.Length,3} sites, {open.Select(site => site.Address).Distinct().Count(),2} routines unresolved");
        }
    }
}
