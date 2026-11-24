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
/// rendered on the engine's SPU and its loop compared with the footage's 60.72 s; <c>--render-dir=DIR</c> saves it
/// (and the title theme) as WAV files there. Arguments: <c>--install-root=</c>, <c>--render-dir=</c>.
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
            var archive = content.Stage;
            int stageImages = 0, musicEntries = 0, effectEntries = 0;
            for (int entry = 0; entry < archive.Count; entry++)
            {
                var bytes = archive.Entry(entry);
                if (bytes.Length < 0x30 || !SoundBank.IsHeader(bytes.AsSpan(0x20))) continue;
                var image = SoundImage.Decode(bytes);
                Count(totals, $"STGMAP entry {entry}", image);
                stageImages++;
                if (image.Sequences.Count > 0) { Expect(image.MusicBank != null && image.EffectBank == null, $"entry {entry}: a music entry has a music bank"); musicEntries++; }
                else { Expect(image.EffectBank != null && image.MusicBank == null, $"entry {entry}: an entry without sequences is a sound-effect bank"); effectEntries++; }
            }
            Expect(battleImages == 15 && stageImages == 281, $"15 battle and 281 field sound images (found {battleImages} and {stageImages})");
            foreach (int effects in new[] { 1, 8, 262, 469, 470, 471, 537, 599 })
                Expect(SoundImage.Decode(archive.Entry(effects)).EffectBank != null, $"entry {effects} (G+0x0A) is a sound-effect bank");
            foreach (int music in new[] { 2, 9, 38, 251, 263 })
                Expect(SoundImage.Decode(archive.Entry(music)).Sequences.Count > 0, $"entry {music} (G+0x08) is a music entry");
            GD.Print($"SOUND_DECODE_OK: {totals.Images} images ({musicEntries} music and {effectEntries} effect entries in STGMAP.BIN, {battleImages} in BATLSND.BIN), "
                + $"{totals.Banks} banks, {totals.Programs} programs, {totals.Regions} regions ({totals.Noise} noise), {totals.Blocks} ADPCM blocks walked, {totals.Effects} effect scripts "
                + $"({totals.EffectEvents} events), {totals.Sequences} sequences ({totals.Looping} looping, {totals.SequenceEvents} events)");

            // The Withered Ruins theme: entry 9 (loaded with effect entry 8 by slot 70 +0x1E0F before the ruins).
            var ruins = SoundImage.Decode(archive.Entry(9));
            var theme = ruins.Sequences[0];
            double loop = (theme.Seconds(theme.LoopEnd) - theme.Seconds(theme.LoopStart)) * SoundDriver.TempoClock;
            var clock = Stopwatch.StartNew();
            var score = SoundDriver.Sequence(theme, ruins.MusicBank!);
            var stream = SoundRenderer.Render(score);
            double rendered = (score.LoopEnd - score.LoopBegin) / (double)SoundDriver.SampleRate;
            Expect(Math.Abs(rendered - loop) < 0.001, $"the rendered loop ({rendered:F3} s) is the sequence's loop ({loop:F3} s)");
            Expect(Math.Abs(loop - FootageRuinsLoop) < 0.05, $"the ruins loop {loop:F3} s is within 0.05 s of the footage's {FootageRuinsLoop} s");
            Expect(Peak(stream.Data) > 1000, "the ruins theme renders audible sound");
            GD.Print($"SOUND_RUINS_OK: loop {loop:F3} s (footage {FootageRuinsLoop} s; {loop / SoundDriver.TempoClock:F3} s by the tempo marks alone), introduction "
                + $"{theme.Seconds(theme.LoopStart) * SoundDriver.TempoClock:F3} s, {score.Writes.Count} SPU writes, {score.Frames / (double)SoundDriver.SampleRate:F1} s rendered in {clock.Elapsed.TotalSeconds:F2} s, peak {Peak(stream.Data)}");
            // The field seam: slot 70's load of entries 9 (music) and 8 (effects), then 0x1D and 0x1C.
            var director = new Wol.Engine.Audio.AudioDirector();
            AddChild(director);
            var field = new FieldSound(director, archive);
            field.Load(new Events.SoundSets(9, 8, MusicKept: false, EffectsKept: false));
            Expect(field.MusicEntry == 9 && field.EffectEntry == 8, "0x22 loads the music and effect entries");
            field.ControlMusic(0x010000);
            Expect(director.MusicKey == "stage:9:0", $"0x1D 0x010000 plays the ruins theme (playing: '{director.MusicKey}')");
            long serial = director.SoundSerial;
            field.PlaySound(5, 4);
            Expect(director.SoundSerial == serial + 1, "0x1C plays effect 5 of entry 8");
            field.PlaySound(200, 4);
            Expect(director.SoundSerial == serial + 1, "an effect the bank lacks plays nothing");
            field.Load(new Events.SoundSets(9, 1, MusicKept: true, EffectsKept: false));
            Expect(field.MusicEntry == 9 && field.EffectEntry == 1 && director.MusicKey == "stage:9:0", "a kept music entry goes on playing");
            field.ControlMusic(0x020000);
            Expect(director.MusicKey == "", "0x1D 0x020000 stops the music");
            GD.Print("SOUND_FIELD_OK: 0x22 loads, 0x1D plays and stops, 0x1C plays an effect");

            if (renderDir.Length > 0)
            {
                Directory.CreateDirectory(renderDir);
                stream.SaveToWav(Path.Combine(renderDir, "ruins.wav"));
                var title = SoundImage.Decode(File.ReadAllBytes(Path.Combine(disc, "SYS/TIT.BIN")));
                SoundRenderer.Render(SoundDriver.Sequence(title.Sequences[0], title.MusicBank!)).SaveToWav(Path.Combine(renderDir, "title.wav"));
                var effects = SoundImage.Decode(archive.Entry(469)).EffectBank!;
                for (int sound = 0; sound < 8; sound++)
                    SoundRenderer.Render(SoundDriver.Effect(effects.Effects[sound], effects)).SaveToWav(Path.Combine(renderDir, $"effect469_{sound}.wav"));
                // --render=ENTRY:SEQUENCE,... renders more STGMAP.BIN pieces, for comparing with footage.
                foreach (string argument in OS.GetCmdlineUserArgs())
                {
                    if (!argument.StartsWith("--render=", StringComparison.Ordinal)) continue;
                    foreach (string piece in argument["--render=".Length..].Split(','))
                    {
                        string[] parts = piece.Split(':');
                        var image = SoundImage.Decode(archive.Entry(int.Parse(parts[0])));
                        SoundRenderer.Render(SoundDriver.Sequence(image.Sequences[int.Parse(parts[1])], image.MusicBank!))
                            .SaveToWav(Path.Combine(renderDir, $"music{parts[0]}_{parts[1]}.wav"));
                    }
                }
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
