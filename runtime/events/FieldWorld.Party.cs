// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>The party: one list of members per scenario and each scenario's leader.</summary>
/// <remarks>
/// <para>Expression bank 0x22 (<see cref="Cells22"/>) is the scripts' view of the party. Established from the retail
/// cell handlers (the user's allowed last resort) and the data: cell <c>s × 6 + i</c> is member i of scenario s's
/// list (4 scenarios × 6 members, -1 for an empty place, members packed at the front; the scripts test cells 0..5
/// against -1), and cell -3 reads the current scenario's leader. Writes to cells -1..-4 are commands, compiled by
/// <see cref="EventCompiler"/> to the methods here. Character numbers: 0 Ashley, 1 Brad, 2 Lilka, 3 Tim, 4 Kanon,
/// 5 Marivel (the text codes 0x05 n name them in the same order).</para>
/// <para>The state that starts a new game must fill the member lists with -1; it is not set here.</para>
/// </remarks>
public sealed partial class FieldWorld
{
    public const int Scenarios = 4;
    public const int PartySize = 6;

    /// <summary>The story's current scenario (0..3), whose party the field shows.</summary>
    public int Scenario;

    /// <summary>Each scenario's leader, the character the player controls; <c>Cells22[-3]</c> shows the current one.</summary>
    public readonly int[] PartyLeaders = new int[Scenarios];

    /// <summary>Counts changes of the leader, or of the leader's form, after which the field reloads the party's models.</summary>
    public int PartyRevision;

    /// <summary>
    /// <c>cell22[-1] = n</c>: character n joins the current scenario's party in the first empty place. Returns -1 when n
    /// is already a member, 0 otherwise (also when the party is full and nothing changes). A number of 20 or more
    /// adds character n - 20; the retail code then also brings that character's record up to the party, which is not
    /// modelled here.
    /// </summary>
    /// <remarks>Data: 206 writes, of 0..5, 10, 21, 24 and variables; slot 2 adds 1, 0, 2, 3 (+0x1A2D..+0x1AED) right
    /// after removing 0..5.</remarks>
    public int JoinParty(int character)
    {
        if (character >= 20) character -= 20;
        int first = Scenario * PartySize;
        for (int i = 0; i < PartySize; i++)
        {
            int member = Cells22[first + i];
            if (member == character) return -1;
            if (member == -1) { Cells22[first + i] = character; return 0; }
        }
        return 0;
    }

    /// <summary>
    /// <c>cell22[-2] = n</c>: character n leaves the party of every scenario; the members behind it move up. Returns 0.
    /// </summary>
    /// <remarks>Data: 227 writes; slot 2 +0x19FD removes 0..5 one after another before it rebuilds the party.</remarks>
    public int LeaveParty(int character)
    {
        for (int scenario = 0; scenario < Scenarios; scenario++)
        {
            int first = scenario * PartySize, kept = 0;
            for (int i = 0; i < PartySize; i++)
            {
                int member = Cells22[first + i];
                if (member != character) Cells22[first + kept++] = member;
            }
            for (int i = kept; i < PartySize; i++) Cells22[first + i] = -1;
        }
        return 0;
    }

    /// <summary>
    /// <c>cell22[-3] = n</c>: character n leads the current scenario. Number 8 is Ashley (0) in the form flag 971 marks:
    /// it sets the flag and makes 0 the leader; making 0 the leader while the flag is set clears it. Returns 0.
    /// </summary>
    /// <remarks>Data: 321 writes, of 0..5, 8 and variables.</remarks>
    public int SetPartyLeader(int character)
    {
        if (character == 8 && Flags[971] == 0) { character = 0; Flags[971] = 1; PartyRevision++; }
        else if (character == 0 && Flags[971] != 0) { Flags[971] = 0; PartyRevision++; }
        Lead(character);
        return 0;
    }

    /// <summary><c>cell22[-4] = …</c>: the first member of the current scenario's party leads it; the value is not used. Returns 0.</summary>
    /// <remarks>Data: 15 writes, all of 0.</remarks>
    public int ResetPartyLeader()
    {
        Lead(Cells22[Scenario * PartySize]);
        return 0;
    }

    /// <summary>Opcode 0x27 with 9998: the story switches to <paramref name="scenario"/>, led by <paramref name="leader"/>.</summary>
    public void SwitchScenario(int scenario, int leader)
    {
        if ((uint)scenario >= Scenarios) throw new ArgumentOutOfRangeException(nameof(scenario), $"scenario {scenario} is outside 0..{Scenarios - 1}");
        Scenario = scenario;
        Lead(leader);
        PartyRevision++;
    }

    private void Lead(int character)
    {
        if (PartyLeaders[Scenario] != character) PartyRevision++;
        PartyLeaders[Scenario] = character;
        Cells22[-3] = character;
    }
}
