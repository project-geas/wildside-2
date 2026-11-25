// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Events;

/// <summary>Random encounters: the state of <see cref="EncounterState"/> and what it reads of the game state.</summary>
public sealed partial class FieldWorld
{
    /// <summary>The random encounters' state (the distance, the chance, the threshold and the sign).</summary>
    public readonly EncounterState Encounters = new();

    /// <summary>
    /// G+0x80C, which of a room's encounter records applies (<see cref="EncounterTable.RecordFor"/>): as a room loads,
    /// the second when game flag 6 is set and the current scenario's first progress half-word
    /// (<see cref="ScenarioProgress"/>) is 24. Established from the room load's code (executable 0x80075838, the user's
    /// allowed last resort).
    /// </summary>
    public bool SecondEncounterRecord => Flags[6] != 0 && (short)ScenarioProgress[Scenario].First == 24;

    /// <summary>
    /// Game flag 1107: set as a room loads, it keeps the room's encounters off (the main loop's room entry, executable
    /// 0x8002ADBC). Only slot 115's scripts name it.
    /// </summary>
    public const int EncountersOffFlag = 1107;

    /// <summary>
    /// The current scenario's party as the encounter rules read it (<see cref="Field.EncounterParty"/>): the mean of
    /// (<see cref="FieldCharacter.Level"/> + 1) × 10 over the six places' members, and whether places 3–5 hold anyone.
    /// </summary>
    public EncounterParty EncounterParty()
    {
        int sum = 0, count = 0;
        bool back = false;
        for (int place = 0; place < PartySize; place++)
        {
            int member = PartyMembers[Scenario * PartySize + place];
            if (member < 0) continue;
            if (place >= 3) back = true;
            int level = member < Characters.Length ? Characters[member].Level : 0;
            sum += (level + 1) * 10;
            count++;
        }
        return new EncounterParty(count == 0 ? 0 : sum / count, back);
    }
}
