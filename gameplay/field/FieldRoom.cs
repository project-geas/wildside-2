// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// One field room of STGMAP.BIN (see <see cref="StageMap"/>). A room is a memory image loaded at
/// <see cref="LoadAddress"/>: it starts with a table of 32-bit section addresses, ended by the first 0, and section 0
/// starts at +0x100. Each section runs to the next one; the last runs to the end of the field's span (bytes after the
/// last texture's compressed stream are unused). The meaning of each section, as far as it is established:
/// <list type="table">
/// <item><term>0</term><description>the room header, <see cref="FieldRoomHeader"/>.</description></item>
/// <item><term>1</term><description>the VRAM uploads, <see cref="Uploads"/>.</description></item>
/// <item><term>19</term><description>the room's mesh, compressed (<see cref="RoomMesh"/>).</description></item>
/// <item><term>20</term><description>the colour tables: rows of 256 colours loaded at VRAM (0, 480).</description></item>
/// <item><term>21 on</term><description>the texture pages, one compressed stream each, in upload order.</description></item>
/// <item><term>2–18</term><description>not established; see the field-format findings. Sections 6–8 and 10–15 are
/// often a single zero word.</description></item>
/// </list>
/// Everything here was learned from the data alone (and checked over all 1,179 rooms).
/// </summary>
public sealed class FieldRoom
{
    public const uint LoadAddress = 0x8015B000;
    public const int HeaderSection = 0, UploadSection = 1, MeshSection = 19, ColourSection = 20, FirstTextureSection = 21;
    public const int VramWidth = 1024, VramHeight = 512, ColourRowY = 480, ColourRowWidth = 256;

    /// <summary>The room's sections, raw.</summary>
    public IReadOnlyList<byte[]> Sections { get; }
    public FieldRoomHeader Header { get; }
    /// <summary>Section 1: the VRAM rectangles the room loads, in order.</summary>
    public IReadOnlyList<VramUpload> Uploads { get; }
    /// <summary>The room's mesh; null for the three rooms whose mesh section is a single zero word.</summary>
    public RoomMesh? Mesh { get; }

    private FieldRoom(byte[][] sections)
    {
        Sections = sections;
        if (sections.Length <= ColourSection) throw new InvalidDataException($"A field room has only {sections.Length} sections.");
        Header = new FieldRoomHeader(sections[HeaderSection]);
        Uploads = ReadUploads(sections[UploadSection]);
        if (sections[ColourSection].Length % (ColourRowWidth * 2) != 0) throw new InvalidDataException("A room's colour tables are not whole rows.");
        Mesh = sections[MeshSection].Length > 4 ? RoomMesh.Decode(Lzss.Decode(sections[MeshSection], 0)) : null;
    }

    /// <summary>Whether <paramref name="head"/> (the first 8 bytes of a field) starts a room: section 0 at +0x100, section 1 at +0x120 or +0x124.</summary>
    public static bool HasMarker(ReadOnlySpan<byte> head) =>
        head.Length >= 8 && BitConverter.ToUInt32(head[..4]) == LoadAddress + 0x100
        && BitConverter.ToUInt32(head.Slice(4, 4)) is LoadAddress + 0x120 or LoadAddress + 0x124;

    /// <summary>Splits a field room into its sections and decodes its header, uploads and mesh.</summary>
    public static FieldRoom Decode(byte[] room)
    {
        if (!HasMarker(room)) throw new InvalidDataException("The field is not a room.");
        var starts = new List<int>();
        for (int at = 0; at < 0x100; at += 4)
        {
            uint address = BitConverter.ToUInt32(room, at);
            if (address == 0) break;
            long start = address - (long)LoadAddress;
            if (start < 0x100 || start > room.Length || (starts.Count > 0 && start < starts[^1]))
                throw new InvalidDataException($"A room's section {starts.Count} lies outside it.");
            starts.Add((int)start);
        }
        var sections = new byte[starts.Count][];
        for (int i = 0; i < starts.Count; i++) sections[i] = room[starts[i]..(i + 1 < starts.Count ? starts[i + 1] : room.Length)];
        return new FieldRoom(sections);
    }

    private static List<VramUpload> ReadUploads(byte[] section)
    {
        // An 8-byte head (its meaning is not established), then 16-byte records.
        var uploads = new List<VramUpload>();
        for (int at = 8; at + 16 <= section.Length; at += 16)
        {
            short S(int k) => BitConverter.ToInt16(section, at + 2 * k);
            uploads.Add(new VramUpload(S(0) == 0, S(1), S(4), S(5), S(6), S(7)));
        }
        return uploads;
    }

