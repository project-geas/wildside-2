// SPDX-License-Identifier: AGPL-3.0-only
using System.Collections.Generic;
using Godot;
using Wol.Engine.Audio;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Scenes.Field;
using Wol.Games.Wild2.Sound;

namespace Wol.Games.Wild2.Runtime;

/// <summary>
/// The field's sound, the typed seam the field stage's <see cref="IFieldStage"/> members call: opcode 0x22's loads
/// (<see cref="Load"/>), 0x1C's sound effects (<see cref="PlaySound"/>) and 0x1D's music commands
/// (<see cref="ControlMusic"/>). Pieces are rendered on the engine's SPU (<see cref="SoundRenderer"/>) the first time
/// they are played and kept while their entry stays loaded; the engine's <see cref="AudioDirector"/> plays them, and
/// the field scene advances it once per frame for its fades. It is the field host's <see cref="IFieldSound"/>.
/// </summary>
public sealed class FieldSound : IFieldSound
{
    /// <summary>
    /// Frames of a 0x1D fade (0x04 bit) with track byte 0. The footage's truck theme fades out over 0.9 s while the
    /// screen is black after the camp's charge order (slot 70 +0x1762 sends 0x040000 there), so 54 frames. Track byte 1
    /// (113 retail uses) is taken as twice as long; that is not established.
    /// </summary>
    public const int FadeFrames = 54;

    private readonly AudioDirector _director;
    private readonly StageMap _archive;
    private int _musicEntry = -1, _effectEntry = -1;
    private SoundImage? _music;
    private SoundBank? _effects;
    private readonly Dictionary<int, AudioStreamWav> _pieces = new(), _sounds = new();
    private bool _faded;

    public FieldSound(AudioDirector director, StageMap archive) { _director = director; _archive = archive; }

    /// <summary>The loaded music entry (G+0x08) and sound-effect entry (G+0x0A), or -1.</summary>
    public int MusicEntry => _musicEntry;
    public int EffectEntry => _effectEntry;

    /// <summary>Always true: <see cref="Load"/> decodes its entries before it returns, so opcode 0x22's wait ends at once.</summary>
    public bool Loaded => true;

    /// <summary>
    /// The driver's sequence state that opcode 0x0E -18 waits on is not established, so the wait never holds the
    /// field (false).
    /// </summary>
    public bool SequenceRunning => false;

    /// <summary>
    /// Opcode 0x22: loads the two STGMAP.BIN entries; an entry that is kept or unchanged stays loaded. The music that
    /// is playing goes on (the footage's ruins theme plays on across the loads of its rooms). The stage completes the
    /// command's receipt when this returns.
    /// </summary>
    public void Load(in SoundSets sets)
    {
        if (!sets.MusicKept && sets.Music >= 0 && sets.Music != _musicEntry)
        {
            _music = SoundImage.Decode(_archive.Read(sets.Music));
            _musicEntry = sets.Music;
            _pieces.Clear();
        }
        if (!sets.EffectsKept && sets.Effects >= 0 && sets.Effects != _effectEntry)
        {
            _effects = SoundImage.Decode(_archive.Read(sets.Effects)).EffectBank;
            _effectEntry = sets.Effects;
            _sounds.Clear();
        }
    }

    /// <summary>
    /// Opcode 0x1C: plays effect <paramref name="sound"/> of the loaded sound-effect entry. The effect number is the
    /// entry's script number: the retail scripts' numbers (0–62) stay within the effect banks loaded with them (469 and
    /// 471 hold 51 effects, the largest 65). What the <paramref name="options"/> bits do is not established; they are
    /// not used.
    /// </summary>
    public void PlaySound(int sound, int options)
    {
        if (_effects == null || (uint)sound >= (uint)_effects.Effects.Count) return;
        if (!_sounds.TryGetValue(sound, out var stream))
            _sounds[sound] = stream = SoundRenderer.Render(SoundDriver.Effect(_effects.Effects[sound], _effects));
        _director.PlaySound(stream);
    }

    /// <summary>
    /// Opcode 0x1D's commands that reach the stage. Bit 0x010000 plays sequence (low byte) of the music entry: it
    /// follows the loads (slot 70 +0x1E1B after loading 8 and 9 starts the ruins theme, entry 9 sequence 0, matched on
    /// footage). Bit 0x020000 stops it (it closes the "play, wait, stop" runs of slots 1, 23 and 70). Bit 0x040000 fades
    /// it out (<see cref="FadeFrames"/>). Bit 0x001000 (28 uses) and 0x400000 (with 0x040000, 11 uses) are not
    /// established and do nothing.
    /// </summary>
    public void ControlMusic(int command)
    {
        int action = command >> 16 & 0xFF, track = command & 0xFF;
        if ((action & 0x02) != 0) { _director.StopMusic(); _faded = false; }
        if ((action & 0x04) != 0) { _director.FadeMusic(0, FadeFrames * (track + 1)); _faded = true; }
        if ((action & 0x01) != 0 && _music != null && track < _music.Sequences.Count && _music.MusicBank != null)
        {
            if (!_pieces.TryGetValue(track, out var stream))
                _pieces[track] = stream = SoundRenderer.Render(SoundDriver.Sequence(_music.Sequences[track], _music.MusicBank));
            if (_faded) _director.StopMusic();
            _faded = false;
            _director.PlayMusic(stream, $"stage:{_musicEntry}:{track}");
        }
    }
}
