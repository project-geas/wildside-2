// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x19: u16 actor, 3×u16, 4×u8. Decoded to its exact length only; the family that implements the opcode replaces this file.
    /// </summary>
    [EventOpcode(0x19, "op19")]
    private void Pending19()
    {
        U16(); U16(); U16(); U16(); U8(); U8(); U8(); U8();
        NotImplemented("op19");
    }
}
