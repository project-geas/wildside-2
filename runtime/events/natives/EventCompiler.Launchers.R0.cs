// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-0 natives (fingerprints ≡ 0 mod 5). Each behaviour was established by reading the routine's code (the
/// user's allowed last resort), written independently, and checked against the arguments the scripts pass. State lives
/// in <c>FieldOverlay.Launchers.R0.cs</c> and <c>FieldOverlay.Effects.R0.cs</c>.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>Slot 81's routine (8 sites, no arguments): see <see cref="FieldOverlay.SetSlot81Record"/>. Returns nothing meaningful.</summary>
    [EventNative("slot81.record_from_var9", 0x7b42d9cd57d5d3d0)]
    private void Slot81RecordFromVar9(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.SetSlot81Record(world));

    /// <summary>
    /// The light object's progress clear (5 sites in slots 56, 57, 58, 59 and 65, no arguments): <see cref="FieldOverlay.ObjectProgress"/>
    /// = 0. The routine's value is the upper half of the word's address, which is not meaningful.
    /// </summary>
    [EventNative("overlay.object_progress_clear", 0x6cf7d3d420a74437)]
    private void ObjectProgressClear(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.ObjectProgress = 0);

    /// <summary>Slot 3's task 18 toggle (2 sites, task 18): see <see cref="FieldOverlay.ToggleSlot3Task"/>.</summary>
    [EventNative("slot3.task18_toggle", 0x43c08f200c819218)]
    private void Slot3Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot3Task(a[0]));

    /// <summary>Slot 112's render point (2 sites, opcode 0x12): see <see cref="FieldWorld.PlaceRenderPointB"/>; its value goes to the result register.</summary>
    [EventNative("render.place_point_b", 0x0c8cde645015eec5)]
    private void RenderPlacePointB(EventNativeCall call) => NativeValue(call, 3, (world, a) => world.PlaceRenderPointB(a[0], a[1], a[2]));

    /// <summary>Slot 2's task 8 start (1 site): see <see cref="FieldOverlay.StartSlot2Task"/>.</summary>
    [EventNative("slot2.task8_start", 0x166845c98c73f513)]
    private void Slot2Start(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.StartSlot2Task(a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>Slot 4's task 14 toggle (1 site, (14, 1, 60, 10)): see <see cref="FieldOverlay.ToggleSlot4Task"/>.</summary>
    [EventNative("slot4.task14_toggle", 0x0bc68a1986836a11)]
    private void Slot4Toggle(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.ToggleSlot4Task(a[0], a[1], a[2], a[3]));

    /// <summary>Slot 69's task 6 toggle (1 site): see <see cref="FieldOverlay.ToggleSlot69Task"/>.</summary>
    [EventNative("slot69.fly_off_toggle", 0xf3ce41566ea570ee)]
    private void Slot69Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot69Task(a[0]));

    /// <summary>Slot 76's leader restore (1 site): see <see cref="FieldOverlay.RestoreSlot76Leader"/>.</summary>
    [EventNative("slot76.leader_restore", 0x4bde9ee66b9706ec)]
    private void Slot76LeaderRestore(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.RestoreSlot76Leader(world));

    /// <summary>Slot 53's zone test (1 site): see <see cref="FieldWorld.LeaderInSlot53Zone"/>. Its value is not meaningful.</summary>
    [EventNative("slot53.leader_zone", 0xc59db175222c6215)]
    private void Slot53LeaderZone(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.LeaderInSlot53Zone());

    /// <summary>Slot 35's routine (1 site, opcode 0x12): see <see cref="FieldWorld.ClearActor36Word1E"/>.</summary>
    [EventNative("slot35.actor36_word1e_clear", 0xdbcf198538a733bb)]
    private void ClearActor36Word1E(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.ClearActor36Word1E());

    /// <summary>
    /// Slot 80's order check 0x77ccf2763d46a9ed (1 site): var[0] = 0; when slot 80's effect list is full (its count,
    /// <see cref="FieldOverlay.EffectCount"/>, is 6), var[0] = 1 at the first entry whose actor
    /// (<see cref="FieldOverlay.EffectActors"/>) differs from the slot's table of six halfwords and 2 when all match. The
    /// table's address is built by the routine's fourth and fifth instructions (lui, addiu) and it is read from the
    /// installed slot when the call is compiled.
    /// </summary>
    [EventNative("slot80.order_check", 0x77ccf2763d46a9ed)]
    private void Slot80OrderCheck(EventNativeCall call)
    {
        var image = Slot.Image.Span;
        uint lui = BinaryPrimitives.ReadUInt32LittleEndian(image[(int)(call.Address + 0x0C - EventSlot.Base)..]);
        uint addiu = BinaryPrimitives.ReadUInt32LittleEndian(image[(int)(call.Address + 0x10 - EventSlot.Base)..]);
        if (lui >> 26 != 15 || addiu >> 26 != 9) throw Fail(EventFault.BadOperand, $"slot80.order_check at {call.Address:X8} does not build its table address");
        int table = (int)(unchecked((lui << 16) + (uint)(short)addiu) - EventSlot.Base);
        if (table < EventSlot.ScriptStart || table + 12 > Slot.ValidLength) throw Fail(EventFault.BadOperand, "slot80.order_check's table lies outside the slot's valid image");
        var order = new short[6];
        for (int i = 0; i < order.Length; i++) order[i] = BinaryPrimitives.ReadInt16LittleEndian(image[(table + 2 * i)..]);
        NativeEffect(call, 0, (world, _) =>
        {
            world.Variables[0] = 0;
            if (world.Overlay.EffectCount != 6) return;
            for (int i = 0; i < order.Length; i++)
                if (world.Overlay.EffectActors[i] != order[i]) { world.Variables[0] = 1; return; }
            world.Variables[0] = 2;
        });
    }

    /// <summary>
    /// Slot 43's drip_emitter_add(task, position, wind) (12 sites, task 14): see <see cref="FieldOverlay.AddDripEmitter"/>.
    /// Both pointers are script addresses (expression 0x15); the routine reads three halfwords at the first and two at
    /// the second, which are read from the installed slot's image.
    /// </summary>
    [EventNative("slot43.drip_emitter_add", 0x589a9536971063bd)]
    private void DripEmitterAdd(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 3, (world, a) =>
        {
            var position = ScriptData(slot, a[1], 6, "slot43.drip_emitter_add");
            var wind = ScriptData(slot, a[2], 4, "slot43.drip_emitter_add");
            world.Overlay.AddDripEmitter(world, a[0], BinaryPrimitives.ReadInt16LittleEndian(position), BinaryPrimitives.ReadInt16LittleEndian(position[2..]),
                BinaryPrimitives.ReadInt16LittleEndian(position[4..]), BinaryPrimitives.ReadInt16LittleEndian(wind), BinaryPrimitives.ReadInt16LittleEndian(wind[2..]));
        });
    }

    /// <summary>Slot 76's shell toggle (10 sites, task 8): see <see cref="FieldOverlay.ToggleShell"/>.</summary>
    [EventNative("slot76.shell_toggle", 0x6cbbed6cc3192d7d)]
    private void ShellToggle(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.ToggleShell(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>
    /// Slot 102's task 3 toggle (2 sites: 3, script address 0x63B4, 4, 340, 40): see <see cref="FieldOverlay.ToggleSlot102Task"/>.
    /// The routine copies four bytes from the script address (expression 0x15).
    /// </summary>
    [EventNative("slot102.task3_toggle", 0x02e47888706eb4e3)]
    private void Slot102Toggle(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 5, (world, a) => world.Overlay.ToggleSlot102Task(a[0], ScriptData(slot, a[1], 4, "slot102.task3_toggle"), a[2], a[4]));
    }

    /// <summary>
    /// camera_path(task, keys) (4 sites in slots 2, 3, 66 and 70): see <see cref="FieldOverlay.StartCameraPath"/>. The
    /// keys are read at the script address (expression 0x15): a count n, n keys of six halfwords and the speed, when the
    /// task starts, as the routine reads them.
    /// </summary>
    [EventNative("camera.path_start", 0xf52c107c18a7e056)]
    private void CameraPathStart(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) =>
        {
            if (world.Overlay.FindTask(a[0]) >= 0) return;
            int count = Math.Clamp((int)BinaryPrimitives.ReadInt16LittleEndian(ScriptData(slot, a[1], 2, "camera.path_start")), 0, FieldOverlay.CameraPathCapacity);
            var bytes = ScriptData(slot, a[1], 2 * (2 + 6 * count), "camera.path_start");
            var path = new short[2 + 6 * count];
            for (int i = 0; i < path.Length; i++) path[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes[(2 * i)..]);
            world.Overlay.StartCameraPath(a[0], path);
        });
    }

    /// <summary>
    /// The bytes at a script address a native routine reads (an expression 0x15 value passed as a pointer), from the
    /// installed slot's image; an address outside the slot's valid image, or an odd one (the routines load halfwords),
    /// faults.
    /// </summary>
    private static ReadOnlySpan<byte> ScriptData(EventSlot slot, int address, int length, string routine)
    {
        int offset = EventSlot.OffsetOf((ushort)address);
        if (offset < EventSlot.ScriptStart || offset + length > slot.ValidLength || (offset & 1) != 0)
            throw new InvalidOperationException($"{routine}: {length} bytes at {address:X4} lie outside slot {slot.Index}'s valid image or are unaligned");
        return slot.Image.Span.Slice(offset, length);
    }
}
