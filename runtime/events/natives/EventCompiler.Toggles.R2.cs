// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-R2 single-slot task toggles and small tests (fingerprints ≡ 2 mod 5). Each behaviour was established by
/// reading the routine's code (the user's allowed last resort, local disassembly of the slot routine only), written
/// independently and checked against the arguments the scripts pass. State lives in <c>FieldOverlay.Toggles.R2.cs</c>.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>
    /// Ten more copies of name_card(task, picture) (slots 11, 24, 31, 35, 37, 47, 56, 66, 79 and 82; 11 sites): the same
    /// instructions and constants as the bound copies, with their own link addresses (the flag 1017 test, the start and
    /// the globals phase 0, hold 0, columns 0..1, top 88, x 32 and the picture), so <see cref="FieldOverlay.StartNameCard"/>.
    /// </summary>
    [EventNative("name_card.copies", 0xe097b34d7157d1d9, 0x9704072d3200b248, 0xb193126fede5a927, 0x1a2605d577ffa18c, 0xccf423b26fa235c8,
        0x6644a1b1d49134e6, 0x1a0537ae9f1463b8, 0x28bbc2a438e4eb99, 0x440d6e93fd2f2340, 0x50f96e435f1c9a1d)]
    private void NameCardCopies(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartNameCard(world, a[0], a[1]));

    /// <summary>
    /// Two more copies of C0124(task, a, b) (slots 32 and 84, 2 sites each, (task, 320, 256)): the same code with their
    /// own link addresses, so <see cref="FieldOverlay.StartSlot124Task"/>; their handler is C0124's (0x5c933211b357f921).
    /// </summary>
    [EventNative("slot124.task_copies", 0xfde253a1cc4cdb5a, 0xb287e9c9e0979056)]
    private void Slot124TaskCopies(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartSlot124Task(world, a[0], a[1], a[2]));

    /// <summary>slot25.start_unless_1015(task) (2 sites, task 24): unless flag 1015 is set, starts the task in the first free record (no check that it runs).</summary>
    [EventNative("slot25.start_unless_1015", 0xddb4b53fc64e33cd)]
    private void Slot25StartUnless1015(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        if (world.Flags[1015] == 0) world.Overlay.StartTask(a[0]);
    });

    /// <summary>slot32.words_toggle(task, a, b, c, d): see <see cref="FieldOverlay.ToggleSlot32Words"/>. 2 sites.</summary>
    [EventNative("slot32.words_toggle", 0x6b5a727af62e6948)]
    private void Slot32WordsToggle(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.ToggleSlot32Words(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>slot33.leader_in_area(): see <see cref="FieldWorld.LeaderInSlot33Area"/>; to the result register. 2 sites.</summary>
    [EventNative("slot33.leader_in_area", 0x0fc3803457522cd1)]
    private void Slot33LeaderInArea(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.LeaderInSlot33Area());

    /// <summary>slot38.words_toggle(task, a, b, c, d): see <see cref="FieldOverlay.ToggleSlot38Words"/>. 2 sites.</summary>
    [EventNative("slot38.words_toggle", 0x7cfb6bd3f557a2dc)]
    private void Slot38WordsToggle(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.ToggleSlot38Words(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>slot46.phases_toggle(task, value): see <see cref="FieldOverlay.ToggleSlot46Phases"/>. 2 sites.</summary>
    [EventNative("slot46.phases_toggle", 0x172e3c3f3c8318be)]
    private void Slot46PhasesToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot46Phases(a[0], a[1]));

    /// <summary>
    /// slot48.actor_clear(actor) (2 sites, actors 35 and 82): the looked-up actor's (id as 16 bits)
    /// <see cref="FieldActor.Byte59"/>, <see cref="FieldActor.Byte49"/> and <see cref="FieldActor.Word4A"/> clear. The
    /// routine's value is an address and not meaningful.
    /// </summary>
    [EventNative("slot48.actor_clear", 0xe4af7293352f4667)]
    private void Slot48ActorClear(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        actor.Byte59 = 0; actor.Byte49 = 0; actor.Word4A = 0;
    });

    /// <summary>slot60.colour_toggle(task, a, b, red, green, blue): see <see cref="FieldOverlay.ToggleSlot60Colour"/>. 2 sites.</summary>
    [EventNative("slot60.colour_toggle", 0xb2e446aafb19b6a8)]
    private void Slot60ColourToggle(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.ToggleSlot60Colour(a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>slot66.offset_toggle(task, value): see <see cref="FieldOverlay.ToggleSlot66Offset"/>. 2 sites.</summary>
    [EventNative("slot66.offset_toggle", 0xf323e28b1213836f)]
    private void Slot66OffsetToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot66Offset(a[0], a[1]));

    /// <summary>slot70.entries_toggle(task, value): see <see cref="FieldOverlay.ToggleSlot70Entries"/>. 2 sites.</summary>
    [EventNative("slot70.entries_toggle", 0xf83fa9e431b7e472)]
    private void Slot70EntriesToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot70Entries(a[0], a[1]));

    /// <summary>slot81.stop(task): see <see cref="FieldOverlay.StopSlot81"/>. 2 sites.</summary>
    [EventNative("slot81.stop", 0xab4e5e8949ef6eaf)]
    private void Slot81Stop(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StopSlot81(world, a[0]));

    /// <summary>slot84.start(task): see <see cref="FieldOverlay.StartSlot84"/>. 2 sites.</summary>
    [EventNative("slot84.start", 0x7cd40f3df64add59)]
    private void Slot84Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot84(a[0]));

    /// <summary>slot88.point_toggle(task, a, b, c): see <see cref="FieldOverlay.ToggleSlot88Point"/>. 2 sites.</summary>
    [EventNative("slot88.point_toggle", 0x002cfa2cc9587f80)]
    private void Slot88PointToggle(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.ToggleSlot88Point(a[0], a[1], a[2], a[3]));

    /// <summary>slot105.start(task): see <see cref="FieldOverlay.StartSlot105"/>. 2 sites.</summary>
    [EventNative("slot105.start", 0xff58e51e21bd78ee)]
    private void Slot105Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot105(a[0]));

    /// <summary>slot108.value_toggle(task, value): see <see cref="FieldOverlay.ToggleSlot108Value"/>. 2 sites.</summary>
    [EventNative("slot108.value_toggle", 0xc4dccab28e5a356a)]
    private void Slot108ValueToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot108Value(a[0], a[1]));

    /// <summary>slot108.words_toggle(task, a, b, c, d): see <see cref="FieldOverlay.ToggleSlot108Words"/>. 2 sites.</summary>
    [EventNative("slot108.words_toggle", 0xbf4197a43cb5a3b1)]
    private void Slot108WordsToggle(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.ToggleSlot108Words(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>slot113.entries_toggle(task): see <see cref="FieldOverlay.ToggleSlot113Entries"/>. 2 sites.</summary>
    [EventNative("slot113.entries_toggle", 0x3f67051bf9659447)]
    private void Slot113EntriesToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot113Entries(a[0]));

    /// <summary>slot114.start(task): see <see cref="FieldOverlay.StartSlot114"/>. 2 sites.</summary>
    [EventNative("slot114.start", 0x5513314c03833e1b)]
    private void Slot114Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot114(a[0]));

    /// <summary>
    /// The slot 35 light launcher called from scripts, (task, points) (3 sites, every one (11, 0)): see
    /// <see cref="FieldOverlay.StartSlot35Light"/>. A running light stops before the points are read, which is what these
    /// calls do after the room setup (C0081) started it. Otherwise the routine copies 16 bytes from the points address:
    /// a script data address (expression 0x15) is read from the slot; address 0 would copy the first 16 bytes of the
    /// console's RAM, which are not established, and faults.
    /// </summary>
    [EventNative("slot35.light", 0x5e0283ac0af0b84a)]
    private void Slot35Light(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) =>
        {
            if (world.Overlay.FindTask(a[0]) >= 0) { world.Overlay.StartSlot35Light(a[0], default); return; }
            if (a[1] == 0) throw new System.InvalidOperationException("the slot 35 light would copy its points from address 0");
            int offset = EventSlot.OffsetOf((ushort)a[1]);
            if (offset < EventSlot.ScriptStart || offset + 16 > slot.ValidLength)
                throw new System.InvalidOperationException($"the slot 35 light's points at {a[1]:X4} lie outside slot {slot.Index}'s valid image");
            var points = new short[8];
            for (int i = 0; i < 8; i++) points[i] = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(slot.Image.Span[(offset + 2 * i)..]);
            world.Overlay.StartSlot35Light(a[0], points);
        });
    }

    /// <summary>slot116.toggle(task): see <see cref="FieldOverlay.ToggleSlot116"/>. 2 sites.</summary>
    [EventNative("slot116.toggle", 0xc6a6d830c888bedf)]
    private void Slot116Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot116(a[0]));
}
