// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-R1 slot-specific natives (fingerprints that are 1 mod 5). Each behaviour was established by reading the
/// routine's code in the installed slot (the user's allowed last resort) and is written independently; the state lives
/// in <c>FieldOverlay.Scenes.R1.cs</c>.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>Slot 30 scene_step(n), 18 sites: see <see cref="FieldOverlay.Slot30SceneStep"/>.</summary>
    [EventNative("slot30.scene_step", 0x22304dba48a7b803)]
    private void Slot30SceneStep(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.Slot30SceneStep(world, a[0]));

    /// <summary>Slot 30 rays_toggle(task), 3 sites (task 12): see <see cref="FieldOverlay.ToggleSlot30Rays"/>.</summary>
    [EventNative("slot30.rays_toggle", 0x10710952aa20995b)]
    private void Slot30RaysToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot30Rays(world, a[0]));
}
