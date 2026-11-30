// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Tests;

/// <summary>Synthetic checks of slot 3's touch object: the box test and what a hit asks for.</summary>
public partial class EventContracts
{
    /// <summary>A world with the leader at the origin and one object with a box of the given size.</summary>
    private static FieldWorld TailP6World(byte size)
    {
        var world = new FieldWorld();
        world.Leader.Position.Set(0, 0, 0);
        var actor = new FieldActor { Id = 55 };
        actor.Position.Set(0, 0, 0);
        actor.BoxSizeX = actor.BoxSizeY = actor.BoxSizeZ = size;
        actor.Word1E = 1;
        world.Actors.Add(actor);
        return world;
    }

    private void TailP6Checks()
    {
        // The leader inside the box hits; the object's +0x1E is cleared and entry 143 is requested.
        var world = TailP6World(40);
        var overlay = world.Overlay;
        Expect(overlay.Slot3TouchHandler(world, 0) && world.Actors[0].Word1E == 0
            && world.EventRequests.Count == 1 && world.EventRequests.Peek() == (143, -1, -1, null),
            "the leader inside the box clears the object and asks for entry 143");

        // The leader outside the box on any axis does not hit.
        world = TailP6World(40);
        world.Actors[0].Position.Set(100 * 256, 0, 0);
        Expect(overlay.Slot3TouchHandler(world, 0) && world.Actors[0].Word1E == 1 && world.EventRequests.Count == 0,
            "the leader outside the box does not hit");
        world = TailP6World(40);
        world.Actors[0].Position.Set(0, 100 * 256, 0);
        Expect(overlay.Slot3TouchHandler(world, 0) && world.Actors[0].Word1E == 1 && world.EventRequests.Count == 0,
            "the leader above the box does not hit");
        world = TailP6World(40);
        world.Actors[0].Position.Set(0, 0, 100 * 256);
        Expect(overlay.Slot3TouchHandler(world, 0) && world.Actors[0].Word1E == 1 && world.EventRequests.Count == 0,
            "the leader beyond the box in z does not hit");

        // The box is the size less twelve: 27 units are inside a box of 40, 28 are not.
        world = TailP6World(40);
        world.Actors[0].Position.Set(27 * 256, 0, 0);
        Expect(overlay.Slot3TouchHandler(world, 0) && world.EventRequests.Count == 1, "the box reaches twelve units inside its size");
        world = TailP6World(40);
        world.Actors[0].Position.Set(28 * 256, 0, 0);
        Expect(overlay.Slot3TouchHandler(world, 0) && world.EventRequests.Count == 0, "one unit further is outside the box");
        world = TailP6World(12);
        Expect(overlay.Slot3TouchHandler(world, 0) && world.EventRequests.Count == 0, "a box of twelve never holds the leader");

        // While a request is pending nothing happens at all.
        world = TailP6World(40);
        world.FieldPending = 1;
        Expect(overlay.Slot3TouchHandler(world, 0) && world.Actors[0].Word1E == 1 && world.EventRequests.Count == 0,
            "a pending mark stops the test");

        // Flag 1236 keeps the request back; the object is still cleared.
        world = TailP6World(40);
        world.Flags[1236] = 1;
        Expect(overlay.Slot3TouchHandler(world, 0) && world.Actors[0].Word1E == 0 && world.EventRequests.Count == 0,
            "flag 1236 keeps the event back");
    }
}
