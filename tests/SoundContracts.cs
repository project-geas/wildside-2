// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Godot;
using Wol.Games.Wild2.Formats;
using Wol.Games.Wild2.Installation;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Sound;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Headless checks of the sound data. Every sound image of the installation decodes: TIT.BIN, SYSSND.BIN, each image
/// of BATLSND.BIN and every sound entry of STGMAP.BIN — banks, programs, regions (each sample's PS-ADPCM blocks walked
/// to their end flag), effect scripts and sequences. Then the Withered Ruins theme (STGMAP entry 9, sequence 0) is
/// played by the retail driver in the engine's audio sandbox (<see cref="SoundDriver"/>) and its loop compared with the
/// footage's 60.72 s, and the field seam (<see cref="FieldSound"/>) loads, plays and stops; <c>--render-dir=DIR</c> saves
/// 30 s of it and of the title theme as WAV files there. Arguments: <c>--install-root=</c>, <c>--render-dir=</c>.
/// </summary>
public partial class SoundContracts : Node
{
    /// <summary>The ruins theme's loop in the reference footage (scratchpad opcodes/footage/REPORT.md).</summary>
    private const double FootageRuinsLoop = 60.72;

    public override void _Ready()
    {
        try
        {
            string renderDir = "";
            foreach (string argument in OS.GetCmdlineUserArgs())
                if (argument.StartsWith("--render-dir=", StringComparison.Ordinal)) renderDir = argument["--render-dir=".Length..];
            var content = GetNode<RetailContent>("/root/RetailContent");
            if (!content.Installed) throw new InvalidOperationException("the sound checks need an installation (--install-root=): " + content.Failure);
            string disc = new RetailInstallation(content.GlobalRoot).DiscPath(RetailDiscs.First);
            var totals = new Totals();

            Count(totals, "SYS/TIT.BIN", SoundImage.Decode(File.ReadAllBytes(Path.Combine(disc, "SYS/TIT.BIN"))));
            Count(totals, "SYS/SYSSND.BIN", SoundImage.Decode(File.ReadAllBytes(Path.Combine(disc, "SYS/SYSSND.BIN"))));
            byte[] battle = File.ReadAllBytes(Path.Combine(disc, "BTL/BATLSND.BIN"));
            int battleImages = 0;
            // Its images are not indexed by any table read here: they are found by their block table (one of 0x10 or 0x20
            // bytes) followed by a bank header, on 16-byte boundaries.
            for (int at = 0; at + 0x40 <= battle.Length; at += 16)
            {
                uint first = BitConverter.ToUInt32(battle, at);
                int table = (int)(first & 0xFFF);
                if (table is not (0x10 or 0x20) || first >> 24 != 0x80 || !SoundBank.IsHeader(battle.AsSpan(at + table))) continue;
                Count(totals, $"BATLSND.BIN+{at:X}", SoundImage.Decode(battle.AsSpan(at)));
                battleImages++;
            }
            var archive = content.StageMap;
            int stageImages = 0, musicEntries = 0, effectEntries = 0;
            for (int entry = 0; entry < archive.Count; entry++)
            {
                var bytes = archive.Read(entry);
                if (bytes.Length < 0x30 || !SoundBank.IsHeader(bytes.AsSpan(0x20))) continue;
                var image = SoundImage.Decode(bytes);
                Count(totals, $"STGMAP entry {entry}", image);
                stageImages++;
                if (image.Sequences.Count > 0) { Expect(image.MusicBank != null && image.EffectBank == null, $"entry {entry}: a music entry has a music bank"); musicEntries++; }
                else { Expect(image.EffectBank != null && image.MusicBank == null, $"entry {entry}: an entry without sequences is a sound-effect bank"); effectEntries++; }
            }
            Expect(battleImages == 15 && stageImages == 281, $"15 battle and 281 field sound images (found {battleImages} and {stageImages})");
            foreach (int effects in new[] { 1, 8, 262, 469, 470, 471, 537, 599 })
                Expect(SoundImage.Decode(archive.Read(effects)).EffectBank != null, $"entry {effects} (G+0x0A) is a sound-effect bank");
            foreach (int music in new[] { 2, 9, 38, 251, 263 })
                Expect(SoundImage.Decode(archive.Read(music)).Sequences.Count > 0, $"entry {music} (G+0x08) is a music entry");
            GD.Print($"SOUND_DECODE_OK: {totals.Images} images ({musicEntries} music and {effectEntries} effect entries in STGMAP.BIN, {battleImages} in BATLSND.BIN), "
                + $"{totals.Banks} banks, {totals.Programs} programs, {totals.Regions} regions ({totals.Noise} noise), {totals.Blocks} ADPCM blocks walked, {totals.Effects} effect scripts "
                + $"({totals.EffectEvents} events), {totals.Sequences} sequences ({totals.Looping} looping, {totals.SequenceEvents} events)");

            // Where the game places the field's blocks for the driver (FieldSound): every header and sequence fits.
            int largestMusicHeader = 0, largestEffectsHeader = 0, largestSequence = 0, lowestMusic = 0x78800;
            int effectsAddress = 0x1010 + content.ResidentSound.Banks[0].Samples.Length + content.ResidentSound.Banks[1].Samples.Length, largestEffects = 0;
            for (int entry = 0; entry < archive.Count; entry++)
            {
                var bytes = archive.Read(entry);
                if (bytes.Length < 0x30 || !SoundBank.IsHeader(bytes.AsSpan(0x20))) continue;
                var image = SoundImage.Decode(bytes);
                var bank = image.Banks[0];
                if (image.Sequences.Count > 0)
                {
                    largestMusicHeader = Math.Max(largestMusicHeader, bank.Header.Length);
                    lowestMusic = Math.Min(lowestMusic, 0x78800 - bank.Samples.Length);
                    foreach (var sequence in image.Sequences) largestSequence = Math.Max(largestSequence, sequence.Data.Length);
                }
                else
                {
                    largestEffectsHeader = Math.Max(largestEffectsHeader, bank.Header.Length);
                    largestEffects = Math.Max(largestEffects, bank.Samples.Length);
                }
            }
            Expect(0x801FD900 + largestMusicHeader <= 0x801FEC00, $"a music header ({largestMusicHeader:X} bytes at 0x801FD900) stays clear of the sandbox's stack");
            Expect(0x80136100 + largestEffectsHeader <= 0x80137A80, $"an effects header ({largestEffectsHeader:X} bytes at 0x80136100) ends before the resident one");
            Expect(SoundDriver.SequenceEnd - largestSequence >= 0x80138080, $"a sequence ({largestSequence:X} bytes) ends below 0x80145000 above the resident header");
            Expect(effectsAddress + largestEffects <= 0x78800 && lowestMusic >= effectsAddress,
                $"every effect bank (0x{effectsAddress:X}+{largestEffects:X}) and music bank (from 0x{lowestMusic:X}) fits in SPU memory after the resident ones");

            // The Withered Ruins theme on the retail driver: entry 9 (loaded with effect entry 8 by slot 70 +0x1E0F before
            // the ruins), track 0 of the field's music entry (0x1D 0x040000, the current music the room replays).
            var driver = new SoundDriver { Name = "Driver" };
            AddChild(driver);
            driver.SetProcess(false);
            var clock = Stopwatch.StartNew();
            driver.Boot(content.Executable);
            var field = new FieldSound(driver, archive, content.ResidentSound);
            Expect(driver.Failure.Length == 0, "the driver starts and loads the resident sounds: " + driver.Failure);
            field.Load(new Events.SoundSets(9, 8, MusicKept: false, EffectsKept: false));
            Expect(field.MusicEntry == 9 && field.EffectEntry == 8, "0x22 loads the music and effect entries");
            field.ControlMusic(0x040000);
            int theme = field.MusicHandle;
            Expect(theme >= 0 && driver.Playing(theme), "0x1D 0x040000 plays track 0 of the field's music entry");
            var ruinsPcm = new List<byte>();
            var jumps = new List<long>();
            int last = driver.Position(theme);
            while (jumps.Count < 2 && driver.Ticks < 160 * SoundDriver.TickRate && driver.Failure.Length == 0)
            {
                ruinsPcm.AddRange(driver.Advance());
                int position = driver.Position(theme);
                if (position < last) jumps.Add(driver.Ticks);
                last = position;
            }
            Expect(driver.Failure.Length == 0, "the driver plays the ruins theme: " + driver.Failure);
            Expect(jumps.Count == 2, $"the ruins theme loops twice in 160 s ({jumps.Count} loops)");
            double loop = (jumps[1] - jumps[0]) / SoundDriver.TickRate;
            var ruins = SoundImage.Decode(archive.Read(9)).Sequences[0];
            double marks = ruins.Seconds(ruins.LoopEnd) - ruins.Seconds(ruins.LoopStart);
            Expect(Math.Abs(loop - FootageRuinsLoop) < 0.05, $"the ruins loop {loop:F3} s is within 0.05 s of the footage's {FootageRuinsLoop} s");
            Expect(Peak(ruinsPcm.ToArray()) > 1000, "the ruins theme is audible");
            GD.Print($"SOUND_RUINS_OK: loop {loop:F3} s, {jumps[1] - jumps[0]} vertical blanks at {SoundDriver.TickRate:F4} Hz (footage {FootageRuinsLoop} s; {marks:F3} s by the tempo marks), "
                + $"first loop at {jumps[0] / SoundDriver.TickRate:F3} s, {ruinsPcm.Count / 4 / (double)SoundDriver.SampleRate:F1} s rendered in {clock.Elapsed.TotalSeconds:F2} s, peak {Peak(ruinsPcm.ToArray())}");

            // The field seam: 0x1D's volume commands, 0x22 with a kept music entry, 0x1C, and the stop.
            field.ControlMusic(0x001000);
            field.ControlMusic(0x010000);
            Expect(field.MusicHandle == theme && driver.Playing(theme), "0x1D 0x001000 and 0x010000 only move the music's volume");
            field.Load(new Events.SoundSets(9, 1, MusicKept: true, EffectsKept: false));
            Expect(field.MusicEntry == 9 && field.EffectEntry == 1 && driver.Playing(theme), "a kept music entry goes on playing");
            field.ControlMusic(0x020000);
            Expect(field.MusicHandle == -1 && !driver.Playing(theme), "0x1D 0x020000 stops the music");
            Ticks(driver, 60);
            field.PlaySound(5, 4);
            byte[] effectPcm = Ticks(driver, 30);
            int effect = Peak(effectPcm);
            Ticks(driver, 120);
            field.PlaySound(5, 0);
            byte[] residentPcm = Ticks(driver, 30);
            int resident = Peak(residentPcm);
            Ticks(driver, 120);
            field.PlaySound(200, 4);
            int missing = Peak(Ticks(driver, 30));
            Expect(driver.Failure.Length == 0 && effect > 500 && resident > 500 && missing < 100 && !effectPcm.AsSpan().SequenceEqual(residentPcm),
                $"0x1C plays effect 5 of entry 1 (peak {effect}) and resident effect 5 (peak {resident}); a missing effect plays nothing (peak {missing}) {driver.Failure}");
            GD.Print($"SOUND_FIELD_OK: 0x22 loads, 0x1D plays, moves and stops, 0x1C plays field effect 5 (peak {effect}) and resident effect 5 (peak {resident})");

            // The battle seam: BATLSND image 0's effects and a music image take the field's places; the battle plays its
            // command (1, the resident track 1, after an encounter; a boss image's track 0 by 0x040000); leaving puts
            // the field's entries back and its current music (the ruins theme) plays again.
            field.Load(new Events.SoundSets(9, 8, MusicKept: false, EffectsKept: false));
            field.ControlMusic(0x040000);
            var battleSound = content.BattleSound;
            field.EnterBattle(battleSound.Image(0), battleSound.Image(4));
            Expect(field.EffectEntry == -1 && field.MusicEntry == -1 && field.MusicHandle == -1, "a battle's images take the field's places and stop its music");
            Ticks(driver, 60);
            field.PlaySound(6, 4);
            int battleEffect = Peak(Ticks(driver, 30));
            Ticks(driver, 120);
            field.PlayBattleMusic(1);
            int encounterTheme = field.MusicHandle;
            int encounterPeak = Peak(Ticks(driver, 240));
            Expect(encounterTheme >= 0 && driver.Playing(encounterTheme) && encounterPeak > 1000, $"command 1 plays the resident track 1 (peak {encounterPeak})");
            field.PlayBattleMusic(0x040000);
            int bossTheme = field.MusicHandle;
            int bossPeak = Peak(Ticks(driver, 240));
            Expect(bossTheme >= 0 && driver.Playing(bossTheme) && bossPeak > 1000, $"0x040000 plays the battle's music image (peak {bossPeak})");
            field.LeaveBattle(new Events.SoundSets(9, 8, MusicKept: false, EffectsKept: false));
            Expect(field.MusicEntry == 9 && field.EffectEntry == 8 && field.MusicHandle >= 0 && driver.Playing(field.MusicHandle),
                "leaving the battle loads the field's entries again and its current music plays");
            Expect(driver.Failure.Length == 0 && battleEffect > 500, $"the battle's effect 6 plays (peak {battleEffect}) {driver.Failure}");
            // An effect's CD-XA sound (option 0x08): track 0x72 is IXA/E14.IXA channel 2.
            field.StreamFile = content.StreamFile;
            field.PlaySound(0x72, 0x08);
            Expect(field.StreamTrack == 0x72 && field.StreamPlaying, "option 0x08 plays XA track 0x72");
            var probe = (AudioStream)ClassDB.Instantiate("AudioStreamXA");
            probe.Set("file", content.StreamFile(14)); probe.Set("interleave", 1); probe.Set("file_number", -1); probe.Set("channel", 2);
            var mixer = probe.InstantiatePlayback();
            mixer.Start(0);
            float xaPeak = 0; int xaFrames = 0;
            for (int block = 0; block < 200; block++)
            {
                var frames = mixer.MixAudio(1f, 1024);
                if (frames.Length == 0) break;
                xaFrames += frames.Length;
                foreach (var f in frames) xaPeak = Math.Max(xaPeak, Math.Max(Math.Abs(f.X), Math.Abs(f.Y)));
                if (!mixer.IsPlaying()) break;
            }
            Expect(xaPeak > 0.05f && xaFrames > 60000, $"XA track 0x72 is audible over its 26 sectors (peak {xaPeak:F3} over {xaFrames} frames)");
            GD.Print($"SOUND_XA_OK: track 0x72 (IXA/E14.IXA channel 2) peak {xaPeak:F3} over {xaFrames} frames, {xaFrames / 44100.0:F2} s");
            field.PlaySound(0x72, 0x28);
            Expect(field.StreamTrack == 0x72, "option 0x28 leaves the stream as it is");
            field.StopStream();
            GD.Print($"SOUND_BATTLE_OK: effect 6 peak {battleEffect}, resident track 1 peak {encounterPeak}, image 4 track 0 peak {bossPeak}; the field's sound comes back");

            if (renderDir.Length > 0)
            {
                Directory.CreateDirectory(renderDir);
                Wav(ruinsPcm.GetRange(0, Math.Min(ruinsPcm.Count, 30 * SoundDriver.SampleRate * 4)).ToArray()).SaveToWav(Path.Combine(renderDir, "ruins.wav"));
                var titleDriver = new SoundDriver { Name = "Title" };
                AddChild(titleDriver);
                titleDriver.SetProcess(false);
                titleDriver.Boot(content.Executable);
                var title = content.TitleSound;
                int titleTheme = titleDriver.PlaySequence(titleDriver.LoadBank(title.MusicBank!, 0x801FD200, 0x1010), title.Sequences[0]);
                Expect(titleTheme >= 0, "the title theme plays: " + titleDriver.Failure);
                Wav(Ticks(titleDriver, (int)(30 * SoundDriver.TickRate))).SaveToWav(Path.Combine(renderDir, "title.wav"));
                GD.Print($"SOUND_RENDERED: {renderDir}");
            }
            GetTree().Quit(0);
        }
        catch (Exception error)
        {
            GD.PrintErr("SOUND_CONTRACTS_FAILED: " + error);
            GetTree().Quit(1);
        }
    }

