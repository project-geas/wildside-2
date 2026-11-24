// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>Command cells: assignments (0x08) to negative cells of expression banks 0x22, 0x26 and 0x2A.</summary>
/// <remarks>
/// <para><b>How this was established.</b> Data inspection showed that these cells are only written and that a write
/// is followed by a test of the result register; the text next to the writes names what they do ("Tool … acquired.",
/// "… acquired.", the Royal Letter handed over). The retail bank handlers (the user's allowed last resort) settled the
/// rules: bank 0x22 is the party, 0x26 the items, 0x2A the tools.</para>
/// <para><b>The result register.</b> The retail assignment leaves the store's answer in the result register
/// (<see cref="FieldWorld.Result"/>); a command cell answers 0 for done and -1 for refused, and the scripts branch
/// on it (slot 0 +0x0AFA: <c>cell26[-1] = var[0]</c>, then <c>if R == -1</c>).</para>
/// </remarks>
public sealed partial class EventCompiler
{
    /// <summary>The store of command cell <paramref name="index"/> of bank <paramref name="tag"/>; the value is its argument.</summary>
    /// <remarks>
    /// Sites (distinct, all slots): cell22[-1] 206, [-2] 227, [-3] 321, [-4] 15; cell26[-1] 138, [-2] 66; cell2A[-1] 40.
    /// The retail bank 0x26 handler treats every negative index other than -1 as "remove one", and bank 0x2A ignores
    /// the index; only the indices the scripts use are accepted here.
    /// </remarks>
    private Action<FieldWorld, int> CommandCell(byte tag, int index) => (tag, index) switch
    {
        (0x22, -1) => static (world, character) => world.Result = world.JoinParty(character),
        (0x22, -2) => static (world, character) => world.Result = world.LeaveParty(character),
        (0x22, -3) => static (world, character) => world.Result = world.SetPartyLeader(character),
        (0x22, -4) => static (world, _) => world.Result = world.ResetPartyLeader(),
        (0x26, -1) => static (world, item) => world.Result = world.AddItem(item),
        (0x26, -2) => static (world, item) => world.Result = world.RemoveItem(item),
        (0x2A, -1) => static (world, tool) => world.Result = world.AddTool(tool),
        _ => throw Fail(EventFault.BadOperand, $"cell 0x{tag:X2}[{index}] is not a command cell the scripts use"),
    };
}
