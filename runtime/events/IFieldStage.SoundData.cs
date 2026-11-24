// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Engine.Flow;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The two STGMAP.BIN sound entries the field plays from (opcode 0x22): the music bank with its sequences
/// (<see cref="FieldWorld.MusicBank"/>) and the sound-effect bank (<see cref="FieldWorld.EffectBank"/>). The stage
/// loads both, keeping an entry that did not change, and completes the receipt when they are ready.
/// </summary>
public readonly record struct SoundSets(int Music, int Effects, bool MusicKept, bool EffectsKept);

/// <summary>Sound data loading (opcode 0x22).</summary>
public partial interface IFieldStage
{
    /// <summary>Loads <paramref name="sets"/> and completes <paramref name="receipt"/> when both are ready.</summary>
    void LoadSoundSets(in SoundSets sets, in PresentationReceipt receipt);
}
