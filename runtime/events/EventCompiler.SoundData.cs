// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Engine.Flow;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;

namespace Wol.Games.Wild2.Events;

/// <summary>Sound data: the field's two sound archive entries (0x22); playback is 0x1C and 0x1D (EventCompiler.Sound.cs).</summary>
public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x22 s16 music, s16 effects: replaces the field's sound entries (<see cref="FieldWorld.MusicBank"/>, then
    /// <see cref="FieldWorld.EffectBank"/>); -1 keeps an entry. The script waits until both are loaded.
    /// </summary>
    /// <remarks>
    /// <para><b>Code</b> (the user's allowed last resort): the handler stores the first operand in the game's state
    /// block +0x08 and the second in +0x0A, or sets the "keep" flag 1005 or 1006 for -1, and raises the field's
    /// transition request 400. The main loop answers request 400 by calling the sound loader with (+0x0A, +0x08); the
    /// loader reads both from one sound archive (STGMAP.BIN), skips an entry whose keep flag is set and clears it, and
    /// sets the first entry's volume to the maximum. While a request is pending the event scripts do not run, so the
    /// script waits for the load.</para>
    /// <para><b>Data</b>: the entries say which is which (<see cref="Wol.Games.Wild2.Sound.SoundImage"/>): +0x08 is
    /// always a music bank with sequences, +0x0A a sound-effect bank.</para>
    /// <para><b>Data</b> (117 sites): <c>22 26 00 FF FF</c> (51 sites, the end of many scenes) loads music entry
    /// 38 (one 11.3 s jingle) and keeps the effects; <c>22 FF FF 57 02</c> changes only the effects (slot 19); 108 of 117
    /// sites are followed by a 0x0E wait, mostly of 10 or 16 frames.</para>
    /// </remarks>
    [EventOpcode(0x22, "sound.load")]
    private void LoadSound()
    {
        int music = S16(), effects = S16();
        Effect(world =>
        {
            if (music != -1) world.MusicBank = music;
            if (effects != -1) world.EffectBank = effects;
        });
        Emit(new Instruction(world =>
        {
            var sets = new SoundSets(world.MusicBank, world.EffectBank, MusicKept: music == -1, EffectsKept: effects == -1);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt receipt) => stage.LoadSoundSets(sets, receipt), OwnsCompletion: true);
        }));
    }
}
