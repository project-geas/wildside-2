// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The field's sound data: the two entries of the sound archive the field has loaded. Their one owner: opcode 0x22 and
/// the natives set_music_a and set_music_pair (natives/EventCompiler.Game.cs) all write these two fields.
/// </summary>
/// <remarks>
/// Both are numbers of one sound archive (the EXE keeps one sector table for it, read by the same loader for both
/// entries). The loader starts the first entry's sequence at full volume, and the overlays' native routines set the
/// first entry from the story-flag switch at the start of every slot, so it is the room's music data; what the second
/// entry holds (sound effects or a second sequence) is not established. -1: not set yet. This is the loaded data,
/// not the playing music: opcode 0x1D's commands (<see cref="Music"/>) choose what plays.
/// </remarks>
public sealed partial class FieldWorld
{
    /// <summary>The music data entry (G+0x0A, a signed half-word): opcode 0x22's second operand, set_music_a, the first of set_music_pair.</summary>
    public int MusicData = -1;

    /// <summary>The second sound entry (G+0x08, a signed half-word): opcode 0x22's first operand, the second of set_music_pair.</summary>
    public int SoundData = -1;
}
