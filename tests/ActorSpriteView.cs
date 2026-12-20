// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Scenes.Field;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Shows field actors playing motions by number, as the footage of the Withered Ruins entrance shows them: Ashley (her
/// own set, bank 19) standing, walking and running, and a Musketeer of field 7 (the Withered Ruins entrance) (motions 1099 and 1101–1103) standing. Each sprite is
/// drawn 4 times its pixel size. Needs a rendering display (<c>gamescope --backend headless</c>); <c>--capture=DIR</c>
/// saves the screen at set game frames. Arguments: <c>--install-root=</c>. Run with <c>--fixed-fps 60</c>.
/// </summary>
public partial class ActorSpriteView : Node2D
{
    private const int Pixel = 4;
    private string _capture = "";
    private int _frame;
    private readonly List<(ActorSprite Sprite, ActorMotionSource Motion, SpriteMotionClock Clock)> _actors = new();
    private double _time;

    public override void _Ready()
    {
        foreach (string argument in OS.GetCmdlineUserArgs())
            if (argument.StartsWith("--capture=", StringComparison.Ordinal)) _capture = argument["--capture=".Length..];
        var content = GetNode<RetailContent>("/root/RetailContent");
        if (!content.Installed) { GD.PrintErr("ACTOR_SPRITE_VIEW_FAILED: " + content.Failure); GetTree().Quit(1); return; }
        RenderingServer.SetDefaultClearColor(new Color(0.16f, 0.16f, 0.2f));
        var banks = new ActorMotionBanks(content.Room(7), content.Character(CharacterRecord.Ashley));
        // Ashley facing the camera (her sequence 8 blinks), running (26), walking (16, 18); the Musketeer of the ruins
        // standing with his back to the camera (1099, the ruins actor records' motion) and turned step by step towards it
        // (1101–1103; 1101 to 1103 blink).
        Add(banks.Resolve(ActorMotionBanks.CharacterBank * 1000 + 8), 200, 300);
        Add(banks.Resolve(ActorMotionBanks.CharacterBank * 1000 + 26), 440, 300);
        Add(banks.Resolve(1099), 760, 300);
        Add(banks.Resolve(1101), 1000, 300);
        Add(banks.Resolve(ActorMotionBanks.CharacterBank * 1000 + 16), 200, 700);
        Add(banks.Resolve(ActorMotionBanks.CharacterBank * 1000 + 18), 440, 700);
        Add(banks.Resolve(1102), 760, 700);
        Add(banks.Resolve(1103), 1000, 700);
        // The Musketeer's bank by itself, so a sequence can be read: --bank=FIELD --from=N --count=N
        // draws that bank's sequences from N, so the fallen Musketeer's pose can be found among them.
        if (int.TryParse(OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--bank="))?.Substring(7), out int bankField))
        {
            var bank = new ActorMotionBanks(content.Room(bankField), content.Character(CharacterRecord.Ashley));
            int from = int.TryParse(OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--from="))?.Substring(7), out int f) ? f : 0;
            int count = int.TryParse(OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--count="))?.Substring(8), out int c) ? c : 8;
            for (int i = 0; i < count; i++)
            {
                var set = content.Room(bankField).MotionBanks[1];
                if (set is null || from + i >= set.Sequences.Count) break;
                Add(new ActorMotionSource(set, from + i, content.Room(bankField).Vram), 120 + (i % 6) * 180, 200 + (i / 6) * 220);
            }
        }
    }

    private void Add(ActorMotionSource motion, int x, int y)
    {
        var actor = new ActorSprite { Position = new Vector2(x, y), Scale = new Vector2(Pixel, Pixel) };
        AddChild(actor);
        var clock = new SpriteMotionClock(motion.Set, motion.Sequence);
        actor.Show(motion.Set, motion.Pictures, clock.Frame, false);
        _actors.Add((actor, motion, clock));
        GD.Print($"actor at ({x},{y}): sequence {motion.Sequence}, {motion.Set.Sequences[motion.Sequence].KeyCount} keys");
    }

    public override void _Process(double delta)
    {
        _frame++;
        // The view owns the clocks, as the field's actor layer does: one Advance per 30 Hz game frame.
        for (_time += delta; _time >= 1.0 / 30; _time -= 1.0 / 30)
            foreach (var (sprite, motion, clock) in _actors) { clock.Advance(); sprite.Show(motion.Set, motion.Pictures, clock.Frame, false); }
        if (_frame is 2 or 30 or 64 or 66 or 68 or 70 or 72 or 74 or 76 or 78 or 120 or 200) Capture($"actors_{_frame:D3}");
        if (_frame == 1) foreach (var actor in _actors) if (actor.Clock.Frame is null) GD.PrintErr("an actor shows a blank key at its start");
        if (_frame >= 220) { GD.Print("ACTOR_SPRITE_VIEW_DONE"); GetTree().Quit(0); }
    }

    private void Capture(string name)
    {
        if (_capture.Length == 0) return;
        System.IO.Directory.CreateDirectory(_capture);
        var image = GetViewport().GetTexture().GetImage();
        if (GetViewport().UseHdr2D)
        {
            image.Convert(Image.Format.Rgbaf);
            for (int y = 0; y < image.GetHeight(); y++)
                for (int x = 0; x < image.GetWidth(); x++) image.SetPixel(x, y, image.GetPixel(x, y).LinearToSrgb());
        }
        image.Convert(Image.Format.Rgba8);
        image.SavePng(System.IO.Path.Combine(_capture, name + ".png"));
    }
}
