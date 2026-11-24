// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Native routines over the game-state block: the sound-data pair and the party. Each behaviour was established by
/// reading the routine's code (the user's allowed last resort) and is written independently.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>C0005 set_music_a(id): <see cref="FieldWorld.EffectBank"/> (G+0x0A) = id as a signed half-word.</summary>
    [EventNative("set_music_a", 0x5881c8a80eca39d5)]
    private void SetSoundDataA(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.EffectBank = (short)a[0]);

    /// <summary>C0009 set_music_pair(a, b): <see cref="FieldWorld.EffectBank"/> (G+0x0A) = a, <see cref="FieldWorld.MusicBank"/> (G+0x08) = b, as signed half-words.</summary>
    [EventNative("set_music_pair", 0x92adecd03c584ace)]
    private void SetSoundDataPair(EventNativeCall call) => NativeEffect(call, 2, (world, a) =>
    {
        world.EffectBank = (short)a[0];
        world.MusicBank = (short)a[1];
    });

    /// <summary>C0040 party_has(member): see <see cref="FieldWorld.PartyHas"/>.</summary>
    [EventNative("party_has", 0x4d9e3b93015ffae4)]
    private void PartyHas(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.PartyHas(a[0]));
}
