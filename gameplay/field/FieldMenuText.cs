// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Text;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// The field menu's words in the installed WILDARM2.EXE: the eight commands (Items, Equip, Auto, Status, Form, Call,
/// Album, System) through the pointer table at <see cref="CommandTable"/>. Established by data inspection: the table's
/// first eight words point at those names in that order, followed by the movie names.
/// </summary>
public sealed class FieldMenuText
{
    public const uint CommandTable = 0x80018A68;
    public const int Commands = 8;
    /// <summary>The Items command's place in the list.</summary>
    public const int ItemsCommand = 0;

    /// <summary>The equipment slots' names (Weapon, Gear, Body, Head, Guard), the stats' (STR … LCK) and the status
    /// labels (LV, HP, FP, EXP, NXT, "/", Gella, Continue, BLT), through the pointer tables at <see cref="SlotTable"/>,
    /// <see cref="StatTable"/> and <see cref="LabelTable"/>; the Items words None and "Cannot remove" (length-prefixed).</summary>
    public const uint SlotTable = 0x8001869C, StatTable = 0x800186B4, LabelTable = 0x80018728, NonePointer = 0x80018B88, CannotRemoveText = 0x80018BA8;
    /// <summary>The Luck stat's grades: the table after the stat names, ten words at 0x800186FC.</summary>
    public const uint GradeTable = 0x800186FC;
    /// <summary>The Auto screen's style names (the executable's own table at 0x80024494): "Manual", "Normal" and, for
    /// each of the eight characters, his own.</summary>
    public const uint AutoStyleTable = 0x80024494;
    /// <summary>How many style names the table holds: the two common ones and the eight characters' own.</summary>
    public const int AutoStyleCount = 10;
    public const int GradeCount = 10;
    // The Equip screen's second bar holds the two commands "Equip" and "Optimize" (the table at 0x80018B80, the
    // fourth and third entries are the None and "Cannot remove" words).
    public const uint OptimizePointer = 0x80018B84;
    // The retail's slot table holds six names, the sixth being "Tools"; the Equip screen's cursor keeps among the
    // first five (the shared list engine's bounds, 0x80081488), so the sixth entry cannot be reached and the five
    // equipment slots are the ones read here.
    public const int Slots = 5, Stats = 9, Labels = 9;
    /// <summary>The sixth name of the slot table, "Tools": the word the main menu's middle cell shows (the executable
    /// writes it at the cell's +24, six below the cell's top, 0x8008E518).</summary>
    public string Tools { get; private init; } = "";
    public const int SlotTableNames = 6;
    /// <summary>The labels' places: LV, HP, FP, EXP, NXT, the HP's "/", Gella, Continue, BLT.</summary>
    public const int Lv = 0, Hp = 1, Fp = 2, Exp = 3, Next = 4, Gella = 6, Continue = 7, Bullets = 8;
    /// <summary>The commands by their word: Equip, Auto, Status, Form, Call, Album, System.</summary>
    public const int EquipCommand = 1, AutoCommand = 2, StatusCommand = 3, FormCommand = 4, CallCommand = 5, AlbumCommand = 6, SystemCommand = 7;
    /// <summary>The menu shows Call only once flag <see cref="CallFlag"/> is set and Album once <see cref="AlbumFlag"/>
    /// is (0x8008D6D0); a hidden command keeps its blank row and the cursor passes over it.</summary>
    public const int CallFlag = 1000, AlbumFlag = 1001;
    /// <summary>The commands' order on screen (word numbers) at <see cref="OrderTable"/>: Items, Equip, Auto, Form,
    /// Status, Call, Album, System (0x8008E334 draws through it).</summary>
    public byte[] CommandOrder { get; private init; } = [];
    public const uint OrderTable = 0x800EBF94;
    /// <summary>The System command's twelve items (Controller, Sound, Compass, MotionView, CursorLocation,
    /// BattleCommand, ScreenLocation, Screensaver, WindowDesign, IconDesign, BattleEncounter, Load) through the pointer
    /// table at <see cref="SystemTable"/> (MENU.OVR's System screen reads it, 0x8018AE30).</summary>
    public string[] SystemItems { get; private init; } = [];
    public const uint SystemTable = 0x80018C28;
    public const int SystemItemCount = 12, LoadItem = 11;
    /// <summary>The System items' words through the pointer table at <see cref="OptionTable"/> (whose first word points
    /// at itself): Assignment, the buttons' actions, Stereo, Monaural, Yes, No, Return, Remember, Neutral, Fixed, ….</summary>
    public string[] OptionWords { get; private init; } = [];
    public const uint OptionTable = 0x80018CE4;
    public const int OptionWordCount = 54;
    /// <summary>ScreenLocation's place among the System items and its four help words (" - Adjust position",
    /// " - Restore default", " - Save and quit", " - Cancel").</summary>
    public const int ScreenLocationItem = 6, AdjustWord = 43;
    /// <summary>Controller: its place among the System items; the actions' words (Menu … Dash) from
    /// <see cref="ActionWord"/>, then Restore defaults, Start over, Save and quit, Cancel.</summary>
    public const int ControllerItem = 0, ActionWord = 3, RestoreWord = 12, SaveQuitWord = 14, CancelWord = 15;
    /// <summary>WindowDesign: its place among the System items; its choices' words (Custom, Type A–D) from
    /// <see cref="DesignWord"/>, the corners' (UL, UR, LL, LR) from <see cref="CornerWord"/>, the colours' (R, G, B) from
    /// <see cref="ColourWord"/>.</summary>
    public const int WindowDesignItem = 8, DesignWord = 35, CornerWord = 47, ColourWord = 51;
    /// <summary>IconDesign: its place among the System items; its choices are Type A–D (<see cref="DesignWord"/> + 1 …).</summary>
    public const int IconDesignItem = 9;
    /// <summary>Screensaver: its place among the System items; its two rows' words (Setting, Time) from
    /// <see cref="ScreensaverRowWord"/>; its choices (No, Yes) from <see cref="ScreensaverWord"/> (MENU.OVR 0x80189C1C: two
    /// words; the words "Screensaver 2" to "6" after them are not offered).</summary>
    public const int ScreensaverItem = 7, ScreensaverRowWord = 33, ScreensaverWord = 22, ScreensaverChoices = 2;

