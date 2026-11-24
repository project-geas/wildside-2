// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x26: 9×u16; tentative. Decoded to its exact length only; the family that implements the opcode replaces this file.
    /// </summary>
    [EventOpcode(0x26, "op26")]
    private void Pending26()
    {
        U16(); U16(); U16(); U16(); U16(); U16(); U16(); U16(); U16();
        NotImplemented("op26");
    }
}
