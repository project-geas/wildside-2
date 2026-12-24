// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using System.Linq;

namespace Wol.Games.Wild2.Battle;

/// <summary>
/// One enemy formation of <see cref="FormationTable"/>: the enemies a battle starts with, as two kinds of enemy (a
/// battle unit id and a count each) and the formation's level.
/// </summary>
/// <param name="Number">The formation's number (the operand of opcode 0x1E, the entries of a room's encounter table).</param>
/// <param name="Level">Bits 47–38: compared with the party's mean level when an encounter starts (see
/// <see cref="Field.EncounterState"/>): 10 in the Withered Ruins' formations 50–54 (20 in 55), 10..990 over the table.</param>
/// <param name="First">Bits 37–29: the first kind's battle unit id. Ids start at 12 (the bestiary test of the
/// executable takes id − 12); 12 with a count of 0 is the empty second kind.</param>
/// <param name="Second">Bits 28–20: the second kind's battle unit id.</param>
/// <param name="FirstCount">Bits 5–3: how many of the first kind (1..3 in the data).</param>
/// <param name="SecondCount">Bits 2–0: how many of the second kind (0..3).</param>
/// <param name="Layout">Byte 4: not established; it goes with the number of enemies (one: 0, 11 or 45; two: 1, 2 or
/// 15; three: 5 or 24; four: 39, 42 or 43, most often), so it reads as the enemies' arrangement.</param>
/// <param name="Low">Bits 19–16 (the low nibble of byte 3): the battle camera's preset (<see cref="CameraOf"/>).</param>
/// <param name="Top">Bits 7–6 of byte 5: not established (1 in formations 131, 132 and 664, otherwise 0).</param>
/// <remarks>
/// Established from the executable's formation loader (0x800747B0, read as the user's allowed last resort), which
/// unpacks a 6-byte record into the battle setup block at 0x8011A690: the record number at +0, the two ids at +2 and +4,
/// the counts at +6 and +7, byte 4 at +0xB, the low nibble of byte 3 at +0xD and the top bits of byte 5 at +0xC. The
/// records are big-endian bit fields; the field names above count bits from the first byte's top (bit 47).
/// The level's use is the loader's own: it compares the party's mean of (level + 1) × 10 with level + 10.
/// The data agrees: formations 70 and 71 differ only in the count (1 and 2 of unit 410); the 697 records that are not
/// empty have 1..3 of the first kind and 0..3 of the second, and 692 of them name unit 12 as the second kind exactly
/// when its count is 0.
/// </remarks>
public readonly record struct EnemyFormation(int Number, int Level, int First, int FirstCount, int Second, int SecondCount,
    int Layout, int Low, int Top)
{
    /// <summary>The first battle unit id of an enemy; lower ids are not enemies (see <see cref="First"/>).</summary>
    public const int FirstEnemyId = 12;

    /// <summary>The enemies, kind by kind, without the empty second kind.</summary>
    public (int Unit, int Count)[] Enemies => SecondCount > 0 ? [(First, FirstCount), (Second, SecondCount)] : [(First, FirstCount)];

    /// <summary>Whether the record holds no enemy (records 0, 656, 659, 668, 669, 680, 703 and 704).</summary>
    public bool Empty => FirstCount == 0 && SecondCount == 0;

    /// <summary>Unpacks a 6-byte record (see the remarks).</summary>
    public static EnemyFormation Decode(int number, ReadOnlySpan<byte> record) => new(number,
        record[0] << 2 | record[1] >> 6,
        (record[1] & 0x3F) << 3 | record[2] >> 5,
        (record[5] >> 3) & 7,
        (record[2] & 0x1F) << 4 | record[3] >> 4,
        record[5] & 7,
        record[4],
        record[3] & 0x0F,
        record[5] >> 6);

    /// <summary>The arrangements' table (0x8002787C): 24 bytes an arrangement, twelve places as (x, z) signed bytes × 10.
    /// The battle's setup copies the arrangement <see cref="Layout"/> names (0x800ADFD0, variant 0) and stands each
    /// fighter at its place (0x800AE050). Places 0–5 are the party's (a lone member at 0, two at 1 and 2, three at 3–5,
    /// 0x800AE178), places 6 on the enemies', in order (0x800AE23C).</summary>
    public const uint PlacesTable = 0x8002787C;
    public const int Places = 12, FirstEnemyPlace = 6;

    /// <summary>The places of arrangement <paramref name="layout"/>, from the installed executable.</summary>
    public static (int X, int Z)[] PlacesOf(System.ReadOnlySpan<byte> executable, int layout)
    {
        var bytes = Wol.Games.Wild2.Installation.GameExecutable.At(executable, PlacesTable + 24u * (uint)layout, 24);
        var places = new (int X, int Z)[Places];
        for (int i = 0; i < Places; i++) places[i] = ((sbyte)bytes[2 * i] * 10, (sbyte)bytes[2 * i + 1] * 10);
        return places;
    }

    /// <summary>The battle cameras' presets (0x800ED1FC): ten bytes each, the distance, the eye's height, a yaw, a radius
    /// and the focus height (s16 each).</summary>
    public const uint CameraPresets = 0x800ED1FC;

    /// <summary>
    /// The battle's overview camera, as camera routine 5 sets it (0x800C2C10) from preset <paramref name="preset"/> (the
    /// formation's <see cref="Low"/>): the distance, taken unchanged unless the arrangement is under 11 and the preset
    /// is not under 5, and divided by 3 then (0x800C2C84..0x800C2CD4); a = yaw + 2048; the focus (sin a × radius, focus
    /// height, radius + cos a × radius) and the eye (focus.x + sin yaw × distance, height, focus.z + cos yaw × distance),
    /// sines in 4096ths (0x800DBE70 sine, 0x800DBF40 cosine).
    /// </summary>
    /// <remarks>
    /// Established from the executable's routine 5 (the user's allowed last resort): the camera's own record holds the
    /// distance, the angle, the radius and the focus height, and the routine takes the angle plus 2048 as a modulo of
    /// 4096 ("addiu $v1, $s1, 0x800" and the division at 0x800C2D64) for the focus (the sine at 0x800C2DB0 and the
    /// cosine at 0x800C2DD4) and the angle itself for the eye (the sine at 0x800C2DFC and the cosine at 0x800C2E28).
    /// The preset's words are the distance at +0, the eye's height at +2, the angle at +4, the radius at +6 and the
    /// focus height at +8. The distance is the preset's word at +0, divided by 3 only when the arrangement (the setup's
    /// +0xB) is under 11 and the preset (the setup's +0xD) is not under 5: the routine tests the arrangement
    /// ("lbu $v0, 0xb($s1)" and "sltiu $v0, $v0, 0xb" at 0x800C2C84 and 0x800C2C8C) and jumps over the division
    /// when it is not under 11 ("bne $v0, $zero, 0x800C2CAC" at 0x800C2C90), so the preset is not even read then;
    /// only when the arrangement is under 11 does it test the preset ("lbu $v0, 0xd($s1)" and "sltiu $v0, $v0, 5" at
    /// 0x800C2C98 and 0x800C2CA0) and take the division by 3 (the constant 0x55555556) when the preset is not under 5
    /// ("bne $v0, $zero, 0x800C2CB8" at 0x800C2CA4).
    /// <para>The footage confirms it: the Kalivos's formation 1 has the arrangement 11 and the preset 6, so the retail
    /// leaves the distance undivided (816) and the eye stands at (122,-50,804), which puts the Kalivos at the screen's
    /// column 144 and Ashley at 200 (the footage's 139 and 191); dividing by three gives the eye at (27,-50,268), which
    /// puts the party behind the camera and the Kalivos at the column 128.
    /// </remarks>
    public static ((int X, int Y, int Z) Eye, (int X, int Y, int Z) Focus) CameraOf(System.ReadOnlySpan<byte> executable, int preset, int layout)
    {
        var bytes = Wol.Games.Wild2.Installation.GameExecutable.At(executable, CameraPresets + 10u * (uint)preset, 10).ToArray();
        short S(int k) => System.BitConverter.ToInt16(bytes, 2 * k);
        int distance = S(0), height = S(1), yaw = S(2), radius = S(3), focusHeight = S(4);
        if (layout < 11 && preset >= 5) distance /= 3;
        static int Sin(int angle) => (int)System.Math.Round(System.Math.Sin(angle * System.Math.Tau / 4096) * 4096);
        static int Cos(int angle) => (int)System.Math.Round(System.Math.Cos(angle * System.Math.Tau / 4096) * 4096);
        int a = (yaw + 0x800) & 0xFFF;
        var focus = (Sin(a) * radius >> 12, focusHeight, (Cos(a) * radius >> 12) + radius);
        var eye = (focus.Item1 + (Sin(yaw) * distance >> 12), height, focus.Item3 + (Cos(yaw) * distance >> 12));
        return (eye, focus);
    }

    /// <summary>The party's places for <paramref name="members"/> members.</summary>
    public static int[] PartyPlaces(int members) => members switch { 1 => [0], 2 => [1, 2], _ => [3, 4, 5] };
}

