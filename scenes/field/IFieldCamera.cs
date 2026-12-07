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

    /// <summary>
    /// The projection the GTE is set to: the distance H and the screen line the projection is centred on. A field uses
    /// H 512 and line 120 (the 224-line picture's 112, 8 lines down the screen); the world map H 256 and line 168
    /// (executable 0x8002E310: screen offset (160, 168 − field-state +0x84 · 56 / 128) and SetGeomScreen(256), read as the
    /// user's allowed last resort; the term in +0x84 is not modelled). <paramref name="distanceScale"/> scales the
    /// camera's distance from its focus: the world map's world is drawn at scale 4.0 where a room's is 3.0 (0x80039B14
    /// with 0x4000 against 0x3000), so its distances count 3/4. <paramref name="reach"/>, when given, is how deep (field
    /// units along the view) the camera sees: the world map's terrain ends where its sky begins.
    /// </summary>
    void UseProjection(float distance, float centreY, float distanceScale = 1f, float? reach = null);

    /// <summary>
    /// Shifts the projection's centre by (<paramref name="x"/>, <paramref name="y"/>) pixels from where
    /// <see cref="UseProjection"/> put it, until the next shift or projection.
    /// </summary>
    void ShiftProjection(float x, float y);

    /// <summary>The screen point the projection is centred on now (the GTE's screen offset).</summary>
    Vector2 ProjectionCentre { get; }

    /// <summary>The projection distance H (screen y = H · Y / Z + 120, x = H · X / Z + 160): 512 unless a script sets it.</summary>
    float ProjectionDistance { get; }

    /// <summary>
    /// The 3D picture's vertical stretch: the screen's lines over the lines the picture is drawn on (240/224 in the
    /// field, where the picture is drawn on 224 lines and stretched to the screen's 240). The field's 3D is drawn on
    /// the picture's lines and stretched to the screen; the sprites over it are not stretched, but placed and sized in
    /// the screen's own 320 by 240 grid (see <see cref="FieldCameraRig"/>'s remarks).
    /// </summary>
    float PictureStretch { get; }

    /// <summary>
    /// How many screen pixels one field unit spans at a field point (24.8 fixed point): the projection distance over the
    /// point's depth, 0 behind the camera. Field sprites are drawn at this scale (a sprite pixel is a field unit).
    /// </summary>
    float ScaleAt(int x, int y, int z);

    /// <summary>A field point's (24.8 fixed point) distance from the camera along its view, in field units.</summary>
    float DepthAt(int x, int y, int z);
}