    /// <summary>
    /// The texture pages the room loads: the uploads that are <see cref="VramUpload.Loaded"/> and at least 64
    /// halfwords wide, paired in order with the compressed streams of sections 21 on. Upload records past the last
    /// stream (256 by 1 colour rows in some rooms) carry no data of their own. In six rooms (fields 422, 492, 582, 597,
    /// 1004 and 1244) the records stop matching the streams' sizes part way; pairing stops there, which keeps every page
    /// their meshes draw.
    /// </summary>
    public IEnumerable<(VramUpload Upload, int Section)> Pages()
    {
        int section = FirstTextureSection;
        foreach (var upload in Uploads)
        {
            if (!upload.Loaded || upload.Width < 64) continue;
            if (section >= Sections.Count || Sections[section].Length < 4
                || BitConverter.ToInt32(Sections[section], 0) != upload.Width * upload.Height * 2) yield break;
            yield return (upload, section++);
        }
    }

    /// <summary>
    /// The room's VRAM as 1024 by 512 halfwords: every texture page at its rectangle and the colour rows at
    /// (0, 480). Halfwords the room does not load are 0.
    /// </summary>
    public ushort[] BuildVram()
    {
        var vram = new ushort[VramWidth * VramHeight];
        foreach (var (upload, section) in Pages())
        {
            byte[] page = Lzss.Decode(Sections[section], 0);
            if (page.Length != upload.Width * upload.Height * 2) throw new InvalidDataException($"Texture section {section} does not fill its {upload.Width}x{upload.Height} page.");
            if (upload.X < 0 || upload.Y < 0 || upload.X + upload.Width > VramWidth || upload.Y + upload.Height > VramHeight)
                throw new InvalidDataException($"Texture section {section} lies outside VRAM.");
            for (int y = 0; y < upload.Height; y++)
                Buffer.BlockCopy(page, y * upload.Width * 2, vram, ((upload.Y + y) * VramWidth + upload.X) * 2, upload.Width * 2);
        }
        byte[] colours = Sections[ColourSection];
        int rows = Math.Min(colours.Length / (ColourRowWidth * 2), VramHeight - ColourRowY);
        for (int row = 0; row < rows; row++)
            Buffer.BlockCopy(colours, row * ColourRowWidth * 2, vram, (ColourRowY + row) * VramWidth * 2, ColourRowWidth * 2);
        return vram;
    }
}

/// <summary>
/// A section 1 record: (flag, colour row y, 256, 1, x, y, width, height). <see cref="Loaded"/> is flag 0 (-1 marks an
/// unused place); the rectangle is in VRAM halfwords. <see cref="ColourRow"/> is the colour row the record names (480
/// plus its index for the 18 standard records); textures do not depend on it, since every primitive names its colour
/// table itself.
/// </summary>
public readonly record struct VramUpload(bool Loaded, int ColourRow, int X, int Y, int Width, int Height);

/// <summary>
/// Section 0, the room header (0x20 bytes; 0x24 in the 20 rooms whose section 1 starts at +0x124), as 16-bit values.
/// </summary>
public sealed class FieldRoomHeader
{
    /// <summary>+0x00: 0 in 994 rooms, otherwise 1, 2, 3, 9, 14, 15 or 2048; not established.</summary>
    public short Kind { get; }
    /// <summary>
    /// +0x08..+0x0C: a start point (x, y, z), zero in 1,051 rooms. For field 72 (T'Bok) it is exactly where the
    /// scripts enter it, (784, 0, 368); for the Withered Ruins entrance it is (280, -16, 120), beside the scripted (288, -16, 96).
    /// </summary>
    public (short X, short Y, short Z) StartPoint { get; }
    /// <summary>+0x10: the camera's distance (512 in 1,087 rooms; also 455, 398, 480 and 704), the field camera's distance in field units.</summary>
    public short CameraDistance { get; }
    /// <summary>+0x12: the camera's yaw in 4096ths of a turn (0, 2048, 1024, -1024 or -512).</summary>
    public short CameraYaw { get; }
    /// <summary>+0x14: 0, or 200 in 74 rooms; not established.</summary>
    public short Unknown14 { get; }

    internal FieldRoomHeader(byte[] section)
    {
        if (section.Length < 0x20) throw new InvalidDataException("A room header is short.");
        short S(int offset) => BitConverter.ToInt16(section, offset);
        Kind = S(0);
        StartPoint = (S(8), S(10), S(12));
        CameraDistance = S(0x10);
        CameraYaw = S(0x12);
        Unknown14 = S(0x14);
    }
}
