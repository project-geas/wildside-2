// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Tests;

/// <summary>Synthetic checks of slot 94's picture task: the three modes of its state machine.</summary>
public partial class EventContracts
{
    private void TailP5Checks()
    {
        // Mode 0: fifteen frames of waiting, then 136 frames of scroll, then the flag the script waits for is cleared.
        var world = new FieldWorld();
        world.Variables[0] = 1; world.Variables[17] = -20; world.Variables[18] = 24;
        var overlay = world.Overlay;
        overlay.StartSlot94Task(world, 2, 0);
        Expect(overlay.Tasks[0] == 2 && overlay.Slot94Mode == 0 && overlay.RecordWords[0, 2] == 0
            && overlay.RecordWords[0, 3] == 0 && overlay.RecordWords[0, 4] == (short)(-20 << 8),
            "the picture task starts in mode 0 with the picture's own offset as its scroll");
        for (int frame = 0; frame < 15; frame++) Expect(overlay.Slot94PictureTaskHandler(world, 0), "the picture task keeps running while it waits");
        Expect(overlay.RecordWords[0, 3] == 15 && overlay.RecordWords[0, 4] == (short)(-20 << 8) && world.Variables[17] == -20,
            "the picture task waits fifteen frames before it scrolls");
        for (int frame = 0; frame < 136; frame++) Expect(overlay.Slot94PictureTaskHandler(world, 0), "the picture task keeps running while it scrolls");
        Expect(overlay.RecordWords[0, 2] == 136 && overlay.RecordWords[0, 4] == (short)((-20 << 8) + 64 * 136)
            && overlay.Slot94Scroll == 64 * 136 && overlay.Slot94Count == -256 * 136
            && world.Variables[17] == (sbyte)(overlay.RecordWords[0, 4] & 0xFF) && world.Variables[0] == 1,
            "the picture scrolls for 136 frames, the block words move and the picture's x offset is the record's low byte");
        Expect(!overlay.Slot94PictureTaskHandler(world, 0) && overlay.Tasks[0] == 0 && world.Variables[0] == 0,
            "the picture task ends after its scroll and clears the flag the script waits for");

        // Mode 1: the spin word takes the record's halfword in 512ths, then the entries fade.
        world = new FieldWorld();
        overlay = world.Overlay;
        overlay.StartSlot94Task(world, 2, 1);
        Expect(overlay.RecordWords[0, 4] == 20 && overlay.Slot94Entries[0].Byte0 == 0 && overlay.Slot94Entries[0].Byte1 == 255
            && overlay.Slot94Entries[0].Word2 == 112 && overlay.Slot94Entries[0].Word4 == 24 && overlay.Slot94Entries[0].Word6 == 0
            && overlay.Slot94Entries[0].Word10 == 10 && overlay.Slot94Entries[0].Word12 == 100,
            "mode 1 resets the ten entries and seeds the record with 20");
        for (int frame = 0; frame < 43; frame++) Expect(overlay.Slot94PictureTaskHandler(world, 0), "the picture task keeps running while it spins");
        Expect(overlay.Slot94Spin == 42 << 9 && overlay.RecordWords[0, 3] == 43 && overlay.RecordWords[0, 2] == 0,
            "the picture spins for 43 frames, the word taking the record's halfword in 512ths");
        overlay.Slot94PictureTaskHandler(world, 0);
        Expect(overlay.Slot94Spin == 22016 && overlay.RecordWords[0, 2] == 1 && overlay.RecordWords[0, 4] == 64
            && overlay.Slot94Entries[0].Byte0 == 0,
            "the spin ends on its last word and the record's +0x08 counts on, so no entry is claimed");
        for (int frame = 0; frame < 31; frame++) Expect(overlay.Slot94PictureTaskHandler(world, 0), "the picture task keeps running while the entries fade");
        Expect(overlay.Slot94Entries[0].Byte1 == 7 && overlay.Slot94Entries[0].Byte0 == 0,
            "the entries fade by eight a frame and are freed when their byte wraps below nine");

        // Mode 2: the picture drifts for 65 frames, then the flag is cleared and the task keeps running.
        world = new FieldWorld();
        world.Variables[0] = 1; world.Variables[17] = -20; world.Variables[18] = 24;
        overlay = world.Overlay;
        overlay.StartSlot94Task(world, 2, 2);
        Expect(overlay.RecordWords[0, 4] == (short)(24 << 8), "mode 2 seeds the record with the picture's y offset");
        for (int frame = 0; frame < 65; frame++) Expect(overlay.Slot94PictureTaskHandler(world, 0), "the picture task keeps running while it drifts");
        Expect(world.Variables[17] == -20 + 3 * 65 && world.Variables[18] == 24 + 2 * 65 && overlay.RecordWords[0, 2] == 65
            && world.Variables[0] == 1, "the picture drifts for 65 frames");
        Expect(overlay.Slot94PictureTaskHandler(world, 0) && world.Variables[0] == 0 && overlay.Tasks[0] == 2,
            "the picture task clears the flag after its drift and keeps running");

        // The picture's ready word takes the task over: it switches to the drift and resets the record.
        world = new FieldWorld();
        world.Variables[1] = 1; world.Variables[17] = -20; world.Variables[18] = 24;
        overlay = world.Overlay;
        overlay.StartSlot94Task(world, 2, 0);
        Expect(overlay.Slot94PictureTaskHandler(world, 0) && overlay.Slot94Mode == 2 && world.Variables[1] == 0
            && overlay.RecordWords[0, 2] == 1 && overlay.RecordWords[0, 3] == 0 && overlay.RecordWords[0, 4] == (short)(24 << 8)
            && world.Variables[17] == -17 && world.Variables[18] == 26,
            "the ready picture takes the task over, switches it to the drift and resets the record");
    }
}
