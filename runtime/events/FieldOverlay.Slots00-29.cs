// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Slot-specific launchers, handlers and overlay state of slots 0 to 29, in slot order. Each was established by
/// reading the routine's code (the user's allowed last resort) and is written independently; overlay addresses are the
/// slot's own, for cross-reference.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- slot 2's task 8 ----------------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 2's globals for task 8: 0x80153544 (<see cref="Slot2Value"/>), the script addresses 0x8015353C
    /// (<see cref="Slot2Address353C"/>) and 0x80153538 (<see cref="Slot2Address3538"/>), 0x80154168 (<see cref="Slot2Period"/>), 0x80153748 (<see cref="Slot2Scale"/>, the sixth argument
    /// shifted left by 8), 0x8015415C (<see cref="Slot2Step"/>) and the cleared words 0x80154164, 0x801541C4 and
    /// 0x80153540.
    /// </summary>
    public int Slot2Value, Slot2Address353C, Slot2Address3538, Slot2Period, Slot2Scale, Slot2Step, Slot2Word4164, Slot2Word41C4, Slot2Word3540;

    /// <summary>
    /// Slot 2's launcher 0x166845c98c73f513 (1 site: 8, 32, two script addresses, 192, 4): the first free record (no
    /// check that the task runs) takes the id, and the globals take the value, the two script addresses, the period, the scale <c>sixth &lt;&lt; 8</c>, the step <c>scale / (2048 / period)</c> (C
    /// divisions) and three zeros. No free record: nothing.
    /// </summary>
    public void StartSlot2Task(int task, int value, int addressA, int addressB, int period, int sixth)
    {
        if (StartTask(task) < 0) return;
        int scale = sixth << 8;
        Slot2Value = value; Slot2Address353C = addressA; Slot2Address3538 = addressB; Slot2Period = period; Slot2Scale = scale;
        Slot2Step = scale / (2048 / period);
        Slot2Word4164 = 0; Slot2Word41C4 = 0; Slot2Word3540 = 0;
    }

    /// <summary>
    /// Slot 2's task 8 (0x6ebbca84fa30a610), read from its code (the user's allowed last resort): the actor
    /// <see cref="Slot2Value"/> names jumps from the point at script address <see cref="Slot2Address353C"/> to the one at
    /// <see cref="Slot2Address3538"/> (three s16 each, whole units). With t = <see cref="Slot2Word4164"/> (0..4096) its
    /// position becomes ((4096 − t) · from + t · to) / 4096 (toward zero) in each axis; then the rise
    /// <see cref="Slot2Word41C4"/> moves by the scale <see cref="Slot2Scale"/> (down before the top, up after it: word
    /// <see cref="Slot2Word3540"/>), the scale by <see cref="Slot2Step"/> the same way, and the actor's y by the rise;
    /// t grows by the period and the actor's flags +0x50 take bit 0x200. When t first reaches 2048 it stays there, the
    /// scale clears and the top is passed. Past 4096 var[0] = 0, the task ends, the bit clears and actor 32 is made
    /// inactive (its +0x1E = 0, routine 0x8014F44C).
    /// </summary>
    [FieldTaskHandler("slot2.jump", 0x6ebbca84fa30a610ul)]
    internal bool Slot2Jump(FieldWorld world, int record)
    {
        var actor = world.Actor(Slot2Value);
        short Point(int address, int axis) => (short)(SlotByte(address + 2 * axis) | SlotByte(address + 2 * axis + 1) << 8);
        int t = Slot2Word4164;
        int Mix(int axis) => ((4096 - t) * Point(Slot2Address353C, axis) + t * Point(Slot2Address3538, axis)) / 4096 << 8;
        actor.Position.Set(Mix(0), Mix(1), Mix(2));
        Slot2Word41C4 = Slot2Word3540 == 0 ? Slot2Word41C4 - Slot2Scale : Slot2Word41C4 + Slot2Scale;
        Slot2Scale = Slot2Word3540 == 0 ? Slot2Scale - Slot2Step : Slot2Scale + Slot2Step;
        actor.Position.Y += Slot2Word41C4;
        Slot2Word4164 += Slot2Period;
        actor.Flags50 |= 0x200;
        if (Slot2Word4164 >= 0x800 && Slot2Word3540 == 0) { Slot2Word4164 = 0x800; Slot2Scale = 0; Slot2Word3540 = 1; }
        if (Slot2Word4164 <= 0x1000) return true;
        world.Variables[0] = 0;
        Tasks[record] = 0;
        actor.Flags50 &= unchecked((ushort)~0x200);
        world.Actor(32).Word1E = 0;
        return false;
    }

    // ---- slot 2's task 3 ----------------------------------------------------------------------------------------------

    /// <summary>Slot 2's frame count for task 3 (its global 0x80153478).</summary>
    public int Slot2DriftCount;

    /// <summary>
    /// Slot 2's task 3 (0xe7e8780db2eec4b9), read from its code (the user's allowed last resort): while the count is
    /// below 28, actor 23 moves by (count · 160) / 14 (24.8 units, truncated) along x and along z; the count goes back to
    /// 0 at 35 and then counts up, every frame. The task never ends itself.
    /// </summary>
    [FieldTaskHandler("slot2.actor23_drift", 0xe7e8780db2eec4b9ul)]
    internal bool Slot2Actor23Drift(FieldWorld world, int record)
    {
        if (Slot2DriftCount < 28)
        {
            int step = Slot2DriftCount * 160 / 14;
            var actor = world.Actor(23);
            actor.Position.X += step; actor.Position.Z += step;
        }
        if (Slot2DriftCount == 35) Slot2DriftCount = 0;
        Slot2DriftCount++;
        return true;
    }

    /// <summary>
    /// Slot 2's task 4 (0xf6d1eacf1199aa34), read from its code: the camera's distance target (+0x04) comes one closer
    /// each frame, and once it is below 448 the task ends.
    /// </summary>
    [FieldTaskHandler("slot2.camera_closer", 0xf6d1eacf1199aa34ul)]
    internal bool Slot2CameraCloser(FieldWorld world, int record)
    {
        world.Camera.DistanceTarget--;
        if (world.Camera.DistanceTarget >= 448) return true;
        Tasks[record] = 0;
        return false;
    }

    /// <summary>Slot 2's bytes 0x80154158..0x80154161 that its glow start sets (0x158, 0x159, 0x160 cleared; 0x161 its argument).</summary>
    public byte Slot2Glow158, Slot2Glow159, Slot2Glow160, Slot2Glow161;

    /// <summary>
    /// Slot 2's glow start(task, b), 1 site (+0x0273B), read from its routine (0x8014E678, the user's allowed last
    /// resort): the first free record starts the task (none free: nothing), byte 0x80154161 = b, bytes 0x158, 0x159 and
    /// 0x160 clear, and the field colour (<see cref="FieldWorld.FieldRed"/>…, field state +0x29..+0x2B) becomes black.
    /// </summary>
    public void StartSlot2Glow(FieldWorld world, int task, int b)
    {
        if (StartTask(task) < 0) return;
        Slot2Glow161 = (byte)b; Slot2Glow158 = 0; Slot2Glow160 = 0; Slot2Glow159 = 0;
        world.FieldRed = 0; world.FieldGreen = Slot2Glow160; world.FieldBlue = Slot2Glow159;
    }

    /// <summary>
    /// Slot 2's task 9 (0x3ee974d314e8fa47), read from its code: the field colour takes bytes 0x158, 0x160 and 0x159
    /// (red, green, blue), then each grows by byte 0x161 and is held within 1..128 (0 becomes 1); once red reaches 128
    /// the task ends. The field brightens from black to neutral.
    /// </summary>
    [FieldTaskHandler("slot2.glow", 0x3ee974d314e8fa47ul)]
    internal bool Slot2GlowHandler(FieldWorld world, int record)
    {
        world.FieldRed = Slot2Glow158; world.FieldGreen = Slot2Glow160; world.FieldBlue = Slot2Glow159;
        static byte Held(int v) => (byte)(((byte)v) == 0 ? 1 : (byte)v > 128 ? 128 : (byte)v);
        Slot2Glow158 = Held(Slot2Glow158 + Slot2Glow161);
        Slot2Glow160 = Held(Slot2Glow160 + Slot2Glow161);
        Slot2Glow159 = Held(Slot2Glow159 + Slot2Glow161);
        if (Slot2Glow158 != 128) return true;
        Tasks[record] = 0;
        return false;
    }

    /// <summary>Slot 2's palette words that its palette start sets: 0x801541C0, 0x801541C8, 0x80153950 and 0x80153954.</summary>
    public int Slot2Palette1C0, Slot2Palette1C8, Slot2Palette950, Slot2Palette954;

    /// <summary>The colour rows slot 2's palette start backs up (479..495, x 0..255) and where to (448 on).</summary>
    public const int Slot2PaletteLine = 479, Slot2PaletteBackup = 448, Slot2PaletteLines = 17;

    /// <summary>
    /// Slot 2's palette start(task, a, b, c), 1 site (+0x030EF), read from its routine (0x8014EA00, the user's allowed
    /// last resort): the first free record starts the task, the words take a, b and c and 0x80153954 clears, and colour
    /// rows 479..495 (x 0..255) are copied one row at a time, through a buffer, to rows 448..464; the caller applies that
    /// copy (the returned edit). No free record: nothing (null).
    /// </summary>
    public ClutEdit? StartSlot2Palette(int task, int a, int b, int c)
    {
        if (StartTask(task) < 0) return null;
        Slot2Palette1C0 = a; Slot2Palette1C8 = b; Slot2Palette950 = c; Slot2Palette954 = 0;
        return new ClutEdit(0, Slot2PaletteBackup, 256, Slot2PaletteLines, ClutOperation.CopyRows, SourceY: Slot2PaletteLine);
    }

    /// <summary>
    /// Slot 2's task 10 (0x007b1bc2dad34aa9), read from its code: the level (0x80153954) grows by the step (c, 0x80153950);
    /// at 4096 or more it stays 4096, var[0] = 0 and the task ends after this frame. Colour rows 479..495 then become the
    /// backed-up rows (448 on) blended toward hue a and saturation b by the level (<see cref="ClutOperation.BlendToHue"/>;
    /// the routine's colour conversion is the slot's own copy of the one slot 23's flash uses).
    /// </summary>
    [FieldTaskHandler("slot2.palette_blend", 0x007b1bc2dad34aa9ul)]
    internal bool Slot2PaletteBlend(FieldWorld world, int record)
    {
        Slot2Palette954 += Slot2Palette950;
        bool done = Slot2Palette954 >= 0x1000;
        if (done) { Slot2Palette954 = 0x1000; world.Variables[0] = 0; Tasks[record] = 0; }
        Draws.Add(new TaskClutEdit(new ClutEdit(0, Slot2PaletteLine, 256, Slot2PaletteLines, ClutOperation.BlendToHue, SourceY: Slot2PaletteBackup,
            Hue: Slot2Palette1C0, Saturation: Slot2Palette1C8, Level: Slot2Palette954)));
        return !done;
    }

    /// <summary>Slot 2's curtain count (its global 0x8015347C).</summary>
    public int Slot2CurtainCount;

    /// <summary>
    /// Slot 2's task 12 (0xafaf17c3803bbc87), read from its code (the user's allowed last resort): a curtain closes from
    /// both sides of the 320 × 224 picture. With w = count · 160 / 4096 (toward zero), each side is an opaque flat quad
    /// in (1, 1, 1) (GP0 0x29: x −16 to w − 16 on the left, 336 − w to 336 on the right) and a 16-pixel gouraud edge
    /// beside it (GP0 0x3A) from white at the panel to black inward, subtracted (draw mode 0xE1000240, blend rule 2), so
    /// the edge darkens softly. The count grows by 32 a frame; past 4096 var[0] = 0, past 4128 the task ends.
    /// </summary>
    [FieldTaskHandler("slot2.curtain", 0xafaf17c3803bbc87ul)]
    internal bool Slot2Curtain(FieldWorld world, int record)
    {
        int w = Slot2CurtainCount * 160 / 4096;
        var dark = new ScreenColor(1, 1, 1);
        var white = new ScreenColor(255, 255, 255);
        var black = new ScreenColor(0, 0, 0);
        ScreenVertex V(int x, int y, ScreenColor c) => new((short)x, (short)y, c);
        Draws.Add(new ScreenColourQuad(V(-16, 0, dark), V(w - 16, 0, dark), V(-16, 224, dark), V(w - 16, 224, dark), null));
        Draws.Add(new ScreenColourQuad(V(w - 16, 0, white), V(w, 0, black), V(w - 16, 224, white), V(w, 224, black), ScreenBlend.Subtract));
        Draws.Add(new ScreenColourQuad(V(336, 0, dark), V(336 - w, 0, dark), V(336, 224, dark), V(336 - w, 224, dark), null));
        Draws.Add(new ScreenColourQuad(V(336 - w, 0, white), V(320 - w, 0, black), V(336 - w, 224, white), V(320 - w, 224, black), ScreenBlend.Subtract));
        Slot2CurtainCount += 32;
        if (Slot2CurtainCount > 4096) world.Variables[0] = 0;
        if (Slot2CurtainCount <= 4128) return true;
        Tasks[record] = 0;
        return false;
    }

    // ---- slot 2's particles round actor 23 ---------------------------------------------------------------------------

    /// <summary>
    /// Slot 2's 128 particles round actor 23 (16 bytes each at 0x80153958): x, y, z (whole units), a state (+6), a
    /// random 1 or 2 (+8), 4 (+0x0A), 0 (+0x0C) and 1 (+0x0E).
    /// </summary>
    public readonly short[,] Slot2Particles = new short[128, 8];

    /// <summary>
    /// Slot 2's particle start(task), 1 site (+0x01C30, as Brad wakes at T'Bok), read from its routine (0x8014D46C, the
    /// user's allowed last resort): the first free record starts the task, then each of the 128 particles takes actor
    /// 23's height and, with k = r % 24 of a draw, x = x23 + k + (r % 8 − 16) and z = z23 + k + (r % 8 + 12) for odd
    /// ones, x = x23 + k − 4 + r % 8 and z = z23 + k + r % 8 for even ones (fresh draws each; whole units, rounded
    /// toward zero), state 1, 1 + r % 2, 4, 0 and 1. The game's random sequence is not reproduced
    /// (<see cref="FieldWorld.NextRandom"/>). With no free record it does nothing.
    /// </summary>
    public void StartSlot2Particles(FieldWorld world, int task)
    {
        if (StartTask(task) < 0) return;
        var actor = world.Actor(23).Position;
        int ax = actor.X / 256, ay = actor.Y / 256, az = actor.Z / 256;
        int Draw() => world.NextRandom(32768);
        for (int i = 0; i < 128; i++)
        {
            Slot2Particles[i, 1] = (short)ay;
            int k = Draw() % 24;
            if ((i & 1) != 0)
            {
                Slot2Particles[i, 0] = (short)(ax + k + Draw() % 8 - 16);
                Slot2Particles[i, 2] = (short)(az + k + Draw() % 8 + 12);
            }
            else
            {
                Slot2Particles[i, 0] = (short)(ax + k - 4 + Draw() % 8);
                Slot2Particles[i, 2] = (short)(az + k + Draw() % 8);
            }
            Slot2Particles[i, 3] = 1;
            Slot2Particles[i, 4] = (short)(Draw() % 2 + 1);
            Slot2Particles[i, 5] = 4; Slot2Particles[i, 6] = 0; Slot2Particles[i, 7] = 1;
        }
    }

    /// <summary>
    /// Slot 2's task 2 (0xaf8b47d6807af768), read from its code: each live particle (state not 0) is a gouraud
    /// semi-transparent line (GP0 0x52, under draw mode 0xE1000200: <see cref="ScreenBlend.Average"/>) from its point in
    /// (0x7F, 0xC8, 0xFF) to its length (+0x0C) above it in (0x3F, 0x64, 0x7F); then the length grows by the particle's
    /// speed (+8) while +0x0E is set, else shrinks by it; at 0 the particle goes out, and past its peak (+0x0A) +0x0E
    /// clears. With no particle left the task ends.
    /// </summary>
    [FieldTaskHandler("slot2.particle_lines", 0xaf8b47d6807af768ul)]
    internal bool Slot2ParticleLines(FieldWorld world, int record)
    {
        int live = 0;
        var bright = new ScreenColor(0x7F, 0xC8, 0xFF);
        var dim = new ScreenColor(0x3F, 0x64, 0x7F);
        for (int i = 0; i < 128; i++)
        {
            if (Slot2Particles[i, 3] == 0) continue;
            var at = new TaskPoint(Slot2Particles[i, 0], Slot2Particles[i, 1], Slot2Particles[i, 2]);
            Draws.Add(new TaskWorldLine(new(at, bright), new(at with { Y = (short)(at.Y - Slot2Particles[i, 6]) }, dim), ScreenBlend.Average));
            Slot2Particles[i, 6] = (short)(Slot2Particles[i, 7] != 0 ? Slot2Particles[i, 6] + Slot2Particles[i, 4] : Slot2Particles[i, 6] - Slot2Particles[i, 4]);
            if (Slot2Particles[i, 6] == 0) Slot2Particles[i, 3] = 0;
            if (Slot2Particles[i, 5] < Slot2Particles[i, 6]) Slot2Particles[i, 7] = 0;
            live++;
        }
        if (live > 0) return true;
        Tasks[record] = 0;
        return false;
    }

    // ---- slot 2 and 27 data channels -------------------------------------------------------------------------------------

    /// <summary>
    /// One of the four channels (16 bytes each; slot 2: 0x80154818) the channel launcher fills for slot 2's task 13
    /// (<see cref="Slot2Channels"/>) and slot 27's task 22: three words that all take a script data address (+0x00 the
    /// start, +0x04 the read position, +0x08 a mark), byte +0x0C a repeat count, byte +0x0D a wait count, and +0x0E, 1
    /// while the channel is in use.
    /// </summary>
    public sealed class DataChannel
    {
        public int Word0, Word4, Word8;
        public byte Byte12, Byte13;
        public short Live;
    }

    public readonly DataChannel[] DataChannels = [new(), new(), new(), new()];

    /// <summary>
    /// The channel launcher (0x491056a578e596f3; 4 sites in slots 2 and 27): unless the task runs, it starts in the first
    /// free record and then (only then) every channel's +0x0E clears. Channel <paramref name="channel"/> (any number:
    /// retail indexes past the four without a check, which faults here) then, for a non-zero script data address
    /// (expression 0x15, kept as its u16 value), takes it in its three words with +0x0C and +0x0D = 0 and +0x0E = 1;
    /// address 0 only clears its +0x0E.
    /// </summary>
    public void SetDataChannel(int task, int channel, int address)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var each in DataChannels) each.Live = 0;
        if (channel < 0 || channel >= DataChannels.Length)
            throw new InvalidOperationException($"data channel {channel} lies outside the four");
        var target = DataChannels[channel];
        if (address == 0) { target.Live = 0; return; }
        target.Live = 1; target.Word8 = target.Word4 = target.Word0 = address; target.Byte13 = 0; target.Byte12 = 0;
    }

    /// <summary>
    /// Slot 2's task 13 (0x07ccfb0eeb8eca73), read from its code (the user's allowed last resort): each frame, for each
    /// channel in turn while it is in use, the byte at its read position (a script data address, read from the slot
    /// image) is acted on:
    /// <list type="bullet">
    /// <item>0x7B n: waits: once the wait count equals n it clears and the position moves 2 on (that frame ends there);
    /// otherwise the count goes up.</item>
    /// <item>0x7C: the position and the mark go back to the start, and reading goes on.</item>
    /// <item>0x7D n: repeats: once the repeat count equals n it clears, the position moves 2 on and the mark follows it;
    /// otherwise the count goes up and the position goes back to the mark; reading goes on.</item>
    /// <item>0x7E: the channel's start becomes 0 and var[0] = 0.</item>
    /// <item>0x7F: the position goes back to the start, the repeat count goes up, and reading goes on.</item>
    /// <item>Any other byte goes to byte n of the service block (<see cref="FieldWorld.ServiceBytes7C"/>) and the
    /// position moves 1 on.</item>
    /// </list>
    /// A channel whose start is 0 goes out. After each channel, while none so far is in use, the task's record clears and
    /// var[0] = 0 (so a free first channel ends the task, as the code does).
    /// </summary>
    [FieldTaskHandler("slot2.channels", 0x07ccfb0eeb8eca73ul)]
    internal bool Slot2Channels(FieldWorld world, int record)
    {
        int live = 0;
        for (int n = 0; n < DataChannels.Length; n++)
        {
            var channel = DataChannels[n];
            if (channel.Live != 0)
            {
                live++;
                for (int guard = 0; guard < 4096 && channel.Word0 != 0; guard++)
                {
                    byte b = SlotByte(channel.Word4);
                    if (b == 0x7B)
                    {
                        if ((sbyte)SlotByte(channel.Word4 + 1) == (sbyte)channel.Byte13) { channel.Byte13 = 0; channel.Word4 += 2; }
                        else channel.Byte13++;
                        break;
                    }
                    if (b == 0x7C) { channel.Word8 = channel.Word4 = channel.Word0; continue; }
                    if (b == 0x7D)
                    {
                        if ((sbyte)SlotByte(channel.Word4 + 1) == (sbyte)channel.Byte12) { channel.Byte12 = 0; channel.Word4 += 2; channel.Word8 = channel.Word4; }
                        else { channel.Byte12++; channel.Word4 = channel.Word8; }
                        continue;
                    }
                    if (b == 0x7E) { channel.Word0 = 0; world.Variables[0] = 0; break; }
                    if (b == 0x7F) { channel.Word4 = channel.Word0; channel.Byte12++; continue; }
                    world.ServiceBytes7C[n] = b;
                    channel.Word4++;
                    break;
                }
                if (channel.Word0 == 0) channel.Live = 0;
            }
            if (live == 0) { Tasks[record] = 0; world.Variables[0] = 0; }
        }
        return Tasks[record] != 0;
    }

    /// <summary>The slot image's byte at a script data address (u16 as the scripts give it, an offset in the slot), set by the field scene with the slot.</summary>
    internal Func<int, byte> SlotByte = _ => throw new InvalidOperationException("the slot image is not attached to the overlay");

    // ---- slot 3's task 18 -----------------------------------------------------------------------------------------------

    /// <summary>Slot 3's four words 0x80157594..0x801575A0, which the task 18 launcher clears.</summary>
    public readonly int[] Slot3Words = new int[4];
    /// <summary>Slot 3's halfwords 0x80157520..0x80157526, which the task 18 launcher sets to 0, 500, 1500 and 1000.</summary>
    public readonly short[] Slot3Halves = new short[4];

    /// <summary>
    /// Slot 3's launcher 0x43c08f200c819218 (2 sites, task 18): stops the task if it runs; otherwise starts it in the
    /// first free record, clears <see cref="Slot3Words"/>, sets <see cref="Slot3Halves"/> to 0, 500, 1500, 1000 and the
    /// record's +0x0C to 0. With no record free retail writes that last halfword past the table, which is not modelled.
    /// </summary>
    public void ToggleSlot3Task(int task)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        Array.Clear(Slot3Words);
        Slot3Halves[0] = 0; Slot3Halves[1] = 500; Slot3Halves[2] = 1500; Slot3Halves[3] = 1000;
        if (record >= 0) RecordWords[record, 6] = 0;
    }

    // ---- slot 3's level ramp ---------------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 3's task 14 globals (0x801574B8): the record the launcher started (+0x00, s16), a level (+0x04; 0x1FE00 is
    /// 255 in 1/512ths), its step per frame (+0x08) and a frame count (+0x0C, s16). The handler is bound elsewhere.
    /// </summary>
    public short RampRecord, RampHold;
    public int RampLevel, RampStep;

    /// <summary>
    /// The slot 3 ramp launcher (0x7e313eb3fd6c696e; 8 sites, task 14): stops the task when it runs. Otherwise it starts
    /// it in the first free record (storing the record's index in <see cref="RampRecord"/>); with no free record retail
    /// writes the record words past the table, which is not modelled. <see cref="RampLevel"/> = 0x1FE00 when
    /// <paramref name="rising"/> is 0, else 0; <see cref="RampStep"/> = 0x1FE00 / (s16)<paramref name="frames"/>
    /// (frames 0, which a script passes, gives the hardware's quotient -1). A hold of -1 (as 16 bits) stores
    /// <see cref="RampHold"/> = frames and record +0x04 = 0; another stores the hold and +0x04 = frames - hold. Then
    /// +0x06 = frames and +0x08 = rising.
    /// </summary>
    public void ToggleRamp(int task, int rising, int frames, int hold)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = 0; return; }
        record = StartTask(task);
        if (record >= 0) RampRecord = (short)record;
        RampLevel = rising == 0 ? 0x1FE00 : 0;
        RampStep = (short)frames == 0 ? -1 : 0x1FE00 / (short)frames;
        int start;
        if ((short)hold == -1) { RampHold = (short)frames; start = 0; }
        else { RampHold = (short)hold; start = frames - hold; }
        if (record < 0) return;
        RecordWords[record, 2] = (short)start; RecordWords[record, 3] = (short)frames; RecordWords[record, 4] = (short)rising;
    }


    /// <summary>
    /// The slot 3 ramp handler (0x801537D8; fingerprint 0xa6e69198a21f3b3f, the same code in 200 slots): the level
    /// moves by the step every frame while the count is not spent, and when it is the task clears var[0] every frame
    /// and stays: the retail's handler does not stop its own task, and the next ramp call toggles the record off (the
    /// town of Meria's opening shifts the camera and ramps the level, then loops until var[0] is clear; the roof's
    /// scene ramps again, and its call starts a fresh ramp because the earlier one was toggled off). The handler's
    /// drawing (sixteen GPU rectangles and a texture window: a dithered veil whose colour and alpha follow the level)
    /// is not modelled here, as for the other GPU overlay tasks.
    /// </summary>
    [FieldTaskHandler("slot3.level_ramp", 0xa6e69198a21f3b3ful)]
    internal bool Slot3LevelRamp(FieldWorld world, int record)
    {
        if (RampHold <= 0) { world.Variables[0] = 0; return true; }
        RampLevel += RecordWords[record, 4] != 0 ? RampStep : -RampStep;
        RampHold--;
        return true;
    }

    // ---- slot 3's touch object -----------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 3's object handler 6 (0x80152840), the touch trigger: while nothing is pending
    /// (<see cref="FieldWorld.FieldPending"/>) the leader standing inside the object's own box makes a hit.
    /// </summary>
    /// <remarks>
    /// <para>The box is the object's own size (<see cref="FieldActor.BoxSizeX"/>, <see cref="FieldActor.BoxSizeZ"/> and
    /// <see cref="FieldActor.BoxSizeY"/>, the bytes at +0x27, +0x29 and +0x28). Per axis the distance between the
    /// leader's and the object's positions, in whole map units (each shifted right by 8), must be below the box size
    /// less twelve: the retail takes the difference, its magnitude, subtracts the size and adds twelve, and the axis
    /// counts as inside when the result is negative. The axes are x, z and y, in that order.</para>
    /// <para>On a hit the object's +0x1E is cleared, so the retail does not run the handler for it again, and the running
    /// slot's entry 143 is requested as the field's event (the service-table entry 0x60, with no flag to set and no
    /// actor), unless story flag 1236 is set.</para>
    /// <para>Established from the handler's code (the user's allowed last resort).</para>
    /// </remarks>
    [FieldTaskHandler("slot3.touch", 0x3f1e466e858919a8ul)]
    internal bool Slot3TouchHandler(FieldWorld world, int record)
    {
        if (world.FieldPending != 0) return true;
        var actor = world.Actors[record];
        var leader = world.Leader.Position;
        var at = actor.Position;
        if (!Slot3Inside(leader.X, at.X, actor.BoxSizeX)) return true;
        if (!Slot3Inside(leader.Z, at.Z, actor.BoxSizeZ)) return true;
        if (!Slot3Inside(leader.Y, at.Y, actor.BoxSizeY)) return true;
        actor.Word1E = 0;
        if (world.Flags[1236] != 0) return true;
        world.RequestEvent(143, -1, -1);
        return true;
    }

    /// <summary>One axis of the touch test: the distance in whole map units below the box size less twelve.</summary>
    private static bool Slot3Inside(int leader, int at, byte box) => Math.Abs((leader >> 8) - (at >> 8)) - box + 12 < 0;

    // ---- slot 3's task 4 (the picture's cover) -------------------------------------------------------------------------

    /// <summary>
    /// Slot 3's task 4 handler (0x80152520): an opaque rectangle over the whole field picture in the record's colour
    /// (the low bytes of the record's halfwords at +0x04, +0x06 and +0x08), drawn as a monochrome quad (GP0 0x28) from
    /// the picture's origin, 320 wide and 224 high. The task runs until it is stopped.
    /// </summary>
    /// <remarks>
    /// <para>Established from the handler's code (the user's allowed last resort). The handler writes a 24-byte entry
    /// into the field's primitive buffer (the field work's +0x6C) and advances that cursor by 24. The entry's first word
    /// is 0x05000000 (the primitive's kind), its second the command word: 0x28 in the top byte and the record's colour
    /// in the other three; its last four words are the rectangle's corners, the picture's origin, that origin plus 320
    /// in x, that origin plus 224 in y, and both.</para>
    /// <para>The origin is the field work's +0x68, a vertex whose halfwords +8 and +10 are the x and y of the picture's
    /// corner: the picture is the 320 × 224 area the field is drawn in, and the repository's picture coordinates run
    /// from its top left (the field scene places the picture eight lines down on the 240-line screen).</para>
    /// </remarks>
    [FieldTaskHandler("slot3.picture_cover", 0xb1d5f09366463021ul)]
    internal bool Slot3CoverHandler(FieldWorld world, int record)
    {
        Draws.Add(new TaskPrimitive(TaskPrimitiveKind.Rectangle, 0, 0, 320, 224,
            new ScreenColor((byte)RecordWords[record, 2], (byte)RecordWords[record, 3], (byte)RecordWords[record, 4]), null));
        return true;
    }

    // ---- slot 4's task 14 ----------------------------------------------------------------------------------------------

    /// <summary>Slot 4's block at 0x80159428 for task 14: the record index (+0), two words (+4, +8) and a halfword (+0x0C).</summary>
    public short Slot4Record;
    public int Slot4Word4, Slot4Word8;
    public short Slot4WordC;

    /// <summary>
    /// Slot 4's launcher 0x0bc68a1986836a11 (1 site: 14, 1, 60, 10): stops the task if it runs. Otherwise starts it in the
    /// first free record and stores the record's index in <see cref="Slot4Record"/>; the block's +4 becomes 0x1FE00 when
    /// <paramref name="flag"/> is 0 and 0 otherwise, +8 becomes <c>0x1FE00 / total</c> (16-bit total); with a 16-bit
    /// <paramref name="split"/> of -1, +0x0C = total and the record's +4 = 0, otherwise +0x0C = split and +4 =
    /// total - split; the record's +6 = total and +8 = flag. With no record free, retail writes those record halfwords
    /// over the block itself, which is not modelled.
    /// </summary>
    public void ToggleSlot4Task(int task, int flag, int total, int split)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record >= 0) Slot4Record = (short)record;
        Slot4Word4 = flag == 0 ? 0x1FE00 : 0;
        Slot4Word8 = 0x1FE00 / (short)total;
        Slot4WordC = (short)((short)split == -1 ? total : split);
        if (record < 0) return;
        RecordWords[record, 2] = (short)((short)split == -1 ? 0 : total - split);
        RecordWords[record, 3] = (short)total;
        RecordWords[record, 4] = (short)flag;
    }

    // ---- slot 4's task 1: screen points ------------------------------------------------------------------------------

    /// <summary>Slot 4's 64 screen points (4 bytes each at 0x80159558): x in 0..319 and y in 0..199.</summary>
    public readonly short[] Slot4PointX = new short[64], Slot4PointY = new short[64];
    /// <summary>Slot 4's 20 halfwords at 0x801591C0, which its task 1 launcher fills with constants (four groups of five).</summary>
    public readonly short[] Slot4Table = new short[20];

    private static readonly short[] Slot4TableValues =
        [2880, 0, -260, 208, 10, 2560, 0, -234, 156, 30, 2240, 0, -260, 156, 40, 1280, 0, -312, 234, 45];

    /// <summary>
    /// Slot 4's launcher 0x471bfca04a115275 (2 sites, task 1): when the task runs it stops it and puts the three
    /// service-0x9C halfwords (<see cref="FieldWorld.Level9C"/>, <see cref="FieldWorld.Block9C0A"/>,
    /// <see cref="FieldWorld.Block9C0E"/>) back to 128. Otherwise it starts it in the first free record with +4 = 0, draws
    /// the 64 screen points (x = r % 320, y = r % 200 from the game's random generator, not reproduced:
    /// <see cref="FieldWorld.NextRandom"/>), fills the table with its constants and clears the record's +4 and +6. With no
    /// record free retail writes those halfwords through a null pointer, which is not modelled.
    /// </summary>
    public void ToggleSlot4Points(FieldWorld world, int task)
    {
        int running = FindTask(task);
        if (running >= 0)
        {
            Tasks[running] = 0;
            world.Level9C = 128; world.Block9C0A = 128; world.Block9C0E = 128;
            return;
        }
        int record = StartTask(task);
        if (record >= 0) RecordWords[record, 2] = 0;
        for (int i = 0; i < Slot4PointX.Length; i++)
        {
            Slot4PointX[i] = (short)(world.NextRandom(32768) % 320);
            Slot4PointY[i] = (short)(world.NextRandom(32768) % 200);
        }
        Slot4TableValues.CopyTo(Slot4Table, 0);
        if (record >= 0) { RecordWords[record, 2] = 0; RecordWords[record, 3] = 0; }
    }

    /// <summary>C0279's started word, its parameters (+0x00 b, +0x02 c, +0x04 d, +0x06 a) and the first halfwords of its 32 52-byte entries.</summary>
    public int Slot6Started;

    public short Slot6B, Slot6C, Slot6D, Slot6A;

    public readonly short[] Slot6Entries = new short[32];

    /// <summary>
    /// C0279(task, a, b, c, d) (slot 6, 5 sites, for example (21, 66, 0, -32, 32)): when the task runs, clears
    /// <see cref="Slot6Started"/> (the task keeps running). Otherwise, when a record is free, starts it, sets the word,
    /// stores the parameters and frees the 32 entries.
    /// </summary>
    public void StartSlot6Task(int task, int a, int b, int c, int d)
    {
        if (FindTask(task) >= 0) { Slot6Started = 0; return; }
        if (StartTask(task) < 0) return;
        Slot6Started = 1;
        Slot6B = (short)b; Slot6C = (short)c; Slot6A = (short)a; Slot6D = (short)d;
        Array.Clear(Slot6Entries);
    }

    /// <summary>Slot 7's five halfwords at 0x8015968C for task 30.</summary>
    public readonly short[] Slot7Values = new short[5];

    /// <summary>
    /// Slot 7's launcher 0x12cdc206929b0f4c (1 site: 30, 97, 0, 4096, 256): the first free record (no check that the
    /// task runs) takes the id and the halfwords take the four values and 0. No free record: nothing.
    /// </summary>
    public void StartSlot7Task(int task, int a, int b, int c, int d)
    {
        if (StartTask(task) < 0) return;
        Slot7Values[0] = (short)a; Slot7Values[1] = (short)b; Slot7Values[2] = (short)c; Slot7Values[3] = (short)d; Slot7Values[4] = 0;
    }

    /// <summary>C0249's parameters (+0x00, +0x04, +0x06, +0x08), a halfword cleared on start (+0x02) and its 20 halfwords at +0x34..+0x5A, cleared on start.</summary>
    public short Slot15A, Slot15Word2, Slot15B, Slot15C, Slot15D;

    public readonly short[] Slot15Entries = new short[20];

    /// <summary>
    /// C0249(task, a, b, c, d) (slot 15, 6 sites, for example (32, 125, -16, -48, 0)): stops the task when it runs;
    /// otherwise, when a record is free, starts it, stores the parameters and clears the halfwords.
    /// </summary>
    public void StartSlot15Task(int task, int a, int b, int c, int d)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot15A = (short)a; Slot15B = (short)b; Slot15C = (short)c; Slot15D = (short)d;
        Array.Clear(Slot15Entries);
        Slot15Word2 = 0;
    }

    /// <summary>C0484's parameters: a word cleared on start, the start point (map units), 0, 2048, eight phases and eight steps, and its last argument.</summary>
    public int Slot15Word, Slot15PhaseWord12, Slot15Scale, Slot15Value;

    public short Slot15X, Slot15Y, Slot15Z;

    public readonly int[] Slot15Phases = new int[8], Slot15Steps = new int[8];

    /// <summary>
    /// C0484(task, actor, dx, dy, dz, value) (slot 15, 2 sites): stops the task when it runs. Otherwise, when a record is
    /// free, starts it: the point is the looked-up actor's position in map units (rounded towards zero) plus the offset,
    /// +0x0C = 0, +0x10 = 2048, phase i = (rand % 4096) + 512·i from one random number, step i = 32 for even i and -32
    /// for odd i, and the value is stored.
    /// </summary>
    public void StartSlot15Effect(FieldWorld world, int task, int actor, int dx, int dy, int dz, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        var body = world.Actor(actor);
        Slot15Word = 0;
        Slot15X = (short)(body.Position.X / 256 + dx); Slot15Y = (short)(body.Position.Y / 256 + dy); Slot15Z = (short)(body.Position.Z / 256 + dz);
        Slot15PhaseWord12 = 0; Slot15Scale = 2048;
        int phase = world.NextRandom(4096);
        for (int i = 0; i < 8; i++) { Slot15Phases[i] = phase + 512 * i; Slot15Steps[i] = (i & 1) != 0 ? -32 : 32; }
        Slot15Value = value;
    }

    /// <summary>The actor C0352 stores for its task.</summary>
    public int Slot16Actor;

    /// <summary>
    /// C0352(task, actor) (slot 16, 3 sites): when a record is free (the routine does not look for a running one), starts
    /// the task, stores the actor and sets the looked-up actor's model colour (<see cref="FieldActor.ModelRed"/>…) to 0.
    /// </summary>
    public void StartSlot16Task(FieldWorld world, int task, int actor)
    {
        var body = world.Actor(actor);
        if (StartTask(task) < 0) return;
        Slot16Actor = actor;
        body.ModelRed = body.ModelGreen = body.ModelBlue = 0;
    }

    // ---- slot 17's actor task ----------------------------------------------------------------------------------------------

    /// <summary>Slot 17's task 6 globals (0x80159DD8, 0x80159DDC, 0x80159DE0): the actor, a word the launcher clears and the actor's height in whole units.</summary>
    public int Slot17Actor, Slot17Word, Slot17Height;

    /// <summary>
    /// The slot 17 launcher (0x920ccea43aff25cc; 4 sites, task 6, actor 104): when the task runs its record's id becomes
    /// -task (the handler then runs as task |id|, the same handler, and sees the negative id). Otherwise, when a record
    /// is free, it starts the task, stores the actor, clears <see cref="Slot17Word"/>, stores the actor's y divided by
    /// 256 toward zero, and clears <see cref="FieldActor.MotionWord20"/> of the actor's motion player.
    /// </summary>
    public void StartSlot17Actor(FieldWorld world, int task, int actor)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = (short)-task; return; }
        if (StartTask(task) < 0) return;
        Slot17Actor = actor; Slot17Word = 0;
        Slot17Height = world.Actor(actor).Position.Y / 256;
        world.Actor(Slot17Actor).MotionWord20 = 0;
    }

    // ---- slot 17: the value task (0xbc0762cc17718b4c) ---------------------------------------------------------------

    /// <summary>Slot 17's value task globals (a block apart from <see cref="Slot17Value"/>'s): the value (+0x00) and two words cleared on start (+0x04, +0x08).</summary>
    public int Slot17TaskValue, Slot17TaskWord4, Slot17TaskWord8;

    /// <summary>
    /// Slot 17's value_task(task, value) (4 sites, (5, 98)): a running task's record takes the id -task (its handler
    /// runs on with |id|, and sees the sign). Otherwise, with a free record, starts the task, stores the value (32 bits)
    /// and clears the two words.
    /// </summary>
    public void StartSlot17Value(int task, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = (short)-task; return; }
        if (StartTask(task) < 0) return;
        Slot17TaskValue = value; Slot17TaskWord4 = 0; Slot17TaskWord8 = 0;
    }

    /// <summary>Slot 17's two global words: a counter cleared on start and the value given.</summary>
    public int Slot17Counter, Slot17Value;

    /// <summary>
    /// The slot 17 toggle(task, value), 4 sites: looks actor 106 up (and discards it), then a running task stops;
    /// otherwise, when a record is free, it starts with the counter 0 and the value.
    /// </summary>
    public void ToggleSlot17Task(FieldWorld world, int task, int value)
    {
        world.Actor(106);
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot17Counter = 0; Slot17Value = value;
    }

    /// <summary>Slot 18's six halfwords at 0x80150AB8 for task 2.</summary>
    public readonly short[] Slot18Values = new short[6];

    /// <summary>
    /// Slot 18's launcher 0x812ddf5e8eda82c7 (1 site, task 2): unless the task runs, starts it in the first free record
    /// (none: nothing) and sets the halfwords to (0, 0, 0, 1, 88, 32).
    /// </summary>
    public void StartSlot18Task(int task)
    {
        if (FindTask(task) >= 0 || StartTask(task) < 0) return;
        Slot18Values[0] = 0; Slot18Values[1] = 0; Slot18Values[2] = 0; Slot18Values[3] = 1; Slot18Values[4] = 88; Slot18Values[5] = 32;
    }

    /// <summary>The first halfwords of slot 19's twenty 12-byte entries (0x80153E18), which C0571 frees; read by its task's handler (0x2ac46c97844f6cd6).</summary>
    public readonly short[] Slot19Entries12 = new short[20];

    /// <summary>
    /// C0571(task) (slot 19, 2 sites, task 15): stops the task when it runs. Otherwise starts it in a free record, frees
    /// the twenty entries and clears the record's halfwords +0x04..+0x0E. With no free record the entries are still
    /// freed (the retail routine then writes the record's halfwords through a null pointer, which is not modelled).
    /// </summary>
    public void StartSlot19Entries(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        Array.Clear(Slot19Entries12);
        if (record < 0) return;
        for (int word = 2; word < 8; word++) RecordWords[record, word] = 0;
    }

    /// <summary>Slot 19's six global bytes, cleared when its toggle starts.</summary>
    public readonly byte[] Slot19Bytes = new byte[6];

    /// <summary>The slot 19 toggle(task), 4 sites: a running task stops; otherwise it starts (no free record: no start) and the six bytes clear.</summary>
    public void ToggleSlot19Task(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        Array.Clear(Slot19Bytes);
    }

    /// <summary>Slot 19's flag byte and the parameters +4..+10 its angle routine fills.</summary>
    public short Slot19Angle, Slot19Speed, Slot19Scale, Slot19Counter, Slot19Phase;

    public byte Slot19Flag;

    /// <summary>
    /// The slot 19 routine(task, angle), 2 sites (task 7): while the task's latch (<see cref="TaskLatch"/>; slot 19's
    /// halfword 0x80153B2A, which task_stop_unlatch(7) clears) is clear, starts the task in the first free record and
    /// sets the latch (no free record: neither). Every call sets the flag byte, +4 = angle × 2048 (16 bits), +6 = 80,
    /// +8 = 16384, +10 = 0 and +2 = 0, and returns 1 when the leader's z is below actor 83's, otherwise 0.
    /// </summary>
    public int StartSlot19AngleTask(FieldWorld world, int task, int angle)
    {
        if (TaskLatch[IdIndex(task)] == 0 && StartTask(task) >= 0) TaskLatch[IdIndex(task)] = 1;
        Slot19Flag = 1;
        Slot19Angle = (short)(angle << 11); Slot19Speed = 80; Slot19Counter = 0; Slot19Scale = 16384; Slot19Phase = 0;
        return world.Leader.Position.Z < world.Actor(83).Position.Z ? 1 : 0;
    }

    /// <summary>One of the four 12-byte entries of C0513 (+0x02 + 12i): an actor and five values.</summary>
    public sealed class Slot19Entry
    {
        public short Actor, A, B, Index, C;
        public sbyte Mark;
    }

    public readonly Slot19Entry[] Slot19Entries = [new(), new(), new(), new()];

    /// <summary>The byte C0513 sets before its entries.</summary>
    public byte Slot19Active;

    /// <summary>
    /// C0513(task) (slot 19, 2 sites): stops the task when it runs. Otherwise starts it when a record is free (clearing
    /// record +0x06), and in either case sets up the four entries for actors 41..44 (480, 1, i + 1, 3008, mark -1; the
    /// last one 851 and no mark) and poses those actors: <see cref="FieldActor.RotationX"/> 4096, box offset y and z 32, and
    /// box size y and z swapped (<see cref="FieldActor.BoxSizeY"/>, <see cref="FieldActor.BoxSizeZ"/>).
    /// </summary>
    public void StartSlot19Task(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        Slot19Active = 1;
        for (int i = 0; i < 4; i++)
        {
            var entry = Slot19Entries[i];
            entry.Actor = (short)(41 + i); entry.A = (short)(i == 3 ? 851 : 480); entry.B = 1; entry.Index = (short)(i + 1); entry.C = 3008;
            if (i < 3) entry.Mark = -1;
        }
        foreach (var entry in Slot19Entries)
        {
            var actor = world.Actor(entry.Actor);
            actor.RotationX = 4096;
            actor.BoxOffsetY = actor.BoxOffsetZ = 32;
            (actor.BoxSizeY, actor.BoxSizeZ) = (actor.BoxSizeZ, actor.BoxSizeY);
        }
        if (record >= 0) RecordWords[record, 3] = 0;
    }

    // ---- slot 22's drift (0x1240ec35be5efeb1, 0x3d27937cc578377b) -----------------------------------------------------

    /// <summary>
    /// Slot 22's drift state (overlay globals): a velocity in script units per frame, the three actors it moves, a step
    /// added to the rate at each beat, the phase (beats at 4096) and the rate the phase grows by.
    /// </summary>
    public short DriftX, DriftY, DriftZ, DriftStep, DriftPhase, DriftRate;
    public readonly short[] DriftActors = new short[3];

    /// <summary>drift_velocity(x, y, z) (0x1240ec35be5efeb1, 35 sites in slot 22): the drift velocity.</summary>
    public void SetDrift(int x, int y, int z) { DriftX = (short)x; DriftY = (short)y; DriftZ = (short)z; }

    /// <summary>
    /// drift_toggle(task, fast, step) (0x3d27937cc578377b, 12 sites in slot 22): stops the task if it runs. Otherwise
    /// starts it (when a record is free) and, whether or not one was, sets the actors to 22, 23 and 24, the phase to 4096
    /// and the step and rate: rate 64 and step <paramref name="step"/>, or with <paramref name="fast"/> rate 512 and step
    /// -<paramref name="step"/>. Its handler (task 6, fingerprint 0x5e942c833fe51139) moves the three actors.
    /// </summary>
    public void ToggleDrift(int task, int fast, int step)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        DriftActors[0] = 22; DriftActors[1] = 23; DriftActors[2] = 24;
        DriftStep = 40; DriftPhase = 4096; DriftRate = 64;
        if (fast != 0) { DriftRate = 512; DriftStep = (short)-step; }
        else DriftStep = (short)step;
    }

    // ---- slot 22's drift handler (launchers above) -----------------------------------------------------------

    /// <summary>
    /// The drift handler (slot 22, task 6; its launchers are <see cref="SetDrift"/> and <see cref="ToggleDrift"/>). Each
    /// frame: when the phase has reached 4096 it restarts at 0, the rate grows by the step (capped at 512, with no lower
    /// bound) and <see cref="FieldWorld.ServiceByte7C"/> is set to 38; otherwise the phase grows by the rate. Then each of the
    /// three actors moves by the velocity (script units, shifted left by 8). The task runs until it is stopped.
    /// </summary>
    [FieldTaskHandler("slot22.drift", 0x5e942c833fe51139ul)]
    internal bool DriftHandler(FieldWorld world, int record)
    {
        if (DriftPhase >= 4096)
        {
            DriftPhase = 0;
            DriftRate = (short)(DriftRate + DriftStep);
            world.ServiceByte7C = 38;
            if (DriftRate >= 512) DriftRate = 512;
        }
        else DriftPhase = (short)(DriftPhase + DriftRate);
        foreach (short id in DriftActors)
        {
            var position = world.Actor(id).Position;
            position.Set(position.X + (DriftX << 8), position.Y + (DriftY << 8), position.Z + (DriftZ << 8));
        }
        return true;
    }

    // ---- slots 23 and 25: the "oops" lesson's watch ---------------------------------------------------------------------

    /// <summary>
    /// The entry each slot's watch requests: slot 23's 137 (+0x03ED7) and slot 25's 140 (+0x04D27). Both entries show
    /// the lesson on the "oops" action at a ledge (slot 23 +0x01FBA's narration) and set flag 1015, which keeps their
    /// launcher (<c>task.start_unless_1015</c>) from starting the watch again.
    /// </summary>
    private static int OopsLesson(int slot) => slot switch
    {
        23 => 137, 24 => 84, 25 => 140,
        _ => throw new InvalidOperationException($"slot {slot} has no oops lesson entry"),
    };

    /// <summary>
    /// The watch for the leader's first "oops" (slot 23's task 13, 0x80bb9ccb21fbe993; slot 25's task 24,
    /// 0xeae77825b4a7d41a; slot 24's task 24, 0x1cd4e9333a2b4d20, entry 84, in Brad's prologue; the same instructions
    /// with the slot's own entry number): every frame, once
    /// the leader is in the "oops" state (<see cref="Wol.Games.Wild2.Field.LeaderState.Oops"/>), it requests the slot's lesson entry as an event with no flag and no actor
    /// (<see cref="FieldWorld.RequestEvent"/>) and ends; until then it waits.
    /// </summary>
    [FieldTaskHandler("slot23.oops_watch", 0x80bb9ccb21fbe993ul, 0xeae77825b4a7d41aul, 0x1cd4e9333a2b4d20ul)]
    internal bool OopsWatchHandler(FieldWorld world, int record)
    {
        if (world.LeaderState.Oops == 0) return true;
        var slot = RunningSlot ?? throw new InvalidOperationException("the oops watch runs outside RunTasks");
        world.RequestEvent(OopsLesson(slot.Index), -1, -1);
        return false;
    }

    // ---- slot 23's thrown knife (task 10) ------------------------------------------------------------------------------

    /// <summary>The object resource slot 23's thrown knife draws (service-table entry 0x50 with 500, 1, 0, 0, 0).</summary>
    public const int Slot23KnifeResource = 500;
    /// <summary>The flag the knife's burst sets as it fades (the switch it hit).</summary>
    public const int Slot23KnifeFlag = 12;

    /// <summary>One spark of the knife's burst: a screen offset and a velocity, 16.16 pixels.</summary>
    public struct Slot23Spark { public int X, Y, VelocityX, VelocityY; }

    /// <summary>
    /// The state of slot 23's thrown knife at 0x801519C8: the phase (+0x00: 0 flying, 1 the burst), the knife's point
    /// (+0x04..+0x08, whole field units), its colour (+0x29..+0x2B), the burst's brightness (+0x30) and 128 sparks
    /// (+0x34, 16 bytes each).
    /// </summary>
    public int Slot23KnifePhase, Slot23KnifeBrightness;
    public short Slot23KnifeX, Slot23KnifeY, Slot23KnifeZ;
    public ScreenColor Slot23KnifeColour;
    public readonly Slot23Spark[] Slot23Sparks = new Slot23Spark[128];

    /// <summary>
    /// slot23.throw_knife(task) (0x8014B7A0, entry 68 +0x03560, the fallen Musketeer's "Whoa!!"): starts the task in the
    /// first free record (nothing when none is free); the knife starts 16 units west of and 16 above actor 68 (the
    /// Musketeer) and 8 units further in z, in its object resource 500 with the colour 128, 128, 128, phase 0, and the
    /// burst's brightness 64. Established from the routine's code (the user's allowed last resort); the script then sets
    /// var[0] = 1 and waits until the task clears it.
    /// </summary>
    public void StartSlot23Knife(FieldWorld world, int task)
    {
        if (StartTask(task) < 0) return;
        var thrower = world.Actor(68).Position;
        Slot23KnifePhase = 0;
        Slot23KnifeColour = new ScreenColor(128, 128, 128);
        Slot23KnifeX = (short)(thrower.X / 256 - 16);
        Slot23KnifeY = (short)(thrower.Y / 256 - 16);
        Slot23KnifeZ = (short)(thrower.Z / 256 + 8);
        Slot23KnifeBrightness = 64;
    }

    /// <summary>
    /// Slot 23's task 10 (0x6f5304fce7b11194), the thrown knife. Phase 0: the knife moves 12 units west a frame and is
    /// drawn (<see cref="TaskObject"/>); once west of x 32 (the room's wall, where the switch is) the burst begins: 128
    /// sparks from the knife's point, each in a random direction (a random angle, 4096ths) at a random speed of 8..31
    /// (16.16 pixels a frame: <c>cos · speed</c> across, <c>−sin · speed</c> down). Phase 1: each spark is drawn as a
    /// one-pixel additive dot (<see cref="TaskPointDot"/>) at the projected knife point plus its offset, in grey at twice
    /// the brightness, then moves; the brightness falls by 2 a frame; below 32 it sets flag 12; below 0 the task ends and
    /// var[0] becomes 0. Established from the handler's code (the user's allowed last resort); footage: the Musketeer's
    /// knife flies off to the left and strikes the wall (longplay 467–471 s).
    /// </summary>
    [FieldTaskHandler("slot23.thrown_knife", 0x6f5304fce7b11194ul)]
    internal bool Slot23KnifeHandler(FieldWorld world, int record)
    {
        if (Slot23KnifePhase == 0)
        {
            Slot23KnifeX -= 12;
            Draws.Add(new TaskObject(Slot23KnifeResource, Slot23KnifeX, Slot23KnifeY, Slot23KnifeZ, Slot23KnifeColour));
            if (Slot23KnifeX >= 32) return true;
            Slot23KnifePhase = 1;
            for (int i = 0; i < Slot23Sparks.Length; i++)
            {
                int angle = world.NextRandom(32768) & 4095;
                int speed = world.NextRandom(32768) % 24 + 8;
                Slot23Sparks[i] = new Slot23Spark { VelocityX = Cosine(angle) * speed, VelocityY = -Sine(angle) * speed };
            }
            return true;
        }
        byte grey = (byte)Math.Clamp(Slot23KnifeBrightness * 2, 0, 255);
        var at = new TaskPoint(Slot23KnifeX, Slot23KnifeY, Slot23KnifeZ);
        for (int i = 0; i < Slot23Sparks.Length; i++)
        {
            ref var spark = ref Slot23Sparks[i];
            Draws.Add(new TaskPointDot(at, (short)(spark.X >> 16), (short)(spark.Y >> 16), new ScreenColor(grey, grey, grey)));
            spark.X += spark.VelocityX;
            spark.Y += spark.VelocityY;
        }
        Slot23KnifeBrightness -= 2;
        if (Slot23KnifeBrightness < 32) world.Flags[Slot23KnifeFlag] = 1;
        if (Slot23KnifeBrightness >= 0) return true;
        world.Variables[0] = 0;
        return false;
    }

    // ---- slot 23's gates (object handler 5) ----------------------------------------------------------------------------

    /// <summary>The flag that opens each of slot 23's gates, by the gate's actor id (records 104, 106, 108, 110).</summary>
    private static int Slot23GateFlag(int gate) => gate switch { 104 => 103, 106 => 104, 108 => 105, 110 => 106, _ => 0 };

    /// <summary>
    /// Slot 23's handler 5 (0x05907c2a48bcea3b), the gates of the Withered Ruins (object records 104, 106, 108, 110,
    /// model 5; <see cref="RunObjects"/>), over the gate's entry: its state (+0x49, <see cref="FieldActor.Byte49"/>), a
    /// speed or count (+0x4A, <see cref="FieldActor.Word4A"/>) and a frame count (+0x59, <see cref="FieldActor.Byte59"/>).
    /// State 0 waits for the gate's flag (103, 104, 105 or 106 for gates 104, 106, 108 and 110), then starts state 1
    /// with the speed 256 and the count 0. State 1 moves the gate along z by the speed (24.8) for 5 frames, then holds it
    /// 5 frames, and starts state 2: the gate rises a unit a frame while +0x4A counts, and after its 49th frame it is
    /// put away (+0x1E = 0) and var[0] becomes 0, which the opening scene waits for (slot 23 +0x0173E with 0). An
    /// unknown gate id opens on flag 0. Established from the handler's code (the user's allowed last resort); footage:
    /// field 13's gate jolts and rises into the ceiling after the knife hits the switch (longplay 469.3–471.8 s).
    /// </summary>
    [FieldTaskHandler("slot23.gate", 0x05907c2a48bcea3bul)]
    internal bool Slot23GateHandler(FieldWorld world, int index)
    {
        var gate = world.Actors[index];
        switch (gate.Byte49)
        {
            case 0:
                if (world.Flags[Slot23GateFlag(gate.Id)] == 0) break;
                gate.Byte49 = 1; gate.Word4A = 256; gate.Byte59 = 0;
                break;
            case 1:
                gate.Position.Z += gate.Word4A;
                gate.Byte59++;
                if (gate.Byte59 == 5) gate.Word4A = 0;
                if (gate.Byte59 == 10) gate.Byte49 = 2;
                break;
            case 2:
                gate.Position.Y -= 256;
                gate.Word4A++;
                if (gate.Word4A < 49) break;
                gate.Word1E = 0;
                world.Variables[0] = 0;
                break;
        }
        return true;
    }

    // ---- slot 24's task 22: 32 actors set adrift -------------------------------------------------------------------------

    /// <summary>One of slot 24's 32 entries (24 bytes at 0x801535D8): the actor (+0, a pointer to its table entry, here its
    /// id), its progress (+4), its phase (+8: 0 gathering, 1 hovering, 2 leaving), a height kept for hovering (+0x0C) and
    /// the point its move starts from (+0x10..+0x14, map units).</summary>
    public sealed class DriftingActor
    {
        public int Actor, Progress, Phase, SavedY;
        public short FromX, FromY, FromZ;
    }

    public readonly DriftingActor[] DriftingActors = CreateDriftingActors();
    /// <summary>The picture's level after the entries (0x801538D8), which the launcher clears and the handler raises.</summary>
    public int DriftingPictureLevel;
    /// <summary>The scene's camera progress (0x801534C8) and the frames since it passed 3072 (0x801534CC); both start 0.</summary>
    public int DriftingCamera, DriftingFrames;

    private static DriftingActor[] CreateDriftingActors()
    {
        var entries = new DriftingActor[32];
        for (int i = 0; i < entries.Length; i++) entries[i] = new DriftingActor();
        return entries;
    }

    /// <summary>
    /// Slot 24's launcher 0x4c4136b03c694046 (4 sites, task 22): stops the task if it runs; otherwise, when a record is
    /// free, starts it and sets actor 85's scale to 2200 on every axis; entry i takes actor 86 + i (each scaled to 1024,
    /// rotation (0, 2048, 0), model offset 0) starting from (r % 384 + 64, 16 - r % 128, 0) with progress r % 128 and
    /// phase 0 (r fresh draws of the game's random generator in that order, not reproduced:
    /// <see cref="FieldWorld.NextRandom"/>); the picture's level becomes 0. Returns whether it started the task: then it also makes colour-table row 4
    /// semi-transparent (every colour but 0; the caller presents the edit).
    /// </summary>
    public bool ToggleDriftingActors(FieldWorld world, int task)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return false; }
        if (StartTask(task) < 0) return false;
        var big = world.Actor(85);
        big.ScaleX = big.ScaleY = big.ScaleZ = 2200;
        for (int i = 0; i < DriftingActors.Length; i++)
        {
            var entry = DriftingActors[i];
            var actor = world.Actor(86 + i);
            entry.Actor = 86 + i;
            entry.FromX = (short)(world.NextRandom(32768) % 384 + 64);
            entry.FromY = (short)(16 - world.NextRandom(32768) % 128);
            entry.FromZ = 0;
            actor.ScaleX = actor.ScaleY = actor.ScaleZ = 1024;
            actor.RotationX = 0; actor.RotationY = 2048; actor.RotationZ = 0;
            actor.ModelOffsetX = 0; actor.ModelOffsetY = 0; actor.ModelOffsetZ = 0;
            entry.Progress = world.NextRandom(32768) % 128;
            entry.Phase = 0;
        }
        DriftingPictureLevel = 0;
        return true;
    }

    /// <summary>
    /// Slot 24's task 22 (0x031e74b062e56da6), over <see cref="DriftingActors"/>: each entry's actor, by phase, (0) moves from its
    /// start point toward (256, -32, 576) as its progress t grows by 32 (each axis (from × (4096 - t) + to × t) / 4096 map
    /// units); past 3200 its progress is 0, its phase 1 and its height kept; (1) hovers at the kept height plus
    /// sin(t) / 16 (24.8), t moving on by 1024 + r % 32, until the camera's progress reaches 4096: then its progress is 0,
    /// its phase 2 and its start point where it stands; (2) moves from there toward (256, -32, 512) as t grows by 128,
    /// past 4096 clearing var[0] each frame. Then the camera's focus target follows the camera's progress p (y from -128
    /// to -32, z from 272 to 512: (-(32 p + 128 (4096 - p)) / 4096, (272 (4096 - p) + 512 p) / 4096), map units) and
    /// p grows by 33 while below 4096; past 3072 the frames count, and from 191 on the picture (the 255 × 96 block at texel
    /// (0, 0) of page x 576, colour table (0, 484), semi-transparent: <see cref="OverlayQuad"/> at (32, 64)) shows in
    /// grey level / 32, its level growing by 128 (kept to 0..4096). Last, the same red gradient backdrop as the picture
    /// handler (<see cref="ScreenBackdrop"/>). The task runs on. The game's random generator is not reproduced
    /// (<see cref="FieldWorld.NextRandom"/>). Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot24.drifting_actors", 0x031e74b062e56da6ul)]
    internal bool DriftingActorsHandler(FieldWorld world, int record)
    {
        static int Mix(int from, int to, int t) => (from * (4096 - t) + to * t) / 4096 << 8;
        foreach (var entry in DriftingActors)
        {
            var at = world.Actor(entry.Actor).Position;
            switch (entry.Phase)
            {
                case 0:
                    at.Set(Mix(entry.FromX, 256, entry.Progress), Mix(entry.FromY, -32, entry.Progress), Mix(entry.FromZ, 576, entry.Progress));
                    entry.Progress += 32;
                    if (entry.Progress >= 3201) { entry.Progress = 0; entry.Phase = 1; entry.SavedY = at.Y; }
                    break;
                case 1:
                    at.Y = entry.SavedY + (Sine(entry.Progress) >> 4);
                    entry.Progress = entry.Progress + 1024 + world.NextRandom(32768) % 32;
                    if (DriftingCamera >= 4096)
                    {
                        entry.Progress = 0; entry.Phase = 2;
                        entry.FromX = (short)(at.X / 256); entry.FromY = (short)(at.Y / 256); entry.FromZ = (short)(at.Z / 256);
                    }
                    break;
                case 2:
                    at.Set(Mix(entry.FromX, 256, entry.Progress), Mix(entry.FromY, -32, entry.Progress), Mix(entry.FromZ, 512, entry.Progress));
                    entry.Progress += 128;
                    if (entry.Progress >= 4097) world.Variables[0] = 0;
                    break;
            }
        }
        int p = DriftingCamera;
        var focus = world.Camera.FocusTarget;
        focus.Y = (-(32 * p) - 128 * (4096 - p)) / 4096 << 8;
        focus.Z = (272 * (4096 - p) + 512 * p) / 4096 << 8;
        if (DriftingCamera < 4096) DriftingCamera += 33;
        if (DriftingCamera >= 3073) DriftingFrames++;
        if (DriftingFrames >= 191)
        {
            byte grey = (byte)(DriftingPictureLevel * 128 >> 12);
            DriftingPictureLevel = Math.Clamp(DriftingPictureLevel + 128, 0, 4096);
            Draws.Add(new OverlayQuad(new(32, 64, 0, 0, grey, grey, grey), new(287, 64, 255, 0, grey, grey, grey),
                new(32, 160, 0, 96, grey, grey, grey), new(287, 160, 255, 96, grey, grey, grey), 0x29, 0x7900, false));
        }
        var top = new ScreenColor(96, 0, 0);
        var bottom = new ScreenColor(64, 0, 0);
        Draws.Add(new ScreenBackdrop(new(0, 0, top), new(320, 0, top), new(0, 224, bottom), new(320, 224, bottom)));
        return true;
    }

    // ---- slot 24: the hinge task (0xe6417d53cb715185) ---------------------------------------------------------------

    /// <summary>Slot 24's overlay word that <see cref="StartHinge"/> clears for its handler.</summary>
    public int HingeWord;

    /// <summary>
    /// Slot 24's hinge(task) (6 sites, task 28): stops the task when it runs. Otherwise, when a record is free, starts it,
    /// sets the model x rotation (<see cref="FieldActor.RotationX"/>) of actors 73 and 74 to 0 and clears
    /// <see cref="HingeWord"/>.
    /// </summary>
    public void StartHinge(FieldWorld world, int task)
    {
        var first = world.Actor(73); var second = world.Actor(74);
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        first.RotationX = 0;
        HingeWord = 0;
        second.RotationX = 0;
    }

    /// <summary>
    /// C0556(task) (slot 24, 2 sites, task 18): starts the task in a free record without checking whether it runs,
    /// with its halfword +0x02 set to 1 and +0x0A cleared. None free: nothing.
    /// </summary>
    public void StartSlot24Task(int task)
    {
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 1] = 1; RecordWords[record, 5] = 0;
    }

    /// <summary>Slot 24's global word, stored by its start routine.</summary>
    public int Slot24Word;

    /// <summary>The slot 24 start(task, value): the first free record starts the task and the value is stored; no free record: neither.</summary>
    public void StartSlot24WordTask(int task, int value)
    {
        if (StartTask(task) >= 0) Slot24Word = value;
    }

    /// <summary>Slot 25's four global bytes (0x8015103C): how often each of the floor switches 112..115 was pressed
    /// (<see cref="Slot25Switch"/>); its routine clears them.</summary>
    public readonly byte[] Slot25Bytes = new byte[4];

    // ---- slot 26's groups ------------------------------------------------------------------------------------------------

    /// <summary>
    /// The slot 26 group release (0xd81c05327eeac4d9; 7 sites): every one of the two <see cref="Slot26Groups"/> whose
    /// value equals <paramref name="value"/> (as 16 bits) gets value -1 and its seven marks cleared; the count of groups
    /// in use is not changed. The routine returns 0.
    /// </summary>
    public int ReleaseSlot26Group(int value)
    {
        foreach (var group in Slot26Groups)
        {
            if (group.Value != (short)value) continue;
            group.Value = -1;
            Array.Clear(group.Marks);
        }
        return 0;
    }

    /// <summary>One of slot 26's two 12-byte entries: the actor (+0, -1 free), b (+2), a·256 (+4), 0 (+6) and the actor's y (+8).</summary>
    public sealed class Slot26Entry
    {
        public short Actor, Word2, Word4, Word6;
        public int Y;
    }

    public readonly Slot26Entry[] Slot26Entries = [new(), new()];

    /// <summary>The task id slot 26's routine started (an overlay halfword; never cleared by it).</summary>
    public short Slot26Task;

    /// <summary>
    /// Slot 26 add(task, actor, a, b) (0xe29386f35745521c), 3 sites. Task -2 stops the record running the stored id and
    /// returns when there is one. Otherwise (and for -2 when none runs), when no id is stored the first free record
    /// starts the task, the id is stored and both entries are freed (none free: neither); then the first free entry, if
    /// any, takes the actor, b, a·256 (16 bits), 0 and the actor's y.
    /// </summary>
    public void AddSlot26(FieldWorld world, int task, int actor, int a, int b)
    {
        if (task == -2 && FindTask(Slot26Task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (Slot26Task == 0 && StartTask(task) >= 0)
        {
            Slot26Task = (short)task;
            foreach (var free in Slot26Entries) free.Actor = -1;
        }
        var entry = Array.Find(Slot26Entries, candidate => candidate.Actor == -1);
        if (entry is null) return;
        entry.Actor = (short)actor; entry.Word2 = (short)b; entry.Word4 = (short)(a << 8); entry.Word6 = 0;
        entry.Y = world.Actor((short)actor).Position.Y;
    }

    // ---- slot 26: two groups (C 0x64ae41d116014019) -------------------------------------------------------------------

    /// <summary>One of slot 26's two 116-byte groups: a counter (+0), a value (+2; -1 when unset) and seven cleared bytes (+4 + 16k).</summary>
    public sealed class Slot26Group
    {
        public short Counter, Value;
        public readonly byte[] Marks = new byte[7];
    }

    /// <summary>The number of groups in use (a global byte) and the two groups.</summary>
    public byte Slot26Count;
    public readonly Slot26Group[] Slot26Groups = [new(), new()];

    /// <summary>
    /// The slot 26 routine(task, value), 7 sites. With no group in use it starts the task in the first free record (none:
    /// no start) and resets both groups (value -1, marks cleared). Then, while fewer than two are in use, the next takes
    /// the value with its counter 0.
    /// </summary>
    public void AddSlot26Group(int task, int value)
    {
        if (Slot26Count == 0)
        {
            StartTask(task);
            foreach (var group in Slot26Groups) { group.Value = -1; Array.Clear(group.Marks); }
        }
        if (Slot26Count >= 2) return;
        var next = Slot26Groups[Slot26Count];
        next.Value = (short)value; next.Counter = 0;
        Slot26Count++;
    }

    /// <summary>
    /// The overlay bit byte C0260 ORs bits into (its handlers' own): slot 26's 0x801578E4 and slot 31's 0x80157B12, the
    /// byte slot 31's task 6 launcher clears (<see cref="ToggleSlot31Task"/>; a store/load scan of the routines). One
    /// owner for both, since a slot's overlay holds only that slot's copy.
    /// </summary>
    public byte SetBitsByte;

    // ---- slot 27's task 10 -----------------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 27's launcher 0xf05985965a6802f7 (2 sites, task 10): stops the task if it runs. Otherwise starts it in the
    /// first free record (none: no record) and sets actor 83 up from actor 116: its position is actor 116's less 4096
    /// (16 script units) along x and y, its scale 1536 on every axis and its <see cref="FieldActor.RotationY"/> 896.
    /// </summary>
    public void ToggleSlot27Task(FieldWorld world, int task)
    {
        var target = world.Actor(83);
        var source = world.Actor(116);
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        target.Position.Set(source.Position.X - 4096, source.Position.Y - 4096, source.Position.Z);
        target.ScaleX = target.ScaleY = target.ScaleZ = 1536;
        target.RotationY = 896;
    }

    // ---- slot 27: actor yaw into a parameter block (0x195f67b1cd53c8e1) ---------------------------------------------

    /// <summary>
    /// actor_yaw_to_block(actor, block) (slot 27, 17 sites, actors 84..136): the looked-up actor's model y rotation
    /// (<see cref="FieldActor.RotationY"/>) becomes +0x0A of the block, and is returned zero-extended (the routine's v0).
    /// </summary>
    /// <remarks>The block is one of slot 27's 22-byte parameter blocks in its script data (u16 script address,
    /// expression 0x15); slot 27 hands the block at 0x91A8 to its effect launcher (0xc35afb05ed254f85) right after each
    /// write, which copies +0x08..+0x0C as the effect's rotation.</remarks>
    public int CopyYawToBlock(FieldWorld world, EventSlot slot, int actor, int block)
    {
        short yaw = world.Actor(actor).RotationY;
        WriteScriptHalf(slot, block + 0x0A, yaw);
        return (ushort)yaw;
    }

    // ---- slot 27: following an actor's yaw (C 0x4e0788b5d2f211ea) -----------------------------------------------------

    /// <summary>Slot 27: the actor (a global word), a halfword set to 16, a word cleared and the actor's yaw when the task started.</summary>
    public int YawActor, YawSixteen, YawZero, YawStart;

    /// <summary>
    /// The slot 27 routine(task, actor), 18 reached sites: when the task is not running and a record is free, starts
    /// it and stores the actor, 16, 0 and the actor's model yaw. Otherwise nothing.
    /// </summary>
    public void StartYawTask(FieldWorld world, int task, int actor)
    {
        var body = world.Actor(actor);
        if (FindTask(task) >= 0 || StartTask(task) < 0) return;
        YawActor = actor; YawSixteen = 16; YawZero = 0; YawStart = body.RotationY;
    }

    // ---- slot 28's three actors and emitters -------------------------------------------------------------------------------

    /// <summary>Slot 28's three actor entries (84 bytes apart from 0x80151C84): the actor id (+0), a halfword (+2) and a byte (+6).</summary>
    public readonly (short Actor, short Word2, byte Byte6)[] Slot28Actors = new (short, short, byte)[3];

    /// <summary>
    /// Slot 28's three 1,460-byte blocks (1,460 bytes apart from 0x80152B38, to 0x80153C54): halfwords +0, +4, +6 and
    /// +8, bytes +0x0A and +0x0B. Not the same memory as the particle emitter's <see cref="Slot28Emitters"/> (three
    /// 12-byte entries at 0x80151F38), its pool (0x80152580..0x80152A30) or <see cref="Slot28Burst"/>
    /// (0x80151FE0..0x80152580); checked against the addresses each routine builds.
    /// </summary>
    public readonly (short Word0, short Word4, short Word6, short Word8, byte Byte10, byte Byte11)[] Slot28Blocks = new (short, short, short, short, byte, byte)[3];

    /// <summary>
    /// The slot 28 launcher (0x46b18bf99ec6de4a; 4 sites, task 2): stops the task when it
    /// runs. Otherwise, when a record is free, it starts the task; the actor entries become actors 50, 53 and 56 with
    /// +2 and +6 cleared, and the blocks (106, 122, 2), (423, 335, 64) and (435, 271, 16) as (+0, +4, n) with +6 = 10,
    /// +8 = n, +0x0A = n and +0x0B = 0. With no free record nothing changes.
    /// </summary>
    public void ToggleSlot28(int task)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot28Actors[0] = (50, 0, 0); Slot28Actors[1] = (53, 0, 0); Slot28Actors[2] = (56, 0, 0);
        Slot28Blocks[0] = (106, 122, 10, 2, 2, 0);
        Slot28Blocks[1] = (423, 335, 10, 64, 64, 0);
        Slot28Blocks[2] = (435, 271, 10, 16, 16, 0);
    }

    // Slot 28's particle emitter and the box contact test its block routine uses. Established from the
    // routines' code (the user's allowed last resort) and written independently.
    /// <summary>
    /// One emitter pattern of slot 28's data (a 12-byte entry of the table at 0x80151844): how many particles it starts
    /// (+0x00) and, for each, a signed (x, y, z) offset in map units from the table of byte triplets at 0x801519E4 that
    /// its +0x08 indexes. The compiler reads the patterns from the installed slot.
    /// </summary>
    public sealed record EmitterPattern(short Count, sbyte[] Offsets);

    /// <summary>
    /// One of slot 28's three 12-byte emitter entries (0x80151F38). Its in-use byte (+0x00) is
    /// <see cref="EntryBytes12"/>, which C0123 also clears; here are +0x01 (a timer-like byte, 6 on start), the
    /// pattern (+0x02), the particle count (+0x04) and the first particle in <see cref="Slot28Particles"/> (+0x08, a
    /// pointer in retail).
    /// </summary>
    public sealed class Slot28Emitter
    {
        public byte Byte1, Pattern;
        public short Count;
        public int First;
    }

    /// <summary>One of the 50 particles of slot 28's pool (24 bytes from 0x80152580): a point in map units and the halfwords and bytes the emitter seeds.</summary>
    public sealed class Slot28Particle
    {
        public short X, Y, Z, Word6, Word8, WordC, WordE, Word10, Word12;
        public byte Byte14, Byte15, Byte16;
    }

    public const int Slot28PoolSize = 50;
    public readonly Slot28Emitter[] Slot28Emitters = [new(), new(), new()];
    public readonly Slot28Particle[] Slot28Particles = MakeSlot28Particles();
    /// <summary>The emitter's started word (0x80151B3C) and the number of pool particles handed out (0x80151B38).</summary>
    public int Slot28EmitterStarted, Slot28PoolUsed;

    private static Slot28Particle[] MakeSlot28Particles()
    {
        var particles = new Slot28Particle[Slot28PoolSize];
        for (int i = 0; i < particles.Length; i++) particles[i] = new Slot28Particle();
        return particles;
    }

    /// <summary>
    /// Slot 28's emitter (the routine C0172 calls at 0x801492A4): unless started, starts <paramref name="task"/> in a
    /// free record, frees the three entries, marks it started and empties the pool (no record free: none of this).
    /// Then, when the pool has room for the pattern (used + count &lt; 50) and an entry is free, the entry takes the
    /// pattern, its count and the next <c>count</c> pool particles; each particle starts at the actor's position
    /// (shifted right by 8, an arithmetic shift) plus its offset, with +0x06 = 5, +0x08 = 20, +0x10 = 128, +0x16 = 128
    /// and the rest 0.
    /// </summary>
    public void StartSlot28Emitter(FieldWorld world, int task, int actor, int pattern, EmitterPattern data)
    {
        if (Slot28EmitterStarted == 0 && StartTask(task) >= 0)
        {
            Array.Clear(EntryBytes12);
            Slot28EmitterStarted = 1;
            Slot28PoolUsed = 0;
        }
        if (Slot28PoolUsed + data.Count >= Slot28PoolSize) return;
        int entry = Array.IndexOf(EntryBytes12, (byte)0);
        if (entry < 0) return;
        var at = world.Actor(actor).Position;
        var emitter = Slot28Emitters[entry];
        EntryBytes12[entry] = 1; emitter.Byte1 = 6; emitter.Pattern = (byte)pattern; emitter.Count = data.Count; emitter.First = Slot28PoolUsed;
        Slot28PoolUsed += data.Count;
        for (int i = 0; i < data.Count; i++)
        {
            var particle = Slot28Particles[emitter.First + i];
            particle.X = (short)((at.X >> 8) + data.Offsets[3 * i]);
            particle.Y = (short)((at.Y >> 8) + data.Offsets[3 * i + 1]);
            particle.Z = (short)((at.Z >> 8) + data.Offsets[3 * i + 2]);
            particle.Word6 = 5; particle.Word8 = 20; particle.WordC = 0; particle.WordE = 0; particle.Word10 = 128; particle.Word12 = 0;
            particle.Byte14 = 0; particle.Byte15 = 0; particle.Byte16 = 128;
        }
    }

    // ---- slot 28: burst handler (0x089bdbf25e3eab32) over R4's Slot28Burst --------------------------------------------

    /// <summary>
    /// The handler of slot 28's burst (<see cref="StartSlot28Burst"/>), with the record's phase (+4), count (+6) and
    /// frames (+8). Phase 0: for 11 frames the display's x offset gains the low byte of shake halfword count &amp; 1, then
    /// phase 1 starts with the shake halfwords -1, 1, -1, 1; phase 1: 6 frames of that shake, then every frame the
    /// display offset is put back to 0, 0. Every frame each of the 24 particles is drawn as object resource 501 on a
    /// circle (x and z gain radius/64 times the cosine and sine of 170 × its index), its radius grows by its step and it
    /// climbs. Then, once the frames have passed 40, the task ends and the started halfword clears; otherwise they count.
    /// </summary>
    [FieldTaskHandler("slot28.burst", 0x089bdbf25e3eab32ul)]
    internal bool Slot28BurstHandler(FieldWorld world, int record)
    {
        short phase = RecordWords[record, 2], count = RecordWords[record, 3];
        if (phase == 0 && count >= 11)
        {
            RecordWords[record, 2] = 1; RecordWords[record, 3] = 0;
            Slot28BurstShake[0] = -1; Slot28BurstShake[1] = 1; Slot28BurstShake[2] = -1; Slot28BurstShake[3] = 1;
        }
        else if (phase == 1 && count >= 6) { world.DisplayX = 0; world.DisplayY = 0; }
        else if (phase is 0 or 1)
        {
            world.DisplayX = (sbyte)(world.DisplayX + (sbyte)Slot28BurstShake[count & 1]);
            RecordWords[record, 3]++;
        }
        for (int i = 0; i < Slot28Burst.Length; i++)
        {
            var particle = Slot28Burst[i];
            int angle = i * 170, radius = particle.Radius >> 6;
            Draws.Add(new TaskObject(Slot35BurstResource, (short)((particle.X >> 6) + (radius * Cosine(angle) >> 12)), (short)(particle.Y >> 6),
                (short)((particle.Z >> 6) + (radius * Sine(angle) >> 12)), new ScreenColor(particle.Red, particle.Green, particle.Blue)));
            particle.Radius = (short)(particle.Radius + particle.RadiusStep);
            particle.Y += particle.Climb;
        }
        if (RecordWords[record, 4] >= 41) { Slot28BurstStarted = 0; return false; }
        RecordWords[record, 4]++;
        return true;
    }

    /// <summary>Slot 28's overlay globals: an actor halfword (+0) and eight marks (+10 + 8k).</summary>
    public short Slot28Actor;

    public readonly short[] Slot28Marks = new short[8];

    /// <summary>
    /// Slot 28 start(task, actor, unused) (0x4dd9e413c24f4756), 3 sites: the record running the task, or else the first
    /// free one (which then takes the id at +0 and +14), gets +4..+12 cleared; the eight marks become -1 and the actor is
    /// stored. With no record the retail routine clears halfwords at address 4, not modelled. Task -2 reads a register
    /// the routine never set (no retail site passes it); it faults here.
    /// </summary>
    public void StartSlot28(int task, int actor)
    {
        if (task == -2) throw new InvalidOperationException("slot 28's start with task -2 reads an unset register");
        int record = FindTask(task);
        if (record < 0 && (record = StartTask(task)) >= 0) RecordWords[record, 7] = (short)task;
        Array.Fill(Slot28Marks, (short)-1);
        Slot28Actor = (short)actor;
        if (record < 0) return;
        for (int word = 2; word <= 6; word++) RecordWords[record, word] = 0;
    }

    /// <summary>
    /// Reads <paramref name="count"/> halfwords at a script address (expression 0x15) of <paramref name="slot"/>, as the
    /// routines that take a pointer to slot data do.
    /// </summary>
    private static short[] SlotHalfwords(EventSlot slot, int address, int count, string routine)
    {
        int offset = EventSlot.OffsetOf((ushort)address);
        if (offset < EventSlot.ScriptStart || offset + 2 * count > slot.ValidLength)
            throw new InvalidOperationException($"{routine}: data at {address:X4} lies outside slot {slot.Index}'s valid image");
        var values = new short[count];
        for (int i = 0; i < count; i++) values[i] = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(slot.Image.Span[(offset + 2 * i)..]);
        return values;
    }

    /// <summary>
    /// Slot 25's task 5 (0x020e9e9b05668a90): settles the camera. At a distance target of exactly 384 it ends; otherwise
    /// a distance of 385 or more comes in by 2, a yaw target of 0 or of 3585 and more (signed) turns by -8, and a pitch
    /// target of 385 or more comes down by 2. Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot25.camera_settle", 0x020e9e9b05668a90ul)]
    internal bool Slot25CameraSettle(FieldWorld world, int record)
    {
        var camera = world.Camera;
        if (camera.DistanceTarget == 384) return false;
        if (camera.DistanceTarget >= 385) camera.DistanceTarget -= 2;
        if (camera.YawTarget >= 3585 || camera.YawTarget == 0) camera.YawTarget -= 8;
        if (camera.PitchTarget >= 385) camera.PitchTarget -= 2;
        return true;
    }

    /// <summary>
    /// The camera turn of slot 25's tasks 6..9: at a yaw target of exactly <paramref name="stop"/> the task ends;
    /// above it the yaw turns down by <paramref name="step"/>; below it nothing changes.
    /// </summary>
    private static bool YawDownTo(FieldWorld world, int stop, int step)
    {
        var camera = world.Camera;
        if (camera.YawTarget == stop) return false;
        if (camera.YawTarget > stop) camera.YawTarget -= (short)step;
        return true;
    }

    /// <summary>Slot 25's task 6 : the yaw down to 2560 by 16. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot25.yaw_to_2560", 0x956bf0dee3c97b01ul)]
    internal bool Slot25YawTo2560(FieldWorld world, int record) => YawDownTo(world, 2560, 16);

    /// <summary>Slot 25's task 7: the yaw down to 1536 by 8. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot25.yaw_to_1536", 0xee32e7130f492984ul)]
    internal bool Slot25YawTo1536(FieldWorld world, int record) => YawDownTo(world, 1536, 8);

    /// <summary>Slot 25's task 8: the yaw down to 512 by 8. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot25.yaw_to_512", 0x59326dd2c69e3c2eul)]
    internal bool Slot25YawTo512(FieldWorld world, int record) => YawDownTo(world, 512, 8);

    /// <summary>Slot 25's task 9: the yaw down to 1024 by 32. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot25.yaw_to_1024", 0x5c62e8df915cc1e3ul)]
    internal bool Slot25YawTo1024(FieldWorld world, int record) => YawDownTo(world, 1024, 32);

    /// <summary>Slot 25's task 10: the camera's distance target out by 4 until it reaches 584 (then the task ends), the
    /// yaw target turning down by 16 while it is 65 or more. Established from the handler's code (the user's allowed last
    /// resort).</summary>
    [FieldTaskHandler("slot25.pull_back", 0xf5b608d37e576862ul)]
    internal bool Slot25PullBack(FieldWorld world, int record)
    {
        var camera = world.Camera;
        if (camera.DistanceTarget >= 584) return false;
        camera.DistanceTarget += 4;
        if (camera.YawTarget >= 65) camera.YawTarget -= 16;
        return true;
    }

    /// <summary>Slot 25's task 16: the display offset's x is -1 or 1 by <see cref="FieldWorld.HandlerPhase"/> (the handler's
    /// third argument: -1 when it is not 0) and its y 0, every frame: a one-pixel judder. Established from the handler's
    /// code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot25.judder", 0x96425f60c6f0e3eaul)]
    internal bool Slot25Judder(FieldWorld world, int record)
    {
        world.DisplayX = (sbyte)(world.HandlerPhase != 0 ? -1 : 1);
        world.DisplayY = 0;
        return true;
    }

    /// <summary>Slot 25's task 21: <see cref="EffectLevel"/> falls by 384 a frame; once below 1024 it clears var[0]; once
    /// below 0 it becomes 0 and the task ends. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot25.level_fall", 0x6204f59ee8b8b534ul)]
    internal bool Slot25LevelFall(FieldWorld world, int record)
    {
        EffectLevel -= 384;
        if (EffectLevel < 1024) world.Variables[0] = 0;
        if (EffectLevel >= 0) return true;
        EffectLevel = 0;
        return false;
    }

    /// <summary>
    /// Slot 25's task 20 (0xf65ed0faf3975b9d): the actor <see cref="StartWithValue"/> named (<see cref="TaskValue"/>) turns
    /// about y by 128 a frame and its model's x and z scale become 4096 - the counter (<see cref="TaskCount2"/>, read before
    /// it grows by 128); once the counter passes 4096 it clears var[0] and ends. Established from the handler's code (the
    /// user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot25.spin_shrink", 0xf65ed0faf3975b9dul)]
    internal bool Slot25SpinShrink(FieldWorld world, int record)
    {
        int id = IdIndex(Tasks[record]);
        var actor = world.Actor(TaskValue[id]);
        int before = (ushort)TaskCount2[id];
        TaskCount2[id] += 128;
        actor.RotationY += 128;
        actor.ScaleX = actor.ScaleZ = (short)(4096 - before);
        if (TaskCount2[id] <= 4096) return true;
        world.Variables[0] = 0;
        return false;
    }

    /// <summary>
    /// Slot 25's task 22 (0x880ad6cecdd5c480): the actor <see cref="StartWithValue"/> named grows: its model's x and z scale
    /// become the counter (<see cref="TaskCount2"/>, read before it grows by 48) and its y scale 8192 - the counter; once
    /// the counter passes 4096 it clears var[0] and ends. Established from the handler's code (the user's allowed last
    /// resort).
    /// </summary>
    [FieldTaskHandler("slot25.stretch", 0x880ad6cecdd5c480ul)]
    internal bool Slot25Stretch(FieldWorld world, int record)
    {
        int id = IdIndex(Tasks[record]);
        var actor = world.Actor(TaskValue[id]);
        int before = (ushort)TaskCount2[id];
        TaskCount2[id] += 48;
        actor.ScaleX = actor.ScaleZ = (short)before;
        actor.ScaleY = (short)(8192 - before);
        if (TaskCount2[id] <= 4096) return true;
        world.Variables[0] = 0;
        return false;
    }

    /// <summary>
    /// Slot 25's task 1 (0x706d5b8d364bd445): every frame 32 colours of the field's colour tables become 0 (transparent), each at
    /// x = r % 256 and line 480 + r' % 16 for two fresh draws of the game's random generator (not reproduced:
    /// <see cref="FieldWorld.NextRandom"/>): a dissolve. The task runs on. Established from the handler's code (the user's
    /// allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot25.dissolve", 0x706d5b8d364bd445ul)]
    internal bool Slot25Dissolve(FieldWorld world, int record)
    {
        for (int i = 0; i < 32; i++)
        {
            int x = world.NextRandom(32768) % 256, y = ClutEdit.FirstRow + world.NextRandom(32768) % 16;
            Draws.Add(new TaskClutEdit(new ClutEdit(x, y, 1, 1, ClutOperation.Fill, 0)));
        }
        return true;
    }

    /// <summary>
    /// Slot 25's palette pulse launcher (0x64658cbe538065bd; two copies at 0x8014B4D0 and 0x8014C1C8, the same code over
    /// the same globals; task): starts the task in the first free record (no check that it runs) with its counter
    /// (record +0x04) 0, and keeps a copy of colour row 480 in memory for the pulse. The pulse writes that copy back over
    /// the same colours every frame, so here it edits video memory in place (equivalent while nothing else writes them).
    /// Established from the routine's code (the user's allowed last resort).
    /// </summary>
    public void StartSlot25Pulse(int task)
    {
        int record = StartTask(task);
        if (record >= 0) RecordWords[record, 2] = 0;
    }

    /// <summary>
    /// Slot 25's palette pulse, task 11 (0x2453d8ac7dbdbf7f), over colours 48..63 of row 480 and its counter (record +0x04): for
    /// counts 0..30 they brighten (<see cref="ClutOperation.StepUp"/>); at count 31 actors 57 and 58 take a white shade
    /// (model +0x04..+0x07: 255, 255, 255, 33); from 31 on they darken (<see cref="ClutOperation.StepDown"/>). The
    /// counter then grows; at 64 the task ends. Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot25.pulse", 0x2453d8ac7dbdbf7ful)]
    internal bool Slot25Pulse(FieldWorld world, int record)
    {
        int count = RecordWords[record, 2];
        if (count >= 64) return false;
        if (count == 31)
            foreach (int id in (ReadOnlySpan<int>)[57, 58])
            {
                var actor = world.Actor(id);
                actor.ShadeRed = actor.ShadeGreen = actor.ShadeBlue = 255; actor.ShadeCode = 33;
            }
        Draws.Add(new TaskClutEdit(new ClutEdit(48, ClutEdit.FirstRow, 16, 1, count < 31 ? ClutOperation.StepUp : ClutOperation.StepDown)));
        RecordWords[record, 2] = (short)(count + 1);
        return true;
    }

    /// <summary>Slot 25's leader mark (0x80151554..58, map units) and camera copy (0x8015155A..5E: the auxiliary vector's
    /// low halfwords), which task 14's launcher records.</summary>
    public short Slot25MarkX, Slot25MarkY, Slot25MarkZ, Slot25CameraA, Slot25CameraB, Slot25CameraC;

    /// <summary>
    /// Slot 25's launcher of task 14 (0x98a6caffcbf98b08; task): a running task stops. Otherwise, when a record is free,
    /// it starts with record +0x04 = 60 and +0x06 = 120, and records the leader's position in map units (rounded toward
    /// zero) and the low halfwords of the camera's applied auxiliary vector (+0x94, +0x98, +0x9C). Established from the
    /// routine's code (the user's allowed last resort).
    /// </summary>
    public void StartSlot25Mark(FieldWorld world, int task)
    {
        if (FindTask((short)task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        var leader = world.Leader.Position;
        Slot25MarkX = (short)(leader.X / 256); Slot25MarkY = (short)(leader.Y / 256); Slot25MarkZ = (short)(leader.Z / 256);
        RecordWords[record, 2] = 60; RecordWords[record, 3] = 120;
        var aux = world.Camera.AuxiliaryApplied;
        Slot25CameraA = (short)aux.X; Slot25CameraB = (short)aux.Y; Slot25CameraC = (short)aux.Z;
    }

    /// <summary>
    /// Slot 25's palette flash, task 15 (0x1ba7013f54e4f271), over all of colour row 480 and its counter (record +0x04): below
    /// 64, on even counts the row brightens (<see cref="ClutOperation.StepUp"/>); at 64 the camera's shade colour
    /// (<see cref="FieldCamera.ShadeRed"/>…) and the six actors whose ids the slot keeps at 0x80151040 (read from the
    /// installed slot) take white (255, 255, 255, 33); from 64 on, on odd counts it darkens
    /// (<see cref="ClutOperation.StepDown"/>). The counter then grows; at 128 the task clears var[0] and ends.
    /// Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot25.flash", 0x1ba7013f54e4f271ul)]
    internal bool Slot25FlashHandler(FieldWorld world, int record)
    {
        int count = RecordWords[record, 2];
        if (count >= 128) { world.Variables[0] = 0; return false; }
        if (count == 64)
        {
            var camera = world.Camera;
            camera.ShadeRed = camera.ShadeGreen = camera.ShadeBlue = 255; camera.ByteB7 = 33;
            var slot = RunningSlot ?? throw new InvalidOperationException("the flash runs outside RunTasks");
            for (int i = 0; i < 6; i++)
            {
                var actor = world.Actor(System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(slot.Image.Span[(0x0C040 + 2 * i)..]));
                actor.ShadeRed = actor.ShadeGreen = actor.ShadeBlue = 255; actor.ShadeCode = 33;
            }
        }
        if (count < 64 && count % 2 == 0) Draws.Add(new TaskClutEdit(ClutEdit.Row(0, ClutOperation.StepUp)));
        if (count >= 64 && count % 2 == 1) Draws.Add(new TaskClutEdit(ClutEdit.Row(0, ClutOperation.StepDown)));
        RecordWords[record, 2] = (short)(count + 1);
        return true;
    }

    /// <summary>
    /// Slot 25's task 14 (0x86f6b5feed5e71da), a camera move over the marks its launcher took (<see cref="StartSlot25Mark"/>) and
    /// its two counters a (record +0x04, from 60) and b (+0x06, from 120). With b at 0 it ends. While a is 0 or more,
    /// the focus target moves from (592, -176, 832) toward the leader's mark by a / 60 (each axis
    /// 592 + (mark - 592) × a / 60, and so on), and the auxiliary target becomes the recorded camera words with the second
    /// lowered by 2 (kept); both target only (<see cref="FieldCamera.TargetOnly"/>). Below -31, while b is 0 or more, the
    /// auxiliary target moves from (592, -320, 656) toward the recorded words by b / 120 and b falls by 1. Each frame a
    /// falls by 1. Divisions round toward zero; values are kept as 16 bits. Established from the handler's code (the
    /// user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot25.camera_mark", 0x86f6b5feed5e71daul)]
    internal bool Slot25CameraMark(FieldWorld world, int record)
    {
        short a = RecordWords[record, 2], b = RecordWords[record, 3];
        if (b == 0) return false;
        static short Toward(int from, int to, int part, int whole) => (short)(from + (to - from) * part / whole);
        var camera = world.Camera;
        if (a >= 0)
        {
            camera.SetFocus(Toward(592, Slot25MarkX, a, 60), Toward(-176, Slot25MarkY, a, 60), Toward(832, Slot25MarkZ, a, 60), FieldCamera.TargetOnly);
            Slot25CameraB -= 2;
            camera.SetAuxiliary(Slot25CameraA, Slot25CameraB, Slot25CameraC, FieldCamera.TargetOnly);
        }
        else if (a < -31 && b >= 0)
        {
            camera.SetAuxiliary(Toward(592, Slot25CameraA, b, 120), Toward(-320, Slot25CameraB, b, 120), Toward(656, Slot25CameraC, b, 120), FieldCamera.TargetOnly);
            RecordWords[record, 3] = (short)(b - 1);
        }
        RecordWords[record, 2] = (short)(a - 1);
        return true;
    }

    /// <summary>Slot 25's orbit globals: an angle (0x80151980), a turn (0x80151984) and a length (0x80151988), which its
    /// launcher at 0x8014CFD8 (no reached script calls it) sets from render points A and B as slot 24's angle task does.</summary>
    public int Slot25OrbitAngle, Slot25OrbitTurn, Slot25OrbitLength;

    /// <summary>
    /// Slot 25's task 17 (0x4e099a57a9a8b576): render point A circles point B. The render block's mode bytes become
    /// <see cref="FieldWorld.Render15136"/> = 2, +0x17E = 1, +0x17D = 0; with h = cos(angle) × length / 4096, point A is
    /// (B.x + sin(turn) × h / 4096, B.y - sin(record +0x04) × length / 4096, B.z - cos(turn) × h / 4096). Once the turn
    /// is 2048 the task clears var[0] and ends; otherwise the turn grows by 128 and the length falls by 4. Established
    /// from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot25.orbit", 0x4e099a57a9a8b576ul)]
    internal bool Slot25Orbit(FieldWorld world, int record)
    {
        world.PlaceRenderPointOrbit(RecordWords[record, 2], Slot25OrbitAngle, Slot25OrbitTurn, Slot25OrbitLength, 1);
        if (Slot25OrbitTurn == 2048) { world.Variables[0] = 0; return false; }
        Slot25OrbitTurn += 128;
        Slot25OrbitLength -= 4;
        return true;
    }

    /// <summary>Slot 25's task 18 (0x73c3b0af43bbf31b): render point A placed as task 17 places it (<see cref="FieldWorld.PlaceRenderPointOrbit"/>)
    /// without turning, while the length grows by 4 and the record's counter (+0x0A) by 2; at a counter of 64 the task
    /// clears var[0] and ends. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot25.orbit_out", 0x73c3b0af43bbf31bul)]
    internal bool Slot25OrbitOut(FieldWorld world, int record)
    {
        if (RecordWords[record, 5] == 64) { world.Variables[0] = 0; return false; }
        world.PlaceRenderPointOrbit(RecordWords[record, 2], Slot25OrbitAngle, Slot25OrbitTurn, Slot25OrbitLength, 1);
        Slot25OrbitLength += 4;
        RecordWords[record, 5] += 2;
        return true;
    }

    /// <summary>
    /// Slot 25's floor switch, object handler 13 (0xab6bc24a7dab0103), over the switch's state (<see cref="FieldActor.Byte49"/>)
    /// and timer (<see cref="FieldActor.Word4A"/>). In state 0, while flag 69 is clear, the leader stepping on it (within
    /// 16 map units in x and z, standing 96 above it, the switch not above y -95) presses it: state 1, timer 32 and
    /// <see cref="FieldWorld.ServiceByte7C"/> 38. In state 1 its +0x54 holds -256 and the timer runs down; at 0 the
    /// byte becomes 0xFE, the switch is up again and its press count (<see cref="Slot25Bytes"/>, by id 112..115) grows,
    /// and once the counts are 3, 2, 1, 3 it requests entry 111 (<see cref="FieldWorld.RequestEvent"/>). Established from
    /// the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot25.switch", 0xab6bc24a7dab0103ul)]
    internal bool Slot25Switch(FieldWorld world, int record)
    {
        var floor = world.Actors[record];
        if (floor.Byte49 == 0)
        {
            if (world.Flags[69] != 0) return true;
            var leader = world.Leader.Position;
            var at = floor.Position;
            if (Math.Abs(leader.X / 256 - at.X / 256) > 16 || leader.Y / 256 != at.Y / 256 - 96 || Math.Abs(leader.Z / 256 - at.Z / 256) > 16
                || at.Y / 256 < -95) return true;
            floor.Byte49 = 1; floor.Word4A = 32;
            world.ServiceByte7C = 38;
            return true;
        }
        if (floor.Byte49 != 1) return true;
        floor.Word54 = -256;
        if (--floor.Word4A != 0) return true;
        world.ServiceByte7C = 0xFE;
        floor.Byte49 = 0;
        Slot25Bytes[floor.Id - 112]++;
        if (Slot25Bytes[0] == 3 && Slot25Bytes[1] == 2 && Slot25Bytes[2] == 1 && Slot25Bytes[3] == 3) world.RequestEvent(111, -1, -1);
        return true;
    }

    /// <summary>
    /// Valeria Chateau task 9 (0xc7acfb8320ce7061, slots 3, 4, 41): turns actor 115's model yaw by +48 (record +0x06 == 0)
    /// or -48 (otherwise) each frame for 29 frames (count 0..28), then clears var[0] and ends. Established from 0x80151F40.
    /// </summary>
    [FieldTaskHandler("slot3.turn_actor115", 0xc7acfb8320ce7061ul)]
    internal bool Slot3TurnActor115(FieldWorld world, int record)
    {
        var actor = world.Actor(115);
        actor.RotationY = (short)(actor.RotationY + (RecordWords[record, 3] == 0 ? 48 : -48));
        int count = RecordWords[record, 2];
        RecordWords[record, 2] = (short)(count + 1);
        if (count < 28) return true;
        world.Variables[0] = 0;
        return false;
    }

    /// <summary>
    /// Slot 7's wipe task (0x50f20ea8bd0d8aa1, task 21 at 0x80152590): the band the wipe closes over the screen.
    /// The band is a rectangle the handler draws into the overlay's own command list every frame; its shape comes
    /// from two words of the slot's own data, its height (0x80159484, image offset 0x14484) and its x (0x80159480,
    /// image offset 0x14480), 320 each in slot 7's data section. Each frame the height falls by 64 until it stops at
    /// 4, and then the x falls by 64 as well; once the x has passed 0 the wipe is done, and the handler writes
    /// <c>var[0]</c> (the variable bank's first word, 0x800F6870), which is the handshake the scripts wait for: the
    /// caption routine's last branch sets <c>var[0]</c> to 1 and waits for it to clear.
    /// </summary>
    /// <remarks>
    /// Read from the handler's code at slot 7 +0xD590: the height is lowered and clamped to 4 first, the x follows
    /// only once the height has reached it, and the write to the variable bank goes through the routine at
    /// 0x80153BB8 (<c>variable[index] = value</c>) with the index 0. The handler does not end its own task: the
    /// script stops it with a second toggle.
    /// </remarks>
    [FieldTaskHandler("slot7.wipe", 0x50f20ea8bd0d8aa1ul, 0xf1aaabc848a32bcdul)]
    internal bool Slot7Wipe(FieldWorld world, int record)
    {
        if (Slot7WipeHeight < 0 && RunningSlot is { } slot)
        {
            var image = slot.Image.Span;
            Slot7WipeHeight = BinaryPrimitives.ReadInt32LittleEndian(image[0x14484..]);
            Slot7WipeX = BinaryPrimitives.ReadInt32LittleEndian(image[0x14480..]);
        }
        Slot7WipeHeight -= 64;
        if (Slot7WipeHeight < 4) Slot7WipeHeight = 4;
        if (Slot7WipeHeight != 4) return true;
        Slot7WipeX -= 64;
        if (Slot7WipeX >= 0) return true;
        Slot7WipeX = 0;
        world.Variables[0] = 0;
        return true;
    }

    /// <summary>
    /// Slot 7's wipe band: the height (the slot's word at 0x80159484) and the x (0x80159480), -1 until the slot's
    /// data section has been read.
    /// </summary>
    public int Slot7WipeHeight = -1, Slot7WipeX = -1;

    /// <summary>
    /// 3-slot object handler (0x033c714b86593483, e.g. slot 45 task 27 @ 0x8014EEB4): spins the actor's model yaw by +32
    /// and grows ScaleX and ScaleZ by +256 each frame up to 4096. Runs until stopped.
    /// </summary>
    [FieldTaskHandler("slot45.spin_scale", 0x033c714b86593483ul)]
    internal bool Slot45SpinScale(FieldWorld world, int record)
    {
        var actor = world.Actors[record];
        actor.RotationY = (short)(actor.RotationY + 32);
        actor.ScaleX = (short)Math.Min(4096, actor.ScaleX + 256);
        actor.ScaleZ = (short)Math.Min(4096, actor.ScaleZ + 256);
        return true;
    }

    /// <summary>
    /// Pure GPU ordering-table / GTE / UV-scroll overlay draw tasks that stay active until the script stops them.
    /// </summary>
    [FieldTaskHandler("overlay.gpu_overlay",
        0x3edf296844f5f4e6ul, 0x558d93f5710c7648ul, 0x60d8739fe076e028ul,
        0x1db60d243854cfe9ul, 0xddd88aa864b58099ul, 0xd4f833dac403491dul, 0x83649cae4951c599ul,
        0x49295b38d288ee26ul, 0x4a096bbbb4de5bb9ul, 0x76bfe2d393dd90abul,
        0x2fc098f91010881dul, 0x8662cb04b5249e77ul, 0xf555b158100f8caeul, 0x5ddb34e7f323f190ul,
        0x381442275c0cc470ul, 0x0d2ca85c1402747aul, 0x80da822715738289ul, 0x454621440fe97743ul,
        0x2fd1f8d191d21e56ul,
        0x8e0730dbe09f5b63ul, 0x04788c29617c9de4ul, 0x6cdb0d520585785dul, 0x01141434a8c80558ul,
        0x1b37208f6ce527f4ul, 0x08538472683a3ec4ul, 0xbffc0c6385ba89c5ul, 0x01d0ebc8b8636e0eul,
        0x0976ff63e476579ful, 0x82b4ec8e20300a59ul, 0x05ae986002aaadc9ul, 0x37343904c8e29622ul,
        0xa47929682f87432eul, 0x0cb503db5402ce51ul, 0x33d332a77365f744ul, 0x1a8099bfd5fa10f4ul,
        0x3692239311338691ul, 0xbf31fd2b3804b1d0ul, 0xb31be57bdbc6a5b2ul, 0xdec83efce03f6c18ul,
        0x7c7d579518b0147bul, 0xb0f81154e1cb0746ul, 0xb90c260afc6b338cul, 0xa1923e129a8fb24cul,
        0x671964b409d67601ul, 0x231ab9abd621ded1ul, 0x85c2b3297300a963ul, 0xb130339ce864a5c7ul,
        0xda130624325dae4dul, 0x92a57de0e4d52eb2ul, 0x9a159eb7139ccec7ul, 0x529c42207a8ece9cul,
        0xcaa55b8e45f32b44ul, 0xfe53d7ec15875147ul, 0x44f382326624c6b6ul, 0x00833cee8d7bf2b0ul,
        0x48b9980e1731bfecul, 0x624e8e72c45e240aul,
        0x4cfd99a1dadb1f8aul, 0xee71ae596f562bcful, 0xb45ff1cc98116c0eul,
        0xba7c933f294d9d1aul, 0x5e2cf57d982720ccul, 0xcadebc91c215a39ful, 0x79e893e8b69482f8ul,
        0x3ddbb42a2df0477ful, 0xa2f4554104c469f5ul, 0x8d52afed04a6d252ul, 0xc42e98a9b3cd9464ul,
        0x242850d890400844ul, 0x484b6bfcbfb512cdul, 0x475c7fc14494b3fdul, 0x17cc317ab4751ad8ul,
        0xbca993a92eab9c65ul, 0x6c7dd0067790e931ul, 0x872c214c0f290750ul, 0xd43ba193dd57f2ceul,
        0x42ab3ec4eba380d5ul, 0xc7475b64dfc09a67ul, 0x6ed37dda7c337965ul, 0xa8b1c7182d34aa24ul,
        0x8619599e98c6f49aul, 0xd77ef3f776fa4595ul, 0x1875319626b4ffc4ul, 0xeab11c2b49ab4446ul,
        0x1fb032285380d5caul, 0x76fbda1313683a20ul, 0xba4eda021cd949f9ul, 0x55ca313109ab22e0ul,
        0xd9b4ae311188adf3ul, 0x37da8ca8650ffef4ul, 0x2108974fc954f505ul, 0x46263139672c1777ul,
        0x8c563ef1e3273367ul, 0xdfe73b9c15cac6aaul, 0x6cc51cdbd3285e89ul, 0x80b3927d8f792024ul,
        0xb410470909b61165ul, 0x02ee9345320a5c2ful, 0x6db45b5faca9064bul, 0x42f69d966025c52eul,
        0x710fae1dff74b718ul, 0x6faf93834ddf3896ul, 0xaed65725510df756ul, 0xd74568e1baa1dbf4ul,
        0xc6d283387d4bb78dul, 0xaa251a35a292f29eul, 0x93139e3d82569631ul, 0xde53ecad05a9bf91ul,
        0x067a4fc6cecf1c1ful, 0xc5e462214cc8dd74ul, 0x77e197a4212eb805ul, 0xa4013ab72029e060ul,
        0x400d6c04ab024bf5ul, 0x441da7d18db78e50ul, 0x80e6119c057b9ddeul, 0xd38a8da364195d73ul,
        0xc0a56b50008894f5ul, 0x7a4cd8156436921eul, 0xcfd7902d5107ac9ful, 0x7c18f3d2206c1a86ul,
        0x5a447a852e86c47ful, 0xee82134001a8d5ceul, 0x9bb9c11f67108ed9ul, 0x381d884d861e7d5dul,
        0xa4c448ae3e706abaul, 0xcbf1fc130be3e469ul,
        0x9fd28e2223a7438ful, 0xfb089a4a814e6be3ul, 0x56ed48b0da9be459ul,
        0x61ba64084c225490ul, 0x0a1f18bc69f538c6ul, 0x6d2841c8ab1156beul,
        0x714cbc3efd47cb99ul, 0xe38e0a33d61a88eaul, 0x482bc1b71f879574ul, 0x04e708431ef31102ul,
        0xbd1b52a4f03d5a7ful, 0x3d4802f24732b6faul, 0xea347fecef8b9227ul, 0xa5f40f38be789cddul,
        0xd99a1d24448738aaul, 0x8bdaa03b545e72adul, 0x4f62c3acac809239ul, 0xad62823ba03a5b14ul,
        0x4eaf14849b2ea446ul, 0xa0534b99ce72c825ul, 0x08567995a7c48810ul, 0xc09c428ffafa7f7cul,
        0x2a89c9e0146927aaul, 0xa73ab10e8196476ful, 0x2549127d2ed89a08ul, 0x8d385da621b0f05aul,
        0xcf50bad27e0ed7aeul, 0xf3c1258ed204741eul, 0xba5678663afaafc6ul, 0x98623f15032b724aul,
        0x1630560437fa2fdbul, 0xd441d54f9d872e54ul, 0x0c0e29b6d3115f14ul, 0xfe9121f4865a81d9ul,
        0xd4d7dcda18307580ul, 0xa88178b2c34a4794ul, 0x00939cc8f9a55a1eul, 0x930301adff239aa4ul,
        0x4b6dd818c5ac46bcul, 0x52e7dfdb7f171dd0ul, 0x7fa5b5960ad2796eul, 0x2d7d31d5a7c43bccul,
        0xcc4a0d5dd1f22710ul, 0xcfa44c64cb3c8de2ul, 0x971448675e5fbd87ul, 0x9edb870feaa39691ul,
        0x8e05a21c25f95956ul, 0x9ee98f9b85bfbdc5ul, 0x1fa85f3690846c29ul, 0x7cb82e8031c281a8ul,
        0xf4b32c5c85df2df3ul, 0x27678e10ae09d1b6ul, 0xe60e12b49afaed74ul, 0xce2c7bff21c03799ul,
        0xcf57130afc125298ul, 0x9c8f4d36856380bbul, 0x8755024036309656ul, 0x06554acab774e92eul,
        0x6ec18850ce84a114ul, 0x923a48b3d291d46dul, 0xa358d4eea2443a0dul, 0xaba3f49520e399daul,
        0x6bd4091b9c4b3ff3ul, 0x4e37ea4bf2617b10ul, 0xa6cee0c2d74fe752ul, 0x14e63e400b25e07ful,
        0x447b65d7a184af13ul, 0x0319971abfa4fa66ul, 0xe6760ee2a21eebe2ul, 0x640317e6a7080c33ul,
        0x482f05d29fc9ede8ul, 0x6f55b1d30b99389eul, 0x6d84d2d03344a23cul, 0xf2b50b55ebf0c6dful,
        0xf4264473be3c661eul, 0x91e90c80bb9cf7a7ul, 0xcabf32c85d20e44dul, 0x78c9e5563fd8a752ul,
        0x1bd9647d63eb5036ul, 0x81b0bccfb4a8f21eul, 0xb868a9fb3e3b57cbul, 0x99cc8e90006b1323ul,
        0x149ea9647eba5e67ul, 0xe17990112ba84e60ul, 0x60ef73dd5eaa87ddul, 0xade56d3282ddfce8ul,
        0x228da393967862b8ul, 0x9c25a8aa5f7cd9dbul, 0x6451c87f03a0b37cul, 0x861b21c23db6ae9cul,
        0x9c35bf38d5faa1eful, 0xad58815cc8670510ul, 0xbcd4210c753f8c51ul, 0xb045b49c27a81a1eul,
        0x6645d359740b8b6eul, 0x7d15b1a1bfdcfbb2ul, 0xd3e214a7e45ede64ul, 0x0f379ba5a87d2cf4ul,
        0xd12a2ea9839cacd5ul, 0x86b31b4f245fdb07ul, 0x6a8224c8b7cac5f7ul, 0xb379d86a8ded7810ul,
        0x5f9f4be47b41fffcul, 0x76b40ad2a2e8a423ul, 0x3abb5544f6846409ul, 0x6a4ff90436178268ul,
        0x1183a2c07fd8fda8ul, 0x66740cb6da46b765ul, 0x54e07415e753bcc1ul, 0xf5fd7ac5ffa64650ul,
        0x6632a878bd74ef9ful, 0x6d33c3d2b22fc69eul, 0x24b9b86e11be70b3ul, 0xa169e742eef19d10ul,
        0xd0e57fe265b17350ul, 0x614e42fb9661c0f9ul, 0xb927e4fbb990b85cul, 0xac4b52a72d8804b8ul,
        0x97c887ff03ba69c2ul, 0x473075f6faff0f72ul, 0x47ccaadb7990b945ul, 0xaf5bfb0fc08b85bcul,
        0x1670a28b9e51da61ul, 0x454f667defa9ce3dul, 0x3c763a0c6c09e611ul, 0xfce939445c808a21ul,
        0x81fac653a8815a39ul, 0xd6c18266f9666ce7ul, 0x0bb3144bad7096baul, 0xb2067ebbafe816a7ul,
        0xe0233b435e73a11bul, 0xd41f8e2f78b6dabbul, 0xd3ec5f13cd3a1f05ul, 0x787b527968b7f615ul,
        0xa6091999c2c3c3bdul, 0xf6e9d0f07e507096ul, 0xdf5cc5aa42c42528ul, 0x622b82895b6b7a0dul,
        0xfc75b7679ee3e5b2ul, 0xb8064130a6978f55ul, 0xac04ecfac767b0b3ul, 0x2f0641c58a3b0412ul,
        0x8a92587156ec0f82ul, 0xa7137908d0eff032ul, 0x8411607360bcb957ul, 0xb11f505d81ce1469ul,
        0x39ab3eb7a58712bbul, 0xf6b198bd7891434ful, 0xcc81252e7a997218ul, 0xab5c743d5c3660baul,
        0xa2da37a863aaa660ul, 0x7bb2fe321957699ful, 0x1b929fd2c4291b53ul, 0x24d403c6813232faul,
        0x4ab03f55bf185757ul, 0x8c3a2d7fdba7686ful, 0xe297f7f684f6d3a0ul, 0x92758311a91f17abul,
        0x8cc0b79366109f3bul, 0xad6063246c09a8a6ul, 0xd10366b9950ae098ul, 0x2bac6282e349865cul,
        0xdc42bc415ca19969ul, 0xecf3dec5466982e7ul, 0x2b2932b0f596eb42ul, 0x761c3871c7ab0daaul,
        0x62c12cfe3db4015cul, 0xa4921d2b27d5d138ul, 0x3e116e7b89da5e4bul, 0xf2715c6efcbf6f00ul,
        0x7cf8c4b6fffe21daul, 0x1f4e0fbf3a7f22daul, 0x57c2eaa598f4456aul, 0x28033f3e74b86dc0ul,
        0x1ba9664f0a254d7cul, 0x22b24a60c96e6d5aul, 0xda43469c7042980aul, 0x924357bbf892d91ful,
        0xbb330912a0c9568ful, 0x5bed14c86abfaf23ul, 0xcb6f68066a163b74ul, 0x31303bbdeee9d378ul,
        0xa0f9c8b5a0d28f37ul, 0x4447d6cdf6bbdd8bul, 0x0ce376ba81602ea2ul, 0x2b97b38d7f72e144ul,
        0x1fc325d8092e2f35ul, 0x960cc4cc0a3d7cf9ul, 0x6bec6e7eb1d4f409ul, 0x0c05555d6de39027ul,
        0x449d3bafb5bba631ul, 0xddb238a09ad5f808ul, 0x9625df480c8cac54ul, 0x18961120677ac7b5ul,
        0x2509f551bd22ba9aul, 0x4dcbc1f17fc68c6cul, 0x74f8cacdc2feec47ul, 0x53a84f4cdaba0bedul,
        0x2b9c45cbd839dac2ul, 0x4d6c6d8c3a2ea612ul, 0x9e4492df2a8ecb26ul, 0x41e25fc00cea2494ul,
        0xb16a8dea56acba8dul, 0x025309db56e60320ul, 0x97001df5cc737726ul, 0x71c5eac0d6bce47bul,
        0x9d7371acbaf5287bul, 0x34821f6ce08de2b3ul, 0xe6de9d0c435c8dacul, 0x40d8d24f0891df1ful,
        0x5cbf8571c95f5684ul, 0xa428bc5c70242a4eul, 0x0118a6e7c9c7d8adul, 0xe4ec33db7f937698ul,
        0x41cea713bb93152aul, 0x9306e039e1aafb35ul, 0x613ed48b0ac63f8aul, 0x30e15b79e7bce46aul,
        0x832f7391f84c1fd1ul, 0x8ee3c513f906077aul, 0xfa847b2d2ab7caa3ul, 0x6666334a2afedc2ful,
        0x8db3260fe6236352ul, 0xa429127918e4d63bul, 0x6e84bbf11951c51cul, 0x84294211bf79a7bcul,
        0x2c80a36872cb478ful, 0x3ad54c4a6cc1373bul, 0x5b6266658346a8b5ul, 0xb4eed10419e75129ul,
        0xb6a4f1c0d51569d3ul, 0x5f645a3c127abdf5ul, 0x966e9400c83ca11ful, 0xf24a409867a6f855ul,
        0x4fe280f64a85a58aul, 0x09f4acd4e0a756cful, 0xe369ff6b1b94931eul, 0x0b04da3892eba7bful,
        0x3f6b5b8d274e9538ul, 0x65affc6ca5345f0bul, 0xfee422a5d5c41f57ul, 0xe7a6c15ebc3989d0ul,
        0xbbd28a766499befeul,
        0x6c0c6dfbe5c701e9ul, 0x3a0b0167533641a4ul, 0x885b420da0b2a808ul, 0xea232c70680edab6ul,
        0x1e1c53ff41f0d9a3ul, 0x98e3a8194f085631ul, 0x85b0230ff72ebccbul, 0x32e2bf7ca4167fc3ul,
        0xcd600cfa7c6d92eful, 0x27e6e73bb88fcaa0ul, 0xc6b0fded652e23f4ul, 0x36418066b0b2a24ful,
        0x0f5f449f01679b07ul, 0x0fa5aac11c02834ful, 0x0e7e8d9f6e0bd12bul, 0x8a2b850e05fbb520ul,
        0xe87e29d0d8c0f892ul, 0x23f6c4b793c877c0ul, 0xe9ec659ea4315535ul, 0x4532ca7969903835ul,
        0x694c729b1cacc1a6ul, 0x55eaec8b647f6320ul, 0x38be1500bead1937ul, 0x1dc9a33aeb94e14aul,
        0x64f6867104457554ul, 0x2625df285d77028aul, 0x6b2680da75f6ee49ul, 0xd99e94a068ccd732ul,
        0x7cd94efc734610bbul, 0x74a702131d0572e7ul, 0x5478d40aebe8cba9ul, 0xb03933220c48b7e7ul,
        0xd7fe4b0fffd5b620ul,
        0xdbab3502c1437045ul, 0x70843c4a21d9969bul, 0x2753ed47f83956c3ul, 0x96bd2f1ed3201d4dul,
        0x4fe30c8fee27a96dul, 0xac92b18380bd3a41ul, 0x7fca46b7ac373714ul, 0xfe371ae8bff89490ul,
        0x07357d7dfb5d7a99ul, 0x086bb1f17a1e03c3ul, 0xfca0e621294bf461ul, 0x4f8948570909800eul,
        0x1d127fc03f97f2f5ul, 0x753d47bf5f0efeabul, 0x3754a8bda397f0d9ul, 0xdc66745246f7dafcul,
        0x103dd8555fce4debul, 0x662a54d0c0855343ul, 0xf8125ac2c0994f37ul, 0xd72464b4cb5a39e5ul,
        0x296b618f0f393c81ul, 0x8fde2a4907a4e8fful, 0xb27dda5ec7dde2f6ul, 0x98136b92183b5903ul,
        0x1622ecbb0b8dfe3ful, 0x1cf41cc4c4d7a551ul, 0x3e19cc50cffe60c9ul)]
    internal bool OverlayGpuDraw(FieldWorld world, int record) => true;

    /// <summary>
    /// Self-stopping visual/effect task handlers (no var[0] write, no RequestEvent): finish cleanly so they do not
    /// stall waits or leak task slots.
    /// </summary>
    [FieldTaskHandler("overlay.gpu_self_stop",
        0x88ec4bf96a13dce4ul, 0xc07dbdb43aa2aad6ul, 0x5c1ee26b1cf608e0ul, 0x3ad082f110b0806dul,
        0xd996ca03f95881f0ul, 0x97a5200acc10be37ul, 0x9681971fe8064e26ul, 0x14742591b533191aul,
        0x80b92fdf26f5ed51ul, 0x8704d9ef8fd94f36ul, 0xd24361f975a177fful, 0x746834bd395469f4ul,
        0xb25c394387aeac44ul, 0x46adbb2f677fadbful, 0x38cbcc4f8109dfddul, 0x8b4916e1bb5dc429ul,
        0x6ff0b9c301b553bcul, 0x4f81911bb9ad1482ul, 0x6da577d8c9df80cful, 0x2972800a8bc4d5b2ul,
        0x4bc9a6059057c630ul, 0xec7d366cd6087fc0ul, 0xa660469827abebfful, 0x9014015ddfca5a19ul,
        0x73f0e68f34715c9cul, 0x2890a63e0dfa8dbbul, 0xded1365e7d7088e4ul, 0x40b7ff4b36a7ad77ul,
        0x5836ae4dbdaa7368ul, 0x2d7c6d190cd17d7bul, 0xc8e8e00f736f0570ul, 0x305549c8f090afa9ul,
        0xd75ea1fac8da1ce6ul, 0x7ec02312ba5c1f6ful, 0xb42883fc106dd5f1ul, 0x63782f71e664a145ul,
        0xbaff096aa291beaaul, 0x0e310ee8a18be84bul, 0xa1669ed1c225e612ul, 0x26a061c3a328234eul,
        0xedcb68e70512c102ul, 0x0c4d33801a980560ul, 0xda7ff102a0f35a68ul, 0x60d622cdd773f41bul,
        0x360f8d32b05eb9d5ul, 0x44272324de42e1ceul, 0x7e5128aa123ca881ul, 0x3895e58b8adbba64ul,
        0xc03909ea7bcf4a10ul, 0xf522d716e60fdbd0ul, 0x297ca030acdafaddul, 0x23b55420514adf0dul,
        0xbee785aa69fbf4e9ul, 0xf082666076633f47ul, 0xcd0e5acc9ac46e8cul, 0xb8615520aa150072ul,
        0x6d87541fc7e50501ul, 0xdf746876f2005c15ul, 0xf66411453b2233d2ul, 0x9be126566646cbdful,
        0x864c46ccdc7ac2aeul, 0xbfc8fd40ec19562ful)]
    internal bool OverlayGpuSelfStop(FieldWorld world, int record) { Tasks[record] = 0; return false; }

    /// <summary>
    /// Self-stopping cutscene/effect task handlers (no RequestEvent) that clear <c>var[0]</c> and stop themselves
    /// when finished so script waits unblock cleanly.
    /// </summary>
    [FieldTaskHandler("overlay.gpu_clear_var0",
        0xb73107baa5b778fdul, 0xc52e7f2cabb7064cul, 0x8d63494b4bc4aca7ul, 0x828bf84bd5ec5c96ul,
        0x3e0d2c83bc22cd36ul, 0xd95a684e22526119ul, 0xfb7916b0f1142813ul, 0x3afe1a971ddfa4dcul,
        0x0995d7cf4621b315ul, 0x58b464c5718046b3ul, 0x157f39c2be004a0eul, 0xb8e47535f55b6f58ul,
        0x7ec362b1ebc8459ful, 0x626200343186580cul, 0xbcbdd8b074c9a1abul, 0xe7b02006a5a16cbful,
        0xc27f4454f625d114ul, 0x602a35107887ac74ul, 0x775b121a3bfc2117ul, 0xfa13ac3a5700e574ul,
        0xf0b6b891eae98e10ul, 0x8690ef4567d65c15ul, 0x6d37980789b1eb68ul,
        0xb98476f731c35970ul, 0x1b030ea04d0438bdul, 0x8481e8831c9cd70dul, 0xd1c3e9ca2c2131d2ul,
        0xb9bcce8288d5efa0ul, 0x8603785d2c15402eul, 0x99ea952723bc8425ul, 0x42a57ff250ae0457ul,
        0x99d34f5b9aa44d22ul, 0xe38fca8d34622c2aul, 0x2f559de0f69b0794ul, 0x9d8b3d77078bf12cul,
        0x5b775aa0b8b14f87ul, 0x79f8ff506e25c1d1ul, 0x5a12f9fde3debd04ul, 0x0fcf293779949853ul,
        0x11c99eb84c6c83e1ul, 0x520fe2b684624323ul, 0x951f532f7aafb6ddul, 0x8184034a33cb55fcul,
        0xb7cf7cf2c89e14d1ul, 0xa61c461279d21a1bul, 0x815190050d4256aful, 0x5e34a162ea443973ul,
        0x96910d79c7527f23ul, 0x90c1366164ba95edul, 0xbd79c191b35f107bul, 0x5d7daaa9acf43148ul,
        0x4b5ced4f3c3588b5ul, 0xa9978ef6900d753dul, 0xd09d72347a8be9f3ul, 0x8c9b428eb8e5f66ful,
        0x1e5d8b00e3b1dcd0ul, 0xb974279ec652d54bul, 0xa7e400701815f0d5ul, 0x841193c30feea48aul,
        0x0457beda509b1248ul, 0xb3ca4896229cc86cul, 0xc16a3a68e0a7a98aul, 0x556a7dd842dd3067ul,
        0x010758004e455425ul, 0xe8a4d2e8c8bfa20aul, 0xb95582833ed9f16eul, 0xc43a96bde3781d6cul,
        0xd5913cb31dd4d2bbul, 0x3d687d799e123b13ul, 0x7c0e9a6a7abdb92eul, 0xe1e548be0af319deul,
        0xfc0056ed5d7388b5ul, 0xcf8e18eb2ef8c41dul, 0xc4741b23a6d8949aul, 0x12d34c34836cc4e4ul,
        0xfc58107b22f4217cul, 0x743d96d13e18e1aful, 0xbb1fa54fa6607d49ul, 0x4ae4c1799c6445abul,
        0xcf107b57c1c8b90ful, 0x7453ac562b20684ful, 0xd94bca65e00ac745ul, 0x967678701559ebb2ul,
        0x76d0554ff7187070ul, 0x395aa4b9279f7b0cul, 0x1a32814afc5ebc59ul, 0xa9715c950355bae9ul,
        0xe7d24484f37fc85dul, 0x52f7ec1cb2a70a06ul, 0xbb29b793a5ba5d18ul, 0x107e84ab9fb94cd8ul,
        0x741c9b00893fdec6ul, 0xcc29882577046106ul, 0xea5c83cbd8dc9f3aul, 0x2dcaecf686ebdf32ul,
        0x47bd23ecb280f3ddul, 0x6b3285ae8d609e5aul, 0x48829d5790451d4dul, 0x7e1fc73d2f98e5baul,
        0x33cfa7478c62da02ul, 0x6370a394291216a1ul, 0xbfa324ad14eadbfbul, 0xbc1fc91fa45c9376ul,
        0x336b113861dcbc09ul, 0x72a0e1f8affc7ff0ul, 0xb8c5696fddeabfaful, 0x168bc06e2cf76abcul,
        0x3c25d8e12dbaa57aul, 0x1c651c4407a23700ul, 0xe7fbe6afdd408039ul, 0xbaa53a1963602597ul,
        0xed17dedb7b53627dul, 0xbac5856850f9e6b5ul, 0xccefefae9f9733aeul, 0x41d980408b58a2f4ul,
        0xb0c7f9d5c8609d36ul, 0xa8f863b6b48e97adul, 0xc5a4bff5226da05bul, 0x60ba37f57caf46d1ul,
        0xef6a9e7c516891edul,
        0xb5cb9ab1582ec391ul, 0x2ac46c97844f6cd6ul, 0x05ad2fc1fa795f78ul, 0xcf244de466d26ac4ul,
        0xaf60baae835a73d2ul, 0x65f2f223c09a4fc5ul, 0x325e2d99e58bb083ul, 0x8a001d8885141e3bul,
        0xd31eb212bee768e6ul, 0x16829d856a6924e6ul, 0x6de5e7b2ccfe021cul, 0xbcf4f405530933aful,
        0x926fd1b297bd4a49ul, 0x816a07452fd6d91aul, 0x2c22a326ae9c54f2ul, 0xb605462d9bfb8b83ul,
        0x85620b2a19cd8599ul, 0xe07417fb8a30c9d1ul, 0x7d49f743bfe97102ul, 0x80ae2a360115d175ul,
        0x20ef040216960d60ul, 0x72c9bb74e6c42abbul, 0x5d1e83a311470857ul, 0x8d351d0b9f071c9cul,
        0x1ff5b79507986382ul, 0x75aca5afe180c99aul)]
    internal bool OverlayGpuClearVar0(FieldWorld world, int record) { world.Variables[0] = 0; Tasks[record] = 0; return false; }

    /// <summary>
    /// Shared Tool 17 (Pooka / Radar) object trigger across slots 15, 19, 30, 32, 33, 43, 78 and 84: when
    /// <see cref="FieldWorld.FieldBlock78Word00"/> is non-zero, <see cref="FieldWorld.FieldBlock78Word02"/> is 17, and
    /// the leader is within 128 map units of the object in XZ, sets flag 1845, clears <see cref="FieldActor.Byte48"/>,
    /// and requests the object record's event entry.
    /// </summary>
    [FieldTaskHandler("object.tool17_trigger",
        0xa169776ef24a0193ul, 0xcc5d96ca1de78713ul, 0x4e12465e337ff1b5ul, 0xa172d8cf48c06d81ul,
        0xce067049bcaab282ul, 0x9a4f30e12ddcccb8ul, 0x4ed54cbafe1f3022ul, 0xc22bf95a78498943ul)]
    internal bool ObjectTool17Trigger(FieldWorld world, int record)
    {
        if (world.FieldBlock78Word00 == 0 || world.FieldBlock78Word02 != 17) return true;
        var actor = world.Actors[record];
        int dx = (world.Leader.Position.X - actor.Position.X) / 256;
        int dz = (world.Leader.Position.Z - actor.Position.Z) / 256;
        if (dx * dx + dz * dz >= 128 * 128) return true;
        world.Flags[1845] = 1;
        actor.Byte48 = 0;
        if (RunningSlot is { } slot && actor.Id < slot.Records.Length)
            world.RequestEvent(slot.Records[actor.Id].Entry, -1, -1);
        return true;
    }

    /// <summary>
    /// Slot 4 object handler 6 (0x2ebdfb9a35e352a6): when the leader enters the object's 3D box (shrunk by 12 map units
    /// per axis), hides the object (<see cref="FieldActor.Word1E"/> = 0) and requests event 143 if flag 1236 is clear.
    /// </summary>
    [FieldTaskHandler("slot4.touch_trigger_143", 0x2ebdfb9a35e352a6ul)]
    internal bool Slot4TouchTrigger143(FieldWorld world, int record)
    {
        var actor = world.Actors[record];
        var leader = world.Leader.Position;
        if (Math.Abs((leader.X >> 8) - (actor.Position.X >> 8)) - actor.BoxSizeX + 12 >= 0) return true;
        if (Math.Abs((leader.Z >> 8) - (actor.Position.Z >> 8)) - actor.BoxSizeZ + 12 >= 0) return true;
        if (Math.Abs((leader.Y >> 8) - (actor.Position.Y >> 8)) - actor.BoxSizeY + 12 >= 0) return true;
        actor.Word1E = 0;
        if (world.Flags[1236] == 0) world.RequestEvent(143, -1, -1);
        return true;
    }

    /// <summary>Latch for slot 19's tool-shot trigger (handler 17).</summary>
    public byte Slot19ShotArmed;

    /// <summary>
    /// Slot 19 handler 17 (0x31a54671443e5c9e): while flag 293 is clear, watches the active tool shot; arms when
    /// <see cref="FieldWorld.ToolShot.State"/> == 1 with X/256 &lt; 265 and Z/256 &gt;= 192, and requests event 64 when
    /// State reaches 2.
    /// </summary>
    [FieldTaskHandler("slot19.shot_trigger_64", 0x31a54671443e5c9eul)]
    internal bool Slot19ShotTrigger64(FieldWorld world, int record)
    {
        if (world.Flags[293] != 0) return true;
        if (world.Shot.State == 1 && world.Shot.Position.X / 256 < 265 && world.Shot.Position.Z / 256 >= 192)
            Slot19ShotArmed = 1;
        else if (world.Shot.State == 2 && Slot19ShotArmed != 0)
            world.RequestEvent(64, -1, -1);
        return true;
    }

    /// <summary>
    /// Slot 27 object handler 6 (0xf283695773e881f1): faces the actor toward the leader; when within 112 map units in
    /// XZ and 8 in Y while grounded, sets flag 256 and requests event <c>actor.Id + 1</c>.
    /// </summary>
    [FieldTaskHandler("slot27.face_and_trigger", 0xf283695773e881f1ul)]
    internal bool Slot27FaceAndTrigger(FieldWorld world, int record)
    {
        var actor = world.Actors[record];
        int dx = (world.Leader.Position.X - actor.Position.X) / 256;
        int dy = (world.Leader.Position.Y - actor.Position.Y) / 256;
        int dz = (world.Leader.Position.Z - actor.Position.Z) / 256;
        actor.RotationY = (short)((int)Math.Round(Math.Atan2(-dz, dx) * 2048.0 / Math.PI) - 1024);
        if (dx * dx + dz * dz < 112 * 112 && Math.Abs(dy) < 8 && world.LeaderState.Air == 0)
        {
            world.Flags[256] = 1;
            world.RequestEvent(actor.Id + 1, -1, -1);
        }
        return true;
    }
}
