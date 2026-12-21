// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// One field room of STGMAP.BIN (see <see cref="StageMap"/>), the one reader of rooms. A room is a memory image
/// loaded at <see cref="LoadAddress"/>: it starts with a table of 32-bit section addresses, ended by the first 0, and
/// section 0 starts at +0x100. Each section runs to the next one; the last runs to the end of the field's span (bytes
/// after the last texture's compressed stream are unused). The meaning of each section, as far as it is established:
/// <list type="table">
/// <item><term>0</term><description>the room header, <see cref="FieldRoomHeader"/>.</description></item>
/// <item><term>1</term><description>8 bytes (not established), then the 18 video memory slots, <see cref="VramSlots"/>.</description></item>
/// <item><term>4–8</term><description>motion banks 0–4 (<see cref="MotionBanks"/>): a <see cref="SpriteSet"/> or a
/// single 0 word. The executable's resource lookup (its code, the user's allowed last resort) returns, for resource
/// ids 400–499, the word at index id − 396 of the section table, so resource 400 + bank is section 4 + bank.</description></item>
/// <item><term>9–15</term><description>CLUT colour-cycling animations (<see cref="ClutAnimations"/>, resources 209–215;
/// paired with the seven 8-byte VRAM rectangles at byte 296 of section 1, WILDARM2.EXE 0x80033B08 / 0x80033788).</description></item>
/// <item><term>16</term><description>the room's random encounters (<see cref="Encounters"/>), game resource 216.</description></item>
/// <item><term>17</term><description>the room's models (<see cref="Models"/>), game resource 217.</description></item>
/// <item><term>19</term><description>the room's mesh, compressed (<see cref="RoomMesh"/>).</description></item>
/// <item><term>20</term><description>256-colour rows, 512 bytes each, one for each loaded slot in slot order, put at
/// the slot's colour row (<see cref="Vram"/>).</description></item>
/// <item><term>21 on</term><description>the loaded slots' texture pages, LZSS streams in slot order.</description></item>
/// <item><term>3</term><description>the marker table (<see cref="Markers"/>), game resource 203.</description></item>
/// <item><term>2, 14, 15, 18</term><description>not established; see the field-format findings. None of them is the
/// room's collision, which is its mesh (<see cref="Collision"/>).</description></item>
/// </list>
/// Everything here was learned from the data (checked over all 1,179 rooms) except where a comment says otherwise.
/// </summary>
public sealed class FieldRoom
{
    public const uint LoadAddress = 0x8015B000;
    public const int HeaderSection = 0, SlotSection = 1, FirstBank = 4, Banks = 5, FirstClutAnimationSection = 9,
        ClutAnimationSlots = 7, MeshSection = 19, ColourSection = 20, FirstTextureSection = 21, Slots = 18;

    /// <summary>The field number the room was read as (see <see cref="StageMap"/>).</summary>
    public int Index { get; }
    /// <summary>The room's sections, raw.</summary>
    public IReadOnlyList<byte[]> Sections { get; }
    public FieldRoomHeader Header { get; }
    /// <summary>Section 1: the room's 18 video memory slots.</summary>
    public IReadOnlyList<VramUpload> VramSlots { get; }
    /// <summary>Sections 9–15 paired with section 1 bytes 296..351: the room's retail CLUT cycling animations (0x80033B08).</summary>
    public IReadOnlyList<RoomClutAnimation> ClutAnimations { get; }
    /// <summary>Motion banks 0–4; null where the room's bank is empty.</summary>
    public IReadOnlyList<SpriteSet?> MotionBanks { get; }
    /// <summary>The room's mesh; null for the three rooms whose mesh section is a single zero word.</summary>
    public RoomMesh? Mesh { get; }
    /// <summary>Section 17, the room's models (resource 217); see <see cref="RoomModels"/>.</summary>
    public RoomModels Models { get; }
    /// <summary>Section 3, the room's marker table (resource 203): where the slot's records stand in this room.</summary>
    public IReadOnlyList<RoomMarker> Markers { get; }
    /// <summary>The field's depth cueing start, in field units: the depth past which the GTE's depth cueing (the
    /// room mesh's polygon draw, 0x8003A00C, the command word 0x4A280030) mixes the vertex's colour toward the far
    /// colour. It is read from the field's state (StageMap.DepthCueingStart); the far colour is zeroed, so the cueing
    /// mixes toward black.</summary>
    public short DepthCueingStart { get; init; }
    /// <summary>Section 2, the room's record shapes (resource 202): each record's actor offsets and box.</summary>
    public IReadOnlyList<RecordShape> Shapes { get; }
    /// <summary>Record <paramref name="record"/>'s shape, or an empty one when the room holds none for it.</summary>
    public RecordShape Shape(int record) => record >= 0 && record < Shapes.Count ? Shapes[record] : default;
    /// <summary>Section 16, the room's random encounters (resource 216); see <see cref="EncounterTable"/>.</summary>
    public EncounterTable Encounters { get; }
    /// <summary>The room's collision, from its mesh (<see cref="RoomCollision"/>); null when the room has no mesh.</summary>
    public RoomCollision? Collision => _collision ??= Mesh is { } mesh ? new RoomCollision(mesh, everyFace: Header.Kind == FieldRoomHeader.WorldMapKind) : null;

