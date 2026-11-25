// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The expression grammar, used by opcodes 0x08, 0x0B, 0x0C, 0x0F, 0x12 and 0x13. Expressions are prefix trees of
/// one-byte tags. Every value is a 32-bit integer; a comparison or <c>not</c> yields 1 or 0.
/// </summary>
/// <remarks>
/// <para><b>Leaves:</b> 0x10 s16 immediate; 0x11 the result register <see cref="FieldWorld.Result"/>; 0x21 the money
/// register <see cref="FieldWorld.Gella"/>; 0x15 u16 a script address, whose value is the raw u16 (scripts store text
/// addresses in variables for menus and pass data addresses to natives); 0x16 u8 an argument of the current subroutine
/// frame.</para>
/// <para><b>Argument order (0x16):</b> argument n is the n-th value pushed by 0x0F, counting from 0. Evidence: slot 66
/// +0x3A66 pushes 3072, 1647, 145, 144 and calls +0x399C, which copies args 3, 2, 1, 0 into var[1..4]; var[1] and
/// var[2] (= 144 and 145) are then passed as actor numbers to the same native routine, var[3] (= 1647) is the flag the
/// caller tested before the call, and var[4] (= 3072) is compared with values the natives return.</para>
/// <para><b>Unary:</b> 0x13 <c>var[e]</c>; 0x14 <c>flag[e]</c> (flags -1 and -2 name the running record's, <see cref="FieldWorld.FlagIndex"/>); 0x22 the party (<see cref="FieldWorld.PartyCell"/>),
/// 0x26 the items (<see cref="FieldWorld.Carries"/>), 0x28 the second roster (<see cref="FieldWorld.GroupCell"/>), 0x2A
/// the tools (<see cref="FieldWorld.HasTool"/>); 0x09 logical not; 0x12 random. 0x12 is applied only to
/// immediates (2, 6, 8) and its result is stored and then tested: slot 36 +0x1E80 stores <c>0x12(2)</c> and branches on
/// it; slot 61 +0x2029 draws <c>var[66] = 0x12(6)</c> again until it differs from var[65]. It is compiled as a uniform
/// integer 0..n-1; whether the retail range includes n is not established.</para>
/// <para><b>Binary</b> operators read their two operands in byte order; call them <c>a</c> (first) and <c>b</c>
/// (second). Assignment 0x08 likewise stores its first expression into its second. The non-commutative operators
/// compute <c>b op a</c>:</para>
/// <list type="table">
/// <item><term>0x00 b == a</term><description>3,900 uses, constants against variables, flags and cells.</description></item>
/// <item><term>0x01 b != a</term><description>slot 1 +0x3A42: cells 0..5 of bank 0x22 tested one after another against -1.</description></item>
/// <item><term>0x02 b &gt; a</term><description>slot 30 +0x29AE: var[0] = 4095, then <c>while 0x02(3072, var[0])</c> subtracts 32 from var[0];
/// slot 29 +0x2FDE: var[0] grows by 8 per frame and <c>0x02(512, var[0])</c>, then <c>0x02(960, var[0])</c> start later steps. In the slot 6 lift
/// (+0x20FC) 0x02 and 0x04 select the opposite directions between the current floor and the chosen one, and equality does nothing.</description></item>
/// <item><term>0x03 b &gt;= a</term><description>slot 3 +0x6E65: <c>0x05(3072, var[2]) and 0x03(1024, var[2])</c>, a range; 0x03 is the negation of 0x04.</description></item>
/// <item><term>0x04 b &lt; a</term><description>slot 1 +0x3BC8: <c>0x04(var[2], money)</c> leads to "You don't seem to have enough money";
/// slot 2 +0x0D81: when <c>0x04(0, var[10])</c> the script negates var[10].</description></item>
/// <item><term>0x05 b &lt;= a</term><description>slot 58 +0x3BA4: <c>0x05(365, var[11]) and 0x05(var[11], 362)</c> is the range 362..365; read as
/// <c>a &lt;= b</c> the range would be empty.</description></item>
/// <item><term>0x06 a &amp; b</term><description>combines conditions (648 uses, all in 0x0B conditions, nested in itself and in 0x07). Its
/// operands are always truth values, so bitwise and logical AND cannot be told apart; it is compiled as bitwise AND to
/// match 0x07.</description></item>
/// <item><term>0x07 a | b</term><description>bitwise OR: native arguments <c>0x07(-32768, 303)</c> set bit 15 on a number, <c>0x07(4, 0x07(2, 1))</c>
/// builds 7, <c>0x07(0x0C(16, arg0), 4)</c> packs a field; it also joins conditions.</description></item>
/// <item><term>0x08 a ^ b</term><description>slot 25 +0x4465: <c>flag[29] = 0x08(1, flag[29])</c> at a switch, after which the script
/// branches on flag[29] to show one of two states: a toggle.</description></item>
/// <item><term>0x0A b + a</term><description><c>var[1] = 0x0A(1, var[1])</c> counters; indices such as <c>var[0x0A(64, var[62])]</c>.</description></item>
/// <item><term>0x0B b - a</term><description>slot 30 +0x29CC: <c>var[0] = 0x0B(32, var[0])</c> is the decrement of the loop above;
/// slot 2 +0x0D8C: <c>var[10] = 0x0B(var[10], 0)</c> negates a negative var[10]; slot 1 +0x3C13 pays <c>money = 0x0B(var[2], money)</c>.</description></item>
/// <item><term>0x0C b * a</term><description>frame counts <c>0x0C(60, 0x0C(60, 5))</c> and <c>0x0C(10, 0x0C(60, 1))</c>; <c>0x0A(0x0C(100, var[1]), 0x0C(1000, var[0]))</c> builds a decimal number from digits.</description></item>
/// </list>
/// <para>Tags 0x0D..0x0F, 0x17..0x20, 0x23..0x25, 0x27, 0x29 and above 0x2A never occur and are rejected.</para>
/// </remarks>
public sealed partial class EventCompiler
{
    /// <summary>A compiled expression and, for an immediate, its constant value.</summary>
    private readonly record struct Operand(Func<FieldWorld, int> Evaluate, int? Constant = null);

