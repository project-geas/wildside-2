// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x06: inline text up to a 0x00 byte, consuming the message parameters pushed before it. Decoded to its exact length only; the family that implements the opcode replaces this file.
    /// </summary>
    [EventOpcode(0x06, "text.message")]
    private void Pending06()
    {
        Text();
        MessageParameters();
        NotImplemented("text.message");
    }
}
