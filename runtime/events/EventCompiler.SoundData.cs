// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Engine.Flow;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;

namespace Wol.Games.Wild2.Events;

/// <summary>Sound data: the field's two sound archive entries (0x22); playback is 0x1C and 0x1D (EventCompiler.Sound.cs).</summary>
public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x22 s16 effects, s16 music: replaces the field's sound entries (<see cref="FieldWorld.SoundData"/>, then
    /// <see cref="FieldWorld.MusicData"/>); -1 keeps an entry. The script waits until both are loaded.
    /// </summary>
    /// <remarks>
    /// <para><b>Code</b> (the user's allowed last resort): the handler stores the first operand in the game's state
    /// block +0x08 and the second in +0x0A, or sets the "keep" flag 1005 or 1006 for -1, and raises the field's
    /// transition request 400. The main loop answers request 400 by calling the sound loader with (+0x0A, +0x08); the
    /// loader reads both from one sound archive, skips an entry whose keep flag is set and clears it, and sets the
    /// first entry's volume to the maximum. While a request is pending the event scripts do not run, so the script
    /// waits for the load. The overlays' native routines write +0x0A from each slot's story-flag switch: +0x0A is the
    /// room music.</para>
    /// <para><b>Data</b> (117 sites): <c>22 26 00 FF FF</c> (51 sites, the end of many scenes) replaces the second
    /// entry with 38 and keeps the music; <c>22 FF FF 57 02</c> changes only the music (slot 19); 108 of 117
    /// sites are followed by a 0x0E wait, mostly of 10 or 16 frames.</para>
    /// </remarks>
    [EventOpcode(0x22, "sound.load")]
    private void LoadSound()
    {
        int effects = S16(), music = S16();
        Effect(world =>
        {
            if (effects != -1) world.SoundData = effects;
            if (music != -1) world.MusicData = music;
        });
        Emit(new Instruction(world =>
        {
            var sets = new SoundSets(world.MusicData, world.SoundData, MusicKept: music == -1, SoundKept: effects == -1);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt receipt) => stage.LoadSoundSets(sets, receipt), OwnsCompletion: true);
        }));
    }
}
