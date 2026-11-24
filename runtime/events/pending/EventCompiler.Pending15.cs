// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x15: a selector byte: 0xFF then RGB, RGB, u8, u8; 0xF4 (tentative) then 6 bytes. Decoded to its exact length only; the family that implements the opcode replaces this file.
    /// </summary>
    [EventOpcode(0x15, "op15")]
    private void Pending15()
    {
        byte selector = U8();
        int count = selector switch
        {
            0xFF => 8,
            0xF4 => 6,
            _ => throw Fail(EventFault.BadOperand, $"unknown 0x15 selector 0x{selector:X2}"),
        };
        for (int i = 0; i < count; i++) U8();
        NotImplemented("op15");
    }
}
