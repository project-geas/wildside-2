// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The display tasks: screen shakes, the name card, colour-table (VRAM) tasks, the scanline tint, pulses, banner strips
/// and the picture waver. Each was established by reading the launcher's and the handler's code (the user's allowed
/// last resort) and is written independently.
/// </summary>
using System.Buffers.Binary;
using System.Collections.Generic;
public sealed partial class FieldOverlay
{
    // ---- display.shake (C0011) -----------------------------------------------------------------------------------------

    /// <summary>
    /// screen_shake(task, x, y), 351 reached sites: toggles the task. Stopping puts the display offset back to 0, 0;
    /// starting stores the steps in the record.
    /// </summary>
    public void Shake(FieldWorld world, int task, int x, int y)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; world.DisplayX = 0; world.DisplayY = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 2] = (short)x; RecordWords[record, 3] = (short)y;
    }

    /// <summary>
    /// The screen_shake handler: the low bytes of the record's steps (+0x04 x, +0x06 y, in pixels) are added to the
    /// display offset's bytes (wrapping) and both steps change sign, so the picture jumps between two positions until the
    /// task is stopped.
    /// </summary>
    [FieldTaskHandler("display.shake", 0x0b6250dc2fc49812ul)]
    internal bool ShakeHandler(FieldWorld world, int record)
    {
        world.DisplayX = (sbyte)(world.DisplayX + RecordWords[record, 2]);
        world.DisplayY = (sbyte)(world.DisplayY + RecordWords[record, 3]);
        RecordWords[record, 2] = (short)-RecordWords[record, 2];
        RecordWords[record, 3] = (short)-RecordWords[record, 3];
        return true;
    }

    // ---- display.shake_pattern (C0018) ---------------------------------------------------------------------------------

    /// <summary>One channel of the pattern shake: slot offsets of its sequence's start (0: off), cursor and loop mark.</summary>
    public sealed class ShakeChannel
    {
        public int Start, Cursor, Mark;
        public sbyte Counter;
    }

    /// <summary>The pattern shake's channels (overlay globals) and the slot image their sequences lie in.</summary>
    public readonly ShakeChannel PatternX = new(), PatternY = new();
    private ReadOnlyMemory<byte> _patternImage;

    private const int MaximumPatternControls = 0x10000;

    /// <summary>
    /// task_start_data(task, x, y), 179 survey sites: starts the task unless it runs, and points the channels at byte
    /// sequences given as script addresses (expression 0x15) in <paramref name="slot"/>: -1 leaves a channel as it is,
    /// 0 turns it off.
    /// </summary>
    public void ShakePattern(EventSlot slot, int task, int x, int y)
    {
        if (FindTask(task) < 0) StartTask(task);
        _patternImage = slot.Image[..slot.ValidLength];
        Point(PatternX, x);
        Point(PatternY, y);

        void Point(ShakeChannel channel, int address)
        {
            if (address == -1) return;
            int start = address == 0 ? 0 : EventSlot.OffsetOf((ushort)address);
            if (address != 0 && (start < EventSlot.ScriptStart || start >= slot.ValidLength))
                throw new InvalidOperationException($"a shake sequence at {address:X4} lies outside slot {slot.Index}'s valid image");
            channel.Start = channel.Cursor = channel.Mark = start;
            channel.Counter = 0;
        }
    }

    /// <summary>
    /// The task_start_data handler. Each frame each channel reads bytes from its cursor until one is an offset (any
    /// byte but 124..127), which becomes its half of the display offset. 124 goes back to the start and marks it; 125 n
    /// repeats from the mark until the channel's counter equals n, then clears the counter, steps over both bytes and
    /// marks the next; 126 ends the channel and sets var[0] = 0; 127 goes back to the start and counts. When both
    /// channels are off the task ends, var[0] = 0 and the offset goes back to 0, 0. A sequence that never reaches an
    /// offset would hang retail; here it faults after 65,536 control bytes. One fingerprint per slot.
    /// </summary>
    [FieldTaskHandler("display.shake_pattern", 
        0x014e5b9d1ac51581ul, 0x0cbe84568e261254ul, 0x1ef63859404a3c56ul, 0x30102ddb9c394e31ul,
        0x3afb60a41ba00f90ul, 0x4350e158ac9f1682ul, 0x4d11364e8368348ful, 0x4dabaeff063045f3ul,
        0x4db9958634dc43ddul, 0x4ee59e790abdab27ul, 0x55d849728de6a5e3ul, 0x655c3b3a5b4a4bccul,
        0x74ed8bd906ff0c52ul, 0x861334a7d93273c0ul, 0x8b6d25c771fa0f1ful, 0x8bcbd48667e4e7a2ul,
        0x8f4d79182ebb3054ul, 0x9036d35ce5113347ul, 0x98cb3d90344efbccul, 0x991ed806d3f82316ul,
        0xa958a2ea5975a0beul, 0xaa1e48ebe55fa15ful, 0xd59e6898b425f110ul, 0xda438435b2306b7aul,
        0xf29ffe2303c300bcul, 0xf45464638f022454ul)]
    internal bool ShakePatternHandler(FieldWorld world, int record)
    {
        if (Step(PatternX) is { } x) world.DisplayX = x;
        if (Step(PatternY) is { } y) world.DisplayY = y;
        if (PatternX.Start != 0 || PatternY.Start != 0) return true;
        world.Variables[0] = 0;
        world.DisplayX = 0; world.DisplayY = 0;
        return false;

        sbyte? Step(ShakeChannel channel)
        {
            var bytes = _patternImage.Span;
            for (int control = 0; control < MaximumPatternControls; control++)
            {
                if (channel.Start == 0) return null;
                sbyte value = (sbyte)bytes[channel.Cursor];
                switch (value)
                {
                    case 124: channel.Cursor = channel.Mark = channel.Start; continue;
                    case 125:
                        if ((sbyte)bytes[channel.Cursor + 1] == channel.Counter) { channel.Counter = 0; channel.Cursor += 2; channel.Mark = channel.Cursor; }
                        else { channel.Counter++; channel.Cursor = channel.Mark; }
                        continue;
                    case 126: channel.Start = 0; world.Variables[0] = 0; return null;
                    case 127: channel.Cursor = channel.Start; channel.Counter++; continue;
                    default: channel.Cursor++; return value;
                }
            }
            throw new InvalidOperationException($"the shake sequence at +0x{channel.Start:X5} reaches no offset");
        }
    }
}

