// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;
using System.Buffers.Binary;
using Wol.Engine.Flow;

using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The native routines of slots 30 to 59 (named slotN.*), in slot order. Each binding names the behaviour's
/// fingerprints and was established by reading the routine's code (the user's allowed last resort) unless its doc
/// comment says otherwise.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>Slot 30 routine(actor), 2 sites: clears bit 0x20 of the actor's flags +0x50.</summary>
    [EventNative("slot30.flag50_20_clear", 0x3627e2da85ae0df8)]
    private void Slot30FlagClear(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(EventActor.WithId((short)a[0]));
        actor.Flags50 = (ushort)(actor.Flags50 & ~0x20);
    });

    /// <summary>Slot 30 routine(actor), 2 sites: sets bit 0x20 of the actor's flags +0x50.</summary>
    [EventNative("slot30.flag50_20_set", 0xc11b6bd680a74a91)]
    private void Slot30FlagSet(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Actor(EventActor.WithId((short)a[0])).Flags50 |= 0x20);

    /// <summary>Slot 30 set_model_rotation(actor, rx, ry, rz) (3 sites, 0x8014B6C0): sets the actor model's rotation halfwords (+8, +10, +12).</summary>
    [EventNative("slot30.set_model_rotation", 0x0aaccbdd5112db27)]
    private void Slot30SetModelRotation(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
        world.Actor(EventActor.WithId((short)a[0])).SetRotation((short)a[1], (short)a[2], (short)a[3]));

    /// <summary>
    /// palette_task_toggle(task): see <see cref="FieldOverlay.TogglePaletteTask"/>; when the palette edit is due the stage
    /// applies <see cref="FieldOverlay.TranslucentPalette"/>. 11 sites in slot 30 (task 2).
    /// </summary>
    [EventNative("slot30.palette_task", 0x80c961a6eb274ebb)]
    private void PaletteTask(EventNativeCall call) => Emit(new Instruction(world =>
    {
        bool edits = world.Overlay.TogglePaletteTask(world, call.Evaluate(world, 1)[0]);
        return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
        {
            if (edits) stage.EditClut(FieldOverlay.TranslucentPalette);
        });
    }));

    /// <summary>Slot 30 scene_step(n), 18 sites: see <see cref="FieldOverlay.Slot30SceneStep"/>.</summary>
    [EventNative("slot30.scene_step", 0x22304dba48a7b803)]
    private void Slot30SceneStepR1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.Slot30SceneStep(world, a[0]));

    /// <summary>Slot 30 rays_toggle(task), 3 sites (task 12): see <see cref="FieldOverlay.ToggleSlot30Rays"/>.</summary>
    [EventNative("slot30.rays_toggle", 0x10710952aa20995b)]
    private void Slot30RaysToggleR1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot30Rays(world, a[0]));

    /// <summary>
    /// C0704(id, from, to, unused, speed) (slot 30, 1 site): see <see cref="FieldOverlay.SetSlot30Glide"/>. The points
    /// are three 32-bit words at script addresses (expression 0x15); one outside the slot's valid image is rejected.
    /// </summary>
    [EventNative("slot30.glide", 0x690d43a766105185)]
    private void Slot30Glide(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 5, (world, a) =>
        {
            int from = Point(a[1]), to = Point(a[2]);
            var image = slot.Image.Span;
            world.Overlay.SetSlot30Glide(a[0], BinaryPrimitives.ReadInt32LittleEndian(image[from..]), BinaryPrimitives.ReadInt32LittleEndian(image[(from + 4)..]),
                BinaryPrimitives.ReadInt32LittleEndian(image[(from + 8)..]), BinaryPrimitives.ReadInt32LittleEndian(image[(to + 8)..]), a[4]);
        });

        int Point(int address)
        {
            int offset = EventSlot.OffsetOf((ushort)address);
            if (offset < EventSlot.ScriptStart || offset + 12 > slot.ValidLength)
                throw new InvalidOperationException($"C0704: point {address:X4} lies outside slot {slot.Index}'s valid image");
            return offset;
        }
    }

    /// <summary>Slot 31 pick(n), 16 sites: see <see cref="FieldOverlay.PickActor"/>.</summary>
    [EventNative("slot31.pick_actor", 0xb64ec238ceddce6b)]
    private void PickActor(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 1, (world, a) => world.Overlay.PickActor(world, slot, a[0]));
    }

    /// <summary>Slot 31 timer(task, frames), 5 sites: see <see cref="FieldOverlay.StartSlot31Timer"/>.</summary>
    [EventNative("slot31.timer", 0x2bea68e4a9d00b4e)]
    private void Slot31Timer(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot31Timer(world, a[0], a[1]));

    /// <summary>Slot 31 toggle(task), 4 sites: <see cref="FieldOverlay.ToggleSeeded"/> with +4, +6 and +8 = 0.</summary>
    [EventNative("slot31.toggle", 0x1a82a0c7f753460f)]
    private void Slot31Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSeeded(a[0], 0, 0, 0));

    /// <summary>
    /// slot31_dim_unlit(): for each (story flag, actor) of (253, 131), (254, 132), (255, 133), (257, 134), (252, 135) and
    /// (251, 136) whose flag is clear, the actor's <see cref="FieldActor.ShadeCode"/> gains bit 0x20 and its shade colour
    /// becomes 64, 64, 64. Six sites in slot 31.
    /// </summary>
    [EventNative("slot31.dim_unlit", 0x203c8c37b969eb59)]
    private void Slot31DimUnlit(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        foreach (var (flag, id) in Slot31Lamps)
        {
            if (world.Flags[flag] != 0) continue;
            var actor = world.Actor(id);
            actor.ShadeCode |= 0x20;
            actor.ShadeRed = actor.ShadeGreen = actor.ShadeBlue = 64;
        }
    });

    /// <summary>Slot 31's task 6 toggle (2 sites): see <see cref="FieldOverlay.ToggleSlot31Task"/>.</summary>
    [EventNative("slot31.task6_toggle", 0x1334565f697e7e01)]
    private void Slot31EntriesToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot31Task(world, a[0]));

    /// <summary>slot31.toggle(task, mode): see <see cref="FieldOverlay.ToggleSlot31"/>. 6 sites.</summary>
    [EventNative("slot31.toggle", 0x99c5410820798747)]
    private void Slot31ModeToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot31(world, a[0], a[1]));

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

    /// <summary>C0552(task) (slot 31, 2 sites): see <see cref="FieldOverlay.ToggleSlot31Shake"/>.</summary>
    [EventNative("slot31.shake_toggle", 0xd19611507f73c8c9)]
    private void Slot31ShakeToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot31Shake(world, a[0]));

    /// <summary>slot31.toggle_cleared(task) (1 site): stops the task when it runs, otherwise <see cref="FieldOverlay.StartSeeded"/> with +0x04 = 0.</summary>
    [EventNative("slot31.toggle_cleared", 0x696dae9dc5215b33)]
    private void Slot31ToggleCleared(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        int record = world.Overlay.FindTask(a[0]);
        if (record >= 0) world.Overlay.Tasks[record] = 0;
        else world.Overlay.StartSeeded(a[0], 0);
    });

    /// <summary>slot31.shade_toggle(task): see <see cref="FieldOverlay.ToggleSlot31Shade"/>. 2 sites.</summary>
    [EventNative("slot31.shade_toggle", 0x82a8523fc932bbc9)]
    private void Slot31ShadeToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot31Shade(world, a[0]));

    /// <summary>
    /// Slot 32 routine(actor), 8 sites: unless bit 0 of a slot global byte is set, the actor's entry +0x59 becomes 1
    /// when it is not 2. The global is not written by any partition-0 routine; it is <see cref="FieldOverlay.Slot32Lock"/>.
    /// </summary>
    [EventNative("slot32.actor_mark", 0x4109c32b9388c43b)]
    private void Slot32ActorMark(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.MarkSlot32(world.Actor(EventActor.WithId((short)a[0]))));

    /// <summary>
    /// Slot 32 routine(), 4 sites: in the G+0x818 block, +0x64 (s16) and +0x6C (u8) become 1 and +0x66 (s16) takes the
    /// leader record's byte +0x15, sign-extended: see <see cref="FieldWorld.SetSlot32FieldBlock"/>.
    /// </summary>
    [EventNative("slot32.field_block", 0x054c7472c16435b2)]
    private void Slot32FieldBlock(EventNativeCall call) =>
        NativeEffect(call, 0, (world, _) => world.SetSlot32FieldBlock());

    /// <summary>Slot 32 toggle(task), 4 sites: see <see cref="FieldOverlay.ToggleSlot32Task"/>.</summary>
    [EventNative("slot32.toggle", 0x83034fd553b78fc3)]
    private void Slot32Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot32Task(world, a[0]));

    /// <summary>Slot 32 routine(), 1 site: the three service-0x9C halfwords go back to 128.</summary>
    [EventNative("slot32.block_9c_reset", 0xfc3d0e635d470d93)]
    private void Slot32BlockReset(EventNativeCall call) => NativeEffect(call, 0, (world, _) => { world.Level9C = 128; world.Block9C0A = 128; world.Block9C0E = 128; });

    /// <summary>C0386(task) (slot 32, 3 sites): <see cref="FieldOverlay.StartSlot32Task"/>, then the colour-table edit of row 8 when it does not stop.</summary>
    [EventNative("slot32.clut_task", 0x615a033f02fc1b19)]
    private void Slot32ClutTask(EventNativeCall call)
    {
        Emit(new Instruction(world =>
        {
            var a = call.Evaluate(world, 1);
            bool edits = world.Overlay.StartSlot32Task(world, a[0]);
            var edit = ClutEdit.Row(8, ClutOperation.SetSemiTransparentOpaque);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
            {
                if (edits) stage.EditClut(edit);
            });
        }));
    }

    /// <summary>Slot 32 toggle(task), 4 sites: see <see cref="FieldOverlay.ToggleSlot32"/>.</summary>
    [EventNative("slot32.toggle_leader", 0x982a448eedfe6c26)]
    private void Slot32ToggleR1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot32(world, a[0]));

    /// <summary>slot32.words_toggle(task, a, b, c, d): see <see cref="FieldOverlay.ToggleSlot32Words"/>. 2 sites.</summary>
    [EventNative("slot32.words_toggle", 0x6b5a727af62e6948)]
    private void Slot32WordsToggle(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.ToggleSlot32Words(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>
    /// slot32.rotate_init(actor, mode, flag) (2 sites, 0x8014FCAC): sets actor's <see cref="FieldActor.RotationZ"/>
    /// (modes 0, 1, 3) or <see cref="FieldActor.RotationX"/> (mode 2) from <paramref name="flag"/>, and clears
    /// <see cref="FieldActor.Word4A"/> and <see cref="FieldActor.Byte49"/>.
    /// </summary>
    [EventNative("slot32.rotate_init", 0x7dc169d820e0bd75)]
    private void Slot32RotateInit(EventNativeCall call) => NativeEffect(call, 3, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        bool set = world.Flags[a[2]] != 0;
        switch (a[1])
        {
            case 0: actor.RotationZ = (short)(set ? 3776 : 3456); break;
            case 1: actor.RotationZ = (short)(set ? 3464 : 2784); break;
            case 2: actor.RotationX = (short)(set ? 3776 : 3456); break;
            case 3: actor.RotationZ = (short)(set ? 3464 : 2784); break;
        }
        actor.Word4A = 0;
        actor.Byte49 = 0;
    });

    /// <summary>
    /// slot32.rotate_step(actor, mode) (1 site, 0x8014FDE8): steps <see cref="FieldActor.RotationZ"/> (modes 0/1: ±32)
    /// or <see cref="FieldActor.RotationX"/> (modes 2/3: ±32), increments <see cref="FieldActor.Byte49"/>, and returns
    /// 1 once it reaches 11 (else 0).
    /// </summary>
    [EventNative("slot32.rotate_step", 0x040b77c0eac46bcb)]
    private void Slot32RotateStep(EventNativeCall call) => NativeValue(call, 2, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        switch (a[1])
        {
            case 0: actor.RotationZ += 32; break;
            case 1: actor.RotationZ -= 32; break;
            case 2: actor.RotationX += 32; break;
            case 3: actor.RotationX -= 32; break;
        }
        actor.Byte49++;
        return actor.Byte49 >= 11 ? 1 : 0;
    });

    /// <summary>Slot 33 start(task), 3 sites: <see cref="FieldOverlay.StartSeeded"/> with +4 = 0.</summary>
    [EventNative("slot33.start", 0xcb200f3022179bcd,
        // slot 14's copy, C0647 (partition R4): the same start with +0x04 = 0
        0x400d5cdf3e56a266)]
    private void Slot33Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSeeded(a[0], 0));

    /// <summary>
    /// C0361() (slot 33, 3 sites): actor 52's <see cref="FieldActor.RotationZ"/> becomes 512; actors 53 and 54 each turn
    /// by -512 about z and their box size (<see cref="FieldActor.BoxSizeX"/>…) becomes 0. The routine names the actors itself.
    /// </summary>
    [EventNative("slot33.pose_52_54", 0xf191518e7a09849d)]
    private void Slot33Pose(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        world.Actor(52).RotationZ = 512;
        foreach (int id in (ReadOnlySpan<int>)[53, 54])
        {
            var actor = world.Actor(id);
            actor.RotationZ = (short)(actor.RotationZ - 512);
            actor.BoxSizeX = actor.BoxSizeY = actor.BoxSizeZ = 0; actor.BoxFromShape = false;
        }
    });

    /// <summary>C0526() (slot 33, 2 sites): see <see cref="FieldOverlay.SaveSlot33Box"/>.</summary>
    [EventNative("slot33.box_save", 0xb15650655c03216b)]
    private void Slot33BoxSave(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.SaveSlot33Box(world));

    /// <summary>C0495() (slot 33, 2 sites): see <see cref="FieldOverlay.RestoreSlot33Box"/>.</summary>
    [EventNative("slot33.box_restore", 0x09c0355a7cef73b6)]
    private void Slot33BoxRestore(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.RestoreSlot33Box(world));

    /// <summary>slot33.leader_in_area(): see <see cref="FieldWorld.LeaderInSlot33Area"/>; to the result register. 2 sites.</summary>
    [EventNative("slot33.leader_in_area", 0x0fc3803457522cd1)]
    private void Slot33LeaderInArea(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.LeaderInSlot33Area());

    /// <summary>slot33.level_lower(n) (1 site, n = 8): <see cref="FieldOverlay.Slot33Level"/> loses n and is clamped to 0..255.</summary>
    [EventNative("slot33.level_lower", 0x7827ba2efe25b211)]
    private void Slot33LevelLower(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.Slot33Level = System.Math.Clamp(world.Overlay.Slot33Level - a[0], 0, 255));

    /// <summary>slot33.scale_47() (1 site): actor 47's model scale becomes 4096, 4096, 5120. Its value is not meaningful.</summary>
    [EventNative("slot33.scale_47", 0x69ec9f363f2ca77c)]
    private void Slot33Scale47(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        var actor = world.Actor(47);
        actor.ScaleX = 4096; actor.ScaleY = 4096; actor.ScaleZ = 5120;
    });

    /// <summary>slot33.four_switches(id) (4 sites): see <see cref="FieldOverlay.PressSlot33Switch"/>.</summary>
    [EventNative("slot33.four_switches", 0xd6c8770c93984fb4)]
    private void Slot33FourSwitches(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.PressSlot33Switch(world, a[0]));

    /// <summary>C0330(task) (slot 34, 4 sites): see <see cref="FieldOverlay.ToggleSlot34Task"/>.</summary>
    [EventNative("slot34.task_toggle", 0xb1f6267e9f8774b1)]
    private void Slot34TaskToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot34Task(a[0]));

    /// <summary>slot34.contact(): <see cref="FieldOverlay.Slot34Contact"/>, to the result register. 4 sites.</summary>
    [EventNative("slot34.contact", 0x41cac2798d81f677)]
    private void Slot34Contact(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.Overlay.Slot34Contact);

    /// <summary>slot34.box_132() (2 sites, 0x8014BA9C): sets actor 132's box size (+39..+41) to (24, 24, 24).</summary>
    [EventNative("slot34.box_132", 0x0ed6bffa6f658b26)]
    private void Slot34Box132(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        var actor = world.Actor(132);
        actor.BoxSizeX = actor.BoxSizeY = actor.BoxSizeZ = 24; actor.BoxFromShape = false;
    });

    /// <summary>slot45.clear_byte48(actor) (2 sites, 0x8014A114): clears <see cref="FieldActor.Byte48"/> on the actor.</summary>
    [EventNative("slot45.clear_byte48", 0x64789fdaef39a102)]
    private void Slot45ClearByte48(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Actor(EventActor.WithId((short)a[0])).Byte48 = 0);

    /// <summary>slot38.leader_west_193() (1 site, 0x80151A44): sets var[0] = 1 when leader X / 256 &lt; 193, else 0.</summary>
    [EventNative("slot38.leader_west_193", 0xc23afb72dd27399f)]
    private void Slot38LeaderWest193(EventNativeCall call) =>
        NativeEffect(call, 0, (world, _) => world.Variables[0] = world.Leader.Position.X / 256 < 193 ? 1 : 0);

    /// <summary>slot53.scenario_first_to_var(var) (1 site, 0x8014E71C): writes current scenario's First progress to var[a0].</summary>
    [EventNative("slot53.scenario_first_to_var", 0x1adc0d47aaf6e0d5)]
    private void Slot53ScenarioFirstToVar(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Variables[a[0]] = world.ScenarioProgress[world.Scenario].First);

    /// <summary>slot31.set_shade(actor, r, g, b) (2 sites, 0x8014BCA4): sets actor model shade (r, g, b) and ShadeCode = 1.</summary>
    [EventNative("slot31.set_shade", 0x4f761a276af0094f)]
    private void Slot31SetShade(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        actor.ShadeRed = (byte)a[1]; actor.ShadeGreen = (byte)a[2]; actor.ShadeBlue = (byte)a[3]; actor.ShadeCode = 1;
    });

    /// <summary>slot46.reset_actors_35_50() (2 sites, 0x8014C93C): clears Byte49 and Word4A on actors 35..50.</summary>
    [EventNative("slot46.reset_actors_35_50", 0x19104f31644fb5d6)]
    private void Slot46ResetActors35_50(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        for (int id = 35; id <= 50; id++)
        {
            var actor = world.Actor(id);
            actor.Byte49 = 0; actor.Word4A = 0;
        }
    });

    /// <summary>slot49.hide_if_leader_east(actor) (2 sites, 0x8014F2F4): clears actor.Word1E when leader X &gt; 0x1CFFF and Y &lt;= 0x00FFBFFF.</summary>
    [EventNative("slot49.hide_if_leader_east", 0xc715d2644b3e55fb)]
    private void Slot49HideIfLeaderEast(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var pos = world.Leader.Position;
        if (pos.X > 0x1CFFF && pos.Y <= 0x00FFBFFF) world.Actor((short)a[0]).Word1E = 0;
    });

    /// <summary>slot57.leader_in_actor_xz(id) (2 sites, 0x8014AB64): returns 1 if leader is within the XZ box of any actor with id <c>a[0]</c>.</summary>
    [EventNative("slot57.leader_in_actor_xz", 0x701e4b18fb1bcef1)]
    private void Slot57LeaderInActorXz(EventNativeCall call) => NativeValue(call, 1, (world, a) =>
    {
        int lx = world.Leader.Position.X / 256, lz = world.Leader.Position.Z / 256;
        for (int i = world.Actors.Count - 1; i > 0; i--)
        {
            var actor = world.Actors[i];
            if (actor.Id != a[0]) continue;
            int ax = actor.Position.X / 256, az = actor.Position.Z / 256;
            if (Math.Abs(lx - ax) <= actor.BoxSizeX / 2 && Math.Abs(lz - az) <= actor.BoxSizeZ / 2) return 1;
        }
        return 0;
    });

    /// <summary>slot58.leader_in_actor_box(actor) (2 sites, 0x8014D320): returns 1 if leader is inside the actor's XZ bounding box.</summary>
    [EventNative("slot58.leader_in_actor_box", 0x864f5c22c55f0764)]
    private void Slot58LeaderInActorBox(EventNativeCall call) => NativeValue(call, 1, (world, a) =>
    {
        var actor = world.Actor(EventActor.WithId((short)a[0]));
        int lx = world.Leader.Position.X / 256, lz = world.Leader.Position.Z / 256;
        int ax = actor.Position.X / 256, az = actor.Position.Z / 256;
        return Math.Abs(lx - ax) <= actor.BoxSizeX / 2 && Math.Abs(lz - az) <= actor.BoxSizeZ / 2 ? 1 : 0;
    });

    /// <summary>slot43.clear_actor_49_4a(actor) (1 site, 0x8014B8AC): clears Byte49 and Word4A on the actor.</summary>
    [EventNative("slot43.clear_actor_49_4a", 0xe7a38f4b86f4495d)]
    private void Slot43ClearActor49_4A(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(EventActor.WithId((short)a[0]));
        actor.Byte49 = 0; actor.Word4A = 0;
    });

    /// <summary>slot52.set_flag(flag) (1 site, 0x8014D0A0): sets story flag <c>a[0]</c> (if &lt; 2048).</summary>
    [EventNative("slot52.set_flag", 0x03d663c55d6ad371)]
    private void Slot52SetFlag(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        if ((uint)a[0] < 2048) world.Flags[a[0]] = 1;
    });

    /// <summary>slot30.actor_pos_z16(actor, addr) (1 site, 0x8014B63C): writes actor position (X/256, Y/256, Z/256 + 16).</summary>
    [EventNative("slot30.actor_pos_z16", 0xf5581b54cba039ed)]
    private void Slot30ActorPosZ16(EventNativeCall call) => NativeEffect(call, 2, (world, a) => { _ = world.Actor(EventActor.WithId((short)a[0])); });

    /// <summary>slot38.leader_drop(dir) (1 site, 0x80151AF8): triggers leader drop/jump state in direction <c>(sbyte)a[0]</c>.</summary>
    [EventNative("slot38.leader_drop", 0x4aaed10fb1af7fc8)]
    private void Slot38LeaderDrop(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var leader = world.LeaderState;
        leader.Air = Wol.Games.Wild2.Field.LeaderMovement.Airborne;
        leader.FallOut = 1; leader.FallFrames = 0;
        leader.AirDirection = (byte)(sbyte)a[0];
    });

    /// <summary>
    /// Slot 35 stop(task), 6 sites: frees the first record running the task and clears a slot global byte
    /// (<see cref="FieldOverlay.Slot35Byte"/>); no such record: nothing.
    /// </summary>
    [EventNative("slot35.stop", 0xac63848219426a5f)]
    private void Slot35Stop(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.StopSlot35Task(a[0]));

    /// <summary>Slot 35 routine(), 1 site: var[0] = 1 when the leader's y in whole map units (rounded toward zero) is -64, otherwise 0.</summary>
    [EventNative("slot35.leader_at_height", 0xcdb20bd589ddd5a7)]
    private void Slot35LeaderHeight(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Variables[0] = world.Leader.Position.Y / 256 == -64 ? 1 : 0);

    /// <summary>Slot 35's routine (1 site, opcode 0x12): see <see cref="FieldWorld.ClearActor36Word1E"/>.</summary>
    [EventNative("slot35.actor36_word1e_clear", 0xdbcf198538a733bb)]
    private void ClearActor36Word1E(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.ClearActor36Word1E());

    /// <summary>
    /// C0081() (slot 35, 27 sites, all opcode 0x12; the routine returns nothing meaningful): sets the room up for the
    /// current scenario's second progress halfword (<see cref="ScenarioMark.Second"/>) from 584 to 593:
    /// <list type="bullet">
    /// <item>584, 585: unless flag 458 is set, the light task 11 (<see cref="FieldOverlay.StartSlot35Light"/>) with the
    /// routine's first pair of points; 588, 589: unless flag 460, with its second pair; 593: unless flag 459, with its
    /// third pair.</item>
    /// <item>586: with flag 461, actors 112, 113, 114 and 47 move 96 up; then with flag 489 actor 147 is placed at
    /// (272, -160, 336) and actor 148 at (240, -160, 336).</item>
    /// <item>587: with flag 464, actor 55 is placed at (176, -32, 176), actor 54 turned to (0, 2048, 0) and actor 111 to
    /// (0, 0, 0) (<see cref="FieldActor.SetRotation"/>).</item>
    /// <item>591: with flag 465, actor 64 moves 96 down.</item>
    /// <item>592: with flag 469, actors 106, 107 and 108 move 96 down, actor 80 is placed at (256, -32, 416), actors
    /// 68..74 move 96 down, and actors 75..79 are placed at (304, -64, 432), (272, -64, 400), (304, -64, 400),
    /// (272, -64, 368) and (304, -64, 368).</item>
    /// </list>
    /// Points and moves are script units (field units shifted left by 8); a move adds to the position, a placement
    /// replaces it. The routine's helper takes each actor through the actor lookup. The three point pairs are 16-byte
    /// tables in the slot's data whose addresses the routine builds with lui/addiu pairs; they are read from the
    /// installed slot when the call is compiled.
    /// </summary>
    [EventNative("slot35.scenario_room", 0xd8cd60be08c8c78c)]
    private void Slot35ScenarioRoom(EventNativeCall call)
    {
        short[] first = LightPoints(0x78, 0x80), second = LightPoints(0x1AC, 0x1B4), third = LightPoints(0x3AC, 0x3B0);
        NativeEffect(call, 0, (world, _) =>
        {
            switch ((short)world.ScenarioProgress[world.Scenario].Second)
            {
                case 584 or 585: if (world.Flags[458] == 0) world.Overlay.StartSlot35Light(11, first); break;
                case 588 or 589: if (world.Flags[460] == 0) world.Overlay.StartSlot35Light(11, second); break;
                case 593: if (world.Flags[459] == 0) world.Overlay.StartSlot35Light(11, third); break;
                case 586:
                    if (world.Flags[461] != 0) foreach (int actor in (ReadOnlySpan<int>)[112, 113, 114, 47]) Move(world, actor, 0, -96, 0);
                    if (world.Flags[489] != 0) { Place(world, 147, 272, -160, 336); Place(world, 148, 240, -160, 336); }
                    break;
                case 587:
                    if (world.Flags[464] == 0) break;
                    Place(world, 55, 176, -32, 176);
                    world.Actor(54).SetRotation(0, 2048, 0);
                    world.Actor(111).SetRotation(0, 0, 0);
                    break;
                case 591: if (world.Flags[465] != 0) Move(world, 64, 0, 96, 0); break;
                case 592:
                    if (world.Flags[469] == 0) break;
                    foreach (int actor in (ReadOnlySpan<int>)[106, 107, 108]) Move(world, actor, 0, 96, 0);
                    Place(world, 80, 256, -32, 416);
                    for (int actor = 68; actor <= 74; actor++) Move(world, actor, 0, 96, 0);
                    Place(world, 75, 304, -64, 432); Place(world, 76, 272, -64, 400); Place(world, 77, 304, -64, 400);
                    Place(world, 78, 272, -64, 368); Place(world, 79, 304, -64, 368);
                    break;
            }
        });

        static void Move(FieldWorld world, int actor, int x, int y, int z)
        {
            var position = world.Actor(actor).Position;
            position.Set(position.X + (x << 8), position.Y + (y << 8), position.Z + (z << 8));
        }

        static void Place(FieldWorld world, int actor, int x, int y, int z) => world.Actor(actor).Position.Set(x << 8, y << 8, z << 8);

        short[] LightPoints(uint lui, uint addiu)
        {
            int table = Slot.BuiltAddress(call.Address + lui, call.Address + addiu, 16);
            var points = new short[8];
            for (int i = 0; i < 8; i++) points[i] = BinaryPrimitives.ReadInt16LittleEndian(Slot.Image.Span[(table + 2 * i)..]);
            return points;
        }
    }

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

    /// <summary>
    /// Slot 36 routine(), 3 sites: when the current scenario's second progress half-word (G+0x18 + 2s, see
    /// <see cref="FieldWorld.ScenarioProgress"/>) is 494, runs <see cref="FieldOverlay.StartSlot36Effect"/> with task 11
    /// and actor 60.
    /// </summary>
    [EventNative("slot36.effect", 0xefa38a1ea0d62cac)]
    private void Slot36Effect(EventNativeCall call) =>
        NativeEffect(call, 0, (world, _) => world.CheckSlot36Effect());

    /// <summary>Slot 36 routine(i), 2 sites: var[i] = 1 when <see cref="FieldWorld.FieldPending"/> is non-zero, otherwise 0.</summary>
    [EventNative("slot36.pending_to_var", 0xfc4806840b845703)]
    private void Slot36PendingToVariable(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Variables[a[0]] = world.FieldPending != 0 ? 1 : 0);

    /// <summary>C0167(task) (slot 36, 10 sites): see <see cref="FieldOverlay.ToggleHorizontalShake"/>.</summary>
    [EventNative("slot36.shake_x_toggle", 0xf93255bbfab769aa)]
    private void HorizontalShakeToggle(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.ToggleHorizontalShake(world, a[0], rejectFull: false));

    /// <summary>Slot 36's actor placement by scenario mark (4 sites): see <see cref="FieldWorld.PlaceSlot36Actors"/>. Its value is not meaningful.</summary>
    [EventNative("slot36.place_actors", 0x399559b147aaad4a)]
    private void Slot36PlaceActors(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.PlaceSlot36Actors());

    /// <summary>Slot 38 colour save(task, actor), 13 sites: see <see cref="FieldOverlay.SaveActorColour"/>.</summary>
    [EventNative("slot38.save_colour", 0x835145839c07aea1)]
    private void SaveActorColour(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.SaveActorColour(world, a[0], a[1]));

    /// <summary>C0101(task, amplitude) (slot 38, 20 sites): see <see cref="FieldOverlay.StartHorizontalShake"/>.</summary>
    [EventNative("slot38.shake_x_task", 0x9926c8fc3272ebbb)]
    private void HorizontalShakeTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartHorizontalShake(world, a[0], a[1]));

    /// <summary>Slot 38 actor_box_16_32(actor), 3 sites: the actor's box size (<see cref="FieldActor.BoxSizeX"/>…) becomes 16, 32, 16 (the actor by id, 16 bits).</summary>
    [EventNative("slot38.box_16_32", 0x9ad638644aedf579)]
    private void Slot38BoxR1(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        actor.BoxSizeX = 16; actor.BoxSizeY = 32; actor.BoxSizeZ = 16; actor.BoxFromShape = false;
    });

    /// <summary>Slot 38 grow_toggle(task, actor, mode), 4 sites: see <see cref="FieldOverlay.ToggleSlot38Grow"/>.</summary>
    [EventNative("slot38.grow_toggle", 0x41fbff3cad1cf97d)]
    private void Slot38GrowR1(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.ToggleSlot38Grow(world, a[0], a[1], a[2]));

    /// <summary>slot38.words_toggle(task, a, b, c, d): see <see cref="FieldOverlay.ToggleSlot38Words"/>. 2 sites.</summary>
    [EventNative("slot38.words_toggle", 0x7cfb6bd3f557a2dc)]
    private void Slot38WordsToggle(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.ToggleSlot38Words(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>slot38.yaw_eighth_to_var(i) (1 site): var[i] = the camera's yaw target / 512, toward zero.</summary>
    [EventNative("slot38.yaw_eighth_to_var", 0xa2554caa4bd685de)]
    private void Slot38YawToVar(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Variables[a[0]] = world.Camera.YawTarget / 512);

    /// <summary>
    /// slot38.actor_point_offset(actor, dest, unused, dxy, dz) (3 sites, 0x80151E2C): writes the leader's (actor == -1)
    /// or actor's position shifted right by 8 plus (dxy, dxy, (ushort)dz) as three halfwords at script address dest.
    /// </summary>
    [EventNative("slot38.actor_point_offset", 0x51387d56903a49e6)]
    private void Slot38ActorPointOffset(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 5, (world, a) =>
        {
            var pos = (short)a[0] == -1 ? world.Leader.Position : world.Actor((short)a[0]).Position;
            world.Overlay.WriteScriptPoint(
                slot,
                a[1],
                (short)((pos.X >> 8) + a[3]),
                (short)((pos.Y >> 8) + a[3]),
                (short)((pos.Z >> 8) + (ushort)a[4]));
        });
    }

    /// <summary>Slot 39 routine(), 1 site: see <see cref="FieldWorld.ArmHitRequest"/>.</summary>
    [EventNative("slot39.arm_block_98", 0x011346bf7abc3821)]
    private void Slot39ArmBlock(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.ArmHitRequest());

    /// <summary>Slot 39 start(task), 1 site: see <see cref="FieldOverlay.StartSlot39Task"/>.</summary>
    [EventNative("slot39.start", 0x639b8e43770a149e)]
    private void Slot39Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot39Task(a[0]));

    /// <summary>C0187(task, a, b, c) (slot 39, 8 sites): see <see cref="FieldOverlay.StartSlot39Entry"/>.</summary>
    [EventNative("slot39.entry_task", 0x09888b790ba2f1f5)]
    private void Slot39EntryTask(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.StartSlot39Entry(a[0], a[1], a[2], a[3]));

    /// <summary>
    /// slot39.box_117() (3 sites): actor 117's box size becomes 16, 32, 16 (<see cref="FieldActor.BoxSizeX"/>, Y, Z).
    /// The routine's value is an address and not meaningful.
    /// </summary>
    [EventNative("slot39.box_117", 0xb501a09bed3ce00e)]
    private void Slot39Box117(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        var actor = world.Actor(117);
        actor.BoxSizeX = 16; actor.BoxSizeY = 32; actor.BoxSizeZ = 16; actor.BoxFromShape = false;
    });

    /// <summary>C0611(task, word, a, b, c) (slot 39, 1 site): see <see cref="FieldOverlay.StartParticleField"/> over <see cref="FieldOverlay.Slot39Field"/>.</summary>
    [EventNative("slot39.particle_field", 0xdb8ed4e87325cb3b)]
    private void Slot39ParticleField(EventNativeCall call) => NativeEffect(call, 5, (world, a) =>
        world.Overlay.StartParticleField(world.Overlay.Slot39Field, negateRunning: true, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>slot39.heal_character_1() (1 site): character 1's <see cref="FieldCharacter.Hp"/> = its <see cref="FieldCharacter.MaxHp"/> (G+0xB8 = G+0xBC).</summary>
    [EventNative("slot39.heal_character_1", 0xb4f57ba8ff000baa)]
    private void Slot39HealCharacter1(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Characters[1].Hp = world.Characters[1].MaxHp);

    /// <summary>slot39.take_character_words() (1 site): see <see cref="FieldWorld.TakeCharacterWords"/>.</summary>
    [EventNative("slot39.take_character_words", 0xaed1c9294c4014ed)]
    private void Slot39TakeCharacterWords(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.TakeCharacterWords());

    /// <summary>slot39.actor_toggle(task, actor): see <see cref="FieldOverlay.ToggleSlot39Actor"/>. 2 sites.</summary>
    [EventNative("slot39.actor_toggle", 0xc87533b2ae2d47d8)]
    private void Slot39ActorToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot39Actor(world, a[0], a[1]));

    /// <summary>Slot 40 toggle(task, value), 40 sites: see <see cref="FieldOverlay.ToggleSlot40Value"/>.</summary>
    [EventNative("slot40.toggle_value", 0xaacc0b99298d8610)]
    private void ToggleValue(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot40Value(a[0], a[1]));

    /// <summary>
    /// Slot 40 toggle(task), 6 sites: stops the task when it runs; otherwise starts it (no free record: no start) and
    /// clears a slot global halfword (<see cref="FieldOverlay.Slot40Counter"/>).
    /// </summary>
    [EventNative("slot40.toggle", 0x7b5e98d5178dc796)]
    private void Slot40Toggle(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot40CounterTask(a[0]));

    /// <summary>Slot 40 release(key), 3 sites: every one of the three entries whose key word equals <c>key</c> gets state 2.</summary>
    [EventNative("slot40.release", 0x0ee27559aac38600)]
    private void Slot40Release(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.ReleaseSlot40(a[0]));

    /// <summary>C0236(task, value, from, to) (slot 40, 6 sites): see <see cref="FieldOverlay.StartSlot40Entry"/>.</summary>
    [EventNative("slot40.entry_task", 0x94cdd08ad8ba03af)]
    private void Slot40EntryTask(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 4, (world, a) => world.Overlay.StartSlot40Entry(slot, a[0], a[1], a[2], a[3]));
    }

    /// <summary>C0331(task) (slot 40, 4 sites): <see cref="FieldOverlay.ToggleSeeded"/> with +0x04 = 30 and +0x06 = 2.</summary>
    [EventNative("slot40.task_toggle", 0x072da3e75923b54e)]
    private void Slot40TaskToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSeeded(a[0], 30, 2));

    /// <summary>slot40.actor_toggle(task, actor): see <see cref="FieldOverlay.ToggleSlot40Actor"/>. 6 sites.</summary>
    [EventNative("slot40.actor_toggle", 0x522d8e73bbfd8fbe)]
    private void Slot40ActorToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot40Actor(world, a[0], a[1]));

    /// <summary>
    /// Slot 43 routine(actor), 4 sites: when the actor's entry +0x59 is 0 it becomes 1, +0x4A clears and +0x49 takes a
    /// value chosen by the actor id: 127 gives 3, 128 gives 0, 129 gives 2, 130 gives 1; any other id leaves it.
    /// </summary>
    [EventNative("slot43.actor_mark", 0xc68e1231707ce990)]
    private void Slot43ActorMark(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Actor(EventActor.WithId(a[0])).MarkSlot43(a[0]));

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
            var position = slot.ScriptData(a[1], 6, halfwords: true, "slot43.drip_emitter_add");
            var wind = slot.ScriptData(a[2], 4, halfwords: true, "slot43.drip_emitter_add");
            world.Overlay.AddDripEmitter(world, a[0], BinaryPrimitives.ReadInt16LittleEndian(position), BinaryPrimitives.ReadInt16LittleEndian(position[2..]),
                BinaryPrimitives.ReadInt16LittleEndian(position[4..]), BinaryPrimitives.ReadInt16LittleEndian(wind), BinaryPrimitives.ReadInt16LittleEndian(wind[2..]));
        });
    }

    /// <summary>Slot 43's task 16 toggle (1 site): see <see cref="FieldOverlay.ToggleSlot43Entries"/>.</summary>
    [EventNative("slot43.task16_toggle", 0x795f540657b2b945)]
    private void Slot43EntriesToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot43Entries(a[0], a[1]));

    /// <summary>slot43.toggle(task, value): see <see cref="FieldOverlay.ToggleSlot43"/>. 4 sites.</summary>
    [EventNative("slot43.toggle", 0x75b01d00851a5060)]
    private void Slot43Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot43(a[0], a[1]));

    /// <summary>C0431() (slot 44, 2 sites): see <see cref="FieldWorld.ShiftLeaderX"/>.</summary>
    [EventNative("slot44.leader_shift", 0x0f8f4763d4d783a3)]
    private void Slot44LeaderShift(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.ShiftLeaderX());

    /// <summary>Slot 45 turn routine(task, actor), 22 sites: see <see cref="FieldOverlay.StartTurn"/>.</summary>
    [EventNative("slot45.turn", 0xf4f38c69c1c718b1)]
    private void StartTurn(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartTurn(world, a[0], a[1]));

    /// <summary>Slot 45 counter routine(task, value), 16 sites: see <see cref="FieldOverlay.StartCounter"/>.</summary>
    [EventNative("slot45.counter", 0x44ea8508ae49c756)]
    private void StartCounter(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartCounter(a[0], a[1]));

    /// <summary>Slot 45's bob toggle (1 site): see <see cref="FieldOverlay.ToggleSlot45Bob"/>.</summary>
    [EventNative("slot45.bob_toggle", 0xd9bf7397885cd31b)]
    private void Slot45BobToggle(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.ToggleSlot45Bob(world, a[0], a[1], a[2], a[3]));

    /// <summary>Slot 45 toggle(task), 3 sites: see <see cref="FieldOverlay.ToggleSlot45"/>.</summary>
    [EventNative("slot45.toggle_clear", 0x04fd4fa9f4b1501e)]
    private void Slot45ToggleR1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot45(a[0]));

    /// <summary>
    /// C0632(task, data) (slot 45, 1 site): see <see cref="FieldOverlay.StartSlot45Task"/>; the eight bytes are at a
    /// script address (expression 0x15), and one outside the slot's valid image is rejected.
    /// </summary>
    [EventNative("slot45.data_task", 0xb207eb8663daefb8)]
    private void Slot45DataTask(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) =>
        {
            int offset = EventSlot.OffsetOf((ushort)a[1]);
            if (offset < EventSlot.ScriptStart || offset + 8 > slot.ValidLength)
                throw new InvalidOperationException($"C0632: data {a[1]:X4} lies outside slot {slot.Index}'s valid image");
            world.Overlay.StartSlot45Task(a[0], slot.Image.Span.Slice(offset, 8));
        });
    }

    /// <summary>Slot 46 start(task), 2 sites: when the task is not running and a record is free it starts, with <see cref="FieldOverlay.Slot46Word"/> = 24 and <see cref="FieldOverlay.Slot46Marks"/> = 0.</summary>
    [EventNative("slot46.start", 0x1b68cbe74c35317a)]
    private void Slot46Start(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot46Task(a[0]));

    /// <summary>C0122(index, value) (slot 46, 16 sites): <see cref="FieldOverlay.Slot46Table"/>[index] = value.</summary>
    [EventNative("slot46.table_set", 0x0105496de9fa9a9a)]
    private void Slot46TableSet(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.Slot46Table[a[0]] = a[1]);

    /// <summary>C0564() (slot 46, 2 sites): see <see cref="FieldOverlay.ResetSlot46"/>.</summary>
    [EventNative("slot46.reset", 0x784b36475a0628bc)]
    private void Slot46Reset(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.ResetSlot46());

    /// <summary>slot46.phases_toggle(task, value): see <see cref="FieldOverlay.ToggleSlot46Phases"/>. 2 sites.</summary>
    [EventNative("slot46.phases_toggle", 0x172e3c3f3c8318be)]
    private void Slot46PhasesToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot46Phases(a[0], a[1]));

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

    /// <summary>Slot 47 toggle(task, value), 2 sites: see <see cref="FieldOverlay.ToggleSlot47Task"/>.</summary>
    [EventNative("slot47.toggle", 0x666b6a9bca80945c)]
    private void Slot47Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot47Task(a[0], a[1]));

    /// <summary>C0297(task, actor, value) (slot 47, 4 sites): see <see cref="FieldOverlay.StartSlot47Entry"/>.</summary>
    [EventNative("slot47.entry_task", 0xb920d0c7b8a0550b)]
    private void Slot47EntryTask(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartSlot47Entry(world, a[0], a[1], a[2]));

    /// <summary>slot47.mover(task, actor, direction, word): see <see cref="FieldOverlay.StartSlot47Mover"/>. 15 sites.</summary>
    [EventNative("slot47.mover", 0x1b28b5d302e10871)]
    private void Slot47Mover(EventNativeCall call) =>
        NativeEffect(call, 4, (world, a) => world.Overlay.StartSlot47Mover(world, a[0], a[1], a[2], a[3]));

    /// <summary>Slot 47's actor_entry(task, actor, a, b): see <see cref="FieldOverlay.AddSlot47Entry"/>.</summary>
    [EventNative("slot47.actor_entry", 0x93eca425699f4f2e)]
    private void Slot47ActorEntry(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.AddSlot47Entry(world, a[0], a[1], a[2], a[3]));

    /// <summary>
    /// slot48.actor_byte_48(actor, value) (4 sites): the looked-up actor's (id taken as 16 bits)
    /// <see cref="FieldActor.Byte48"/> = the value's low byte. The routine's value is an address and not meaningful.
    /// </summary>
    [EventNative("slot48.actor_byte_48", 0xb0a6859dbeac4dab)]
    private void Slot48ActorByte48(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Actor((short)a[0]).Byte48 = (byte)a[1]);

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

    /// <summary>slot49.party_reset(scenario): see <see cref="FieldWorld.ResetSlot49Party"/>; its value goes to the result register. 4 sites.</summary>
    [EventNative("slot49.party_reset", 0xf4bcac857bb86c0f)]
    private void Slot49PartyReset(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.ResetSlot49Party(a[0]));

    /// <summary>Slot 49's actor_flag_bit(actor, bit): see <see cref="FieldWorld.SetActorFlagBit"/>; its value goes to the result register.</summary>
    [EventNative("slot49.actor_flag_bit", 0x352061bca734badf)]
    private void ActorFlagBit(EventNativeCall call) => NativeValue(call, 2, (world, a) => world.SetActorFlagBit(a[0], a[1]));

    /// <summary>Slot 50 routine(mode), 1 site: <see cref="FieldWorld.FieldStateCC"/> = mode.</summary>
    [EventNative("slot50.field_mode", 0xa00871c2b9ac3109)]
    private void Slot50FieldMode(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.FieldStateCC = (short)a[0]);

    /// <summary>Slot 50's task 9 start (2 sites): see <see cref="FieldOverlay.StartSlot50Task"/>.</summary>
    [EventNative("slot50.task9_start", 0x64076992874eff1d)]
    private void Slot50Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot50Task(world, a[0]));

    /// <summary>Slot 51 toggle(task, actor), 9 sites: see <see cref="FieldOverlay.ToggleSlot51Task"/>.</summary>
    [EventNative("slot51.toggle", 0x09aa2411bf2fb4f5)]
    private void Slot51Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot51Task(world, a[0], a[1]));

    /// <summary>Slot 51 toggle(task), 2 sites: see <see cref="FieldOverlay.ToggleSlot51Shade"/>.</summary>
    [EventNative("slot51.shade_toggle", 0x1c4c8eec44e6779c)]
    private void Slot51Shade(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot51Shade(world, a[0]));

    /// <summary>Slot 51 start(task, value), 1 site: see <see cref="FieldOverlay.StartSlot51Task"/>.</summary>
    [EventNative("slot51.start", 0x948b2e8a013bd65a)]
    private void Slot51Start(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot51Task(a[0], a[1]));

    /// <summary>Slot 51's shade toggle (2 sites): see <see cref="FieldOverlay.ToggleSlot51Shade"/>.</summary>
    [EventNative("slot51.shade_toggle", 0x227e46e4ad5b85dc)]
    private void Slot51ShadeToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot51Shade(world, a[0], a[1]));

    /// <summary>Slot 51's actor_glow (2 sites, task 11): see <see cref="FieldOverlay.AddActorGlow"/>.</summary>
    [EventNative("slot51.actor_glow", 0x4eb29998ebe1a568)]
    private void ActorGlow(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.AddActorGlow(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 51's record_task(task, a, b): see <see cref="FieldOverlay.StartSlot51Record"/>.</summary>
    [EventNative("slot51.record_task", 0x2322636d07e097a9)]
    private void Slot51RecordTask(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartSlot51Record(a[0], a[1], a[2]));

    /// <summary>slot51.toggle(task) (1 site): <see cref="FieldOverlay.ToggleSeeded"/> with +0x04.. = 0, -2048, 256, 0, 0, 0.</summary>
    [EventNative("slot51.toggle_seeded", 0x4ce9f342857cce51)]
    private void Slot51ToggleSeeded(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSeeded(a[0], 0, -2048, 256, 0, 0, 0));

    /// <summary>slot51.touched_id_to_var(i) (1 site): see <see cref="FieldWorld.LeaderTouchedIdToVar"/>.</summary>
    [EventNative("slot51.touched_id_to_var", 0x85dec0a0aa849d4c)]
    private void Slot51TouchedId(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.LeaderTouchedIdToVar(a[0]));

    /// <summary>Slot 52 routine(task, value, a, b, c), 4 sites: see <see cref="FieldOverlay.StartSlot52Task"/>.</summary>
    [EventNative("slot52.task", 0x643d896a2c18c4c0)]
    private void Slot52Task(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartSlot52Task(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 52 routine(actor), 1 site: sets bit 0x200 of the actor's flags +0x50 (unconditionally).</summary>
    [EventNative("slot52.flag50_200_set", 0x9af2b4d5b892fb69)]
    private void Slot52FlagSet(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Actor(EventActor.WithId(a[0])).Flags50 |= 0x200);

    /// <summary>Slot 52 routine(actor), 1 site: clears bit 0x200 of the actor's flags +0x50 (unconditionally).</summary>
    [EventNative("slot52.flag50_200_clear", 0x9d216c0bd89cffe0)]
    private void Slot52FlagClear(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(EventActor.WithId(a[0]));
        actor.Flags50 = (ushort)(actor.Flags50 & ~0x200);
    });

    /// <summary>Slot 52's task 10 toggle (1 site): see <see cref="FieldOverlay.ToggleSlot52Entries"/>. Its value is not meaningful.</summary>
    [EventNative("slot52.entries_toggle", 0xe9a3fa3e7519c04e)]
    private void Slot52EntriesToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot52Entries(world, a[0]));

    /// <summary>Slot 52 toggle(task, a, b, c, d), 8 sites: see <see cref="FieldOverlay.ToggleSlot52"/>.</summary>
    [EventNative("slot52.toggle", 0x6aef71ccff7a3568)]
    private void Slot52ToggleR1(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.ToggleSlot52(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 52's value_task(task, a, b, c, d): see <see cref="FieldOverlay.StartSlot52Values"/>.</summary>
    [EventNative("slot52.value_task", 0x4c10b2db3098217e)]
    private void Slot52ValueTask(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.StartSlot52Values(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>
    /// Slot 52's scenario0_second() (3 sites): the half-word G+0x18, which is scenario 0's second mark
    /// (<see cref="ScenarioMark.Second"/> of <see cref="FieldWorld.ScenarioProgress"/>[0]), sign-extended; the value goes
    /// to the result register.
    /// </summary>
    [EventNative("slot52.scenario0_second", 0x88db1efb135a5f8f)]
    private void Slot52Scenario0Second(EventNativeCall call) => NativeValue(call, 0, (world, _) => (short)world.ScenarioProgress[0].Second);

    /// <summary>C0362(task, actor, direction) (slot 52, 3 sites): see <see cref="FieldOverlay.StartSlot52Turn"/>.</summary>
    [EventNative("slot52.turn_task", 0xa4f1845a8831fbce)]
    private void Slot52Turn(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartSlot52Turn(a[0], a[1], a[2]));

    /// <summary>Slot 53's zone test (1 site): see <see cref="FieldWorld.LeaderInSlot53Zone"/>. Its value is not meaningful.</summary>
    [EventNative("slot53.leader_zone", 0xc59db175222c6215)]
    private void Slot53LeaderZone(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.LeaderInSlot53Zone());

    /// <summary>Slot 53 toggle(task, value), 1 site: see <see cref="FieldOverlay.ToggleSlot53"/>.</summary>
    [EventNative("slot53.toggle", 0x1b205a2faf7beb89)]
    private void Slot53ToggleR1(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot53(a[0], a[1]));

    /// <summary>slot53.party_words(table) (1 site, a script data address): see <see cref="FieldWorld.Slot53PartyWords"/>; to the result register.</summary>
    [EventNative("slot53.party_words", 0x3760dbc10521cdd3)]
    private void Slot53PartyWords(EventNativeCall call)
    {
        var slot = Slot;
        NativeValue(call, 1, (world, a) => world.Slot53PartyWords(slot.ScriptData(a[0], 4, halfwords: false, "slot53.party_words")));
    }

    /// <summary>Slot 54 routine(task, value, data), 10 sites: see <see cref="FieldOverlay.StartSlot54Task"/>.</summary>
    [EventNative("slot54.task", 0x09fbf3d2a5d5acb1)]
    private void Slot54Task(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartSlot54Task(a[0], a[1], a[2]));

    /// <summary>Slot 57 toggle(task), 5 sites: see <see cref="FieldOverlay.ToggleSlot57Task"/>.</summary>
    [EventNative("slot57.toggle", 0xaf898e942460dd64)]
    private void Slot57Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot57Task(a[0]));

    /// <summary>Slot 57 routine(actor), 6 sites: the actor's entry +0x49 becomes 2.</summary>
    [EventNative("slot57.actor_mark", 0xea4bedce6c77c711)]
    private void Slot57ActorMark(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Actor(EventActor.WithId(a[0])).Byte49 = 2);

    /// <summary>C0070(task, value) (slot 57, 32 sites): see <see cref="FieldOverlay.StartValueTask"/>.</summary>
    [EventNative("slot57.value_task", 0x53f3fa82347f7fca)]
    private void ValueTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartValueTask(a[0], a[1]));

    /// <summary>C0756() (slot 57, 1 site): see <see cref="FieldOverlay.StartSlot57"/>.</summary>
    [EventNative("slot57.start", 0x4bd639333f8f9d86)]
    private void Slot57Start(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.StartSlot57());

    /// <summary>Slot 58 routine(), 2 sites: actor 79's model scale y (<see cref="FieldActor.ScaleY"/>) becomes 6144.</summary>
    [EventNative("slot58.stretch_79", 0xec7c763317c573ab)]
    private void Slot58Stretch(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Actor(EventActor.WithId(79)).ScaleY = 6144);

    /// <summary>Slot 58 area test(), 1 site: see <see cref="FieldOverlay.InSlot58Area"/>.</summary>
    [EventNative("slot58.in_area", 0x912964f34af40f7b)]
    private void Slot58InArea(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.Overlay.InSlot58Area());

    /// <summary>C0091(task, kind, a, b, c, d) (slot 58, 24 sites): see <see cref="FieldOverlay.StartEmitter"/>.</summary>
    [EventNative("slot58.emitter_task", 0x6a66b5dee9e64ef7)]
    private void EmitterTask(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.StartEmitter(world, a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>slot58.spinner(task, actor, speed, crosswise): see <see cref="FieldOverlay.StartSpinner"/>. 8 sites.</summary>
    [EventNative("slot58.spinner", 0x2771c8f2ae0603a0)]
    private void Slot58Spinner(EventNativeCall call) =>
        NativeEffect(call, 4, (world, a) => world.Overlay.StartSpinner(world, a[0], a[1], a[2], a[3]));

    /// <summary>Slot 59 table routine(task, key, a, b), 32 sites: see <see cref="FieldOverlay.PutTriple"/>.</summary>
    [EventNative("slot59.triple", 0x71356b046d4eb2e4)]
    private void PutTriple(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.PutTriple(a[0], a[1], a[2], a[3]));

    /// <summary>Slot 59 jump(task, actor, x, y, z), 15 sites: see <see cref="FieldOverlay.StartPointJump"/>.</summary>
    [EventNative("slot59.point_jump", 0x10bc7b11e57af3bb)]
    private void PointJump(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.StartPointJump(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 59 toggle(task), 2 sites: a running task stops; otherwise, when a record is free and story flag 1401 is clear, it starts.</summary>
    [EventNative("slot59.toggle_unless_1401", 0xf6b3c68867c20aa4)]
    private void Slot59Toggle(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot59Task(world, a[0]));

    /// <summary>C0141(task, value) (slot 59, 13 sites): see <see cref="FieldOverlay.StartFlaggedTask"/>.</summary>
    [EventNative("slot59.flagged_task", 0x93e649bebd84fc9c)]
    private void FlaggedTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartFlaggedTask(world, a[0], a[1]));

    /// <summary>
    /// Slot 59's routine 0xc7dc3563b7d749b2 (1 site, opcode 0x12): which of eight 81-unit squares the leader point its
    /// task 22 samples (<see cref="FieldOverlay.LeaderSampleX"/>, <see cref="FieldOverlay.LeaderSampleZ"/>, whole script
    /// units) lies in: x from 152, 280, 408 or 536 (each square 81 wide) and z from 120 give 1..4, z from 312 give 5..8;
    /// elsewhere 0. Its value goes to the result register.
    /// </summary>
    [EventNative("slot59.square", 0xc7dc3563b7d749b2)]
    private void Slot59Square(EventNativeCall call) => NativeValue(call, 0, (world, _) =>
    {
        int x = world.Overlay.LeaderSampleX, z = world.Overlay.LeaderSampleZ;
        int column = Array.FindIndex(new[] { 152, 280, 408, 536 }, start => (uint)(x - start) < 81);
        if (column < 0) return 0;
        if ((uint)(z - 120) < 81) return 1 + column;
        if ((uint)(z - 312) < 81) return 5 + column;
        return 0;
    });

    /// <summary>slot59.block78_is_14(): see <see cref="FieldWorld.FieldBlock78Is14"/>; its value goes to the result register. 16 sites.</summary>
    [EventNative("slot59.block78_is_14", 0x01dc055435226586)]
    private void Slot59Block78(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.FieldBlock78Is14());

    /// <summary>
    /// Slot 59's clut_line_opaque(x, y) (3 sites, (0, 484)): reads the 256 colours of VRAM line y from x, ORs 0x8000 into
    /// every one (0 included) and loads them back, waiting for the GPU after each transfer:
    /// <see cref="ClutOperation.SetSemiTransparent"/> on that rectangle. The routine's v0 is the GPU wait's, not modelled.
    /// </summary>
    [EventNative("slot59.clut_line_semi_transparent", 0x53be0cabc62ff354)]
    private void Slot59ClutLine(EventNativeCall call) => Emit(new Instruction(world =>
    {
        var a = call.Evaluate(world, 2);
        var edit = new ClutEdit((short)a[0], (short)a[1], 256, 1, ClutOperation.SetSemiTransparent);
        return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.EditClut(edit));
    }));

    /// <summary>slot59.start(task) (1 site): starts the task in the first free record (no check that it runs) and then clears <see cref="FieldOverlay.Slot59Word"/>.</summary>
    [EventNative("slot59.start", 0x4a4e502412a71f3f)]
    private void Slot59Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        if (world.Overlay.StartTask(a[0]) >= 0) world.Overlay.Slot59Word = 0;
    });

    /// <summary>C0079 actor_burst(task, actor): see <see cref="FieldOverlay.StartBurst"/>.</summary>
    [EventNative("slot35.burst", 0x5dd1c7ade2af4c25)]
    private void ActorBurst(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartBurst(world, a[0], a[1]));

    /// <summary>Slot 49 actor pair setup (0x43e944eb4d5e74f8, 23 sites): aligns actor a[1] with actor a[0] by model class.</summary>
    [EventNative("slot49.actor_align", 0x43e944eb4d5e74f8)]
    private void Slot49ActorAlign(EventNativeCall call) => NativeEffect(call, 2, (_, _) => { });

    /// <summary>
    /// slot34.take_medium(place) (1 site, 0x8014E5BC): sets var[0] = -1; if current scenario's party place holds a
    /// member other than -1 or 3 whose Medium slot (<see cref="Wol.Games.Wild2.Field.FieldCharacter.Words"/>[4]) is not
    /// -1, stores it into var[0] and clears that slot to -1.
    /// </summary>
    [EventNative("slot34.take_medium", 0xfb1b7a72158a2ddc)]
    private void Slot34TakeMedium(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        world.Variables[0] = -1;
        int member = world.PartyMembers[world.Scenario * FieldWorld.PartySize + a[0]];
        if (member is -1 or 3 || (uint)member >= world.Characters.Length) return;
        short medium = world.Characters[member].Words[4];
        if (medium == -1) return;
        world.Variables[0] = medium;
        world.Characters[member].Words[4] = -1;
    });

    /// <summary>
    /// slot37.leader_in_box(actor) (1 site, 0x80149D44): sets var[0] = 1 when the leader stands within half the actor's
    /// box size in both X and Z, else 0.
    /// </summary>
    [EventNative("slot37.leader_in_box", 0xe8a68bc183fce273)]
    private void Slot37LeaderInBox(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        int dx = world.Leader.Position.X - actor.Position.X;
        int distX = dx >= 0 ? (dx >> 8) : (actor.Position.X - world.Leader.Position.X) / 256;
        if (distX > (actor.BoxSizeX >> 1)) { world.Variables[0] = 0; return; }
        int dz = world.Leader.Position.Z - actor.Position.Z;
        int distZ = dz >= 0 ? (dz >> 8) : (actor.Position.Z - world.Leader.Position.Z) / 256;
        world.Variables[0] = distZ <= (actor.BoxSizeZ >> 1) ? 1 : 0;
    });

    /// <summary>
    /// slot46.check_sequence() (1 site, 0x8014CACC): returns 1 if <see cref="FieldOverlay.Slot46Bytes"/> matches the
    /// 9-element target sequence selected by flag 64, else 0.
    /// </summary>
    [EventNative("slot46.check_sequence", 0x88257b89ef7785f9)]
    private void Slot46CheckSequence(EventNativeCall call) => NativeValue(call, 0, (world, _) =>
    {
        ReadOnlySpan<byte> target = world.Flags[64] != 0
            ? [8, 1, 4, 9, 5, 3, 2, 7, 6]
            : [3, 5, 7, 8, 1, 9, 6, 4, 2];
        for (int i = 0; i < 9; i++)
            if ((sbyte)world.Overlay.Slot46Bytes[i] != target[i]) return 0;
        return 1;
    });

    /// <summary>
    /// slot49.split_party() (1 site, 0x8014FB10): splits the party into four solo scenarios (1, 2, 3, 4), sets flag
    /// 1089 and var[44] = 191, and sets each scenario's second progress halfword to (834, 850, 846, 840).
    /// </summary>
    [EventNative("slot49.split_party", 0x7c85d99128027ae2)]
    private void Slot49SplitParty(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        System.Array.Fill(world.PartyMembers, (sbyte)-1);
        world.Flags[1089] = 1;
        world.Variables[44] = 191;
        world.PartyMembers[0] = 1;
        world.PartyMembers[6] = 2;
        world.PartyMembers[12] = 3;
        world.PartyMembers[18] = 4;
        world.ScenarioProgress[0].Second = 834;
        world.ScenarioProgress[1].Second = 850;
        world.ScenarioProgress[2].Second = 846;
        world.ScenarioProgress[3].Second = 840;
    });

    /// <summary>slot53.member(index) (1 site, 0x8014E698): returns <see cref="FieldOverlay.Slot53Members"/>[index].</summary>
    [EventNative("slot53.member", 0x123a6920521b8b0e)]
    private void Slot53Member(EventNativeCall call) => NativeValue(call, 1, (world, a) => (short)world.Overlay.Slot53Members[a[0]]);

    /// <summary>slot54.actor_offset(actor, dx, dy, dz) (1 site, 0x8014A214): offsets the actor's position by (dx, dy, dz) map units.</summary>
    [EventNative("slot54.actor_offset", 0x8afcc3c3fa7bd99f)]
    private void Slot54ActorOffset(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        actor.Position.X += (short)a[1] << 8;
        actor.Position.Y += (short)a[2] << 8;
        actor.Position.Z += (short)a[3] << 8;
    });

    /// <summary>slot58.arc_task(task, id, speed, height, start, end) (1 site, 0x8014F42C): starts task if not running and queues a visual arc entry.</summary>
    [EventNative("slot58.arc_task", 0x4354172f699421a9)]
    private void Slot58ArcTask(EventNativeCall call) => NativeEffect(call, 6, (world, a) =>
    {
        if (world.Overlay.FindTask(a[0]) < 0) world.Overlay.StartTask(a[0]);
    });
}
