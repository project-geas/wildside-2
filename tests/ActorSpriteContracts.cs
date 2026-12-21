// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Decodes every field sprite set of the installation and draws every part and plays every sequence: the nine
/// CH0.BIN records (their shared sets through field 7's video memory, their characters' cels with their palettes) and
/// motion banks 0–4 of all STGMAP rooms through each room's own video memory. Synthetic checks of the motion clock come
/// first. Runs headless. Arguments: <c>--install-root=</c>.
/// </summary>
public partial class ActorSpriteContracts : Node
{
    public override void _Ready()
    {
        try
        {
            ClockRules();
            var content = GetNode<RetailContent>("/root/RetailContent");
            if (!content.Installed) throw new InvalidOperationException(content.Failure);
            // --sequence=field:bank:sequence:FILE[:PART] draws one sequence of a room's motion bank, through
            // the CPU rasterizer, so the pose can be read (a reading aid; the game's own pictures are the
            // measure). PART picks which part of the frame to draw (the first by default).
            if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--sequence=", StringComparison.Ordinal)) is { } sequence)
            {
                var parts = sequence["--sequence=".Length..].Split(':');
                var room = content.Room(int.Parse(parts[0]));
                var set = room.MotionBanks[int.Parse(parts[1])] ?? throw new InvalidOperationException("the bank is empty");
                var clock = new SpriteMotionClock(set, int.Parse(parts[2]));
                var frame = clock.Frame!.Value;
                // --part=N: which part of the frame to draw (the first by default).
                // --sequence=field:bank:sequence:FILE[:PART] -- the PART picks which part of the frame to
                // draw; PART -1 lists the sequence's frame and PART -2 lists a range of sequences
                // (--sequence=field:bank:FIRST:LAST:FILE).
                int partIndex = parts.Length > 4 && int.TryParse(parts[4], out int wanted) ? wanted
                    : parts.Length > 3 && int.TryParse(parts[3], out int plain) && plain >= 0 ? plain : 0;
                if (partIndex < 0)
                {
                    // Every frame of the sequence, with its parts' corners (a reading aid).
                    var keys = set.Sequences[clock.Sequence];
                    for (int k = keys.FirstKey; k < keys.FirstKey + keys.KeyCount; k++)
                    {
                        var f = set.Frames[set.Keys[k].Frame];
                        GD.Print($"SEQUENCE {parts[0]}:{parts[1]}:{parts[2]} key {k} frame {set.Keys[k].Frame}: " +
                            $"{f.PartCount} parts " + string.Join(" ", set.Parts.Skip(f.FirstPart).Take(f.PartCount)
                                .Select(pp => $"{pp.Width}x{pp.Height} c{string.Join(",", pp.Corners)}")));
                    }
                    return;
                }
                if (partIndex < -1)
                {
                    // A range of sequences: --sequence=field:bank:FIRST:LAST:FILE lists each sequence's frame.
                    int first = int.Parse(parts[2]), last = int.Parse(parts[3]);
                    for (int s = first; s <= last; s++)
                    {
                        var cl = new SpriteMotionClock(set, s);
                        var fr = cl.Frame!.Value;
                        GD.Print($"SEQUENCE {parts[0]}:{parts[1]}:{s}: {fr.PartCount} parts " + string.Join(" ", set.Parts.Skip(fr.FirstPart)
                            .Take(fr.PartCount).Select(pp => $"{pp.Width}x{pp.Height} c{string.Join(",", pp.Corners)}")));
                    }
                    GetTree().Quit(0);
                    return;
                }
                var part = set.Parts[frame.FirstPart + partIndex];
                var picture = room.Vram.Picture(part);
                var image = Image.CreateEmpty(picture.Width, picture.Height, false, Image.Format.Rgba8);
                // The aid's --colour form writes the part in the colours its own colour table gives,
                // so the parts of a frame can be told apart by their palette.
                bool colour = parts.Length > 5 && parts[5] == "colour";
                for (int y = 0; y < picture.Height; y++)
                    for (int x = 0; x < picture.Width; x++)
                    {
                        int at = (y * picture.Width + x) * 4;
                        var value = picture.Pixels[at];
                        var rgb = Wol.Games.Wild2.Field.FieldVram.Colour(value);
                        image.SetPixel(x, y, colour
                            ? new Color(rgb.Red / 255f, rgb.Green / 255f, rgb.Blue / 255f, value == 0 ? 0 : 1)
                            : new Color(value, value, value, value == 0 ? 0 : 1));
                    }
                image.SavePng(parts[3]);
                GD.Print($"SEQUENCE {parts[0]}:{parts[1]}:{parts[2]} is {picture.Width}x{picture.Height}, part {frame.FirstPart + partIndex}");
                foreach (var (u, v, clut, width, height, source, corners) in set.Parts.Skip(frame.FirstPart).Take(frame.PartCount)
                             .Select(p => (p.U, p.V, p.Clut, p.Width, p.Height, p.Source, p.Corners)))
                    GD.Print($"SEQUENCE {parts[0]}:{parts[1]}:{parts[2]} part {width}x{height} at ({u},{v}) clut 0x{clut:x} " +
                        $"source 0x{source:x} corners {string.Join(" ", corners.Select((c, i) => i % 2 == 0 ? $"({c},{corners[i + 1]})" : "").Where(c => c.Length > 0))}");
                GetTree().Quit(0);
                return;
            }
            Installed(content);
            GD.Print("ACTOR_SPRITE_CONTRACTS_PASSED");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PrintErr("ACTOR_SPRITE_CONTRACTS_FAILED: " + exception);
            GetTree().Quit(1);
        }
    }

