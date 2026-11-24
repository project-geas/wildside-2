// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x1B: u16 actor, then items up to 0xFF or 0xFE; an item's low five bits give its type (0 and 1: 2 bytes, 2: 8 bytes, 4 (tentative): 6 bytes), its high bits are flags. Decoded to its exact length only; the family that implements the opcode replaces this file.
    /// </summary>
    [EventOpcode(0x1B, "op1B")]
    private void Pending1B()
    {
        U16();
        for (byte item = U8(); item is not (0xFF or 0xFE); item = U8())
        {
            int length = (item & 0x1F) switch
            {
                0 or 1 => 2,
                2 => 8,
                4 => 6,
                _ => throw Fail(EventFault.BadOperand, $"unknown 0x1B item 0x{item:X2}"),
            };
            for (int i = 0; i < length; i++) U8();
        }
        NotImplemented("op1B");
    }
}
