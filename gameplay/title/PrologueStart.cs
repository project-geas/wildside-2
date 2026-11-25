// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;

namespace Wol.Games.Wild2.Title;

/// <summary>The three characters CHARACTER SELECT offers, by their character numbers.</summary>
public enum Protagonist { Ashley = 0, Brad = 1, Lilka = 2 }

/// <summary>
/// What choosing a character on CHARACTER SELECT starts: that character's prologue. The choice always plays in
/// scenario 0 (<see cref="Scenario"/>), led by the character, who is its party's only member; the scenario's progress
/// is set to the event slot the prologue starts in (<see cref="Slot"/>) and the field it starts in (<see cref="Field"/>), the
/// field's two sound entries are set (<see cref="EffectBank"/>, <see cref="MusicBank"/>), and the character's
/// started flag (<see cref="StartedFlag"/> + character) is set. The character select offers only the characters whose
/// started flag is clear (<see cref="Remaining"/>), in character order.
/// </summary>
/// <remarks>
/// <para>The starts are a table in EXE/WILDARM2.EXE at 0x1948 (address 0x8001226C): four 16-bit words for each
/// character in character order, (slot, field, sound-effect entry, music entry). Retail holds (70, 252, 250, 251) for Ashley,
/// (24, 58, 59, 60) for Brad and (1, 51, 33, 34) for Lilka. The slots agree with the footage: Ashley's choice is
/// followed by the truck scene of slot 70, Brad's prologue is slot 24's night forest and Lilka's is slot 1's village
/// meeting hall. The second word is the field the prologue starts in, which the game loads with the slot: 252 is the
/// truck's exterior that slot 70 opens on (its scripts enter 249, the interior, next and never enter 252 themselves),
/// and Brad gains control in field 58.</para>
/// <para><b>How this was established.</b> The routine that starts the chosen character is in the character select's
/// code in SYS/UTIL.OVR (file 0x40530, loaded at 0x80190530), read as the user's allowed last resort because neither
/// the data nor the footage says which scenario a choice plays in or where its start is kept. It takes the chosen
/// character from the screen's list, sets flag 1002 + character, empties places 1 to 5 of scenario 0's party, puts the
/// character in place 0 and in scenario 0's leader byte, sets the current scenario to 0, and copies the character's
/// four table words to scenario 0's progress words (G+0x10, G+0x18) and the sound entries (G+0x0A, G+0x08). The
/// routine before it builds the list from flags 1002, 1003 and 1004: a character whose flag is clear is offered. It
/// also clears two bits of a system flag word (0x04000000 and 0x80) whose meaning is not known; they are not
/// modelled.</para>
/// </remarks>
public sealed record PrologueStart(Protagonist Character, int Slot, int Field, int EffectBank, int MusicBank)
{
    public const string File = "EXE/WILDARM2.EXE";
    private const int Table = 0x1948, Words = 4;
    /// <summary>The scenario every prologue plays in.</summary>
    public const int Scenario = 0;
    /// <summary>Flag <c>StartedFlag + character</c> is set once that character's prologue has been chosen.</summary>
    public const int StartedFlag = 1002;
    /// <summary>The event slots there are (STG/STGEVT.BIN).</summary>
    private const int Slots = 120;

    /// <summary>The flag that records this character's prologue has started.</summary>
    public int Flag => StartedFlag + (int)Character;

    /// <summary>Reads the three starts, in character order, from the verified WILDARM2.EXE.</summary>
    public static IReadOnlyList<PrologueStart> Decode(byte[] exe)
    {
        var characters = Enum.GetValues<Protagonist>();
        if (exe.Length < Table + characters.Length * Words * 2) throw new InvalidDataException("The prologue starts lie outside their file.");
        var starts = new PrologueStart[characters.Length];
        foreach (var character in characters)
        {
            int at = Table + (int)character * Words * 2;
            int Word(int index) => BitConverter.ToInt16(exe, at + index * 2);
            int slot = Word(0);
            if (slot < 0 || slot >= Slots) throw new InvalidDataException($"The prologue start of {character} names event slot {slot}.");
            starts[(int)character] = new PrologueStart(character, slot, Word(1), Word(2), Word(3));
        }
        return starts;
    }

    /// <summary>The starts the character select offers: those whose started flag <paramref name="flag"/> reports clear, in character order.</summary>
    public static IReadOnlyList<PrologueStart> Remaining(IReadOnlyList<PrologueStart> starts, Func<int, bool> flag)
    {
        var remaining = new List<PrologueStart>();
        foreach (var start in starts)
            if (!flag(start.Flag)) remaining.Add(start);
        return remaining;
    }
}
