// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition R3 (fingerprints ≡ 3 mod 5): further slot copies of launchers whose behaviour is already implemented. Each
/// copy was checked against the bound routine by listing both routines' reached instructions with link addresses and
/// global offsets set aside (equal), and then their constants side by side (equal apart from the slot's own global
/// offsets), read as the user's allowed last resort.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>
    /// name_card(task, picture) in 18 more slots (1, 4, 9, 17, 19, 22, 23, 25, 26, 29, 33, 40, 45, 48, 62, 76, 83, 84; 21
    /// sites): <see cref="FieldOverlay.StartNameCard"/>, as <see cref="NameCardLauncher"/>. Constants: flag 1017, the
    /// running-task test, a free record, then 0, 0, 0, 1, 88, 32 into the card's block and the picture 8 bytes before
    /// it. Every one of these slots runs the name card handler (0x5d5b1e1019f17ccf) as one of its tasks.
    /// </summary>
    [EventNative("name_card",
        0x247e6e9d01d5da07, 0x74bc378d153eada2, 0x72b495a0f4d5b9b7, 0x6324bae2344e64ec, 0x63b29460d3e090b7, 0x60e6fcf3b9a1e5e8,
        0x817b1eaa544ad965, 0x9837f00e5961d03a, 0x83c09b9ec825a22b, 0xdbb35633ca5c4b8b, 0x254c5cb5ff59e3c4, 0xaea7713154c21d8f,
        0x71c8f57c17679e70, 0xdac6ec92c3239524, 0x1f65676392d32ae1, 0x6d6cc2e611dcdd0e, 0xee91ba9cd2d4e534, 0x81f46ce10f9a8023)]
    private void NameCardLauncherR3(EventNativeCall call) => NameCardLauncher(call);

    /// <summary>
    /// C0124(task, a, b) in slots 15, 30 and 78 (6 sites): <see cref="FieldOverlay.StartSlot124Task"/>, as
    /// <see cref="Slot124Task"/>. Constants: flag 1845 cleared, the running-task toggle, a free record and the four halfwords.
    /// </summary>
    [EventNative("overlay.task_124", 0x6109b5b38311397f, 0x7df98b1e68165f09, 0x7ad2af473d9515d1)]
    private void Slot124TaskR3(EventNativeCall call) => Slot124Task(call);
}
