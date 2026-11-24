// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>Music bookkeeping of opcode 0x1D.</summary>
public sealed partial class FieldWorld
{
    /// <summary>
    /// The music command last recorded as current: a 0x1D command with none of the bits 0xF3FF00 set records itself,
    /// or -1 when its track byte is 0xFF. Who else sets it (a field's own music, for one) is not established yet.
    /// </summary>
    public int Music = -1;

    /// <summary>The music 0x1D bit 0x2000 remembered and bit 0x4000 recalls.</summary>
    public int RememberedMusic = -1;
}
