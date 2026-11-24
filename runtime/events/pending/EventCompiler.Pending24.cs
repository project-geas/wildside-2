// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x24: u16, u8, u8. Decoded to its exact length only; the family that implements the opcode replaces this file.
    /// </summary>
    [EventOpcode(0x24, "op24")]
    private void Pending24()
    {
        U16(); U8(); U8();
        NotImplemented("op24");
    }
}
