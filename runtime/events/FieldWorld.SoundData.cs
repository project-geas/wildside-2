// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>The field's sound data: the two entries of the sound archive the field has loaded (opcode 0x22).</summary>
/// <remarks>
/// Both are numbers of one sound archive (the EXE keeps one sector table for it, read by the same loader for both
/// entries). The loader starts the first entry's sequence at full volume, and the overlays' native routines set the
/// first entry from the story-flag switch at the start of every slot, so it is the room's music data; what the second
/// entry holds (sound effects or a second sequence) is not established. -1: not set yet. This is the loaded data,
/// not the playing music: opcode 0x1D's commands (<see cref="Music"/>) choose what plays.
/// </remarks>
public sealed partial class FieldWorld
{
    /// <summary>The music data entry (the game's state block +0x0A). Opcode 0x22's second operand.</summary>
    public int MusicData = -1;

    /// <summary>The second sound entry (the game's state block +0x08). Opcode 0x22's first operand.</summary>
    public int SoundData = -1;
}
