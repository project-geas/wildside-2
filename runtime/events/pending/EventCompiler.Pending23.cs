// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x23: u16, u8, u8; tentative. Decoded to its exact length only; the family that implements the opcode replaces this file.
    /// </summary>
    [EventOpcode(0x23, "op23")]
    private void Pending23()
    {
        U16(); U8(); U8();
        NotImplemented("op23");
    }
}
