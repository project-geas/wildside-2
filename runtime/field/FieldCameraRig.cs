// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Scenes.Field;

namespace Wol.Games.Wild2.Runtime.Field;

/// <summary>
/// The field camera as a Godot camera, driven by <see cref="FieldCamera"/>'s applied values, and the field host's
/// camera seam (<see cref="IFieldCamera"/>). In field space the view rotation is R = Rx(pitch) · Ry(yaw) (angles in
/// 4096ths of a turn), the camera sits <c>distance</c> field units behind the focus along the view axis, and a point p
/// is seen at camera-space R · (p - focus) + (0, 0, distance), projected onto a 240-line screen at
/// <see cref="ProjectionDistance"/>: screen y = H · Y / Z + 120, x = H · X / Z + 160. The 3D room is drawn with the
/// camera, on the picture's <see cref="PictureLines"/> lines and stretched to the screen's 240; the sprites and the
/// screens drawn over the field are drawn in the screen's own 320 by 240 grid, with the projection as it stands
/// (see the remarks). With Ry(w) = [[cos w, 0, sin w],
/// [0, 1, 0], [-sin w, 0, cos w]] and Rx(p) = [[1, 0, 0], [0, cos p, -sin p], [0, sin p, cos p]] (field y down), pitch 0
/// looks along +z, a positive pitch looks down, and the yaw is FieldCamera's yaw as scripts set it (no offset).
/// <see cref="Project"/> is that projection, used for the actor sprites, the task draws and the message windows'
/// anchors, so everything 2D stands where the 3D room puts it.
/// </summary>
/// <remarks>
/// Established from footage, by rendering candidate cameras through this rig and ranking them against footage frames
/// (correlation of brightness and of edges); the executable's camera code was not read.
/// <list type="bullet">
/// <item>Withered Ruins entrance (field 7, longplay 4:38, the "Withered Ruins" banner): best at pitch 512, yaw 0,
/// distance 512 (the values of cam_set_angles' most common call, (512, 0, 512)), focus (288, -16, 160), where Ashley
/// stands; the pitch is sharp (480 and 544 score clearly lower). That fit was made with the harness as it was
/// then, before it drew the room as the field does; the values are the script's own, but the pitch's
/// sharpness is to be measured again with the harness as it is now.</item>
/// <item>The camp (slot 70's field 253): the footage's camp is a still picture, and what moves there is the fade, not
/// the camera. Its frames from 254.5 s to 264 s correlate at 0.999 with no shift at all; the frame at 253.0 s is three
/// pixels from the one at 254.5 s and the frame at 253.25 s is not, so the camera comes to rest at 253.25 s, and the
/// fade-in from black (the picture rises from 250.25 s and stands at its brightness from 252.5 s) is what the earlier
/// reading took for a moving camera. Our camp's camera eases from the truck's into the camp's over 190 frames and
/// stops at pitch 381, yaw 763, distance 516, focused on (576, -320, 589), which is 253.3 s from the fade-in's
/// start: the same moment the footage's comes to rest. Drawing field 253 with that camera through this rig (the
/// harness in tests/FieldRoomContracts, which draws the room as the field draws it) puts the room exactly where
/// the footage shows it, a scale of 1.00 and no shift, so this scene's camera is fitted.</item>
/// <item>Lilka's house (field 51, slot 1, which sets (384, 512, 448) and before it (384, 512, 384)): best at pitch
/// 384, yaw 512, distance 384, focus (128, 0, 96), exactly the point slot 1's opcode 0x0D enters the room at.
/// Of yaws 512, 1536, 2560 and 3584 only 512 shows the house as the footage does, so the yaw is used as is and the
/// picture is not mirrored.</item>
/// </list>
/// <para><b>H = 512.</b> Those fits gave H 560 (±20), but they mapped the footage's field picture as 640 columns between
/// side bars; the 320-column field picture fills all 686 columns of the capture (the bars belong to the 640-column title
/// screens), which widens it by 686/640 = 1.072, and 512 × 1.072 ≈ 549. Measured with the field picture mapped to the
/// full width, H 512 matches the footage where 560 is 8–9% too large: field 31's flames stand 86.2 columns apart (footage
/// 87.8 at longplay 364.3 s; 560 gives 94.5); Ashley, at the focus, measures 37 lines (footage 38; 560 gives 41; at field
/// 15's encounter, 528.95 s, 560 gives 36 against the footage's 33); the truck of the briefing (longplay 208 s) is as wide as the footage's.
/// 512 is also the usual PlayStation projection distance for a 320 by 240 screen.</para>
/// <para><b>The picture is drawn on 224 lines and stretched to the screen's 240.</b> The footage of the field shows the
/// retail's picture taller than ours by 240/224 = 1.0714 about the middle line, with the width the same: in the town
/// of Meria's square (longplay 5641.5 s) the top of the picture stands 14 lines higher in the footage than in ours and
/// the bottom 11 lines lower, which is a magnification about the middle and not a shift, and the same 1.07 is measured
/// in the inn's bedroom (5600 s), the camp after Kalivos (1676.5 s) and the Withered Ruins' rooms. The screens drawn
/// over the picture are not stretched: the name entry, the character select and the battle screens, which the longplay
/// shows in the same segments, match our pictures without a stretch, and the field's own message window stands 60 lines
/// tall and 10 lines above the bottom in the footage and in ours alike, while the 3D behind it is taller there. So the
/// stretch belongs to the field's 3D picture, and the field draws it on 224 lines of the screen's 240
/// (<see cref="PictureLines"/>) and stretches it, as the PlayStation does. The task draws over the picture are in the
/// picture's own 224 lines and lie 8 lines down the 240-line screen (the Withered Ruins' name card's text, the
/// picture's rows 98..120, shows on the footage's lines 106..129 and on 106..128 in ours), and the message window's
/// rectangles are on the same 224 lines but shown on the 240 lines (× 15/14, the top line the nearest and the height
/// the scaled height rounded up): the ledge lesson's box (the rectangle (20, 152, 280, 64)) is the window
/// (20, 163, 280, 69) and the truck briefing's window (10, 163, 300, 69), and the footage's gold border rows are at
/// 163 and 230 in both (500 s and 212 s).</para>
/// <para>The stretch is the whole of it, and the sprites are not a part of it. With the field's picture drawn on 224
/// lines and stretched, the geometry of the pictures matches the footage's: fitting the footage against ours (the
/// Withered Ruins' rooms, the town of Meria and the camp after Kalivos) now wants a scale of 1.000 in both directions
/// and no shift, where before the change it wanted 1.0714 vertically. The sprites over the picture keep the screen's
/// own 320 by 240 grid: field 31's two flames and Ashley stand where they stood before, and the message window over
/// them stands 60 lines tall and 10 lines above the bottom in the footage and in ours alike.</para>
/// <para><b>The world map.</b> The world map (field 0) is drawn by the same renderer, so it shares the picture's 224
/// lines and the stretch; its own projection is the world map's (H 256 and the GTE's screen offset (160, 168),
/// <see cref="IFieldCamera.UseProjection"/>). The local longplay clips do not show the world map, so its picture is
/// not measured on its own.</para>
/// <para><b>The rooms' colours.</b> The rooms' colours are the disc's, but the PlayStation draws into a 15-bit
/// framebuffer, so every colour the retail shows is a five-bit colour (a fifth of the range, shown as 255 / 31 of
/// it), and our rooms are drawn into the same grid (runtime/field/FieldRoom.gdshaderinc). It shows in the footage:
/// against our capture of the same room and moment (the Withered Ruins' corridor, the wake-up in field 13 and the
/// battle's arena, each with the picture's geometry matching the footage's at a scale of 1.000), the footage's brown
/// (71, 48, 23) is our (65, 41, 16) with the video's own gain of about 0.9 (the footage's white 2D text peaks at 223
/// of our 255, the sprites over the picture keep their colours and the 2D screens keep theirs). Our colours were
/// computed without that floor, and a colour that is not floored to the grid is too bright in its smallest channel,
/// so the footage's rooms read as a warm tint of ours: its red 0.87 of ours, its green 0.83 and its blue 0.53, the
/// same three ratios in all three of them, which the floor brings to 0.94, 0.95 and 0.75 (the video's chroma is
/// attenuated most where it is smallest). The tint was not a depth effect: the far end of the corridor and the ground
/// at the camera's feet wanted the same ratios.</para>
/// Retail pictures darken toward the edges and with depth; that is the GTE's depth cueing, and the retail's own code
/// settles where it is: the room mesh's polygon draw (0x8003a00c, called from 0x8003b888) transforms each vertex with
/// the GTE's RTPS (the command word 0x4a180001) and then runs the GTE's depth cueing (the command word 0x4a280030 --
/// the function 0x30 with the depth cueing flag, bit 19, set), which mixes the vertex's colour toward the far colour
/// by the depth. The far colour lives at 0x8011da10 (+0x50 and +0x52 the two halves, +0x02 the cueing's start); the
/// field's setup zeroes the two halves (0x80037FD4, 0x80037FD8) and the value at +0x02 comes from the field's own state
/// (0x8003AD58, the low halfword of the block's first word, a signed 16-bit -- the per-field start, readable as
/// StageMap.DepthCueingStart, field 13's being 34), and the two halves are then eased toward their own targets a step of
/// one a frame (0x8003AF30 and 0x8003AFA4). It is not modelled here, and the footage says why: measured on the
/// footage's own frame at 493.5 s and our capture of the same moment, the footage's brightness against ours runs 0.916
/// row by row with a spread of 0.031 and **no depth trend**, so no cueing is active in field 13 -- its start of 34 is in
/// the GTE's own depth units, far past the room's depths (which run to some hundreds). A cueing was modelled and measured
/// and then removed: over the room's depths the score fell (0.4650 at a range of 400 from the near depth), and the best
/// cued picture (0.6274) turned out to be a uniform dimming of 0.765 -- the video's gain, not a depth cueing. The
/// footage's rooms are also dimmer and much less blue than ours, which is the framebuffer's five-bit floor (see the
/// remarks on the field's colours) rather than a depth effect. The per-frame easing of the applied values toward their
/// targets is this rig's (<see cref="Frame"/>).
/// </remarks>
public partial class FieldCameraRig : Camera3D, IFieldCamera
{
    /// <summary>The projection distance H, in pixels of the 240-line field screen.</summary>
    public float ProjectionDistance { get; set; } = DefaultProjectionDistance;
    /// <summary>
    /// The lines the 3D picture is drawn on, before it is stretched to the screen's <see cref="ScreenLines"/> lines. The
    /// field draws its picture on <see cref="FieldPictureLines"/> of the screen's 240 lines and stretches it, so that the
    /// picture's vertical scale is <see cref="ScreenLines"/> / 224 of its horizontal one (see the remarks).
    /// </summary>
    public float PictureLines { get; set; } = ScreenLines;
    /// <summary>The lines the field's 3D picture is drawn on (the screen's 240 less the 16 the picture leaves out).</summary>
    public const float FieldPictureLines = 224f;
    /// <summary>The picture's vertical stretch: the screen's lines over the lines the picture is drawn on.</summary>
    public float PictureStretch => ScreenLines / PictureLines;
    /// <summary>H as measured from footage with the field picture mapped to the capture's full width (see the remarks).</summary>
    public const float DefaultProjectionDistance = 512f;
    /// <summary>The screen height the projection distance is measured in.</summary>
    public const float ScreenLines = 240f;
    /// <summary>The screen centre on the 320 by 240 grid.</summary>
    public const float CentreX = 160f, CentreY = 120f;
    /// <summary>
    /// The line the projection is centred on (the GTE's screen offset): <see cref="CentreY"/> in the field, lower on the
    /// world map (<see cref="IFieldCamera.UseProjection"/>).
    /// </summary>
    public float ProjectionCentreY { get; private set; } = CentreY;

