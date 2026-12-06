// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using Wol.Engine.Flow;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;
using Program = Wol.Engine.Flow.FlowProgram<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;

namespace Wol.Games.Wild2.Events;

/// <summary>A decoded instruction that has no behaviour yet: it compiles to a fault, and the compile-all gate counts it.</summary>
public readonly record struct EventPendingSite(int Slot, int Offset, byte Opcode, string What);

/// <summary>
/// A native call (opcode 0x12 or 0x13): the routine's absolute address and its <see cref="EventSlot.NativeFingerprint"/>
/// (null when its code cannot be followed).
/// </summary>
public readonly record struct EventNativeSite(int Slot, int Offset, uint Address, ulong? Fingerprint);

/// <summary>Every entry of one slot compiled: <see cref="Programs"/> holds the P0 entries in table order, then the init script.</summary>
public sealed record EventScript(EventSlot Slot, Program[] Programs, IReadOnlyCollection<EventPendingSite> Pending, IReadOnlyCollection<EventNativeSite> UnresolvedNatives, IReadOnlyList<int>[] Sites)
{
    public Program Init => Programs[^1];
}

/// <summary>
/// Compiles STGEVT event bytecode into wol-engine flow programs, which the engine's <see cref="FlowRuntime{TWorld,TPresentation}"/>
/// runs. There is no runtime opcode interpreter: each source instruction becomes typed flow instructions here, once, and
/// any byte the compiler does not understand is an <see cref="EventCompileException"/> naming its slot and offset.
/// </summary>
/// <remarks>
/// <para><b>Layout.</b> This file owns the walk, the labels and fix-ups, operand reading, the emission API and the one
/// registration point. Each statement opcode has exactly one handler, an instance method marked
/// <see cref="EventOpcodeAttribute"/>, in its family's file <c>EventCompiler.&lt;Family&gt;.cs</c>; opcodes whose
/// behaviour is not implemented yet have a decode-only handler in <c>pending/EventCompiler.PendingXX.cs</c>, which the
/// family that implements them deletes. Native routines are bound by <see cref="EventNativeAttribute"/> methods.</para>
/// <para><b>Walk.</b> One flow program per entry. Code is decoded only where it is reached from the entry, depth first,
/// fall-through first; a site already compiled is reached by a jump. A site is an offset together with its call
/// context and open argument frame, because subroutines are inlined (see <see cref="CallContext"/>).</para>
/// <para><b>Loops.</b> Opcode 0x0C <c>while E, exit</c> has no jump back at the end of its body: in 665 of 665 loops
/// the body runs straight into <c>exit</c> (most end in a <c>0x0E</c> wait), and the polling and counting loops only work
/// if control then returns to the 0x0C (slot 30 +0x29AE counts var[0] from 4095 down to 3072 in steps of 32).
/// So an edge from inside a loop body (between the 0x0C and its exit) to the exit of the innermost such loop is compiled
/// as a jump back to the 0x0C, except for opcode 0x0A, which leaves the loop. All 326 uses of 0x0A target the exit of
/// the innermost enclosing loop, no code outside a loop jumps into its body, and loops nest without overlapping; the
/// compiler rejects anything else.</para>
/// </remarks>
public sealed partial class EventCompiler
{
    /// <summary>Capacity of <see cref="FieldWorld.Arguments"/>. Retail frames hold at most 4 arguments and nest at most 7 deep.</summary>
    public const int ArgumentCapacity = 64;
    /// <summary>Retail subroutine calls nest at most 7 deep.</summary>
    public const int MaximumCallDepth = 16;

    /// <summary>
    /// A subroutine call being inlined. <b>Decision:</b> opcode 0x01 is compiled by inlining the callee at each call site,
    /// with labels keyed by (offset, call context), not by a typed return stack. Over all 120 slots inlining grows the
    /// reached code from 243,766 to 294,983 instructions (1.2x, worst program 2,874), calls nest at most 7 deep and no
    /// subroutine calls itself, directly or indirectly. Inlining makes every return a static jump, so the world needs no
    /// return stack and a return needs no dispatch over call sites; argument frames get static bases. A recursive call or
    /// a nesting deeper than <see cref="MaximumCallDepth"/> is rejected at compile time.
    /// </summary>
    private sealed record CallContext(CallContext? Caller, int Target, int CallOffset, int ReturnOffset, OpenFrame? ReturnOpen,
        int ArgumentBase, int ArgumentCount, int Depth);

    /// <summary>
    /// An argument frame opened by 0x10 and not yet closed by 0x11, or (<paramref name="Message"/>) a run of message
    /// parameters not yet consumed by a 0x06 message: its base in <see cref="FieldWorld.Arguments"/> and the values pushed so far.
    /// </summary>
    private readonly record struct OpenFrame(int Base, int Count, bool Message);

