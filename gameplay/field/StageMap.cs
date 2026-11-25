// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// STG/STGMAP.BIN and the field table that indexes it: its numbered entries are the field rooms and the field's sound
/// images (<see cref="Sound.SoundImage"/>), and this is their one reader. A <b>field</b> number (the second operand of event opcode
/// 0x0D, field.enter) selects a span of STGMAP.BIN through a table of 16-bit offsets in units of 4096 bytes in
/// EXE/WILDARM2.EXE at <see cref="TableAddress"/>: field <c>f</c> is the bytes from <c>table[f] * 4096</c> to
/// <c>table[f + 1] * 4096</c> (the last field runs to the end of the file), and the table ends where its values stop
/// rising. The retail table has 1,483 values, so 1,483 fields; 1,179 of them are field rooms (<see cref="IsRoom"/>), the rest
/// are blobs loaded elsewhere in memory (their first word points at 0x801A8020 or 0x80198020), which are not rooms:
/// the field's sound images, among others.
/// </summary>
/// <remarks>
/// Evidence. The EXE's file loader reads STGMAP spans at <c>table[f] &lt;&lt; 12</c> with length
/// <c>(table[f + 1] - table[f]) &lt;&lt; 12</c> (read from its code, the user's allowed last resort, after a search of
/// the data for sector tables found none). The data agrees: every room that begins with the room marker starts at a
/// table value, and the field numbers scripts enter fit their rooms: slot 70 enters field 7 (the Withered Ruins
/// entrance, the area banner's room) at (288, -16, 96); slot 0's debug menu and slot 2 enter field 72 (the T'Bok
/// exterior) at (784, 0, 368), which is that room's own start point (<see cref="FieldRoomHeader.StartPoint"/>), and
/// slot 2 enters field 77, the stable. The numbers the event scripts give opcode 0x22 and the music natives (1, 2, 8,
/// 9, 38, 262, 263, 469–471, 537, …) all land on sound images.
/// </remarks>
public sealed class StageMap : IDisposable
{
    public const string File = "STG/STGMAP.BIN", ExecutableFile = "EXE/WILDARM2.EXE";
    /// <summary>Where the field table lies in the running executable.</summary>
    public const uint TableAddress = 0x80026268;
    public const int Unit = 4096;

    private readonly FileStream _file;
    /// <summary>Each field's first unit, then the file's end.</summary>
    private readonly int[] _bounds;

    /// <summary>The number of fields the table describes.</summary>
    public int Count => _bounds.Length - 1;

    /// <summary>Opens the installed STGMAP.BIN with the field table read from the installed WILDARM2.EXE.</summary>
    public StageMap(string stageMapPath, ReadOnlySpan<byte> executable)
    {
        ushort[] table = ReadTable(executable);
        _file = new FileStream(stageMapPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (_file.Length % Unit != 0 || _file.Length / Unit <= table[^1])
        {
            _file.Dispose();
            throw new InvalidDataException("The field table does not fit STGMAP.BIN.");
        }
        _bounds = new int[table.Length + 1];
        for (int i = 0; i < table.Length; i++) _bounds[i] = table[i];
        _bounds[^1] = (int)(_file.Length / Unit);
    }

    /// <summary>Opens the field data of a disc folder of the installation (for example <c>root/disc1</c>).</summary>
    public static StageMap Open(string discFolder) =>
        new(Path.Combine(discFolder, File), System.IO.File.ReadAllBytes(Path.Combine(discFolder, ExecutableFile)));

    private static ushort[] ReadTable(ReadOnlySpan<byte> exe)
    {
        // A PS-X EXE: a 0x800-byte header whose word at 0x18 is the load address of what follows.
        if (exe.Length < 0x800 || !exe[..8].SequenceEqual("PS-X EXE"u8)) throw new InvalidDataException("WILDARM2.EXE is not an executable.");
        long offset = TableAddress - BitConverter.ToUInt32(exe.Slice(0x18, 4)) + 0x800;
        if (offset < 0x800 || offset >= exe.Length) throw new InvalidDataException("The field table lies outside WILDARM2.EXE.");
        int count = 1;
        while (offset + 2 * (count + 1) <= exe.Length && Value(exe, offset, count) >= Value(exe, offset, count - 1)) count++;
        var table = new ushort[count];
        for (int i = 0; i < count; i++) table[i] = Value(exe, offset, i);
        if (count < 2) throw new InvalidDataException("The field table is empty.");
        return table;
    }

    private static ushort Value(ReadOnlySpan<byte> exe, long offset, int index) => BitConverter.ToUInt16(exe.Slice((int)offset + 2 * index, 2));

    /// <summary>The bytes of field <paramref name="field"/>.</summary>
    public byte[] Read(int field)
    {
        if (field < 0 || field >= Count) throw new ArgumentOutOfRangeException(nameof(field), $"There is no field {field}.");
        var bytes = new byte[(_bounds[field + 1] - _bounds[field]) * Unit];
        lock (_file)
        {
            _file.Position = (long)_bounds[field] * Unit;
            _file.ReadExactly(bytes);
        }
        return bytes;
    }

    /// <summary>Whether field <paramref name="field"/> is a field room (it starts with the room marker).</summary>
    public bool IsRoom(int field)
    {
        if (field < 0 || field >= Count || _bounds[field + 1] == _bounds[field]) return false;
        Span<byte> head = stackalloc byte[8];
        lock (_file)
        {
            _file.Position = (long)_bounds[field] * Unit;
            _file.ReadExactly(head);
        }
        return FieldRoom.HasMarker(head);
    }

    /// <summary>Decodes field room <paramref name="field"/>.</summary>
    public FieldRoom Room(int field) => FieldRoom.Decode(field, Read(field));

    public void Dispose() => _file.Dispose();
}
