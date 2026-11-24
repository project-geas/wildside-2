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

    /// <summary>slot31.stop_all() (1 site): every task record's id clears, as <see cref="FieldOverlay.StopAllTasks"/>.</summary>
    [EventNative("slot31.stop_all", 0xdfbb97547cc57428)]
    private void Slot31StopAll(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.StopAllTasks());

    /// <summary>slot39.heal_character_1() (1 site): character 1's <see cref="FieldCharacter.Hp"/> = its <see cref="FieldCharacter.MaxHp"/> (G+0xB8 = G+0xBC).</summary>
    [EventNative("slot39.heal_character_1", 0xb4f57ba8ff000baa)]
    private void Slot39HealCharacter1(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Characters[1].Hp = world.Characters[1].MaxHp);

    /// <summary>slot93.field_cc_1() (1 site): <see cref="FieldWorld.FieldStateCC"/> = 1.</summary>
    [EventNative("slot93.field_cc_1", 0x3b9c16750416ad45)]
    private void Slot93FieldCC(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.FieldStateCC = 1);

    /// <summary>slot119.field_mode_200() (1 site): bit 0x200 of <see cref="FieldWorld.FieldMode"/> is set.</summary>
    [EventNative("slot119.field_mode_200", 0x5d6657e0532d3f37)]
    private void Slot119FieldMode(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.FieldMode |= 0x200);

    /// <summary>slot46.bytes_2() (1 site): the nine <see cref="FieldOverlay.Slot46Bytes"/> become 2.</summary>
    [EventNative("slot46.bytes_2", 0x5e430a78bb5a60da)]
    private void Slot46Bytes2(EventNativeCall call) => NativeEffect(call, 0, (world, _) => System.Array.Fill(world.Overlay.Slot46Bytes, (byte)2));

    /// <summary>slot46.tables_clear() (1 site): <see cref="FieldOverlay.Slot46Table"/> and <see cref="FieldOverlay.Slot46Table2"/> become 0.</summary>
    [EventNative("slot46.tables_clear", 0x93ee8acf4eae0bb3)]
    private void Slot46TablesClear(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        System.Array.Clear(world.Overlay.Slot46Table);
        System.Array.Clear(world.Overlay.Slot46Table2);
    });

    /// <summary>slot33.level_lower(n) (1 site, n = 8): <see cref="FieldOverlay.Slot33Level"/> loses n and is clamped to 0..255.</summary>
    [EventNative("slot33.level_lower", 0x7827ba2efe25b211)]
    private void Slot33LevelLower(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.Slot33Level = System.Math.Clamp(world.Overlay.Slot33Level - a[0], 0, 255));

    /// <summary>slot38.yaw_eighth_to_var(i) (1 site): var[i] = the camera's yaw target / 512, toward zero.</summary>
    [EventNative("slot38.yaw_eighth_to_var", 0xa2554caa4bd685de)]
    private void Slot38YawToVar(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Variables[a[0]] = world.Camera.YawTarget / 512);

    /// <summary>slot59.start(task) (1 site): starts the task in the first free record (no check that it runs) and then clears <see cref="FieldOverlay.Slot59Word"/>.</summary>
    [EventNative("slot59.start", 0x4a4e502412a71f3f)]
    private void Slot59Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        if (world.Overlay.StartTask(a[0]) >= 0) world.Overlay.Slot59Word = 0;
    });

    /// <summary>slot24.block78_clear() (1 site): see <see cref="FieldWorld.ClearFieldBlock78"/>.</summary>
    [EventNative("slot24.block78_clear", 0x89eaa117f95d502d)]
    private void Slot24Block78Clear(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.ClearFieldBlock78());

    /// <summary>slot110.start_36(task) (1 site): <see cref="FieldOverlay.StartSeeded"/> with +0x04 = 36.</summary>
    [EventNative("slot110.start_36", 0x7daa3ae0fefb3b56)]
    private void Slot110Start36(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSeeded(a[0], 36));

    /// <summary>slot114.start_28672(task) (1 site): starts the task in the first free record and, only then, <see cref="FieldOverlay.Slot114WordB"/> = 28672.</summary>
    [EventNative("slot114.start_28672", 0xb37cf92e191f171e)]
    private void Slot114Start28672(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        if (world.Overlay.StartTask(a[0]) >= 0) world.Overlay.Slot114WordB = 28672;
    });

    /// <summary>
    /// Two starts that clear the record (slot 54 0xc9f839942e3a7c32 and slot 102 0x67c4c954a04ac02f, 1 site each):
    /// <see cref="FieldOverlay.StartSeeded"/> with +0x04..+0x0E = 0. With no free record retail writes past the table or
    /// through a null pointer, which is not modelled.
    /// </summary>
    [EventNative("task.start_cleared", 0xc9f839942e3a7c32, 0x67c4c954a04ac02f)]
    private void TaskStartCleared(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSeeded(a[0], 0, 0, 0, 0, 0, 0));

    /// <summary>slot39.take_character_words() (1 site): see <see cref="FieldWorld.TakeCharacterWords"/>.</summary>
    [EventNative("slot39.take_character_words", 0xaed1c9294c4014ed)]
    private void Slot39TakeCharacterWords(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.TakeCharacterWords());

    /// <summary>slot3.box_clear(actor) (1 site, actor 48): the actor's box sizes become 0. Its value is an address and not meaningful.</summary>
    [EventNative("slot3.box_clear", 0x604916a800ed8df5)]
    private void Slot3BoxClear(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.BoxSizeX = 0; actor.BoxSizeY = 0; actor.BoxSizeZ = 0;
    });

    /// <summary>slot41.ramp(task, rising, frames, hold) (1 site): slot 41's copy of slot 3's ramp launcher (only link addresses differ), so <see cref="FieldOverlay.ToggleRamp"/>.</summary>
    [EventNative("slot41.ramp", 0x65d379b856d8df5f)]
    private void Slot41Ramp(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.ToggleRamp(a[0], a[1], a[2], a[3]));

    /// <summary>slot3.box_61() (1 site): actor 61's box sizes become 16, 32, 16 and its box offset 0, 0, 0. Its value is an address and not meaningful.</summary>
    [EventNative("slot3.box_61", 0xc3535f375dfaf4bb)]
    private void Slot3Box61(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        var actor = world.Actor(61);
        actor.BoxSizeX = 16; actor.BoxSizeZ = 16; actor.BoxSizeY = 32;
        actor.BoxOffsetX = 0; actor.BoxOffsetY = 0; actor.BoxOffsetZ = 0;
    });

    /// <summary>
    /// slot19.field_state_64() (1 site; its three arguments are not read): <see cref="FieldWorld.FieldState64"/> = 1,
    /// <see cref="FieldWorld.FieldState6C"/> = 1, <see cref="FieldWorld.FieldState6A"/> = 8 and
    /// <see cref="FieldWorld.FieldState66"/> = <see cref="FieldWorld.LeaderByte15"/>.
    /// </summary>
    [EventNative("slot19.field_state_64", 0x7f612cd3d35e3b63)]
    private void Slot19FieldState64(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        world.FieldState64 = 1; world.FieldState6C = 1; world.FieldState6A = 8; world.FieldState66 = world.LeaderByte15;
    });

    /// <summary>slot27.actor_box(actor, x, y, z) (1 site): the actor's box sizes take the low bytes and bits 0x10001 of its <see cref="FieldActor.Flags"/> are set. Its value is not meaningful.</summary>
    [EventNative("slot27.actor_box", 0x7a92c1bb6102ea42)]
    private void Slot27ActorBox(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.BoxSizeX = (byte)a[1]; actor.BoxSizeY = (byte)a[2]; actor.BoxSizeZ = (byte)a[3];
        actor.Flags |= 0x10001;
    });

    /// <summary>slot31.toggle_cleared(task) (1 site): stops the task when it runs, otherwise <see cref="FieldOverlay.StartSeeded"/> with +0x04 = 0.</summary>
    [EventNative("slot31.toggle_cleared", 0x696dae9dc5215b33)]
    private void Slot31ToggleCleared(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        int record = world.Overlay.FindTask(a[0]);
        if (record >= 0) world.Overlay.Tasks[record] = 0;
        else world.Overlay.StartSeeded(a[0], 0);
    });

    /// <summary>slot33.scale_47() (1 site): actor 47's model scale becomes 4096, 4096, 5120. Its value is not meaningful.</summary>
    [EventNative("slot33.scale_47", 0x69ec9f363f2ca77c)]
    private void Slot33Scale47(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        var actor = world.Actor(47);
        actor.ScaleX = 4096; actor.ScaleY = 4096; actor.ScaleZ = 5120;
    });

    /// <summary>slot51.toggle(task) (1 site): <see cref="FieldOverlay.ToggleSeeded"/> with +0x04.. = 0, -2048, 256, 0, 0, 0.</summary>
    [EventNative("slot51.toggle_seeded", 0x4ce9f342857cce51)]
    private void Slot51ToggleSeeded(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSeeded(a[0], 0, -2048, 256, 0, 0, 0));

    /// <summary>slot51.touched_id_to_var(i) (1 site): see <see cref="FieldWorld.LeaderTouchedIdToVar"/>.</summary>
    [EventNative("slot51.touched_id_to_var", 0x85dec0a0aa849d4c)]
    private void Slot51TouchedId(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.LeaderTouchedIdToVar(a[0]));

    /// <summary>slot53.party_words(table) (1 site, a script data address): see <see cref="FieldWorld.Slot53PartyWords"/>; to the result register.</summary>
    [EventNative("slot53.party_words", 0x3760dbc10521cdd3)]
    private void Slot53PartyWords(EventNativeCall call)
    {
        var slot = Slot;
        NativeValue(call, 1, (world, a) => world.Slot53PartyWords(ScriptData(slot, a[0], 4)));
    }

    /// <summary>slot68.start(task, data) (1 site, a script data address): see <see cref="FieldOverlay.StartSlot68"/>.</summary>
    [EventNative("slot68.start", 0x76c78dacdd1ab25c)]
    private void Slot68Start(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot68(a[0], ScriptData(slot, a[1], 8)));
    }

    /// <summary>The slot data a script data address (expression 0x15) names, from there to the end of the valid image; fewer than <paramref name="least"/> bytes fault.</summary>
    private static System.ReadOnlySpan<byte> ScriptData(EventSlot slot, int address, int least)
    {
        int offset = EventSlot.OffsetOf((ushort)address);
        if (offset < EventSlot.ScriptStart || offset + least > slot.ValidLength)
            throw new System.InvalidOperationException($"script data at {address:X4} lies outside slot {slot.Index}'s valid image");
        return slot.Image.Span[offset..slot.ValidLength];
    }

    /// <summary>slot39.actor_toggle(task, actor): see <see cref="FieldOverlay.ToggleSlot39Actor"/>. 2 sites.</summary>
    [EventNative("slot39.actor_toggle", 0xc87533b2ae2d47d8)]
    private void Slot39ActorToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot39Actor(world, a[0], a[1]));

    /// <summary>slot31.shade_toggle(task): see <see cref="FieldOverlay.ToggleSlot31Shade"/>. 2 sites.</summary>
    [EventNative("slot31.shade_toggle", 0x82a8523fc932bbc9)]
    private void Slot31ShadeToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot31Shade(world, a[0]));

    /// <summary>slot116.toggle(task): see <see cref="FieldOverlay.ToggleSlot116"/>. 2 sites.</summary>
    [EventNative("slot116.toggle", 0xc6a6d830c888bedf)]
    private void Slot116Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot116(a[0]));
}
