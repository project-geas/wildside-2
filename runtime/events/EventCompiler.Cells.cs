// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>Command cells: assignments (0x08) to cells of expression banks 0x22, 0x26, 0x28 and 0x2A.</summary>
/// <remarks>
/// <para><b>How this was established.</b> Data inspection showed that these cells are only written with constant
/// indices and that a write is followed by a test of the result register; the text next to the writes names what
/// they do ("Tool … acquired.", "… acquired.", the Royal Letter handed over). The retail bank store routines
/// (executable 0x80079F28, 0x8007A544, 0x8007A62C and 0x8007A748, read as the user's allowed last resort) settled the
/// rules: bank 0x22 is the party, 0x26 the items, 0x28 the second roster and 0x2A the tools. None of them stores
/// the value in a cell.</para>
/// <para><b>The result register.</b> The assignment leaves the command's answer in the result register
/// (<see cref="FieldWorld.Result"/>); the scripts branch on it (slot 0 +0x0AFA: <c>cell26[-1] = var[0]</c>, then
/// <c>if R == -1</c>).</para>
/// </remarks>
public sealed partial class EventCompiler
{
    /// <summary>The command of cell <paramref name="index"/> of bank <paramref name="tag"/>; the value is its argument and the command returns its answer.</summary>
    /// <remarks>
    /// Sites (distinct, all slots): cell22[-1] 206, [-2] 227, [-3] 321, [-4] 15, [99] 35; cell26[-1] 138, [-2] 66;
    /// cell28[1] 7; cell2A[-1] 40. The retail bank 0x22 store resets the leader for every other cell, bank 0x26 hands
    /// any other cell to its item routine as a count, bank 0x28 adds to the roster for
    /// every cell but 0, and bank 0x2A ignores the cell; only the cells the scripts use are accepted here.
    /// </remarks>
    private Func<FieldWorld, int, int> CommandCell(byte tag, int index) => (tag, index) switch
    {
        (0x22, -1) => static (world, character) => world.JoinParty(character),
        (0x22, -2) => static (world, character) => world.LeaveParty(character),
        (0x22, -3) => static (world, character) => world.SetPartyLeader(character),
        (0x22, -4) => static (world, _) => world.ResetPartyLeader(),
        (0x22, 99) => static (world, group) => world.RefillGroup(group),
        (0x26, -1) => static (world, item) => world.AddItem(item),
        (0x26, -2) => static (world, item) => world.RemoveItem(item),
        (0x28, 1) => static (world, member) => world.JoinGroup(member),
        (0x2A, -1) => static (world, tool) => world.AddTool(tool),
        _ => throw Fail(EventFault.BadOperand, $"cell 0x{tag:X2}[{index}] is not a command cell the scripts use"),
    };
}