    private RoomCollision? _collision;
    /// <summary>
    /// The loaded slots the room holds no page for (set by <see cref="Vram"/>): 0 in most rooms; field 140 marks seven
    /// slots loaded and stores six pages. What the game shows there (presumably what an earlier room left in video
    /// memory) is not established; here those slots stay 0.
    /// </summary>
    public int UnfilledSlots { get; private set; }

    private FieldVram? _vram;

    private FieldRoom(int index, byte[][] sections)
    {
        Index = index;
        Sections = sections;
        if (sections.Length <= FirstTextureSection) throw new InvalidDataException($"Field room {index} has only {sections.Length} sections.");
        Header = new FieldRoomHeader(sections[HeaderSection]);
        var slots = new VramUpload[Slots];
        byte[] slotSection = sections[SlotSection];
        if (8 + 16 * Slots > slotSection.Length) throw new InvalidDataException($"Field room {index} has fewer than {Slots} slots.");
        for (int i = 0; i < Slots; i++)
        {
            int at = 8 + 16 * i;
            ushort Word(int k) => BitConverter.ToUInt16(slotSection, at + 2 * k);
            slots[i] = new VramUpload(Word(0) == 0, Word(1), Word(4), Word(5), Word(6), Word(7));
        }
        VramSlots = slots;
        ClutAnimations = ReadClutAnimations(slotSection, sections);
        var banks = new SpriteSet?[Banks];
        for (int bank = 0; bank < Banks; bank++)
        {
            byte[] section = sections[FirstBank + bank];
            banks[bank] = SpriteSet.IsSet(section, 0, section.Length) ? SpriteSet.Decode(section, 0, section.Length) : null;
            if (banks[bank] is null && section.Length > 4) throw new InvalidDataException($"Field room {index} bank {bank} is not a sprite set.");
        }
        MotionBanks = banks;
        if (sections[ColourSection].Length % 512 != 0) throw new InvalidDataException($"Field room {index}'s colour rows are not whole rows.");
        Models = new RoomModels(sections[RoomModels.Section]);
        Markers = RoomMarker.Read(sections[RoomMarker.Section]);
        Shapes = RecordShape.Read(sections[RecordShape.Section]);
        Encounters = EncounterTable.Read(sections[EncounterTable.Section]);
        Mesh = sections[MeshSection].Length > 4 ? RoomMesh.Decode(Lzss.Decode(sections[MeshSection], 0)) : null;
    }

    /// <summary>This room with <paramref name="mesh"/> as its mesh (the world map's terrain around the leader, <see cref="WorldMap"/>), sharing everything else.</summary>
    public FieldRoom WithMesh(RoomMesh mesh) => new(this, mesh);

    private FieldRoom(FieldRoom room, RoomMesh mesh)
    {
        Index = room.Index; Sections = room.Sections; Header = room.Header; VramSlots = room.VramSlots; ClutAnimations = room.ClutAnimations;
        MotionBanks = room.MotionBanks; Models = room.Models; Markers = room.Markers; Shapes = room.Shapes; Encounters = room.Encounters;
        Mesh = mesh; _vram = room._vram; UnfilledSlots = room.UnfilledSlots;
    }