    private const int MaximumExpressionDepth = 64;

    /// <summary>Reads one expression at the cursor.</summary>
    private Operand Expression() => Expression(0);

    private Operand Expression(int depth)
    {
        if (depth > MaximumExpressionDepth) throw Fail(EventFault.BadOperand, "the expression nests too deeply");
        int at = _pc;
        byte tag = U8();
        switch (tag)
        {
            case 0x10: { int value = S16(); return new Operand(_ => value, value); }
            case 0x11: return new Operand(static world => world.Result);
            case 0x21: return new Operand(static world => world.Gella);
            case 0x15: { int value = U16(); return new Operand(_ => value, value); }
            case 0x16: return Argument(U8());
            case 0x13: { var index = Expression(depth + 1).Evaluate; return new Operand(world => world.Variables[index(world)]); }
            case 0x14: { var index = Expression(depth + 1).Evaluate; return new Operand(world => world.FlagIndex(index(world)) is int flag ? world.Flags[flag] : 0); }
            case 0x22: case 0x26: case 0x28: case 0x2A:
            {
                var cell = Expression(depth + 1);
                if (cell.Constant is int constant && !Readable(tag, constant)) throw Fail(EventFault.BadOperand, $"cell 0x{tag:X2}[{constant}] at +0x{at:X5} is outside the modelled state");
                var index = cell.Evaluate;
                return tag switch
                {
                    0x22 => new Operand(world => world.PartyCell(index(world))),
                    0x26 => new Operand(world => world.Carries(index(world))),
                    0x28 => new Operand(world => world.GroupCell(index(world))),
                    _ => new Operand(world => world.HasTool(index(world))),
                };
            }
            case 0x09: { var value = Expression(depth + 1).Evaluate; return new Operand(world => value(world) == 0 ? 1 : 0); }
            case 0x12: { var bound = Expression(depth + 1).Evaluate; return new Operand(world => world.NextRandom(bound(world))); }
        }
        if (tag is > 0x0C or 0x09) throw Fail(EventFault.UnknownOpcode, $"unknown expression tag 0x{tag:X2} at +0x{at:X5}");
        var a = Expression(depth + 1).Evaluate;
        var b = Expression(depth + 1).Evaluate;
        return tag switch
        {
            0x00 => new Operand(world => b(world) == a(world) ? 1 : 0),
            0x01 => new Operand(world => b(world) != a(world) ? 1 : 0),
            0x02 => new Operand(world => b(world) > a(world) ? 1 : 0),
            0x03 => new Operand(world => b(world) >= a(world) ? 1 : 0),
            0x04 => new Operand(world => b(world) < a(world) ? 1 : 0),
            0x05 => new Operand(world => b(world) <= a(world) ? 1 : 0),
            0x06 => new Operand(world => a(world) & b(world)),
            0x07 => new Operand(world => a(world) | b(world)),
            0x08 => new Operand(world => a(world) ^ b(world)),
            0x0A => new Operand(world => unchecked(b(world) + a(world))),
            0x0B => new Operand(world => unchecked(b(world) - a(world))),
            0x0C => new Operand(world => unchecked(b(world) * a(world))),
            _ => throw new InvalidOperationException($"expression tag 0x{tag:X2} has no operator"),
        };
    }

