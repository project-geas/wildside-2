// SPDX-License-Identifier: AGPL-3.0-only
using System.Linq;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Tests;

/// <summary>Synthetic checks of slot 3's picture cover: the toggle that starts it and the rectangle its handler draws.</summary>
public partial class EventContracts
{
    private void TailP7Checks()
    {
        // The toggle: the first call starts task 4 in the first free record, the second stops it again.
        var world = new FieldWorld();
        var overlay = world.Overlay;
        overlay.ToggleSeeded(4, 0, 0, 0);
        Expect(overlay.Tasks[0] == 4 && overlay.RecordWords[0, 2] == 0 && overlay.RecordWords[0, 3] == 0 && overlay.RecordWords[0, 4] == 0,
            "the task toggle starts the task in the first free record with its three words");
        overlay.ToggleSeeded(4, 0, 0, 0);
        Expect(overlay.Tasks[0] == 0, "the task toggle stops the task that runs");

        // The handler: an opaque rectangle over the whole picture in the record's colour, and it keeps running.
        overlay.ToggleSeeded(4, 0x1234, (short)0x5678, unchecked((short)0x9ABC));
        overlay.RecordWords[0, 2] = 0x1234;          // the red byte
        overlay.RecordWords[0, 3] = (short)0x5678;   // the green byte
        overlay.RecordWords[0, 4] = unchecked((short)0x9ABC);   // the blue byte
        overlay.Draws.Clear();
        Expect(overlay.Slot3CoverHandler(world, 0), "the cover runs until it is stopped");
        var draw = overlay.Draws.SingleOrDefault() as TaskPrimitive;
        Expect(draw is { Kind: TaskPrimitiveKind.Rectangle, X0: 0, Y0: 0, X1: 320, Y1: 224, Blend: null }
            && draw.Colour == new ScreenColor(0x34, 0x78, 0xBC),
            "the cover is an opaque rectangle over the picture in the record's colour");
    }
}
