// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x1E: u16, u16. Decoded to its exact length only; the family that implements the opcode replaces this file.
    /// </summary>
    [EventOpcode(0x1E, "op1E")]
    private void Pending1E()
    {
        U16(); U16();
        NotImplemented("op1E");
    }
}