    private static RoomClutAnimation[] ReadClutAnimations(byte[] slotSection, byte[][] sections)
    {
        var list = new List<RoomClutAnimation>();
        const int rectBase = 8 + 16 * Slots; // 296 (WILDARM2.EXE 0x80033B24)
        for (int k = 0; k < ClutAnimationSlots; k++)
        {
            int at = rectBase + 8 * k;
            if (at + 8 > slotSection.Length) break;
            short x = BitConverter.ToInt16(slotSection, at);
            short y = BitConverter.ToInt16(slotSection, at + 2);
            short w = BitConverter.ToInt16(slotSection, at + 4);
            short h = BitConverter.ToInt16(slotSection, at + 6);
            int secIndex = FirstClutAnimationSection + k;
            if (w <= 0 || secIndex >= sections.Length) continue;
            byte[] data = sections[secIndex];
            if (data.Length == 0) continue;
            int count = Math.Min((int)data[0], 96);
            if (count == 0) continue;
            var tracks = new List<RoomClutTrack>(count);
            int pos = 1;
            for (int t = 0; t < count && pos + 2 <= data.Length; t++)
            {
                byte paletteIndex = data[pos];
                byte frameCount = data[pos + 1];
                pos += 2;
                if (pos + 3 * frameCount > data.Length) break;
                var keys = new RoomClutKey[frameCount];
                for (int f = 0; f < frameCount; f++)
                {
                    byte duration = data[pos];
                    ushort colour = (ushort)(data[pos + 1] | (data[pos + 2] << 8));
                    keys[f] = new RoomClutKey(duration, colour);
                    pos += 3;
                }
                if (keys.Length > 0) tracks.Add(new RoomClutTrack(paletteIndex, keys));
            }
            if (tracks.Count > 0) list.Add(new RoomClutAnimation(x, y, w, h, tracks));
        }
        return list.ToArray();
    }

    /// <summary>Whether <paramref name="head"/> (the first 8 bytes of a field) starts a room: section 0 at +0x100, section 1 at +0x120 or +0x124.</summary>
    public static bool HasMarker(ReadOnlySpan<byte> head) =>
        head.Length >= 8 && BitConverter.ToUInt32(head[..4]) == LoadAddress + 0x100
        && BitConverter.ToUInt32(head.Slice(4, 4)) is LoadAddress + 0x120 or LoadAddress + 0x124;

    /// <summary>Splits field <paramref name="index"/>'s bytes into sections and decodes its header, slots, motion banks and mesh.</summary>
    public static FieldRoom Decode(int index, byte[] room, short depthCueingStart = 0)
    {
        if (!HasMarker(room)) throw new InvalidDataException($"Field {index} is not a room.");
        var starts = new List<int>();
        for (int at = 0; at < 0x100; at += 4)
        {
            uint address = BitConverter.ToUInt32(room, at);
            if (address == 0) break;
            long start = address - (long)LoadAddress;
            if (start < 0x100 || start > room.Length || (starts.Count > 0 && start < starts[^1]))
                throw new InvalidDataException($"Field room {index}'s section {starts.Count} lies outside it.");
            starts.Add((int)start);
        }
        var sections = new byte[starts.Count][];
        for (int i = 0; i < starts.Count; i++) sections[i] = room[starts[i]..(i + 1 < starts.Count ? starts[i + 1] : room.Length)];
        return new FieldRoom(index, sections) { DepthCueingStart = depthCueingStart };
    }

    /// <summary>
    /// The room's video memory: each loaded slot's page and colour row (the rest of video memory is 0), decoded on
    /// first use. Colour rows go to the loaded slots in order, each at its slot's colour row (nine rooms have one or two
    /// rows more or fewer than loaded slots; they are given out as far as they go). Pages are the LZSS streams of
    /// sections 21 on, one or more to a section, one to each loaded slot of nonzero width in order, put at the slot's
    /// place at the stream's own width (a 128-halfword stream in a slot marked 64 wide also covers the page beside it).
    /// The mesh draws only from the first rows and pages, so its texturing does not depend on the irregular rooms.
    /// </summary>
    public FieldVram Vram => _vram ??= LoadVram();