    private static void Expect(bool condition, string what)
    {
        if (!condition) throw new InvalidOperationException(what);
    }

    /// <summary>A set of one blinking, looping sequence and one that holds on its last key, built in memory.</summary>
    private static void ClockRules()
    {
        var bytes = new List<byte>();
        void Word(uint value) { bytes.Add((byte)value); bytes.Add((byte)(value >> 8)); bytes.Add((byte)(value >> 16)); bytes.Add((byte)(value >> 24)); }
        void Pair(int a, int b) => Word((uint)(a | b << 16));
        Word(0); Word(8); Word(8 + 16); Word(8 + 16 + 12);
        Pair(2, 0); Pair(2, 2);                                         // sequences: keys 0–1, keys 2–3
        Pair(3, 0); Pair(1, 1); Pair(2, 2); Pair(0x8000, 0);            // keys
        Pair(1, 0); Pair(1, 1); Pair(1, 2);                             // frames
        for (int i = 0; i < 3; i++) { bytes.AddRange([0, 0, 0, 0, 1, 1, 0, 0]); bytes.AddRange(new byte[8]); }
        var set = SpriteSet.Decode(bytes.ToArray(), 0, bytes.Count);
        Expect(set.Sequences.Count == 2 && set.Keys.Count == 4 && set.Frames.Count == 3 && set.Parts.Count == 3, "the synthetic set decodes");
        var loop = new SpriteMotionClock(set, 0);
        var shown = new List<int>();
        for (int i = 0; i < 9; i++) { shown.Add(loop.Frame!.Value.FirstPart); loop.Advance(); }
        Expect(string.Join(",", shown) == "0,0,0,1,0,0,0,1,0" && loop.Loops == 2 && !loop.Ended, $"a looping sequence shows each key for its ticks ({string.Join(",", shown)})");
        var hold = new SpriteMotionClock(set, 1);
        hold.Advance(); Expect(!hold.Ended, "a holding sequence runs its first key");
        hold.Advance(); Expect(hold.Ended && hold.Frame!.Value.FirstPart == 0, "a holding key ends the sequence");
        for (int i = 0; i < 10; i++) hold.Advance();
        Expect(hold.Ended && hold.Loops == 0, "an ended sequence stays on its holding key");
        hold.Restart(); Expect(!hold.Ended && hold.Key == 2, "restart returns to the first key");
        hold.Paused = true; hold.Advance(); hold.Advance(); Expect(!hold.Ended, "a paused sequence does not advance");
        GD.Print("clock rules: ok");
    }

    private sealed class Tally
    {
        public int Sets, Sequences, Keys, Frames, Parts, Pixels, HoldsNotLast, CelSizeMismatch;
        public readonly SortedDictionary<int, int> Durations = new();
    }

    /// <summary>Draws every part and plays every sequence of <paramref name="set"/>.</summary>
    private static void Exercise(SpriteSet set, ISpritePictures pictures, Tally tally)
    {
        tally.Sets++;
        tally.Sequences += set.Sequences.Count; tally.Keys += set.Keys.Count; tally.Frames += set.Frames.Count; tally.Parts += set.Parts.Count;
        foreach (var part in set.Parts)
        {
            var picture = pictures.Picture(part);
            Expect(picture.Width == part.Width && picture.Height == part.Height, "a part's picture has the part's size");
            for (int i = 3; i < picture.Pixels.Length; i += 4) if (picture.Pixels[i] != 0) tally.Pixels++;
        }
        for (int s = 0; s < set.Sequences.Count; s++)
        {
            var sequence = set.Sequences[s];
            for (int k = 0; k < sequence.KeyCount; k++)
            {
                var key = set.Keys[sequence.FirstKey + k];
                if (key.Holds && k != sequence.KeyCount - 1) tally.HoldsNotLast++;
                tally.Durations[key.Duration] = tally.Durations.GetValueOrDefault(key.Duration) + 1;
            }
            var clock = new SpriteMotionClock(set, s);
            int total = 0;
            for (int k = 0; k < sequence.KeyCount; k++) total += set.Keys[sequence.FirstKey + k].Ticks;
            for (int t = 0; t < 2 * total + 1; t++) { _ = clock.Frame; clock.Advance(); }
        }
    }

