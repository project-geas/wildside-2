// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;
using System.Buffers.Binary;
using Wol.Engine.Flow;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Native routines that start display tasks: name cards, colour-table (VRAM) tasks and screen effects. Each binding
/// names the behaviour's fingerprints and was established by reading the routine's code (the user's allowed last
/// resort) unless its doc comment says otherwise.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>colour_grid_toggle(task), 46 sites in slots 10 and 14: see <see cref="FieldOverlay.ToggleColourGrid"/>.</summary>
    [EventNative("display.colour_grid", 0xf73f1413d176b797)]
    private void ColourGridToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleColourGrid(world, a[0]));

    /// <summary>pulse_toggle(task): see <see cref="FieldOverlay.TogglePulse"/>. Slots 10, 17 and 49.</summary>
    [EventNative("pulse.toggle", 0xb5fcc2c6cf63c873)]
    private void PulseToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.TogglePulse(world, a[0]));

    /// <summary>
    /// clear_palette_rows(n): VRAM rows 480 + n and 481 + n, x 0..255, are filled with 0x8000 (black with the
    /// semi-transparency bit), a <see cref="ClutOperation.Fill"/>. Slots 19, 27, 66 and 78 call it with 0 or 1.
    /// </summary>
    [EventNative("vram.clear_palette_rows", 0x72e5b438d6e8273e)]
    private void ClearPaletteRows(EventNativeCall call) => Emit(new Instruction(world =>
    {
        var fill = new ClutEdit(0, ClutEdit.FirstRow + call.Evaluate(world, 1)[0], 256, 2, ClutOperation.Fill, 0x8000);
        return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.EditClut(fill));
    }));

    /// <summary>C0109 render_mode_set(): see <see cref="FieldWorld.Render17D"/>; the routine reads no argument.</summary>
    [EventNative("render_mode_set", 0xa7589940ecb0984c)]
    private void RenderModeSet(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        world.Render15136 = 2; world.Render17E = 1; world.Render17D = 5;
    });

    /// <summary>
    /// C0086 palette_mask_toggle(task): see <see cref="FieldOverlay.TogglePalettePulse"/>; when it starts the task,
    /// the routine masks the palettes <see cref="FieldOverlay.PulsePalettes"/> (<see cref="IFieldStage.EditClut"/>).
    /// Video memory is the stage's, so the call is a presented command.
    /// </summary>
    [EventNative("palette_mask_toggle", 0x164274dd5ceb5b63)]
    private void PaletteMaskToggle(EventNativeCall call)
    {
        Emit(new Instruction(world =>
        {
            bool masks = world.Overlay.TogglePalettePulse(call.Evaluate(world, 1)[0]);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
            {
                if (masks) stage.EditClut(FieldOverlay.PulsePalettes);
            });
        }));
    }

    /// <summary>
    /// name_card(task, picture): <see cref="FieldOverlay.StartNameCard"/>. The 31 fingerprints are copies of one
    /// launcher linked into different slots (6 and 30 others), the code the same apart from link addresses: each was
    /// checked by listing its constants and stores (flag 1017, the running-task test, a free record, then 0, 0, 0, 1, 88,
    /// 32 and the picture into the card's block), read as the user's allowed last resort. Every copy's block is the one
    /// the slot's name card handler (0x5d5b1e1019f17ccf) reads.
    /// </summary>
    [EventNative("name_card",
        0x6fcc76795a40639c, 0xf89f703e092cf5ec, 0xbd77378ada5a3af3, 0xb5ec178832639c18, 0xd336bb4298f71449, 0xc1693bfdaa823895,
        0xafc361dc8729ccfd, 0xcbd53ac768925a39, 0x631795fb49f1a2cf, 0x1ac1bc5e3f459300, 0xd1f7583ffc17c4ed, 0x32b9636ca72e5c3f,
        0xdb92a60dc8316560, 0xe6a8d130b9f13a47, 0x4e9940e555bf7c1f, 0x64343b141c39e9ec, 0xd53a6a5f5ba488ca, 0x3e71e633e55d3cf7,
        0xaace510f7aafd9d0, 0x533e3b4fd3037c8a, 0xeba57638bf5106f7, 0x981458c5ae99957e, 0x0d026a1c2feb7bfa, 0xd2c5770001b39f5e,
        0x31c56d709ad26147, 0x8286e1b0c8c699f8, 0xc6152616820b86a0, 0xa738029ce0664ca6, 0x6386b040e2ee395f, 0xe5f890d2a8c2b5e1,
        0x82a7ee2f5e2479dd,
        // 18 more copies (slots 1, 4, 9, 17, 19, 22, 23, 25, 26, 29, 33, 40, 45, 48, 62, 76, 83, 84), checked the same way by
        // partition R3; every one of those slots runs the name card handler as one of its tasks.
        0x247e6e9d01d5da07, 0x74bc378d153eada2, 0x72b495a0f4d5b9b7, 0x6324bae2344e64ec, 0x63b29460d3e090b7, 0x60e6fcf3b9a1e5e8,
        0x817b1eaa544ad965, 0x9837f00e5961d03a, 0x83c09b9ec825a22b, 0xdbb35633ca5c4b8b, 0x254c5cb5ff59e3c4, 0xaea7713154c21d8f,
        0x71c8f57c17679e70, 0xdac6ec92c3239524, 0x1f65676392d32ae1, 0x6d6cc2e611dcdd0e, 0xee91ba9cd2d4e534, 0x81f46ce10f9a8023,
        // 15 copies checked by partition R1 (the flag 1017 test, the start, the card block and the picture)
        0x454b913dd85b00c7, 0xeab89b24deea26f3, 0x54a59c64bc1a91a7, 0x64e617a75891e87e, 0xcbe48649212e4d7a, 0x2b6f5beb4b2dfdad, 0xf6a9cfd1af1bc06f, 0x78dfea5bda75fcce, 0x60c507116ef425da, 0xba12787ee3ef861f, 0xe10aa906a8b9de6f, 0xa33f37616679a9b5, 0xb448a35c5e73d665, 0xe702b4a295519d4a, 0x54fad8a012ee62ca,
        // 10 copies checked by partition R2 the same way
        0xe097b34d7157d1d9, 0x9704072d3200b248, 0xb193126fede5a927, 0x1a2605d577ffa18c, 0xccf423b26fa235c8, 0x6644a1b1d49134e6, 0x1a0537ae9f1463b8, 0x28bbc2a438e4eb99, 0x440d6e93fd2f2340, 0x50f96e435f1c9a1d)]
    private void NameCardLauncher(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartNameCard(world, a[0], a[1]));

    /// <summary>
    /// C0035 light_setup(model, y1, angle1, radius1, y2, angle2, radius2): see <see cref="FieldWorld.PlaceRenderPoints"/>;
    /// its value goes to the result register. 77 sites, every one with opcode 0x12.
    /// </summary>
    [EventNative("render.place_points", 0xd513524c0806928b)]
    private void RenderPlacePoints(EventNativeCall call) =>
        NativeValue(call, 7, (world, a) => world.PlaceRenderPoints(a[0], a[1], a[2], a[3], a[4], a[5], a[6]));

    /// <summary>
    /// C0041 vram_copy_task(task, a, row): <see cref="FieldOverlay.StartClutTask"/>; when it starts the task the stage
    /// marks a colour table semi-transparent (<see cref="ClutOperation.SetSemiTransparentOpaque"/>). The routine returns nothing
    /// meaningful. 66 sites in 28 slots, row 4 at every one.
    /// </summary>
    [EventNative("display.clut_task", 0xe283d0c30b49d55c)]
    private void ClutTask(EventNativeCall call) => ClutTask(call, pool: false);

    /// <summary>C0201(task, a, row) (slot 66, 8 sites): as C0041 with <see cref="FieldOverlay.StartClutPoolTask"/>.</summary>
    [EventNative("display.clut_pool_task", 0x22c57bb0ebb1f647)]
    private void ClutPoolTask(EventNativeCall call) => ClutTask(call, pool: true);

    /// <summary>
    /// C0500(x, y) (slot 15, 2 sites, (0, 486) and (0, 488)): clears the semi-transparency bit of the 256 colours at
    /// VRAM (x, y), a <see cref="ClutOperation.ClearSemiTransparent"/> edit.
    /// </summary>
    [EventNative("vram.clut_opaque", 0xb5858e02351777a6)]
    private void ClutOpaque(EventNativeCall call) => Emit(new Instruction(world =>
    {
        var a = call.Evaluate(world, 2);
        var edit = new ClutEdit((short)a[0], (short)a[1], 256, 1, ClutOperation.ClearSemiTransparent);
        return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.EditClut(edit));
    }));

    /// <summary>Slot 112's render point (2 sites, opcode 0x12): see <see cref="FieldWorld.PlaceRenderPointB"/>; its value goes to the result register.</summary>
    [EventNative("render.place_point_b", 0x0c8cde645015eec5)]
    private void RenderPlacePointB(EventNativeCall call) => NativeValue(call, 3, (world, a) => world.PlaceRenderPointB(a[0], a[1], a[2], 0));

    /// <summary>
    /// spark_fountain(task) (2 sites, slots 3 and 4, task 13): see <see cref="FieldOverlay.StartSparks"/>; its handler
    /// is the spark fountain (0x1c6d0963657955eb). The routine's code (the user's allowed last resort) starts the task
    /// without a running check, frees the 36 sparks only when a record was free, then frees the ring sources and fills
    /// the circle and order tables, as that method does.
    /// </summary>
    [EventNative("display.spark_fountain_start", 0x1d91348391dc27aa)]
    private void SparkFountainStart(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSparks(a[0]));

    /// <summary>particles(task, ground, landing): see <see cref="FieldOverlay.StartParticles"/>. 24 sites in slots 2, 24 and 85.</summary>
    [EventNative("display.particles", 0x20feaa3cf58da5d7)]
    private void Particles(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartParticles(a[0], a[1], a[2]));

    /// <summary>anchor_toggle(task, actor, x, y, z): see <see cref="FieldOverlay.ToggleAnchor"/>. 8 sites in slots 17 and 61.</summary>
    [EventNative("display.anchor_toggle", 0x5fe8750e9ad0f7b4)]
    private void AnchorToggle(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.ToggleAnchor(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>data_channel(task, channel, address): see <see cref="FieldOverlay.SetDataChannel"/>. 4 sites in slots 2 and 27.</summary>
    [EventNative("display.data_channel", 0x491056a578e596f3)]
    private void DataChannel(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.SetDataChannel(a[0], a[1], a[2]));

    /// <summary>
    /// vram_copy_task with two words (task, a, row): <see cref="FieldOverlay.StartClutTaskTwoWords"/>; when it starts the
    /// task the stage marks colour-table row 480 + row semi-transparent where not 0
    /// (<see cref="ClutOperation.SetSemiTransparentOpaque"/>: the routine reads the 256 colours back, ORs 0x8000 into each
    /// that is not 0 and loads them back, waiting for the GPU after each transfer).
    /// </summary>
    [EventNative("display.clut_task_two_words", 0x2e73a42ad92c65e0)]
    private void ClutTaskTwoWords(EventNativeCall call) => Emit(new Instruction(world =>
    {
        var a = call.Evaluate(world, 3);
        bool started = world.Overlay.StartClutTaskTwoWords(world, a[0], a[1], a[2]) >= 0;
        var edit = ClutEdit.Row((short)a[2], ClutOperation.SetSemiTransparentOpaque);
        return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
        {
            if (started) stage.EditClut(edit);
        });
    }));

    /// <summary>C0470(x, y, z) (slot 112, 2 sites): see <see cref="FieldWorld.PlaceRenderPointA"/>; its value goes to the result register.</summary>
    [EventNative("render.place_point_a", 0x1cde806356e737dc)]
    private void RenderPlacePointA(EventNativeCall call) => NativeValue(call, 3, (world, a) => world.PlaceRenderPointA(a[0], a[1], a[2], 0, -200));
}
