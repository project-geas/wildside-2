// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x0D: 5×u16, u8. Decoded to its exact length only; the family that implements the opcode replaces this file.
    /// </summary>
    [EventOpcode(0x0D, "op0D")]
    private void Pending0D()
    {
        U16(); U16(); U16(); U16(); U16(); U8();
        NotImplemented("op0D");
    }
}
