// SPDX-License-Identifier: AGPL-3.0-only
using System.Buffers.Binary;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition R3: slot 31's selection routines (state and evidence in <c>FieldOverlay.Slot31R3.cs</c>). Each exists only
/// in slot 31; the select routine's two tables are the slot data's, read here at compile time.
/// </summary>
public sealed partial class EventCompiler
{
    private void RequireSlot31(string routine)
    {
        if (Slot.Index != 31) throw Fail(EventFault.BadOperand, $"{routine} is linked at slot 31's globals, not in slot {Slot.Index}");
    }

    /// <summary>select(actor): see <see cref="FieldOverlay.SelectSlot31"/>.</summary>
    [EventNative("slot31.select", 0xcae018af92e556fc)]
    private void Slot31Select(EventNativeCall call)
    {
        RequireSlot31("select");
        var image = Slot.Image.Span;
        // The code table (36 bytes, actors 46..81; 0x8014A6F8) and the colour pairs (six 8-byte pairs; 0x801573F8), at the
        // addresses the routine's own lui/addiu pairs build.
        int codes = Slot.BuiltAddress(call.Address + 0x08, call.Address + 0x0C, 36), pairs = Slot.BuiltAddress(call.Address + 0x110, call.Address + 0x11C, 48);
        if (codes + 36 > Slot.ValidLength || pairs + 48 > Slot.ValidLength) throw Fail(EventFault.BadOperand, "slot 31's select tables lie outside its valid image");
        byte[] table = image.Slice(codes, 36).ToArray();
        var colours = new (int A, int B)[6];
        for (int i = 0; i < colours.Length; i++)
            colours[i] = (BinaryPrimitives.ReadInt32LittleEndian(image[(pairs + 8 * i)..]), BinaryPrimitives.ReadInt32LittleEndian(image[(pairs + 8 * i + 4)..]));
        NativeEffect(call, 1, (world, a) =>
        {
            if (world.Overlay.SelectSlot31(world, table, colours, a[0]) is { } value) world.Result = value;
        });
    }

    /// <summary>selection_task(task): see <see cref="FieldOverlay.StartSlot31Selection"/>.</summary>
    [EventNative("slot31.selection_task", 0x06e454adc417771d)]
    private void Slot31SelectionTask(EventNativeCall call)
    {
        RequireSlot31("selection_task");
        NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot31Selection(world, a[0]));
    }

    /// <summary>set_code(code): see <see cref="FieldOverlay.SetSlot31Code"/>; its value goes to the result register.</summary>
    [EventNative("slot31.set_code", 0xef1a6e9e46d5ddba)]
    private void Slot31SetCode(EventNativeCall call)
    {
        RequireSlot31("set_code");
        NativeValue(call, 1, (world, a) => world.Overlay.SetSlot31Code(a[0]));
    }

    /// <summary>glow_task(task): see <see cref="FieldOverlay.StartSlot31Glow"/>.</summary>
    [EventNative("slot31.glow_task", 0x371a251f2ec824c0)]
    private void Slot31GlowTask(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot31Glow(a[0]));

    /// <summary>light_task(task): see <see cref="FieldOverlay.StartSlot31Light"/>.</summary>
    [EventNative("slot31.light_task", 0x1ca3c730c337f677)]
    private void Slot31LightTask(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot31Light(world, a[0]));

    /// <summary>carry_task(task, actor, distance, frames): see <see cref="FieldOverlay.StartSlot31Carry"/>.</summary>
    [EventNative("slot31.carry_task", 0x421af59982c0ff0b)]
    private void Slot31CarryTask(EventNativeCall call) =>
        NativeEffect(call, 4, (world, a) => world.Overlay.StartSlot31Carry(world, a[0], a[1], a[2], a[3]));
}
