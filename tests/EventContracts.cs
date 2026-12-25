// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Installation;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Headless checks of the event compiler. Synthetic bytecode (written here, no disc bytes) covers every control-flow
/// rule, every expression tag and every rejection; the compiled programs run on the engine's flow runtime. Then the
/// compile-all gate compiles every entry of every slot of the installed STGEVT.BIN (<c>--install-root=</c>) and fails on
/// any unknown or undecodable instruction, reporting the opcodes that are decoded but not implemented and the native
/// routines that are unresolved.
/// </summary>
public partial class EventContracts : Node
{
    public override void _Ready()
    {
        try
        {
            int checks = Synthetic();
            GD.Print($"EVENT_CONTRACTS_SYNTHETIC_OK: {checks} checks");
            var content = GetNode<RetailContent>("/root/RetailContent");
            if (!content.Installed) throw new InvalidOperationException("the compile-all gate needs an installation (--install-root=): " + content.Failure);
            Gate(new RetailInstallation(content.GlobalRoot));
            // The communicator's program (Call) compiles as slot −10 at its own origin.
            var call = EventCompiler.Compile(content.Communicator);
            GD.Print($"EVENT_CALL: the communicator's program compiles ({call.Programs.Length} programs; pending {call.Pending.Count}, unresolved natives {call.UnresolvedNatives.Count})");
            GetTree().Quit(0);
        }
        catch (Exception error)
        {
            GD.PrintErr("EVENT_CONTRACTS_FAILED: " + error);
            GetTree().Quit(1);
        }
    }

    // ---- synthetic bytecode ----------------------------------------------------------------------------------------

    /// <summary>A tiny assembler for synthetic slots: bytes, expressions and labelled u16 code addresses.</summary>
    private sealed class Code
    {
        public const int Start = 0x100;
        private readonly List<byte> _bytes = new();
        private readonly Dictionary<string, int> _labels = new();
        private readonly List<(int At, string Label)> _references = new();

        public int Here => Start + _bytes.Count;
        public Code B(params int[] values) { foreach (int value in values) _bytes.Add((byte)value); return this; }
        public Code H(int value) => B(value & 0xFF, (value >> 8) & 0xFF);
        public Code Imm(int value) => B(0x10).H(value);
        public Code Var(int index) => B(0x13).Imm(index);
        public Code Flag(int index) => B(0x14).Imm(index);
        public Code Arg(int index) => B(0x16, index);
        public Code At(string label) { _labels.Add(label, Here); return this; }
        public Code To(string label) { _references.Add((_bytes.Count, label)); return H(0); }
        /// <summary>0x08: <paramref name="value"/>, then the destination.</summary>
        public Code Set(Action<Code> value, Action<Code> destination) { B(0x08); value(this); destination(this); return this; }
        public int Offset(string label) => _labels[label];

