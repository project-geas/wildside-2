// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>Assignment.</summary>
public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x08 E E: evaluates the first expression and stores it into the place the second names. Evidence for the order:
    /// the first expression is often an immediate, while the second is always a variable, a flag, a cell or a register
    /// (5,767 variables, 3,668 flags), never an immediate.
    /// </summary>
    [EventOpcode(0x08, "assign")]
    private void Assign()
    {
        var value = Expression().Evaluate;
        var store = Destination();
        if (store == null) { NotImplemented("write to a command cell"); return; }
        Effect(world => store(world, value(world)));
    }
}
