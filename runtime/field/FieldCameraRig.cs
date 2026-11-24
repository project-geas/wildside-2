// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Runtime.Field;

/// <summary>
/// The field camera as a Godot camera, driven by <see cref="FieldCamera"/>'s applied values. In field space the view
/// rotation is R = Rx(pitch) · Ry(yaw) (angles in 4096ths of a turn), the camera sits <c>distance</c> field units
/// behind the focus along the view axis, and a point p is seen at camera-space R · (p - focus) + (0, 0, distance),
/// projected onto a 240-line screen at <see cref="ProjectionDistance"/>: screen y = H · Y / Z + 120.
/// </summary>
public partial class FieldCameraRig : Camera3D
{
    /// <summary>The projection distance H, in pixels of the 240-line field screen.</summary>
    public float ProjectionDistance { get; set; } = 256f;
    /// <summary>The screen height the projection distance is measured in.</summary>
    public const float ScreenLines = 240f;

    public override void _Ready()
    {
        KeepAspect = KeepAspectEnum.Height;
        Near = 0.05f;
        Far = 500f;
    }

    /// <summary>Places the camera from the applied focus, pitch, yaw and distance.</summary>
    public void Apply(FieldCamera camera) =>
        Place(camera.FocusApplied.X / 256f, camera.FocusApplied.Y / 256f, camera.FocusApplied.Z / 256f,
            camera.PitchApplied, camera.YawApplied, camera.DistanceApplied);

    /// <summary>Places the camera looking at field point (x, y, z) from the given angles and distance.</summary>
    public void Place(float x, float y, float z, int pitch, int yaw, int distance)
    {
        double p = pitch * Math.Tau / 4096, w = yaw * Math.Tau / 4096;
        // Rows of R = Rx(p) · Ry(w) are the camera's right, down and forward axes in field space.
        var right = new Vector3((float)Math.Cos(w), 0, (float)Math.Sin(w));
        var forward0 = new Vector3(-(float)Math.Sin(w), 0, (float)Math.Cos(w));
        var down = new Vector3(0, (float)Math.Cos(p), 0) + forward0 * (float)Math.Sin(p) * -1f;
        var forward = new Vector3(0, (float)Math.Sin(p), 0) + forward0 * (float)Math.Cos(p);
        // Field directions become Godot directions as points do (y and z negated), without the scale.
        static Vector3 Turn(Vector3 v) => new(v.X, -v.Y, -v.Z);
        var basis = new Basis(Turn(right), -Turn(down), -Turn(forward));
        var focus = FieldRoomView.Place(x, y, z);
        Transform = new Transform3D(basis, focus - Turn(forward) * distance * FieldRoomView.UnitScale);
        Fov = (float)(2 * Math.Atan(ScreenLines / 2 / ProjectionDistance) * 180 / Math.PI);
    }
}
