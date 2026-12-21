// SPDX-License-Identifier: AGPL-3.0-only
using System;

using System.Collections.Generic;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Slot-specific launchers, handlers and overlay state of slots 90 to 119, in slot order. Each was established by
/// reading the routine's code (the user's allowed last resort) and is written independently; overlay addresses are the
/// slot's own, for cross-reference.
/// </summary>
public sealed partial class FieldOverlay
{
    /// <summary>Slot 90's point (words 0x80148A80, 0x80148A84, 0x80148A88) for task 1.</summary>
    public int Slot90X, Slot90Y, Slot90Z;

    /// <summary>
    /// Slot 90's launcher 0x86c6eea5ffaadb7e (1 site, task 1): stops the task if it runs; otherwise, when a record is
    /// free, starts it and, from actor 7's position (field units), stores x, 768 and z - 24576 and sets the record's +6
    /// to 480 and +4, +8 to the steps <c>(0x392000 - x) / 480</c> and <c>(0x2C0000 - (z - 24576)) / 480</c> (toward
    /// zero), which reach (0x392000, 0x2C0000) in 480 frames.
    /// </summary>
    public void ToggleSlot90Task(FieldWorld world, int task)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        var at = world.Actor(7).Position;
        Slot90X = at.X; Slot90Y = 768; Slot90Z = at.Z - 24576;
        RecordWords[record, 3] = 480;
        RecordWords[record, 2] = (short)((0x392000 - at.X) / 480);
        RecordWords[record, 4] = (short)((0x2C0000 - Slot90Z) / 480);
    }

    // ---- slot 92: the level task (0x44867a7de3351b20) ---------------------------------------------------------------

    /// <summary>
    /// Slot 92's level_task(task, mode) (6 sites, each passing only the task, 2, so the mode reads 0): stops the task when
    /// it runs. Otherwise, when a record is free, starts it with record halfwords +0x04 and +0x06 both 0 for mode 1 and
    /// both 255 otherwise, and +0x08 the mode.
    /// </summary>
    public void StartLevelPair(int task, int mode)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        short level = (short)(mode == 1 ? 0 : 255);
        RecordWords[record, 2] = level; RecordWords[record, 3] = level;
        RecordWords[record, 4] = (short)mode;
    }

    // Task record halfwords are RecordWords[record, n] (FieldOverlay.Tasks.cs), the one owner.

    /// <summary>Slot 93's global word, stored by its toggle.</summary>
    public int Slot93Value;

    /// <summary>
    /// The slot 93 toggle(task, value), 2 sites: a running task stops; otherwise the first free record starts it with
    /// +4 = 0 and the value stored, and a value of 0 also sets var[18] = 180. None free: nothing.
    /// </summary>
    public void ToggleSlot93Task(FieldWorld world, int task, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        Slot93Value = value;
        RecordWords[record, 2] = 0;
        if (value == 0) world.Variables[18] = 180;
    }

    /// <summary>
    /// Slot 93's picture toggle(task), 1 site (+0x01377, as Lilka's ending opens), read from its routine (0x801470F4, the
    /// user's allowed last resort): a running task stops; otherwise the first free task record starts it, and the
    /// routine builds the slot's picture plane (<see cref="Slot93PictureShown"/>): a 2 × 2 plane of semi-transparent
    /// textured quads (code 0x2E) over 320 × 256 units at depth 512, centred by (-160, -112), from the slot's four 7-byte
    /// quad records (texture page, CLUT, corners). Drawing the plane is not built.
    /// </summary>
    public void ToggleSlot93Picture(int task, Slot93PictureQuad[] quads)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot93Picture = quads;
        Slot93PictureY = -112;
        Slot93PictureShade = 0x8000;
    }

    /// <summary>Slot 93's picture plane as <see cref="ToggleSlot93Picture"/> built it, or null.</summary>
    public Slot93PictureQuad[]? Slot93Picture;

    /// <summary>One quad of slot 93's picture plane: its corners at depth 512 (GPU order), page and CLUT words.</summary>
    public readonly record struct Slot93PictureQuad(EffectMeshCorner A, EffectMeshCorner B, EffectMeshCorner C, EffectMeshCorner D, ushort TexturePage, ushort Clut);

    /// <summary>The ordering-table entry slot 93's picture is linked at (0x1000 bytes into the table: behind the field's actors).</summary>
    public const int Slot93PictureEntry = 1024;

    /// <summary>
    /// Slot 93's task 1 handler (0x801473A0, read as the user's allowed last resort), which the picture toggle starts:
    /// every frame it projects the plane's four quads (its nine vertices, each pushed back by the plane's depth offset
    /// +0x14) through the GTE, shades them by +0x18 and moves them on screen by (+0x10 − var[17], +0x12 − var[18]),
    /// then adds them to the frame (as <see cref="EffectMeshQuad"/>s at <see cref="Slot93PictureEntry"/>). It runs until
    /// stopped.
    /// </summary>
    [FieldTaskHandler("slot93.picture_draw", 0xbee9ee7749f5cd9bul)]
    internal bool Slot93PictureDrawHandler(FieldWorld world, int record)
    {
        if (Slot93Picture is not { } quads) return true;
        byte shade = (byte)(Slot93PictureShade >> 8);
        short offsetX = (short)(-160 - world.Variables[17]), offsetY = (short)(Slot93PictureY - world.Variables[18]);
        foreach (var quad in quads)
            Draws.Add(new EffectMeshQuad(quad.A, quad.B, quad.C, quad.D, [4096, 0, 0, 0, 4096, 0, 0, 0, 4096], [0, 0, 0],
                offsetX, offsetY, new ScreenColor(shade, shade, shade), quad.TexturePage, quad.Clut, SemiTransparent: true, RawTexture: false,
                OrderingEntry: Slot93PictureEntry));
        return true;
    }

    /// <summary>The vertical offset of slot 93's picture plane (+0x12 of its state at 0x80149968; -112 as it is built).</summary>
    public int Slot93PictureY = -112;

    /// <summary>
    /// Slot 93's task 2 handler (0x801477FC, read as the user's allowed last resort), which the toggle starts: each run
    /// its record's counter (+0x04) counts up to 191, moving the picture plane by one unit and var[18] with it, down
    /// when the toggle stored 0 (<see cref="Slot93Value"/>), up otherwise; at 191 the task ends and var[0] = 0, which
    /// Lilka's ending waits on.
    /// </summary>
    [FieldTaskHandler("slot93.picture_pan", 0x0dc219e4cdbb08f1ul)]
    internal bool Slot93PicturePanHandler(FieldWorld world, int record)
    {
        if (RecordWords[record, 2] >= 191) { Tasks[record] = 0; world.Variables[0] = 0; return false; }
        RecordWords[record, 2]++;
        int step = Slot93Value == 0 ? -1 : 1;
        Slot93PictureY += step;
        world.Variables[18] += step;
        return true;
    }

    /// <summary>
    /// Slot 93's task 4 handler (0x80147A50, read as the user's allowed last resort): once the field state's halfword
    /// +0xD2 (<see cref="FieldWorld.FieldStateD2"/>) is below 5, var[0] = 0 (which the script waits on) and the task
    /// ends; it also clears halfword +0x12 of the leader's record (G+0x810), whose meaning is not established and which
    /// is not modelled.
    /// </summary>
    [FieldTaskHandler("slot93.wait_d2", 0x4a197181e8d04cd5ul)]
    internal bool Slot93WaitD2Handler(FieldWorld world, int record)
    {
        if (world.FieldStateD2 >= 5) return true;
        world.Variables[0] = 0;
        Tasks[record] = 0;
        return false;
    }

    /// <summary>Slot 93's picture shade (+0x18 of its state, 8.8 fixed point; 0x8000 as it is built).</summary>
    public int Slot93PictureShade = 0x8000;

    /// <summary>Slot 93's fade: the shade step per frame and its length in frames.</summary>
    public int Slot93FadeStep, Slot93FadeFrames;

    /// <summary>
    /// Slot 93's fade(task, target, frames), 1 site (+0x01B27: 5, 64, 40, before Lilka's closing words), read from its
    /// routine (0x8014765C, the user's allowed last resort): a running task stops; otherwise the first free record starts
    /// it with its counter (+0x04) 0, the length stored and a step of (target × 256 − shade) / frames (truncated).
    /// </summary>
    public void FadeSlot93Picture(int task, int target, int frames)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        Slot93FadeFrames = (short)frames;
        Slot93FadeStep = (((short)target << 8) - Slot93PictureShade) / (short)frames;
        RecordWords[record, 2] = 0;
    }

    /// <summary>
    /// Slot 93's task 5 handler (0x80147704): past the fade's length the task ends and var[0] = 0 (the script waits on
    /// it); otherwise the shade takes one step and the counter (+0x04) counts.
    /// </summary>
    [FieldTaskHandler("slot93.picture_fade", 0x9996fdda8a26190eul)]
    internal bool Slot93PictureFadeHandler(FieldWorld world, int record)
    {
        if (RecordWords[record, 2] > Slot93FadeFrames) { Tasks[record] = 0; world.Variables[0] = 0; return false; }
        Slot93PictureShade += Slot93FadeStep;
        RecordWords[record, 2]++;
        return true;
    }

    /// <summary>One of the ten 14-byte entries C0377 resets in mode 1.</summary>
    public sealed class Slot94Entry
    {
        public byte Byte0, Byte1;
        public short Word2, Word4, Word6, Word8, Word10, Word12;
    }

    public readonly Slot94Entry[] Slot94Entries = CreateSlot94Entries();

    private static Slot94Entry[] CreateSlot94Entries() { var entries = new Slot94Entry[10]; for (int i = 0; i < entries.Length; i++) entries[i] = new(); return entries; }

    /// <summary>The mode C0377 stores.</summary>
    public int Slot94Mode;

    /// <summary>
    /// C0377(task, mode) (slot 94, 3 sites, modes 0..2): stops the task when it runs. Otherwise starts it in the first
    /// free record and stores the mode; record +0x04 and +0x06 become 0 and +0x08 becomes var[17] &lt;&lt; 8 (mode 0),
    /// 20 (mode 1, which also resets the ten entries: 0, 255, 112, 24, 0, rand % 2048, 10, 100) or var[18] (as 16 bits)
    /// &lt;&lt; 8 (mode 2). With no free record the retail routine writes past the table; that is rejected.
    /// </summary>
    public void StartSlot94Task(FieldWorld world, int task, int mode)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) throw new InvalidOperationException("C0377 found no free task record; the retail routine writes past the table");
        Slot94Mode = mode;
        if (mode is < 0 or > 2) return;
        RecordWords[record, 2] = 0; RecordWords[record, 3] = 0;
        if (mode == 0) { RecordWords[record, 4] = (short)(world.Variables[17] << 8); return; }
        if (mode == 2) { RecordWords[record, 4] = (short)((ushort)world.Variables[18] << 8); return; }
        RecordWords[record, 4] = 20;
        foreach (var entry in Slot94Entries)
        {
            entry.Byte0 = 0; entry.Word4 = 24; entry.Word12 = 100; entry.Word2 = 112; entry.Word6 = 0; entry.Word10 = 10;
            entry.Word8 = (short)world.NextRandom(2048);
            entry.Byte1 = 255;
        }
    }

    /// <summary>
    /// The picture task's own words: 0x8014B370 (its scroll, +64 a frame) and 0x8014B3C0 (its count, -256 a frame), and
    /// the word its spin writes at 0x8015B57E.
    /// </summary>
    public int Slot94Scroll, Slot94Count, Slot94Spin;

    /// <summary>
    /// Slot 94's task 2 handler (0x80149004), the picture task: the state machine over the mode its launcher stored
    /// (<see cref="Slot94Mode"/>, the global word at 0x8015AF28) and over the picture's own words.
    /// </summary>
    /// <remarks>
    /// <para><b>The picture.</b> It is the field's variables block (the pointer at 0x8015AE78 + 0x24): its first word is
    /// the picture's flag (the script waits for it: the ending's program sets var[0] and spins until the task clears
    /// it), its second word says that the picture is ready, and the words at +0x44 and +0x48 (var[17] and var[18]) are
    /// its x and y offsets, which the field's mesh renderer adds to every effect mesh's position.</para>
    /// <para><b>Mode 0</b> (C0377(task, 0)): fifteen frames of waiting, then 136 frames in which the task's block words
    /// move (-256 and +64) and the record's +0x08 grows by 64; every frame the picture's x offset becomes the
    /// sign-extended low byte of the record's +0x08 (the retail's word write). Past the 136 frames the task ends and the
    /// picture's flag is cleared.</para>
    /// <para><b>Mode 1</b> (C0377(task, 1)): while the record's +0x04 is 0 the task spins (the word at 0x8015B57E takes
    /// the record's +0x06 in 512ths, up to 43) and then claims one of the ten entries (the first whose first byte is
    /// clear); once the record's +0x04 has grown every frame each entry's colour byte falls by 8 and the entries whose
    /// byte has wrapped below 9 are freed.</para>
    /// <para><b>Mode 2</b> (C0377(task, 2)): the picture's x offset grows by 3 and its y offset by 2 a frame for 65
    /// frames, then the picture's flag is cleared. The task keeps running: the retail ends it only when the script
    /// stops it.</para>
    /// <para><b>Not established.</b> The retail draws the picture in modes 1 and 2 through three routines (0x801486F4
    /// with the block 0x8014B580, 0x80148A48 with 0x8014B578 and 0x80147FC8 with the record), which build the picture's
    /// own primitives through the GTE and the FPU; the repository draws none of them, so the picture task's sparks, its
    /// ring and its fades are missing.</para>
    /// </remarks>
    [FieldTaskHandler("slot94.picture_task", 0xfc69fddccdffe848ul)]
    internal bool Slot94PictureTaskHandler(FieldWorld world, int record)
    {
        // The picture's ready word: the task takes the picture's own mode over and the word is cleared.
        if (world.Variables[1] == 1)
        {
            RecordWords[record, 2] = 0;
            RecordWords[record, 3] = 0;
            RecordWords[record, 4] = (short)((ushort)world.Variables[18] << 8);
            world.Variables[1] = 0;
            Slot94Mode = 2;
        }
        switch (Slot94Mode)
        {
            case 0:
            {
                if (RecordWords[record, 3] < 15) { RecordWords[record, 3]++; return true; }
                bool ended = false;
                if (RecordWords[record, 2] < 136)
                {
                    Slot94Count -= 256;
                    Slot94Scroll += 64;
                    RecordWords[record, 4] += 64;
                    RecordWords[record, 2]++;
                }
                else
                {
                    Tasks[record] = 0;
                    world.Variables[0] = 0;
                    ended = true;
                }
                world.Variables[17] = (sbyte)(RecordWords[record, 4] & 0xFF);
                return !ended;
            }
            case 1:
                if (RecordWords[record, 2] == 0)
                {
                    if (RecordWords[record, 3] < 43) { Slot94Spin = RecordWords[record, 3] << 9; RecordWords[record, 3]++; }
                    else { RecordWords[record, 2]++; Slot94Spin = 22016; }
                    if (RecordWords[record, 4] < 3)
                    {
                        foreach (var entry in Slot94Entries) if (entry.Byte0 == 0) { entry.Byte0 = 1; break; }
                        RecordWords[record, 4] = 0;
                    }
                    else RecordWords[record, 4]++;
                }
                else if (RecordWords[record, 2] > 0)
                {
                    foreach (var entry in Slot94Entries)
                    {
                        entry.Byte1 = (byte)(entry.Byte1 - 8);
                        if (entry.Byte1 < 9) entry.Byte0 = 0;
                    }
                }
                return true;
            case 2:
                if (RecordWords[record, 2] < 65)
                {
                    world.Variables[17] += 3;
                    world.Variables[18] += 2;
                    RecordWords[record, 2]++;
                }
                else world.Variables[0] = 0;
                return true;
            default:
                return true;
        }
    }

    /// <summary>Slot 97's task 9 mode (0x80151CC0, s16).</summary>
    public short Slot97Mode;

    /// <summary>
    /// The slot 97 launcher (0x1d15db3bc4d01351; 3 sites, task 9, modes 0 and 1): stops the task when it runs. Otherwise
    /// it starts it in the first free record and stores the mode; for mode 0 or 1 the record's +0x04, +0x06 and +0x08
    /// clear. With no free record retail writes those past the table, which is not modelled; the mode is still stored.
    /// </summary>
    public void ToggleSlot97Mode(int task, int mode)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = 0; return; }
        record = StartTask(task);
        Slot97Mode = (short)mode;
        if (record >= 0 && Slot97Mode is 0 or 1) { RecordWords[record, 2] = 0; RecordWords[record, 3] = 0; RecordWords[record, 4] = 0; }
    }

    /// <summary>
    /// Slot 97's task 9 handler (0xd014206b80c8c72b), by <see cref="Slot97Mode"/>, over its record's phase (+0x04) and
    /// counters (+0x06, +0x08). Mode 0: phase 0 waits until +0x08 passes 120, then for 64 frames lowers object 2's
    /// colour (+0x47..+0x49) by 2, then shows object 1, hides object 2 and goes to phase 1 with both counters 0; phase
    /// 1 waits until +0x08 passes 60, then for 64 frames raises object 1's colour by 1 and adds 1024 to object 0's
    /// position z (+0x18) while that is below -38400, then goes to phase 2; phase 2 adds 128 to object 1's position y (+0x14) and 32 to object 0's
    /// for 449 frames, then goes to phase 3, which does nothing. Mode 1: object 0's position z (+0x18) grows by 2048 for 193 frames,
    /// then the task ends. Any other mode does nothing. The objects are the effect records (<see cref="EffectMeshes"/>).
    /// </summary>
    [FieldTaskHandler("slot97.object_ramp", 0xd014206b80c8c72bul)]
    internal bool Slot97ObjectRampHandler(FieldWorld world, int record)
    {
        if (Slot97Mode == 1)
        {
            if (RecordWords[record, 3] >= 193) { Tasks[record] = 0; return false; }
            EffectMeshes[0].Z += 2048;
            RecordWords[record, 3]++;
            return true;
        }
        if (Slot97Mode != 0) return true;
        switch (RecordWords[record, 2])
        {
            case 0:
                if (RecordWords[record, 4] < 121) { RecordWords[record, 4]++; return true; }
                if (RecordWords[record, 3] >= 64)
                {
                    RecordWords[record, 2]++; RecordWords[record, 4] = 0; RecordWords[record, 3] = 0;
                    ShowObject(1, true); ShowObject(2, false);
                    return true;
                }
                { var mesh = EffectMeshes[2]; mesh.Red -= 2; mesh.Green -= 2; mesh.Blue -= 2; }
                RecordWords[record, 3]++;
                return true;
            case 1:
                if (RecordWords[record, 4] < 61) { RecordWords[record, 4]++; return true; }
                if (RecordWords[record, 3] >= 64) { RecordWords[record, 2]++; RecordWords[record, 3] = 0; RecordWords[record, 4] = 0; return true; }
                { var mesh = EffectMeshes[1]; mesh.Red += 1; mesh.Green += 1; mesh.Blue += 1; }
                RecordWords[record, 3]++;
                if (EffectMeshes[0].Z < -38400) EffectMeshes[0].Z += 1024;
                return true;
            case 2:
                if (RecordWords[record, 3] >= 449) { RecordWords[record, 2]++; RecordWords[record, 3] = 0; return true; }
                EffectMeshes[1].Y += 128; EffectMeshes[0].Y += 32;
                RecordWords[record, 3]++;
                return true;
            default:
                return true;
        }
    }

    /// <summary>The first bytes of slot 97's hundred 12-byte entries (0x80152720), a halfword (0x80152090) and four halfwords (0x80151920).</summary>
    public readonly byte[] Slot97Entries = new byte[100];

    public short Slot97Word2090;

    public readonly short[] Slot97Words1920 = new short[4];

    /// <summary>
    /// C0472(task) (slot 97, 2 sites, task 10): stops the task when it runs. Otherwise, when a record is free,
    /// starts it, frees the hundred entries, sets the halfword to 480 and clears the four halfwords. None free: nothing.
    /// </summary>
    public void StartSlot97Task(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Array.Clear(Slot97Entries);
        Slot97Word2090 = 480;
        Array.Clear(Slot97Words1920);
    }

    /// <summary>The word slot 97's second toggle (C0587) sets when it starts its task (0x80152520).</summary>
    public int Slot97Word2520;

    /// <summary>
    /// C0587(task) (slot 97, 1 site, task 19): stops the task when it runs. Otherwise starts it in a free record with
    /// its halfword +0x04 cleared, and sets <see cref="Slot97Word2520"/> to 0xFF00 whether or not a record was free (the
    /// retail routine then clears +0x04 past the table, which is not modelled).
    /// </summary>
    public void StartSlot97Fade(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        Slot97Word2520 = 0xFF00;
        if (record >= 0) RecordWords[record, 2] = 0;
    }

    /// <summary>
    /// The slot 97 toggle(task, a, frames), 2 sites: a running task stops; otherwise the first free record starts it
    /// with +4 = a, +6 = 4096 / frames and +8..+14 cleared. Frames 0 divides by zero and is rejected; with no free
    /// record the retail code writes past the task table, not modelled.
    /// </summary>
    public void ToggleSlot97Task(int task, int a, int frames)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if ((short)frames == 0) throw new InvalidOperationException("the slot 97 toggle over 0 frames divides by zero");
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 2] = (short)a; RecordWords[record, 3] = (short)(4096 / (short)frames);
        for (int n = 4; n < 8; n++) RecordWords[record, n] = 0;
    }

    // ---- slot 102's task 3 --------------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 102's block at 0x8014C308: four bytes copied from a script address twice (+0, +4), then halfwords +8, +0x0A
    /// (2360), +0x0C (0), +0x0E and +0x10 (0).
    /// </summary>
    public readonly byte[] Slot102Bytes = new byte[8];
    public short Slot102Word8, Slot102WordA, Slot102WordC, Slot102WordE, Slot102Word10;

    /// <summary>
    /// Slot 102's launcher 0x02e47888706eb4e3 (2 sites: task 3 with the script address 0x63B4, 4, 340, 40): stops the
    /// task if it runs; otherwise starts it in the first free record (none: no record) and fills the block: the four
    /// bytes at the script address into +0 and +4, +8 = the third argument, +0x0A = 2360, +0x0C = 0, +0x0E = the fifth
    /// argument and +0x10 = 0. The fourth argument is not read.
    /// </summary>
    public void ToggleSlot102Task(int task, ReadOnlySpan<byte> source, int third, int fifth)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        source[..4].CopyTo(Slot102Bytes);
        source[..4].CopyTo(Slot102Bytes.AsSpan(4));
        Slot102Word8 = (short)third; Slot102WordA = 2360; Slot102WordC = 0; Slot102WordE = (short)fifth; Slot102Word10 = 0;
    }

    /// <summary>
    /// Slot 104's object descriptor (0x8014C8F8): an active byte, a count, three addresses of the slot's data, two words,
    /// a 16.16 scale-like word and a colour. Filled by C0723 through the slot's descriptor helper; which handler draws it
    /// is not established.
    /// </summary>
    public byte Slot104Active, Slot104Byte4A;

    public short Slot104Count;

    public uint Slot104Data4, Slot104Data8, Slot104DataC;

    public int Slot104Word10, Slot104Word14, Slot104Word18;

    public ScreenColor Slot104Colour;

    /// <summary>
    /// C0723() (slot 104, 1 site): var[17] = 0 and var[18] = 32, then the descriptor becomes active with count 20, the
    /// three data addresses the routine builds (0x8014C808, 0x8014CB20 and 0x8014C300 in the retail slot), words 0, 0
    /// and 0x40000, colour (128, 128, 128) and +0x4A cleared. Established from the routine's code.
    /// </summary>
    public void SetSlot104Object(FieldWorld world, uint data4, uint data8, uint dataC)
    {
        world.Variables[17] = 0; world.Variables[18] = 32;
        Slot104Active = 1; Slot104Count = 20; Slot104Data4 = data4; Slot104Byte4A = 0;
        Slot104Data8 = data8; Slot104DataC = dataC; Slot104Word10 = 0; Slot104Word14 = 0; Slot104Word18 = 0x40000;
        Slot104Colour = new ScreenColor(128, 128, 128);
    }

    // ---- slot 105 (task 4) ----------------------------------------------------------------------------------------------

    /// <summary>The first halfword of slot 105's 32 entries of 12 bytes at 0x8014BC38.</summary>
    public readonly short[] Slot105Entries = new short[32];

    /// <summary>
    /// Slot 105's launcher (0xff58e51e21bd78ee; 2 sites, task 4): when the task runs its record's id becomes -task (the
    /// handler then sees the negative id); otherwise, when a record is free, it starts and the 32 entries are freed.
    /// </summary>
    public void StartSlot105(int task)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = (short)-task; return; }
        if (StartTask(task) < 0) return;
        Array.Clear(Slot105Entries);
    }

    // ---- slot 108 (tasks 3 and 4) ---------------------------------------------------------------------------------------

    /// <summary>Slot 108's words at 0x80149C64 (the value) and the three after it.</summary>
    public int Slot108Value, Slot108Word4, Slot108Word8, Slot108WordC;

    /// <summary>Slot 108's task 3 toggle (0xc4dccab28e5a356a; 2 sites): a running task stops; otherwise, when a record is free, it starts with the value and three words 0.</summary>
    public void ToggleSlot108Value(int task, int value)
    {
        if (ToggleTask(task) < 0) return;
        Slot108Value = value; Slot108Word4 = 0; Slot108Word8 = 0; Slot108WordC = 0;
    }

    /// <summary>Slot 108's words at 0x80149C50..0x80149C60: three values, a word cleared on start and a fourth value.</summary>
    public int Slot108A, Slot108B, Slot108C, Slot108Count, Slot108D;

    /// <summary>
    /// Slot 108's task 4 toggle (0xbf4197a43cb5a3b1; 2 sites): a running task stops; otherwise, when a record is free, it
    /// starts with a, b and c, the count 0, and d.
    /// </summary>
    public void ToggleSlot108Words(int task, int a, int b, int c, int d)
    {
        if (ToggleTask(task) < 0) return;
        Slot108A = a; Slot108B = b; Slot108C = c; Slot108Count = 0; Slot108D = d;
    }

    // ---- slot 113: actor task (0x45f1062b06866187) ---------------------------------------------------------------------

    /// <summary>
    /// Slot 113 actor_task(task, actor, value) (0x45f1062b06866187), 5 sites: the first free record starts the task (no
    /// check that it runs; none free: nothing) with the actor (+4), the value (+6), 0 (+8), the actor's x and z divided by
    /// 256 toward zero (+10, +14; the actor looked up by |actor|) and random(2) + 1 (+12).
    /// </summary>
    public void StartSlot113Task(FieldWorld world, int task, int actor, int value)
    {
        int record = StartTask(task);
        if (record < 0) return;
        var position = world.Actor(Math.Abs(actor)).Position;
        RecordWords[record, 5] = (short)(position.X / 256);
        RecordWords[record, 7] = (short)(position.Z / 256);
        RecordWords[record, 6] = (short)(world.NextRandom(2) + 1);
        RecordWords[record, 2] = (short)actor; RecordWords[record, 3] = (short)value; RecordWords[record, 4] = 0;
    }

    /// <summary>
    /// C0266(task, value) (slot 113, 5 sites): starts the task in the first free record (none: nothing; the routine does
    /// not look for a running one) with +0x0C = rand % 2 + 1, +0x0A = -180, +0x04 = value, +0x06 = (rand % 32) &lt;&lt; 7
    /// and +0x08 = 0, drawing the two random numbers in that order (<see cref="FieldWorld.NextRandom"/>; the retail
    /// generator's sequence is the retail's own).
    /// </summary>
    public void StartSlot113Task(FieldWorld world, int task, int value)
    {
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 6] = (short)(world.NextRandom(2) + 1);
        RecordWords[record, 5] = -180;
        RecordWords[record, 2] = (short)value;
        RecordWords[record, 3] = (short)(world.NextRandom(32) << 7);
        RecordWords[record, 4] = 0;
    }

    // ---- slot 113 (task 5) ----------------------------------------------------------------------------------------------

    /// <summary>The first halfword of slot 113's 48 entries of 8 bytes at 0x801533D0.</summary>
    public readonly short[] Slot113Entries = new short[48];

    /// <summary>
    /// Slot 113's toggle (0x3f67051bf9659447; 2 sites, task 5): a running task stops; otherwise, when a record is free,
    /// it starts with +0x04 = 0 and +0x06 = 2, and the 48 entries are freed.
    /// </summary>
    public void ToggleSlot113Entries(int task)
    {
        int record = ToggleTask(task);
        if (record < 0) return;
        RecordWords[record, 2] = 0; RecordWords[record, 3] = 2;
        Array.Clear(Slot113Entries);
    }

    // ---- slot 114 and 116 -------------------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 114's words at 0x8014E60C and 0x8014E610. The second is the one counter every slot 114 launcher stores
    /// (<see cref="StartSlot114"/>, <see cref="StartCounted"/> and start_28672).
    /// </summary>
    public int Slot114WordA, Slot114WordB;

    /// <summary>
    /// Slot 114's start (0x5513314c03833e1b; 2 sites, tasks 13 and 6): starts the task in the first free record (no check
    /// that it runs) and then clears both words and the record's +0x04; with no free record nothing.
    /// </summary>
    public void StartSlot114(int task)
    {
        int record = StartTask(task);
        if (record < 0) return;
        Slot114WordA = 0; Slot114WordB = 0;
        RecordWords[record, 2] = 0;
    }

    /// <summary>Slot 116's words at 0x8014AA48 and 0x8014AA4C.</summary>
    public int Slot116WordA, Slot116WordB;

    /// <summary>Slot 116's toggle (0xc6a6d830c888bedf; 2 sites, tasks 2 and 4): a running task stops; otherwise, when a record is free, it starts and both words clear.</summary>
    public void ToggleSlot116(int task)
    {
        if (ToggleTask(task) < 0) return;
        Slot116WordA = 0; Slot116WordB = 0;
    }

    // ---- slot 117: motion blend (launcher 0x05194bfa32cdfa24, handler 0xa8804dba4d3c7cb5) -------------------------------

    /// <summary>The record words of the motion blend task: the actor (+4) and the mode (+6).</summary>
    public const int BlendActorWord = 2, BlendModeWord = 3;

    /// <summary>
    /// motion_blend_toggle(task, actor, mode) (0x05194bfa32cdfa24), 8 sites in slot 117: a running task stops; otherwise
    /// the first free record starts it with the actor and the mode, and the actor's motion player +0x20
    /// (<see cref="FieldActor.MotionWord20"/>) becomes 8192 for a non-zero mode, 0 otherwise. No free record: nothing.
    /// </summary>
    public void ToggleMotionBlend(FieldWorld world, int task, int actor, int mode)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, BlendActorWord] = (short)actor; RecordWords[record, BlendModeWord] = (short)mode;
        world.Actor((short)actor).MotionWord20 = (short)((short)mode != 0 ? 8192 : 0);
    }

    /// <summary>
    /// The motion blend handler (slot 117). Mode 0 raises the actor's <see cref="FieldActor.MotionWord20"/> by 512 while it
    /// is below 8192; mode 1 lowers it by 512 while it is above 0; mode 2 lowers it on the actor and on actors 7 and 8
    /// while the actor's is above 0. When the value has arrived the task ends. Every frame the motion player +0x22
    /// (<see cref="FieldActor.MotionWord22"/>) of the last actor written (actor 8 in mode 2) becomes 8192.
    /// </summary>
    [FieldTaskHandler("slot117.motion_blend", 0xa8804dba4d3c7cb5ul)]
    internal bool MotionBlendHandler(FieldWorld world, int record)
    {
        var actor = world.Actor(RecordWords[record, BlendActorWord]);
        bool running = true;
        switch (RecordWords[record, BlendModeWord])
        {
            case 0:
                if (actor.MotionWord20 < 8192) actor.MotionWord20 += 512; else running = false;
                break;
            case 1:
                if (actor.MotionWord20 > 0) actor.MotionWord20 -= 512; else running = false;
                break;
            case 2:
                if (actor.MotionWord20 > 0)
                {
                    actor.MotionWord20 -= 512;
                    world.Actor(7).MotionWord20 -= 512;
                    actor = world.Actor(8);
                    actor.MotionWord20 -= 512;
                }
                else running = false;
                break;
        }
        actor.MotionWord22 = 8192;
        return running;
    }

    /// <summary>Slot 118's three halfwords at 0x801514C0 for task 18.</summary>
    public short Slot118X, Slot118Y, Slot118Z;

    /// <summary>
    /// Slot 118's launcher 0xc69c3c9e42ee7f0c (1 site, task 18): the first free record (no check that the task runs)
    /// takes the id; actor 35's shade becomes white (255, 255, 255) with <see cref="FieldActor.ShadeCode"/> 1; the
    /// halfwords become (192, -80, 496); the record's +0x0C = 96, +0x0E = 21 and +4..+0x0A = 0. With no record free
    /// retail writes those through a null pointer, which is not modelled.
    /// </summary>
    public void StartSlot118Task(FieldWorld world, int task)
    {
        int record = StartTask(task);
        var actor = world.Actor(35);
        actor.ShadeRed = 255; actor.ShadeGreen = 255; actor.ShadeBlue = 255; actor.ShadeCode = 1;
        Slot118X = 192; Slot118Y = -80; Slot118Z = 496;
        if (record < 0) return;
        RecordWords[record, 6] = 96;
        RecordWords[record, 2] = 0; RecordWords[record, 3] = 0; RecordWords[record, 4] = 0; RecordWords[record, 5] = 0;
        RecordWords[record, 7] = 21;
    }
}
