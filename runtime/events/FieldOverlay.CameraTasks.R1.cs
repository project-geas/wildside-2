// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-R1 camera task handlers (fingerprints that are 1 mod 5). Each was established by reading the handler's
/// code in the installed slots (the user's allowed last resort) and is written independently; it reads the state its
/// launcher fills, which has one owner elsewhere.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- actor.sequence (C0056) camera sequence ------------------------------------------------------------------------

    /// <summary>
    /// The handler of actor.sequence (<see cref="SequenceActorTask"/>), 36 slots: a scripted camera move around
    /// <see cref="SequenceActor"/>, chosen by <see cref="SequenceMode"/> (1 to 4; any other mode does nothing and the
    /// task runs on). <see cref="SequenceCounterA"/> is the phase and <see cref="SequenceCounterB"/> the phase's frame
    /// counter or its blend t (0..4096). The data (<see cref="SequenceData"/>, a script address) holds s16 values: the
    /// focus offsets (script units) at +0, +2, +4, the angles (pitch, yaw, distance) at +8, +10, +12, the end angles at
    /// +16, +18, +20 and a 32-bit rise at +24. Every frame of a phase calls cam_focus_actor(actor, 0, …) and
    /// cam_set_angles(…, 0) (the slot's own copies, bound as <see cref="FieldWorld.FocusCamera"/> and
    /// <see cref="FieldCamera.SetAngles"/>):
    /// <list type="bullet">
    /// <item>mode 1: hold the start for 121 frames; then t rises by 32 a frame, the focus y is offset by t·rise/4096,
    /// pitch and distance blend to their ends and the yaw turns by 9t/8;</item>
    /// <item>mode 2: hold for 61 frames; then t rises by 64 and the focus y is offset by -t·rise/4096 (angles not set);
    /// then 81 frames with no call; then t rises by 64 again and the three angles blend from start to end (focus not
    /// set);</item>
    /// <item>mode 3: hold for 181 frames; then t rises by 64, the focus y rises by t·rise/4096, pitch and distance blend
    /// and the yaw turns by t/8;</item>
    /// <item>mode 4: four held shots of 81, 61, 61 and 31 frames, shot k with its focus at +16k and angles at +16k + 8;
    /// then t rises by 128 from the fourth shot: focus y offset by t·(32-bit at +72)/4096 and the angles blend to
    /// +64, +66, +68.</item>
    /// </list>
    /// A blend whose t reaches 4096 advances the phase and, except mode 2's focus rise, ends the task. A held phase counts its frame after the calls
    /// and advances when the count reaches the length (the counter is then cleared). Blends are
    /// ((4096 - t)·start + t·end) / 4096 with an arithmetic shift, products taken in 32 bits.
    /// </summary>
    [FieldTaskHandler("camera.sequence", 0xe846945056ac6b1aul)]
    internal bool CameraSequenceHandler(FieldWorld world, int record)
    {
        var slot = RunningSlot ?? throw new InvalidOperationException("the camera sequence handler runs outside RunTasks");
        short D(int byteOffset) => DataHalfOf(slot, SequenceData, byteOffset / 2);
        int Word(int byteOffset) => (ushort)D(byteOffset) | D(byteOffset + 2) << 16;
        void Focus(int at, int dy = 0) => world.FocusCamera(SequenceActor, 0, D(at), D(at + 2) + dy, D(at + 4));
        void Angles(int at) => world.Camera.SetAngles(D(at), D(at + 2), D(at + 4), 0);
        int Blend(int start, int end, int t) => ((4096 - t) * D(start) + t * D(end)) >> 12;
        bool Hold(int length)
        {
            SequenceCounterB++;
            if (SequenceCounterB < length) return false;
            SequenceCounterB = 0; SequenceCounterA++;
            return false;
        }
        int Rise(int step) => SequenceCounterB = (short)Math.Clamp((int)(short)(SequenceCounterB + step), 0, 4096);
        bool Finish()
        {
            if (SequenceCounterB != 4096) return false;
            SequenceCounterB = 0; SequenceCounterA++;
            return true;
        }

        bool done = false;
        switch (SequenceMode)
        {
            case 1:
                if (SequenceCounterA == 0) { Focus(0); Angles(8); Hold(121); }
                else if (SequenceCounterA == 1)
                {
                    int t = Rise(32);
                    Focus(0, t * Word(24) >> 12);
                    world.Camera.SetAngles(Blend(8, 16, t), D(10) + (9 * t >> 3), Blend(12, 20, t), 0);
                    done = Finish();
                }
                break;
            case 2:
                if (SequenceCounterA == 0) { Focus(0); Angles(8); Hold(61); }
                else if (SequenceCounterA == 1) { int t = Rise(64); Focus(0, -(t * Word(24) >> 12)); Finish(); }
                else if (SequenceCounterA == 2) Hold(81);
                else if (SequenceCounterA == 3)
                {
                    int t = Rise(64);
                    world.Camera.SetAngles(Blend(8, 16, t), Blend(10, 18, t), Blend(12, 20, t), 0);
                    done = Finish();
                }
                break;
            case 3:
                if (SequenceCounterA == 0) { Focus(0); Angles(8); Hold(181); }
                else if (SequenceCounterA == 1)
                {
                    int t = Rise(64);
                    Focus(0, t * Word(24) >> 12);
                    world.Camera.SetAngles(Blend(8, 16, t), D(10) + (t >> 3), Blend(12, 20, t), 0);
                    done = Finish();
                }
                break;
            case 4:
                switch (SequenceCounterA)
                {
                    case 0: Focus(0); Angles(8); Hold(81); break;
                    case 1: Focus(16); Angles(24); Hold(61); break;
                    case 2: Focus(32); Angles(40); Hold(61); break;
                    case 3: Focus(48); Angles(56); Hold(31); break;
                    case 4:
                        int t = Rise(128);
                        Focus(48, t * Word(72) >> 12);
                        world.Camera.SetAngles(Blend(56, 64, t), Blend(58, 66, t), Blend(60, 68, t), 0);
                        done = Finish();
                        break;
                }
                break;
        }
        return !done;
    }
}