    /// <summary>
    /// The System items that choose between two words (MENU.OVR 0x80189B00 …): the setting's place in
    /// <c>FieldWorld.Settings</c>, its first word in <see cref="OptionWords"/> and whether the byte is stored inverted.
    /// Sound (Stereo, Monaural), Compass and MotionView (Yes, No), CursorLocation (Return, Remember), BattleCommand
    /// (Neutral, Fixed), BattleEncounter (cancels battle, starts battle).
    /// </summary>
    public static (int Setting, int FirstWord, bool Inverted)? Toggle(int item) => item switch
    {
        1 => (0, 19, false),
        2 => (3, 21, false),
        3 => (1, 21, true),
        4 => (2, 29, false),
        5 => (7, 31, false),
        10 => (0x23, 41, false),
        _ => null,
    };

    public string[] CommandNames { get; }
    public string[] SlotNames { get; private init; } = [];
    public string[] StatNames { get; private init; } = [];
    /// <summary>The Luck stat's grades (the executable's table at <see cref="GradeTable"/>, which follows the stat
    /// names): WORST, BAD, NORMAL, GOOD, BEST and then the letters A to E.</summary>
    public string[] LockGrades { get; private init; } = [];
    public string[] LabelNames { get; private init; } = [];
    public string None { get; private init; } = "";
    /// <summary>The Equip screen's second command, "Optimize" (the pointer at 0x80018B84).</summary>
    public string Optimize { get; private init; } = "";
    /// <summary>The item screen's three commands ("Use", "Reorder", "Organize") and the three kinds the Organize
    /// command offers ("Commonly-Used Items", "Event Items", "Equipped Items"), through one pointer table of six
    /// words at <see cref="ItemTable"/> (0x80018B18): the commands first, the kinds after them. The executable's
    /// item screen reads the three commands at 0x8008C110 and the three kinds at 0x8008C798.</summary>
    public string[] ItemCommands { get; private init; } = [];
    public string[] ItemCategories { get; private init; } = [];
    /// <summary>The pointer table of the item screen's words: three commands, then three kinds.</summary>
    public const uint ItemTable = 0x80018B18;
    public const uint ItemCommandTable = ItemTable;
    public const uint ItemCategoryTable = ItemTable + 12;
    public const int ItemCommandCount = 3, ItemCategoryCount = 3;
    /// <summary>The kinds, in the executable's order: the commonly used, the event and the equipped items.</summary>
    public const int CommonItems = 0, EventItems = 1, EquippedItems = 2;
    /// <summary>The shops' words through the pointer table at <see cref="ShopTable"/>: Buy, Sell, Gella, No. items,
    /// No. owned (UTIL.OVR's shop reads it).</summary>
    public string[] ShopWords { get; private init; } = [];
    public const uint ShopTable = 0x8001E804;
    public const int Buy = 0, Sell = 1, ShopGella = 2, NumberOfItems = 3, NumberOwned = 4, ShopWordCount = 5;
    public string CannotRemove { get; private init; } = "";
    /// <summary>The ARM shop's words through the pointer table at <see cref="ArmTable"/>: Gella, Cost, LV, ATP, HIT,
    /// BLT (length-prefixed; UTIL.OVR's ARM shop reads it).</summary>
    public string[] ArmWords { get; private init; } = [];
    public const uint ArmTable = 0x8001E6A4;
    /// <summary>The status words through the pointer table at <see cref="SkillWordTable"/>: PS points, Required,
    /// Force abilities, Name, Custom command, Auto Battle on, Auto Battle off, Acknowledge, Attack, Item, Original powers
    /// (UTIL.OVR's skill shop and the menu's Auto read it).</summary>
    public string[] SkillWords { get; private init; } = [];
    /// <summary>The Auto screen's style names: "Manual", "Normal" and each character's own.</summary>
    public string[] AutoStyleNames { get; private init; } = [];
    public const uint SkillWordTable = 0x8001876C;
    /// <summary>Form's words through the pointer table at <see cref="FormTable"/>: Change Places, Change Party, Forward,
    /// Back, &lt;You can move here&gt; (length-prefixed; the menu's Form reads them).</summary>
    public string[] FormWords { get; private init; } = [];
    public const uint FormTable = 0x80018BCC;
    public const int ChangePlaces = 0, ChangeParty = 1, Forward = 2, Back = 3, MoveHere = 4, FormWordCount = 5;
    public const int PsPoints = 0, Required = 1, ForceAbilities = 2, CustomCommand = 4, AutoOn = 5, AutoOff = 6, AttackWord = 8, OriginalPowers = 10, SkillWordCount = 11;
    public const int ArmGella = 0, ArmCost = 1, ArmLevel = 2, ArmAttack = 3, ArmHit = 4, ArmBullets = 5, ArmWordCount = 6;

