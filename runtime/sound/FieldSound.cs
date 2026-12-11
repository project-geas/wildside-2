// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Scenes.Field;
using Wol.Games.Wild2.Sound;

namespace Wol.Games.Wild2.Runtime;

/// <summary>
/// The field's sound, the typed seam the field stage's <see cref="IFieldStage"/> members call: opcode 0x22's loads
/// (<see cref="Load"/>), 0x1C's sound effects (<see cref="PlaySound"/>) and 0x1D's music commands
/// (<see cref="ControlMusic"/>). Everything plays on the retail driver (<see cref="SoundDriver"/>), with the banks and
/// sequences placed where the game places them. It is the field host's <see cref="IFieldSound"/>; the driver streams
/// its own output, so the field scene only owns the driver node.
/// </summary>
/// <remarks>
/// <b>Code</b> (the user's allowed last resort): this is the game's own sound layer of WILDARM2.EXE, which sits between
/// the event handlers and the driver.
/// <list type="bullet">
/// <item>The resident sounds (0x80034268): SYS/SYSSND.BIN's first bank (sound effects) goes to SPU 0x1010 with its header
/// at 0x80137A80, its second (music) right after it with its header at 0x801FD200, and its sequence set to 0x80132000;
/// the field's effect banks then go right after both.</item>
/// <item>The field's loader (0x8002F700, called with G+0x0A and G+0x08): a sound-effect entry's header goes to
/// 0x80136100 and its samples after the resident banks; a music entry stops the music, and its header goes to
/// 0x801FD900, its samples to the top of SPU memory (ending at 0x78800) and its sequence set to 0x80138080.</item>
/// <item>The four bank numbers are kept at 0x80029168 (resident effects), +2 (resident music), +4 (field effects) and +6
/// (field music).</item>
/// <item>Room entry loads both field entries again when the field's entry set the room bits' bit 0x08
/// (<see cref="EnterRoom"/>); after a battle the main loop (0x80055098) sets bit 0x10 too, which plays the current music
/// again, the last 0x1D command that played a track (<see cref="LeaveBattle"/>).</item>
/// </list>
/// The sequences are decompressed when they are played (<see cref="SoundImage"/> has done so already here).
/// </remarks>
public sealed class FieldSound : IFieldSound
{
    /// <summary>Where the game keeps the resident effects' table (WILDARM2.EXE 0x800290F4): two bytes an entry, the
    /// playing effect's handle (0xFF: none may play) and the effect number (bit 0x80: one of a kind).</summary>
    public const long ResidentEffectTable = 0x800290F4;
    private const int ResidentEffects = 19;
    private const long ResidentEffectsHeader = 0x80137A80, ResidentMusicHeader = 0x801FD200, FieldEffectsHeader = 0x80136100, FieldMusicHeader = 0x801FD900;
    private const int ResidentSamples = 0x1010, SoundMemoryTop = 0x78800;

    private readonly SoundDriver _driver;
    private readonly StageMap _archive;
    private readonly SoundImage _resident;
    private readonly int _residentEffects, _residentMusic, _effectsAddress;
    private int _fieldEffects = -1, _fieldMusic = -1;
    private SoundImage? _music;
    private int _musicEntry = -1, _effectEntry = -1;
    /// <summary>The music struct of 0x8011A538: its track (-1: none), its flags (the command's bits 8–23) and its handle.</summary>
    private int _track = -1, _flags, _handle = -1;
    /// <summary>The current music: the last 0x1D command that played a track, which the return from a battle replays (-1: none).</summary>
    private int _current = -1;
    private bool _loading;
    private readonly byte[] _residentTable, _fieldTable = new byte[256], _slotTable = new byte[256];

    /// <summary>Loads the resident sounds as the game does at boot (0x80034268).</summary>
    public FieldSound(SoundDriver driver, StageMap archive, SoundImage resident)
    {
        _driver = driver;
        _archive = archive;
        _resident = resident;
        if (resident.Banks.Count < 2) throw new ArgumentException("The resident sound image has two banks.", nameof(resident));
        _residentEffects = driver.LoadBank(resident.Banks[0], ResidentEffectsHeader, ResidentSamples);
        driver.BankVolume(_residentEffects, 0x7F);
        int musicAddress = ResidentSamples + resident.Banks[0].Samples.Length;
        _residentMusic = driver.LoadBank(resident.Banks[1], ResidentMusicHeader, musicAddress);
        _effectsAddress = musicAddress + resident.Banks[1].Samples.Length;
        _residentTable = driver.Memory(ResidentEffectTable, ResidentEffects * 2);
        // The field effects' table (the slot's sixth pointer, opcode 0x1C's option 0x04) numbers the effects in order in
        // every retail slot; its handles start at 0.
        for (int i = 0; i < 128; i++) _fieldTable[i * 2 + 1] = (byte)i;
        Array.Fill(_slotTable, (byte)0xFF);
    }

