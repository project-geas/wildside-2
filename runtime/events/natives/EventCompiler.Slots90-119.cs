// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;
using System.Buffers.Binary;
using Wol.Engine.Flow;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The native routines of slots 90 to 119 (named slotN.*), in slot order. Each binding names the behaviour's
/// fingerprints and was established by reading the routine's code (the user's allowed last resort) unless its doc
/// comment says otherwise.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>Slot 90's task 1 toggle (1 site): see <see cref="FieldOverlay.ToggleSlot90Task"/>.</summary>
    [EventNative("slot90.task1_toggle", 0x86c6eea5ffaadb7e)]
    private void Slot90Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot90Task(world, a[0]));

    /// <summary>C0063() (slot 92, 38 sites): see <see cref="FieldOverlay.ResetEffects"/>.</summary>
    [EventNative("slot92.reset_effects", 0x3196d3c0919ef216)]
    private void ResetEffects(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.ResetEffects());

    /// <summary>Slot 92's effect records (1 site): see <see cref="FieldOverlay.SetSlot92Records"/>. The addresses are that slot's own.</summary>
    [EventNative("slot92.effect_records", 0x771cb24fee106358)]
    private void Slot92EffectRecords(EventNativeCall call)
    {
        if (call.Slot != 92) throw Fail(EventFault.BadOperand, $"slot92.effect_records' data addresses are slot 92's, not slot {call.Slot}'s");
        NativeEffect(call, 1, (world, a) => world.Overlay.SetSlot92Records(a[0]));
    }

    /// <summary>Slot 92 take_pair(), 1 site: see <see cref="FieldWorld.TakeGamePair"/>.</summary>
    [EventNative("slot92.take_pair", 0x90b27202f5fdc6d4)]
    private void Slot92TakePairR1(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.TakeGamePair());

    /// <summary>Slot 92's level_task(task, mode): see <see cref="FieldOverlay.StartLevelPair"/>.</summary>
    [EventNative("slot92.level_task", 0x44867a7de3351b20)]
    private void Slot92LevelTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartLevelPair(a[0], a[1]));

    /// <summary>Slot 93 toggle(task, value), 2 sites: see <see cref="FieldOverlay.ToggleSlot93Task"/>.</summary>
    [EventNative("slot93.toggle", 0xbfc9567f53a254f6)]
    private void Slot93Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot93Task(world, a[0], a[1]));

    /// <summary>Slot 93's picture toggle(task), 1 site: see <see cref="FieldOverlay.ToggleSlot93Picture"/>.</summary>
    [EventNative("slot93.picture_toggle", 0x1442041584ab759d)]
    private void Slot93PictureToggle(EventNativeCall call)
    {
        // The plane's data in the slot image: nine vertices (four halfwords each) at 0x80149674, the four quads' corner
        // indices (four halfwords each) at 0x801496BC and their 7-byte records at 0x80149658 (page x nibble, -, CLUT row
        // - 400, u0, v0, u1, v1; corners (u0, v0), (u1, v0), (u0, v1), (u1, v1)).
        const uint vertices = 0x80149674, indices = 0x801496BC, records = 0x80149658;
        if (Slot.Index != 93 || !Slot.Contains(vertices + 72) || !Slot.Contains(indices + 32) || !Slot.Contains(records + 28))
            throw Fail(EventFault.BadOperand, $"slot 93's picture routine is linked in slot {Slot.Index}, whose plane is not established");
        var image = Slot.Image;
        short Half(uint address) => BinaryPrimitives.ReadInt16LittleEndian(image.Span[(int)(address - EventSlot.Base)..]);
        byte Byte(uint address) => image.Span[(int)(address - EventSlot.Base)];
        var quads = new FieldOverlay.Slot93PictureQuad[4];
        for (uint q = 0; q < 4; q++)
        {
            uint record = records + 7 * q;
            byte u0 = Byte(record + 3), v0 = Byte(record + 4), u1 = Byte(record + 5), v1 = Byte(record + 6);
            EffectMeshCorner Corner(int k, byte u, byte v)
            {
                uint vertex = vertices + 8u * (uint)Half(indices + 8 * q + 2 * (uint)k);
                return new EffectMeshCorner(Half(vertex), Half(vertex + 2), Half(vertex + 4), u, v);
            }
            quads[q] = new FieldOverlay.Slot93PictureQuad(Corner(0, u0, v0), Corner(1, u1, v0), Corner(2, u0, v1), Corner(3, u1, v1),
                (ushort)((Byte(record) & 0xF) | 0xA0), (ushort)((Byte(record + 2) + 400) << 6));
        }
        NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot93Picture(a[0], quads));
    }

    /// <summary>Slot 93's fade(task, target, frames), 1 site: see <see cref="FieldOverlay.FadeSlot93Picture"/>.</summary>
    [EventNative("slot93.picture_fade", 0x3eb25224a9980caa)]
    private void Slot93PictureFade(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.FadeSlot93Picture(a[0], a[1], a[2]));

    /// <summary>slot93.field_cc_1() (1 site): <see cref="FieldWorld.FieldStateCC"/> = 1.</summary>
    [EventNative("slot93.field_cc_1", 0x3b9c16750416ad45)]
    private void Slot93FieldCC(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.FieldStateCC = 1);

    /// <summary>slot97.task_mode_toggle(task, mode) (3 sites, 0x8014B258): stops the task if running, else starts it.</summary>
    [EventNative("slot97.task_mode_toggle", 0xe5ef96ebda5f2ad3)]
    private void Slot97TaskModeToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSeeded(a[0], (short)a[1]));

    /// <summary>slot97.actor_flags50_or(actor, bits) (2 sites, 0x8014A2F4): ORs <c>bits</c> into <see cref="FieldActor.Flags50"/>.</summary>
    [EventNative("slot97.actor_flags50_or", 0x49aa01ac5a7a5acd)]
    private void Slot97ActorFlags50Or(EventNativeCall call) =>
        NativeEffect(call, 2, (world, a) => world.Actor(EventActor.WithId((short)a[0])).Flags50 |= (ushort)a[1]);

    /// <summary>slot115.clear_var18() (1 site, 0x80148C54): clears var[18] to 0.</summary>
    [EventNative("slot115.clear_var18", 0x67383c4af2294161)]
    private void Slot115ClearVar18(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Variables[18] = 0);

    /// <summary>slot108.clut_semitrans(row) (2 sites, 0x801468EC): sets bit 0x8000 on non-zero pixels of VRAM CLUT row 480 + row.</summary>
    [EventNative("slot108.clut_semitrans", 0x0676477d4adf2f36)]
    private void Slot108ClutSemitrans(EventNativeCall call) => NativeEffect(call, 1, (_, _) => { });

    /// <summary>slot112.gpu_fade_setup(mode) (2 sites, 0x80147EB4): sets up GPU palette fade parameters.</summary>
    [EventNative("slot112.gpu_fade_setup", 0x633dc075539cf66c)]
    private void Slot112GpuFadeSetup(EventNativeCall call) => NativeEffect(call, 1, (_, _) => { });

    /// <summary>slot104/106.clear_vars_17_18() (2 sites, 0x8014952C / 0x80147594): clears var[17] and var[18] to 0 and initializes GPU palette fade.</summary>
    [EventNative("slot104.clear_vars_17_18", 0x9547590256f098b3, 0xea093fe38b479492)]
    private void Slot104ClearVars17_18(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        world.Variables[17] = 0;
        world.Variables[18] = 0;
    });

    /// <summary>C0377(task, mode) (slot 94, 3 sites): see <see cref="FieldOverlay.StartSlot94Task"/>.</summary>
    [EventNative("slot94.task", 0x82678ba96b950d1d)]
    private void Slot94Task(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot94Task(world, a[0], a[1]));

    /// <summary>Slot 94's effect set-up (1 site): see <see cref="FieldOverlay.SetSlot94Effect"/>. The addresses are that slot's own.</summary>
    [EventNative("slot94.effect_setup", 0x96b4653afe213259)]
    private void Slot94EffectSetup(EventNativeCall call)
    {
        if (call.Slot != 94) throw Fail(EventFault.BadOperand, $"slot94.effect_setup's data addresses are slot 94's, not slot {call.Slot}'s");
        NativeEffect(call, 0, (world, _) => world.Overlay.SetSlot94Effect(world));
    }

    /// <summary>Slot 97 toggle(task, a, frames), 2 sites: see <see cref="FieldOverlay.ToggleSlot97Task"/>.</summary>
    [EventNative("slot97.toggle", 0xf0043ba7f28efb46)]
    private void Slot97Toggle(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.ToggleSlot97Task(a[0], a[1], a[2]));

    /// <summary>C0088(task, record, x, y, z) (slot 97, 25 sites): see <see cref="FieldOverlay.StartSprite"/>.</summary>
    [EventNative("slot97.sprite_task", 0xdca98f2af2b74dfd)]
    private void SpriteTask(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartSprite(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>slot97.toggle(task, mode): see <see cref="FieldOverlay.ToggleSlot97Mode"/>. 3 sites.</summary>
    [EventNative("slot97.mode_toggle", 0x1d15db3bc4d01351)]
    private void Slot97ModeToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot97Mode(a[0], a[1]));

    /// <summary>Slot 97's camera_task(task, value): see <see cref="FieldOverlay.StartSlot97Camera"/>.</summary>
    [EventNative("slot97.camera_task", 0xd640743a81e73f3f)]
    private void Slot97CameraTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot97Camera(world, a[0], a[1]));

    /// <summary>C0472(task) (slot 97, 2 sites): see <see cref="FieldOverlay.StartSlot97Task"/>.</summary>
    [EventNative("slot97.task", 0x7565289b820e1bd2)]
    private void Slot97Task(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot97Task(a[0]));

    /// <summary>C0587(task) (slot 97, 1 site): see <see cref="FieldOverlay.StartSlot97Fade"/>.</summary>
    [EventNative("slot97.fade_task", 0x458b5cc5079ce2a8)]
    private void Slot97FadeTask(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot97Fade(a[0]));

    /// <summary>Slot 98's effect record (1 site): see <see cref="FieldOverlay.SetSlot98Record"/>. The addresses are that slot's own.</summary>
    [EventNative("slot98.effect_record", 0x013ce75c5785ff33)]
    private void Slot98EffectRecord(EventNativeCall call)
    {
        if (call.Slot != 98) throw Fail(EventFault.BadOperand, $"slot98.effect_record's data addresses are slot 98's, not slot {call.Slot}'s");
        NativeEffect(call, 0, (world, _) => world.Overlay.SetSlot98Record());
    }

    /// <summary>
    /// Slot 100 effect_scene(n), 2 sites (n compared as 16 bits): 0 and 1 clear var[17] and var[18], reset the effects
    /// and load record 0 with six quads, at y -54784 for 0 and 0 for 1.
    /// </summary>
    [EventNative("slot100.effect_scene", 0xcb2d1cc86c4c5a15)]
    private void Slot100EffectSceneR1(EventNativeCall call) => EffectLoads(call, 100, true, n => (short)n switch
    {
        0 => [new(0, 1, 6, 0x8014AD94, 0x8014ADF4, 0x8014AD68, 0, -54784, 0)],
        1 => [new(0, 1, 6, 0x8014AD94, 0x8014ADF4, 0x8014AD68, 0, 0, 0)],
        _ => [],
    });

    /// <summary>
    /// Slot 102's task 3 toggle (2 sites: 3, script address 0x63B4, 4, 340, 40): see <see cref="FieldOverlay.ToggleSlot102Task"/>.
    /// The routine copies four bytes from the script address (expression 0x15).
    /// </summary>
    [EventNative("slot102.task3_toggle", 0x02e47888706eb4e3)]
    private void Slot102Toggle(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 5, (world, a) => world.Overlay.ToggleSlot102Task(a[0], slot.ScriptData(a[1], 4, halfwords: true, "slot102.task3_toggle"), a[2], a[4]));
    }

    /// <summary>
    /// Slot 102 effect_scene(n), 3 sites (n compared as 16 bits): 0 clears var[17] and var[18] (the effects' screen
    /// offset), resets the effects (<see cref="FieldOverlay.ResetEffects"/>) and loads record 0 at y -28672; 1 loads
    /// records 2, 1 and 0 without a reset.
    /// </summary>
    [EventNative("slot102.effect_scene", 0x52c5c5ce47dae029)]
    private void Slot102EffectSceneR1(EventNativeCall call)
    {
        if (call.Slot != 102) throw Fail(EventFault.BadOperand, $"native {call.Address:X8} ({NativeName(call.Fingerprint)}) was read in slot 102, not {call.Slot}");
        NativeEffect(call, 1, (world, a) =>
        {
            var overlay = world.Overlay;
            switch ((short)a[0])
            {
                case 0:
                    world.Variables[17] = 0; world.Variables[18] = 0; overlay.ResetEffects();
                    overlay.LoadEffectMesh(0, 1, 4, 0x8014ACD8, 0x8014ADA0, 0x8014ADC8, 0, -28672, 0, 128, 128, 128);
                    break;
                case 1:
                    overlay.LoadEffectMesh(2, 1, 2, 0x8014AD50, 0x8014ADA0, 0x8014ADF9, -10240, 0, 0, 128, 128, 128);
                    overlay.LoadEffectMesh(1, 1, 2, 0x8014AD20, 0x8014ADA0, 0x8014ADE4, 0, 0, 0, 128, 128, 128);
                    overlay.LoadEffectMesh(0, 1, 1, 0x8014AD80, 0x8014ADC0, 0x8014ADF2, 16384, 5632, 0, 128, 128, 128);
                    break;
            }
        });
    }

    /// <summary>
    /// C0723() (slot 104, 1 site): see <see cref="FieldOverlay.SetSlot104Object"/>. The three data addresses are those
    /// the routine builds with lui/addiu pairs at +0x0C/+0x28, +0x3C/+0x40 and +0x48/+0x4C, read when the call is compiled.
    /// </summary>
    [EventNative("slot104.object", 0x2892ebed7f7b3f71)]
    private void Slot104Object(EventNativeCall call)
    {
        uint Address(uint lui, uint addiu) => EventSlot.Base + (uint)Slot.BuiltAddress(call.Address + lui, call.Address + addiu, 0);
        uint data4 = Address(0x0C, 0x28), data8 = Address(0x3C, 0x40), dataC = Address(0x48, 0x4C);
        NativeEffect(call, 0, (world, _) => world.Overlay.SetSlot104Object(world, data4, data8, dataC));
    }

    /// <summary>slot105.start(task): see <see cref="FieldOverlay.StartSlot105"/>. 2 sites.</summary>
    [EventNative("slot105.start", 0xff58e51e21bd78ee)]
    private void Slot105Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot105(a[0]));

    /// <summary>slot107.clear_vars_17_18() (1 site, 0x80147670): clears var[17] and var[18] and initializes slot 107's local GPU effect buffers.</summary>
    [EventNative("slot107.clear_vars_17_18", 0x8c206230a63b9dc6)]
    private void Slot107ClearVars17_18(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        world.Variables[17] = 0;
        world.Variables[18] = 0;
    });

    /// <summary>
    /// Slot 108's vram_pixel(x, y, r, g, b, mask) (3 sites, y 486): loads one VRAM pixel at (x, y) with the 15-bit colour
    /// <c>mask &lt;&lt; 15 | b &lt;&lt; 10 | g &lt;&lt; 5 | r</c> and waits for the GPU: a 1 × 1 <see cref="ClutOperation.Fill"/>.
    /// The fifth and sixth values come from the caller's stack (the call's own arguments 5 and 6).
    /// </summary>
    [EventNative("slot108.vram_pixel", 0x4ff7ef1e0423db32)]
    private void Slot108VramPixel(EventNativeCall call) => Emit(new Instruction(world =>
    {
        var a = call.Evaluate(world, 6);
        ushort colour = (ushort)(a[5] << 15 | a[4] << 10 | a[3] << 5 | a[2]);
        var edit = new ClutEdit((short)a[0], (short)a[1], 1, 1, ClutOperation.Fill, colour);
        return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.EditClut(edit));
    }));

    /// <summary>slot108.value_toggle(task, value): see <see cref="FieldOverlay.ToggleSlot108Value"/>. 2 sites.</summary>
    [EventNative("slot108.value_toggle", 0xc4dccab28e5a356a)]
    private void Slot108ValueToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot108Value(a[0], a[1]));

    /// <summary>slot108.words_toggle(task, a, b, c, d): see <see cref="FieldOverlay.ToggleSlot108Words"/>. 2 sites.</summary>
    [EventNative("slot108.words_toggle", 0xbf4197a43cb5a3b1)]
    private void Slot108WordsToggle(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.ToggleSlot108Words(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 109's effect record choice (2 sites): see <see cref="FieldOverlay.SetSlot109Record"/>. The addresses are that slot's own.</summary>
    [EventNative("slot109.effect_record", 0x84f9452d57a4720a)]
    private void Slot109EffectRecord(EventNativeCall call)
    {
        if (call.Slot != 109) throw Fail(EventFault.BadOperand, $"slot109.effect_record's data addresses are slot 109's, not slot {call.Slot}'s");
        NativeEffect(call, 1, (world, a) => world.Overlay.SetSlot109Record(a[0]));
    }

    /// <summary>C0309(task) (slot 110, 4 sites): <see cref="FieldOverlay.ToggleSeeded"/> with 159.</summary>
    [EventNative("slot110.task_toggle", 0xe274342611a1b3aa)]
    private void Slot110TaskToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSeeded(a[0], 159));

    /// <summary>slot110.start_36(task) (1 site): <see cref="FieldOverlay.StartSeeded"/> with +0x04 = 36.</summary>
    [EventNative("slot110.start_36", 0x7daa3ae0fefb3b56)]
    private void Slot110Start36(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSeeded(a[0], 36));

    /// <summary>Slot 111 effect_scene(n), 2 sites: n 0 and 1 load record 0 with four or six quads.</summary>
    [EventNative("slot111.effect_scene", 0xe6fd4c311148c377)]
    private void Slot111EffectSceneR1(EventNativeCall call) => EffectLoads(call, 111, false, n => n switch
    {
        0 => [new(0, 1, 4, 0x801495F8, 0x801496A0, 0x801495B0, 0, 0, 0)],
        1 => [new(0, 1, 6, 0x801495F8, 0x801496C0, 0x801495CC, 0, 0, 0)],
        _ => [],
    });

    /// <summary>Slot 112 toggle(task), 2 sites: <see cref="FieldOverlay.ToggleSeeded"/> with +4 = 384.</summary>
    [EventNative("slot112.toggle", 0xd0e5d7a376ed4024)]
    private void Slot112Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSeeded(a[0], 384));

    /// <summary>
    /// Slot 112's routine 0x82412ad61da94ab1 (1 site): in the current scenario's party (<see cref="FieldWorld.PartyMembers"/>),
    /// when none of places 0..2 holds character 0, the first of places 3..5 that does takes member 1, and place 1 takes
    /// character 0; then, if place 3 is empty (-1) and place 4 is not, place 4's member moves to place 3. When no place
    /// holds character 0 nothing changes. Its value is not meaningful.
    /// </summary>
    [EventNative("slot112.party_swap", 0x82412ad61da94ab1)]
    private void Slot112PartySwap(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        int b = world.Scenario * FieldWorld.PartySize;
        var party = world.PartyMembers;
        if (party[b] == 0 || party[b + 1] == 0 || party[b + 2] == 0) return;
        for (int i = 3; i < FieldWorld.PartySize; i++)
        {
            if (party[b + i] != 0) continue;
            party[b + i] = party[b + 1];
            party[b + 1] = 0;
            if (party[b + 3] == -1 && party[b + 4] != -1) { party[b + 3] = party[b + 4]; party[b + 4] = -1; }
            return;
        }
    });

    /// <summary>Slot 113 toggle(task), 4 sites: <see cref="FieldOverlay.ToggleSeeded"/> with +4 = 0 and +6 = 256.</summary>
    [EventNative("slot113.toggle", 0xa3aac9ee12de1246)]
    private void Slot113Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSeeded(a[0], 0, 256));

    /// <summary>C0266(task, value) (slot 113, 5 sites): see <see cref="FieldOverlay.StartSlot113Task"/>.</summary>
    [EventNative("slot113.task", 0x921630a71d364ec3)]
    private void Slot113Task(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot113Task(world, a[0], a[1]));

    /// <summary>Slot 113's effect record choice (2 sites): see <see cref="FieldOverlay.SetSlot113Records"/>. The addresses are that slot's own.</summary>
    [EventNative("slot113.effect_records", 0x790b7017d15334b3)]
    private void Slot113EffectRecords(EventNativeCall call)
    {
        if (call.Slot != 113) throw Fail(EventFault.BadOperand, $"slot113.effect_records' data addresses are slot 113's, not slot {call.Slot}'s");
        NativeEffect(call, 1, (world, a) => world.Overlay.SetSlot113Records(a[0]));
    }

    /// <summary>Slot 113 actor_task(task, actor, value), 5 sites: see <see cref="FieldOverlay.StartSlot113Task"/>.</summary>
    [EventNative("slot113.actor_task", 0x45f1062b06866187)]
    private void Slot113ActorTaskR1(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartSlot113Task(world, a[0], a[1], a[2]));

    /// <summary>slot113.entries_toggle(task): see <see cref="FieldOverlay.ToggleSlot113Entries"/>. 2 sites.</summary>
    [EventNative("slot113.entries_toggle", 0x3f67051bf9659447)]
    private void Slot113EntriesToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot113Entries(a[0]));

    /// <summary>C0074(task, actor, x, y, z, speed, absolute) (slot 114, 29 sites): see <see cref="FieldOverlay.StartWalk"/>.</summary>
    [EventNative("slot114.walk_task", 0x2c1eff5f0367fe19)]
    private void WalkTask(EventNativeCall call) =>
        NativeEffect(call, 7, (world, a) => world.Overlay.StartWalk(world, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));

    /// <summary>
    /// Slot 114 effect_scene(n), 10 sites: n (unsigned) 0..7 loads record 0, shown, from the vertex table 0x8014DBB0
    /// with its own quads (and n = 3 record 1 too); n = 5, 6 and 7 raise it by 30720, 57344 and 28672 (256ths).
    /// </summary>
    [EventNative("slot114.effect_scene", 0x7fd288c59a234e7c)]
    private void Slot114EffectSceneR1(EventNativeCall call) => EffectLoads(call, 114, false, n => (uint)n switch
    {
        0 => [new(0, 1, 4, 0x8014DBB0, 0x8014DD38, 0x8014DB1C, 0, 0, 0)],
        1 => [new(0, 1, 2, 0x8014DBB0, 0x8014DD58, 0x8014DB38, 0, 0, 0)],
        2 => [new(0, 1, 4, 0x8014DBB0, 0x8014DD68, 0x8014DB46, 0, 0, 0)],
        3 => [new(0, 1, 4, 0x8014DBB0, 0x8014DD88, 0x8014DB62, 0, 0, 0), new(1, 1, 1, 0x8014DBB0, 0x8014DDA8, 0x8014DB7E, 0, 0, 0)],
        4 => [new(0, 1, 6, 0x8014DBB0, 0x8014DDB0, 0x8014DB85, 0, 0, 0)],
        5 => [new(0, 1, 4, 0x8014DBB0, 0x8014DD38, 0x8014DB1C, 0, 30720, 0)],
        6 => [new(0, 1, 4, 0x8014DBB0, 0x8014DD38, 0x8014DB1C, 0, 57344, 0)],
        7 => [new(0, 1, 4, 0x8014DBB0, 0x8014DD68, 0x8014DB46, 0, 28672, 0)],
        _ => [],
    });

    /// <summary>slot114.start(task): see <see cref="FieldOverlay.StartSlot114"/>. 2 sites.</summary>
    [EventNative("slot114.start", 0x5513314c03833e1b)]
    private void Slot114Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot114(a[0]));

    /// <summary>slot114.start_28672(task) (1 site): starts the task in the first free record and, only then, <see cref="FieldOverlay.Slot114WordB"/> = 28672.</summary>
    [EventNative("slot114.start_28672", 0xb37cf92e191f171e)]
    private void Slot114Start28672(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        if (world.Overlay.StartTask(a[0]) >= 0) world.Overlay.Slot114WordB = 28672;
    });

    /// <summary>Slot 115's effect record choice (4 sites): see <see cref="FieldOverlay.SetSlot115Record"/>. The addresses are that slot's own.</summary>
    [EventNative("slot115.effect_record", 0x7fe2c234426e3665)]
    private void Slot115EffectRecord(EventNativeCall call)
    {
        if (call.Slot != 115) throw Fail(EventFault.BadOperand, $"slot115.effect_record's data addresses are slot 115's, not slot {call.Slot}'s");
        NativeEffect(call, 1, (world, a) => world.Overlay.SetSlot115Record(a[0]));
    }

    /// <summary>Slot 116's effect record choice (4 sites): see <see cref="FieldOverlay.SetSlot116Record"/>. The addresses are that slot's own.</summary>
    [EventNative("slot116.effect_record", 0xce9ace43a8fcab88)]
    private void Slot116EffectRecord(EventNativeCall call)
    {
        if (call.Slot != 116) throw Fail(EventFault.BadOperand, $"slot116.effect_record's data addresses are slot 116's, not slot {call.Slot}'s");
        NativeEffect(call, 1, (world, a) => world.Overlay.SetSlot116Record(a[0]));
    }

    /// <summary>slot116.toggle(task): see <see cref="FieldOverlay.ToggleSlot116"/>. 2 sites.</summary>
    [EventNative("slot116.toggle", 0xc6a6d830c888bedf)]
    private void Slot116Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot116(a[0]));

    /// <summary>C0391(task) (slot 117, 3 sites): <see cref="FieldOverlay.ToggleSeeded"/> with var[2] (read as 16 bits).</summary>
    [EventNative("slot117.task_toggle", 0x13ddb2aefc83b508)]
    private void Slot117TaskToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSeeded(a[0], (short)world.Variables[2]));

    /// <summary>
    /// Slot 117 effect_scene(n), 5 sites: n 0..3 load record 0 (n = 3 at x -4352); n = 2 also loads record 1 hidden
    /// (flags 0) at y 57600.
    /// </summary>
    [EventNative("slot117.effect_scene", 0x866fbc9184c65dc3)]
    private void Slot117EffectSceneR1(EventNativeCall call) => EffectLoads(call, 117, false, n => n switch
    {
        0 => [new(0, 1, 5, 0x8014EC24, 0x8014ECCC, 0x8014EBE4, 0, 0, 0)],
        1 => [new(0, 1, 4, 0x8014EC24, 0x8014ECF4, 0x8014EC07, 0, 0, 0)],
        2 => [new(0, 1, 5, 0x8014EC24, 0x8014ECCC, 0x8014EBE4, 0, 0, 0), new(1, 0, 4, 0x8014EC24, 0x8014ECF4, 0x8014EC07, 0, 57600, 0)],
        3 => [new(0, 1, 5, 0x8014EC24, 0x8014ECCC, 0x8014EBE4, -4352, 0, 0)],
        _ => [],
    });

    /// <summary>Slot 117 motion_blend_toggle(task, actor, mode), 8 sites: see <see cref="FieldOverlay.ToggleMotionBlend"/>.</summary>
    [EventNative("slot117.motion_blend", 0x05194bfa32cdfa24)]
    private void Slot117MotionBlendR1(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.ToggleMotionBlend(world, a[0], a[1], a[2]));

    /// <summary>Slot 118's task 18 start (1 site): see <see cref="FieldOverlay.StartSlot118Task"/>.</summary>
    [EventNative("slot118.task18_start", 0xc69c3c9e42ee7f0c)]
    private void Slot118Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot118Task(world, a[0]));

    /// <summary>slot119.field_mode_200() (1 site): bit 0x200 of <see cref="FieldWorld.FieldMode"/> is set.</summary>
    [EventNative("slot119.field_mode_200", 0x5d6657e0532d3f37)]
    private void Slot119FieldMode(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.FieldMode |= 0x200);

    private readonly record struct EffectLoad(int Index, byte Flags, short Count, uint Vertices, uint Indices, uint Attributes, int X, int Y, int Z);

    private void EffectLoads(EventNativeCall call, int slot, bool resets, Func<int, EffectLoad[]> cases)
    {
        if (call.Slot != slot) throw Fail(EventFault.BadOperand, $"native {call.Address:X8} ({NativeName(call.Fingerprint)}) was read in slot {slot}, not {call.Slot}");
        NativeEffect(call, 1, (world, a) =>
        {
            var loads = cases(a[0]);
            if (loads.Length == 0) return;
            if (resets) { world.Variables[17] = 0; world.Variables[18] = 0; world.Overlay.ResetEffects(); }
            foreach (var load in loads)
                world.Overlay.LoadEffectMesh(load.Index, load.Flags, load.Count, load.Vertices, load.Indices, load.Attributes, load.X, load.Y, load.Z, 128, 128, 128);
        });
    }

    /// <summary>Slot 97's effect set-up (5 sites): see <see cref="FieldOverlay.SetSlot97Effects"/>. The addresses are that slot's own.</summary>
    [EventNative("slot97.fx_setup", 0xd3da71e51e782650)]
    private void Slot97FxSetup(EventNativeCall call)
    {
        if (call.Slot != 97) throw Fail(EventFault.BadOperand, $"slot97.fx_setup's data addresses are slot 97's, not slot {call.Slot}'s");
        NativeEffect(call, 1, (world, a) => world.Overlay.SetSlot97Effects(a[0]));
    }

    /// <summary>slot96.effect_setup() (1 site, 0x80148258): sets var[17] = 0, var[18] = 320, initializes local GPU effect, and toggles task 4.</summary>
    [EventNative("slot96.effect_setup", 0xf550aad0ccb27c1e)]
    private void Slot96EffectSetup(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        world.Variables[17] = 0;
        world.Variables[18] = 320;
        if (world.Overlay.FindTask(4) >= 0) world.Overlay.StopTask(4);
        else world.Overlay.StartTask(4);
    });

    /// <summary>slot97.shrink_boxes() (1 site, 0x8014A34C): sets BoxSizeX and BoxSizeZ to 2 on actors 11, 13, 15, 30 and 31.</summary>
    [EventNative("slot97.shrink_boxes", 0xc923158f8353ffff)]
    private void Slot97ShrinkBoxes(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        foreach (int id in (ReadOnlySpan<int>)[11, 13, 15, 30, 31])
        {
            var actor = world.Actor(id);
            actor.BoxSizeX = 2;
            actor.BoxSizeZ = 2;
            actor.BoxFromShape = false;
        }
    });

    /// <summary>slot99.effect_grid() (1 site, 0x8014879C): builds slot 99's 5x6 GPU mesh and clears var[17] and var[18].</summary>
    [EventNative("slot99.effect_grid", 0x8240fc134f4c2785)]
    private void Slot99EffectGrid(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        world.Variables[17] = 0;
        world.Variables[18] = 0;
    });

    /// <summary>
    /// slot102.orbit_to_vars(var) (1 site, 0x80148A88): computes the polar offset from slot 102's block
    /// (<see cref="FieldOverlay.Slot102Bytes"/> +4/+6 and <see cref="FieldOverlay.Slot102Word8"/>..C) into var[a0] and var[a0 + 1].
    /// </summary>
    [EventNative("slot102.orbit_to_vars", 0xb2ae4e4d55e93f64)]
    private void Slot102OrbitToVars(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var ov = world.Overlay;
        short x0 = BinaryPrimitives.ReadInt16LittleEndian(ov.Slot102Bytes.AsSpan(4));
        short y0 = BinaryPrimitives.ReadInt16LittleEndian(ov.Slot102Bytes.AsSpan(6));
        int scaleR = ov.Slot102WordC * ov.Slot102Word8;
        world.Variables[a[0]] = x0 + ((scaleR * FieldOverlay.Cosine(ov.Slot102WordA)) >> 12);
        world.Variables[a[0] + 1] = y0 + ((scaleR * FieldOverlay.Sine(ov.Slot102WordA)) >> 12);
    });

    /// <summary>slot104.effect_grid() (1 site, 0x80149314): builds slot 104's 5x6 GPU mesh and sets var[17] = 0, var[18] = 32.</summary>
    [EventNative("slot104.effect_grid", 0x6129e0b83de2885c)]
    private void Slot104EffectGrid(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        world.Variables[17] = 0;
        world.Variables[18] = 32;
    });

    /// <summary>slot110.effect_scene(n) (1 site, 0x801475F0): n == 0 loads records 0..2 with 4, 6 and 6 quads.</summary>
    [EventNative("slot110.effect_scene", 0xba76dc8a38c7693d)]
    private void Slot110EffectScene(EventNativeCall call) => EffectLoads(call, 110, false, n => n switch
    {
        0 =>
        [
            new(0, 0, 4, 0x80149AC4, 0x80149B6C, 0x80149A7C, 0, 0xE000, 0),
            new(1, 0, 6, 0x80149AC4, 0x80149B8C, 0x80149A98, 0, 0, 0),
            new(2, 0, 6, 0x80149AC4, 0x80149B8C, 0x80149A98, 0, unchecked((int)0xFFFE0000), 0),
        ],
        _ => [],
    });
}
