// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using Wol.Engine.Flow;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;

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

    /// <summary>Slot 17's flake toggle (21 sites, task 20): see <see cref="FieldOverlay.ToggleFlakes"/>.</summary>
    [EventNative("slot17.flakes_toggle", 0xabce37d021f3316e)]
    private void FlakesToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleFlakes(world, a[0]));

    /// <summary>Slot 76's shell toggle (10 sites, task 8): see <see cref="FieldOverlay.ToggleShell"/>, 48 points of radius 16.</summary>
    [EventNative("slot76.shell_toggle", 0x6cbbed6cc3192d7d)]
    private void ShellToggle(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.ToggleShell(world, a[0], a[1], a[2], a[3], a[4], 48, 4));

    /// <summary>Slot 70's shell toggle (1 site, task 17): see <see cref="FieldOverlay.ToggleShell"/>, 192 points of radius 64.</summary>
    [EventNative("slot70.shell_toggle", 0x1e6192957eb94224)]
    private void WideShellToggle(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.ToggleShell(world, a[0], a[1], a[2], a[3], a[4], 192, 6));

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

    /// <summary>Slot 4's task 1 toggle (2 sites): see <see cref="FieldOverlay.ToggleSlot4Points"/>.</summary>
    [EventNative("slot4.points_toggle", 0x471bfca04a115275)]
    private void Slot4PointsToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot4Points(world, a[0]));

    /// <summary>Slot 27's task 10 toggle (2 sites): see <see cref="FieldOverlay.ToggleSlot27Task"/>.</summary>
    [EventNative("slot27.task10_toggle", 0xf05985965a6802f7)]
    private void Slot27Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot27Task(world, a[0]));

    /// <summary>Slot 50's task 9 start (2 sites): see <see cref="FieldOverlay.StartSlot50Task"/>.</summary>
    [EventNative("slot50.task9_start", 0x64076992874eff1d)]
    private void Slot50Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot50Task(world, a[0]));

    /// <summary>Slot 51's shade toggle (2 sites): see <see cref="FieldOverlay.ToggleSlot51Shade"/>.</summary>
    [EventNative("slot51.shade_toggle", 0x227e46e4ad5b85dc)]
    private void Slot51ShadeToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot51Shade(world, a[0], a[1]));

    /// <summary>The seeded block toggle (slots 62 and 77, 1 site each): see <see cref="FieldOverlay.ToggleSeededBlock"/>.</summary>
    [EventNative("task.seeded_block_toggle", 0x47c15cba49f02c5b)]
    private void SeededBlockToggle(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.ToggleSeededBlock(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 51's actor_glow (2 sites, task 11): see <see cref="FieldOverlay.AddActorGlow"/>.</summary>
    [EventNative("slot51.actor_glow", 0x4eb29998ebe1a568)]
    private void ActorGlow(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.AddActorGlow(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 109's effect record choice (2 sites): see <see cref="FieldOverlay.SetSlot109Record"/>. The addresses are that slot's own.</summary>
    [EventNative("slot109.effect_record", 0x84f9452d57a4720a)]
    private void Slot109EffectRecord(EventNativeCall call)
    {
        if (call.Slot != 109) throw Fail(EventFault.BadOperand, $"slot109.effect_record's data addresses are slot 109's, not slot {call.Slot}'s");
        NativeEffect(call, 1, (world, a) => world.Overlay.SetSlot109Record(a[0]));
    }

    /// <summary>Slot 113's effect record choice (2 sites): see <see cref="FieldOverlay.SetSlot113Records"/>. The addresses are that slot's own.</summary>
    [EventNative("slot113.effect_records", 0x790b7017d15334b3)]
    private void Slot113EffectRecords(EventNativeCall call)
    {
        if (call.Slot != 113) throw Fail(EventFault.BadOperand, $"slot113.effect_records' data addresses are slot 113's, not slot {call.Slot}'s");
        NativeEffect(call, 1, (world, a) => world.Overlay.SetSlot113Records(a[0]));
    }

    /// <summary>
    /// Slot 24's drifting actors toggle (4 sites, task 22): see <see cref="FieldOverlay.ToggleDriftingActors"/>; when it
    /// starts the task the stage makes colour-table row 4 semi-transparent (<see cref="ClutOperation.SetSemiTransparentOpaque"/>:
    /// the routine stores the row, ORs 0x8000 into every colour that is not 0 and loads it back).
    /// </summary>
    [EventNative("slot24.drifting_actors_toggle", 0x4c4136b03c694046)]
    private void DriftingActorsToggle(EventNativeCall call)
    {
        NativeArguments(call, 1);
        Emit(new Instruction(world =>
        {
            bool started = world.Overlay.ToggleDriftingActors(world, call.Evaluate(world, 1)[0]);
            var edit = ClutEdit.Row(4, ClutOperation.SetSemiTransparentOpaque);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
            {
                if (started) stage.EditClut(edit);
            });
        }));
    }

    /// <summary>Slot 74's points toggle (2 sites, task 12): see <see cref="FieldOverlay.ToggleSlot74Points"/>; the 28 entries are read at the script address (expression 0x15).</summary>
    [EventNative("slot74.points_toggle", 0x0ef66b23bf1147c2)]
    private void Slot74PointsToggle(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) =>
        {
            var bytes = ScriptData(slot, a[1], 28 * 8, "slot74.points_toggle");
            var points = new short[28 * 4];
            for (int i = 0; i < points.Length; i++) points[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes[(2 * i)..]);
            world.Overlay.ToggleSlot74Points(world, a[0], points);
        });
    }

    /// <summary>Slot 45's bob toggle (1 site): see <see cref="FieldOverlay.ToggleSlot45Bob"/>.</summary>
    [EventNative("slot45.bob_toggle", 0xd9bf7397885cd31b)]
    private void Slot45BobToggle(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.ToggleSlot45Bob(world, a[0], a[1], a[2], a[3]));

    /// <summary>Slot 43's task 16 toggle (1 site): see <see cref="FieldOverlay.ToggleSlot43Entries"/>.</summary>
    [EventNative("slot43.task16_toggle", 0x795f540657b2b945)]
    private void Slot43EntriesToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot43Entries(a[0], a[1]));

    /// <summary>Slot 7's task 30 start (1 site): see <see cref="FieldOverlay.StartSlot7Task"/>.</summary>
    [EventNative("slot7.task30_start", 0x12cdc206929b0f4c)]
    private void Slot7Start(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartSlot7Task(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 18's task 2 start (1 site): see <see cref="FieldOverlay.StartSlot18Task"/>.</summary>
    [EventNative("slot18.task2_start", 0x812ddf5e8eda82c7)]
    private void Slot18Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot18Task(a[0]));

    /// <summary>Slot 31's task 6 toggle (2 sites): see <see cref="FieldOverlay.ToggleSlot31Task"/>.</summary>
    [EventNative("slot31.task6_toggle", 0x1334565f697e7e01)]
    private void Slot31EntriesToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot31Task(world, a[0]));

    /// <summary>
    /// Slot 19's routine 0xb9084d5ef4afd5c2 (1 site, actor 95): var[0] = 0; then, unless the leader's byte +0x15
    /// (<see cref="FieldWorld.LeaderByte15"/>) is 4 or 12, var[0] = 10 when the actor's z is below the leader's and 11
    /// otherwise. The routine's value is not meaningful.
    /// </summary>
    [EventNative("slot19.leader_side", 0xb9084d5ef4afd5c2)]
    private void Slot19LeaderSide(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        world.Variables[0] = 0;
        if (world.LeaderByte15 is 4 or 12) return;
        world.Variables[0] = actor.Position.Z < world.Leader.Position.Z ? 10 : 11;
    });

    /// <summary>Slot 98's effect record (1 site): see <see cref="FieldOverlay.SetSlot98Record"/>. The addresses are that slot's own.</summary>
    [EventNative("slot98.effect_record", 0x013ce75c5785ff33)]
    private void Slot98EffectRecord(EventNativeCall call)
    {
        if (call.Slot != 98) throw Fail(EventFault.BadOperand, $"slot98.effect_record's data addresses are slot 98's, not slot {call.Slot}'s");
        NativeEffect(call, 0, (world, _) => world.Overlay.SetSlot98Record());
    }

    /// <summary>Slot 94's effect set-up (1 site): see <see cref="FieldOverlay.SetSlot94Effect"/>. The addresses are that slot's own.</summary>
    [EventNative("slot94.effect_setup", 0x96b4653afe213259)]
    private void Slot94EffectSetup(EventNativeCall call)
    {
        if (call.Slot != 94) throw Fail(EventFault.BadOperand, $"slot94.effect_setup's data addresses are slot 94's, not slot {call.Slot}'s");
        NativeEffect(call, 0, (world, _) => world.Overlay.SetSlot94Effect(world));
    }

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

    /// <summary>Slot 92's effect records (1 site): see <see cref="FieldOverlay.SetSlot92Records"/>. The addresses are that slot's own.</summary>
    [EventNative("slot92.effect_records", 0x771cb24fee106358)]
    private void Slot92EffectRecords(EventNativeCall call)
    {
        if (call.Slot != 92) throw Fail(EventFault.BadOperand, $"slot92.effect_records' data addresses are slot 92's, not slot {call.Slot}'s");
        NativeEffect(call, 1, (world, a) => world.Overlay.SetSlot92Records(a[0]));
    }

    /// <summary>Slot 52's task 10 toggle (1 site): see <see cref="FieldOverlay.ToggleSlot52Entries"/>. Its value is not meaningful.</summary>
    [EventNative("slot52.entries_toggle", 0xe9a3fa3e7519c04e)]
    private void Slot52EntriesToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot52Entries(world, a[0]));

    /// <summary>Slot 90's task 1 toggle (1 site): see <see cref="FieldOverlay.ToggleSlot90Task"/>.</summary>
    [EventNative("slot90.task1_toggle", 0x86c6eea5ffaadb7e)]
    private void Slot90Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot90Task(world, a[0]));

    /// <summary>Slot 118's task 18 start (1 site): see <see cref="FieldOverlay.StartSlot118Task"/>.</summary>
    [EventNative("slot118.task18_start", 0xc69c3c9e42ee7f0c)]
    private void Slot118Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot118Task(world, a[0]));

    /// <summary>Slot 36's actor placement by scenario mark (4 sites): see <see cref="FieldWorld.PlaceSlot36Actors"/>. Its value is not meaningful.</summary>
    [EventNative("slot36.place_actors", 0x399559b147aaad4a)]
    private void Slot36PlaceActors(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.PlaceSlot36Actors());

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
}
