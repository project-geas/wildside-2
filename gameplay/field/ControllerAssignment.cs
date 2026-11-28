// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// System's Controller: the buttons of the field's nine actions (Menu, Use tool, Decide, Cancel, Change character,
/// Display map, Rotate right, Rotate left, Dash; the option words 2–10). The game keeps two buttons an action at
/// 0x80122A90, a button as its pad bit + 1 (0 for none); "Restore defaults" takes the executable's masks at
/// <see cref="DefaultTable"/> (0x8007E61C), and the field reads the actions through the masks built from them (0x8007E6D8).
/// </summary>
/// <remarks>The pad bits are the console's: 0 L2, 1 R2, 2 L1, 3 R1, 4 triangle, 5 circle, 6 cross, 7 square, 8 select,
/// 11 start. The defaults: Menu triangle, Use tool square, Decide cross, Cancel circle, Change character start, Display
/// map select, Rotate right R1, Rotate left L1, Dash cross.</remarks>
public sealed class ControllerAssignment
{
    public const uint DefaultTable = 0x800EBC10;
    public const int Actions = 9, Slots = 2;
    public const int Menu = 0, UseTool = 1, Decide = 2, Cancel = 3, ChangeCharacter = 4, DisplayMap = 5, RotateRight = 6, RotateLeft = 7, Dash = 8;
    /// <summary>The pad bits a button may be (the twelve the menu offers less the d-pad).</summary>
    public static readonly int[] Buttons = [0, 1, 2, 3, 4, 5, 6, 7, 8, 11];

    private readonly byte[] _defaults;

    private ControllerAssignment(byte[] defaults) => _defaults = defaults;

    public static ControllerAssignment Read(ReadOnlySpan<byte> executable)
    {
        var defaults = new byte[Actions * Slots];
        for (int i = 0; i < defaults.Length; i++)
        {
            uint mask = BitConverter.ToUInt32(GameExecutable.At(executable, DefaultTable + 4u * (uint)i, 4));
            defaults[i] = mask == 0 ? (byte)0 : (byte)(System.Numerics.BitOperations.TrailingZeroCount(mask) + 1);
        }
        if (defaults[Decide * Slots] != 7) throw new System.IO.InvalidDataException("WILDARM2.EXE does not hold the retail button defaults.");
        return new ControllerAssignment(defaults);
    }

    /// <summary>The defaults, as the game keeps them (an action's two buttons, pad bit + 1).</summary>
    public void Restore(byte[] assignment) => _defaults.CopyTo(assignment, 0);

    /// <summary>The input action (the project's names for the pad's buttons) of pad bit <paramref name="bit"/>.</summary>
    public static string ButtonAction(int bit) => bit switch
    {
        0 => "ps_l2", 1 => "ps_r2", 2 => "ps_l1", 3 => "ps_r1", 4 => "ps_triangle", 5 => "ps_circle", 6 => "ps_cross",
        7 => "ps_square", 8 => "ps_select", 11 => "ps_start",
        _ => throw new ArgumentOutOfRangeException(nameof(bit)),
    };

    /// <summary>The input action each field action is read through: the pad button's own for all but Dash, which has
    /// its own (<c>wa2_dash</c>) as it shares its default button with Decide.</summary>
    public static string ActionName(int action) => action switch
    {
        Menu => "ps_triangle", UseTool => "ps_square", Decide => "ps_cross", Cancel => "ps_circle", ChangeCharacter => "ps_start",
        DisplayMap => "ps_select", RotateRight => "ps_r1", RotateLeft => "ps_l1", Dash => "wa2_dash",
        _ => throw new ArgumentOutOfRangeException(nameof(action)),
    };
}