    /// <summary>The column the projection is centred on: <see cref="CentreX"/> unless a room shifts it
    /// (<see cref="IFieldCamera.ShiftProjection"/>).</summary>
    public float ProjectionCentreX { get; private set; } = CentreX;

    private float _baseCentreY = CentreY;

    /// <summary>See <see cref="IFieldCamera.ProjectionCentre"/>.</summary>
    public Vector2 ProjectionCentre => new(ProjectionCentreX, ProjectionCentreY);

    /// <summary>See <see cref="IFieldCamera.ShiftProjection"/>.</summary>
    public void ShiftProjection(float x, float y)
    {
        ProjectionCentreX = CentreX + x;
        ProjectionCentreY = _baseCentreY + y;
    }

    /// <summary>See <see cref="IFieldCamera.UseProjection"/>.</summary>
    public void UseProjection(float distance, float centreY, float distanceScale = 1f, float? reach = null)
    {
        ProjectionDistance = distance;
        ProjectionCentreY = _baseCentreY = centreY;
        ProjectionCentreX = CentreX;
        DistanceScale = distanceScale;
        Far = reach is float depth ? depth * FieldRoomView.UnitScale : DefaultFar;
    }

    private const float DefaultFar = 500f;

    /// <summary>What the camera's distance counts for (see <see cref="IFieldCamera.UseProjection"/>).</summary>
    public float DistanceScale { get; private set; } = 1f;

