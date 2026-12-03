// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Native routines over the slot's own state (<see cref="FieldWorld.Overlay"/>): the value stack, the completion bits
/// and the task records. Each behaviour was established by reading the routine's code (the user's allowed last resort)
/// and is written independently. Survey clusters are named for cross-reference.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>C0006 var_push(i): pushes var[i]; see <see cref="FieldOverlay.Push"/>.</summary>
    [EventNative("var_push", 0x4883560244c18c00)]
    private void VariablePush(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.Push(world.Variables[a[0]]));

    /// <summary>C0007 var_pop(): the popped value, to the result register; see <see cref="FieldOverlay.Pop"/>.</summary>
    [EventNative("var_pop", 0xed76e11bc317cfc7)]
    private void VariablePop(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.Overlay.Pop());

    /// <summary>C0015 overlay_bit_test(n): see <see cref="FieldOverlay.Bit"/>.</summary>
    [EventNative("overlay_bit_test", 0xb84baeef9a9e5d86)]
    private void OverlayBitTest(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.Overlay.Bit(a[0]));

    /// <summary>
    /// task_toggle(id): <see cref="FieldOverlay.ToggleTask"/>. Four codings of the same behaviour: C0033 through the find
    /// and allocate helpers, C0029 with both searches inline, slot 14's with 16-bit loop counters and slot 25's C0215
    /// written inline (each one's code read as the user's allowed last resort).
    /// </summary>
    [EventNative("task_toggle", 0xbae35743bfd36a91, 0xcc193a8aa7badffa, 0x84e12ab8489d6e77, 0x77deedf8db7b4ac5,
        // slot 69's copy (partition R1)
        0x956f6168b8b5b24d)]
    private void TaskToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleTask(a[0]));

    /// <summary>C0037 task_stop(id): see <see cref="FieldOverlay.StopTask"/>.</summary>
    [EventNative("task_stop", 0x9f2327869ef753fc,
        // slot 31's copy (partition R1) and single/pair-site copies
        0xc553000739b465ab, 0x870f0e5993c636db, 0x9a64de7f4f2d6ac6, 0x31b2001e50c573f9, 0xbb0d7e082fa07992)]
    private void TaskStop(EventNativeCall call)
    {
        int count = call.Arguments.Length;
        NativeEffect(call, count, (world, a) => { if (count > 0) world.Overlay.StopTask(a[0]); });
    }

    /// <summary>
    /// Variadic task-toggle launchers across STGEVT slots: if task <c>a[0]</c> is running, stops it; otherwise starts
    /// it in the first free record with any extra halfword arguments seeded into record words +0x04..+0x0E.
    /// </summary>
    [EventNative("task_toggle_variadic",
        0x7515732411d7204f, 0xb6ac358414c0d52f, 0x86c1cf7fbb92c823, 0x7e25a37cb5094886,
        0x5daf870c334497a9, 0x7c4b46169c10863d, 0x6f715d5c04d56b68, 0x5ca33893430623dc,
        0xa5828ea444109377, 0xe25b8580d84e0d1f, 0x2c2456e309ea8070, 0xc45d0e76e29b7dd3,
        0x200eab324002f4d4, 0x0790a9af43ff3d13, 0x4876510361c4b1bb, 0xc09e12b5f1104765,
        0xbe4b261798d31bac, 0x3100cdefb83b20c3, 0x5ff3a098966c4d54, 0x61b21d60ba55d3fe,
        0x64e193c034420655, 0x30b9aec18e1eeeee, 0xcf2cbf427663af16, 0x61b37ac98b526f75,
        0xf08a23e66a9776cc, 0x2f0fcf8ae36ab57f, 0x2ab5982ab3dbc6eb, 0x2e540ed7612b4e4f,
        0x68171fb3d568de5a, 0xc46f83a76585c61d, 0x78200fac064c57e4, 0x06e0ef5eb020dab4,
        0x885a6ef2f28cee96, 0xba656daa4683bb13, 0x8a1935c1782830d4, 0xa8e2bed5d62b9edd,
        0x8775d00d1262e258, 0x8b259199b97faa2b, 0x36742d5a10f741ba, 0x6e5149d277de5bac,
        0xef7377d1e9a14e7c, 0x34c3e5f086db30de, 0x15cf30ed196622c2, 0xcaa8ec5604b25f68,
        0xbf73ecde90ca1b02, 0x3cc62b66e44306e0, 0x93de496ef8c4011a, 0x0a96887aec86e572,
        0x59ed13089fd0497d, 0xd9ef600fea0fff5a, 0xd09a488ff8c2abd9, 0x1d9abc4b069ed731,
        0x8d2045a3b83cda0a, 0xc0195b3c11a19ccd, 0xc1ed07db81a9e76d, 0x2889ea675acc5b3e,
        0xea5de84a4b695bd1, 0xa4b56e707ccc0338, 0xb36e178aa68bf0c9, 0xe3ffa6e48197b28b,
        0x2dfb82df3740faf8, 0x588e4e4c990f75b3, 0xdcab8f948c9abaef, 0x716e4c4815a0ad8b,
        0x1e2ac9675cd224bc, 0xba168b0caa106f70, 0xb2a3705d900ef9ea, 0xcc85dc992faf0e7d,
        0xa7f64a3ac50b6acd, 0xf0bf69953bcf1f64, 0x0248139f1480cab6, 0x6bcc7ea54b2df8ce,
        0xe8629ab738b10972, 0x6c851f2d7ceeb38f, 0x5bd96f129cbb1831, 0x008c37a3e9086209,
        0xf61ead58537b4afc, 0xfd0364cbbc41859e, 0xb66ee9c23c055d4a, 0xfdbde0da45e5f0d8,
        0xb05e9924e340a7f9, 0xc3c63f165f3e6b7e, 0x080c319bc3380038)]
    private void TaskToggleVariadic(EventNativeCall call)
    {
        int count = call.Arguments.Length;
        NativeEffect(call, count, (world, a) =>
        {
            if (count == 0) return;
            if (count == 1) world.Overlay.ToggleTask(a[0]);
            else
            {
                var words = new short[System.Math.Min(count - 1, 6)];
                for (int i = 0; i < words.Length; i++) words[i] = (short)a[i + 1];
                world.Overlay.ToggleSeeded(a[0], words);
            }
        });
    }

    /// <summary>task_is_running(id) (slots 26, 32, 100, 117): returns 1-based record index if task <c>id</c> is running, else 0.</summary>
    [EventNative("task_is_running", 0x03931284b2e8d9dd, 0x35520f60ea8b3086, 0x2187235c13d7e3f7, 0x95b333ae4f3a4f7c)]
    private void TaskIsRunning(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.Overlay.FindTask(a[0]) + 1);

    /// <summary>slot14.camera_angles_to_vars(var) (2 sites, 0x8014FDB4): writes camera pitch/yaw/distance targets to var..var+2.</summary>
    [EventNative("slot14.camera_angles_to_vars", 0x1a87bdb491cda03f)]
    private void Slot14CameraAnglesToVars(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        world.Variables[a[0]] = world.Camera.PitchTarget;
        world.Variables[a[0] + 1] = world.Camera.YawTarget;
        world.Variables[a[0] + 2] = world.Camera.DistanceTarget;
    });
}
