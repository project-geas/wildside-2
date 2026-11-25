// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Events;

public sealed partial class FieldWorld
{
    /// <summary>
    /// Starts the prologue CHARACTER SELECT chose (<see cref="PrologueStart"/>): scenario 0 becomes current, led by the
    /// character, who is the only member of its party; its progress words take the start's slot and mark, the sound
    /// entries (<see cref="EffectBank"/>, <see cref="MusicBank"/>) take the start's, and the character's started flag
    /// is set. The field then runs event slot <see cref="PrologueStart.Slot"/>.
    /// </summary>
    public void BeginPrologue(PrologueStart start)
    {
        int character = (int)start.Character;
        Flags[start.Flag] = 1;
        int first = PrologueStart.Scenario * PartySize;
        for (int place = 1; place < PartySize; place++) PartyMembers[first + place] = -1;
        PartyMembers[first] = (sbyte)character;
        Scenario = PrologueStart.Scenario;
        Lead(character);
        PartyRevision++;
        ScenarioProgress[Scenario].First = (ushort)start.Slot;
        ScenarioProgress[Scenario].Second = (ushort)start.Field;
        EffectBank = start.EffectBank;
        MusicBank = start.MusicBank;
    }
}
