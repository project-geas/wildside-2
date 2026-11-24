// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;

namespace Wol.Games.Wild2.Events;

/// <summary>One corner of an <see cref="EffectMeshQuad"/>: a point in the effect's model space and its texture coordinates.</summary>
public readonly record struct EffectMeshCorner(short X, short Y, short Z, byte U, byte V);

/// <summary>
/// A textured quad of one of the five effect meshes a slot's task handler draws (handler 0x3e38d37db5d0bde0). The
/// retail handler loads the GTE with the effect's own rotation and translation (<paramref name="Rotation"/>, nine 4096ths
/// row by row, and <paramref name="Translation"/>: <see cref="FieldOverlay.EffectRotation"/> and
/// <see cref="FieldOverlay.EffectTranslation"/> as they were that frame), projects the four corners (RTPT on A, B, C and
/// RTPS on D) with the field's projection, adds <paramref name="OffsetX"/>, <paramref name="OffsetY"/> to each projected
/// screen point (16-bit) and draws a flat-shaded textured quad (POLY_FT4) with the colour, the GPU's raw texture page and
/// palette attributes, semi-transparency (the blend rule is bits 5–6 of the page) and raw texture (no colour
/// modulation) as given. It is linked at the head of ordering-table entry <paramref name="OrderingEntry"/>, so within an
/// entry the quad drawn last this frame lies under the earlier ones. The field scene owns the projection.
/// </summary>
public sealed record EffectMeshQuad(EffectMeshCorner A, EffectMeshCorner B, EffectMeshCorner C, EffectMeshCorner D,
    short[] Rotation, int[] Translation, short OffsetX, short OffsetY, ScreenColor Colour, ushort TexturePage, ushort Clut,
    bool SemiTransparent, bool RawTexture, int OrderingEntry) : TaskDraw;

/// <summary>
/// The effect meshes of the effect slots (92 to 117): five 80-byte records of overlay globals, their loaders and their
/// renderer. Established by reading the routines' code in the installed slots (the user's allowed last resort) and
/// written independently.
/// </summary>
public sealed partial class FieldOverlay
{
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
}
