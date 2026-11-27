// SPDX-License-Identifier: AGPL-3.0-only
using Godot;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The camera rig's seam. The scripts and natives write <see cref="FieldWorld.Camera"/>'s targets; the rig owns the
/// per-frame easing of its applied values (which runs in the retail executable, see <see cref="FieldCamera"/>) and
/// renders the field with them. Added under <see cref="FieldHost.Stage"/> and handed to <see cref="FieldHost.Attach"/>.
/// </summary>
public interface IFieldCamera
{
    /// <summary>
    /// Once per 60 Hz frame, after the scripts and tasks: eases and applies <paramref name="camera"/>. The rig keeps
    /// <see cref="FieldCamera.YawTarget"/> within one turn (0..4095), as the executable must: slot 70's truck orbit
    /// (FieldOverlay.TruckCameraOrbitHandler) turns the yaw up from 3072 by 8 a frame and ends only when it equals 2560.
    /// </summary>
    void Frame(FieldCamera camera);

    /// <summary>
    /// Where a field point (24.8 field units, as <see cref="FieldPoint"/> holds them) appears on the 320 by 240 screen,
    /// before the display offset; null when it is behind the camera. Message windows grow from their speaker's point.
    /// </summary>
    Vector2? Project(int x, int y, int z);

    /// <summary>The projection distance H (screen y = H · Y / Z + 120, x = H · X / Z + 160): 512 unless a script sets it.</summary>
    float ProjectionDistance { get; }

    /// <summary>
    /// How many screen pixels one field unit spans at a field point (24.8 fixed point): the projection distance over the
    /// point's depth, 0 behind the camera. Field sprites are drawn at this scale (a sprite pixel is a field unit).
    /// </summary>
    float ScaleAt(int x, int y, int z);

    /// <summary>A field point's (24.8 fixed point) distance from the camera along its view, in field units.</summary>
    float DepthAt(int x, int y, int z);
}
