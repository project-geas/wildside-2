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
}