    /// <summary>Loads the running slot's P4 effect table (0x8011A678, opcode 0x1C option 0x10).</summary>
    public void SetSlotEffectTable(ReadOnlySpan<byte> table)
    {
        Array.Fill(_slotTable, (byte)0xFF);
        int count = Math.Min(table.Length, _slotTable.Length);
        if (count > 0) table[..count].CopyTo(_slotTable);
    }

    /// <summary>The loaded music entry (G+0x08) and sound-effect entry (G+0x0A), or -1.</summary>
    public int MusicEntry => _musicEntry;
    public int EffectEntry => _effectEntry;

    /// <summary>The playing music's handle on the driver, or -1.</summary>
    public int MusicHandle => _track >= 0 ? _handle : -1;

    /// <summary>
    /// The last 0x1D command that played a track (the game's current music, G+0x14, which the return from a battle plays
    /// again), or -1. Its low byte is the track and its bit 0x040000 the field's music entry, so the command names the
    /// theme that plays.
    /// </summary>
    public int MusicCommand => _current;

    /// <summary>True once 0x22's loads have completed (<see cref="Load"/> completes them before it returns).</summary>
    public bool Loaded => !_loading;

    /// <summary>
    /// Whether the sequence opcode 0x0E -18 waits on runs: bit 0 of the driver's sequence state (0x800EAB84) of the
    /// current music, which the game asks for as 0x80034BBC does (the music struct's track and its handle). A music
    /// that fades out (0x1D's 0x001000 and 0x010000) keeps playing until the driver's fade ends, so the wait holds
    /// over the fade.
    /// </summary>
    public bool SequenceRunning => _track >= 0 && ((_flags & 0x800) != 0 ? StreamPlaying : _driver.Playing(_handle));

    /// <summary>
    /// Opcode 0x22: loads the two STGMAP.BIN entries as the game's loader does (0x8002F700). A kept entry (-1) is not
    /// loaded again; loading a music entry stops the music. The stage completes the command's receipt when this returns.
    /// </summary>
    public void Load(in SoundSets sets)
    {
        _loading = true;        if (!sets.EffectsKept && sets.Effects >= 0)
        {
            var image = SoundImage.Decode(_archive.Read(sets.Effects));
            if (image.Banks.Count == 0) throw new ArgumentException($"Entry {sets.Effects} has no bank.", nameof(sets));
            _driver.FreeBank(_fieldEffects);
            _fieldEffects = _driver.LoadBank(image.Banks[0], FieldEffectsHeader, _effectsAddress);
            _driver.BankVolume(_fieldEffects, 0x7F);
            _effectEntry = sets.Effects;
        }
        if (!sets.MusicKept && sets.Music >= 0)
        {
            ControlMusic(0x020000);
            var image = SoundImage.Decode(_archive.Read(sets.Music));
            if (image.Banks.Count == 0) throw new ArgumentException($"Entry {sets.Music} has no bank.", nameof(sets));
            _driver.FreeBank(_fieldMusic);
            _fieldMusic = _driver.LoadBank(image.Banks[0], FieldMusicHeader, SoundMemoryTop - image.Banks[0].Samples.Length);
            _music = image;
            _musicEntry = sets.Music;
        }
        _loading = false;
    }