        /// <summary>A slot image whose header names the label "main" as its one entry and as its init script.</summary>
        public EventSlot Slot(int validLength = 0x2000)
        {
            var image = new byte[EventSlot.Size];
            BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x08), EventSlot.Base + EventSlot.ScriptStart);
            BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x0C), (uint)(validLength - EventSlot.ScriptStart));
            "Sony"u8.CopyTo(image.AsSpan(0x3C));
            const int table = 0x60;
            BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x40), EventSlot.Base + table);
            BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x4C), EventSlot.Base + table + 2);
            BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(table), EventSlot.AddressOf(_labels["main"]));
            BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(table + 2), EventSlot.AddressOf(_labels["main"]));
            var bytes = _bytes.ToArray();
            foreach (var (at, label) in _references) BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at), EventSlot.AddressOf(_labels[label]));
            bytes.AsSpan(0, Math.Min(bytes.Length, image.Length - Start)).CopyTo(image.AsSpan(Start));
            return new EventSlot(7, image);
        }
    }

    private static Code Main() => new Code().At("main");

    private sealed class Stage : IFlowPresentation<EventCommand>
    {
        public void Present(in PresentationReceipt receipt, in EventCommand command) => throw new InvalidOperationException("no core instruction presents a command");
        public void Cancel(in PresentationReceipt receipt) { }
    }

    private int _checks;

    private void Expect(bool condition, string what)
    {
        _checks++;
        if (!condition) throw new InvalidOperationException(what);
    }

    /// <summary>Compiles the slot and runs program 0 to its end on the engine runtime.</summary>
    private FieldWorld Run(Code code, FieldWorld? world = null)
    {
        var script = EventCompiler.Compile(code.Slot());
        world ??= new FieldWorld();
        var runtime = new FlowRuntime<FieldWorld, EventCommand>(world, script.Programs, new Stage());
        Expect(runtime.Start(0), "the program starts");
        for (int tick = 0; tick < 8 && runtime.Status(0) != FlowStatus.Complete; tick++) runtime.AdvanceTick();
        Expect(runtime.Status(0) == FlowStatus.Complete, $"the program completes, not {runtime.Status(0)}");
        return world;
    }

    private void Rejects(Code code, EventFault fault, int offset, byte opcode, string what, int validLength = 0x2000)
    {
        try
        {
            EventCompiler.Compile(code.Slot(validLength));
        }
        catch (EventCompileException error)
        {
            Expect(error.Fault == fault && error.Slot == 7 && error.Offset == offset && error.Opcode == opcode,
                $"{what}: expected {fault} at +0x{offset:X5} opcode 0x{opcode:X2}, got {error.Message}");
            return;
        }
        throw new InvalidOperationException($"{what}: the compiler accepted it");
    }

    private int Synthetic()
    {
        // Binary operators: b op a for the non-commutative ones, with a = 3 and b = 10, then a = b = 4.
        var binary = new (int Tag, int Different, int Same)[]
        {
            (0x00, 0, 1), (0x01, 1, 0), (0x02, 1, 0), (0x03, 1, 1), (0x04, 0, 0), (0x05, 0, 1),
            (0x06, 3 & 10, 4), (0x07, 3 | 10, 4), (0x08, 3 ^ 10, 0), (0x0A, 13, 8), (0x0B, 7, 0), (0x0C, 30, 16),
        };
        var code = Main();
        for (int i = 0; i < binary.Length; i++)
        {
            int tag = binary[i].Tag;
            code.Set(c => c.B(tag).Imm(3).Imm(10), c => c.Var(i));
            code.Set(c => c.B(tag).Imm(4).Imm(4), c => c.Var(20 + i));
        }
        var world = Run(code.B(0x00));
        for (int i = 0; i < binary.Length; i++)
        {
            Expect(world.Variables[i] == binary[i].Different, $"0x{binary[i].Tag:X2}(3, 10) is {binary[i].Different}, not {world.Variables[i]}");
            Expect(world.Variables[20 + i] == binary[i].Same, $"0x{binary[i].Tag:X2}(4, 4) is {binary[i].Same}, not {world.Variables[20 + i]}");
        }
        world = Run(Main().Set(c => c.B(0x0C).Imm(1024).Imm(256), c => c.Var(0)).Set(c => c.B(0x0B).Imm(5).Imm(-3), c => c.Var(1)).B(0x00));
        Expect(world.Variables[0] == 262144 && world.Variables[1] == -8, "values are 32-bit and immediates are signed");

        // Unary operators, leaves and stores.
        var start = new FieldWorld { Result = 11, Gella = 500 };
        start.Variables[5] = 9; start.Flags[-3] = 1; start.PartyLeaders[0] = 4; start.ItemCounts[372] = 1; start.Characters[2].SetTool(0, 6);
        world = Run(Main()
            .Set(c => c.B(0x09).Imm(0), c => c.Var(0))
            .Set(c => c.B(0x09).Imm(5), c => c.Var(1))
            .Set(c => c.B(0x13).Var(10), c => c.Var(2))                  // var[var[10]] = var[5]
            .Set(c => c.Imm(7), c => c.Flag(40))                         // a flag stores 0 or 1
            .Set(c => c.Flag(-3), c => c.Var(3))
            .Set(c => c.B(0x11), c => c.Var(4))
            .Set(c => c.B(0x0A).Imm(25).B(0x21), c => c.B(0x21))        // Gella += 25
            .Set(c => c.B(0x15).H(0xEBF8), c => c.Var(6))
            .Set(c => c.B(0x22).Imm(-3), c => c.Var(7))
            .Set(c => c.Imm(5), c => c.B(0x28).Imm(1))
            .Set(c => c.B(0x28).Imm(5), c => c.Var(10))
            .Set(c => c.B(0x26).Imm(372), c => c.Var(8))
            .Set(c => c.B(0x2A).Imm(6), c => c.Var(9))
            .Set(c => c.Imm(42), c => c.B(0x11))
            .B(0x00), PrepareIndex(start));
        Expect(world.Variables[0] == 1 && world.Variables[1] == 0, "0x09 is logical not");
        Expect(world.Variables[2] == 9, "0x13 indexes variables by an expression");
        Expect(world.Flags[40] == 1 && world.Variables[3] == 1, "0x14 reads and stores flags as 0 or 1, negative flags included");
        Expect(world.Variables[4] == 1 && world.Result == 42, "leaf 0x11 is the result register, holding the previous assignment's answer (var[3] = 1), and is assignable");
        Expect(world.Gella == 525, "leaf 0x21 is the money register and is assignable");
        Expect(world.Variables[6] == 0xEBF8, "leaf 0x15 is the raw u16 address");
        Expect(world.Variables[7] == 4 && world.Variables[10] == 1, "bank 0x22 reads the leader at -3; bank 0x28 reads the member cell28[1] added");
        Expect(world.Variables[8] == 1 && world.Variables[9] == 1, "banks 0x26 and 0x2A read the carried item and the held tool");

        // Assignment leaves the store's answer in the result register.
        world = Run(Main()
            .Set(c => c.Imm(-7), c => c.Var(0)).Set(c => c.B(0x11), c => c.Var(1))
            .Set(c => c.Imm(7), c => c.Flag(40)).Set(c => c.B(0x11), c => c.Var(2))
            .Set(c => c.Imm(1), c => c.B(0x21)).Set(c => c.B(0x11), c => c.Var(3))
            .Set(c => c.B(0x0C).Imm(1000).Imm(10000), c => c.B(0x21)).Set(c => c.B(0x11), c => c.Var(4))
            .Set(c => c.Imm(-5), c => c.B(0x21)).Set(c => c.B(0x11), c => c.Var(5))
            .B(0x00));
        Expect(world.Variables[1] == -7 && world.Variables[2] == 7 && world.Flags[40] == 1, "a variable and a flag answer the value assigned, a flag its full value");
        Expect(world.Variables[3] == 0 && world.Variables[4] == 1 && world.Gella == -5 && world.Variables[5] == 0,
            "money answers 1 when capped at 9,999,999 and 0 otherwise, with no lower bound");
        world = Run(Main().Set(c => c.B(0x0C).Imm(1000).Imm(10000), c => c.B(0x21)).B(0x00));
        Expect(world.Gella == FieldWorld.MaximumGella, "money is capped at 9,999,999");

        // The rosters: cell22[97] and [98] read their shortfall, cell22[99] refills one, cell28[n] reads and adds to roster 1.
        start = new FieldWorld();
        var first = start.PartyGroups[0];
        first.BaseCharges[0] = 5; first.BaseCharges[3] = 1;
        first.Entries[0].Member = 0; first.Entries[0].Bonus = 1; first.Entries[0].Charge = 2;
        first.Entries[1].Member = 3; first.Entries[1].Bonus = 12; first.Entries[1].Charge = 0;
        start.PartyGroups[1].BaseCharges[2] = 4;
        world = Run(Main()
            .Set(c => c.B(0x22).Imm(97), c => c.Var(0))
            .Set(c => c.B(0x28).Imm(0), c => c.Var(1))
            .Set(c => c.Imm(2), c => c.B(0x28).Imm(1)).Set(c => c.B(0x11), c => c.Var(2))
            .Set(c => c.B(0x28).Imm(2), c => c.Var(3)).Set(c => c.B(0x28).Imm(3), c => c.Var(4))
            .Set(c => c.B(0x22).Imm(98), c => c.Var(5))
            .Set(c => c.Imm(0), c => c.B(0x22).Imm(99)).Set(c => c.B(0x11), c => c.Var(6))
            .Set(c => c.B(0x22).Imm(97), c => c.Var(7))
            .B(0x00), start);
        Expect(world.Variables[0] == 4 + 10, "cell22[97] sums maximum minus charge; the bonus counts up to 9");
        Expect(world.Variables[1] == 1, "cell28[0] asks whether roster 0 holds character 0");
        Expect(world.Variables[2] == 1 && world.Variables[3] == 1 && world.Variables[4] == 0, "cell28[1] = 2 adds member 2 to roster 1 and answers 1");
        Expect(world.Variables[5] == 0 && world.PartyGroups[1].Entries[0].Charge == 4, "a member joins roster 1 fully charged");
        Expect(world.Variables[6] == 0 && world.Variables[7] == 0 && first.Entries[0].Charge == 6 && first.Entries[1].Charge == 10, "cell22[99] = 0 refills roster 0 and answers 0");
        for (int i = 1; i < PartyGroup.Size; i++) Expect(world.JoinGroup(2) == 1, "roster 1 takes eight members");
        Expect(world.JoinGroup(2) == 0, "a full roster answers 0");
        Rejects(Main().Set(c => c.Imm(1), c => c.B(0x22).Var(0)), EventFault.BadOperand, Code.Start, 0x08, "a bank cell written through a computed index");
        Rejects(Main().Set(c => c.Imm(1), c => c.B(0x22).Imm(5)), EventFault.BadOperand, Code.Start, 0x08, "a party cell the scripts never write");
        Rejects(Main().Set(c => c.B(0x22).Imm(40), c => c.Var(0)), EventFault.BadOperand, Code.Start, 0x08, "a read of party state that is not modelled");

        // 0x12 random(n) yields 0..n-1.
        var random = Main().Set(c => c.B(0x12).Imm(6), c => c.Var(0)).B(0x00);
        var seen = new bool[6];
        world = new FieldWorld();
        for (int i = 0; i < 200; i++)
        {
            Run(random, world);
            Expect(world.Variables[0] is >= 0 and < 6, $"random(6) gave {world.Variables[0]}");
            seen[world.Variables[0]] = true;
        }
        Expect(seen.All(value => value), "random(6) reaches every value 0..5");

        // 0x0B: continue at the target when the condition is zero.
        var choice = Main().B(0x0B).Var(9).To("else").Set(c => c.Imm(1), c => c.Var(0)).B(0x09).To("end")
            .At("else").Set(c => c.Imm(2), c => c.Var(0)).At("end").B(0x00);
        var chosen = new FieldWorld(); chosen.Variables[9] = 1;
        Expect(Run(choice, chosen).Variables[0] == 1, "0x0B falls through on a non-zero condition");
        Expect(Run(choice).Variables[0] == 2, "0x0B jumps on a zero condition");

        // 0x0C: the body runs into the exit and loops back; 0x0A leaves; a jump to the exit from the body continues.
        world = Run(Main().At("head").B(0x0C, 0x04).Imm(5).Var(0).To("exit")
            .Set(c => c.B(0x0A).Imm(1).Var(0), c => c.Var(0))
            .Set(c => c.B(0x0A).Imm(2).Var(1), c => c.Var(1))
            .At("exit").B(0x00));
        Expect(world.Variables[0] == 5 && world.Variables[1] == 10, "0x0C loops while var[0] < 5");
        world = Run(Main().B(0x0C).Imm(1).To("exit")
            .Set(c => c.B(0x0A).Imm(1).Var(0), c => c.Var(0))
            .B(0x0B, 0x00).Imm(3).Var(0).To("skip").B(0x0A).To("exit")
            .At("skip").Set(c => c.B(0x0A).Imm(1).Var(1), c => c.Var(1))
            .At("exit").B(0x00));
        Expect(world.Variables[0] == 3 && world.Variables[1] == 2, "0x0A leaves the loop");
        world = Run(Main().B(0x0C, 0x04).Imm(4).Var(0).To("exit")
            .Set(c => c.B(0x0A).Imm(1).Var(0), c => c.Var(0))
            .B(0x0B, 0x00).Imm(2).Var(0).To("exit")
            .Set(c => c.B(0x0A).Imm(10).Var(1), c => c.Var(1))
            .At("exit").B(0x00));
        Expect(world.Variables[0] == 4 && world.Variables[1] == 10, "a jump to the exit from inside the body tests again");
        world = Run(Main().B(0x0C, 0x04).Imm(3).Var(0).To("outer")
            .Set(c => c.B(0x0A).Imm(1).Var(0), c => c.Var(0)).Set(c => c.Imm(0), c => c.Var(1))
            .B(0x0C, 0x04).Imm(4).Var(1).To("inner")
            .Set(c => c.B(0x0A).Imm(1).Var(1), c => c.Var(1)).Set(c => c.B(0x0A).Imm(1).Var(2), c => c.Var(2))
            .At("inner").Set(c => c.B(0x0A).Imm(1).Var(3), c => c.Var(3))
            .At("outer").B(0x00));
        Expect(world.Variables[2] == 12 && world.Variables[3] == 3, $"nested loops each loop back to their own head (got {world.Variables[2]}, {world.Variables[3]})");

        // 0x01 / 0x00: inlined subroutines return to each call site; the result register carries a value back.
        world = Run(Main().B(0x01).To("sub").Set(c => c.B(0x11), c => c.Var(0)).Set(c => c.Imm(0), c => c.B(0x11))
            .B(0x01).To("sub").Set(c => c.B(0x11), c => c.Var(1)).B(0x00)
            .At("sub").Set(c => c.B(0x0A).Imm(1).Var(3), c => c.Var(3)).B(0x01).To("leaf").B(0x00)
            .At("leaf").Set(c => c.Var(3), c => c.B(0x11)).B(0x00));
        Expect(world.Variables[0] == 1 && world.Variables[1] == 2 && world.Variables[3] == 2, "0x01 calls and 0x00 returns to each call site");

        // 0x10 0x0F 0x01 0x11: arguments are captured when pushed and read in push order; frames nest.
        var framed = new FieldWorld(); framed.Variables[5] = 40;
        world = Run(Main().B(0x10).B(0x0F).Imm(30).B(0x0F).Var(5).B(0x01).To("sub").B(0x11)
            .Set(c => c.Imm(1), c => c.Var(9)).B(0x00)
            .At("sub").Set(c => c.Imm(0), c => c.Var(5))
            .Set(c => c.B(0x0B).Arg(0).Arg(1), c => c.Var(0))
            .B(0x01).To("plain")
            .B(0x10).B(0x0F).Arg(1).B(0x01).To("inner").B(0x11).B(0x00)
            .At("plain").Set(c => c.Arg(0), c => c.Var(2)).B(0x00)
            .At("inner").Set(c => c.Arg(0), c => c.Var(1)).B(0x00), framed);
        Expect(world.Variables[0] == 10, "arg1 - arg0 = 40 - 30: arguments in push order, captured at the push");
        Expect(world.Variables[1] == 40 && world.Variables[2] == 30 && world.Variables[9] == 1, "frames nest; a plain call shares its caller's frame");

        // Command cells and unresolved natives.
        var command = EventCompiler.Compile(Main().Set(c => c.Imm(3), c => c.B(0x22).Imm(-2)).B(0x00).Slot());
        Expect(command.Pending.Count == 0, "a write to a negative cell of 0x22 compiles to a command");
        var native = EventCompiler.Compile(Main().B(0x12).H(0x6800).H(0x8014).B(2).Imm(1).Var(0).Set(c => c.B(0x11), c => c.Var(1)).B(0x00).Slot());
        Expect(native.UnresolvedNatives.Single() == new EventNativeSite(7, Code.Start, 0x80146800, null),
            "an unbound native call is unresolved; zeroed code runs off the image and has no fingerprint");
        NativeFingerprints();
        NativeBehaviours();
        OpeningNatives();

        // Rejections name the slot, the offset and the opcode.
        Rejects(Main().B(0x05), EventFault.UnknownOpcode, Code.Start, 0x05, "an unknown opcode");
        Rejects(Main().Set(c => c.B(0x30), c => c.Var(0)), EventFault.UnknownOpcode, Code.Start, 0x08, "an unknown expression tag");
        Rejects(Main().Set(c => c.Imm(1), c => c.Imm(2)), EventFault.BadOperand, Code.Start, 0x08, "a store into an immediate");
        Rejects(Main().Set(c => c.Arg(0), c => c.Var(0)), EventFault.BadOperand, Code.Start, 0x08, "an argument outside a frame");
        Rejects(Main().B(0x0F).Imm(1).B(0x00), EventFault.BadOperand, Code.Start + 4, 0x00, "message parameters no message consumes");
        Rejects(Main().B(0x11), EventFault.BadOperand, Code.Start, 0x11, "0x11 without a frame");
        Rejects(Main().B(0x03, 0x09), EventFault.BadOperand, Code.Start, 0x03, "an unknown 0x03 mode");
        Rejects(Main().B(0x13).H(0).H(0x8000).B(0), EventFault.BadOperand, Code.Start, 0x13, "a native outside the slot");
        Rejects(Main().B(0x09).H(0x5000 + 0x3000), EventFault.BadTarget, Code.Start, 0x09, "a jump outside the valid script");
        Rejects(Main().B(0x09).To("main"), EventFault.BadOperand, Code.Start, 0x09, "operands past the valid length", Code.Start + 2);
        var middle = Main().Set(c => c.Imm(1), c => c.Var(0)).B(0x09).H(0x5000 + Code.Start + 1);
        Rejects(middle, EventFault.BadTarget, Code.Start + 1, 0x00, "a jump into the middle of an instruction", 0x2000);
        Rejects(Main().B(0x0A).To("main"), EventFault.BadTarget, Code.Start, 0x0A, "0x0A outside a loop");
        Rejects(Main().At("sub").B(0x01).To("sub"), EventFault.BadTarget, Code.Start, 0x01, "a recursive call");
        var into = Main().B(0x0B).Var(0).To("loop").B(0x09).To("body").At("loop").B(0x0C).Imm(1).To("exit").At("body").B(0x00).At("exit").B(0x00);
        Rejects(into, EventFault.BadTarget, Code.Start + 10, 0x0C, "a jump into a loop body from outside");
        ActorChecks();
        ScreenSoundSceneChecks();
        EncounterChecks();
        GeneratorChecks();
        FirstBattleChecks();
        TaskChecks();
        TailP1Checks();
        TailP3Checks();
        TailP0Checks();
        RegistryChecks();
        MessageChecks();
        TailP2Checks();
        TailP4Checks();
        TailP5Checks();
        TailP6Checks();
        TailP7Checks();
        R0Checks();
        R1Checks();
        R2Checks();
        R3Checks();
        R4Checks();
        return _checks;
    }

    // ---- native fingerprints ---------------------------------------------------------------------------------------

    private static uint Lui(int rt, int half) => 15u << 26 | (uint)rt << 16 | (uint)(half & 0xFFFF);
    private static uint IType(int op, int rs, int rt, int immediate) => (uint)op << 26 | (uint)rs << 21 | (uint)rt << 16 | (uint)(immediate & 0xFFFF);
    private static uint Jal(uint target) => 3u << 26 | (target >> 2 & 0x3FFFFFF);
    private const uint JrRa = 31u << 21 | 8, Nop = 0;
    private const int V0 = 2, A0 = 4, A1 = 5;

    /// <summary>
    /// A synthetic routine at slot offset <paramref name="at"/>: it loads the slot global at <paramref name="global"/>,
    /// adds <paramref name="constant"/> to a0 and calls a leaf at <paramref name="at"/> + 0x40 that returns
    /// <paramref name="leaf"/>. Only these MIPS words are written; no disc bytes.
    /// </summary>
    private static EventSlot Routine(int at, uint global, int constant, int leaf)
    {
        var code = Main().B(0x00).Slot(0x4000);
        var image = code.Image.ToArray();
        uint address = EventSlot.Base + (uint)at;
        int low = (short)(global & 0xFFFF);
        uint[] words =
        [
            Lui(V0, (int)((global - (uint)low) >> 16)), IType(35, V0, V0, low), IType(9, A0, A0, constant),
            Jal(address + 0x40), Nop, JrRa, Nop,
        ];
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(at + 4 * i), words[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(at + 0x40), IType(9, 0, V0, leaf));
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(at + 0x44), JrRa);
        return new EventSlot(7, image);
    }

    private void NativeFingerprints()
    {
        ulong? Of(int at, uint global, int constant, int leaf) => Routine(at, global, constant, leaf).NativeFingerprint(EventSlot.Base + (uint)at);
        ulong? reference = Of(0x2000, 0x80148000, 1, 7);
        Expect(reference != null, "a routine inside the image has a fingerprint");
        Expect(Of(0x3000, 0x8015A010, 1, 7) == reference, "the same code at another address with another slot global has the same fingerprint");
        Expect(Of(0x2000, 0x80148000, 2, 7) != reference, "another constant gives another fingerprint");
        Expect(Of(0x2000, 0x80148000, 1, 8) != reference, "a different callee gives another fingerprint");
        Expect(Of(0x2000, 0x80010000, 1, 7) != reference, "an executable address is kept, not normalised");
        var slot = Routine(0x3FF0, 0x80148000, 1, 7);
        Expect(slot.NativeFingerprint(EventSlot.Base + 0x3FF0) == null, "a routine that runs past the valid image has no fingerprint");
        Expect(EventCompiler.NativeName(reference!.Value) == null, "an unbound fingerprint has no behaviour");
        var methods = typeof(EventCompiler).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        var bindings = methods.Where(method => method.GetCustomAttribute<EventNativeAttribute>() != null).ToArray();
        if (bindings.Length > 0)
        {
            try { EventCompiler.Register(bindings.Append(bindings[0])); Expect(false, "a fingerprint bound twice is rejected"); }
            catch (InvalidOperationException error) { Expect(error.Message.Contains("bound twice"), error.Message); }
        }
    }

    // ---- native behaviours -----------------------------------------------------------------------------------------

    private void NativeBehaviours()
    {
        // Arguments: all evaluated in byte order, padded with 0 to what the routine reads.
        var counted = new FieldWorld();
        var call = new EventNativeCall(7, 0, EventSlot.Base, 1, [w => ++w.Variables[0], w => ++w.Variables[0] * 10], false);
        var values = call.Evaluate(counted, 4);
        Expect(values.SequenceEqual(new[] { 1, 20, 0, 0 }) && counted.Variables[0] == 2, "native arguments are evaluated in order and padded with 0");
        Expect(call.Evaluate(new FieldWorld(), 1).Length == 2, "an extra argument is still evaluated");

        // Camera.
        var camera = new FieldCamera { TargetAngleFourth = 9, PitchApplied = 5 };
        camera.SetAngles(100, -1, -2, 1);
        Expect(camera.TargetAngleFourth == 0 && camera.PitchTarget == 100 && camera.PitchApplied == 5, "an eased pitch sets the target only");
        Expect(camera.YawTarget == 0 && camera.DistanceTarget == 512 && camera.DistanceApplied == 512, "-1 keeps, -2 is distance 512, snapped");
        camera.SetAngles(-1, 0x12345, 300, 4);
        Expect(camera.YawTarget == 0x2345 && camera.YawApplied == 0x2345 && camera.DistanceTarget == 300 && camera.DistanceApplied == 512,
            "angles are stored as 16 bits; ease bit 2 eases the distance");
        camera.SetEase(6, 8);
        Expect(camera.PositionEase == 6 && camera.AngleEase == 8, "cam_set_ease stores both divisors");
        camera.SetFocus(2, -3, 4, FieldCamera.TargetOnly);
        Expect(camera.FocusTarget is { X: 512, Y: -768, Z: 1024 } && camera.FocusApplied is { X: 0, Y: 0, Z: 0 }, "focus is in script units << 8; 0x8000 eases");
        Expect(camera.Moving() == 1, "a focus 512 away is moving");
        camera.SetFocus(2, -3, 4, 0);
        camera.SetAngles(100, 0x2345, 300, 0);
        Expect(camera.Moving() == 0, "every target on its applied value is settled");
        camera.FocusApplied.X += 23; camera.YawApplied -= 23;
        Expect(camera.Moving() == 0, "differences below 24 are settled");
        camera.AuxiliaryTarget.Z = -24;
        Expect(camera.Moving() == 1, "a difference of 24, either sign, in any compared value is moving");
        Expect(FieldCamera.EighthTurn(1023) == 512 && FieldCamera.EighthTurn(-1) == 0 && FieldCamera.EighthTurn(-600) == -512, "yaw rounds toward zero to 512");

        // Camera angle stack.
        var overlay = new FieldOverlay();
        camera = new FieldCamera();
        camera.SetAngles(10, -600, 700, 0);
        overlay.PushAngles(camera);
        camera.SetAngles(20, 30, 40, 0);
        overlay.PushAngles(camera); overlay.PushAngles(camera); overlay.PushAngles(camera);
        Expect(overlay.AngleStackFree == 0, "the angle stack holds three entries and ignores a fourth push");
        overlay.PopAngles(camera, 0); overlay.PopAngles(camera, 0);
        overlay.PopAngles(camera, FieldCamera.TargetOnly);
        Expect(camera.PitchTarget == 10 && camera.YawTarget == -512 && camera.DistanceTarget == 700 && camera.PitchApplied == 20,
            "pop restores the targets (yaw rounded) and with 0x8000 leaves the applied values");
        overlay.PopAngles(camera, 0);
        Expect(camera.PitchApplied == 20 && overlay.AngleStackFree == 3, "pop on an empty stack changes nothing");

        // Value stack.
        overlay = new FieldOverlay();
        for (int i = 0; i < 12; i++) overlay.Push(0x10000 + i - 1);
        Expect(overlay.ValueStackFree == 0, "the value stack holds 11 values and ignores a twelfth push");
        Expect(overlay.Pop() == 9 && overlay.Pop() == 8, "pop returns the last pushed values, as 16 bits");
        for (int i = 0; i < 9; i++) overlay.Pop();
        Expect(overlay.Pop() == 11 && overlay.ValueStackFree == 11, "pop on an empty stack returns 11");
        overlay.Push(-2);
        Expect(overlay.Pop() == -2, "a popped value is sign-extended");

        // Bits and tasks.
        overlay.Bits = 0b10;
        Expect(overlay.Bit(1) == 1 && overlay.Bit(0) == 0 && overlay.Bit(33) == 1, "bit test uses the index mod 32");
        Expect(overlay.ToggleTask(5) == 0 && overlay.ToggleTask(6) == 1 && overlay.Tasks[1] == 6, "toggle starts a task in the first free record");
        Expect(overlay.ToggleTask(5) == -1 && overlay.Tasks[0] == 0, "toggle stops a running task");
        overlay.StopTask(6);
        Expect(overlay.Tasks.All(task => task == 0), "stop frees the record");
        for (int i = 1; i <= FieldOverlay.TaskCount; i++) overlay.ToggleTask(i);
        Expect(overlay.ToggleTask(99) == -1 && overlay.FindTask(99) < 0, "no free record: nothing starts");
        overlay = new FieldOverlay();
        overlay.TrackCamera(4, 3, -1, 2, 0x10005);
        Expect(overlay.Tasks[0] == 4 && overlay is { TrackActor: 3, TrackX: -1, TrackY: 2, TrackZ: 5 }, "cam_track_actor starts its task with its parameters");
        overlay.TrackCamera(4, 9, 9, 9, 9);
        Expect(overlay.Tasks[0] == 0 && overlay.TrackActor == 3, "a second call stops it and keeps the parameters");

        // Actors.
        var world = new FieldWorld();
        world.Actors.AddRange([new FieldActor { Id = 7 }, new FieldActor { Id = 3 }, new FieldActor { Id = 3 }, new FieldActor { Id = 5 }]);
        Expect(world.Actor(3) == world.Actors[2] && world.Actor(7) == world.Actors[0] && world.Actor(-1) == world.Actors[0] && world.Actor(259) == world.Actors[0],
            "the lookup searches down from the last entry to entry 1 and falls back to entry 0");
        var actor = world.Actors[3];
        actor.SetRotation(-1, 0x20, 0x10003);
        Expect(actor is { RotationX: -1, RotationY: -1, RotationZ: 3 }, "a negative x rotation sets y's bits too (one 32-bit store)");
        actor.SetRotation(4, 0x20, 1);
        Expect(actor is { RotationX: 4, RotationY: 0x20 }, "rotation stores x and y");
        actor.AnimationByte21 = 9; actor.SetAnimation(0x10002);
        Expect(actor is { Animation: 2, AnimationByte21: 0 }, "set_anim stores 16 bits and clears +0x21");
        actor.ChangeFlags(0x10000, 1, 0, 0xFFFF);
        Expect(actor.Flags == 0 && actor.Flags50 == 0, "a set argument with zero low 16 bits clears");
        actor.ChangeFlags(1, 0x8001, 2, 0x10004);
        Expect(actor.Flags == 0xFFFF8001 && actor.Flags50 == 4, "the low mask is sign-extended; word50 is 16 bits");
        actor.ChangeFlags(0, 1, 0x8000, 4);
        Expect(actor.Flags == 0x7FFF8000 && actor.Flags50 == 0, "clear removes the mask");
        world.Leader.Position.Set(1, 2, 3);
        world.PositionOf(0x1FFFF).CopyFrom(world.PositionOf(5));
        Expect(world.Leader.Position is { X: 0, Y: 0, Z: 0 }, "-1 as 16 bits is the player");
        world.Actors[3].Position.Set(4, 5, 6);
        world.PositionOf(7).CopyFrom(world.PositionOf(5));
        Expect(world.Actors[0].Position is { X: 4, Y: 5, Z: 6 }, "copy position copies the three coordinates");
        world.Leader.Position.Set(1000, 2000, 3000);
        world.FocusCamera(0, 0, 1, 2, -1);
        Expect(world.Camera.FocusTarget is { X: 1256, Y: 2512, Z: 2744 } && world.Camera.FocusApplied.X == 1256, "actor 0 focuses the player plus offsets << 8");
        world.FocusCamera(5, FieldCamera.TargetOnly, 0, 0, 0);
        Expect(world.Camera.FocusTarget is { X: 4, Y: 5, Z: 6 } && world.Camera.FocusApplied.X == 1256, "another actor is looked up; 0x8000 eases");
        world.Overlay.TrackCamera(1, -1, 0, 1, 0);
        world.Overlay.TrackStep(world);
        Expect(world.Camera.FocusTarget is { X: 1000, Y: 2256, Z: 3000 } && world.Camera.FocusApplied.X == 1256, "the tracking task eases toward the actor");

        // Party.
        world.PartyMembers[4] = -3;
        Expect(world.PartyHas(-3) == 1 && world.PartyHas(253) == 0 && world.PartyHas(1) == 0, "party slots are signed bytes compared with the full argument");
    }

    /// <summary>var[10] = 5, so <c>var[var[10]]</c> reads var[5].</summary>
    private static FieldWorld PrepareIndex(FieldWorld world) { world.Variables[10] = 5; return world; }

    private void RegistryChecks()
    {
        var methods = typeof(EventCompiler).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        var handlers = methods.Where(method => method.GetCustomAttribute<EventOpcodeAttribute>() != null).ToArray();
        try { EventCompiler.Register(handlers.Append(handlers[0])); Expect(false, "a duplicate opcode is rejected"); }
        catch (InvalidOperationException error) { Expect(error.Message.Contains("registered twice"), error.Message); }
        for (int code = 0; code < 256; code++)
        {
            bool framed = code <= 0x29 && code is not (0x05 or 0x07 or 0x14);  // 0x28 only in the communicator's program
            Expect((EventCompiler.OpcodeName((byte)code) != null) == framed, $"opcode 0x{code:X2} is {(framed ? "" : "not ")}registered");
        }
    }

    // ---- the compile-all gate --------------------------------------------------------------------------------------

    private static void Gate(RetailInstallation installation)
    {
        int slots = EventSlot.Count(installation), programs = 0;
        long instructions = 0;
        var failures = new List<string>();
        var pending = new HashSet<EventPendingSite>();
        var natives = new HashSet<EventNativeSite>();
        var resolved = new HashSet<EventNativeSite>();
        foreach (int index in Enumerable.Range(0, slots))
        {
            var slot = EventSlot.Read(installation, index);
            var compiler = new EventCompiler(slot);
            foreach (int entry in slot.Entries.Append(slot.Init))
            {
                try { instructions += compiler.CompileEntry(entry).Length; programs++; }
                catch (EventCompileException error) { failures.Add(error.Message); }
            }
            // Every branch and every call must land on an instruction boundary: the retail's addresses
            // count from 0x5000, so a target that landed inside an instruction would be a script the
            // retail's own interpreter could not run.
            var starts = compiler.Listing.Select(item => item.Offset).ToHashSet();
            foreach (var item in compiler.Listing)
            {
                byte opcode = item.Opcode;
                if (opcode != 0x01 && opcode != 0x09 && opcode != 0x0A && opcode != 0x0B && opcode != 0x0C) continue;
                byte[] bytes = item.Bytes;
                int operand = opcode == 0x01 || opcode == 0x09 ? 1 : opcode == 0x0A ? 1 : bytes.Length - 2;
                if (bytes.Length < operand + 2) continue;
                ushort address = BitConverter.ToUInt16(bytes, operand);
                int target = (address - 0x5000) & 0xFFFF;
                if (!starts.Contains(target)) failures.Add($"STGEVT slot {index} +0x{item.Offset:X5}: the target +0x{target:X5} is inside another instruction");
            }
            pending.UnionWith(compiler.Pending);
            natives.UnionWith(compiler.UnresolvedNatives);
            resolved.UnionWith(compiler.ResolvedNatives);
            if (FirstAreaSlots.Contains(index))
                foreach (var battle in compiler.Battles.Distinct())
                    GD.Print($"FIRST_AREA_BATTLE: slot {index} +0x{battle.Offset:X5}: stage {battle.Stage}, formation {battle.Formation}, mode {battle.Mode}");
            if (FirstAreaSlots.Contains(index))
                foreach (var (_, offset, to, field) in compiler.HandOvers.Distinct())
                    GD.Print($"FIRST_AREA_HANDOVER: slot {index} +0x{offset:X5} to slot {to}, field {field}");
        }
        if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--program=", StringComparison.Ordinal)) is { } program)
        {
            // --program=slot: the compiled program's instructions, index by index, with their script offsets.
            var slotIndex = int.Parse(program["--program=".Length..].Split(':')[0]);
            var slot = EventSlot.Read(installation, slotIndex);
            var compiler = new EventCompiler(slot);
            foreach (int entry in slot.Entries.Append(slot.Init))
            {
                try { compiler.CompileEntry(entry); } catch (EventCompileException) { continue; }
            }
            // The compiler emits the instructions as it walks the entries, so the listing's order is the
            // program's order; the index is the one the runtime's pointer counts.
            int index = 0;
            var seen = new HashSet<(int Offset, byte Opcode)>();
            foreach (var item in compiler.Listing)
            {
                if (!seen.Add((item.Offset, item.Opcode))) continue;
                GD.Print($"PROGRAM {slotIndex}: {index} +0x{item.Offset:X5} {EventCompiler.OpcodeName(item.Opcode) ?? $"0x{item.Opcode:X2}",-24} {Convert.ToHexString(item.Bytes)}");
                index++;
            }
        }
        if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--list=", StringComparison.Ordinal)) is { } list)
        {
            // --list=slot:entry prints the instructions one entry reaches, in address order (a reading aid; no disc bytes kept).
            var (slotIndex, entryIndex) = (int.Parse(list["--list=".Length..].Split(':')[0]), int.Parse(list.Split(':')[1]));
            var slot = EventSlot.Read(installation, slotIndex);
            var compiler = new EventCompiler(slot);
            int entry = entryIndex < 0 ? slot.Init : slot.Entries[entryIndex];
            compiler.CompileEntry(entry);
            GD.Print($"LIST {slotIndex}:{entryIndex} starts at +0x{entry:X5}");
            foreach (var (offset, opcode, bytes) in compiler.Listing.DistinctBy(item => item.Offset).OrderBy(item => item.Offset))
                GD.Print($"LIST {slotIndex}:{entryIndex} +0x{offset:X5} {EventCompiler.OpcodeName(opcode) ?? $"0x{opcode:X2}",-24} {Convert.ToHexString(bytes)}");
        }
        if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--find=", StringComparison.Ordinal)) is { } find)
        {
            // --find=slot:offset prints the entries whose code reaches the offset and the records that start them.
            var parts = find["--find=".Length..].Split(':');
            int slotIndex = int.Parse(parts[0]), target = Convert.ToInt32(parts[1], 16);
            var slot = EventSlot.Read(installation, slotIndex);
            for (int e = 0; e < slot.Entries.Length; e++)
            {
                var compiler = new EventCompiler(slot);
                try { compiler.CompileEntry(slot.Entries[e]); } catch (EventCompileException) { continue; }
                if (!compiler.Listing.Any(item => item.Offset == target)) continue;
                var starters = slot.Records.Where(record => record.Entry == e).Select(record => $"record {record.Index} ({record.Trigger})");
                GD.Print($"FIND {slotIndex}:+0x{target:X5} in entry {e} (+0x{slot.Entries[e]:X5}); started by {string.Join(", ", starters.DefaultIfEmpty("no record"))}");
            }
        }
        GD.Print($"EVENT_GATE: {slots} slots, {programs} programs, {instructions} flow instructions, {failures.Count} failures");
        GD.Print("EVENT_GATE: decoded, not yet implemented (distinct sites):");
        foreach (var group in pending.GroupBy(site => (site.Opcode, site.What)).OrderBy(group => group.Key.Opcode))
            GD.Print($"  0x{group.Key.Opcode:X2} {group.Key.What,-28} {group.Count(),6}");
        int sites = natives.Count + resolved.Count;
        GD.Print($"EVENT_GATE: natives resolved at {resolved.Count} of {sites} call sites ({100.0 * resolved.Count / Math.Max(1, sites):F1}%), " +
            $"{resolved.Select(site => (site.Slot, site.Address)).Distinct().Count()} (slot, address) pairs");
        GD.Print($"EVENT_GATE: unresolved natives: {natives.Select(site => (site.Slot, site.Address)).Distinct().Count()} (slot, address) pairs at {natives.Count} call sites, " +
            $"{natives.Select(site => site.Fingerprint).Distinct().Count()} fingerprints; the most called:");
        foreach (var group in natives.GroupBy(site => site.Fingerprint).OrderByDescending(group => group.Count()).ThenBy(group => group.Key).Take(25))
            GD.Print($"  {(group.Key is { } fingerprint ? $"0x{fingerprint:x16}" : "(none)"),-18} {group.Count(),5} sites in {group.Select(site => site.Slot).Distinct().Count(),3} slots");
        foreach (var group in resolved.GroupBy(site => EventCompiler.NativeName(site.Fingerprint!.Value)).OrderByDescending(group => group.Count()))
            GD.Print($"  bound {group.Key,-28} {group.Count(),5} sites");
        OpeningCoverage(natives, resolved);
        if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--native-sites=", StringComparison.Ordinal)) is { } dump)
        {
            // slot, call offset, routine address, fingerprint, bound behaviour: for binding work, kept out of the repository.
            var lines = natives.Concat(resolved).OrderBy(site => site.Slot).ThenBy(site => site.Offset).Select(site =>
                $"{site.Slot}\t0x{site.Offset:X5}\t0x{site.Address:X8}\t{(site.Fingerprint is { } fingerprint ? $"0x{fingerprint:x16}" : "-")}\t" +
                (site.Fingerprint is { } bound ? EventCompiler.NativeName(bound) ?? "-" : "-"));
            System.IO.File.WriteAllLines(dump["--native-sites=".Length..], lines.Prepend("slot\toffset\taddress\tfingerprint\tbehaviour"));
        }
        TaskGate(installation, resolved);
        FirstAreaGate(installation, natives);
        foreach (var failure in failures.Take(20)) GD.PrintErr("  " + failure);
        if (slots != 120) throw new InvalidOperationException($"STGEVT.BIN has {slots} slots, not 120");
        if (failures.Count != 0) throw new InvalidOperationException($"{failures.Count} entries do not compile");
        GD.Print("EVENT_CONTRACTS_OK: every entry of every slot compiles with no unknown or undecodable instruction");
    }
}
