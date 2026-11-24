// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x0E: s16, then a u16 actor when the s16 is -13, -4 or -19; 647 of 665 loop bodies end in it, mostly as 0x0E 1 (a wait?). Decoded to its exact length only; the family that implements the opcode replaces this file.
    /// </summary>
    [EventOpcode(0x0E, "op0E")]
    private void Pending0E()
    {
        short value = S16();
        if (value is -13 or -4 or -19) U16();
        NotImplemented("op0E");
    }
}
