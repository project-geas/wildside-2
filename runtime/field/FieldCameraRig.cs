// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Runtime.Field;

/// <summary>
/// The field camera as a Godot camera, driven by <see cref="FieldCamera"/>'s applied values. In field space the view
/// rotation is R = Rx(pitch) · Ry(yaw) (angles in 4096ths of a turn), the camera sits <c>distance</c> field units
/// behind the focus along the view axis, and a point p is seen at camera-space R · (p - focus) + (0, 0, distance),
/// projected onto a 240-line screen at <see cref="ProjectionDistance"/>: screen y = H · Y / Z + 120, x = H · X / Z + 160.
/// With Ry(w) = [[cos w, 0, sin w], [0, 1, 0], [-sin w, 0, cos w]] and Rx(p) = [[1, 0, 0], [0, cos p, -sin p],
/// [0, sin p, cos p]] (field y down), pitch 0 looks along +z, a positive pitch looks down, and the yaw is FieldCamera's
/// yaw as scripts set it (no offset).
/// </summary>
/// <remarks>
/// Established from footage, by rendering candidate cameras through this rig and ranking them against footage frames
/// (correlation of brightness and of edges); the executable's camera code was not read.
/// <list type="bullet">
/// <item>Withered Ruins entrance (field 7, longplay 4:38, the "Withered Ruins" banner): best at pitch 512, yaw 0,
/// distance 512 (the values of cam_set_angles' most common call, (512, 0, 512)), H 560, focus (288, -16, 160), where
/// Ashley stands; the pitch is sharp (480 and 544 score clearly lower).</item>
/// <item>Lilka's house (field 51, slot 1, which sets (384, 512, 448) and before it (384, 512, 384)): best at pitch
/// 384, yaw 512, distance 384, H 560, focus (128, 0, 96), exactly the point slot 1's opcode 0x0D enters the room at.
/// Of yaws 512, 1536, 2560 and 3584 only 512 shows the house as the footage does, so the yaw is used as is and the
/// picture is not mirrored.</item>
/// </list>
/// The two rooms agree on H = 560 (±20) on a 240-line screen (a vertical field of view of 24.2°). Retail pictures
/// darken toward the edges and with depth (probably the GTE's depth cueing); that is not modelled. The per-frame
/// easing of the applied values toward their targets is the field scene's.
/// </remarks>
public partial class FieldCameraRig : Camera3D
{
    /// <summary>The projection distance H, in pixels of the 240-line field screen.</summary>
    public float ProjectionDistance { get; set; } = DefaultProjectionDistance;
    /// <summary>H as measured from footage (see the remarks).</summary>
    public const float DefaultProjectionDistance = 560f;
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