    /// <summary>
    /// Room entry (opcode 0x0D with a field), as the game does it (read as the user's allowed last resort): the handler
    /// (0x80076B9C) sets the main loop's room bits (0x800F5F5A) and the loop (0x8002ACF8) acts on them. A change that keeps
    /// the running slot (the slot operand -1) sets them to 0x04, which leaves the sound alone: the entries are not loaded
    /// again and the music plays on across the room (the footage's sound level is unchanged across a change). One that
    /// hands over to another slot sets them to 0x0E, whose bit 0x08 has the loop call the loader (0x8002F700) with the
    /// effects entry G+0x0A and then the music entry G+0x08. The loader compares neither with the loaded one: it skips an
    /// entry only for -1 or its keep flag (1006, 1005, which only opcode 0x22's -1 sets and the loader clears), so both
    /// load again and the music stops; the new slot's script plays its music (slot 23's entry 0 begins with 0x1D 0x040000,
    /// the ruins theme). The current music is played again only when bit 0x10 is also set, which the return from a battle
    /// does (0x1D at 0x80055174).
    /// </summary>
    /// <param name="sets">The entries the game state names (G+0x08 music, G+0x0A effects).</param>
    /// <param name="reload">Whether the entries load again (the room bits' bit 0x08).</param>
    public void EnterRoom(in SoundSets sets, bool reload)
    {
        if (!reload) return;
        Load(sets);
    }

    /// <summary>
    /// Opcode 0x1C, as the game's 0x80034EBC takes <c>sound | options &lt;&lt; 16</c>: the low byte of the sound picks an
    /// entry of an effect table, whose effect plays on the matching bank and whose handle the entry keeps. Option 0x02
    /// stops the entry's effect instead. Option 0x04 picks the field's effects (P5, 0x8011A67C), option 0x10 the slot's
    /// other effect table (P4, 0x8011A678, both playing on the field effects bank 0x8002916C); without either, the
    /// resident effects play (<see cref="ResidentEffectTable"/>).
    /// </summary>
    public void PlaySound(int sound, int options)
    {
        // Option 0x08 (command bit 0x080000): the second music (0x8011A538, 0x80035008), always a CD-XA stream here
        // (its flags are the command's bits 8–23, 0x0800 among them). With option 0x20 too (bit 0x200000) the second
        // music's flag 0x2000 is turned over after the start: the stream's state machine (0x800349C0, 0x800349E4) seeks
        // to the stream and holds while that flag is set, so it is made ready and not played; the next 0x08 command for
        // it (group 1's act start sends 0x280072, its fire 0x080072) starts it.
        if ((options & 0x08) != 0)
        {
            if ((options & 0x02) != 0) { StopStream(); return; }
            if ((options & 0x20) == 0) PlayStream(sound & 0xFF);
            return;
        }
        bool slotTable = (options & 0x10) != 0;
        bool field = slotTable || (options & 0x04) != 0;
        byte[] table = slotTable ? _slotTable : field ? _fieldTable : _residentTable;
        int entry = (sound & 0xFF) * 2;
        if (entry + 1 >= table.Length || table[entry] == 0xFF) return;
        if ((options & 0x02) != 0) { _driver.StopEffect(table[entry]); return; }
        if (field && _fieldEffects < 0) return;
        table[entry] = (byte)_driver.PlayEffect(field ? _fieldEffects : _residentEffects, table[entry + 1] & 0x7F);
    }

    /// <summary>
    /// A battle's sounds (the main loop's battle start, 0x8002B0B4, through 0x8002FE34): <paramref name="effects"/> (BATLSND
    /// image G+0x0E) takes the field effects' place, and <paramref name="music"/> (image G+0x0C, when 0 or more) the field
    /// music's, the music stopping first. The field's entries are then gone, so the next room entry
    /// (<see cref="LeaveBattle"/>) loads them again.
    /// </summary>
    public void EnterBattle(SoundImage effects, SoundImage? music)
    {
        if (effects.Banks.Count == 0) throw new ArgumentException("A battle's effects image has no bank.", nameof(effects));
        _driver.FreeBank(_fieldEffects);
        _fieldEffects = _driver.LoadBank(effects.Banks[0], FieldEffectsHeader, _effectsAddress);
        _driver.BankVolume(_fieldEffects, 0x7F);
        _effectEntry = -1;
        if (music == null) return;
        if (music.Banks.Count == 0) throw new ArgumentException("A battle's music image has no bank.", nameof(music));
        StopMusic();
        _driver.FreeBank(_fieldMusic);
        _fieldMusic = _driver.LoadBank(music.Banks[0], FieldMusicHeader, SoundMemoryTop - music.Banks[0].Samples.Length);
        _music = music;
        _musicEntry = -1;
    }

    /// <summary>
    /// A battle's music command (var[14] as it loads, or var[15] in its opening: see FieldWorld.BattleMusicVariable):
    /// played as <see cref="ControlMusic"/> plays it, but the field's current music (which the return from the battle replays) stays.
    /// </summary>
    public void PlayBattleMusic(int command)
    {
        int current = _current;
        ControlMusic(command);
        _current = current;
    }