    private readonly record struct Site(int Offset, CallContext? Context, OpenFrame? Open);

    private readonly record struct Loop(int Head, int Exit);

    // ---- registration ----------------------------------------------------------------------------------------------

    internal sealed record Registry(Action<EventCompiler>?[] Handlers, string?[] Names, Dictionary<ulong, Action<EventCompiler, EventNativeCall>> Natives,
        Dictionary<ulong, string> NativeNames);

    private static readonly Registry Registered = Register(typeof(EventCompiler).GetMethods(
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));

    /// <summary>
    /// The single registration point: one handler per opcode and one binding per native fingerprint. A second
    /// handler for an opcode or fingerprint, or a handler with the wrong shape, is rejected.
    /// </summary>
    internal static Registry Register(IEnumerable<MethodInfo> methods)
    {
        var handlers = new Action<EventCompiler>?[256];
        var names = new string?[256];
        var owners = new MethodInfo?[256];
        var natives = new Dictionary<ulong, Action<EventCompiler, EventNativeCall>>();
        var nativeNames = new Dictionary<ulong, string>();
        var nativeOwners = new Dictionary<ulong, MethodInfo>();
        foreach (var method in methods)
        {
            if (method.GetCustomAttribute<EventOpcodeAttribute>() is { } opcode)
            {
                if (method.IsStatic || method.ReturnType != typeof(void) || method.GetParameters().Length != 0)
                    throw new InvalidOperationException($"Opcode handler {method.Name} must be a parameterless instance method returning void.");
                if (owners[opcode.Code] is { } previous)
                    throw new InvalidOperationException($"Opcode 0x{opcode.Code:X2} is registered twice: {previous.Name} and {method.Name}.");
                owners[opcode.Code] = method;
                handlers[opcode.Code] = method.CreateDelegate<Action<EventCompiler>>();
                names[opcode.Code] = opcode.Name;
            }
            if (method.GetCustomAttribute<EventNativeAttribute>() is { } native)
            {
                var parameters = method.GetParameters();
                if (method.IsStatic || method.ReturnType != typeof(void) || parameters.Length != 1 || parameters[0].ParameterType != typeof(EventNativeCall))
                    throw new InvalidOperationException($"Native binding {method.Name} must be an instance method taking one EventNativeCall.");
                if (native.Fingerprints.Length == 0) throw new InvalidOperationException($"Native binding {method.Name} lists no fingerprint.");
                var binding = method.CreateDelegate<Action<EventCompiler, EventNativeCall>>();
                foreach (ulong fingerprint in native.Fingerprints)
                {
                    if (nativeOwners.TryGetValue(fingerprint, out var previous))
                        throw new InvalidOperationException($"Native fingerprint {fingerprint:x16} is bound twice: {previous.Name} and {method.Name}.");
                    nativeOwners.Add(fingerprint, method);
                    natives.Add(fingerprint, binding);
                    nativeNames.Add(fingerprint, native.Name);
                }
            }
        }
        return new Registry(handlers, names, natives, nativeNames);
    }

    /// <summary>The name of the handler registered for a statement opcode, or null when none is.</summary>
    public static string? OpcodeName(byte opcode) => Registered.Names[opcode];

    /// <summary>The name of the native behaviour bound to a fingerprint, or null when none is.</summary>
    public static string? NativeName(ulong fingerprint) => Registered.NativeNames.GetValueOrDefault(fingerprint);

    // ---- per-slot state ----------------------------------------------------------------------------------------------

    public EventSlot Slot { get; }
    private readonly int[] _ends;             // instruction end per decoded start offset (0: none)
    private readonly bool[] _interior;        // bytes inside a decoded instruction after its first
    private readonly List<Loop> _loops = new();
    private readonly HashSet<(int From, int To)> _edges = new();
    private readonly HashSet<EventPendingSite> _pending = new();
    private readonly HashSet<EventNativeSite> _unresolved = new();
    private readonly HashSet<EventNativeSite> _resolved = new();

    public IReadOnlyCollection<EventPendingSite> Pending => _pending;
    public IReadOnlyCollection<EventNativeSite> UnresolvedNatives => _unresolved;
    /// <summary>The native call sites compiled by a binding.</summary>
    public IReadOnlyCollection<EventNativeSite> ResolvedNatives => _resolved;

    // ---- per-program state ---------------------------------------------------------------------------------------------

    private readonly List<Instruction> _code = new();
    private readonly List<int> _sites = new();
    private readonly Dictionary<Site, int> _labels = new();
    private readonly List<(int Index, Site Target)> _fixups = new();
    private readonly Stack<Site> _work = new();

    // ---- per-instruction state -----------------------------------------------------------------------------------------

    private Site _site;
    private int _at, _pc;
    private byte _opcode;
    private Site? _next;
    private bool _stops;

