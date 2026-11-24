// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x1A: u16, u16, u8. Decoded to its exact length only; the family that implements the opcode replaces this file.
    /// </summary>
    [EventOpcode(0x1A, "op1A")]
    private void Pending1A()
    {
        U16(); U16(); U8();
        NotImplemented("op1A");
    }
}
