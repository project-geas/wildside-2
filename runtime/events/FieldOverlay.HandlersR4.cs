// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition R4 task handlers for launchers other partitions bound. Each was established by reading the handler's code
/// (the user's allowed last resort) and is written independently; it reads only the state its launcher's owner
/// defines.
/// </summary>
public sealed partial class FieldOverlay
{
    /// <summary>
    /// The handler of colour_fade (<see cref="StartScaledColourFade"/>; 9 slots). For each of the five entries in use:
    /// once its counter reaches its frames the actor's model colour (<see cref="FieldActor.ModelRed"/>…, or the field
    /// colour for actor -1) becomes the target and the entry is freed; before that each channel becomes
    /// <c>(step × counter + start) &gt;&gt; 7</c> (its low byte) and the counter goes up by one. On a frame where no
    /// entry was still fading (one that finishes does not count) the task ends and the started flag clears.
    /// </summary>
    [FieldTaskHandler("actor.colour_fade_scaled", 0x563d6948efcaf6c1ul)]
    internal bool ScaledColourFadeHandler(FieldWorld world, int record)
    {
        bool fading = false;
        foreach (var fade in ScaledColourFades)
        {
            if (fade.Actor == -2) continue;
            byte red, green, blue;
            if (fade.Counter >= fade.Frames)
            {
                (red, green, blue) = (fade.TargetRed, fade.TargetGreen, fade.TargetBlue);
                Paint(fade.Actor, red, green, blue);
                fade.Actor = -2;
                continue;
            }
            red = (byte)((fade.StepRed * fade.Counter + fade.Red) >> 7);
            green = (byte)((fade.StepGreen * fade.Counter + fade.Green) >> 7);
            blue = (byte)((fade.StepBlue * fade.Counter + fade.Blue) >> 7);
            Paint(fade.Actor, red, green, blue);
            fade.Counter++;
            fading = true;
        }
        if (fading) return true;
        ScaledFadeStarted = 0;
        return false;

        void Paint(int actor, byte red, byte green, byte blue)
        {
            if (actor == -1) { world.FieldRed = red; world.FieldGreen = green; world.FieldBlue = blue; return; }
            var body = world.Actor(EventActor.WithId(actor));
            body.ModelRed = red; body.ModelGreen = green; body.ModelBlue = blue;
        }
    }

    /// <summary>
    /// The handler of C0124's task (<see cref="StartSlot124Task"/>; 8 slots), a wavering picture. On its first frame
    /// (<see cref="Slot124Word0"/> 0) it sets that word and copies the displayed 320 × 224 picture (the frame buffer at
    /// VRAM y 0, or 224 when <see cref="FieldWorld.HandlerPhase"/> is not 0) to VRAM (<see cref="Slot124A"/>,
    /// <see cref="Slot124B"/>) (<see cref="PictureCopy"/>). Every frame it then clamps the strength
    /// (<see cref="Slot124Word2"/>) to 0..4096, takes a width <c>w = (15 × strength + 4096) &gt;&gt; 12</c> (1..16) and
    /// draws the captured picture back with each of its 224 lines shifted by <c>rand % w - w / 2</c> pixels (the game's
    /// generator, which is not reproduced: <see cref="FieldWorld.NextRandom"/> stands in) over a black backdrop
    /// (<see cref="ShiftedPicture"/>); then the strength grows by 96. The task runs until it is stopped.
    /// </summary>
    [FieldTaskHandler("display.waver", 0x5c933211b357f921ul)]
    internal bool WaverHandler(FieldWorld world, int record)
    {
        if (Slot124Word0 == 0)
        {
            Slot124Word0 = 1;
            Draws.Add(new PictureCopy((short)(world.HandlerPhase != 0 ? 224 : 0), Slot124A, Slot124B));
        }
        Slot124Word2 = (short)Math.Clamp((int)Slot124Word2, 0, 4096);
        int width = (Slot124Word2 * 15 + 4096) >> 12;
        var offsets = new sbyte[ShiftedPicture.Lines];
        for (int line = 0; line < offsets.Length; line++) offsets[line] = (sbyte)(world.NextRandom(32768) % width - width / 2);
        Draws.Add(new ShiftedPicture(Slot124A, Slot124B, offsets));
        Slot124Word2 += 96;
        return true;
    }
}

/// <summary>
/// The displayed field picture copied into video memory: the 320 × 224 rectangle at VRAM (0, <paramref name="SourceY"/>)
/// (the frame buffer on show) moves to (<paramref name="ToX"/>, <paramref name="ToY"/>), and the handler waits for the
/// GPU, so the copy is complete before anything of this frame is drawn. The retail handler calls the executable's
/// image move (service-table entry 0xA4) and then its draw sync (entry 0x40).
/// </summary>
public sealed record PictureCopy(short SourceY, short ToX, short ToY) : TaskDraw;

/// <summary>
/// A picture held in video memory at (<paramref name="VramX"/>, <paramref name="VramY"/>) drawn back over the field
/// line by line: line n (0..223) is two opaque quads with raw texels of 15-bit direct colour, one 256 pixels wide from
/// texture page x <c>(VramX &gt;&gt; 6 &amp; 15) × 64</c> and one 64 wide from page <c>((VramX + 256) &gt;&gt; 6 &amp; 15) × 64</c>,
/// both at page y <c>VramY &amp; 256</c> and texel row n, placed at x <c>Offsets[n]</c> and <c>Offsets[n] + 256</c> and
/// y n of the picture. Under them (linked after them into the same ordering-table entry 1, so drawn first) is a black
/// opaque 320 × 224 rectangle. The retail handler adds the draw environment's offset (the block at service-table entry
/// 0x68, +0x08 and +0x0A) to every position; here positions are in picture pixels.
/// </summary>
public sealed record ShiftedPicture(short VramX, short VramY, sbyte[] Offsets) : TaskDraw
{
    public const int Lines = 224;
}