    public EventCompiler(EventSlot slot)
    {
        Slot = slot;
        _ends = new int[slot.ValidLength];
        _interior = new bool[slot.ValidLength];
    }

    /// <summary>Compiles every entry of a slot, then its init script. Throws on the first instruction it cannot compile.</summary>
    public static EventScript Compile(EventSlot slot)
    {
        var compiler = new EventCompiler(slot);
        var programs = new Program[slot.Entries.Length + 1];
        var sites = new List<int>[slot.Entries.Length + 1];
        for (int i = 0; i < slot.Entries.Length; i++) { programs[i] = compiler.CompileEntry(slot.Entries[i]); sites[i] = [.. compiler.Sites]; }
        programs[^1] = compiler.CompileEntry(slot.Init);
        sites[^1] = [.. compiler.Sites];
        return new EventScript(slot, programs, compiler.Pending, compiler.UnresolvedNatives, sites);
    }

    private readonly List<(int Offset, byte Opcode, byte[] Bytes)> _listing = new();
    /// <summary>Every instruction compiled so far: its offset, opcode and bytes (for listings in checks).</summary>
    public IReadOnlyList<(int Offset, byte Opcode, byte[] Bytes)> Listing => _listing;

    /// <summary>The script offset of every instruction of the program compiled last, in the order they run.</summary>
    public IReadOnlyList<int> Sites => _sites;

    /// <summary>Compiles the code reached from one entry offset into one flow program.</summary>
    public Program CompileEntry(int entry)
    {
        _code.Clear(); _sites.Clear(); _labels.Clear(); _fixups.Clear(); _work.Clear();
        _at = entry; _opcode = 0;
        if (entry < Slot.CodeStart || entry >= Slot.ValidLength) throw Fail(EventFault.BadTarget, "the entry lies outside the valid script");
        _work.Push(new Site(entry, null, null));
        while (_work.Count > 0)
        {
            var site = _work.Pop();
            if (!_labels.ContainsKey(site)) Run(site);
        }
        var code = CollectionsMarshal.AsSpan(_code);
        foreach (var (index, target) in _fixups)
        {
            int label = _labels[target];
            code[index] = code[index].Operation == FlowOperation.Branch ? new Instruction(code[index].Condition!, label) : new Instruction(FlowOperation.Jump, label);
        }
        return new Program(code);
    }

    /// <summary>Emits a straight run of code from <paramref name="site"/> until it stops or joins code already emitted.</summary>
    private void Run(Site site)
    {
        while (true)
        {
            if (_labels.TryGetValue(site, out int label)) { Emit(new Instruction(FlowOperation.Jump, label)); return; }
            _labels.Add(site, _code.Count);
            _site = site; _at = _pc = site.Offset; _next = null; _stops = false; _opcode = 0;
            if (_at >= Slot.ValidLength) throw Fail(EventFault.BadTarget, "control runs past the slot's valid length");
            if (_interior[_at]) throw Fail(EventFault.BadTarget, "control reaches the middle of another instruction");
            _opcode = U8();
            var handler = Registered.Handlers[_opcode] ?? throw Fail(EventFault.UnknownOpcode, "no handler is registered for this opcode");
            handler(this);
            Decoded();
            _listing.Add((_at, _opcode, Slot.Image.Span[_at.._pc].ToArray()));
            if (_site.Open is { Message: true } && _opcode != 0x0F && _next is not { Open: null })
                throw Fail(EventFault.BadOperand, "message parameters pushed by 0x0F are not consumed by a 0x06 message");
            if (_stops) return;
            site = _next ?? Follow(_pc);
        }
    }

    /// <summary>Records the instruction's extent and rejects one that overlaps another.</summary>
    private void Decoded()
    {
        if (_ends[_at] == _pc) return;
        if (_ends[_at] != 0) throw Fail(EventFault.BadOperand, $"decodes to +0x{_pc:X5} here but to +0x{_ends[_at]:X5} elsewhere");
        for (int x = _at + 1; x < _pc; x++)
            if (_ends[x] != 0) throw Fail(EventFault.BadTarget, $"overlaps the instruction at +0x{x:X5}");
        _ends[_at] = _pc;
        for (int x = _at + 1; x < _pc; x++) _interior[x] = true;
    }

    private EventCompileException Fail(EventFault fault, string reason) => new(fault, Slot.Index, _at, _opcode, reason);

    // ---- operands ------------------------------------------------------------------------------------------------------

    private ReadOnlySpan<byte> Bytes => Slot.Image.Span[..Slot.ValidLength];

    private void Need(int count)
    {
        if (_pc + count > Slot.ValidLength) throw Fail(EventFault.BadOperand, "the operands run past the slot's valid length");
    }