    /// <summary>The battle is over: the battle's music stops, the field's entries load again and the current music
    /// (the main loop's G+0x14) plays again: room bits 0x1D (0x80055098, called from 0x8002BC50), whose bit 0x10 has the
    /// loop play G+0x14 unless it is -1 (0x8002AD88).</summary>
    public void LeaveBattle(in SoundSets sets)
    {
        StopMusic();
        int current = _current;
        Load(sets);
        if (current >= 0) ControlMusic(current);
    }

    /// <summary>
    /// Opcode 0x1D's commands, as the game's 0x80034DB0 takes them: bit 0x001000 fades the music out over 0x40 frames
    /// and bit 0x010000 over 0x80 (0x800EAA20 with the volume 0, which also marks the sequence to stop when the fade
    /// ends); bit 0x020000 stops it, keeping the music to play again after a battle; any other command (except 0x040FFF)
    /// plays track (low byte) with flags (bits 8–23): flag 0x0400 (command bit 0x040000) a sequence of the field's music
    /// entry, otherwise one of the resident set. Flag 0x0800 (command bit 0x080000) is a CD-XA stream, not played. A new
    /// track stops the music that plays. The game starts the sequence on its next frame (0x80034BF8); here it starts at once.
    /// </summary>
    public void ControlMusic(int command)
    {
        if (command == 0x040FFF) return;
        if ((command & 0x001000) != 0) { if (_track >= 0) _driver.MoveVolume(_handle, 0x40, 0); return; }
        if ((command & 0x010000) != 0) { if (_track >= 0) _driver.MoveVolume(_handle, 0x80, 0); return; }
        if ((command & 0x020000) != 0) { StopMusic(); return; }
        if (_track >= 0) StopMusic();
        _current = command;
        _track = command & 0xFF;
        _flags = command >> 8 & 0xDFFF;
        _handle = -1;
        if ((_flags & 0x800) != 0) { PlayStream(_track); return; }
        var (sequences, bank) = (_flags & 0x400) != 0 ? (_music, _fieldMusic) : (_resident, _residentMusic);
        if (sequences == null || _track >= sequences.Sequences.Count) { _track = -1; return; }
        _handle = _driver.PlaySequence(bank, sequences.Sequences[_track]);
        if (_handle < 0) _track = -1;
    }

    /// <summary>The XA stream files' path by number (IXA/E00.IXA…), which the field scene gives; null: streams are not played.</summary>
    public Func<int, string>? StreamFile { get; set; }

    /// <summary>The XA stream playing (from 0x80029174: track t is file t ÷ 8, channel t % 8 of its 8 interleaved channels, read from
    /// the file's start; the table's second halfword is the sector the channel's record ends at, a few past its last).
    /// Established against the files: every channel of E00, E01 and E14 holds one record ending at its table sector.</summary>
    private Godot.AudioStreamPlayer? _stream;

    public const long StreamTable = 0x800291740L;

    /// <summary>Whether a stream plays.</summary>
    public bool StreamPlaying => _stream?.Playing == true;

    /// <summary>The stream track playing, or -1.</summary>
    public int StreamTrack { get; private set; } = -1;

    /// <summary>Plays XA track <paramref name="track"/> through the engine's AudioStreamXA, stopping any other.</summary>
    public void PlayStream(int track)
    {
        if (StreamFile == null || track < 0) return;
        var xa = (Godot.AudioStream)Godot.ClassDB.Instantiate("AudioStreamXA");
        xa.Set("file", StreamFile(track / 8));
        // The engine's interleave is the sector stride it reads with; the channel picks the sectors (1: every sector).
        xa.Set("interleave", 1);
        xa.Set("file_number", -1);
        xa.Set("channel", track % 8);
        if (_stream == null) { _stream = new Godot.AudioStreamPlayer { Name = "Stream", Bus = "Master" }; _driver.AddChild(_stream); }
        _stream.Stop();
        _stream.Stream = xa;
        _stream.Play();
        StreamTrack = track;
    }

    public void StopStream() { _stream?.Stop(); StreamTrack = -1; }

    private void StopMusic()
    {
        if (_track >= 0 && (_flags & 0x800) != 0) { StopStream(); _track = -1; return; }
        if (_track < 0 || (_flags & 0x800) != 0) return;
        _driver.StopSequence(_handle);
        _track = -1;
        _handle = -1;
    }
}
