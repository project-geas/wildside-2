// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Text;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// The ARM Upgrade Shop, as a slot's script opens it: system screen 1 (opcode 0x16) with var[1] the script address of
/// its nine lines (slot 1's ARM shop calls entry 0's opener at +0x1620 with +0x4C8C): the title ("ARM Upgrade Shop"),
/// "Whose ARM …?", "What do you wanna upgrade?", "That costs n Gella. OK?", the farewell, "not enough cash", "can't
/// upgrade any more", "You don't have an ARM." and "You have no ARM users.".
/// </summary>
/// <remarks>
/// <para>Read from UTIL.OVR's shop code (the user's allowed last resort; the module at the file's start is linked at
/// <see cref="ModuleBase"/>, as its own jumps show): an upgrade of attribute <c>a</c> (1 ATP, 2 HIT, 3 BLT; see
/// <see cref="Wol.Games.Wild2.Events.PartyGroupEntry"/>) of ARM <c>r</c> at level <c>l</c> costs ten times the u16 at
/// <see cref="CostTable"/> + 54 r + 6 l + 2 (a − 1) (0x80179840); the Gella must cover it, then the ARM's upgrade
/// count and the attribute's level each rise by one (0x8009A9F0). An ARM takes nine upgrades in all.</para>
/// </remarks>
public sealed class ArmShop
{
    public const string File = "SYS/UTIL.OVR";
    public const uint ModuleBase = 0x80173800, CostTable = 0x8017C474, CostRoutine = 0x80179840;
    public const int Arms = 16, Levels = 9, Attributes = 3, MaximumUpgrades = 9, Lines = 9;
    public const int Title = 0, Whose = 1, What = 2, Costs = 3, Farewell = 4, NotEnough = 5, Maxed = 6, NoArm = 7, NoUsers = 8;

    private readonly string[] _text;
    private readonly ushort[] _costs;

    private ArmShop(string[] text, ushort[] costs) { _text = text; _costs = costs; }

    /// <summary>The cost table from the installed UTIL.OVR, checked against the routine that reads it.</summary>
    public static ushort[] ReadCosts(ReadOnlySpan<byte> util)
    {
        int routine = (int)(CostRoutine - ModuleBase), table = (int)(CostTable - ModuleBase);
        // addiu $sp,$sp,-0x20 … lui $3,0x8018; addiu $3,$3,-0x3B8C (the table).
        if (util.Length < table + 2 * Arms * Levels * Attributes
            || BinaryPrimitives.ReadUInt32LittleEndian(util[routine..]) != 0x27BDFFE0
            || BinaryPrimitives.ReadUInt32LittleEndian(util[(routine + 0x24)..]) != 0x3C038018
            || BinaryPrimitives.ReadUInt32LittleEndian(util[(routine + 0x28)..]) != 0x2463C474)
            throw new System.IO.InvalidDataException("UTIL.OVR does not hold the retail ARM upgrade costs.");
        var costs = new ushort[Arms * Levels * Attributes];
        for (int i = 0; i < costs.Length; i++) costs[i] = BinaryPrimitives.ReadUInt16LittleEndian(util[(table + 2 * i)..]);
        return costs;
    }

    /// <summary>Reads the shop's lines from <paramref name="slot"/>'s image (loaded at <paramref name="slotBase"/>).</summary>
    public static ArmShop Read(ReadOnlySpan<byte> slot, uint slotBase, int linesOffset, ushort[] costs)
    {
        var text = new string[Lines];
        for (int i = 0; i < Lines; i++)
        {
            int at = (int)(BinaryPrimitives.ReadUInt32LittleEndian(slot[(linesOffset + 4 * i)..]) - slotBase);
            if (at < 0 || at >= slot.Length) throw new System.IO.InvalidDataException($"ARM shop line {i} points outside the slot.");
            int end = slot[at..].IndexOf((byte)0);
            text[i] = Encoding.Latin1.GetString(slot.Slice(at, end < 0 ? 0 : end));
        }
        return new ArmShop(text, costs);
    }

    /// <summary>What raising <paramref name="attribute"/> (1–3) of ARM <paramref name="record"/> from
    /// <paramref name="level"/> costs; -1 past the last level.</summary>
    public int Cost(int record, int attribute, int level)
    {
        if ((uint)record >= Arms || attribute is < 1 or > Attributes) throw new ArgumentOutOfRangeException(nameof(record));
        return (uint)level < Levels ? 10 * _costs[(record * Levels + level) * Attributes + attribute - 1] : -1;
    }

    /// <summary>A line with its number code (0x02) filled and the window's leading code removed.</summary>
    public string Line(int line, int number = 0)
    {
        var text = new StringBuilder();
        foreach (char c in _text[line])
        {
            if (c == '\x02') text.Append(number.ToString(System.Globalization.CultureInfo.InvariantCulture));
            else if (c >= ' ' && !(text.Length == 0 && c == '@')) text.Append(c);
        }
        return text.ToString();
    }
}