    private static void Installed(RetailContent content)
    {
        var started = DateTime.UtcNow;
        var room2 = content.Room(7); // the Withered Ruins entrance
        var characters = new Tally();
        var shared = new Tally();
        for (int index = 0; index < CharacterRecord.Count; index++)
        {
            var record = content.Character(index);
            foreach (var part in record.Character.Parts)
                if ((part.Width + 1) / 2 * part.Height != record.CelLength(part.Cel)) characters.CelSizeMismatch++;
            Exercise(record.Character, record, characters);
            if (index == 0) foreach (var set in record.Shared) Exercise(set, room2.Vram, shared);
            GD.Print($"CH0 record {index}: {record.Character.Sequences.Count} sequences, {record.Character.Keys.Count} keys, {record.Character.Frames.Count} frames, {record.Character.Parts.Count} parts, {record.CelCount} cels");
        }
        Expect(content.Character(CharacterRecord.Ashley).Character.Sequences.Count == 129, "Ashley's set has 129 sequences");
        Expect(characters.CelSizeMismatch == 0, $"{characters.CelSizeMismatch} character parts do not match their cel's size");
        for (int index = 1; index < CharacterRecord.Count; index++)
            for (int s = 0; s < CharacterRecord.SharedSets; s++)
                Expect(content.Character(index).Shared[s].Parts.Count == content.Character(0).Shared[s].Parts.Count, "every record carries the same shared sets");
        Report("CH0 characters", characters);
        Report("CH0 shared sets (field 7 video memory)", shared);

        var banks = new Tally();
        var perBank = new int[FieldRoom.Banks];
        int rooms = 0;
        var unfilled = new List<string>();
        var map = content.StageMap;
        for (int field = 0; field < map.Count; field++)
        {
            if (!map.IsRoom(field)) continue;
            rooms++;
            try
            {
                var room = map.Room(field);
                for (int bank = 0; bank < FieldRoom.Banks; bank++)
                    if (room.MotionBanks[bank] is { } set) { perBank[bank]++; Exercise(set, room.Vram, banks); }
                _ = room.Vram;
                if (room.UnfilledSlots > 0) unfilled.Add($"{field}:{room.UnfilledSlots}");
            }
            catch (Exception exception) { throw new InvalidOperationException($"field {field}: {exception.Message}", exception); }
        }
        Expect(rooms == 1179, $"STGMAP.BIN holds 1,179 rooms, not {rooms}");
        Expect(content.Room(7).MotionBanks[1]!.Sequences.Count == 149, "field 7's bank 1 has 149 sequences");
        var motion = new ActorMotionBanks(content.Room(7), content.Character(CharacterRecord.Ashley));
        Expect(motion.Resolve(1099).Sequence == 99 && ReferenceEquals(motion.Resolve(1099).Set, content.Room(7).MotionBanks[1]), "motion 1099 is bank 1 sequence 99");
        Expect(ReferenceEquals(motion.Resolve(19008).Set, content.Character(0).Character), "bank 19 is the leader's own set");
        GD.Print($"STGMAP: {rooms} rooms; rooms with bank 0..4: {string.Join(", ", perBank)}; rooms with slots they hold no page for: {string.Join(" ", unfilled)}");
        Report("STGMAP motion banks", banks);
        GD.Print($"elapsed {(DateTime.UtcNow - started).TotalSeconds:F1} s");
    }

    private static void Report(string name, Tally tally)
    {
        GD.Print($"{name}: {tally.Sets} sets, {tally.Sequences} sequences, {tally.Keys} keys, {tally.Frames} frames, {tally.Parts} parts, {tally.Pixels} drawn texels; holding keys not last: {tally.HoldsNotLast}");
        var durations = new List<string>();
        foreach (var (duration, count) in tally.Durations) durations.Add(duration >= 0x8000 ? $"hold+{duration & 0x7FFF}:{count}" : $"{duration}:{count}");
        GD.Print($"  key durations: {string.Join(" ", durations)}");
    }
}