/// <summary>
/// WILDARM2.EXE's enemy formation table: <see cref="Count"/> records of 6 bytes at <see cref="TableAddress"/>
/// (<see cref="EnemyFormation"/>). Opcode 0x1E names a record, and so do the encounter tables of the field rooms
/// (<see cref="Field.EncounterTable"/>). This is the one reader of the table.
/// </summary>
/// <remarks>
/// The address is the formation loader's (0x800747B0 indexes it with number × 6). The count is the data's: record 705
/// on are the executable's pointers (0x80025C14, 0x80025DF4, …) and then place names; records 0..704 decode as
/// formations (record 0 and seven others are empty). The largest number the retail data names is 621 (a room's
/// encounter table); scripts name 1..608.
/// </remarks>
public sealed class FormationTable
{
    public const uint TableAddress = 0x80024B8C;
    public const int Count = 705, RecordSize = 6;

    private readonly EnemyFormation[] _formations;

    private FormationTable(EnemyFormation[] formations) => _formations = formations;

    /// <summary>Formation <paramref name="number"/>.</summary>
    public EnemyFormation this[int number] => number >= 0 && number < Count ? _formations[number]
        : throw new ArgumentOutOfRangeException(nameof(number), $"There is no enemy formation {number} (the table has 0..{Count - 1}).");

    /// <summary>Reads the table from the installed WILDARM2.EXE.</summary>
    public static FormationTable Read(ReadOnlySpan<byte> executable)
    {
        var table = Installation.GameExecutable.At(executable, TableAddress, Count * RecordSize);
        var formations = new EnemyFormation[Count];
        for (int i = 0; i < Count; i++) formations[i] = EnemyFormation.Decode(i, table.Slice(i * RecordSize, RecordSize));
        if (!formations[0].Empty || formations.Skip(1).Count(formation => !formation.Empty) != Count - 8)
            throw new InvalidDataException("WILDARM2.EXE's enemy formation table does not hold the retail formations.");
        return new FormationTable(formations);
    }
}
