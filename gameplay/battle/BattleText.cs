// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Battle;

/// <summary>A run of battle text in one colour: 0 the window's white, 1 the highlight (the footage's yellow numbers).</summary>
public readonly record struct BattleTextRun(string Text, int Colour);

/// <summary>
/// The battle's lines in the installed WILDARM2.EXE, read by their addresses: zero-terminated text with the message
/// codes 0x11 n (colour n from here on), 0x02 (a number), 0x01 (a word) and 0x05 followed by a digit (the acting
/// character's name).
/// </summary>
/// <remarks>The addresses are the lines' places in the executable (file offsets 0xD2CC–0xDA90, the battle messages and
/// the command help); which routine prints which is not traced, so each is named by its text.</remarks>
public sealed class BattleText
{
    public const uint GotExp = 0x8001DCD6, AcquiredGella = 0x8001DCE4, AcquiredItem = 0x8001DD61, AcquiredItems = 0x8001DD73,
        AchievedLevel = 0x8001DC0E, Exhausted = 0x8001DC36, PartyExhausted = 0x8001DD0A, AllyAppeared = 0x8001DE8A, RanAway = 0x8001DBF0,
        PartyRanAway = 0x8001DBFC, FailedToEscape = 0x8001DC91, CannotEscape = 0x8001E3A3, Attack = 0x8001E2D5, Items = 0x8001E2DC, OriginalPowers = 0x8001E2E2, CustomCommand = 0x8001E2F2, Defend = 0x8001E301;
    /// <summary>The five commands' legends (the executable's table at 0x8001E0F0, the entries 1 to 5): "1Fight0: Start
    /// attacking the enemy", "1Auto0: Direct actions in battle", "1Equip0: Change weapons &amp; armor", "1Form0: Change
    /// formation" and "1Escape0: Escape from battle". The table's entries are the lines the command cross's help strip
    /// shows (0x80091F3C picks the entry by the command's code, 0 Fight, 1 Auto, 2 Equip, 3 Form, 4 Escape).</summary>
    public const uint FightLegend = 0x8001E150, AutoLegend = 0x8001E175, EquipLegend = 0x8001E198, FormLegend = 0x8001E1BA,
        EscapeLegend = 0x8001E1D5;
    /// <summary>The refusals (the same table's entries 11 and 17 to 24): the battle's command flags (the byte at
    /// gp+0x564) refuse a command with these lines (0x80091F58, 0x80091F80 and 0x80091FC8 read the flags).</summary>
    public const uint CannotRunFromThisBattle = 0x8001E2B6, TimeIsHalted = 0x8001E308, CannotChangePlaces = 0x8001E31B,
        CannotChangeEquipment = 0x8001E334, AbilitiesBlocked = 0x8001E350, CannotUseNow = 0x8001E36A,
        PowerHaltsMachines = 0x8001E37D, CannotUseBionicArm = 0x8001E3B5;
    /// <summary>The help lines the executable's command list shows for the line under the cursor (the table at
    /// 0x8001E0EC, the entries 6 to 10): "Attack: 0: Attack with normal weapon" and the rest.</summary>
    public const uint AttackHelp = 0x8001E1F4, ItemsHelp = 0x8001E21A, OriginalPowersHelp = 0x8001E23C,
        CustomCommandHelp = 0x8001E266, DefendHelp = 0x8001E28E;
    /// <summary>The defeat screen's line: an item's icon and name, " X ", and a number (the executable's defeat shows it
    /// with the Gimel Coins carried and item 47, 0x800D364C through the line pointer at 0x8001DB20).</summary>
    public const uint CoinCount = 0x8001DE2F;

    private readonly byte[] _executable;

    private BattleText(byte[] executable) => _executable = executable;

    /// <summary>The lines of the installed WILDARM2.EXE.</summary>
    public static BattleText Read(byte[] executable)
    {
        var text = new BattleText(executable);
        if (text.Raw(Attack) != "Attack" || text.Raw(Defend) != "Defend")
            throw new System.IO.InvalidDataException("WILDARM2.EXE does not hold the retail battle lines.");
        return text;
    }

    /// <summary>The line at <paramref name="address"/> as stored, codes included.</summary>
    public string Raw(uint address)
    {
        var bytes = GameExecutable.From(_executable, address);
        int end = bytes.IndexOf((byte)0);
        return Encoding.Latin1.GetString(end < 0 ? bytes[..Math.Min(bytes.Length, 256)] : bytes[..end]);
    }

    /// <summary>
    /// The line at <paramref name="address"/> in coloured runs, with <paramref name="numbers"/> for its 0x02 codes in
    /// turn, <paramref name="words"/> for its 0x01 codes, and <paramref name="name"/> for 0x05.
    /// </summary>
    public IReadOnlyList<BattleTextRun> Format(uint address, string name = "", IReadOnlyList<int>? numbers = null, IReadOnlyList<string>? words = null)
    {
        string raw = Raw(address);
        var runs = new List<BattleTextRun>();
        var run = new StringBuilder();
        int colour = 0, number = 0, word = 0;
        void Flush() { if (run.Length > 0) { runs.Add(new BattleTextRun(run.ToString(), colour)); run.Clear(); } }
        for (int i = 0; i < raw.Length; i++)
        {
            switch (raw[i])
            {
                case '\x11' when i + 1 < raw.Length:
                    Flush();
                    colour = raw[++i] - '0';
                    break;
                case '\x02':
                    run.Append(numbers != null && number < numbers.Count ? numbers[number++].ToString(CultureInfo.InvariantCulture) : "");
                    break;
                case '\x01':
                    run.Append(words != null && word < words.Count ? words[word++] : "");
                    break;
                // 0x06 n: an item's name (the words in turn); 0x07 n: its icon, which is not drawn (as in the field's
                // messages).
                case '\x06' when i + 1 < raw.Length:
                    i++;
                    run.Append(words != null && word < words.Count ? words[word++] : "");
                    break;
                case '\x07' when i + 1 < raw.Length:
                    i++;
                    break;
                case '\x05' when i + 1 < raw.Length:
                    i++;
                    run.Append(name);
                    break;
                default:
                    run.Append(raw[i]);
                    break;
            }
        }
        Flush();
        return runs;
    }
}