    /// <summary>
    /// Reads one expression that names a storage place, for the second operand of 0x08, and returns its store: a
    /// function that stores the value and returns the store's answer, which the assignment leaves in the result
    /// register. Only <c>var[e]</c>, <c>flag[e]</c>, the result register, the money register and constant cells of
    /// banks 0x22, 0x26, 0x28 and 0x2A are assignable.
    /// </summary>
    /// <remarks>
    /// <para><b>Answers</b>, from the retail store routines the assignment calls through its store table (executable
    /// 0x800EBA74; read as the user's allowed last resort): a variable, a flag (the value as given, not 0/1) and the
    /// result register answer the value; money answers 1 when it was capped and 0 otherwise
    /// (<see cref="FieldWorld.StoreGella"/>); the bank cells are commands that answer their own result
    /// (<see cref="CommandCell"/>).</para>
    /// <para>A write to a bank cell is never a store: <c>cell26[-1] = var[0]</c> is followed by a test of the result
    /// register (slot 0 +0x0AFA), and slot 2 +0x19FD writes <c>cell22[-2]</c> = 0, 1, 2, 3, 4, 5 in a row. Every retail
    /// write names its cell with a constant; a computed cell is rejected.</para>
    /// </remarks>
    private Func<FieldWorld, int, int> Destination()
    {
        int at = _pc;
        byte tag = U8();
        switch (tag)
        {
            case 0x11: return static (world, value) => world.Result = value;
            case 0x21: return static (world, value) => world.StoreGella(value);
            case 0x13: { var index = Expression(1).Evaluate; return (world, value) => { world.Variables[index(world)] = value; return value; }; }
            case 0x14: { var index = Expression(1).Evaluate; return (world, value) => { if (world.FlagIndex(index(world)) is int flag) world.Flags[flag] = value; return value; }; }
            case 0x22: case 0x26: case 0x28: case 0x2A:
            {
                if (Expression(1).Constant is not int cell) throw Fail(EventFault.BadOperand, $"a write to bank 0x{tag:X2} names its cell with a computed index");
                return CommandCell(tag, cell);
            }
        }
        throw Fail(EventFault.BadOperand, $"expression tag 0x{tag:X2} at +0x{at:X5} is not assignable");
    }

    /// <summary>
    /// Whether a constant cell read names modelled state: the party's member lists, leader and roster sums, an item
    /// number, a roster member or a tool number. The compile-all gate checks every retail read against it.
    /// </summary>
    private static bool Readable(byte tag, int cell) => tag switch
    {
        0x22 => cell is 97 or 98 or -3 or >= 0 and < FieldWorld.Scenarios * FieldWorld.PartySize,
        0x26 => cell is >= 0 and < FieldWorld.ItemNumbers,
        0x28 => cell is >= 0 and < PartyGroup.Size,
        _ => cell is >= 0 and < FieldWorld.ToolCharacters * FieldWorld.ToolsPerCharacter,
    };

    /// <summary>Argument <paramref name="index"/> of the current subroutine's frame (leaf 0x16).</summary>
    private Operand Argument(int index)
    {
        var context = _site.Context;
        if (context == null || index >= context.ArgumentCount)
            throw Fail(EventFault.BadOperand, $"argument {index} is outside the current frame of {context?.ArgumentCount ?? 0}");
        int slot = context.ArgumentBase + index;
        return new Operand(world => world.Arguments[slot]);
    }
}