    private Vector3 _focus, _right = Vector3.Right, _down = Vector3.Up, _forward = Vector3.Back;
    private float _distance = FieldCamera.DefaultDistance;

    public override void _Ready()
    {
        KeepAspect = KeepAspectEnum.Height;
        CullMask &= ~FieldRoomView.DepthLayer;
        Near = 0.05f;
        Far = DefaultFar;
    }

    /// <summary>
    /// Once per 60 Hz frame: keeps the yaw within one turn (0..4095, which slot 70's truck orbit needs: it turns the
    /// target up from 3072 by 8 a frame and ends only when it equals 2560), eases each applied value toward its target
    /// and places the camera from the applied values.
    /// </summary>
    /// <remarks>
    /// The easing runs in the executable and has not been read. Here each applied value moves by (target − applied) /
    /// divisor a frame, the divisor being <see cref="FieldCamera.PositionEase"/> for the focus and the auxiliary vector
    /// and <see cref="FieldCamera.AngleEase"/> for pitch, yaw and distance; a divisor of 1 or less, or a step that rounds
    /// to 0, snaps, so a value always arrives. That is the reading the divisors' name and their script values (1, 6, 8)
    /// suggest; the yaw takes the short way round the turn.
    /// </remarks>
    public void Frame(FieldCamera camera)
    {
        camera.YawTarget &= 0xFFF;
        camera.YawApplied &= 0xFFF;
        Ease(camera.FocusTarget, camera.FocusApplied, camera.PositionEase);
        Ease(camera.AuxiliaryTarget, camera.AuxiliaryApplied, camera.PositionEase);
        camera.PitchApplied = (short)Step(camera.PitchTarget, camera.PitchApplied, camera.AngleEase);
        int turn = ((camera.YawTarget - camera.YawApplied + 2048) & 0xFFF) - 2048;
        camera.YawApplied = (short)((camera.YawApplied + Step(turn, 0, camera.AngleEase)) & 0xFFF);
        camera.DistanceApplied = (short)Step(camera.DistanceTarget, camera.DistanceApplied, camera.AngleEase);
        Apply(camera);
    }