public sealed partial class FieldWorld
{
    /// <summary>
    /// The display offset in pixels, two signed bytes (display block +0x06 and +0x07). The shake tasks write it; the
    /// field scene shifts the picture by it.
    /// </summary>
    public sbyte DisplayX, DisplayY;
}

public sealed partial class FieldOverlay
{
    /// <summary>
    /// The level rise handler (0x383dfffc67e8c817; slot 25 task 19, slot 50 task 2): <see cref="EffectLevel"/> (the word
    /// effect_level sets, which the slot's effect handler draws by) grows by 384; once above 3072 it sets var[0] to 0,
    /// and once above 4096 the task ends. So the level rises over a few frames and the script, waiting on var[0], resumes
    /// a frame or two before the end.
    /// </summary>
    [FieldTaskHandler("display.level_rise", 0x383dfffc67e8c817ul)]
    internal bool LevelRiseHandler(FieldWorld world, int record)
    {
        EffectLevel += 384;
        if (EffectLevel > 3072) world.Variables[0] = 0;
        if (EffectLevel <= 4096) return true;
        Tasks[record] = 0;
        return false;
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

    // ---- slots 32, 46, 47: the CLUT task with two words (0x2e73a42ad92c65e0) ----------------------------------------

    /// <summary>The overlay word after <see cref="ClutTaskWord"/> that this copy of the launcher also clears.</summary>
    public int ClutTaskWord4;

    /// <summary>
    /// vram_copy_task with two words (task, a, row) (slots 32, 46 and 47, 6 sites, row 4): <see cref="StartClutTask"/>,
    /// and when it starts the task also clears <see cref="ClutTaskWord4"/>. Its code is C0041's with a second cleared
    /// word; the caller marks the colour table the same way.
    /// </summary>
    public int StartClutTaskTwoWords(FieldWorld world, int task, int a, int row)
    {
        int record = StartClutTask(world, task, a, row);
        if (record >= 0) ClutTaskWord4 = 0;
        return record;
    }

    /// <summary>
    /// The red screen handler (fingerprint 0x653f99c245c75c75; slots 96, 99 and 104, ids 4 and 5): every frame an opaque
    /// flat quadrilateral (GP0 0x28) of colour (255, 0, 0) covering the field picture, (0, 0) to (320, 224), linked into
    /// ordering-table entry 600. It never ends its task.
    /// </summary>
    [FieldTaskHandler("display.red_screen", 0x653f99c245c75c75ul)]
    internal bool RedScreenHandler(FieldWorld world, int record)
    {
        Draws.Add(new TaskPrimitive(TaskPrimitiveKind.Rectangle, 0, 0, 320, 224, new ScreenColor(255, 0, 0), null));
        return true;
    }

    // ---- pulse (0xb5fcc2c6cf63c873, handler 0xfdc6e3b8b17e4d86) --------------------------------------------------------

    /// <summary>The pulse task's phase in 4096ths of a turn (an overlay halfword).</summary>
    public short PulsePhase;

    /// <summary>
    /// pulse_toggle(task) (0xb5fcc2c6cf63c873, slots 10, 17 and 49): stops the task if it runs and puts
    /// <see cref="FieldWorld.Level9C"/> back to 128; otherwise starts it (when a record is free) with the phase at 0. In
    /// slot 17 the same launcher starts another handler (task 11), whose word the phase is.
    /// </summary>
    public void TogglePulse(FieldWorld world, int task)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; world.Level9C = 128; return; }
        if (StartTask(task) >= 0) PulsePhase = 0;
    }

    /// <summary>
    /// The pulse handler (slots 10 and 49): <see cref="FieldWorld.Level9C"/> = 128 + 127·|sin(phase)| / 4096 (rounded
    /// toward zero), then the phase grows by 96. It runs until it is stopped.
    /// </summary>
    [FieldTaskHandler("display.pulse", 0xfdc6e3b8b17e4d86ul)]
    internal bool PulseHandler(FieldWorld world, int record)
    {
        world.Level9C = (short)(Math.Abs(Sine(PulsePhase)) * 127 / 4096 + 128);
        PulsePhase = (short)(PulsePhase + 96);
        return true;
    }

    // ---- name card -----------------------------------------------------------------------------------------------------

    /// <summary>
    /// The name card's overlay globals: <see cref="Phase"/> (0 revealing, 1 hiding), <see cref="Hold"/> frames, the
    /// strip's <see cref="Left"/> and <see cref="Right"/> texture columns, its <see cref="Top"/> and <see cref="X"/>
    /// screen offset, and the <see cref="Picture"/> that selects its texture page and palette.
    /// </summary>
    public sealed class NameCardState
    {
        public short Phase, Hold, Left, Right, Top, X, Picture;
    }

    public readonly NameCardState NameCard = new();

    /// <summary>The story flag that, when set, keeps the name card from starting.</summary>
    public const int NameCardFlag = 1017;

    /// <summary>
    /// The name card launcher's behaviour (its own fingerprint, 0x6fcc76795a40639c in slot 6, is bound outside
    /// bound elsewhere; this is the state it leaves): unless flag 1017 is set or the task runs, starts the task with phase 0,
    /// hold 0, columns 0..1, top 88, x 32 and the picture.
    /// </summary>
    public void StartNameCard(FieldWorld world, int task, int picture)
    {
        if (world.Flags[NameCardFlag] != 0 || FindTask(task) >= 0 || StartTask(task) < 0) return;
        NameCard.Phase = 0; NameCard.Hold = 0; NameCard.Left = 0; NameCard.Right = 1; NameCard.Top = 88; NameCard.X = 32;
        NameCard.Picture = (short)picture;
    }

    /// <summary>
    /// The name card handler, in 76 slots: a 4-bit texture strip 48 rows high, columns <see cref="NameCardState.Left"/>
    /// to <see cref="NameCardState.Right"/> of texture page x = (picture + 5) &amp; 15 (page y 0), palette row 480 +
    /// picture, drawn at (X + column, Top) with additive blending (rule 1) and colour 0x80. A 24-column gouraud strip
    /// fades its moving edge: from 0x80 to black past the right edge while revealing, from black to 0x80 before the
    /// left edge while hiding. Each frame after drawing: revealing, the right column grows by 3 until it reaches 225,
    /// then 31 frames hold, then phase 1 starts with the left column at 30; hiding, the left column grows by 6 until it
    /// reaches 251, and then the task ends.
    /// </summary>
    /// <remarks>Script context: slot 6 +0x9DFB and +0x9EA3 start it with picture 6 as a room is entered; the strip
    /// appearing left to right, holding about a second and wiping away matches an area-name caption.</remarks>
    [FieldTaskHandler("display.name_card", 0x5d5b1e1019f17ccful)]
    internal bool NameCardHandler(FieldWorld world, int record)
    {
        var card = NameCard;
        ushort page = (ushort)(((card.Picture + 5) & 0xF) | 0x20);
        ushort clut = (ushort)((ushort)(card.Picture + 480) << 6);
        short left = (short)(card.Left + card.X), right = (short)(card.Right + card.X), top = card.Top, bottom = (short)(card.Top + 48);
        byte u0 = (byte)card.Left, u1 = (byte)card.Right;
        const byte Lit = 0x80;
        OverlayQuad edge = card.Phase == 0
            ? new(new(right, top, u1, 0, Lit, Lit, Lit), new((short)(right + 24), top, (byte)(u1 + 24), 0, 0, 0, 0),
                  new(right, bottom, u1, 48, Lit, Lit, Lit), new((short)(right + 24), bottom, (byte)(u1 + 24), 48, 0, 0, 0), page, clut, true)
            : new(new((short)(left - 24), top, (byte)(u0 - 24), 0, 0, 0, 0), new(left, top, u0, 0, Lit, Lit, Lit),
                  new((short)(left - 24), bottom, (byte)(u0 - 24), 48, 0, 0, 0), new(left, bottom, u0, 48, Lit, Lit, Lit), page, clut, true);
        Draws.Add(edge);
        Draws.Add(new OverlayQuad(new(left, top, u0, 0, Lit, Lit, Lit), new(right, top, u1, 0, Lit, Lit, Lit),
            new(left, bottom, u0, 48, Lit, Lit, Lit), new(right, bottom, u1, 48, Lit, Lit, Lit), page, clut, false));

        if (card.Phase == 0)
        {
            if (card.Right < 225) card.Right += 3;
            else if (card.Hold < 31) card.Hold++;
            else { card.Phase = 1; card.Hold = 0; card.Left = 30; }
        }
        else if (card.Phase == 1)
        {
            if (card.Left < 251) card.Left += 6;
            else { card.Phase = 2; Tasks[record] = 0; return false; }
        }
        return true;
    }

    // ---- palette mask and actor pulse (slot 31) ------------------------------------------------------------------------

    /// <summary>
    /// The actor whose model colour the shimmer task (handler 0x242850d890400844) pulses, -1 for none, and its phase (an
    /// overlay halfword pair; the actor at slot 31's 0x80157A94). Slot 31's pick routine (<see cref="PickActor"/>) sets
    /// the actor and palette_mask_toggle resets it; both routines store that address. The value at load lies past the
    /// slot's valid data and is not established; it is taken as none.
    /// </summary>
    public short ShimmerActor = -1, ShimmerPhase;

    /// <summary>The palette rows palette_mask_toggle changes: x 0..255 of VRAM rows 480..484.</summary>
    public static readonly ClutEdit PulsePalettes = new(0, 480, 256, 5, ClutOperation.KeepSemiTransparent);

    /// <summary>
    /// palette_mask_toggle(task), slot 31 (26 sites, all task 18): stops the task if it runs and returns false;
    /// otherwise starts it (none free: the id is not written, the rest still happens), sets <see cref="ShimmerActor"/> to
    /// -1 and <see cref="ShimmerPhase"/> to 0, and returns true: the caller then masks <see cref="PulsePalettes"/>.
    /// </summary>
    public bool TogglePalettePulse(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return false; }
        StartTask(task);
        ShimmerActor = -1; ShimmerPhase = 0;
        return true;
    }

    // ---- task.level ---------------------------------------------------------------------------------------------------

    /// <summary>The level task's globals: the direction it was started with (16 bits) and the level, 4096 or 0.</summary>
    public short LevelDirection, Level;

    /// <summary>
    /// task_level(task, direction), 27 reached sites in 19 slots: toggles the task; starting stores the direction and
    /// the level 4096 for a non-zero direction (0 otherwise), and sets completion bit 1. The slot's own handler runs
    /// the effect (each slot links a different one).
    /// </summary>
    public void StartLevelTask(int task, int direction)
    {
        int record = ToggleTask(task);
        if (record < 0) return;
        LevelDirection = (short)direction;
        Level = (short)((short)direction != 0 ? 4096 : 0);
        TaskBits[record] = 1;
        SetBit(1);
    }

    // ---- display.scanline_tint ----------------------------------------------------------------------------------------

    /// <summary>
    /// An overlay global word that effect_level sets and the slot's effect handler reads (slot 7: the scanline tint;
    /// other slots link other handlers that read their own copy). Scripts set 0..4096.
    /// </summary>
    public int EffectLevel;

    /// <summary>
    /// The slot 7 scanline tint handler, drawn every frame until the task is stopped: a full-screen 320 × 224 rectangle
    /// of green <c>(level * 128) &gt;&gt; 12</c> blended by addition, then 112 one-pixel lines from x 0 to 320 on every
    /// even line 0..222 of green <c>(level * 64) &gt;&gt; 12</c> blended by subtraction. The colour is written as
    /// <c>(v &gt;&gt; 12) &lt;&lt; 8</c>, so a value past 255 carries into blue. The drawing order is the order the
    /// primitives sit in the ordering table: each is put at the head of the same list, so the last linked draws first.
    /// </summary>
    [FieldTaskHandler("display.scanline_tint", 0xd7097c498a793627ul)]
    internal bool ScanlineTintHandler(FieldWorld world, int record)
    {
        var drawing = Draws;
        drawing.Add(new TaskPrimitive(TaskPrimitiveKind.Rectangle, 0, 0, 320, 224, Colour(EffectLevel << 7), ScreenBlend.Add));
        var line = Colour(EffectLevel << 6);
        for (short y = 222; y >= 0; y -= 2) drawing.Add(new TaskPrimitive(TaskPrimitiveKind.Line, 0, y, 320, y, line, ScreenBlend.Subtract));
        return true;

        static ScreenColor Colour(int scaled)
        {
            int word = (scaled >> 12) << 8;
            return new ScreenColor((byte)word, (byte)(word >> 8), (byte)(word >> 16));
        }
    }

    // ---- display.clut_task (C0041) -------------------------------------------------------------------------------------


    /// <summary>An overlay word the CLUT launcher clears when it starts its task (its handler's own; meaning not established).</summary>
    public int ClutTaskWord;

    /// <summary>
    /// vram_copy_task(task, a, row) (C0041, 66 sites): stops the task when it runs and returns -1. Otherwise starts it in
    /// a free record (none: -1), sets var[0] to 0, stores the arguments and a counter of 0 in the record, clears
    /// <see cref="ClutTaskWord"/> and returns the record; the caller then marks the colour table at VRAM row 480 + row
    /// semi-transparent (<see cref="ClutEdit"/>).
    /// </summary>
    public int StartClutTask(FieldWorld world, int task, int a, int row)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return -1; }
        int record = StartTask(task);
        if (record < 0) return -1;
        world.Variables[0] = 0;
        RecordWords[record, 2] = (short)a; RecordWords[record, 3] = (short)row; RecordWords[record, 4] = 0;
        ClutTaskWord = 0;
        return record;
    }

    /// <summary>
    /// The picture handler of vram_copy_task (the same code built at another address in every slot that has it, with the
    /// slot's own globals; the copies differ only in the address of their own data word. The slots and their task ids:
    /// 1/17, 7/24, 10/25, 15/14, 19/21, 34/28, 36/13, 37/12, 40/18, 43/24, 44/9, 48/17, 49/14, 54/17, 56/13, 57/20,
    /// 58/9, 59/13, 65/14, 69/10, 72/17, 73/8, 74/11, 76/5, 82/6, 84/12, 86/7 and 112/3) over the
    /// task's record (+0x04 the
    /// mode, +0x06 the row, +0x08 a frame counter) and <see cref="ClutTaskWord"/> (a level). Each frame: an opaque gouraud
    /// backdrop over the picture (<see cref="ScreenBackdrop"/>), red 96 at the top to red 64 at the bottom; the counter
    /// grows. The picture is the 255 × 96 block at texels (0, 0) of texture page x 320 + 64 × row (4-bit, blend rule 1)
    /// with the colour table at line 480 + row, drawn semi-transparent (<see cref="OverlayQuad"/>) at (32, 64):
    /// <list type="bullet">
    /// <item>Mode 0, from counter 301: whole, in grey level / 32 (level kept to 0..4096, then +128 a frame).</item>
    /// <item>Mode 1, from counter 281: revealed from the left, level columns wide (level kept to 0..255, then +6 a frame),
    /// in neutral grey 128; while not all shown, texel column level is stretched over the rest of the picture to x 320.</item>
    /// <item>Mode 2, from counter 261: line by line, each line moved sideways by r % s - s / 2 for a fresh random draw r
    /// and s = (4096 - level) × 96 / 4096 (none at level 4096), in grey level / 32 (level kept to 0..4096, then +96).</item>
    /// </list>
    /// From counter 396 on, var[0] is cleared each frame. The task runs on. The game's random generator is not
    /// reproduced (<see cref="FieldWorld.NextRandom"/>). Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("display.picture", 0xf9e8053f13bdf922ul, 0x69aca2486ff0f2a9ul, 0x30cd249b1adbda2bul, 0xd12a2ea9839cacd5ul, 0x8e05a21c25f95956ul,
        0xe38e0a33d61a88eaul, 0xa5f40f38be789cddul, 0x4f62c3acac809239ul, 0x971448675e5fbd87ul,
        0x9ee98f9b85bfbdc5ul, 0xce2c7bff21c03799ul, 0xa358d4eea2443a0dul, 0xaba3f49520e399daul,
        0x640317e6a7080c33ul, 0x6d84d2d03344a23cul, 0x81b0bccfb4a8f21eul, 0x99cc8e90006b1323ul,
        0x228da393967862b8ul, 0x861b21c23db6ae9cul, 0x9c35bf38d5faa1eful, 0x6645d359740b8b6eul,
        0xd3e214a7e45ede64ul, 0x0f379ba5a87d2cf4ul, 0x86b31b4f245fdb07ul, 0x5f9f4be47b41fffcul,
        0x3abb5544f6846409ul, 0x6a4ff90436178268ul, 0xa169e742eef19d10ul)]
    internal bool PictureHandler(FieldWorld world, int record)
    {
        var top = new ScreenColor(96, 0, 0);
        var bottom = new ScreenColor(64, 0, 0);
        Draws.Add(new ScreenBackdrop(new(0, 0, top), new(320, 0, top), new(0, 224, bottom), new(320, 224, bottom)));
        int mode = RecordWords[record, 2], row = RecordWords[record, 3];
        int counter = ++RecordWords[record, 4];
        ushort page = (ushort)((row * 64 + 320) >> 6 & 15 | 0x20), clut = (ushort)((480 + row) << 6);
        void Picture(int x0, int x1, int y0, int y1, int u0, int u1, int v0, int v1, byte grey) =>
            Draws.Add(new OverlayQuad(new((short)x0, (short)y0, (byte)u0, (byte)v0, grey, grey, grey), new((short)x1, (short)y0, (byte)u1, (byte)v0, grey, grey, grey),
                new((short)x0, (short)y1, (byte)u0, (byte)v1, grey, grey, grey), new((short)x1, (short)y1, (byte)u1, (byte)v1, grey, grey, grey), page, clut, false));
        switch (mode)
        {
            case 0 when counter >= 301:
            {
                ClutTaskWord = Math.Clamp(ClutTaskWord, 0, 4096);
                Picture(32, 287, 64, 160, 0, 255, 0, 96, (byte)(ClutTaskWord * 128 >> 12));
                if (ClutTaskWord != 4096) ClutTaskWord += 128;
                break;
            }
            case 1 when counter >= 281:
            {
                ClutTaskWord = Math.Clamp(ClutTaskWord, 0, 255);
                int shown = ClutTaskWord;
                Picture(32, 32 + shown, 64, 160, 0, shown, 0, 96, 128);
                if (shown != 255) Picture(32 + shown, 320, 64, 160, shown, shown + 1, 0, 96, 128);
                ClutTaskWord += 6;
                break;
            }
            case 2 when counter >= 261:
            {
                ClutTaskWord = Math.Clamp(ClutTaskWord, 0, 4096);
                int spread = (4096 - ClutTaskWord) * 96 >> 12;
                byte grey = (byte)(ClutTaskWord * 128 >> 12);
                for (int line = 0; line < 96; line++)
                {
                    int shift = ClutTaskWord != 4096 ? world.NextRandom(32768) % spread - spread / 2 : 0;
                    Picture(32 + shift, 32 + shift + 255, 64 + line, 65 + line, 0, 255, line, line + 1, grey);
                }
                if (ClutTaskWord != 4096) ClutTaskWord += 96;
                break;
            }
        }
        if (counter >= 396) world.Variables[0] = 0;
        return true;
    }

    // ---- slot 38: horizontal shake (C0101) -----------------------------------------------------------------------------


    /// <summary>
    /// C0101(task, amplitude) (slot 38, 20 sites, amplitudes 1..4): when the task runs, stops it and puts the display's x
    /// offset (<see cref="FieldWorld.DisplayX"/>) back to 0. Otherwise starts it in the first free record and stores the
    /// amplitude there (with no free record the retail routine writes past the table; that is rejected here).
    /// </summary>
    public void StartHorizontalShake(FieldWorld world, int task, int amplitude)
    {
        int record = ToggleHorizontalShake(world, task);
        if (record < 0) return;
        RecordWords[record, 5] = (short)amplitude;
    }

    /// <summary>
    /// C0167(task) (slot 36, 10 sites), and the first half of C0101: when the task runs, stops it, puts
    /// <see cref="FieldWorld.DisplayX"/> back to 0 and returns -1; otherwise starts it in the first free record and
    /// returns it. With no free record C0167 does nothing, while C0101 writes past the table (rejected here).
    /// </summary>
    public int ToggleHorizontalShake(FieldWorld world, int task, bool rejectFull = true)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; world.DisplayX = 0; return -1; }
        int record = StartTask(task);
        if (record < 0 && rejectFull) throw new InvalidOperationException("C0101 found no free task record; the retail routine writes past the table");
        return record;
    }

    // ---- slot 1: banner strips (C0171) ---------------------------------------------------------------------------------

    /// <summary>
    /// One of the 29 12-byte lines of C0171's ripple (slot 1: 0x80151F48), which the ripple handler
    /// (<see cref="RippleHandler"/>) draws bands between: its picture line (+0x00, 8 apart), the horizontal wave's
    /// offset (+0x02), the texel row it samples (+0x04), the vertical wave's offset (+0x06) and the texture pages of its
    /// two quads (+0x08, +0x0A: 0x120 | n, 15-bit direct colour at page x n × 64, blend rule 1).
    /// </summary>
    public sealed class Strip
    {
        public short Y, OffsetX, Row, OffsetY, PageA, PageB;
    }

    public const int StripCount = 29;
    public readonly Strip[] Strips = CreateStrips();
    private static Strip[] CreateStrips() { var strips = new Strip[StripCount]; for (int i = 0; i < StripCount; i++) strips[i] = new(); return strips; }

    /// <summary>
    /// C0171's two waves (+0x00 and +0x18 of its block at 0x801520A8): nine halfwords each, three ramped values as
    /// (value, delta, maximum): the phase step from line to line, the phase speed per frame and the amplitude. Each has
    /// a present mark (the wave runs) and its phase word, cleared on load. Wave A moves the lines sideways, wave B up and
    /// down.
    /// </summary>
    public readonly short[] StripKeyA = new short[9], StripKeyB = new short[9];
    public short StripKeyAPresent, StripKeyBPresent;
    public int StripKeyAWord, StripKeyBWord;
    /// <summary>C0171's background colour (+0x30..+0x32) and its value (+0x34): the picture copy lies at VRAM x 320 + 64 × value.</summary>
    public byte StripRed, StripGreen, StripBlue;
    public int StripValue;

    /// <summary>
    /// C0171(task, keyA, keyB, red, green, blue, value) (slot 1, 10 sites): stops the task when it runs. Otherwise, when
    /// a record is free, starts it and resets the 29 lines (picture line and texel row 8i, offsets 0, texture pages
    /// 0x120 | ((value + 5) &amp; 15) and 0x120 | ((value + 9) &amp; 15)), stores the colour and value, and loads each keyframe from nine halfwords at the
    /// script address given (expression 0x15) in <paramref name="slot"/>, marking it present; an address of 0 marks it
    /// absent.
    /// </summary>
    public void StartStrips(EventSlot slot, int task, int keyA, int keyB, int red, int green, int blue, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        short clutA = (short)(((value + 5) & 15) | 0x120), clutB = (short)(((value + 9) & 15) | 0x120);  // texture pages
        for (int i = 0; i < StripCount; i++)
        {
            var strip = Strips[i];
            strip.Y = strip.Row = (short)(i * 8); strip.OffsetX = strip.OffsetY = 0; strip.PageA = clutA; strip.PageB = clutB;
        }
        StripRed = (byte)red; StripGreen = (byte)green; StripBlue = (byte)blue; StripValue = value;
        StripKeyAPresent = Load(StripKeyA, keyA); StripKeyAWord = 0;
        StripKeyBPresent = Load(StripKeyB, keyB); StripKeyBWord = 0;

        short Load(short[] key, int address)
        {
            if (address == 0) return 0;
            int offset = EventSlot.OffsetOf((ushort)address);
            if (offset < EventSlot.ScriptStart || offset + 18 > slot.ValidLength)
                throw new InvalidOperationException($"C0171 keyframe {address:X4} lies outside slot {slot.Index}'s valid image");
            for (int i = 0; i < key.Length; i++) key[i] = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(slot.Image.Span[(offset + 2 * i)..]);
            return 1;
        }
    }

    /// <summary>
    /// Slot 1's ripple, task 14 (0xe467ed15a40cc579), over C0171's lines and waves; it never ends its task. Each frame:
    /// wave A, when present, gives lines 0..27 the x offset sin(phase) × amplitude / 2^20 (the phase starting at its
    /// word and stepping by the phase step from line to line), then its word moves on by the speed; wave B the same for
    /// lines 1..27's y offset (0 while its amplitude is 0). Then each of the six ramped values takes its delta and is
    /// kept within 0..maximum. It draws the picture copy back as 28 bands between consecutive lines
    /// (<see cref="RipplePicture"/>) over a background quad in the colour, and copies the frame to the copy's place for
    /// the next frame. Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot1.ripple", 0xe467ed15a40cc579ul)]
    internal bool RippleHandler(FieldWorld world, int record)
    {
        if (StripKeyAPresent != 0)
        {
            int phase = StripKeyAWord;
            for (int i = 0; i < StripCount - 1; i++) { Strips[i].OffsetX = (short)(Sine(phase) * StripKeyA[6] >> 20); phase += StripKeyA[0]; }
            StripKeyAWord += StripKeyA[3];
        }
        if (StripKeyBPresent != 0)
        {
            int phase = StripKeyBWord;
            for (int i = 1; i < StripCount - 1; i++)
            {
                Strips[i].OffsetY = StripKeyB[6] == 0 ? (short)0 : (short)(Sine(phase) * StripKeyB[6] >> 20);
                phase += StripKeyB[0];
            }
            StripKeyBWord += StripKeyB[3];
        }
        foreach (var key in (short[][])[StripKeyA, StripKeyB])
            for (int j = 0; j < 9; j += 3)
            {
                int value = key[j] + key[j + 1];
                key[j] = (short)(value < 0 ? 0 : value > key[j + 2] ? key[j + 2] : value);
            }
        var lines = new RippleLine[StripCount];
        for (int i = 0; i < StripCount; i++)
        {
            var strip = Strips[i];
            lines[i] = new RippleLine(strip.OffsetX, (short)(strip.Y + strip.OffsetY), (byte)strip.Row, strip.PageA, strip.PageB);
        }
        Draws.Add(new RipplePicture(lines, new ScreenColor(StripRed, StripGreen, StripBlue), (short)(320 + 64 * StripValue)));
        return true;
    }

    // ---- C0124 (3 copies) ----------------------------------------------------------------------------------------------

    /// <summary>The block of C0124's task: two halfwords cleared on start and its two values.</summary>
    public short Slot124Word0, Slot124Word2, Slot124A, Slot124B;

    /// <summary>
    /// C0124(task, a, b) (3 copies, 6 sites, always (task, 320, 256)): stops the task when it runs. Otherwise, when a
    /// record is free, starts it, stores the values and clears story flag 1845.
    /// </summary>
    public void StartSlot124Task(FieldWorld world, int task, int a, int b)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot124Word0 = 0; Slot124Word2 = 0; Slot124A = (short)a; Slot124B = (short)b;
        world.Flags[1845] = 0;
    }

    /// <summary>
    /// The handler of C0101's task (slot 38): adds the record's amplitude (+0x0A) times -1 when
    /// <see cref="FieldWorld.HandlerPhase"/> is 0, or +1 when it is 1, to the display's x offset (a byte, wrapping); the
    /// task runs until C0101 stops it. Established from the handler's code (the user's allowed last resort): it indexes
    /// a two-entry table {-1, 1} on its stack with the dispatcher's third argument; any other value reads past the table
    /// and is rejected here.
    /// </summary>
    [FieldTaskHandler("display.shake_x", 0xa288b0321934044aul)]
    internal bool HorizontalShakeHandler(FieldWorld world, int record)
    {
        int sign = world.HandlerPhase switch
        {
            0 => -1,
            1 => 1,
            _ => throw new InvalidOperationException($"the slot 38 shake handler indexes {{-1, 1}} with {world.HandlerPhase}"),
        };
        world.DisplayX = (sbyte)(world.DisplayX + sign * RecordWords[record, 5]);
        return true;
    }
}
