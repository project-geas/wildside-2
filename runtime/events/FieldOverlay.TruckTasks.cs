// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// A flat quad a task handler lays on the ground this frame, in whole field units before projection: corners (X, Y, Z),
/// (X, Y, Z + Depth), (X + Width, Y, Z) and (X + Width, Y, Z + Depth), black, blended half and half with the picture
/// (primitive 0x2B under draw mode 0xE1000200), at the ordering-table depth of its corners' average. The field scene
/// owns the projection, so it draws this from the points.
/// </summary>
public sealed record FieldShadowQuad(int X, int Y, int Z, int Width, int Depth) : TaskDraw;

/// <summary>
/// The truck's drive in slot 70's opening (footage 182.8–203.6 s: the camera tracks the truck from above, orbits to its
/// side and pushes in on the cab). Slot 70's entry 0 starts tasks 1 and 6 with task_toggle as the truck sets off
/// (+0x017B7, +0x017C0) and task 10 two seconds later (+0x01806), and toggles them off before the interior. Established
/// by reading the three handlers (0x80147F94, 0x8014847C, 0x80148FEC) as the user's allowed last resort, because the
/// footage shows their effect but not their numbers; written independently. The truck is actor 17 in all three.
/// </summary>
public sealed partial class FieldOverlay
{
    /// <summary>The truck's actor id in the three handlers.</summary>
    public const int TruckActor = 17;

    /// <summary>
    /// Task 1 every frame: the camera's focus target follows the truck. Its x is the truck's plus 8 units (2048), except
    /// that while the truck's whole-unit x is exactly 2304 the handler writes 0x18800; its y is the constant 0x00FF4000
    /// (the handler stores the word as it is); its z is the truck's. Only the targets are written; the camera eases.
    /// </summary>
    [FieldTaskHandler("truck.camera_follow", 0x94ea7c7796fb0bb3ul)]
    internal bool TruckCameraFollowHandler(FieldWorld world, int record)
    {
        var truck = world.Actor(TruckActor).Position;
        int x = truck.X / 256 == 2304 ? 0x18800 : truck.X + 2048;
        world.Camera.FocusTarget.Set(x, 0x00FF4000, truck.Z);
        return true;
    }

    /// <summary>
    /// Task 6 every frame: the truck's shadow, a grid of 12 by 9 black half-transparent quads of 12 by 7 units on the
    /// truck's ground plane (its y), from 64 units behind to 80 ahead in x and from 32 to one side to 31 to the other in
    /// z, row by row (<see cref="FieldShadowQuad"/>). Positions are the truck's in whole units, rounded toward zero.
    /// </summary>
    [FieldTaskHandler("truck.shadow", 0xc9634bcca0227d0bul)]
    internal bool TruckShadowHandler(FieldWorld world, int record)
    {
        var truck = world.Actor(TruckActor).Position;
        int x = truck.X / 256, y = truck.Y / 256, z = truck.Z / 256;
        for (int quad = 0; quad < 108; quad++)
        {
            int column = quad % 12, row = quad / 12;
            Draws.Add(new FieldShadowQuad(x + column * 12 - 64, y, z + row * 7 - 32, 12, 7));
        }
        return true;
    }

    /// <summary>
    /// Task 10 every frame: the camera's yaw target turns by 8 (of 4096 a turn) until it is exactly 2560, after which
    /// the handler sets var[0] to 0 each frame instead; and the distance target shrinks by 1 while it is above 256.
    /// Targets only; the camera eases. The handler clears word 0 of the table service-table entry 0x24 points to through
    /// the slot's store helper (0x8014B5F4, table[index] = value); that word is var[0]: slot 70's entry sets var[0] to 1
    /// and waits for it to be 0 (+0x00E69) right after starting this task, and nothing else on that path clears it. The
    /// yaw starts at 3072 (cam_set_angles at +0x01790), so it reaches 2560 only through the executable's wrapping of the
    /// yaw to one turn, which the field's camera rig keeps: 448 frames, 15 s at 30 Hz,
    /// which is the footage's orbit and push-in from about 187 s to the fade-out at 201.8 s.
    /// </summary>
    [FieldTaskHandler("truck.camera_orbit", 0xc06f1ee69b343aceul)]
    internal bool TruckCameraOrbitHandler(FieldWorld world, int record)
    {
        var camera = world.Camera;
        if (camera.YawTarget != 2560) camera.YawTarget = (short)(camera.YawTarget + 8);
        else world.Variables[0] = 0;
        if (camera.DistanceTarget > 256) camera.DistanceTarget--;
        return true;
    }
}
