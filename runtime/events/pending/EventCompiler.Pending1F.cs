// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x1F: 4×u16. Decoded to its exact length only; the family that implements the opcode replaces this file.
    /// </summary>
    [EventOpcode(0x1F, "op1F")]
    private void Pending1F()
    {
        U16(); U16(); U16(); U16();
        NotImplemented("op1F");
    }
}
