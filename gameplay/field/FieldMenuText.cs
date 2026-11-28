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

    public string[] CommandNames { get; }

    private FieldMenuText(string[] commands) => CommandNames = commands;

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
        return new FieldMenuText(names);
    }
}