    private sealed class Totals
    {
        public int Images, Banks, Programs, Regions, Noise, Blocks, Effects, EffectEvents, Sequences, Looping, SequenceEvents;
    }

    private static void Count(Totals totals, string name, SoundImage image)
    {
        Expect(image.Banks.Count > 0, $"{name} has a bank");
        totals.Images++;
        foreach (var bank in image.Banks)
        {
            totals.Banks++;
            foreach (var programs in new[] { bank.Programs, bank.EffectPrograms })
                foreach (var program in programs.Values)
                {
                    totals.Programs++;
                    foreach (var region in program.Regions) { totals.Regions++; if (region.Noise) totals.Noise++; else totals.Blocks += bank.SampleBlocks(region.Address); }
                }
            totals.Effects += bank.Effects.Count;
            foreach (var effect in bank.Effects) totals.EffectEvents += effect.Events.Count;
        }
        foreach (var sequence in image.Sequences)
        {
            totals.Sequences++;
            totals.SequenceEvents += sequence.Events.Count;
            if (sequence.Loops) totals.Looping++;
            Expect(sequence.TicksPerBeat == 480, $"{name}: a sequence has 480 ticks per beat");
        }
    }

    private static byte[] Ticks(SoundDriver driver, int count)
    {
        var pcm = new List<byte>();
        for (int i = 0; i < count; i++) pcm.AddRange(driver.Advance());
        return pcm.ToArray();
    }

    private static AudioStreamWav Wav(byte[] pcm) =>
        new() { Format = AudioStreamWav.FormatEnum.Format16Bits, Stereo = true, MixRate = SoundDriver.SampleRate, Data = pcm };

    private static int Peak(byte[] pcm)
    {
        int peak = 0;
        for (int at = 0; at + 1 < pcm.Length; at += 2) peak = Math.Max(peak, Math.Abs((int)(short)(pcm[at] | pcm[at + 1] << 8)));
        return peak;
    }

    private static void Expect(bool condition, string what)
    {
        if (!condition) throw new InvalidDataException("expected: " + what);
    }
}