    private FieldVram LoadVram()
    {
        var loaded = new List<VramUpload>();
        foreach (var slot in VramSlots) if (slot.Loaded) loaded.Add(slot);
        byte[] colours = Sections[ColourSection];
        var vram = new FieldVram();
        for (int i = 0; i < Math.Min(colours.Length / 512, loaded.Count); i++) vram.Upload(0, loaded[i].ColourRow, 256, 1, colours.AsSpan(512 * i, 512));
        int section = FirstTextureSection, at = 0, slotIndex = 0;
        while (slotIndex < loaded.Count)
        {
            // A loaded slot of width 0 has a colour row and no page.
            if (loaded[slotIndex].Width == 0) { slotIndex++; continue; }
            byte[] data = Sections[section];
            if (at + 4 > data.Length || BitConverter.ToInt32(data, at) is not (0x8000 or 0x10000))
            {
                if (++section >= Sections.Count) { UnfilledSlots = loaded.Count - slotIndex; break; }
                at = 0;
                continue;
            }
            byte[] page = Lzss.Decode(data, at, out int consumed);
            at = (at + consumed + 3) & ~3;
            var slot = loaded[slotIndex++];
            int width = page.Length / 2 / slot.Height;
            if (width * slot.Height * 2 != page.Length) throw new InvalidDataException($"Field room {Index}: a {page.Length}-byte page does not fit a slot {slot.Height} high.");
            vram.Upload(slot.X, slot.Y, width, slot.Height, page);
        }
        return vram;
    }
}

/// <summary>
/// A section 1 slot: (flag, colour row y, 256, 1, x, y, width, height). <see cref="Loaded"/> is flag 0 (-1 marks an
/// unused place); the page rectangle is in video memory halfwords; <see cref="ColourRow"/> is the y of the slot's
/// 256-colour row (480 plus its index).
/// </summary>
public readonly record struct VramUpload(bool Loaded, int ColourRow, int X, int Y, int Width, int Height);

/// <summary>One room CLUT cycling animation slot (WILDARM2.EXE 0x80033788 / 0x80033BFC).</summary>
public readonly record struct RoomClutAnimation(int X, int Y, int Width, int Height, IReadOnlyList<RoomClutTrack> Tracks);

/// <summary>One palette entry's keyframe loop inside a <see cref="RoomClutAnimation"/>.</summary>
public readonly record struct RoomClutTrack(byte PaletteIndex, IReadOnlyList<RoomClutKey> Keys);

/// <summary>One keyframe of a <see cref="RoomClutTrack"/>: duration in 60 Hz frames (ticked -2 per NTSC game tick) and 15-bit RGB555 colour.</summary>
public readonly record struct RoomClutKey(byte Duration, ushort Colour);

/// <summary>
/// Section 0, the room header (0x20 bytes; 0x24 in the 20 rooms whose section 1 starts at +0x124), as 16-bit values.
/// </summary>
public sealed class FieldRoomHeader
{
    /// <summary>+0x00: 0 in 994 rooms, otherwise 1, 2, 3, 9, 14, 15 or 2048. The executable reads its low byte as the
    /// room's kind: <see cref="WorldMapKind"/> for the world map (its own ground query and walking), 15 for a room whose
    /// projection centre the variables 17 and 18 move; the other values are not established.</summary>
    public short Kind { get; }
    /// <summary>The world map's <see cref="Kind"/>.</summary>
    public const short WorldMapKind = 1;
    /// <summary>
    /// +0x08..+0x0C: a start point (x, y, z), zero in 1,051 rooms. For field 72 (T'Bok) it is exactly where the
    /// scripts enter it, (784, 0, 368); for the Withered Ruins entrance it is (280, -16, 120), beside the scripted (288, -16, 96).
    /// </summary>
    public (short X, short Y, short Z) StartPoint { get; }
    /// <summary>
    /// +0x10: 512 in 1,087 rooms (also 455, 398, 480 and 704), the range of a camera distance; whether the camera uses
    /// it is not established (the scripts set the distance with cam_set_angles).
    /// </summary>
    public short Unknown10 { get; }
    /// <summary>
    /// +0x12: 0, 2048, 1024, -1024 or -512, an angle in 4096ths of a turn: the room's north, which the Compass adds to the
    /// camera's yaw to find north on screen (0x8003BAD8). It is not the camera's yaw: footage shows the Withered Ruins
    /// entrance (2048 here) at camera yaw 0 and Lilka's house (-512 here) at yaw 512, the yaw slot 1's script sets.
    /// </summary>
    public short North { get; }
    /// <summary>+0x14: 0, or 200 in 74 rooms; not established.</summary>
    public short Unknown14 { get; }

    internal FieldRoomHeader(byte[] section)
    {
        if (section.Length < 0x20) throw new InvalidDataException("A room header is short.");
        short S(int offset) => BitConverter.ToInt16(section, offset);
        Kind = S(0);
        StartPoint = (S(8), S(10), S(12));
        Unknown10 = S(0x10);
        North = S(0x12);
        Unknown14 = S(0x14);
    }
}
