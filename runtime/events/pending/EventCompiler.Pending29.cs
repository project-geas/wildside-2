// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x29: u8, u8, 3×u16, u8. Decoded to its exact length only; the family that implements the opcode replaces this file.
    /// </summary>
    [EventOpcode(0x29, "op29")]
    private void Pending29()
    {
        U8(); U8(); U16(); U16(); U16(); U8();
        NotImplemented("op29");
    }
}