    private static void Ease(FieldPoint target, FieldPoint applied, int divisor) =>
        applied.Set(Step(target.X, applied.X, divisor), Step(target.Y, applied.Y, divisor), Step(target.Z, applied.Z, divisor));

    private static int Step(int target, int applied, int divisor)
    {
        if (divisor <= 1) return target;
        int step = (target - applied) / divisor;
        return step == 0 ? target : applied + step;
    }

    /// <summary>
    /// Places the camera from the applied focus, pitch, yaw and distance. A focus coordinate is a 24.8 word whose whole
    /// part the camera takes as a signed 16-bit map unit: slot 70's truck camera writes the focus height as the word
    /// 0x00FF4000 (as it stands in the handler), and the footage of the truck's drive (182.8–203.6 s) looks at the truck,
    /// 192 units up (-192), not 65344 units down.
    /// </summary>
    public void Apply(FieldCamera camera)
    {
        static float Unit(int word) => (short)(word >> 8) + (word & 0xFF) / 256f;
        Place(Unit(camera.FocusApplied.X), Unit(camera.FocusApplied.Y), Unit(camera.FocusApplied.Z),
            camera.PitchApplied, camera.YawApplied, camera.DistanceApplied);
    }

    /// <summary>Places the camera looking at field point (x, y, z) from the given angles and distance.</summary>
    public void Place(float x, float y, float z, int pitch, int yaw, int distance)
    {
        double p = pitch * Math.Tau / 4096, w = yaw * Math.Tau / 4096;
        // Rows of R = Rx(p) · Ry(w) are the camera's right, down and forward axes in field space.
        var right = new Vector3((float)Math.Cos(w), 0, (float)Math.Sin(w));
        var forward0 = new Vector3(-(float)Math.Sin(w), 0, (float)Math.Cos(w));
        var down = new Vector3(0, (float)Math.Cos(p), 0) + forward0 * (float)Math.Sin(p) * -1f;
        var forward = new Vector3(0, (float)Math.Sin(p), 0) + forward0 * (float)Math.Cos(p);
        float away = distance * DistanceScale;
        _focus = new Vector3(x, y, z); _right = right; _down = down; _forward = forward; _distance = away;
        // Field directions become Godot directions as points do (y and z negated), without the scale.
        static Vector3 Turn(Vector3 v) => new(v.X, -v.Y, -v.Z);
        var basis = new Basis(Turn(right), -Turn(down), -Turn(forward));
        var focus = FieldRoomView.Place(x, y, z);
        Transform = new Transform3D(basis, focus - Turn(forward) * away * FieldRoomView.UnitScale);
        if (ProjectionCentreY == CentreY && ProjectionCentreX == CentreX)
        {
            Projection = ProjectionType.Perspective;
            Fov = (float)(2 * Math.Atan(PictureLines / 2 / ProjectionDistance) * 180 / Math.PI);
        }
        else
        {
            // An off-centre projection: the screen spans 240 lines at H, its centre line ProjectionCentreY lines down
            // and its centre column ProjectionCentreX across, so the frustum is shifted by the difference.
            Projection = ProjectionType.Frustum;
            Size = Near * PictureLines / ProjectionDistance;
            FrustumOffset = new Vector2(-Near * (ProjectionCentreX - CentreX) / ProjectionDistance,
                Near * (ProjectionCentreY - CentreY) * PictureLines / ScreenLines / ProjectionDistance);
        }
    }