    private FieldMenuText(string[] commands) => CommandNames = commands;

    private static string Text(ReadOnlySpan<byte> executable, uint address)
    {
        var bytes = GameExecutable.From(executable, address);
        int end = bytes.IndexOf((byte)0);
        var text = end < 0 ? bytes : bytes[..end];
        // The Items words begin with their length.
        if (text.Length > 0 && text[0] < 0x20) text = text[1..];
        return Encoding.ASCII.GetString(text);
    }

    private static string[] Table(ReadOnlySpan<byte> executable, uint table, int count)
    {
        var names = new string[count];
        for (int i = 0; i < count; i++) names[i] = Text(executable, BitConverter.ToUInt32(GameExecutable.At(executable, table + 4u * (uint)i, 4)));
        return names;
    }

    public static FieldMenuText Read(ReadOnlySpan<byte> executable)
    {
        var names = new string[Commands];
        for (int i = 0; i < Commands; i++)
        {
            uint address = BitConverter.ToUInt32(GameExecutable.At(executable, CommandTable + 4u * (uint)i, 4));
            var bytes = GameExecutable.From(executable, address);
            int end = bytes.IndexOf((byte)0);
            names[i] = Encoding.ASCII.GetString(end < 0 ? bytes : bytes[..end]);
        }
        if (names[ItemsCommand] != "Items") throw new System.IO.InvalidDataException("WILDARM2.EXE does not hold the retail field menu.");
        return new FieldMenuText(names)
        {
            CommandOrder = GameExecutable.At(executable, OrderTable, Commands).ToArray(),
            SlotNames = Table(executable, SlotTable, Slots), StatNames = Table(executable, StatTable, Stats), LabelNames = Table(executable, LabelTable, Labels),
            AutoStyleNames = Table(executable, AutoStyleTable, AutoStyleCount),
            LockGrades = Table(executable, GradeTable, GradeCount),
            Tools = Table(executable, SlotTable, SlotTableNames)[SlotTableNames - 1],
            ShopWords = Table(executable, ShopTable, ShopWordCount), ArmWords = Table(executable, ArmTable, ArmWordCount), SkillWords = Table(executable, SkillWordTable, SkillWordCount), FormWords = Table(executable, FormTable, FormWordCount), SystemItems = Table(executable, SystemTable, SystemItemCount), OptionWords = Table(executable, OptionTable, OptionWordCount),
            None = Text(executable, BitConverter.ToUInt32(GameExecutable.At(executable, NonePointer, 4))), CannotRemove = Text(executable, CannotRemoveText),
            Optimize = Text(executable, BitConverter.ToUInt32(GameExecutable.At(executable, OptimizePointer, 4))),
            ItemCommands = Table(executable, ItemCommandTable, ItemCommandCount),
            ItemCategories = Table(executable, ItemCategoryTable, ItemCategoryCount),
        };
    }
}
