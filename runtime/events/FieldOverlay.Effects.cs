// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The effect tasks: launchers, their overlay state and the per-frame handlers that draw sparks, drips, glows, bursts,
/// particles, rings, effect meshes and colour fades (their draws are <see cref="TaskDraw"/> records). Each was
/// established by reading the launcher's and the handler's code (the user's allowed last resort) and is written
/// independently; overlay addresses are given for cross-reference.
/// </summary>
public sealed partial class FieldOverlay
{
    // The effect meshes of the effect slots (92 to 117): five 80-byte records of overlay globals, their loaders and their
    // renderer. Established by reading the routines' code in the installed slots (the user's allowed last resort) and
    // written independently.
    /// <summary>
    /// One effect record after its flag byte (+0x00, <see cref="EffectRecordState"/>: bit 0 shown, bit 1 and bit 2 a
    /// wave in x and in y, bit 3 a colour ramp, bit 4 a move). The tables are absolute addresses in the slot's image.
    /// </summary>
    public sealed class EffectMesh
    {
        /// <summary>+0x02: the number of quads.</summary>
        public short Count;
        /// <summary>+0x04: the vertex table (8 bytes a vertex: x, y, z and an ordering-table entry, s16).</summary>
        public uint Vertices;
        /// <summary>+0x08: the quads' vertex indices (four s16 a quad, in corner order A, B, C, D).</summary>
        public uint Indices;
        /// <summary>+0x0C: the quads' texture attributes (7 bytes a quad: page x, page y, palette row, u0, v0, u1, v1).</summary>
        public uint Attributes;
        /// <summary>+0x10..+0x1C: the position (x and y in 256ths of a screen pixel, z in 256ths of a model unit) and a fourth word.</summary>
        public int X, Y, Z, W;
        /// <summary>+0x20..+0x2C: the move's end position (bit 4).</summary>
        public int ToX, ToY, ToZ, ToW;
        /// <summary>+0x30, +0x32, +0x34, +0x36, +0x38: the wave's vertices a row, its rows, amplitude, phase step a row and phase.</summary>
        public short WaveColumns, WaveRows, WaveAmplitude, WaveStep, WavePhase;
        /// <summary>+0x3A: the move's frames; +0x4E its counter.</summary>
        public short MoveFrames, MoveCounter;
        /// <summary>+0x3C: the colour ramp's frames, +0x3E..+0x42 its steps (64ths a frame), +0x44..+0x46 its base colour, +0x4C its counter.</summary>
        public short RampFrames, RampRed, RampGreen, RampBlue, RampCounter;
        public byte BaseRed, BaseGreen, BaseBlue;
        /// <summary>+0x47..+0x49: the colour the quads are drawn with.</summary>
        public byte Red, Green, Blue;
        /// <summary>+0x4A: the draw mode: blend rule in bits 0–1, raw texture bit 6, semi-transparency bit 7.</summary>
        public byte Mode;
    }

    public readonly EffectMesh[] EffectMeshes = [new(), new(), new(), new(), new()];

    /// <summary>
    /// The record loader every effect slot links: record <paramref name="index"/> takes the flags, the quad count, the
    /// three tables, the position x, y, z and the colour; its draw mode becomes 0. The fourth position word and every
    /// other field are left as they were.
    /// </summary>
    public void LoadEffectMesh(int index, byte flags, short count, uint vertices, uint indices, uint attributes, int x, int y, int z, byte red, byte green, byte blue)
    {
        EffectRecordState[index] = flags;
        var mesh = EffectMeshes[index];
        mesh.Count = count; mesh.Vertices = vertices; mesh.Indices = indices; mesh.Attributes = attributes; mesh.Mode = 0;
        mesh.X = x; mesh.Y = y; mesh.Z = z;
        mesh.Red = red; mesh.Green = green; mesh.Blue = blue;
    }

    /// <summary>
    /// effect_move(index, x, y, z, frames, absolute) (0x5997a8afd482ea52), 4 sites in slots 100, 102 and 104: record
    /// <paramref name="index"/>'s move ends at (x, y, z)·256 when <paramref name="absolute"/> (16 bits) is non-zero, else
    /// at its position plus (x, y, z)·256 with the fourth end word 0; the frames (16 bits) are set, the counter cleared and
    /// flag bit 4 set.
    /// </summary>
    public void MoveEffectMesh(int index, int x, int y, int z, int frames, int absolute)
    {
        var mesh = EffectMeshes[index];
        if ((short)absolute != 0) { mesh.ToX = x << 8; mesh.ToY = y << 8; mesh.ToZ = z << 8; }
        else { mesh.ToW = 0; mesh.ToX = mesh.X + (x << 8); mesh.ToY = mesh.Y + (y << 8); mesh.ToZ = mesh.Z + (z << 8); }
        mesh.MoveFrames = (short)frames; mesh.MoveCounter = 0;
        EffectRecordState[index] |= 0x10;
    }

    /// <summary>
    /// effect_ramp(index, red, green, blue, frames) (0xf0047f25766463ce), 2 sites in slot 94: record
    /// <paramref name="index"/>'s colour ramp starts from its current colour, with each step
    /// (target·64 - colour·64) / frames (targets 16 bits, the division toward zero), the frames (16 bits), the counter
    /// 0, and flag bit 3 set.
    /// </summary>
    public void RampEffectMesh(int index, int red, int green, int blue, int frames)
    {
        var mesh = EffectMeshes[index];
        if ((short)frames == 0) throw new InvalidOperationException("an effect ramp of 0 frames divides by zero");
        mesh.RampRed = (short)((((short)red << 6) - (mesh.Red << 6)) / (short)frames);
        mesh.RampGreen = (short)((((short)green << 6) - (mesh.Green << 6)) / (short)frames);
        mesh.RampBlue = (short)((((short)blue << 6) - (mesh.Blue << 6)) / (short)frames);
        mesh.RampCounter = 0;
        mesh.BaseRed = mesh.Red; mesh.BaseGreen = mesh.Green; mesh.BaseBlue = mesh.Blue;
        mesh.RampFrames = (short)frames;
        EffectRecordState[index] |= 0x08;
    }

    /// <summary>The highest vertex index of the wave buffer (the retail buffer is a slot global; a quad that indexes past
    /// the rows the wave wrote would read stale entries, which faults here instead).</summary>
    private const int EffectWaveBufferLimit = 4096;

    /// <summary>
    /// The effect mesh renderer, the task handler of 20 effect slots (92 to 117; started with task_toggle). Every frame,
    /// for each of the five records whose flag bit 0 is set, in order:
    /// <list type="bullet">
    /// <item>bit 3 (colour ramp): while the counter is not past the frames, the colour becomes base + step·counter/64
    /// (8-bit) on each channel and the counter counts; past them, bit 3 clears;</item>
    /// <item>bit 4 (move): while the counter is not past the frames, the counter counts and this frame's x, y, z blend
    /// from the position to the end position by counter·(8192 / frames)/8192 (each in whole 256ths, divisions toward
    /// zero); past them, bit 4 clears, the position becomes the end position and the counter 0;</item>
    /// <item>bit 1 or bit 2 (wave): the phase grows by 32; row r of the vertex table (columns vertices) is displaced by
    /// amplitude·sin(phase + step·r)/4096 in x (bit 1) and in y (bit 2); every quad whose first corner's y plus y/256 is
    /// at most 100 and whose last corner's y plus y/256 at least -100 is drawn in ordering-table entry 512, its corners
    /// from the displaced vertices with z + z/256, offset by (x/256 - var[17], y/256 - var[18]) (the record's own
    /// position, not the move's);</item>
    /// <item>otherwise every quad is drawn with this frame's position: corners z + z/256, offset by
    /// (x/256 - var[17], y/256 - var[18]), in the ordering-table entry the first index's vertex names (its fourth
    /// halfword) or, when that is 0, entry 512 + the record's index.</item>
    /// </list>
    /// Each quad's texture page is (mode &amp; 3)·32 | 0x80 | (page y &amp; 1)·16 | (page x &amp; 15), its palette
    /// (row + 400)·64, its corners' coordinates (u0, v0), (u1, v0), (u0, v1), (u1, v1); see <see cref="EffectMeshQuad"/>.
    /// The task never ends itself.
    /// </summary>
    [FieldTaskHandler("effect.mesh_renderer", 0x3e38d37db5d0bde0ul)]
    internal bool EffectMeshHandler(FieldWorld world, int record)
    {
        var slot = RunningSlot ?? throw new InvalidOperationException("the effect mesh renderer runs outside RunTasks");
        var image = slot.Image;
        short Half(uint address)
        {
            if (!slot.Contains(address) || !slot.Contains(address + 1))
                throw new InvalidOperationException($"effect mesh data at {address:X8} lies outside slot {slot.Index}'s valid image");
            return BinaryPrimitives.ReadInt16LittleEndian(image.Span[(int)(address - EventSlot.Base)..]);
        }
        byte Byte(uint address) => slot.Contains(address)
            ? image.Span[(int)(address - EventSlot.Base)]
            : throw new InvalidOperationException($"effect mesh data at {address:X8} lies outside slot {slot.Index}'s valid image");

        for (int index = 0; index < 5; index++)
        {
            if ((EffectRecordState[index] & 1) == 0) continue;
            var mesh = EffectMeshes[index];
            int x = mesh.X, y = mesh.Y, z = mesh.Z;
            if ((EffectRecordState[index] & 8) != 0) StepRamp(index, mesh);
            if ((EffectRecordState[index] & 16) != 0) StepMove(index, mesh, ref x, ref y, ref z);
            var rotation = (short[])EffectRotation.Clone();
            var translation = (int[])EffectTranslation.Clone();
            short offsetX = (short)((mesh.X >> 8) - world.Variables[17]), offsetY = (short)((mesh.Y >> 8) - world.Variables[18]);
            if ((EffectRecordState[index] & 6) != 0)
            {
                mesh.WavePhase += 32;
                var wave = new (short X, short Y, short Z)[Math.Max(0, mesh.WaveColumns * mesh.WaveRows)];
                for (int row = 0; row < mesh.WaveRows; row++)
                {
                    int shift = mesh.WaveAmplitude * Sine(mesh.WavePhase + mesh.WaveStep * row) >> 12;
                    int dx = (EffectRecordState[index] & 2) != 0 ? shift : 0, dy = (EffectRecordState[index] & 4) != 0 ? shift : 0;
                    for (int column = 0; column < mesh.WaveColumns; column++)
                    {
                        int at = row * mesh.WaveColumns + column;
                        if (at >= EffectWaveBufferLimit) throw new InvalidOperationException($"effect wave vertex {at} is past the buffer");
                        uint vertex = mesh.Vertices + 8 * (uint)at;
                        wave[at] = ((short)(Half(vertex) + dx), (short)(Half(vertex + 2) + dy), Half(vertex + 4));
                    }
                }
                int lift = mesh.Y >> 8;
                for (int quad = 0; quad < mesh.Count; quad++)
                {
                    var corners = new (short X, short Y, short Z)[4];
                    for (int corner = 0; corner < 4; corner++)
                    {
                        int at = Half(mesh.Indices + 8 * (uint)quad + 2 * (uint)corner);
                        if (at < 0 || at >= wave.Length) throw new InvalidOperationException($"effect wave quad {quad} indexes vertex {at}, which the wave did not write");
                        corners[corner] = (wave[at].X, wave[at].Y, (short)(wave[at].Z + (mesh.Z >> 8)));
                    }
                    if (corners[0].Y + lift >= 101 || corners[3].Y + lift < -100) continue;
                    Draw(mesh, quad, corners, 512);
                }
            }
            else
            {
                offsetX = (short)((x >> 8) - world.Variables[17]); offsetY = (short)((y >> 8) - world.Variables[18]);
                short first = Half(mesh.Indices);
                short entry = Half(mesh.Vertices + 8 * (uint)first + 6);
                int ordering = entry != 0 ? entry : 512 + index;
                for (int quad = 0; quad < mesh.Count; quad++)
                {
                    var corners = new (short X, short Y, short Z)[4];
                    for (int corner = 0; corner < 4; corner++)
                    {
                        uint vertex = mesh.Vertices + 8 * (uint)Half(mesh.Indices + 8 * (uint)quad + 2 * (uint)corner);
                        corners[corner] = (Half(vertex), Half(vertex + 2), (short)(Half(vertex + 4) + (z >> 8)));
                    }
                    Draw(mesh, quad, corners, ordering);
                }
            }

            void Draw(EffectMesh mesh, int quad, (short X, short Y, short Z)[] corners, int ordering)
            {
                uint attributes = mesh.Attributes + 7 * (uint)quad;
                byte u0 = Byte(attributes + 3), v0 = Byte(attributes + 4), u1 = Byte(attributes + 5), v1 = Byte(attributes + 6);
                ushort page = (ushort)((mesh.Mode & 3) << 5 | 0x80 | (Byte(attributes + 1) & 1) << 4 | Byte(attributes) & 15);
                ushort clut = (ushort)((Byte(attributes + 2) + 400) << 6);
                Draws.Add(new EffectMeshQuad(
                    new(corners[0].X, corners[0].Y, corners[0].Z, u0, v0), new(corners[1].X, corners[1].Y, corners[1].Z, u1, v0),
                    new(corners[2].X, corners[2].Y, corners[2].Z, u0, v1), new(corners[3].X, corners[3].Y, corners[3].Z, u1, v1),
                    rotation, translation, offsetX, offsetY, new ScreenColor(mesh.Red, mesh.Green, mesh.Blue), page, clut,
                    (mesh.Mode & 0x80) != 0, (mesh.Mode & 0x40) != 0, ordering));
            }
        }
        return true;
    }

    private void StepRamp(int index, EffectMesh mesh)
    {
        if (mesh.RampFrames < mesh.RampCounter) { EffectRecordState[index] &= 0xF7; return; }
        int counter = mesh.RampCounter;
        mesh.RampCounter++;
        mesh.Red = (byte)(mesh.BaseRed + (mesh.RampRed * counter >> 6));
        mesh.Green = (byte)(mesh.BaseGreen + (mesh.RampGreen * counter >> 6));
        mesh.Blue = (byte)(mesh.BaseBlue + (mesh.RampBlue * counter >> 6));
    }

    private void StepMove(int index, EffectMesh mesh, ref int x, ref int y, ref int z)
    {
        if (mesh.MoveFrames < mesh.MoveCounter)
        {
            EffectRecordState[index] &= 0xEF;
            mesh.X = mesh.ToX; mesh.Y = mesh.ToY; mesh.Z = mesh.ToZ; mesh.W = mesh.ToW;
            x = mesh.ToX; y = mesh.ToY; z = mesh.ToZ;
            mesh.MoveCounter = 0;
            return;
        }
        if (mesh.MoveFrames == 0) throw new InvalidOperationException("an effect move of 0 frames divides by zero");
        int step = 8192 / mesh.MoveFrames;
        mesh.MoveCounter++;
        int t = unchecked(mesh.MoveCounter * step);
        x = Blend(mesh.X, mesh.ToX); y = Blend(mesh.Y, mesh.ToY); z = Blend(mesh.Z, mesh.ToZ);

        int Blend(int from, int to) => unchecked((from / 256 * (8192 - t) + to / 256 * t) / 8192 << 8);
    }

    // The fireballs of slot 56. Established by reading the launcher and the handler (the user's allowed last resort) and
    // written independently.
    /// <summary>One of the 24 fireball entries (36 bytes each); positions in whole field units, y offsets in 1/256.</summary>
    public sealed class Fireball
    {
        public bool Active;
        public short Progress, Delay, Wait, Fall, Gravity, Rise;
        public short FromX, FromY, FromZ, ToX, ToY, ToZ;
        public int Life;
    }

    public const int FireballCount = 24;
    public readonly Fireball[] Fireballs = CreateFireballs();

