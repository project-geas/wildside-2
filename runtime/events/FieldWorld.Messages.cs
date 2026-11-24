// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

public sealed partial class FieldWorld
{
    /// <summary>
    /// Where the next message window opens, set by opcode 0x03 and kept until the next one. Evidence for keeping it:
    /// 4,888 of the 9,066 reached messages directly follow a 0x03, and most others follow a branch or a call taken after
    /// one (an NPC's talk script sets it once, then picks its line); whether the game resets it when a window closes is
    /// not established.
    /// </summary>
    public MessagePlacement MessagePlacement = MessagePlacement.Default;
}
