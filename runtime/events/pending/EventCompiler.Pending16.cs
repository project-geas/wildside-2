// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x16: no operands. Decoded to its exact length only; the family that implements the opcode replaces this file.
    /// </summary>
    [EventOpcode(0x16, "op16")]
    private void Pending16()
    {
        NotImplemented("op16");
    }
}
