// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x04: no operands; follows 0x06 text (waits for the message to close). Decoded to its exact length only; the family that implements the opcode replaces this file.
    /// </summary>
    [EventOpcode(0x04, "text.wait")]
    private void Pending04()
    {
        NotImplemented("text.wait");
    }
}