    /// <summary>The overlay word the handler sets to 1 whenever a fireball sets off; the launcher clears it when it starts the task.</summary>
    public int FireballLaunched;

    private static Fireball[] CreateFireballs()
    {
        var fireballs = new Fireball[FireballCount];
        for (int i = 0; i < fireballs.Length; i++) fireballs[i] = new Fireball();
        return fireballs;
    }

    /// <summary>
    /// fireball_add(task, x0, y0, z0, x1, y1, z1), 26 sites in slot 56: starts the task unless it runs (clearing
    /// <see cref="FireballLaunched"/> and freeing the 24 entries); then the first free entry becomes a fireball from
    /// the first point to the second with a fall speed of -1536, gravity 73, a rise of 0, progress 0 and a life drawn
    /// as (rand % 10) * 2 + 10, which is also its first delay and wait. None free: nothing. The retail rand() sequence
    /// is not reproduced; the draw is <see cref="FieldWorld.NextRandom"/>(10).
    /// </summary>
    public void AddFireball(FieldWorld world, int task, int x0, int y0, int z0, int x1, int y1, int z1)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
        {
            FireballLaunched = 0;
            foreach (var entry in Fireballs) entry.Active = false;
        }
        var fireball = Array.Find(Fireballs, entry => !entry.Active);
        if (fireball is null) return;
        fireball.Active = true; fireball.Fall = -1536; fireball.Gravity = 73; fireball.Rise = 0; fireball.Progress = 0;
        fireball.Life = world.NextRandom(10) * 2 + 10;
        fireball.FromX = (short)x0; fireball.FromY = (short)y0; fireball.FromZ = (short)z0;
        fireball.ToX = (short)x1; fireball.ToY = (short)y1; fireball.ToZ = (short)z1;
        fireball.Delay = fireball.Wait = (short)fireball.Life;
    }

    /// <summary>
    /// The fireball handler, which never ends its task. For each active entry: while its delay runs it counts down.
    /// In flight (progress below 4096), progress 0 sets <see cref="FireballLaunched"/>; progress grows by 96 (held to
    /// 0..4096) and the point is (from * (4096 - p) + to * p) / 4096 per axis; the rise takes the fall speed (or 0 on
    /// the frame progress reaches 4096) and the fall speed takes gravity; the drawn y is (y + rise) / 256. The disc is
    /// drawn there (<see cref="FieldGlow"/>) and the point tested against the leader
    /// (<see cref="FieldWorld.Scorch"/>). Landed, the wait counts down and then the entry sets off again with its
    /// life as delay and wait. Divisions are toward zero.
    /// </summary>
    [FieldTaskHandler("display.fireballs", 0x9ddb943455266f48ul)]
    internal bool FireballHandler(FieldWorld world, int record)
    {
        foreach (var ball in Fireballs)
        {
            if (!ball.Active) continue;
            if (ball.Delay != 0) { ball.Delay--; continue; }
            if (ball.Progress == 4096)
            {
                if (ball.Wait != 0) { ball.Wait--; continue; }
                ball.Fall = -1536; ball.Progress = 0; ball.Rise = 0; ball.Gravity = 73;
                ball.Delay = ball.Wait = (short)ball.Life;
                continue;
            }
            if (ball.Progress == 0) FireballLaunched = 1;
            int p = Math.Clamp((short)(ball.Progress + 96), (short)0, (short)4096);
            ball.Progress = (short)p;
            int rest = 4096 - p;
            int x = (rest * ball.FromX + p * ball.ToX) / 4096;
            int y = (rest * ball.FromY + p * ball.ToY) / 4096;
            int z = (rest * ball.FromZ + p * ball.ToZ) / 4096;
            ball.Rise = p == 4096 ? (short)0 : (short)(ball.Rise + ball.Fall);
            ball.Fall = (short)(ball.Fall + ball.Gravity);
            y = (y + ball.Rise) / 256;
            Draws.Add(new FieldGlow(x, y, z));
            world.Scorch(x, y, z);
        }
        return true;
    }

    // ---- slot 43: drips that fall and splash -----------------------------------------------------------------------------

    /// <summary>One drip (18 bytes from an emitter's +0x14): state (0 free, 1 falling, 2 splashing), position in 1/64 script units relative to its emitter, level, velocity and gravity (which a splash reuses as its counter).</summary>
    public sealed class Drip
    {
        public short State, X, Y, Z, Level, VelocityX, VelocityY, VelocityZ, Gravity;
    }

    /// <summary>One of slot 43's four drip emitters (1,460 bytes at 0x80155570): in use (+0), position in script units (+2..+6), wind along x and z (+0x0A, +0x0C), a cleared word (+0x10) and 80 drips.</summary>
    public sealed class DripEmitter
    {
        public short Active, X, Y, Z, WindX, WindZ;
        public int Word10;
        public readonly Drip[] Drips = CreateDrips();

        private static Drip[] CreateDrips()
        {
            var drips = new Drip[DripsPerEmitter];
            for (int i = 0; i < drips.Length; i++) drips[i] = new Drip();
            return drips;
        }
    }

    public const int DripEmitterCount = 4, DripsPerEmitter = 80;
    public readonly DripEmitter[] DripEmitters = [new(), new(), new(), new()];

    /// <summary>
    /// drip_emitter_add(task, position, wind), slot 43's 0x589a9536971063bd (12 sites, task 14, each passing two script
    /// addresses: three halfwords x, y, z and two halfwords wind x, z): unless started, starts the task when a record is
    /// free, marks it started and frees every emitter and drip (the routine also fills a table of eight directions,
    /// sine and cosine of k × 512, which the splash reads; here they are <see cref="Sine"/> and <see cref="Cosine"/>).
    /// Then the first free emitter takes the point and the wind, clears its word and lets one drip go
    /// (<see cref="ReleaseDrip"/>). None free: nothing. The started flag is slot 43's halfword 0x8015514C, the word
    /// task_stop_unlatch clears there (called with the same task, 14), so it is <see cref="TaskLatch"/>; established by a
    /// store/load scan of both routines.
    /// </summary>
    public void AddDripEmitter(FieldWorld world, int task, short x, short y, short z, short windX, short windZ)
    {
        if (TaskLatch[IdIndex(task)] == 0 && StartTask(task) >= 0)
        {
            TaskLatch[IdIndex(task)] = 1;
            foreach (var emitter in DripEmitters)
            {
                emitter.Active = 0;
                foreach (var drip in emitter.Drips) drip.State = 0;
            }
        }
        int index = Array.FindIndex(DripEmitters, emitter => emitter.Active == 0);
        if (index < 0) return;
        var free = DripEmitters[index];
        free.Active = 1; free.X = x; free.Y = y; free.Z = z; free.WindX = windX; free.WindZ = windZ; free.Word10 = 0;
        ReleaseDrip(world, index);
    }

    /// <summary>
    /// Lets one drip of an emitter in use go: its first free drip starts falling from the emitter's point with level
    /// 8064, velocity (r % 32, -(r % 16 + 96), r % 32) and gravity r % 4 + 8, each r a fresh draw of the game's random
    /// generator (not reproduced: <see cref="FieldWorld.NextRandom"/> stands in). No free drip: nothing.
    /// </summary>
    private void ReleaseDrip(FieldWorld world, int emitter)
    {
        var source = DripEmitters[emitter];
        if (source.Active == 0) return;
        var drip = Array.Find(source.Drips, candidate => candidate.State == 0);
        if (drip is null) return;
        drip.State = 1; drip.X = 0; drip.Y = 0; drip.Z = 0; drip.Level = 8064;
        drip.VelocityX = (short)(world.NextRandom(32768) % 32);
        drip.VelocityY = (short)-(world.NextRandom(32768) % 16 + 96);
        drip.VelocityZ = (short)(world.NextRandom(32768) % 32);
        drip.Gravity = (short)(world.NextRandom(32768) % 4 + 8);
    }

    /// <summary>
    /// The drip handler, slot 43's task 14 (0x8e0a22e3ef248522), which never ends its task. For each emitter in turn it
    /// lets one drip go (<see cref="ReleaseDrip"/>) and then steps its 80 drips:
    /// <list type="bullet">
    /// <item>Falling: a <see cref="TaskWorldLine"/> in (64, 64, 128) from the drip's point (emitter + position / 64) to
    /// the point two frames of velocity on (emitter + (position + 2 × (velocity + wind)) / 64; no wind on y); then the
    /// position moves by the velocity and the wind, the y velocity takes the gravity, and when the line's start lay at
    /// y = -31 or below (screen down) the drip turns to a splash with its counter 0.</item>
    /// <item>Splashing: a ring of eight lines at y = -40 around the drip's x and z, radius counter / 64, joining the
    /// points at angles k × 512 (sine on x, cosine on z, products shifted right by 12), in colour (level / 128,
    /// level / 128, level / 64); then the counter grows by 32 and the level falls by 384, and at radius 10 the drip is
    /// free.</item>
    /// </list>
    /// Shifts are arithmetic and positions 16-bit, as the routine stores them.
    /// </summary>
    [FieldTaskHandler("slot43.drips", 0x8e0a22e3ef248522ul)]
    internal bool DripHandler(FieldWorld world, int record)
    {
        for (int e = 0; e < DripEmitterCount; e++)
        {
            ReleaseDrip(world, e);
            var emitter = DripEmitters[e];
            foreach (var drip in emitter.Drips)
            {
                if (drip.State == 0) continue;
                if (drip.State == 1) { StepFallingDrip(emitter, drip); continue; }
                StepSplash(emitter, drip);
            }
        }
        return true;
    }

    private void StepFallingDrip(DripEmitter emitter, Drip drip)
    {
        short x0 = (short)(emitter.X + (drip.X >> 6)), y0 = (short)(emitter.Y + (drip.Y >> 6)), z0 = (short)(emitter.Z + (drip.Z >> 6));
        short x1 = (short)(emitter.X + ((drip.X + ((drip.VelocityX + emitter.WindX) << 1)) >> 6));
        short y1 = (short)(emitter.Y + ((drip.Y + (drip.VelocityY << 1)) >> 6));
        short z1 = (short)(emitter.Z + ((drip.Z + ((drip.VelocityZ + emitter.WindZ) << 1)) >> 6));
        var blue = new ScreenColor(0x40, 0x40, 0x80);
        Draws.Add(new TaskWorldLine(new(new(x0, y0, z0), blue), new(new(x1, y1, z1), blue), ScreenBlend.Add));
        drip.X = (short)(drip.X + drip.VelocityX + emitter.WindX);
        drip.Y = (short)(drip.Y + drip.VelocityY);
        drip.VelocityY = (short)(drip.VelocityY + drip.Gravity);
        drip.Z = (short)(drip.Z + drip.VelocityZ + emitter.WindZ);
        if (y0 < -31) return;
        drip.State = 2; drip.Gravity = 0;
    }

    private void StepSplash(DripEmitter emitter, Drip drip)
    {
        int radius = drip.Gravity >> 6;
        short cx = (short)(emitter.X + (drip.X >> 6)), cz = (short)(emitter.Z + (drip.Z >> 6));
        var colour = new ScreenColor((byte)((ushort)drip.Level >> 7), (byte)((ushort)drip.Level >> 7), (byte)((ushort)drip.Level >> 6));
        int dx = radius * Sine(0) >> 12, dz = radius * Cosine(0) >> 12;
        for (int k = 1; k <= 8; k++)
        {
            int angle = (k & 7) * 512;
            int nx = radius * Sine(angle) >> 12, nz = radius * Cosine(angle) >> 12;
            Draws.Add(new TaskWorldLine(new(new((short)(cx + dx), -40, (short)(cz + dz)), colour),
                new(new((short)(cx + nx), -40, (short)(cz + nz)), colour), ScreenBlend.Add));
            dx = nx; dz = nz;
        }
        drip.Gravity = (short)(drip.Gravity + 32);
        drip.Level = (short)(drip.Level - 384);
        if (drip.Gravity >> 6 >= 10) drip.State = 0;
    }

    // ---- slot 51's task 11: glowing rings on actors ----------------------------------------------------------------------

    /// <summary>One of the three 16-byte glow entries (slot 51 at 0x80151CA8): in use (+0), the actor (+4) and the offset from it in script units (+8, +0x0A, +0x0C).</summary>
    public sealed class ActorGlow
    {
        public int Active, Actor;
        public short X, Y, Z;
    }

    public readonly ActorGlow[] ActorGlows = [new(), new(), new()];

    /// <summary>
    /// Slot 51's actor_glow(task, actor, x, y, z), 0x4eb29998ebe1a568 (2 sites: task 11, actor 120, offsets (2 or 0, -26,
    /// 0)): starts the task unless it runs (when a record is free, freeing the three entries). A negative actor frees the
    /// entry in use for actor -actor. Otherwise, unless an entry in use already holds the actor, the first free entry
    /// takes the actor and offset; none free: nothing.
    /// </summary>
    public void AddActorGlow(int task, int actor, int x, int y, int z)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in ActorGlows) entry.Active = 0;
        if (actor < 0)
        {
            var stopping = Array.Find(ActorGlows, entry => entry.Active != 0 && entry.Actor == -actor);
            if (stopping is not null) stopping.Active = 0;
            return;
        }
        if (Array.Exists(ActorGlows, entry => entry.Active != 0 && entry.Actor == actor)) return;
        var free = Array.Find(ActorGlows, entry => entry.Active == 0);
        if (free is null) return;
        free.Active = 1; free.Actor = actor; free.X = (short)x; free.Y = (short)y; free.Z = (short)z;
    }

    /// <summary>
    /// The actor glow handler (0x27fc4726cfc69ef2; slot 51 task 11 and slot 57 task 18). For each entry in use, at the
    /// actor's position (whole script units, toward zero) plus the entry's offset, two <see cref="TaskScreenRing"/>s:
    /// radius 0 to 4 from white (255, 255, 255) to the pulse colour, and 4 to 8 from the pulse colour to black. The pulse
    /// colour runs from (32, 64, 32) to (64, 128, 64) by s = sin(phase), as the GTE's interpolation computes it:
    /// <c>((c₁ · (4096 - s) &gt;&gt; 12) · 4096 + c₂ · s) &gt;&gt; 12</c> per channel. The phase (record +0x0A) then grows
    /// by 128 within 0..2047, so the glow breathes over 16 frames. With no entry in use the task ends.
    /// </summary>
    [FieldTaskHandler("actor.glow_rings", 0x27fc4726cfc69ef2ul)]
    internal bool ActorGlowHandler(FieldWorld world, int record)
    {
        int s = Sine(RecordWords[record, 5]);
        var pulse = new ScreenColor(Pulse(32, 64, s), Pulse(64, 128, s), Pulse(32, 64, s));
        bool any = false;
        foreach (var entry in ActorGlows)
        {
            if (entry.Active == 0) continue;
            any = true;
            var at = world.Actor(entry.Actor).Position;
            short x = (short)(entry.X + at.X / 256), y = (short)(entry.Y + at.Y / 256), z = (short)(entry.Z + at.Z / 256);
            Draws.Add(new TaskScreenRing(x, y, z, 0, 4, new ScreenColor(255, 255, 255), pulse));
            Draws.Add(new TaskScreenRing(x, y, z, 4, 8, pulse, new ScreenColor(0, 0, 0)));
        }
        RecordWords[record, 5] = (short)((RecordWords[record, 5] + 128) & 0x7FF);
        if (any) return true;
        Tasks[record] = 0;
        return false;

        static byte Pulse(int from, int to, int s) => (byte)((((from * (4096 - s)) >> 12 << 12) + to * s) >> 12);
    }

    // The spark fountain of slots 3, 4 and 41 (task 13): sparks that leap from four points of the slot's data and rings
    // that spread from the same points. Established from the launcher, the handler and its three subroutines (the user's
    // allowed last resort), written independently.
    /// <summary>One of the 36 sparks (24 bytes each; slot 4: 0x80159710).</summary>
    public sealed class Spark
    {
        /// <summary>+0x00: in use.</summary>
        public bool Live;
        /// <summary>+0x04, +0x08: x and z in 1/128 field units.</summary>
        public int X, Z;
        /// <summary>+0x0C: the arc's angle (4096ths of a turn); the spark dies once it passes 2048.</summary>
        public short Angle;
        /// <summary>+0x0E: the angle's step per frame; +0x0F: the arc's height.</summary>
        public byte Step, Height;
        /// <summary>+0x10, +0x12: the step of x and z per frame, in 1/128 units.</summary>
        public short StepX, StepZ;
        /// <summary>+0x14: the colour level; +0x15: what it loses per frame (a byte, so 255 gains 1).</summary>
        public byte Level, Fade;
    }

    /// <summary>One of the four ring sources (20 bytes each; slot 4: 0x80159498): a timer (+0x00) and three rings of 6 bytes from +0x02.</summary>
    public sealed class SparkRingSource
    {
        public sbyte Timer;
        public readonly SparkRing[] Rings = [new(), new(), new()];
    }

    /// <summary>A ring: in use (+0), its radius (+2, 1/256 units of the circle) and its grey level (+4).</summary>
    public sealed class SparkRing
    {
        public bool Live;
        public short Radius;
        public byte Level;
    }

    public const int SparkCount = 36, SparkSources = 4;
    public readonly Spark[] Sparks = CreateSparks();
    public readonly SparkRingSource[] SparkRingSources = [new(), new(), new(), new()];

    /// <summary>The launcher's circle (slot 4: 0x80159458): eight (cos, 0, sin) of i · 512 for the rings' eight corners.</summary>
    public readonly (short X, short Y, short Z)[] SparkCircle = new (short, short, short)[8];

    /// <summary>
    /// Eight halfwords the launcher sets to 0..7 (slot 4: 0x80159440) and the halfword after them (0x80159450) it
    /// clears; the task's handler does not read them, and no reader is established.
    /// </summary>
    public readonly short[] SparkOrder = new short[8];
    public short SparkOrderWord;

    /// <summary>
    /// Where each slot's handler reads its four source points (x, z halfword pairs) in the slot's own data: the link
    /// addresses of the table in the three slots that carry the handler.
    /// </summary>
    private static uint? SparkSourceTable(int slot) => slot switch { 3 => 0x8015719C, 4 => 0x801590C8, 41 => 0x8014FB7C, _ => null };

    private static Spark[] CreateSparks()
    {
        var sparks = new Spark[SparkCount];
        for (int i = 0; i < sparks.Length; i++) sparks[i] = new Spark();
        return sparks;
    }

    /// <summary>
    /// The spark fountain launcher (0x1d91348391dc27aa, slots 3 and 4, task 13; the slot 4 story routine calls it too):
    /// starts the task in the first free record with no check that it already runs, and only then frees the 36 sparks.
    /// Whatever happened it then frees every ring source's timer and rings, fills <see cref="SparkCircle"/> with
    /// (cos(512 i), 0, sin(512 i)) and <see cref="SparkOrder"/> with 0..7, and clears <see cref="SparkOrderWord"/>.
    /// </summary>
    public void StartSparks(int task)
    {
        if (StartTask(task) >= 0)
            foreach (var spark in Sparks) spark.Live = false;
        foreach (var source in SparkRingSources)
        {
            source.Timer = 0;
            foreach (var ring in source.Rings) ring.Live = false;
        }
        for (int i = 0; i < SparkCircle.Length; i++) SparkCircle[i] = ((short)Cosine(i * 512), 0, (short)Sine(i * 512));
        for (int i = 0; i < SparkOrder.Length; i++) SparkOrder[i] = (short)i;
        SparkOrderWord = 0;
    }

    /// <summary>The spark fountain handler (0x1c6d0963657955eb; slots 3, 4 and 41, task 13): see <see cref="RunSparks"/>. It never ends its task.</summary>
    [FieldTaskHandler("display.spark_fountain", 0x1c6d0963657955ebul)]
    internal bool SparkFountainHandler(FieldWorld world, int record)
    {
        RunSparks(world, RunningSlot ?? throw new InvalidOperationException("the spark fountain runs outside RunTasks"));
        return true;
    }

    /// <summary>
    /// One frame of the fountain, with the four source points read from <paramref name="slot"/>'s data (x, z halfword
    /// pairs, whole units). In order:
    /// <list type="number">
    /// <item>Spawn: walking the sparks in order, each free one, while fewer than three were spawned this frame, starts
    /// at source i &amp; 3 (shifted left by 7) with angle 0, a step of 100 + r % 80, a height of 5 + r % 5, a direction
    /// a = r % 4096 and steps ((r % 16 + 24) · cos a / 4096 &lt;&lt; 7) / step in x and the same with sin a in z (each r
    /// a new draw, in that order; divisions toward zero), a level of 80 and a fade of 1024 / its angle: a division by
    /// zero, whose quotient on the hardware is -1, so the fade byte is 255.</item>
    /// <item>Each spark in use whose angle is above 2048 is freed; any other moves by its steps, its angle grows by its
    /// step, and it is drawn as a <see cref="TaskFieldDot"/> at (x &gt;&gt; 7, (-height · sin(angle) &gt;&gt; 12) - 32,
    /// z &gt;&gt; 7) in (level - 32, level - 32, level); then the level loses the fade.</item>
    /// <item>Each ring source whose timer is above 0 counts down; otherwise the first free ring of the three starts with
    /// radius 512 and level 48 and the timer becomes 10 (none free: the timer stays).</item>
    /// <item>Each ring in use whose radius is above 4096 is freed; any other grows by 128 and its level falls by 1, and
    /// it is drawn as eight <see cref="TaskWorldLine"/>s in (level, level, level) joining corner i to corner i + 1 (mod 8)
    /// of the circle: corner i is the source plus (cos · r / 4096, -32, sin · r / 4096) of <see cref="SparkCircle"/>
    /// entry i, with r the radius's high byte (signed).</item>
    /// </list>
    /// The game's random generator is not reproduced: r is <see cref="FieldWorld.NextRandom"/>(32768). Coordinates are
    /// kept as halfwords, as the handler stores them.
    /// </summary>
    internal void RunSparks(FieldWorld world, EventSlot slot)
    {
        if (SparkSourceTable(slot.Index) is not { } table)
            throw new InvalidOperationException($"slot {slot.Index} has no spark fountain source table");
        int offset = (int)(table - EventSlot.Base);
        if (offset + 4 * SparkSources > slot.ValidLength)
            throw new InvalidOperationException($"the spark fountain's sources lie outside slot {slot.Index}'s valid image");
        var sources = new (short X, short Z)[SparkSources];
        for (int i = 0; i < SparkSources; i++)
            sources[i] = (BinaryPrimitives.ReadInt16LittleEndian(slot.Image.Span[(offset + 4 * i)..]),
                BinaryPrimitives.ReadInt16LittleEndian(slot.Image.Span[(offset + 4 * i + 2)..]));

        int spawned = 0;
        for (int i = 0; i < SparkCount && spawned < 3; i++)
        {
            var spark = Sparks[i];
            if (spark.Live) continue;
            spark.Live = true;
            spark.X = sources[i & 3].X << 7; spark.Z = sources[i & 3].Z << 7; spark.Angle = 0;
            spawned++;
            spark.Step = (byte)(world.NextRandom(32768) % 80 + 100);
            spark.Height = (byte)(world.NextRandom(32768) % 5 + 5);
            int direction = world.NextRandom(32768) % 4096;
            int reach = world.NextRandom(32768) % 16 + 24;
            spark.StepX = (short)((reach * Cosine(direction) / 4096 << 7) / spark.Step);
            reach = world.NextRandom(32768) % 16 + 24;
            spark.StepZ = (short)((reach * Sine(direction) / 4096 << 7) / spark.Step);
            spark.Level = 80;
            spark.Fade = 0xFF;
        }

        foreach (var spark in Sparks)
        {
            if (!spark.Live) continue;
            if (spark.Angle > 2048) { spark.Live = false; continue; }
            spark.X += spark.StepX; spark.Z += spark.StepZ;
            spark.Angle = (short)(spark.Angle + spark.Step);
            short y = (short)((-spark.Height * Sine(spark.Angle) >> 12) - 32);
            byte level = spark.Level;
            Draws.Add(new TaskFieldDot(new((short)(spark.X >> 7), y, (short)(spark.Z >> 7)), new ScreenColor((byte)(level - 32), (byte)(level - 32), level)));
            spark.Level = (byte)(spark.Level - spark.Fade);
        }

        foreach (var source in SparkRingSources)
        {
            if (source.Timer > 0) { source.Timer--; continue; }
            var free = Array.Find(source.Rings, ring => !ring.Live);
            if (free is null) continue;
            free.Live = true; free.Radius = 512; free.Level = 48;
            source.Timer = 10;
        }

        for (int g = 0; g < SparkSources; g++)
        {
            foreach (var ring in SparkRingSources[g].Rings)
            {
                if (!ring.Live) continue;
                if (ring.Radius > 4096) { ring.Live = false; continue; }
                ring.Radius += 128;
                ring.Level--;
                int r = (sbyte)(ring.Radius >> 8);
                var colour = new ScreenColor(ring.Level, ring.Level, ring.Level);
                for (int i = 0; i < 8; i++)
                {
                    var a = SparkCircle[i]; var b = SparkCircle[(i + 1) & 7];
                    Draws.Add(new TaskWorldLine(new(new((short)(sources[g].X + (a.X * r >> 12)), -32, (short)(sources[g].Z + (a.Z * r >> 12))), colour),
                        new(new((short)(sources[g].X + (b.X * r >> 12)), -32, (short)(sources[g].Z + (b.Z * r >> 12))), colour), ScreenBlend.Add));
                }
            }
        }
    }

    /// <summary>
    /// The six-entry model colour fade handler (0xedc35541faa08728, 11 table entries; the task actor.colour_fade_6
    /// starts, over the first six <see cref="ScriptColourFades"/>). For each fade in use, the target's three colour bytes
    /// become <c>((4096 - p) * from + p * to) / 4096</c> (toward zero) clamped to 0..255: actor 0 is the field colour
    /// (<see cref="FieldWorld.FieldRed"/>, G+0x818 block +0x29..+0x2B), any other id the looked-up actor's
    /// <see cref="FieldActor.ModelRed"/>, green and blue (motion player +0x1D..+0x1F). Then a fade at 4096 is freed,
    /// otherwise p grows by the step, clamped to 0..4096 as 16 bits. On the first frame with no fade left the task ends;
    /// unlike the 32-entry handler, this one neither sets a shade code nor clears var[0].
    /// </summary>
    [FieldTaskHandler("actor.model_colour_fade_6", 0xedc35541faa08728ul)]
    internal bool ModelColourFadeSixHandler(FieldWorld world, int record)
    {
        int active = 0;
        for (int i = 0; i < 6; i++)
        {
            var fade = ScriptColourFades[i];
            if (fade.Actor == -1) continue;
            int p = fade.Position, rest = 4096 - p;
            byte red = Channel(fade.From.Red, fade.To.Red), green = Channel(fade.From.Green, fade.To.Green), blue = Channel(fade.From.Blue, fade.To.Blue);
            if (fade.Actor == 0) { world.FieldRed = red; world.FieldGreen = green; world.FieldBlue = blue; }
            else
            {
                var body = world.Actor(fade.Actor);
                body.ModelRed = red; body.ModelGreen = green; body.ModelBlue = blue;
            }
            if (fade.Position == 4096) { fade.Actor = -1; continue; }
            fade.Position = (short)Math.Clamp((int)(short)(fade.Position + fade.Step), 0, 4096);
            active++;

            byte Channel(byte from, byte to) => (byte)Math.Clamp((rest * from + p * to) / 4096, 0, 255);
        }
        if (active > 0) return true;
        Tasks[record] = 0;
        return false;
    }

    /// <summary>
    /// The flash handler over <see cref="ValueList"/> (0xb7d809d869d34d05, 10 table entries; list_add starts it with an
    /// actor as each entry's value). For each entry in use, with f its count: the target is the field state for actor 0
    /// (colour <see cref="FieldWorld.FieldRed"/>.., halfwords <see cref="FieldWorld.FieldState2C"/> and
    /// <see cref="FieldWorld.FieldState2E"/>) or the looked-up actor's motion player (<see cref="FieldActor.ModelRed"/>..,
    /// <see cref="FieldActor.MotionWord20"/>, <see cref="FieldActor.MotionWord22"/>). While f ≤ 32 all three colour bytes
    /// become ((255 f + 4096 - 128 f) &lt;&lt; 7) &gt;&gt; 12 clamped to 0..255 (128 rising to 255); while f &lt; 8 the
    /// first halfword becomes (((4096 - 256 f) &lt;&lt; 12) + (5 f &lt;&lt; 18)) &gt;&gt; 12; while 8 ≤ f ≤ 24 it becomes
    /// ((4096 - (256 f - 2048)) · 5 &lt;&lt; 10) &gt;&gt; 12 and the second, with g = f - 8,
    /// (((4096 - 256 g) &lt;&lt; 12) + (3057 g &lt;&lt; 10)) &gt;&gt; 12. At f = 24 the entry is freed with the halfwords 0
    /// and 12288; otherwise f grows. On the first frame with no entry left the task ends and var[0] = 0.
    /// </summary>
    [FieldTaskHandler("actor.flash", 0xb7d809d869d34d05ul)]
    internal bool FlashHandler(FieldWorld world, int record)
    {
        int active = 0;
        for (int i = 0; i < ValueList.Length; i++)
        {
            var (actor, count) = ValueList[i];
            if (actor == -1) continue;
            FieldActor? body = actor == 0 ? null : world.Actor(actor);
            int f = count;
            if ((ushort)count < 33)
            {
                byte level = (byte)Math.Clamp((f * 255 + 4096 - (f << 7)) << 7 >> 12, 0, 255);
                if (body is null) { world.FieldRed = world.FieldGreen = world.FieldBlue = level; }
                else { body.ModelRed = body.ModelGreen = body.ModelBlue = level; }
            }
            short? first = null, second = null;
            if ((ushort)count < 8) first = (short)((((4096 - (f << 8)) << 12) + ((f * 5) << 18)) >> 12);
            if ((ushort)(count - 8) < 17)
            {
                int g = f - 8;
                first = (short)((4096 - ((f << 8) - 2048)) * 5 << 10 >> 12);
                second = (short)((((4096 - (g << 8)) << 12) + ((g * 3057) << 10)) >> 12);
            }
            if (count == 24) { first = 0; second = 12288; }
            if (first is { } a) { if (body is null) world.FieldState2C = a; else body.MotionWord20 = a; }
            if (second is { } b) { if (body is null) world.FieldState2E = b; else body.MotionWord22 = b; }
            if (count == 24) { ValueList[i].Value = -1; continue; }
            ValueList[i].Count = (short)(count + 1);
            active++;
        }
        if (active > 0) return true;
        Tasks[record] = 0;
        world.Variables[0] = 0;
        return false;
    }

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

    // ---- slots 76 and 70: a shell of points around an actor ----------------------------------------------------------

    /// <summary>One shell point (20 bytes; slot 76's 48 at 0x8014D9B8, slot 70's 192 at 0x80150288): state (+0), its life
    /// (+2, 0..4096), where it is (+4..+8, script units; it starts at the centre) and the point on a sphere around the
    /// centre it moves toward (+0x0C..+0x10).</summary>
    public sealed class ShellPoint
    {
        public short State, Life, X, Y, Z, SphereX, SphereY, SphereZ;
    }

    /// <summary>The most points a shell launcher fills (slot 70's 192).</summary>
    public const int ShellPointCapacity = 192;
    public readonly ShellPoint[] ShellPoints = CreateShellPoints();
    /// <summary>The actor (slot 76's word 0x8014D9B0, slot 70's 0x80150280) and the offset from it (the halfwords after it: 0x8014DD78.., 0x80151188..) the launcher stores.</summary>
    public int ShellActor;
    public short ShellOffsetX, ShellOffsetY, ShellOffsetZ;

    private static ShellPoint[] CreateShellPoints()
    {
        var points = new ShellPoint[ShellPointCapacity];
        for (int i = 0; i < points.Length; i++) points[i] = new ShellPoint();
        return points;
    }

    /// <summary>
    /// The shell launchers: slot 76's 0x6cbbed6cc3192d7d (10 sites: task 8, actors 34..37, offsets (0, -24 or -16, 0); 48
    /// points of radius 16) and slot 70's 0x1e6192957eb94224 (1 site: task 17, actor 1, (0, -32, 0); 192 points of radius
    /// 64). Each looks the actor up and stops the task if it runs; otherwise, when a record is free, starts it, stores the
    /// actor and offset, and fills its points: state 1, the centre = offset + the actor's position (whole script
    /// units, toward zero), life 0, and a sphere point from two draws a, b of the game's random generator modulo 4096 (not
    /// reproduced: <see cref="FieldWorld.NextRandom"/>): y - (R · sin a) / 4096 and, with r = (R · cos a) &gt;&gt; 12,
    /// x + (cos b · r) / 4096 and z - (sin b · r) / 4096, each as <c>((c &lt;&lt; 12) ± p) &gt;&gt; 12</c> (arithmetic
    /// shifts; R = 1 &lt;&lt; <paramref name="radiusShift"/>).
    /// </summary>
    public void ToggleShell(FieldWorld world, int task, int actor, int x, int y, int z, int count, int radiusShift)
    {
        var at = world.Actor(actor).Position;
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        ShellOffsetX = (short)x; ShellOffsetY = (short)y; ShellOffsetZ = (short)z; ShellActor = actor;
        for (int i = 0; i < count; i++)
        {
            var point = ShellPoints[i];
            point.State = 1; point.Life = 0;
            point.X = (short)(ShellOffsetX + at.X / 256); point.Y = (short)(ShellOffsetY + at.Y / 256); point.Z = (short)(ShellOffsetZ + at.Z / 256);
            int a = world.NextRandom(32768) % 4096;
            point.SphereY = (short)(((point.Y << 12) - (Sine(a) << radiusShift)) >> 12);
            int r = (Cosine(a) << radiusShift) >> 12;
            int b = world.NextRandom(32768) % 4096;
            point.SphereX = (short)(((point.X << 12) + Cosine(b) * r) >> 12);
            point.SphereZ = (short)(((point.Z << 12) - Sine(b) * r) >> 12);
        }
    }

    /// <summary>
    /// Slot 70's shell handler, task 17 (0x426724e426577f13), over <see cref="ShellPoints"/> (all 192): it looks the
    /// shell's actor up (and does nothing with it); each point in use is a puff (<see cref="TaskDustPuff"/>, sized
    /// 0x10000 / depth) in ((4096 - life) / 32, (4096 - life) / 64, (4096 - life) / 128), then its life grows by 192 and
    /// it moves a sixth of the way to its sphere point (each axis, rounded toward zero); with its life kept to
    /// 0..4096, at 4096 it is free. With none in use the task ends. Established from the handler's code (the user's
    /// allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot70.shell", 0x426724e426577f13ul)]
    internal bool ShellHandler(FieldWorld world, int record)
    {
        world.Actor(ShellActor);
        int used = 0;
        foreach (var point in ShellPoints)
        {
            if (point.State == 0) continue;
            int fade = 4096 - point.Life;
            Draws.Add(new TaskDustPuff(point.X, point.Y, point.Z, new ScreenColor((byte)(fade >> 5), (byte)(fade >> 6), (byte)(fade >> 7)), 0x10000));
            int life = point.Life + 192;
            point.X += (short)((point.SphereX - point.X) / 6);
            point.Y += (short)((point.SphereY - point.Y) / 6);
            point.Z += (short)((point.SphereZ - point.Z) / 6);
            point.Life = (short)Math.Clamp(life, 0, 4096);
            if (point.Life == 4096) point.State = 0;
            used++;
        }
        return used > 0;
    }

    // ---- slot 17's task 20: flakes around the camera --------------------------------------------------------------------

    /// <summary>One of slot 17's 64 flakes (16 bytes at 0x80159EE8): position in script units (+0, +2, +4), in use (+6), and halfwords +8, +0x0A and +0x0C.</summary>
    public sealed class Flake
    {
        public short X, Y, Z, Active, Word8, WordA, WordC;
    }

    public const int FlakeCount = 64, FlakesStarted = 16;
    public readonly Flake[] Flakes = CreateFlakes();
    /// <summary>Slot 17's tables of sine and cosine of k × 512 for k = 0..8 (words 0x8015A2F8 and 0x8015A328), which the flake launcher fills.</summary>
    public readonly int[] FlakeSine = new int[9], FlakeCosine = new int[9];

    private static Flake[] CreateFlakes()
    {
        var flakes = new Flake[FlakeCount];
        for (int i = 0; i < flakes.Length; i++) flakes[i] = new Flake();
        return flakes;
    }

    /// <summary>
    /// Slot 17's launcher 0xabce37d021f3316e (21 sites, task 20): stops the task if it runs; otherwise, when a record is
    /// free, starts it, clears every flake's position and use, fills the sine and cosine tables and starts 16 flakes
    /// around a centre: the camera's focus target in map units (rounded toward zero) when <see cref="FieldWorld.FieldMode"/>
    /// has bit 2, otherwise the camera's <see cref="FieldCamera.Point14"/> (low halfwords). Each takes, from draws r of
    /// the game's random generator in this order (not reproduced: <see cref="FieldWorld.NextRandom"/>): x = cx - 256 +
    /// r % 512, z = cz - 256 + r % 512, y = cy - 64 - r % 128, +0x0A = r % 2 + 2, +8 = r % 4 + 2 and +0x0C = 0.
    /// </summary>
    public void ToggleFlakes(FieldWorld world, int task)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        foreach (var flake in Flakes) { flake.X = 0; flake.Y = 0; flake.Z = 0; flake.Active = 0; }
        for (int k = 0; k < 9; k++) { FlakeSine[k] = Sine(k * 512); FlakeCosine[k] = Cosine(k * 512); }
        var camera = world.Camera;
        bool focus = (world.FieldMode & 2) != 0;
        int cx = focus ? camera.FocusTarget.X / 256 : (ushort)camera.Point14.X;
        int cy = focus ? camera.FocusTarget.Y / 256 : (ushort)camera.Point14.Y;
        int cz = focus ? camera.FocusTarget.Z / 256 : (ushort)camera.Point14.Z;
        for (int i = 0; i < FlakesStarted; i++)
        {
            var flake = Flakes[i];
            flake.Active = 1;
            flake.X = (short)(cx - 256 + world.NextRandom(32768) % 512);
            flake.Z = (short)(cz - 256 + world.NextRandom(32768) % 512);
            flake.Y = (short)(cy - 64 - world.NextRandom(32768) % 128);
            flake.WordA = (short)(world.NextRandom(32768) % 2 + 2);
            flake.Word8 = (short)(world.NextRandom(32768) % 4 + 2);
            flake.WordC = 0;
        }
    }

    // ---- slots 92, 94, 98, 109, 113, 115 and 116: effect records set by script choice -------------------------------------
    //
    // These routines fill the five 80-byte effect records (<see cref="EffectRecordState"/>, <see cref="EffectMeshes"/>)
    // through each slot's copy of the record loader, <see cref="LoadEffectMesh"/>: flags, quad count, the vertex, index
    // and attribute tables, the position and the colour, with the draw mode 0.

    /// <summary>
    /// Slot 115's routine 0x7fe2c234426e3665 (4 sites, choices 0..3): record 0 becomes state 1 with colour 128, 128, 128
    /// and, by choice, (count, second and third addresses, words): 0 (3, 0x8014AD20, 0x8014ABC4, 0, 0, 0); 1 (4,
    /// 0x8014AD48, 0x8014ABE7, 0xA000, 0x7000, 0); 2 (4, 0x8014AD68, 0x8014AC03, 0, 0xE000, 0); 3 (2, 0x8014AD38,
    /// 0x8014ABD9, 0, 0, 0); the first address is 0x8014AC20 in every case. Any other choice does nothing.
    /// </summary>
    public void SetSlot115Record(int choice)
    {
        switch (choice)
        {
            case 0: LoadEffectMesh(0, 1, 3, 0x8014AC20, 0x8014AD20, 0x8014ABC4, 0, 0, 0, 128, 128, 128); break;
            case 1: LoadEffectMesh(0, 1, 4, 0x8014AC20, 0x8014AD48, 0x8014ABE7, 0xA000, 0x7000, 0, 128, 128, 128); break;
            case 2: LoadEffectMesh(0, 1, 4, 0x8014AC20, 0x8014AD68, 0x8014AC03, 0, 0xE000, 0, 128, 128, 128); break;
            case 3: LoadEffectMesh(0, 1, 2, 0x8014AC20, 0x8014AD38, 0x8014ABD9, 0, 0, 0, 128, 128, 128); break;
        }
    }

    /// <summary>
    /// Slot 116's routine 0xce9ace43a8fcab88 (4 sites, choices 0..3), the same with its own data (first address
    /// 0x8014A29C, words 0, colour 128): 0 sets record 0 (4, 0x8014A3FC, 0x8014A21C); 1 sets record 1 (3, 0x8014A41C,
    /// 0x8014A238) and then record 0 (4, 0x8014A434, 0x8014A24D); 2 sets record 0 (5, 0x8014A454, 0x8014A269); 3 sets
    /// record 0 (2, 0x8014A47C, 0x8014A28C). Any other choice does nothing.
    /// </summary>
    public void SetSlot116Record(int choice)
    {
        switch (choice)
        {
            case 0: LoadEffectMesh(0, 1, 4, 0x8014A29C, 0x8014A3FC, 0x8014A21C, 0, 0, 0, 128, 128, 128); break;
            case 1:
                LoadEffectMesh(1, 1, 3, 0x8014A29C, 0x8014A41C, 0x8014A238, 0, 0, 0, 128, 128, 128);
                LoadEffectMesh(0, 1, 4, 0x8014A29C, 0x8014A434, 0x8014A24D, 0, 0, 0, 128, 128, 128);
                break;
            case 2: LoadEffectMesh(0, 1, 5, 0x8014A29C, 0x8014A454, 0x8014A269, 0, 0, 0, 128, 128, 128); break;
            case 3: LoadEffectMesh(0, 1, 2, 0x8014A29C, 0x8014A47C, 0x8014A28C, 0, 0, 0, 128, 128, 128); break;
        }
    }

    /// <summary>
    /// Slot 109's routine 0x84f9452d57a4720a (2 sites, choices 0 and 1): record 0 becomes (state 1, count 4, 0x80149AE4,
    /// 0x80149B2C, 0x80149AC8, words 0, w, 0, colour 128) with w = -0x7000 for choice 0 and -0x17000 for choice 1. Any
    /// other choice does nothing.
    /// </summary>
    public void SetSlot109Record(int choice)
    {
        if (choice is not (0 or 1)) return;
        LoadEffectMesh(0, 1, 4, 0x80149AE4, 0x80149B2C, 0x80149AC8, 0, choice == 0 ? -0x7000 : -0x17000, 0, 128, 128, 128);
    }

    /// <summary>
    /// The leader's x and z in whole script units (toward zero) that slot 59's task 22 (0x2fd1f8d191d21e56) samples
    /// every frame into words 0x80154320 and 0x80154324; slot 59's square test reads them.
    /// </summary>
    public int LeaderSampleX, LeaderSampleZ;

    /// <summary>
    /// Slot 98's routine 0x013ce75c5785ff33 (1 site, no arguments): record 0 becomes (state 1, count 2, 0x801494A0,
    /// 0x801494D0, 0x801494E0, words 0) with colour (96, 96, 128).
    /// </summary>
    public void SetSlot98Record() => LoadEffectMesh(0, 1, 2, 0x801494A0, 0x801494D0, 0x801494E0, 0, 0, 0, 96, 96, 128);

    /// <summary>Slot 94's 17 points (8 bytes each at 0x8014B4F0: x, y, z) and the first bytes of its 30 entries of 22 bytes (0x8014B610).</summary>
    public readonly short[,] Slot94Circle = new short[17, 3];
    public readonly byte[] Slot94Items = new byte[30];

    /// <summary>
    /// Slot 94's routine 0x96b4653afe213259 (1 site, no arguments): record 0 becomes (1, 2, 0x8014AEA0, 0x8014AF00,
    /// 0x8014AE84, -15360, 2048, 0) and record 1 (1, 2, 0x8014AED0, 0x8014AF00, 0x8014AE92, -47104, -32768, 0), both with
    /// colour 128; var[17] = -20 and var[18] = 24; point i (0..15) is (cos(i · 256), -sin(i · 256), 0) and point 16
    /// (cos 4096, 0, 0); the 30 entries' first bytes become 0.
    /// </summary>
    public void SetSlot94Effect(FieldWorld world)
    {
        LoadEffectMesh(0, 1, 2, 0x8014AEA0, 0x8014AF00, 0x8014AE84, -15360, 2048, 0, 128, 128, 128);
        LoadEffectMesh(1, 1, 2, 0x8014AED0, 0x8014AF00, 0x8014AE92, -47104, -32768, 0, 128, 128, 128);
        world.Variables[17] = -20;
        world.Variables[18] = 24;
        for (int i = 0; i < 16; i++)
        {
            Slot94Circle[i, 0] = (short)Cosine(i << 8); Slot94Circle[i, 1] = (short)-Sine(i << 8); Slot94Circle[i, 2] = 0;
        }
        Slot94Circle[16, 0] = (short)Cosine(16 << 8); Slot94Circle[16, 1] = 0; Slot94Circle[16, 2] = 0;
        Array.Clear(Slot94Items);
    }

    /// <summary>
    /// Slot 113's routine 0x790b7017d15334b3 (2 sites, choices 0 and 1): record 0 becomes (1, 4, 0x8014E534, 0x8014E59C,
    /// 0x8014E508) and record 1 (1, 1, 0x8014E534, 0x8014E5BC, 0x8014E524), colour 128, words 0 except the second, which
    /// is -29184 for choice 1. Any other choice does nothing.
    /// </summary>
    public void SetSlot113Records(int choice)
    {
        if (choice is not (0 or 1)) return;
        int word = choice == 0 ? 0 : -29184;
        LoadEffectMesh(0, 1, 4, 0x8014E534, 0x8014E59C, 0x8014E508, 0, word, 0, 128, 128, 128);
        LoadEffectMesh(1, 1, 1, 0x8014E534, 0x8014E5BC, 0x8014E524, 0, word, 0, 128, 128, 128);
    }

    /// <summary>
    /// Slot 92's routine 0x771cb24fee106358 (1 site, choice 0): for choice 0, records 0 and 1 become (state 5, count 6,
    /// 0x8014BFD0, 0x8014C030, 0x8014BF98, words 0, 28672, 0), record 0 grey 64 and record 1 grey 128; their wave
    /// halfwords +0x30.. become (3, 7, 15, 512, 256) and (3, 7, 15, 512, 0); and record 0's draw mode (+0x4A) becomes 128. Any other
    /// choice does nothing.
    /// </summary>
    public void SetSlot92Records(int choice)
    {
        if (choice != 0) return;
        LoadEffectMesh(0, 5, 6, 0x8014BFD0, 0x8014C030, 0x8014BF98, 0, 28672, 0, 64, 64, 64);
        LoadEffectMesh(1, 5, 6, 0x8014BFD0, 0x8014C030, 0x8014BF98, 0, 28672, 0, 128, 128, 128);
        foreach (var mesh in (ReadOnlySpan<EffectMesh>)[EffectMeshes[0], EffectMeshes[1]])
        {
            mesh.WaveColumns = 3; mesh.WaveRows = 7; mesh.WaveAmplitude = 15; mesh.WaveStep = 512;
        }
        EffectMeshes[0].WavePhase = 256; EffectMeshes[1].WavePhase = 0;
        EffectMeshes[0].Mode = 128;
    }

    // ---- slot 97: the ceremony's effect records ---------------------------------------------------------------------------

    /// <summary>
    /// Slot 97's fx_setup(mode) (0x8014ADF4, fingerprint 0xd3da71e51e782650, 5 sites): the five 80-byte effect records
    /// at 0x80151F00, filled through the record loader (0x801487C8: the flag byte, the quad count, the vertex table at
    /// +0x04, the index table at +0x08, the attributes at +0x0C, the position and the colour) by the mode:
    /// <list type="bullet">
    /// <item>0: record 0 (flags 5, 16 quads, the vertices 0x801514F8, the indices 0x801516E8, the attributes 0x801513EC,
    /// at (0, 28672, 0), grey 64) with the wave (3, 9, 15, 512, 256) and the draw mode 128; record 1 (flags 0, 16
    /// quads, the same tables, the same place, white) with the wave (3, 9, 15, 512, 0); record 2 (flags 0, 1 quad, the
    /// vertices 0x801515D0, the indices 0x80151768, the attributes 0x8015145C, at (-16384, -20480, 25600), white);</item>
    /// <item>1: record 0 (flags 0, 2 quads, the vertices 0x801515F0, the indices 0x801516E8, the attributes 0x80151471)
    /// and record 1 (flags 0, 2 quads, the vertices 0x801515F0, the indices 0x801516E8, the attributes 0x80151463),
    /// both white and at the origin;</item>
    /// <item>2: the same three records, with the attributes 0x8015147F, 0x8015148D and 0x8015149B;</item>
    /// <item>3: record 0 (flags 0, 1 quad, the vertices 0x801516C8, the indices 0x80151768, the attributes 0x801514EF,
    /// at (0, 4096, -51200)); record 1 (flags 0, 6 quads, the vertices 0x801515A0, the indices 0x801516E8, the attributes
    /// 0x801514B1, at (0, -25600, 0), black); record 2 (flags 0, 2 quads, the vertices 0x801515A0, the indices 0x801516E8,
    /// the attributes 0x8015149B) and record 3 (flags 0, 2 quads, the vertices 0x801515A0, the indices 0x801516E8, the
    /// attributes 0x801514B1);</item>
    /// <item>4: record 0 (flags 0, 4 quads, the vertices 0x80151680, the indices 0x801516E8, the attributes 0x801514D3).</item>
    /// </list>
    /// Any other mode does nothing, as in the retail. The addresses are that slot's own.
    /// </summary>
    public void SetSlot97Effects(int mode)
    {
        switch (mode)
        {
            case 0:
                LoadEffectMesh(0, 5, 16, 0x801514F8, 0x801516E8, 0x801513EC, 0, 0x7000, 0, 64, 64, 64);
                LoadEffectMesh(1, 0, 16, 0x801514F8, 0x801516E8, 0x801513EC, 0, 0x7000, 0, 128, 128, 128);
                LoadEffectMesh(2, 0, 1, 0x801515D0, 0x80151768, 0x8015145C, -16384, -20480, 25600, 128, 128, 128);
                EffectMeshes[0].WaveColumns = 3; EffectMeshes[0].WaveRows = 9; EffectMeshes[0].WaveAmplitude = 15; EffectMeshes[0].WaveStep = 512; EffectMeshes[0].WavePhase = 256;
                EffectMeshes[1].WaveColumns = 3; EffectMeshes[1].WaveRows = 9; EffectMeshes[1].WaveAmplitude = 15; EffectMeshes[1].WaveStep = 512; EffectMeshes[1].WavePhase = 0;
                EffectMeshes[0].Mode = 128;
                break;
            case 1:
                LoadEffectMesh(0, 0, 2, 0x801515F0, 0x801516E8, 0x80151471, 0, 0, 0, 128, 128, 128);
                LoadEffectMesh(1, 0, 2, 0x801515F0, 0x801516E8, 0x80151463, 0, 0, 0, 128, 128, 128);
                break;
            case 2:
                LoadEffectMesh(0, 0, 2, 0x801515F0, 0x801516E8, 0x8015147F, 0, 0, 0, 128, 128, 128);
                LoadEffectMesh(1, 0, 2, 0x801515F0, 0x801516E8, 0x8015148D, 0, 0, 0, 128, 128, 128);
                LoadEffectMesh(2, 0, 2, 0x801515F0, 0x801516E8, 0x8015149B, 0, 0, 0, 128, 128, 128);
                break;
            case 3:
                LoadEffectMesh(0, 0, 1, 0x801516C8, 0x80151768, 0x801514EF, 0, 4096, -51200, 128, 128, 128);
                LoadEffectMesh(1, 0, 6, 0x801515A0, 0x801516E8, 0x801514B1, 0, -25600, 0, 0, 0, 0);
                LoadEffectMesh(2, 0, 2, 0x801515A0, 0x801516E8, 0x8015149B, 0, 0, 0, 128, 128, 128);
                LoadEffectMesh(3, 0, 2, 0x801515A0, 0x801516E8, 0x801514B1, 0, 0, 0, 128, 128, 128);
                break;
            case 4:
                LoadEffectMesh(0, 0, 4, 0x80151680, 0x801516E8, 0x801514D3, 0, 0, 0, 128, 128, 128);
                break;
        }
    }

    // ---- falling particles (slots 2, 24 and 85) -------------------------------------------------------------------------
    /// <summary>
    /// The 256 particles the falling-particle handlers (slot 2 task 1, slot 24 task 2, slot 85 task 2) animate, four
    /// halfwords each (slot 2: 0x801548A0, slot 24: 0x801543D8): x (+0), y (+2), z (+4) and a state (+6, 0 free). The handlers spawn a particle
    /// in a free entry near the camera's focus, let it fall 20 per frame and change its state to 2 once y passes
    /// <see cref="ParticleGround"/>; that reading is the handler's, recorded here for the handler's binding.
    /// </summary>
    public readonly short[,] Particles = new short[ParticleCount, 4];
    public const int ParticleCount = 256;

    /// <summary>The particle launcher's second argument (slot 2: 0x8015489C): the height at which a falling particle changes state.</summary>
    public int ParticleGround;

    /// <summary>The particle launcher's third argument (slot 2: 0x80154898): the handlers test it for zero after a particle lands.</summary>
    public int ParticleLanding;

    /// <summary>
    /// The falling-particle launcher (0x20feaa3cf58da5d7; 24 sites in slots 2, 24 and 85): stores
    /// <paramref name="ground"/> in <see cref="ParticleGround"/> and <paramref name="landing"/> in
    /// <see cref="ParticleLanding"/> whatever happens. A negative <paramref name="task"/> stops the record running
    /// -task. Otherwise, unless the task already runs, it starts in the first free record (none: nothing) and every
    /// particle's four halfwords clear.
    /// </summary>
    public void StartParticles(int task, int ground, int landing)
    {
        ParticleGround = ground;
        ParticleLanding = landing;
        if (task < 0) { StopTask(-task); return; }
        if (FindTask(task) >= 0 || StartTask(task) < 0) return;
        Array.Clear(Particles);
    }

    // ---- an actor-anchored effect (slots 17 and 61) ----------------------------------------------------------------------

    /// <summary>
    /// The anchored effect's globals (slot 17: 0x80159BAC, 0x80159BB0 and halfwords from 0x80159BB8): a counter the
    /// launcher clears, the actor the handler looks up, and an offset (script units) the handler adds to the actor's
    /// position in whole units before it projects the point. The handlers (slot 17 task 8, slot 61 task 20) are bound
    /// elsewhere.
    /// </summary>
    public int AnchorCounter, AnchorActor;
    public short AnchorX, AnchorY, AnchorZ;

    /// <summary>
    /// The anchored effect launcher (0x5fe8750e9ad0f7b4; 8 sites in slots 17 and 61): stops the task when it runs.
    /// Otherwise, when a record is free, it starts the task and sets <see cref="AnchorCounter"/> = 0, the actor and the
    /// offset; with no free record nothing changes.
    /// </summary>
    public void ToggleAnchor(int task, int actor, int x, int y, int z)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = 0; return; }
        if (StartTask(task) < 0) return;
        AnchorCounter = 0; AnchorActor = actor;
        AnchorX = (short)x; AnchorY = (short)y; AnchorZ = (short)z;
    }

    // ---- spoke effect (0x80c74f651f3f6560) --------------------------------------------------------------------------

    /// <summary>
    /// One of the six spokes of the spoke effect: three parallel 8-byte entries of the block (+0x08, +0x38, +0x68). The
    /// launcher clears <see cref="A"/>[0..1], sets the phase <see cref="A"/>[2] to 0 or 32 (a random bit times 32) and the
    /// angle <see cref="A"/>[3] to 682 × spoke (a sixth of a turn each), sets <see cref="B"/> to (6 × spoke, 32, 0, 0) and
    /// clears <see cref="C"/>.
    /// </summary>
    public sealed class Spoke
    {
        public readonly short[] A = new short[4], B = new short[4], C = new short[3];
    }

    /// <summary>
    /// The spoke effect's block (overlay globals): the count the script passes (+0x00), three halfwords cleared on
    /// start (+0x02..+0x06), the six <see cref="Spoke"/>s, thirty 4-halfword entries cleared on start (+0x98..+0x187)
    /// and the script data address it draws with (+0x188).
    /// </summary>
    public sealed class SpokeEffect
    {
        public short Count, Word2, Word4, Word6;
        public readonly Spoke[] Spokes = [new(), new(), new(), new(), new(), new()];
        public readonly short[,] Trail = new short[30, 4];
        public int Data;
    }

    public readonly SpokeEffect Spokes = new();

    /// <summary>
    /// spoke_effect(task, count, data) (9 sites in slots 37, 60, 78..81 and 83..85; for example (13, 55, data)): starts
    /// the task in the first free record without looking for a running one, then, whether or not a record was free,
    /// fills <see cref="Spokes"/> as <see cref="Spoke"/> says, with the count and data, and clears the record's halfwords
    /// +0x04..+0x0E (the routine writes them through a null record when none is free, which is not modelled). The random
    /// bit is <see cref="FieldWorld.NextRandom"/>(2) (the retail generator's (r × 32) mod 64), drawn spoke by spoke.
    /// </summary>
    public void StartSpokes(FieldWorld world, int task, int count, int data)
    {
        int record = StartTask(task);
        var effect = Spokes;
        effect.Count = (short)count;
        for (int i = 0; i < effect.Spokes.Length; i++)
        {
            var spoke = effect.Spokes[i];
            spoke.A[0] = 0; spoke.A[1] = 0;
            spoke.A[2] = (short)(world.NextRandom(2) * 32);
            spoke.A[3] = (short)(682 * i);
            spoke.B[0] = (short)(6 * i); spoke.B[1] = 32; spoke.B[2] = 0; spoke.B[3] = 0;
            Array.Clear(spoke.C);
            effect.Data = data;
        }
        Array.Clear(effect.Trail);
        if (record >= 0) for (int word = 2; word < 8; word++) RecordWords[record, word] = 0;
        effect.Word2 = 0; effect.Word4 = 0; effect.Word6 = 0;
    }

    // ---- sparkle effect (0xd095bd6e8ff01af3) ------------------------------------------------------------------------

    /// <summary>One of the sixteen 8-byte rays (+0x0C): its progress (0..4096), its angle 0..4095, whether it turns
    /// up the angle (else down) and its turn per frame (32..35).</summary>
    public sealed class Sparkle
    {
        public short Progress, Angle, TurnsUp, Turn;
    }

    /// <summary>
    /// The sparkle effect's block (overlay globals): the actor the script names (+0x00), the ring's level (+0x02,
    /// 0..4096), a clock (+0x04, which grows by 192 and is not read), the colour (+0x08..+0x0A, one byte each), the
    /// sixteen <see cref="Sparkle"/> rays and the ring's 32 wobble angles (words +0x90.., 0..4095 on start).
    /// </summary>
    public sealed class SparkleEffect
    {
        public short Actor, RingLevel, Clock;
        public byte Red, Green, Blue;
        public readonly Sparkle[] Sparkles = new Sparkle[16];
        public readonly int[] Angles = new int[32];

        public SparkleEffect() { for (int i = 0; i < Sparkles.Length; i++) Sparkles[i] = new Sparkle(); }
    }

    public readonly SparkleEffect Sparkles = new();

    /// <summary>
    /// sparkle_effect(task, actor, r, g, b) (slots 7, 55 and 70, 10 sites; for example (3, 9, 255, 0, 0) and (16, 1, 128,
    /// 128, 128)): stops the task when it runs. Otherwise, when a record is free, starts it, stores the actor and colour,
    /// clears the ring's level and the clock, and gives each ray progress 0, an angle (r mod 4096), a direction (r mod 2)
    /// and a turn (32 + r mod 4) in that order, then the 32 angles (r mod 4096), from <see cref="FieldWorld.NextRandom"/> (the retail generator's sequence is
    /// not reproduced).
    /// </summary>
    public void StartSparkles(FieldWorld world, int task, int actor, int red, int green, int blue)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        var effect = Sparkles;
        effect.Actor = (short)actor; effect.RingLevel = 0; effect.Clock = 0;
        effect.Red = (byte)red; effect.Green = (byte)green; effect.Blue = (byte)blue;
        foreach (var sparkle in effect.Sparkles)
        {
            sparkle.Progress = 0;
            sparkle.Angle = (short)world.NextRandom(4096);
            sparkle.TurnsUp = (short)world.NextRandom(2);
            sparkle.Turn = (short)(world.NextRandom(4) + 32);
        }
        for (int i = 0; i < effect.Angles.Length; i++) effect.Angles[i] = world.NextRandom(4096);
    }

    /// <summary>
    /// Slot 70's task 16 (0x506e8f381a564851), the sparkle effect's starburst round its actor's projected point, in screen
    /// pixels and blended by addition (<see cref="TaskAnchoredQuads"/>). Each ray's progress grows by 128 (kept to
    /// 0..4096), with length L = progress / 16 and l = 3L / 4; it turns by its turn; it is a triangle from the centre
    /// (white) to the points at l and angles ±32 (the colour), and a quad from those to the points at L (black). Then the
    /// ring's level grows by 64 (kept to 0..4096), the clock by 192 and each wobble angle by 256; segment s of the ring
    /// joins angles 128 s and 128 (s + 1), its outer radius R = (level × 3 / 128 × 4096 + 8 sin(wobble)) / 4096 and inner
    /// R / 2 at each end: a quad from the centre (white) to the inner points (the colour), and one from the inner points
    /// to the outer (black). The task runs on. Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("effect.sparkles", 0x506e8f381a564851ul)]
    internal bool SparklesHandler(FieldWorld world, int record)
    {
        var effect = Sparkles;
        var at = world.Actor(EventActor.WithId(effect.Actor)).Position;
        var white = new ScreenColor(255, 255, 255);
        var colour = new ScreenColor(effect.Red, effect.Green, effect.Blue);
        var black = new ScreenColor(0, 0, 0);
        static ScreenVertex Point(int angle, int radius, ScreenColor colour) =>
            new((short)(Cosine(angle) * radius >> 12), (short)(-(Sine(angle) * radius) >> 12), colour);
        var quads = new List<ScreenColourQuad>(64);
        var centre = new ScreenVertex(0, 0, white);
        foreach (var ray in effect.Sparkles)
        {
            ray.Progress = (short)Math.Clamp(ray.Progress + 128, 0, 4096);
            int length = ray.Progress >> 4, inner = length * 192 / 256;
            ray.Angle = (short)(ray.TurnsUp != 0 ? ray.Angle + ray.Turn : ray.Angle - ray.Turn);
            var a = Point(ray.Angle - 32, inner, colour);
            var b = Point(ray.Angle + 32, inner, colour);
            quads.Add(new ScreenColourQuad(centre, a, b, b, ScreenBlend.Add));
            quads.Add(new ScreenColourQuad(a, b, Point(ray.Angle - 32, length, black), Point(ray.Angle + 32, length, black), ScreenBlend.Add));
        }
        effect.RingLevel = (short)Math.Clamp(effect.RingLevel + 64, 0, 4096);
        effect.Clock += 192;
        for (int i = 0; i < effect.Angles.Length; i++) effect.Angles[i] += 256;
        int level = effect.RingLevel * 3 >> 7 << 12;
        for (int segment = 0; segment < 32; segment++)
        {
            int outer = level + Sine(effect.Angles[segment]) * 8 >> 12;
            int nextOuter = level + Sine(effect.Angles[(segment + 1) % 32]) * 8 >> 12;
            int from = segment * 128, to = (segment + 1) * 128;
            var a = Point(from, outer / 2, colour);
            var b = Point(to, nextOuter / 2, colour);
            quads.Add(new ScreenColourQuad(centre, a, centre, b, ScreenBlend.Add));
            quads.Add(new ScreenColourQuad(a, Point(from, outer, black), b, Point(to, nextOuter, black), ScreenBlend.Add));
        }
        Draws.Add(new TaskAnchoredQuads(at.X / 256, at.Y / 256, at.Z / 256, [.. quads]));
        return true;
    }

    // ---- slots 10 and 14: a random colour grid (C 0xf73f1413d176b797) ------------------------------------------------

    /// <summary>
    /// One 12-byte cell of the colour grid: byte +0 (16), a speed byte +1 (16..31), an angle +2 (0..4095), and two
    /// colours (+4..+6 and +8..+10), each channel a multiple of 4 below 128 with one random channel zeroed.
    /// </summary>
    public sealed class ColourCell
    {
        public byte Kind, Speed;
        public short Angle;
        public byte RedA, GreenA, BlueA, RedB, GreenB, BlueB;
    }

    /// <summary>
    /// The colour grid: <c>ColourGrid[c, r]</c> is the cell at +60c + 12r of the globals, five columns of five rows; column
    /// 4 is a copy of column 0, so the grid wraps.
    /// </summary>
    public readonly ColourCell[,] ColourGrid = NewColourGrid();

    private static ColourCell[,] NewColourGrid()
    {
        var grid = new ColourCell[5, 5];
        for (int c = 0; c < 5; c++) for (int r = 0; r < 5; r++) grid[c, r] = new ColourCell();
        return grid;
    }

    /// <summary>
    /// colour_grid_toggle(task), 46 sites in slots 10 and 14: a running task stops. Otherwise the first free record
    /// starts it (none free: nothing), and for each row 0..4 and column 0..3 the cell gets, in this order of rand()
    /// calls: angle rand % 4096, speed rand % 16 + 16, then +8, +10, +4, +6 each (rand % 128) rounded down to a multiple
    /// of 4 (+9 and +5 zero); then rand % 3 zeroes one of +8/+9/+10 and another rand % 3 one of +4/+5/+6. Row 4's
    /// colours are all zero. Each row's column 0 is then copied to its column 4. rand() is
    /// <see cref="FieldWorld.NextRandom"/> over 0..32767, not the retail sequence.
    /// </summary>
    public void ToggleColourGrid(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        int Rand() => world.NextRandom(0x8000);
        byte Channel() => (byte)(Rand() % 128 & 0xFC);
        for (int r = 0; r < 5; r++)
        {
            for (int c = 0; c < 4; c++)
            {
                var cell = ColourGrid[c, r];
                cell.Kind = 16;
                cell.Angle = (short)(Rand() % 4096);
                cell.Speed = (byte)(Rand() % 16 + 16);
                cell.RedB = Channel(); cell.GreenB = 0; cell.BlueB = Channel();
                cell.RedA = Channel(); cell.GreenA = 0; cell.BlueA = Channel();
                switch (Rand() % 3) { case 0: cell.RedB = 0; break; case 1: cell.GreenB = 0; break; default: cell.BlueB = 0; break; }
                switch (Rand() % 3) { case 0: cell.RedA = 0; break; case 1: cell.GreenA = 0; break; default: cell.BlueA = 0; break; }
                if (r == 4) { cell.RedA = cell.GreenA = cell.BlueA = 0; cell.RedB = cell.GreenB = cell.BlueB = 0; }
            }
            var first = ColourGrid[0, r]; var copy = ColourGrid[4, r];
            copy.Kind = first.Kind; copy.Speed = first.Speed; copy.Angle = first.Angle;
            copy.RedA = first.RedA; copy.GreenA = first.GreenA; copy.BlueA = first.BlueA;
            copy.RedB = first.RedB; copy.GreenB = first.GreenB; copy.BlueB = first.BlueB;
        }
    }

    // ---- slot 3 and seven more: colour fades (C 0xca3a03352cb49d49) ---------------------------------------------------

    /// <summary>
    /// One of the five 22-byte fade entries: per channel the step (+0..+4) and the current value × 128 (+6..+10), the
    /// target bytes (+12..+14), the frames (+16), a counter (+18) and the actor (+20; -2 is free, -1 the field colour).
    /// </summary>
    public sealed class ScaledColourFade
    {
        public short StepRed, StepGreen, StepBlue, Red, Green, Blue;
        public byte TargetRed, TargetGreen, TargetBlue;
        public short Frames, Counter, Actor;
    }

    /// <summary>Whether the fade task was started (a global halfword) and the five entries.</summary>
    public short ScaledFadeStarted;
    public readonly ScaledColourFade[] ScaledColourFades = [new(), new(), new(), new(), new()];

    /// <summary>
    /// colour_fade(task, actor, red, green, blue, frames), 21 sites in 8 slots. The first call starts the task in the
    /// first free record and marks the five entries free (no free record: neither, and the next call tries again). The
    /// first free entry then fades from the actor's model colour (motion player +0x1D..+0x1F), or for actor -1 from
    /// the field colour (G+0x818 block +0x29..+0x2B), toward the target in <paramref name="frames"/> frames: each
    /// channel keeps its value × 128 and a step ((target × 128) - value × 128) / frames, truncated. No free entry, or
    /// frames 0, uses a stale pointer or divides by zero in retail and is rejected.
    /// </summary>
    public void StartScaledColourFade(FieldWorld world, int task, int actor, int red, int green, int blue, int frames)
    {
        if (ScaledFadeStarted == 0 && StartTask(task) >= 0)
        {
            foreach (var fade in ScaledColourFades) fade.Actor = -2;
            ScaledFadeStarted = 1;
        }
        var entry = Array.Find(ScaledColourFades, fade => fade.Actor == -2)
            ?? throw new InvalidOperationException("colour_fade with no free fade entry writes through a stale pointer");
        if (frames == 0) throw new InvalidOperationException("colour_fade over 0 frames divides by zero");
        byte r = world.FieldRed, g = world.FieldGreen, b = world.FieldBlue;
        if (actor != -1)
        {
            var body = world.Actor(EventActor.WithId(actor));
            (r, g, b) = (body.ModelRed, body.ModelGreen, body.ModelBlue);
        }
        entry.TargetRed = (byte)red; entry.TargetGreen = (byte)green; entry.TargetBlue = (byte)blue;
        entry.Red = (short)(r << 7); entry.Green = (short)(g << 7); entry.Blue = (short)(b << 7);
        entry.StepRed = (short)(((red << 7) - entry.Red) / frames);
        entry.StepGreen = (short)(((green << 7) - entry.Green) / frames);
        entry.StepBlue = (short)(((blue << 7) - entry.Blue) / frames);
        entry.Frames = (short)frames; entry.Counter = 0; entry.Actor = (short)actor;
    }

    // ---- slot 65: room-model effect (C0073) ----------------------------------------------------------------------------

    /// <summary>One of the 352 grains of slot 65's room-model effect (6 bytes at 0x80156CF8): two values and a third halfword.</summary>
    public sealed class ModelGrain
    {
        public short A, B, C;
    }

    /// <summary>
    /// The parameters of slot 65's room-model effect, which its handler (fingerprint 0x76d0554ff7187070) draws: the
    /// actor (0x80157538), the room model (resource 217 entry, 0x80157548), the origin (0x8015754C..0x80157554: the
    /// actor's position plus its box offset, field units), the model's vertical extent (0x80157568: its highest y less
    /// 32, its lowest y, and the difference, from the model's vertices), a point read from the script
    /// (0x80156CC8..0x80156CCC), 352 grains, a halfword the handler sets to 1 on its first frame (0x801568BC, when it
    /// copies the actor's rotation) and a word cleared at start (0x80156AB0).
    /// </summary>
    public sealed class ModelEffect
    {
        public short Actor, Started;
        public int Model, OriginX, OriginY, OriginZ, Word6AB0;
        public short Top, Bottom, Height, PointX, PointY, PointZ;
        public readonly ModelGrain[] Grains = MakeGrains();

        private static ModelGrain[] MakeGrains()
        {
            var grains = new ModelGrain[ModelGrainCount];
            for (int i = 0; i < grains.Length; i++) grains[i] = new ModelGrain();
            return grains;
        }
    }

    public const int ModelGrainCount = 352;
    public readonly ModelEffect Slot65Model = new();

    /// <summary>
    /// C0073(task, actor, model, point) (slot 65, 31 sites, every one (16, var[1], 31, a script address)): starts the
    /// task in a free record without checking whether it runs (none free: no record, the rest still happens). It
    /// clears <see cref="ModelEffect.Started"/>, stores the actor and the model of <see cref="FieldWorld.RoomModels"/>,
    /// sets the origin to the actor's position plus its box offset (<see cref="FieldActor.BoxOffsetX"/>…, shifted left by
    /// 8), takes the model's vertical extent (the y of its first vertex compared with each later one: top = highest
    /// less 32, bottom = lowest, height = their difference; y negative is up, so "highest" is the least y), reads three
    /// halfwords at the script address, and gives each of the 352 grains <c>rand % 80 + 16</c>,
    /// <c>rand % 32 + 12</c> and 0 (the game's generator, which is not reproduced: <see cref="FieldWorld.NextRandom"/>
    /// stands in). The word at 0x80156AB0 is cleared last.
    /// </summary>
    public void StartModelEffect(FieldWorld world, int task, int actor, int model, short pointX, short pointY, short pointZ)
    {
        var models = world.RoomModels ?? throw new InvalidOperationException("C0073 reads resource 217 (the room's models), but no room is loaded");
        var body = world.Actor(actor);
        StartTask(task);
        var effect = Slot65Model;
        effect.Started = 0;
        effect.Actor = (short)actor;
        var vertices = models.Vertices(model);
        if (vertices.Length == 0) throw new InvalidOperationException($"C0073: room model {model} has no vertices");
        effect.Model = model;
        effect.OriginX = body.Position.X + (body.BoxOffsetX << 8);
        effect.OriginY = body.Position.Y + (body.BoxOffsetY << 8);
        effect.OriginZ = body.Position.Z + (body.BoxOffsetZ << 8);
        short lowest = vertices[0].Y, highest = vertices[0].Y;
        for (int i = 1; i < vertices.Length; i++)
        {
            if (lowest < vertices[i].Y) lowest = vertices[i].Y;
            if (vertices[i].Y < highest) highest = vertices[i].Y;
        }
        effect.Top = (short)(highest - 32); effect.Bottom = lowest; effect.Height = (short)(lowest - highest);
        effect.PointX = pointX; effect.PointY = pointY; effect.PointZ = pointZ;
        foreach (var grain in effect.Grains)
        {
            grain.A = (short)(world.NextRandom(32768) % 80 + 16);
            grain.B = (short)(world.NextRandom(32768) % 32 + 12);
            grain.C = 0;
        }
        effect.Word6AB0 = 0;
    }

    // ---- slot 28: burst (C0177) ----------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 28's burst: 24 particles of the same layout as slot 35's (<see cref="BurstParticle"/>, here one group of
    /// 60-byte particles at 0x80151FE0), its started halfword (0x80151B64) and four shake halfwords (0x80152A30..).
    /// </summary>
    public readonly BurstParticle[] Slot28Burst = MakeSlot28Burst();
    public short Slot28BurstStarted;
    public readonly short[] Slot28BurstShake = new short[4];

    private static BurstParticle[] MakeSlot28Burst()
    {
        var particles = new BurstParticle[BurstParticles];
        for (int i = 0; i < particles.Length; i++) particles[i] = new BurstParticle();
        return particles;
    }

    /// <summary>
    /// C0177(task, actor) (slot 28, 9 sites: task 5, actors 41..49): unless started, starts the task in a free record
    /// and marks it started, clearing the record's halfwords +0x04, +0x06 and +0x08 (no free record: nothing started).
    /// Then, whatever happened, the 24 particles restart at the actor's position (whole script units, in 1/64ths) with
    /// colour 128, radius 0, a radius step of <c>128 + rand % 256</c> and a climb of <c>-(64 + rand % 128)</c> (the
    /// game's generator is not reproduced; <see cref="FieldWorld.NextRandom"/> stands in); each is an instance of object
    /// resource 501 (<see cref="Slot35BurstResource"/>, service-table entry 0x50). The shake halfwords become -2, 2, -2,
    /// 2. Slot 35's <see cref="StartBurst"/> differs: three groups, and its particles start 16 units higher. When the
    /// burst was already started the retail routine clears three halfwords through a stale register; that write is not
    /// modelled.
    /// </summary>
    public void StartSlot28Burst(FieldWorld world, int task, int actor)
    {
        var at = world.Actor((short)actor).Position;
        if (Slot28BurstStarted == 0 && StartTask(task) is var record and >= 0)
        {
            Slot28BurstStarted = 1;
            RecordWords[record, 2] = RecordWords[record, 3] = RecordWords[record, 4] = 0;
        }
        foreach (var particle in Slot28Burst)
        {
            particle.Red = particle.Green = particle.Blue = 128;
            particle.X = at.X / 256 << 6; particle.Y = at.Y / 256 << 6; particle.Z = at.Z / 256 << 6;
            particle.RadiusStep = (short)(world.NextRandom(32768) % 256 + 128);
            particle.Climb = (short)-(world.NextRandom(32768) % 128 + 64);
            particle.Radius = 0;
        }
        Slot28BurstShake[0] = -2; Slot28BurstShake[1] = 2; Slot28BurstShake[2] = -2; Slot28BurstShake[3] = 2;
    }

    // ---- slots 3, 4, 26 and 41: ambient sounds (launcher 0x36a04ac0a707547b, handler 0xd36270c3fdb09a5c) ---------------

    /// <summary>One of the four 16-byte ambient sound entries: active (+0, signed byte), the choices (+4, a script address
    /// whose bytes are sound numbers) and their count (+8), the interval (+10), the frames left (+12) and the timer (+14).</summary>
    public sealed class AmbientSound
    {
        public sbyte Active, Choices;
        public int Sounds;
        public short Interval, FramesLeft, Timer;
    }

    public readonly AmbientSound[] AmbientSounds = [new(), new(), new(), new()];
    /// <summary>The overlay word counting the ambient entries in use.</summary>
    public int AmbientSoundCount;

    /// <summary>
    /// ambient_sound(task, data, interval, frames) (0x36a04ac0a707547b), 5 sites in slots 3, 4 and 26: when no entry is
    /// in use, starts the task in the first free record (no check that it runs; none free: no task) and clears the four
    /// entries' active bytes; then, while fewer than five are in use, fills the next entry: active, the choices at
    /// data + 1 and their count (the byte at data), the interval and the frames, the timer 0. The retail routine accepts
    /// a fifth entry, which lies past the four the handler reads; that faults here.
    /// </summary>
    public void AddAmbientSound(EventSlot slot, int task, int data, int interval, int frames)
    {
        if (AmbientSoundCount == 0 && StartTask(task) >= 0)
            foreach (var entry in AmbientSounds) entry.Active = 0;
        if (AmbientSoundCount >= 5) return;
        if (AmbientSoundCount >= AmbientSounds.Length) throw new InvalidOperationException("a fifth ambient sound lies past the four entries");
        var sound = AmbientSounds[AmbientSoundCount];
        sound.Sounds = data + 1;
        sound.Choices = (sbyte)DataByteOf(slot, data, 0);
        sound.Active = 1;
        sound.Interval = (short)interval; sound.FramesLeft = (short)frames; sound.Timer = 0;
        AmbientSoundCount++;
    }

    /// <summary>The byte at <paramref name="index"/> bytes into the data a script address (expression 0x15) names in <paramref name="slot"/>.</summary>
    internal static byte DataByteOf(EventSlot slot, int address, int index)
    {
        int offset = EventSlot.OffsetOf((ushort)address) + index;
        if (offset < EventSlot.ScriptStart || offset >= slot.ValidLength)
            throw new InvalidOperationException($"data at {address:X4}+{index} lies outside slot {slot.Index}'s valid image");
        return slot.Image.Span[offset];
    }

    /// <summary>
    /// The ambient sound handler (slots 3, 4, 26 and 41). For each active entry: with no frames left it becomes inactive
    /// and the count falls, and when the count reaches 0 the task ends; otherwise, when the timer has reached the
    /// interval, a random one of its choices (random(count)) is requested (<see cref="FieldWorld.ServiceByte7C"/>) and the
    /// timer restarts, else the timer counts; then the frames left fall by one.
    /// </summary>
    [FieldTaskHandler("ambient.sounds", 0xd36270c3fdb09a5cul)]
    internal bool AmbientSoundHandler(FieldWorld world, int record)
    {
        var slot = RunningSlot ?? throw new InvalidOperationException("the ambient sound handler runs outside RunTasks");
        bool running = true;
        foreach (var sound in AmbientSounds)
        {
            if (sound.Active == 0) continue;
            if (sound.FramesLeft <= 0)
            {
                sound.Active = 0;
                if (--AmbientSoundCount == 0) running = false;
                continue;
            }
            if (sound.Timer < sound.Interval) sound.Timer++;
            else
            {
                if (sound.Choices == 0) throw new InvalidOperationException("an ambient sound with no choices divides by zero");
                world.ServiceByte7C = DataByteOf(slot, sound.Sounds, world.NextRandom(0x8000) % sound.Choices);
                sound.Timer = 0;
            }
            sound.FramesLeft--;
        }
        return running;
    }

    // ---- slots 15 and 33: swirl (0x33b4a07b639303da) -------------------------------------------------------------------

    /// <summary>The swirl's overlay globals: a counter (+0), the centre (+4..+8), a word (+12), a radius-like 2048 (+16), eight angles (+20..) and eight spins (+52..).</summary>
    public int SwirlCounter, SwirlWord12, SwirlSize;
    public short SwirlX, SwirlY, SwirlZ;
    public readonly int[] SwirlAngles = new int[8], SwirlSpins = new int[8];

    /// <summary>
    /// swirl_toggle(task, x, y, z) (0x33b4a07b639303da), 6 sites in slots 15 and 33: a running task stops; otherwise the
    /// first free record starts it (none free: nothing) with the counter 0, the centre, +12 = 0, +16 = 2048, eight angles
    /// a, a + 512, … from a = random(4096), and spins of 32 and -32 alternately (even entries 32).
    /// </summary>
    public void ToggleSwirl(FieldWorld world, int task, int x, int y, int z)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        SwirlCounter = 0; SwirlX = (short)x; SwirlY = (short)y; SwirlZ = (short)z; SwirlWord12 = 0; SwirlSize = 2048;
        int angle = world.NextRandom(4096);
        for (int i = 0; i < 8; i++) { SwirlAngles[i] = angle + 512 * i; SwirlSpins[i] = (i & 1) != 0 ? -32 : 32; }
    }

    /// <summary>Two more overlay words slot 66's actor swirl stores.</summary>
    public int SwirlExtraA, SwirlExtraB;

    /// <summary>
    /// actor_swirl(task, actor, dx, dy, dz, e, f) (0x088d4b779de31f8a), 3 sites in slot 66: the swirl of
    /// <see cref="ToggleSwirl"/> centred on the actor: a running task stops; otherwise, when a record is free, it starts
    /// with the counter 0, the centre at the actor's position / 256 (toward zero) plus the offset (16 bits), +12 = 0,
    /// +16 = 2048, the eight angles from random(4096) and the alternating spins, and the words e and f. No free record:
    /// nothing.
    /// </summary>
    public void ToggleActorSwirl(FieldWorld world, int task, int actor, int dx, int dy, int dz, int e, int f)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        var position = world.Actor(actor).Position;
        SwirlCounter = 0;
        SwirlX = (short)(position.X / 256 + dx); SwirlY = (short)(position.Y / 256 + dy); SwirlZ = (short)(position.Z / 256 + dz);
        SwirlWord12 = 0; SwirlSize = 2048;
        int angle = world.NextRandom(4096);
        for (int i = 0; i < 8; i++) { SwirlAngles[i] = angle + 512 * i; SwirlSpins[i] = (i & 1) != 0 ? -32 : 32; }
        SwirlExtraA = e; SwirlExtraB = f;
    }

    // ---- slots 55 and 77: tint (0x15d37444aba41d2e) --------------------------------------------------------------------

    /// <summary>The tint's overlay globals: three colour bytes (+0..+2) and two halfwords (+4, +6).</summary>
    public byte TintRed, TintGreen, TintBlue;
    public short TintWord4, TintWord6;

    /// <summary>
    /// tint_toggle(task, a, b, red, green, blue) (0x15d37444aba41d2e), 5 sites in slots 55 and 77: a running task stops;
    /// otherwise the first free record starts it (none free: nothing) with the colour and the two halfwords a and b.
    /// </summary>
    public void ToggleTint(int task, int a, int b, int red, int green, int blue)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        TintRed = (byte)red; TintGreen = (byte)green; TintBlue = (byte)blue; TintWord4 = (short)a; TintWord6 = (short)b;
    }

    // ---- slot 27's burst (0x05e039728dd90ec2, handler 0xd1d2fbf0ad3ea6eb) ----------------------------------------------

    /// <summary>One sprite of a burst: its position in script units and its direction in 4096ths of a turn.</summary>
    public sealed class BurstSprite
    {
        public short X, Y, Z, Angle;
    }

    /// <summary>
    /// One of slot 27's two bursts (1,480 bytes each): frames left, the spreading speed (in 4096ths of 3 units per
    /// frame) and 32 sprites. Each sprite is an object the field's object service builds from resource
    /// <see cref="BurstResource"/> with colour 128, 128, 128, which the handler draws (<see cref="TaskObject"/>) at the
    /// sprite's position each frame the burst is live.
    /// </summary>
    public sealed class Burst
    {
        public int Life, Speed;
        public readonly BurstSprite[] Sprites = new BurstSprite[BurstSprites];
        public Burst() { for (int i = 0; i < BurstSprites; i++) Sprites[i] = new BurstSprite(); }
    }

    public const int BurstSprites = 32, BurstResource = 501, BurstLife = 20;
    private static readonly ScreenColor BurstColour = new(128, 128, 128);
    public readonly Burst[] Bursts = [new(), new()];

    /// <summary>
    /// burst(task, actor, dx, dy, dz) (0x05e039728dd90ec2, 17 sites in slot 27): starts the task unless it runs (clearing
    /// both bursts when a record was free), then fills the first idle burst: 20 frames, speed 4096, and 32 sprites at the
    /// actor's position in whole units plus the offset, pointing at 0, 128, 256, … (a full circle). None idle: nothing.
    /// Script context: slot 27 calls it for actors 84..114 and 136 with offset (0, -24, 0).
    /// </summary>
    public void StartBurst(FieldWorld world, int task, int actor, int x, int y, int z)
    {
        var body = world.Actor(actor);
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var each in Bursts) each.Life = 0;
        var burst = Array.Find(Bursts, each => each.Life == 0);
        if (burst is null) return;
        burst.Life = BurstLife; burst.Speed = 4096;
        for (int i = 0; i < BurstSprites; i++)
        {
            var sprite = burst.Sprites[i];
            sprite.X = (short)(body.Position.X / 256 + x);
            sprite.Y = (short)(body.Position.Y / 256 + y);
            sprite.Z = (short)(body.Position.Z / 256 + z);
            sprite.Angle = (short)(i << 7);
        }
    }

    /// <summary>
    /// The burst handler. For each live burst (each sprite drawn first as a <see cref="TaskObject"/>, at the position it
    /// has): every sprite moves outward along
    /// its angle by cos·3·speed / 4096 on x and -sin·3·speed / 4096 on z (24.12 fixed point, rounded toward zero) and one
    /// unit up; the speed falls by 512 (it turns negative after eight frames, so the ring closes again) and the burst
    /// loses a frame. The task ends on the first frame that starts with no live burst; it leaves var[0] alone.
    /// </summary>
    [FieldTaskHandler("display.burst", 0xd1d2fbf0ad3ea6ebul)]
    internal bool BurstHandler(FieldWorld world, int record)
    {
        int live = 0;
        foreach (var burst in Bursts)
        {
            if (burst.Life == 0) continue;
            int spread = burst.Speed * 3;
            foreach (var sprite in burst.Sprites)
            {
                Draws.Add(new TaskObject(BurstResource, sprite.X, sprite.Y, sprite.Z, BurstColour));
                sprite.X = (short)(((sprite.X << 12) + Cosine(sprite.Angle) * spread / 4096) / 4096);
                sprite.Z = (short)(((sprite.Z << 12) - Sine(sprite.Angle) * spread / 4096) / 4096);
                sprite.Y = (short)(sprite.Y - 1);
            }
            burst.Speed -= 512;
            burst.Life = Math.Max(burst.Life - 1, 0);
            live++;
        }
        return live > 0;
    }

    // ---- ring effect launcher (0x6884db449835afc6) ---------------------------------------------------------------------

    /// <summary>
    /// The ring effect of slots 56..59 (overlay globals): the actor it is centred on, its colour, a frame counter and four
    /// rings (an active flag and a size each). Its handler (fingerprint 0x4a096bbbb4de5bb9) draws the rings as additive
    /// gouraud quadrilaterals.
    /// </summary>
    public int RingActor, RingRed, RingGreen, RingBlue, RingFrame;
    public readonly short[] RingActive = new short[4];

    /// <summary>
    /// ring_toggle(task, actor, red, green, blue) (0x6884db449835afc6, 12 sites): stops the task if it runs; otherwise,
    /// when a record is free, starts it with the actor and colour, the frame counter at 0 and every ring inactive.
    /// Script context: slots 56..59 call it with (48, red), (117, yellow), (54, green) and (182, blue).
    /// </summary>
    public void ToggleRings(int task, int actor, int red, int green, int blue)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        RingActor = actor; RingRed = red; RingGreen = green; RingBlue = blue; RingFrame = 0;
        Array.Clear(RingActive);
    }

    // ---- overlay objects (slots 97, 102, 107, 110, 117) -------------------------------------------------------------------

    /// <summary>
    /// object_show(index) and object_hide(index) (39 sites, indices 0..2): set or clear bit 0 (shown) of effect record
    /// <paramref name="index"/>'s flag byte, <see cref="EffectRecordState"/>: the "objects" are the five 80-byte effect
    /// records that the effect mesh renderer (0x3e38d37db5d0bde0) draws, at the same addresses (a store/load scan of
    /// both routines and the renderer). Retail does not check the index; one outside the five records faults here.
    /// </summary>
    public void ShowObject(int index, bool shown)
    {
        if (index < 0 || index >= EffectRecordState.Length) throw new InvalidOperationException($"object {index} is outside the {EffectRecordState.Length} effect records");
        EffectRecordState[index] = (byte)(shown ? EffectRecordState[index] | 1 : EffectRecordState[index] & ~1);
    }

    // ---- actor.colour_fade ----------------------------------------------------------------------------------------------

    /// <summary>One model colour fade (a 16-byte overlay entry): the actor id (+0, -1 free), the step (+4), the position (+6, 0..4096) and the colours (+8, +12).</summary>
    public sealed class ScriptColourFade
    {
        public int Actor = -1;
        public short Step, Position;
        public ScreenColor From, To;
    }

    /// <summary>The fade entries; a slot links 6 or 32 of them (two codings of the launcher), and uses that many.</summary>
    public readonly ScriptColourFade[] ScriptColourFades = MakeFades();
    public const int ColourFadeCapacity = 32;

    private static ScriptColourFade[] MakeFades()
    {
        var fades = new ScriptColourFade[ColourFadeCapacity];
        for (int i = 0; i < fades.Length; i++) fades[i] = new ScriptColourFade();
        return fades;
    }

    /// <summary>
    /// actor_colour_fade(task, actor, colours, step): starts the task unless it runs, freeing the first
    /// <paramref name="entries"/> fades when it starts; then the first free one of them fades <paramref name="actor"/>'s
    /// model colour from the first three bytes at <paramref name="colours"/> (a script address, expression 0x15, in
    /// <paramref name="slot"/>) to the next three, by <paramref name="step"/> 4096ths per frame. None free: nothing.
    /// </summary>
    public void FadeColour(EventSlot slot, int entries, int task, int actor, int colours, int step)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            for (int i = 0; i < entries; i++) ScriptColourFades[i].Actor = -1;
        int offset = EventSlot.OffsetOf((ushort)colours);
        if (offset < EventSlot.ScriptStart || offset + 6 > slot.ValidLength)
            throw new InvalidOperationException($"fade colours at {colours:X4} lie outside slot {slot.Index}'s valid image");
        var bytes = slot.Image.Span[offset..];
        for (int i = 0; i < entries; i++)
        {
            var fade = ScriptColourFades[i];
            if (fade.Actor != -1) continue;
            fade.Actor = actor; fade.Step = (short)step; fade.Position = 0;
            fade.From = new ScreenColor(bytes[0], bytes[1], bytes[2]);
            fade.To = new ScreenColor(bytes[3], bytes[4], bytes[5]);
            return;
        }
    }

    /// <summary>
    /// The 32-entry actor_colour_fade handler. For each fade: the actor's <see cref="FieldActor.ShadeRed"/>, green and blue
    /// become <c>((4096 - p) * from + p * to) / 4096</c> clamped to 0..255, and <see cref="FieldActor.ShadeCode"/> 0x21;
    /// then a fade at 4096 is freed, otherwise p grows by the step (clamped to 0..4096). On the first frame with no fade
    /// left after this the task ends with var[0] = 0.
    /// </summary>
    [FieldTaskHandler("actor.colour_fade", 0x1293f8425c0a9b70ul)]
    internal bool ColourFadeHandler(FieldWorld world, int record)
    {
        int active = 0;
        foreach (var fade in ScriptColourFades)
        {
            if (fade.Actor == -1) continue;
            var body = world.Actor(fade.Actor);
            int p = fade.Position, rest = 4096 - p;
            body.ShadeRed = Channel(fade.From.Red, fade.To.Red);
            body.ShadeGreen = Channel(fade.From.Green, fade.To.Green);
            body.ShadeBlue = Channel(fade.From.Blue, fade.To.Blue);
            body.ShadeCode = 0x21;
            if (fade.Position == 4096) { fade.Actor = -1; continue; }
            fade.Position = (short)Math.Clamp((int)(short)(fade.Position + fade.Step), 0, 4096);
            active++;

            byte Channel(byte from, byte to) => (byte)Math.Clamp((rest * from + p * to) / 4096, 0, 255);
        }
        if (active > 0) return true;
        world.Variables[0] = 0;
        return false;
    }

    // ---- task.circle_tables -------------------------------------------------------------------------------------------

    /// <summary>The circle task's counter (an overlay global cleared at start) and its tables of sine and cosine at 33 steps of 128 (a quarter turn is 1024).</summary>
    public int CircleCounter;
    public readonly int[] CircleSines = new int[CircleSteps], CircleCosines = new int[CircleSteps];
    public const int CircleSteps = 33;

    /// <summary>
    /// task_circle_tables(task), 19 reached sites in slot 17: toggles the task; starting clears the counter and fills the
    /// tables with the sine and cosine of i × 128 for i 0..32 (a full turn of 4096), from <see cref="Sine"/> and <see cref="Cosine"/>.
    /// The slot's handler draws with them.
    /// </summary>
    public void StartCircleTables(int task)
    {
        if (ToggleTask(task) < 0) return;
        CircleCounter = 0;
        for (int i = 0; i < CircleSteps; i++)
        {
            CircleSines[i] = Sine(i * 128);
            CircleCosines[i] = Cosine(i * 128);
        }
    }

    // ---- effect.ring --------------------------------------------------------------------------------------------------

    /// <summary>
    /// One of the six 32-byte ring entries: its state (+0, 0 free; the handler grows the ring in state 1 and fades it in
    /// state 2), the four half-words the launcher copies from the script (+4..+0x0A; the handler grows the fourth), +0x0C
    /// set to 16, +0x0E (grown to 128 in state 1) and +0x1C (grown to 4096 in state 2).
    /// </summary>
    public sealed class EffectRing
    {
        public int State;
        public short X, Y, Z, Size, Spread, Alpha, Fade;
    }

    /// <summary>The ring task's started flag (an overlay global byte) and its entries.</summary>
    public bool RingsStarted;
    public readonly EffectRing[] Rings = [new(), new(), new(), new(), new(), new()];

    /// <summary>
    /// effect_ring(task, data), 26 reached sites in slot 54: unless the started flag is set, starts the task (when a record
    /// is free: sets the flag and frees the six rings); then the first free ring takes state 1 and the four half-words
    /// at <paramref name="data"/> (a script address, expression 0x15, in <paramref name="slot"/>). None free: nothing.
    /// </summary>
    public void StartEffectRing(EventSlot slot, int task, int data)
    {
        if (!RingsStarted && StartTask(task) >= 0)
        {
            RingsStarted = true;
            foreach (var entry in Rings) entry.State = 0;
        }
        var ring = Array.Find(Rings, entry => entry.State == 0);
        if (ring is null) return;
        int offset = EventSlot.OffsetOf((ushort)data);
        if (offset < EventSlot.ScriptStart || offset + 8 > slot.ValidLength)
            throw new InvalidOperationException($"ring data at {data:X4} lies outside slot {slot.Index}'s valid image");
        var bytes = slot.Image.Span[offset..];
        ring.State = 1;
        ring.X = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(bytes);
        ring.Y = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(bytes[2..]);
        ring.Z = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(bytes[4..]);
        ring.Size = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(bytes[6..]);
        ring.Spread = 16; ring.Alpha = 0; ring.Fade = 0;
    }

    // ---- slot 35's burst --------------------------------------------------------------------------------------------

    /// <summary>One of the 24 particles of a burst group (60 bytes from group +0x0C): position in 1/64 script units (+0x24..+0x2C), colour (+0x1D..+0x1F), radius (+0x38), radius step (+0x34) and climb (+0x36).</summary>
    public sealed class BurstParticle
    {
        public int X, Y, Z;
        public byte Red, Green, Blue;
        public short Radius, RadiusStep, Climb;
    }

    /// <summary>One of the three 1,452-byte burst groups: in use (+0), phase (+4), count (+6) and the particles.</summary>
    public sealed class BurstGroup
    {
        public bool Used;
        public short Phase, Count;
        public readonly BurstParticle[] Particles = MakeParticles();

        private static BurstParticle[] MakeParticles()
        {
            var particles = new BurstParticle[BurstParticles];
            for (int i = 0; i < particles.Length; i++) particles[i] = new BurstParticle();
            return particles;
        }
    }

    public const int BurstParticles = 24, Slot35BurstResource = 501;
    public readonly BurstGroup[] BurstGroups = [new(), new(), new()];
    /// <summary>The burst's started flag (an overlay half-word) and the four shake half-words its handler takes the horizontal shake from.</summary>
    public short BurstStarted;
    public readonly short[] BurstShake = new short[4];

    /// <summary>
    /// actor_burst(task, actor), 27 reached sites in slot 35 (actors 117..127 with task 22): unless started, starts the
    /// task when a record is free (marking it started and freeing the three groups). The first free group then takes
    /// 24 particles of object resource 501 at the actor's position (whole script units, 16 above it), colour 128, radius
    /// 0, a radius step of 128 + r % 256 and a climb of -(64 + r % 128) per frame (r two draws of the game's random
    /// generator, which is not reproduced: <see cref="FieldWorld.NextRandom"/> stands in). Whatever happened, the shake
    /// half-words become -2, 2, -2, 2.
    /// </summary>
    public void StartBurst(FieldWorld world, int task, int actor)
    {
        var at = world.Actor((short)actor).Position;
        if (BurstStarted == 0 && StartTask(task) >= 0)
        {
            BurstStarted = 1;
            foreach (var group in BurstGroups) group.Used = false;
        }
        var free = Array.Find(BurstGroups, group => !group.Used);
        if (free is not null)
        {
            free.Used = true; free.Phase = 0; free.Count = 0;
            foreach (var particle in free.Particles)
            {
                particle.Red = particle.Green = particle.Blue = 128;
                particle.X = at.X / 256 << 6; particle.Y = (at.Y / 256 - 16) << 6; particle.Z = at.Z / 256 << 6;
                particle.RadiusStep = (short)(world.NextRandom(32768) % 256 + 128);
                particle.Climb = (short)-(world.NextRandom(32768) % 128 + 64);
                particle.Radius = 0;
            }
        }
        BurstShake[0] = -2; BurstShake[1] = 2; BurstShake[2] = -2; BurstShake[3] = 2;
    }

    /// <summary>
    /// The actor_burst handler. For each group in use: in phase 0 the display's x offset gains the low byte of shake
    /// half-word <c>count &amp; 1</c> (so -2 and +2 alternate) for 11 frames, then the phase turns to 1 with shake
    /// half-words -1, 1, -1, 1; in phase 1 it shakes by ±1 for 6 frames, then the display offset goes back to 0, 0 and
    /// the group is freed. Every particle of the group is drawn this frame as object resource 501 (a
    /// <see cref="TaskObject"/>) on a circle: x and z gain <c>radius / 64</c> times the cosine and sine of 170 × its index
    /// (4096ths of a turn); then its radius grows by its step and it climbs. On the first frame with no group in use the
    /// task ends and the started flag clears.
    /// </summary>
    [FieldTaskHandler("slot35.burst", 0x6b10f8ba7eb95ec9ul)]
    internal bool Slot35BurstHandler(FieldWorld world, int record)
    {
        bool any = false;
        foreach (var group in BurstGroups)
        {
            if (!group.Used) continue;
            any = true;
            if (group.Phase is 0 or 1)
            {
                int length = group.Phase == 0 ? 11 : 6;
                if (group.Count < length) { world.DisplayX = (sbyte)(world.DisplayX + (sbyte)BurstShake[group.Count & 1]); group.Count++; }
                else if (group.Phase == 0)
                {
                    group.Phase = 1; group.Count = 0;
                    BurstShake[0] = -1; BurstShake[1] = 1; BurstShake[2] = -1; BurstShake[3] = 1;
                }
                else { world.DisplayX = 0; world.DisplayY = 0; group.Used = false; }
            }
            for (int i = 0; i < BurstParticles; i++)
            {
                var particle = group.Particles[i];
                int angle = i * 170, radius = particle.Radius >> 6;
                Draws.Add(new TaskObject(Slot35BurstResource, (short)((particle.X >> 6) + (radius * Cosine(angle) >> 12)), (short)(particle.Y >> 6),
                    (short)((particle.Z >> 6) + (radius * Sine(angle) >> 12)), new ScreenColor(particle.Red, particle.Green, particle.Blue)));
                particle.Radius = (short)(particle.Radius + particle.RadiusStep);
                particle.Y += particle.Climb;
            }
        }
        if (any) return true;
        BurstStarted = 0;
        return false;
    }

    // ---- slot 92: effect reset (C0063) ---------------------------------------------------------------------------------

    /// <summary>A 3x3 rotation (4096 = 1.0) and translation of slot 92's overlay, and the first bytes of its five 80-byte effect records.</summary>
    public readonly short[] EffectRotation = new short[9];
    public readonly int[] EffectTranslation = new int[3];
    public readonly byte[] EffectRecordState = new byte[5];

    /// <summary>C0063() (slot 92, 38 sites): the rotation becomes the identity, the translation 0, and the five effect records' first bytes 0.</summary>
    public void ResetEffects()
    {
        Array.Clear(EffectRotation); EffectRotation[0] = EffectRotation[4] = EffectRotation[8] = 4096;
        Array.Clear(EffectTranslation);
        Array.Clear(EffectRecordState);
    }

    // ---- slot 29: particle task (C0084) --------------------------------------------------------------------------------

    /// <summary>
    /// C0084's particle field (slot 29 and eleven other slots; slot 29: 48 12-byte entries at 0x801512B8, the source word
    /// at 0x801512B0 and x, y, z at 0x801514F8): the same launcher state as slots 61's and 39's particle fields
    /// (<see cref="ParticleField"/>), at its own addresses (slot 61 links both, at 0x80156500.. and 0x801556F0..).
    /// </summary>
    public readonly ParticleField ParticleTaskField = new(48);

    // ---- slot 97: sprite pool (C0088) ----------------------------------------------------------------------------------

    /// <summary>One of the ten 20-byte sprite entries of C0088: in use, a byte cleared on start, the index of its 7-byte data record, three halfwords and two counters.</summary>
    public sealed class Sprite
    {
        public byte InUse, Byte14;
        public int Record;
        public short X, Y, Z, Word16, Word18;
    }

    public readonly Sprite[] Sprites = [new(), new(), new(), new(), new(), new(), new(), new(), new(), new()];
    /// <summary>The overlay word C0088 sets once it has started its task, and its count of started sprites.</summary>
    public int SpritesStarted, SpriteCount;

    /// <summary>
    /// C0088(task, record, x, y, z) (slot 97, 25 sites): unless <see cref="SpritesStarted"/> is set, starts the task in the
    /// first free record (none: no task) and frees the ten entries; then sets <see cref="SpritesStarted"/>. The first
    /// free entry takes the data record index and the three values, and the count goes up by one; none free: nothing.
    /// The routine does not look for a running record of the task.
    /// </summary>
    public void StartSprite(int task, int record, int x, int y, int z)
    {
        if (SpritesStarted == 0 && StartTask(task) >= 0)
            foreach (var entry in Sprites) entry.InUse = 0;
        SpritesStarted = 1;
        var sprite = Array.Find(Sprites, entry => entry.InUse == 0);
        if (sprite is null) return;
        sprite.InUse = 1; sprite.Byte14 = 0; sprite.Record = record;
        sprite.X = (short)x; sprite.Y = (short)y; sprite.Z = (short)z; sprite.Word16 = 0; sprite.Word18 = 0;
        SpriteCount++;
    }

    // ---- slot 58: flagged emitters (C0091) -----------------------------------------------------------------------------

    /// <summary>One of the four 12-byte emitter entries of C0091: its kind (0 = free) and four halfwords.</summary>
    public sealed class Emitter
    {
        public short Kind, A, B, C, D;
    }

    public readonly Emitter[] Emitters = [new(), new(), new(), new()];
    /// <summary>The 64 16-byte particle entries of C0091; the launcher clears their first words.</summary>
    public readonly int[] EmitterParticles = new int[64];

    /// <summary>
    /// C0091(task, kind, a, b, c, d) (slot 58, 24 sites): starts the task unless it runs, clearing the four emitters and
    /// the 64 particles. The first free emitter takes the arguments; then kinds 101..104 stay only while flag
    /// kind + 1284 is set, and kinds 117, 118, 119 and 120 only while flags 1391, 1389, 1390 and 1392 are (a clear flag
    /// frees the emitter again). Other kinds stay.
    /// </summary>
    public void StartEmitter(FieldWorld world, int task, int kind, int a, int b, int c, int d)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
        {
            foreach (var entry in Emitters) entry.Kind = 0;
            Array.Clear(EmitterParticles);
        }
        var emitter = Array.Find(Emitters, entry => entry.Kind == 0);
        if (emitter is null) return;
        emitter.Kind = (short)kind; emitter.A = (short)a; emitter.B = (short)b; emitter.C = (short)c; emitter.D = (short)d;
        int flag = emitter.Kind switch
        {
            >= 101 and <= 104 => emitter.Kind + 1284,
            117 => 1391,
            118 => 1389,
            119 => 1390,
            120 => 1392,
            _ => 0,
        };
        if (flag != 0 && world.Flags[flag] == 0) emitter.Kind = 0;
    }

    // ---- slot 26: model colour fades (C0114) ---------------------------------------------------------------------------

    /// <summary>
    /// One of the five 14-byte colour fades of C0114: the start colour (+0x00..+0x02, the actor's model colour when it
    /// started), a byte cleared on start (+0x03), the end colour (+0x04..+0x06), the actor (+0x08, -2 = free, -1 = the
    /// field colour), the step 4096 / frames (+0x0A) and a mode (+0x0C).
    /// </summary>
    public sealed class ColourFade
    {
        public byte FromRed, FromGreen, FromBlue, Byte3, ToRed, ToGreen, ToBlue;
        public short Actor = Free, Step, Mode;
        public const short Free = -2;
    }

    public readonly ColourFade[] ColourFades = [new(), new(), new(), new(), new()];
    /// <summary>The overlay halfword C0114 sets once it has started its task.</summary>
    public short ColourFadesStarted;

    /// <summary>
    /// C0114(task, actor, mode, red, green, blue, frames) (slot 26, 17 sites): unless <see cref="ColourFadesStarted"/> is
    /// set, starts the task in a free record, sets it and frees the five fades (no free record: neither). The first free
    /// fade takes the actor (16 bits), its current model colour as the start (the field colour for -1), the end colour,
    /// 4096 / frames and the mode; none free: nothing. Frames of 0 divide by zero in retail and are rejected.
    /// </summary>
    public void StartColourFade(FieldWorld world, int task, int actor, int mode, int red, int green, int blue, int frames)
    {
        if (ColourFadesStarted == 0 && StartTask(task) >= 0)
        {
            ColourFadesStarted = 1;
            foreach (var entry in ColourFades) entry.Actor = ColourFade.Free;
        }
        var fade = Array.Find(ColourFades, entry => entry.Actor == ColourFade.Free);
        if (fade is null) return;
        if ((short)frames == 0) throw new InvalidOperationException("C0114 divides 4096 by zero frames");
        fade.Actor = (short)actor;
        if (fade.Actor == -1) { fade.FromRed = world.FieldRed; fade.FromGreen = world.FieldGreen; fade.FromBlue = world.FieldBlue; }
        else { var body = world.Actor(fade.Actor); fade.FromRed = body.ModelRed; fade.FromGreen = body.ModelGreen; fade.FromBlue = body.ModelBlue; }
        fade.Byte3 = 0; fade.ToRed = (byte)red; fade.ToGreen = (byte)green; fade.ToBlue = (byte)blue;
        fade.Step = (short)(4096 / (short)frames); fade.Mode = (short)mode;
    }
}
