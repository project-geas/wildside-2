// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Battle;

/// <summary>One battle action's record: the formula that resolves it, its power and its elements (+0x0D, a bit set: Flame 4,
/// Freeze 0x20, the plain Attack none; <see cref="BattleElements"/>).</summary>
public readonly record struct BattleAction(int Id, int Formula, int Power, int Elements = 0);

/// <summary>
/// The battle actions in the installed WILDARM2.EXE: records of <see cref="RecordSize"/> bytes at
/// <see cref="TableAddress"/>, an action's id indexing them. Byte +0x0B is the formula (an index into the executable's
/// 137 formula routines) and byte +0x0C the power, which the resolver multiplies by 10.
/// </summary>
/// <remarks>Established from the executable's code (the user's allowed last resort): the action resolver 0x800AAA28 reads
/// both bytes and calls the formula through the table at 0x800EC528. Action 0, the plain Attack, is formula 30 with
/// power 2 (<see cref="Attack"/>). The table's length is not established, so records are read on demand.</remarks>
public sealed class BattleActions
{
    public const uint TableAddress = 0x80020304;
    public const int RecordSize = 20;
    /// <summary>The plain Attack's id, and the formula it uses (damage from ATP against DFP).</summary>
    public const int Attack = 0, PhysicalFormula = 30;

    private readonly byte[] _executable;

    private BattleActions(byte[] executable) => _executable = executable;

    /// <summary>The actions of the installed WILDARM2.EXE.</summary>
    public static BattleActions Read(byte[] executable)
    {
        var actions = new BattleActions(executable);
        if (actions[Attack] is not { Formula: PhysicalFormula, Power: 2 })
            throw new System.IO.InvalidDataException("WILDARM2.EXE's battle action table does not hold the retail Attack.");
        return actions;
    }

    /// <summary>Action <paramref name="id"/>.</summary>
    public BattleAction this[int id]
    {
        get
        {
            if (id < 0) throw new ArgumentOutOfRangeException(nameof(id), $"There is no battle action {id}.");
            var record = GameExecutable.At(_executable, TableAddress + (uint)(id * RecordSize), RecordSize);
            return new BattleAction(id, record[0x0B], record[0x0C], record[0x0D]);
        }
    }
}
