// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x03: a mode byte: 0 then s16 (the speaker?); 3 then s16 -9, u16 flags and a 4×s16 window rectangle; 4 then u16 actor and 3×s16. Decoded to its exact length only; the family that implements the opcode replaces this file.
    /// </summary>
    [EventOpcode(0x03, "text.window")]
    private void Pending03()
    {
        byte mode = U8();
        switch (mode)
        {
            case 0: U16(); break;
            case 3: for (int i = 0; i < 6; i++) U16(); break;
            case 4: for (int i = 0; i < 4; i++) U16(); break;
            default: throw Fail(EventFault.BadOperand, $"unknown 0x03 mode {mode}");
        }
        NotImplemented("text.window");
    }
}