    /// <summary>
    /// Where a field point (24.8 fixed point) appears on the 320 by 240 screen with the camera as last placed: camera
    /// space R · (p − focus) + (0, 0, distance), then (H · X / Z + 160, H · Y / Z + 120); null behind the camera.
    /// </summary>
    public float ScaleAt(int x, int y, int z)
    {
        float depth = DepthAt(x, y, z);
        return depth <= 1f ? 0f : ProjectionDistance / depth;
    }

    public float DepthAt(int x, int y, int z) => _forward.Dot(new Vector3(x / 256f, y / 256f, z / 256f) - _focus) + _distance;

    /// <summary>Where the camera stands, in world units: the focus behind the forward axis by the distance.</summary>
    public Vector3 Eye => _focus - _forward * _distance;

    /// <summary>
    /// The game's depth register against the field depth. The retail's handlers read their depth from the GTE and
    /// link their primitives into the ordering table by it: the entry is the register's >> 2, and the ordering
    /// table's entries are the field depth, so the register is four times the field depth. A primitive the retail
    /// sizes by the register is therefore a quarter of the size the field depth alone gives: slot 70's dust puff is
    /// 0xC000 / register pixels (about 19 at the truck's depth), which the footage of the prologue's truck (the
    /// longplay at 187 s, a narrow mottled trail about the truck's width) needs, and not 0xC000 / depth (about 75,
    /// a wide white slab over the truck).
    /// </summary>
    public const float DepthRegisterScale = 4f;

    public Vector2? Project(int x, int y, int z)
    {
        var d = new Vector3(x / 256f, y / 256f, z / 256f) - _focus;
        float depth = _forward.Dot(d) + _distance;
        if (depth <= 1f) return null;
        return new Vector2(ProjectionDistance * _right.Dot(d) / depth + ProjectionCentreX, ProjectionDistance * _down.Dot(d) / depth + ProjectionCentreY);
    }
}
