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
    /// <remarks>
    /// The assignment leaves the store's answer in the result register <see cref="FieldWorld.Result"/> (see
    /// <see cref="Destination"/>). Established from the retail statement handler (executable 0x80076958, read as the
    /// user's allowed last resort): it evaluates the value, calls the store routine of the destination's tag and writes
    /// that routine's return value to the result register. The data relies on it: <c>cell26[-1] = var[0]</c> is
    /// followed by <c>if R == -1</c> (slot 0 +0x0AFA).
    /// </remarks>
    [EventOpcode(0x08, "assign")]
    private void Assign()
    {
        var value = Expression().Evaluate;
        var store = Destination();
        Effect(world => world.Result = store(world, value(world)));
    }
}
