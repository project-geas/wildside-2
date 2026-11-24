// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>Members of the retail game-state block (service-table entry 0x18) that native routines read and write.</summary>
public sealed partial class FieldWorld
{
    /// <summary>
    /// G+0x20..+0x25 (signed bytes): the six party slots party_has searches. Whether this is the same memory as
    /// <see cref="Cells22"/> 0..5 (which scripts test against -1 in groups of six) is not established.
    /// </summary>
    public readonly sbyte[] Party = new sbyte[PartySlots];
    public const int PartySlots = 6;

    /// <summary>party_has(member): 1 when one of the six party slots holds <paramref name="member"/>, otherwise 0.</summary>
    public int PartyHas(int member)
    {
        foreach (sbyte slot in Party)
            if (slot == member) return 1;
        return 0;
    }

    /// <summary>
    /// G+0x0A (s16), written by set_music_a and as the first value of set_music_pair. The survey reads it as music
    /// (low confidence) because the executable's sound-data loader consumes it; the scripts are consistent with a pair
    /// of consecutive data ids chosen just before a 0x0D transition (slot 2 +0x03377 sets 262, 263; most pairs are
    /// n, n + 1; every slot's init picks 469, 470, 471 or 537 by story flags 445..449). Not confirmed as music.
    /// </summary>
    public short SoundDataA;
    /// <summary>G+0x08 (s16): the second value of set_music_pair. See <see cref="SoundDataA"/>.</summary>
    public short SoundDataB;
}
