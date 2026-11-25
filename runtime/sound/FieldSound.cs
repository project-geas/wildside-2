// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Formats;
using Wol.Games.Wild2.Sound;

namespace Wol.Games.Wild2.Runtime;

/// <summary>
/// The field's sound, the typed seam the field stage's <see cref="IFieldStage"/> members call: opcode 0x22's loads
/// (<see cref="Load"/>), 0x1C's sound effects (<see cref="PlaySound"/>) and 0x1D's music commands
/// (<see cref="ControlMusic"/>). Everything plays on the retail driver (<see cref="SoundDriver"/>), with the banks and
/// sequences placed where the game places them.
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
/// </list>
/// The sequences are decompressed when they are played (<see cref="SoundImage"/> has done so already here).
/// </remarks>
public sealed class FieldSound
{
    /// <summary>Where the game keeps the resident effects' table (WILDARM2.EXE 0x800290F4): two bytes an entry, the
    /// playing effect's handle (0xFF: none may play) and the effect number (bit 0x80: one of a kind).</summary>
    public const long ResidentEffectTable = 0x800290F4;
    private const int ResidentEffects = 19;
    private const long ResidentEffectsHeader = 0x80137A80, ResidentMusicHeader = 0x801FD200, FieldEffectsHeader = 0x80136100, FieldMusicHeader = 0x801FD900;
    private const int ResidentSamples = 0x1010, SoundMemoryTop = 0x78800;

    private readonly SoundDriver _driver;
    private readonly StageArchive _archive;
    private readonly SoundImage _resident;
    private readonly int _residentEffects, _residentMusic, _effectsAddress;
    private int _fieldEffects = -1, _fieldMusic = -1;
    private SoundImage? _music;
    private int _musicEntry = -1, _effectEntry = -1;
    /// <summary>The music struct of 0x8011A538: its track (-1: none), its flags (the command's bits 8–23) and its handle.</summary>
    private int _track = -1, _flags, _handle = -1;
    private readonly byte[] _residentTable, _fieldTable = new byte[256];

    /// <summary>Loads the resident sounds as the game does at boot (0x80034268).</summary>
    public FieldSound(SoundDriver driver, StageArchive archive, SoundImage resident)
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
    }

    /// <summary>The loaded music entry (G+0x08) and sound-effect entry (G+0x0A), or -1.</summary>
    public int MusicEntry => _musicEntry;
    public int EffectEntry => _effectEntry;

    /// <summary>The playing music's handle on the driver, or -1.</summary>
    public int MusicHandle => _track >= 0 ? _handle : -1;

    /// <summary>
    /// Opcode 0x22: loads the two STGMAP.BIN entries as the game's loader does (0x8002F700). A kept entry (-1) is not
    /// loaded again; loading a music entry stops the music. The stage completes the command's receipt when this returns.
    /// </summary>
    public void Load(in SoundSets sets)
    {
        if (!sets.EffectsKept && sets.Effects >= 0)
        {
            var image = SoundImage.Decode(_archive.Entry(sets.Effects));
            if (image.Banks.Count == 0) throw new ArgumentException($"Entry {sets.Effects} has no bank.", nameof(sets));
            _driver.FreeBank(_fieldEffects);
            _fieldEffects = _driver.LoadBank(image.Banks[0], FieldEffectsHeader, _effectsAddress);
            _driver.BankVolume(_fieldEffects, 0x7F);
            _effectEntry = sets.Effects;
        }
        if (!sets.MusicKept && sets.Music >= 0)
        {
            ControlMusic(0x020000);
            var image = SoundImage.Decode(_archive.Entry(sets.Music));
            if (image.Banks.Count == 0) throw new ArgumentException($"Entry {sets.Music} has no bank.", nameof(sets));
            _driver.FreeBank(_fieldMusic);
            _fieldMusic = _driver.LoadBank(image.Banks[0], FieldMusicHeader, SoundMemoryTop - image.Banks[0].Samples.Length);
            _music = image;
            _musicEntry = sets.Music;
        }
    }

    /// <summary>
    /// Opcode 0x1C, as the game's 0x80034EBC takes <c>sound | options &lt;&lt; 16</c>: the low byte of the sound picks an
    /// entry of an effect table, whose effect plays on the matching bank and whose handle the entry keeps. Option 0x02
    /// stops the entry's effect instead. Option 0x04 picks the field's effects (the slot's table, which numbers them in
    /// order) and option 0x10 the slot's other table (its fifth pointer), which is not passed to the seam yet and plays
    /// nothing; without either, the resident effects play (<see cref="ResidentEffectTable"/>). Not played: option 0x08
    /// (the second music of 0x8011A548) and the one-of-a-kind list that bit 0x80 of an entry keeps.
    /// </summary>
    public void PlaySound(int sound, int options)
    {
        if ((options & 0x08) != 0 || (options & 0x10) != 0) return;
        bool field = (options & 0x04) != 0;
        byte[] table = field ? _fieldTable : _residentTable;
        int entry = (sound & 0xFF) * 2;
        if (entry + 1 >= table.Length || table[entry] == 0xFF) return;
        if ((options & 0x02) != 0) { _driver.StopEffect(table[entry]); return; }
        if (field && _fieldEffects < 0) return;
        table[entry] = (byte)_driver.PlayEffect(field ? _fieldEffects : _residentEffects, table[entry + 1] & 0x7F);
    }

    /// <summary>
    /// Opcode 0x1D's commands, as the game's 0x80034DB0 takes them: bit 0x001000 moves the music to half volume and bit
    /// 0x010000 back to full, at once; bit 0x020000 stops it; any other command (except 0x040FFF) plays track (low byte)
    /// with flags (bits 8–23): flag 0x0400 (command bit 0x040000) a sequence of the field's music entry, otherwise one of
    /// the resident set. Flag 0x0800 (command bit 0x080000) is a CD-XA stream, not played. A new track stops the music
    /// that plays. The game starts the sequence on its next frame (0x80034BF8); here it starts at once.
    /// </summary>
    public void ControlMusic(int command)
    {
        if (command == 0x040FFF) return;
        if ((command & 0x001000) != 0) { if (_track >= 0) _driver.MoveVolume(_handle, 0x40, 0); return; }
        if ((command & 0x010000) != 0) { if (_track >= 0) _driver.MoveVolume(_handle, 0x80, 0); return; }
        if ((command & 0x020000) != 0) { StopMusic(); return; }
        if (_track >= 0 && (_flags & 0x800) == 0) StopMusic();
        _track = command & 0xFF;
        _flags = command >> 8 & 0xDFFF;
        _handle = -1;
        if ((_flags & 0x800) != 0) return;
        var (sequences, bank) = (_flags & 0x400) != 0 ? (_music, _fieldMusic) : (_resident, _residentMusic);
        if (sequences == null || _track >= sequences.Sequences.Count) { _track = -1; return; }
        _handle = _driver.PlaySequence(bank, sequences.Sequences[_track]);
        if (_handle < 0) _track = -1;
    }

    private void StopMusic()
    {
        if (_track < 0 || (_flags & 0x800) != 0) return;
        _driver.StopSequence(_handle);
        _track = -1;
        _handle = -1;
    }
}
