// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Text;

namespace Wol.Games.Wild2.Field;

/// <summary>Which of the game's names a name entry writes (opcode 0x16 screen 0, var[2] bits 0..3).</summary>
public enum NameBank : byte
{
    /// <summary>A character's name (text code 05 n): var[2] = n × 16.</summary>
    Character = 0,
    /// <summary>A person's name (text code 0A n): var[2] = n × 16 + 4.</summary>
    Person = 4,
}

/// <summary>What the name entry's cursor is on.</summary>
public enum NameEntryButton : byte { Letter, Left, Right, Reset, Ok }

/// <summary>
/// The name entry screen's rules (opcode 0x16, screen 0): a prompt, the name being entered, a grid of letters and the
/// buttons ←, →, RESET and OK. The screen opens on the name as it stands, with the cursor on "A".
/// </summary>
/// <remarks>
/// <para><b>Request</b> (data, all 18 retail name entries): every script calls a slot routine that sets var[0] = 0,
/// var[1] = the prompt's script address (a pool pointer such as slot 70 +0x15AC to "Enter the name for Musketeer B."),
/// var[2] = (n &lt;&lt; 4) | bank and var[3] = 0, then runs 0x16. Bank 0 names character n: slot 70's Musketeer B is
/// 0 (Ashley), slot 24's escapee 1 (Brad), slot 1's mysterious girl 2 (Lilka), slot 3's boy in native dress 3 (Tim),
/// slot 18's one-eyed mercenary 4 (Kanon), slot 12's costumed stranger 5 (Marivel), slot 77's Guardian 7 (Lucied).
/// Bank 4 names person n: slot 23's boy hostage 5 (Tony), slot 2's puppy 7 (the dog), slot 3's innkeeper's daughter 2,
/// slot 26's man on crutches 0. var[2] = 1 is a different entry (a password or power code written to the script
/// address in var[3]: slots 2, 35, 39, 79), not handled here.</para>
/// <para><b>Screen</b> (footage, longplay 237.6 s, 1059.4 s, 1890.2 s and 3549.4 s): three windows; the prompt; for a
/// character, the face from the system pictures, then the name in a dark box with an empty cell after it; the grid
/// A–Z, a–z and 1–0 in three blocks of five columns; the buttons ←, →, RESET and OK. In each footage entry the player
/// keeps the default: the cursor starts on A and goes to OK, which is then chosen (1.77 s for Musketeer B). Start
/// moving the cursor to OK, Cross choosing, Circle removing the letter before the caret and the arrows moving the caret
/// are the screen's evident uses, not seen in the footage. The longest name is <see cref="MaxLength"/>, the cells the
/// name box holds; the name records hold 16 letters.</para>
/// </remarks>
public sealed class NameEntry
{
    /// <summary>The grid, row by row; a space is an empty cell.</summary>
    public static readonly string[] Grid =
    [
        "ABCDEabcde12345",
        "FGHIJfghij67890",
        "KLMNOklmno     ",
        "PQRSTpqrst     ",
        "UVWXYuvwxy     ",
        "Z    z         ",
    ];
    public const int Columns = 15, Rows = 6, MaxLength = 8;
    /// <summary>The buttons along the bottom, left to right.</summary>
    public static readonly NameEntryButton[] Buttons = [NameEntryButton.Left, NameEntryButton.Right, NameEntryButton.Reset, NameEntryButton.Ok];

    private readonly StringBuilder _name = new();
    private readonly string _default;

    public NameBank Bank { get; }
    public int Index { get; }
    /// <summary>The cursor: a grid cell (row 0..5, column 0..14), or row <see cref="Rows"/> for the buttons (column 0..3).</summary>
    public int Row { get; private set; }
    public int Column { get; private set; }
    /// <summary>Where the next letter goes, 0..length.</summary>
    public int Caret { get; private set; }
    /// <summary>True once OK has been chosen.</summary>
    public bool Done { get; private set; }

    public string Name => _name.ToString();

    public NameEntry(NameBank bank, int index, string current, string defaultName)
    {
        Bank = bank; Index = index; _default = defaultName;
        _name.Append(current.Length > MaxLength ? current[..MaxLength] : current);
        Caret = _name.Length;
    }

    /// <summary>The screen request var[2] encodes: (n &lt;&lt; 4) | bank, or null for another kind of entry.</summary>
    public static (NameBank Bank, int Index)? Decode(int request) => (request & 0xF) switch
    {
        0 => (NameBank.Character, request >> 4),
        4 => (NameBank.Person, request >> 4),
        _ => null,
    };

    /// <summary>The button the cursor is on.</summary>
    public NameEntryButton Selected => Row == Rows ? Buttons[Column] : NameEntryButton.Letter;

    /// <summary>Moves the cursor; it wraps within the grid's rows and columns, the button row below the grid.</summary>
    public void Move(int dx, int dy)
    {
        if (dy != 0)
        {
            int row = (Row + dy + Rows + 1) % (Rows + 1);
            if (row == Rows) Column = Math.Clamp(Column * Buttons.Length / Columns, 0, Buttons.Length - 1);
            else if (Row == Rows) Column = Math.Clamp(Column * Columns / Buttons.Length, 0, Columns - 1);
            Row = row;
        }
        if (dx != 0) Column = (Column + dx + Width) % Width;
    }

    private int Width => Row == Rows ? Buttons.Length : Columns;

    /// <summary>Start: the cursor goes to OK.</summary>
    public void ToOk() { Row = Rows; Column = Buttons.Length - 1; }

    /// <summary>Cross: writes the letter under the cursor at the caret, or presses the button.</summary>
    public void Choose()
    {
        switch (Selected)
        {
            case NameEntryButton.Letter:
                char letter = Grid[Row][Column];
                if (letter == ' ' || _name.Length >= MaxLength) return;
                _name.Insert(Caret++, letter);
                break;
            case NameEntryButton.Left: Caret = Math.Max(0, Caret - 1); break;
            case NameEntryButton.Right: Caret = Math.Min(_name.Length, Caret + 1); break;
            case NameEntryButton.Reset: _name.Clear().Append(_default); Caret = _name.Length; break;
            case NameEntryButton.Ok: if (_name.Length > 0) Done = true; break;
        }
    }

    /// <summary>Circle: removes the letter before the caret.</summary>
    public void Erase()
    {
        if (Caret == 0) return;
        _name.Remove(--Caret, 1);
    }
}
