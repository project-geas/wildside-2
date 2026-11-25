// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The field's sound data: the two STGMAP.BIN sound entries (<see cref="Wol.Games.Wild2.Formats.StageArchive"/>) the
/// field has loaded. Their one owner: opcode 0x22 and the natives set_music_a and set_music_pair
/// (natives/EventCompiler.Game.cs) all write these two fields.
/// </summary>
/// <remarks>
/// What each holds is established from the entries themselves (<see cref="Wol.Games.Wild2.Sound.SoundImage"/>): every
/// number written to G+0x0A (the story defaults 469–471 and 537, slot 23's 1, slot 70's 8 and 262, 0x22's 599) is a
/// sound-effect bank with no sequences, and every number written to G+0x08 (2, 9, 38, 263, …) is a music bank with
/// its sequences. -1: not set yet. This is the loaded data, not the playing music: opcode 0x1D's commands choose what
/// plays (<see cref="Music"/>).
/// </remarks>
public sealed partial class FieldWorld
{
    /// <summary>The music entry (G+0x08, a signed half-word): opcode 0x22's first operand, the second of set_music_pair.</summary>
    public int MusicBank = -1;

    /// <summary>The sound-effect entry (G+0x0A, a signed half-word): opcode 0x22's second operand, set_music_a, the first of set_music_pair.</summary>
    public int EffectBank = -1;
}
