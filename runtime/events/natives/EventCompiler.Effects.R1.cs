// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-R1 natives (fingerprints that are 1 mod 5) of the effect slots' meshes
/// (<see cref="FieldOverlay.EffectMeshes"/>). Each routine is a switch on its argument that calls the slot's record
/// loader (<see cref="FieldOverlay.LoadEffectMesh"/>) with constants of its own code, read as the user's allowed last
/// resort. The table addresses are the slot's own link addresses, so each binding checks that it runs in the one slot
/// whose code it was read from. An argument with no case does nothing.
/// </summary>
public sealed partial class EventCompiler
{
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

    /// <summary>Slot 111 effect_scene(n), 2 sites: n 0 and 1 load record 0 with four or six quads.</summary>
    [EventNative("slot111.effect_scene", 0xe6fd4c311148c377)]
    private void Slot111EffectSceneR1(EventNativeCall call) => EffectLoads(call, 111, false, n => n switch
    {
        0 => [new(0, 1, 4, 0x801495F8, 0x801496A0, 0x801495B0, 0, 0, 0)],
        1 => [new(0, 1, 6, 0x801495F8, 0x801496C0, 0x801495CC, 0, 0, 0)],
        _ => [],
    });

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

    /// <summary>effect_move(index, x, y, z, frames, absolute), 4 sites in slots 100, 102 and 104: see <see cref="FieldOverlay.MoveEffectMesh"/>.</summary>
    [EventNative("effect.move", 0x5997a8afd482ea52)]
    private void EffectMoveR1(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.MoveEffectMesh(a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>effect_ramp(index, red, green, blue, frames), 2 sites in slot 94: see <see cref="FieldOverlay.RampEffectMesh"/>.</summary>
    [EventNative("effect.ramp", 0xf0047f25766463ce)]
    private void EffectRampR1(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.RampEffectMesh(a[0], a[1], a[2], a[3], a[4]));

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
}