    private byte U8() { Need(1); return Bytes[_pc++]; }
    private ushort U16() { Need(2); ushort value = BinaryPrimitives.ReadUInt16LittleEndian(Bytes[_pc..]); _pc += 2; return value; }
    private short S16() => (short)U16();
    private uint U32() { Need(4); uint value = BinaryPrimitives.ReadUInt32LittleEndian(Bytes[_pc..]); _pc += 4; return value; }

    /// <summary>Reads a u16 code address and returns the slot offset it names, which must lie in the valid script.</summary>
    private int Target()
    {
        ushort address = U16();
        int target = Slot.Offset(address);
        if (target < Slot.CodeStart || target >= Slot.ValidLength)
            throw Fail(EventFault.BadTarget, $"address {address:X4} names +0x{target:X5}, outside the valid script");
        foreach (var loop in _loops)
            if (target > loop.Head && target < loop.Exit && (_at < loop.Head || _at >= loop.Exit))
                throw Fail(EventFault.BadTarget, $"jumps into the body of the loop at +0x{loop.Head:X5}");
        _edges.Add((_at, target));
        return target;
    }

    /// <summary>Reads inline text up to and including its 0x00 terminator and returns the bytes before it.</summary>
    private ReadOnlyMemory<byte> Text()
    {
        int start = _pc;
        while (U8() != 0) { }
        return Slot.Image.Slice(start, _pc - 1 - start);
    }

    // ---- control -------------------------------------------------------------------------------------------------------

    /// <summary>
    /// The site an edge from the current instruction to <paramref name="target"/> continues at, applying the loop rule
    /// (see the class remarks) unless the edge <paramref name="leavesLoop"/>.
    /// </summary>
    private Site Follow(int target, bool leavesLoop = false) => Follow(_at, target, _site.Context, _site.Open, leavesLoop);

    private Site Follow(int source, int target, CallContext? context, OpenFrame? open, bool leavesLoop)
    {
        if (!leavesLoop && InnermostLoop(source) is { } loop && loop.Exit == target) return new Site(loop.Head, context, open);
        return new Site(target, context, open);
    }

    private Loop? InnermostLoop(int offset)
    {
        Loop? innermost = null;
        foreach (var loop in _loops)
            if (offset > loop.Head && offset < loop.Exit && (innermost is not { } inner || loop.Head > inner.Head)) innermost = loop;
        return innermost;
    }

    private void RegisterLoop(int exit)
    {
        if (exit <= _at) throw Fail(EventFault.BadTarget, "a loop's exit must follow its head");
        foreach (var loop in _loops)
        {
            if (loop.Head == _at) return;
            bool overlaps = _at > loop.Head && _at < loop.Exit && exit > loop.Exit || loop.Head > _at && loop.Head < exit && loop.Exit > exit;
            if (overlaps) throw Fail(EventFault.BadTarget, $"overlaps the loop at +0x{loop.Head:X5}");
        }
        foreach (var (from, to) in _edges)
            if (to > _at && to < exit && (from < _at || from >= exit))
                throw Fail(EventFault.BadTarget, $"+0x{from:X5} jumps into this loop's body");
        _loops.Add(new Loop(_at, exit));
    }

    // ---- emission ------------------------------------------------------------------------------------------------------

    private void Emit(Instruction instruction) { _code.Add(instruction); _sites.Add(_at); }

    /// <summary>Runs <paramref name="effect"/> on the world.</summary>
    private void Effect(Action<FieldWorld> effect) => Emit(new Instruction(effect));

    /// <summary>Continues when <paramref name="condition"/> is non-zero; otherwise continues at <paramref name="whenZero"/>.</summary>
    private void Branch(Func<FieldWorld, int> condition, Site whenZero)
    {
        _fixups.Add((_code.Count, whenZero));
        Emit(new Instruction(world => condition(world) != 0, 0));
        _work.Push(whenZero);
    }

    /// <summary>Continues at <paramref name="site"/> instead of the next instruction.</summary>
    private void Goto(Site site) => _next = site;

    /// <summary>Ends the program.</summary>
    private void End()
    {
        Emit(new Instruction(FlowEndReason.Complete));
        _stops = true;
    }

    /// <summary>
    /// The decode-only hook of an opcode whose behaviour is not implemented yet. It compiles to an effect that faults the
    /// program with the instruction's location, and the site is listed in <see cref="Pending"/>.
    /// </summary>
    private void NotImplemented(string what)
    {
        var site = new EventPendingSite(Slot.Index, _at, _opcode, what);
        _pending.Add(site);
        string message = $"STGEVT slot {site.Slot} +0x{site.Offset:X5} opcode 0x{site.Opcode:X2} ({what}) is decoded but not implemented.";
        Effect(_ => throw new InvalidOperationException(message));
    }
}
