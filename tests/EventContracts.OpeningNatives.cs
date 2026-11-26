// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Synthetic checks of the opening chapters' native behaviours (party, player dash, actor pose), with test values
/// written here, no disc bytes; and the per-slot native coverage of the opening slots in the gate.
/// </summary>
public partial class EventContracts
{
    /// <summary>The opening slots in roadmap order: Ashley 70, 23, 72; Brad 24; Lilka 1, 25; T'Bok 2.</summary>
    private static readonly int[] OpeningSlots = [70, 23, 72, 24, 1, 25, 2];

    private void OpeningNatives()
    {
        var world = new FieldWorld();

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

        // Motion offsets walk the keys' lengths (the scene's motion clock applies them).
        int[] lengths = [10, 5, 20];
        Expect(SpriteMotionClock.OffsetIn(lengths, 0, 7) == (0, 7), "no offset: key 0, frames left untouched");
        Expect(SpriteMotionClock.OffsetIn(lengths, 4, 7) == (0, 6), "an offset inside the first key");
        Expect(SpriteMotionClock.OffsetIn(lengths, 10, 7) == (0, 0), "an offset at the end of a key stays in it");
        Expect(SpriteMotionClock.OffsetIn(lengths, 13, 7) == (1, 2), "an offset into the second key");
        Expect(SpriteMotionClock.OffsetIn(lengths, 30, 7) == (2, 5), "an offset into the third key");
        Expect(SpriteMotionClock.OffsetIn(lengths, 36, 7) == (0, 9), "an offset past the motion wraps round it (35 frames long)");
        Expect(SpriteMotionClock.OffsetIn([1], 18, 0) == (0, 0), "an idle of one key takes any offset");
        var offsetActor = new FieldActor { Id = 3 };
        offsetActor.MotionOffset = 18;
        Expect(offsetActor.MotionOffset == 18, "the routine leaves the offset for the scene's motion clock");

        // Sides compare whole map units, rounded towards zero; placement treats actor 0 as the player.
        var origin = new FieldPoint();
        world.Leader.Position.Set(256, 0, 256);
        Expect(world.SideOf(origin) == 3, "player at higher x and z");
        world.Leader.Position.Set(255, 0, -255);
        Expect(world.SideOf(origin) == 0, "less than a unit apart is the same unit");
        world.Leader.Position.Set(-10, 0, 0);
        var reference = new FieldPoint(); reference.Set(-300, 0, 600);
        Expect(world.SideOf(reference) == 2, "negative positions round towards zero");
        world.Actors.Add(new FieldActor { Id = 0 }); world.Actors.Add(offsetActor);
        Expect(world.PlacementOf(0) == world.Leader.Position && world.PlacementOf(3) == offsetActor.Position && world.PlacementOf(9) == world.Actors[0].Position,
            "placement names the player for 0, otherwise the looked-up actor");

        // The behaviours are registered under their names.
        Expect(EventCompiler.NativeName(0x64371667591e67ca) == "party.rest" && EventCompiler.NativeName(0xca32e7023c7efac1) == "actor.place_at"
            && EventCompiler.NativeName(0xf677fdba99af527a) == "actor.place_at", "the opening natives are bound by fingerprint");
    }

    /// <summary>The slots of the three prologues' first areas: Ashley 70, 23 and 72 (the Withered Ruins' depths, where Kalivos waits), Brad 24, Lilka 1 and 25.</summary>
    private static readonly int[] FirstAreaSlots = [70, 23, 72, 24, 1, 25];

    /// <summary>
    /// The first-area gate: in <see cref="FirstAreaSlots"/> every native call site is bound and every entry of the task
    /// handler table has a behaviour, so the prologues cannot reach an unbound routine.
    /// </summary>
    private static void FirstAreaGate(RetailInstallation installation, IReadOnlyCollection<EventNativeSite> unresolved)
    {
        var missing = new List<string>();
        foreach (int index in FirstAreaSlots)
        {
            foreach (var site in unresolved.Where(site => site.Slot == index).DistinctBy(site => site.Address))
                missing.Add($"slot {index} native at 0x{site.Address:X8}");
            var slot = EventSlot.Read(installation, index);
            var handlers = slot.TaskHandlers;
            for (int i = 0; i < handlers.Length; i++)
                if (handlers[i] != 0 && (slot.NativeFingerprint(handlers[i]) is not { } fingerprint || FieldOverlay.TaskHandlerName(fingerprint) == null))
                    missing.Add($"slot {index} task {i + 1} handler at 0x{handlers[i]:X8}");
        }
        if (missing.Count != 0) throw new InvalidOperationException("first-area routines without a behaviour: " + string.Join(", ", missing));
        GD.Print($"FIRST_AREA_GATE_OK: slots {string.Join(" ", FirstAreaSlots)} have every native and task handler bound");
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
