// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Runtime.Field;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>Screen presentation: the full-screen fade, the field tint, the display shake, screen captures and the task draws.</summary>
public partial class FieldHost
{
    private ScreenFade? _fadeCommand;
    private int _fadeRed, _fadeGreen, _fadeBlue;
    private FieldTint _tintCommand = new(new ScreenColor(FieldTint.Neutral, FieldTint.Neutral, FieldTint.Neutral), -1, 0);
    private int _tintRed = FieldTint.Neutral, _tintGreen = FieldTint.Neutral, _tintBlue = FieldTint.Neutral, _tintHold;
    private Rect2I? _captureDestination;

    /// <summary>The fade overlay's colour now, or null when there is none.</summary>
    public ScreenColor? FadeColour => _fadeCommand == null ? null : new ScreenColor((byte)_fadeRed, (byte)_fadeGreen, (byte)_fadeBlue);
    /// <summary>The fade in force (its blend and target), or null.</summary>
    public ScreenFade? FadeCommand => _fadeCommand;
    /// <summary>True while a fade's overlay has not reached its target.</summary>
    public bool FadeRunning => _fadeCommand is { } fade && (_fadeRed != fade.To.Red || _fadeGreen != fade.To.Green || _fadeBlue != fade.To.Blue);
    /// <summary>The field tint now (0x80 neutral per channel).</summary>
    public ScreenColor TintColour => new((byte)_tintRed, (byte)_tintGreen, (byte)_tintBlue);

    /// <summary>Opcode 0x15 0xFF: a step of 0 removes the overlay, 255 jumps to the target, any other moves every channel by the step each frame.</summary>
    public void Fade(in ScreenFade fade)
    {
        if (fade.Step == 0) { _fadeCommand = null; return; }
        _fadeCommand = fade;
        (_fadeRed, _fadeGreen, _fadeBlue) = fade.Step == 255 ? (fade.To.Red, fade.To.Green, fade.To.Blue) : (fade.From.Red, fade.From.Green, fade.From.Blue);
    }

    /// <summary>Opcode 0x15 0xF4 (see <see cref="FieldTint"/>).</summary>
    public void Tint(in FieldTint tint)
    {
        _tintCommand = tint;
        _tintHold = tint.HoldFrames;
        if (tint.HoldFrames == 0) (_tintRed, _tintGreen, _tintBlue) = (tint.Target.Red, tint.Target.Green, tint.Target.Blue);
    }

    /// <summary>Opcode 0x26: the source area of the field picture is held and shown at the destination (the mode is not established and not used).</summary>
    public void CaptureScreen(in ScreenCapture capture)
    {
        var picture = _view.GetTexture().GetImage();
        if (picture == null) return;
        // The source in the original layout, found in the 3D picture through the layout's place and scale.
        var source = new Rect2I((Vector2I)(LayoutOrigin + new Vector2(capture.Source.X * 2, capture.Source.Y * 2) * LayoutScale).Round(),
            (Vector2I)(new Vector2(capture.Source.Width * 2, capture.Source.Height * 2) * LayoutScale).Round());
        _capture.Texture = ImageTexture.CreateFromImage(picture.GetRegion(source));
        _captureDestination = new Rect2I(capture.Destination.X * 2, capture.Destination.Y * 2, capture.Destination.Width * 2, capture.Destination.Height * 2);
        _capture.Position = _captureDestination.Value.Position;
        _capture.Size = _captureDestination.Value.Size;
        _capture.Visible = true;
    }

    public void StopScreenCapture()
    {
        _captureDestination = null;
        _capture.Visible = false;
        _capture.Texture = null;
    }

    /// <summary>One frame of the fade and the tint, and the display offset the scripts and tasks left.</summary>
    private void ScreenFrame()
    {
        if (_fadeCommand is { } fade)
        {
            _fadeRed = Toward(_fadeRed, fade.To.Red, fade.Step);
            _fadeGreen = Toward(_fadeGreen, fade.To.Green, fade.Step);
            _fadeBlue = Toward(_fadeBlue, fade.To.Blue, fade.Step);
            var material = (CanvasItemMaterial)_fade.Material;
            material.BlendMode = fade.Blend switch
            {
                ScreenBlend.Average => CanvasItemMaterial.BlendModeEnum.Mix,
                ScreenBlend.Subtract => CanvasItemMaterial.BlendModeEnum.Sub,
                _ => CanvasItemMaterial.BlendModeEnum.Add,
            };
            float scale = fade.Blend == ScreenBlend.AddQuarter ? 0.25f : 1f;
            _fade.Color = new Color(_fadeRed / 255f * scale, _fadeGreen / 255f * scale, _fadeBlue / 255f * scale, fade.Blend == ScreenBlend.Average ? 0.5f : 1f);
        }
        _fade.Visible = _fadeCommand != null;

        if (_tintHold > 0 && --_tintHold == 0)
            _tintCommand = _tintCommand with { Target = new ScreenColor(FieldTint.Neutral, FieldTint.Neutral, FieldTint.Neutral) };
        if (_tintCommand.HoldFrames != 0)
        {
            _tintRed = Toward(_tintRed, _tintCommand.Target.Red, _tintCommand.Step);
            _tintGreen = Toward(_tintGreen, _tintCommand.Target.Green, _tintCommand.Step);
            _tintBlue = Toward(_tintBlue, _tintCommand.Target.Blue, _tintCommand.Step);
        }
        // A room of kind 15 (field 258, Lilka's ending) centres the projection var[17] and var[18] pixels off: the
        // executable's screen offset (0x8002E0E4, read as the user's allowed last resort) is (160 + var[17], 112 + var[18])
        // there, with the display shakes; its picture plane takes them off again, so a pan of var[18] moves the room
        // and its people while the sky picture stays.
        if (_room.Room?.Header.Kind == ScrollingRoomKind) _camera.ShiftProjection(World.Variables[17], World.Variables[18]);
        else _camera.ShiftProjection(0, 0);
        // The scripts' tint and, on the world map, the tint of the zone the leader is in (FieldHost.WorldMap.cs).
        var (mapRed, mapGreen, mapBlue) = MapTint();
        _field.Modulate = new Color(_tintRed * mapRed / 16384f, _tintGreen * mapGreen / 16384f, _tintBlue * mapBlue / 16384f);
        var offset = new Vector2(World.DisplayX * 2, World.DisplayY * 2);
        _field.Position = offset * LayoutScale;  // the room's picture and the actor sprites, in output pixels
        _draws.Position = offset;              // in the original layout
    }

    /// <summary>The room kind (header +0x00) whose projection follows var[17] and var[18] (see ScreenFrame).</summary>
    private const int ScrollingRoomKind = 15;

    private static int Toward(int value, int target, int step)
    {
        if (step <= 0) return value;
        return value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);
    }

    /// <summary>
    /// A layer of the frame's task draws (<see cref="FieldOverlay.Draws"/>), drawn as the PlayStation GPU draws the
    /// primitives the retail handlers build, at twice the 320 by 240 grid. The field layer (<see cref="Projected"/>)
    /// lies in the field under the actor sprites, shifted and tinted with the room, and draws the draws placed at field
    /// points, projected with the field camera; the screen layer lies over the field and under the fade, shifted by the
    /// display offset, and draws the draws placed in picture pixels. Textures are sampled from the room's video memory
    /// (<see cref="IFieldRoom.Vram"/>) with the primitive's texture page and colour table, through
    /// TaskDraw.gdshaderinc; the colour modulates the texels (128 neutral) and semi-transparent primitives blend by
    /// their rule. Draws are drawn in the order the handlers made them, not in ordering-table order. Kinds neither layer
    /// draws (<see cref="Renders"/>) are counted in <see cref="Undrawn"/> by the screen layer.
    /// </summary>
    /// <param name="backdrop">The backdrop layer, behind the 3D picture: the screen-space quads a slot links at the
    /// back of its ordering table (<see cref="ScreenBackdrop"/>, <see cref="ScreenTexturedBackdrop"/>).</param>
    internal sealed partial class TaskDrawLayer(FieldHost host, bool projected, bool backdrop = false) : Node2D
    {
        /// <summary>
        /// The first line of the 320 by 224 field picture on the 240-line screen: it is centred, 8 lines down. The field
        /// camera's projection centre is line 120 (112 + 8), and the Withered Ruins name card's text (texture rows 10..32
        /// drawn from picture line 88) shows on screen lines 106..129 of the footage (longplay 279.5 s) and on 106..128 in
        /// ours. The message window's rectangles are on the same 224 lines but shown on the 240 lines (× 15/14), the
        /// task draws and the window are therefore in different places: see <see cref="MessageWindow.WindowFor"/> and the
        /// README.
        /// </summary>
        public const int PictureTop = 8;
        private const string ShaderInclude = "res://scenes/field/TaskDraw.gdshaderinc";

        /// <summary>True for the field layer, which draws field-point draws; false for the screen layer.</summary>
        public bool Projected => projected;
        /// <summary>Draws of this frame no layer has a renderer for (screen layer only).</summary>
        public int Undrawn { get; private set; }

        /// <summary>Whether a draw of this kind is rendered by a task layer.</summary>
        public static bool Renders(TaskDraw draw) => draw is OverlayQuad or TaskPrimitive or ScreenColourQuad or TaskFieldQuad or TaskDustPuff or TaskPointDot or TaskWorldLine or TaskScreenDisc or TaskScreenRing or TaskAnchoredQuads or TaskAnchoredSprites or TaskTexturedFieldQuad or EffectMeshQuad or ScreenBackdrop or ScreenTexturedBackdrop;

        private bool Placed(TaskDraw draw) => backdrop ? draw is ScreenBackdrop or ScreenTexturedBackdrop
            : projected ? draw is TaskFieldQuad or TaskDustPuff or TaskPointDot or TaskWorldLine or TaskScreenDisc or TaskScreenRing or TaskAnchoredQuads or TaskAnchoredSprites or TaskTexturedFieldQuad or EffectMeshQuad
            : draw is OverlayQuad or TaskPrimitive or ScreenColourQuad;

        /// <summary>The shader of the opaque pass (index 0) and of each blend rule's pass (1 + rule).</summary>
        private static readonly Shader?[] Shaders = new Shader?[5];
        private readonly Dictionary<(int Pass, ushort Page, ushort Clut, bool Textured, bool Semi), ShaderMaterial> _materials = new();
        private readonly List<Rid> _items = new();
        private Texture2D? _vram;
        private int _used;

        /// <summary>
        /// The room's depth picture and where it stands in the output: a draw that stands in the room is hidden where
        /// the room's nearest surface stands nearer the camera than the draw does, as the PlayStation's ordering table
        /// draws the nearer polygon over the farther sprite (the truck's dust trail behind the truck in the footage of
        /// Ashley's prologue at 182.8 s).
        /// </summary>
        private Texture2D? _depth;
        private Vector2 _origin, _viewSize;

        /// <summary>How far, in field units, the room may stand in front of a draw and still not hide it.</summary>
        public const float DepthBias = 16f;

        /// <summary>The step, in field units, a draw's distance is carried in the vertex colour's alpha by.</summary>
        public const float DistanceStep = 16f;

        public override void _Ready()
        {
            Scale = new Vector2(2, 2);
            TextureFilter = TextureFilterEnum.Nearest;
        }

        public override void _ExitTree()
        {
            foreach (var item in _items) RenderingServer.FreeRid(item);
            _items.Clear();
        }

        public override void _Draw()
        {
            _used = 0;
            if (host.World != null)
            {
                if (host._room?.Vram != _vram)
                {
                    _vram = host._room?.Vram;
                    foreach (var material in _materials.Values) material.SetShaderParameter("vram", _vram!);
                }
                // Only the field layer's draws stand in the room; the screen layer's lie over it.
                var depth = projected ? host._room?.Depth : null;
                var origin = host.ViewOrigin;
                var size = host.ViewSize;
                if (depth != _depth || origin != _origin || size != _viewSize)
                {
                    _depth = depth; _origin = origin; _viewSize = size;
                    foreach (var material in _materials.Values) Apply(material);
                }
                if (!projected && !backdrop) Undrawn = 0;
                foreach (var draw in host.World.Overlay.Draws)
                {
                    if (!projected && !backdrop && !Renders(draw)) Undrawn++;
                    if (Placed(draw)) DrawTask(draw);
                }
            }
            for (int i = _used; i < _items.Count; i++) RenderingServer.CanvasItemClear(_items[i]);
        }

        /// <summary>The occlusion parameters of a material: the room's depth picture, where it stands in the output and
        /// the bias.</summary>
        private void Apply(ShaderMaterial material)
        {
            material.SetShaderParameter("room_depth", _depth is { } depth ? depth : new Variant());
            material.SetShaderParameter("occluded", _depth != null);
            material.SetShaderParameter("origin", _origin);
            material.SetShaderParameter("view_size", _viewSize);
            material.SetShaderParameter("bias", DepthBias);
        }

        /// <summary>The camera's distance to a field point in whole units: how far the point is from the camera along the
        /// view axis, the depth the retail's GTE gives that point.</summary>
        private float DepthAt(int x, int y, int z) => host._camera.DepthAt(x << 8, y << 8, z << 8);

        private void DrawTask(TaskDraw draw)
        {
            switch (draw)
            {
                case OverlayQuad quad:
                {
                    Vector2 At(OverlayVertex v) => new(v.X, v.Y + PictureTop);
                    Color Lit(OverlayVertex v) => quad.Gouraud ? Colour(v.Red, v.Green, v.Blue) : Colour(quad.A.Red, quad.A.Green, quad.A.Blue);
                    Quad([At(quad.A), At(quad.B), At(quad.C), At(quad.D)], [Lit(quad.A), Lit(quad.B), Lit(quad.C), Lit(quad.D)],
                        [new(quad.A.U, quad.A.V), new(quad.B.U, quad.B.V), new(quad.C.U, quad.C.V), new(quad.D.U, quad.D.V)],
                        quad.TexturePage, quad.Clut, textured: true, semi: true);
                    break;
                }
                case ScreenBackdrop back:
                {
                    bool fullHeight = back.A.Y == 0 && back.B.Y == 0 && back.C.Y >= 224 && back.D.Y >= 224;
                    Vector2 At(ScreenVertex v) => new(v.X, fullHeight ? (v.Y == 0 ? 0 : 240) : v.Y + PictureTop);
                    Color Lit(ScreenVertex v) => Colour(v.Colour.Red, v.Colour.Green, v.Colour.Blue);
                    Quad([At(back.A), At(back.B), At(back.C), At(back.D)], [Lit(back.A), Lit(back.B), Lit(back.C), Lit(back.D)], null, 0, 0, false, false);
                    break;
                }
                case ScreenTexturedBackdrop back:
                {
                    bool fullHeight = back.A.Y == 0 && back.B.Y == 0 && back.C.Y >= 224 && back.D.Y >= 224;
                    Vector2 At(OverlayVertex v) => new(v.X, fullHeight ? (v.Y == 0 ? 0 : 240) : v.Y + PictureTop);
                    Color Lit(OverlayVertex v) => Colour(v.Red, v.Green, v.Blue);
                    Quad([At(back.A), At(back.B), At(back.C), At(back.D)], [Lit(back.A), Lit(back.B), Lit(back.C), Lit(back.D)],
                        [new(back.A.U, back.A.V), new(back.B.U, back.B.V), new(back.C.U, back.C.V), new(back.D.U, back.D.V)],
                        back.TexturePage, back.Clut, textured: true, semi: false);
                    break;
                }
                case ScreenColourQuad quad:
                {
                    bool fullHeight = quad.A.Y == 0 && quad.B.Y == 0 && quad.C.Y == 224 && quad.D.Y == 224;
                    Vector2 At(ScreenVertex v) => new(v.X, fullHeight ? (v.Y == 0 ? 0 : 240) : v.Y + PictureTop);
                    Color Lit(ScreenVertex v) => Colour(v.Colour.Red, v.Colour.Green, v.Colour.Blue);
                    Quad([At(quad.A), At(quad.B), At(quad.C), At(quad.D)], [Lit(quad.A), Lit(quad.B), Lit(quad.C), Lit(quad.D)], null,
                        (ushort)((int)(quad.Blend ?? 0) << 5), 0, false, quad.Blend != null);
                    break;
                }
                case TaskPrimitive primitive:
                {
                    var colour = Colour(primitive.Colour.Red, primitive.Colour.Green, primitive.Colour.Blue);
                    ushort page = (ushort)((int)(primitive.Blend ?? 0) << 5);
                    if (primitive.Kind == TaskPrimitiveKind.Rectangle)
                    {
                        bool fullHeight = primitive.Y0 == 0 && primitive.Y1 >= 224;
                        float x0 = primitive.X0, y0 = fullHeight ? 0 : primitive.Y0 + PictureTop, x1 = x0 + primitive.X1, y1 = fullHeight ? 240 : y0 + primitive.Y1;
                        Quad([new(x0, y0), new(x1, y0), new(x0, y1), new(x1, y1)], [colour, colour, colour, colour], null, page, 0, false, primitive.Blend != null);
                    }
                    else
                    {
                        // A one-pixel line as the quad it covers.
                        var from = new Vector2(primitive.X0, primitive.Y0 + PictureTop);
                        var to = new Vector2(primitive.X1, primitive.Y1 + PictureTop);
                        var across = (to - from).Orthogonal().Normalized() * 0.5f;
                        Quad([from - across, to - across, from + across, to + across], [colour, colour, colour, colour], null, page, 0, false, primitive.Blend != null);
                    }
                    break;
                }
                case TaskFieldQuad quad:
                {
                    var corners = new[] { quad.V0, quad.V1, quad.V2, quad.V3 };
                    var points = new Vector2[4];
                    for (int k = 0; k < 4; k++)
                    {
                        if (host._camera.Project(corners[k].Point.X << 8, corners[k].Point.Y << 8, corners[k].Point.Z << 8) is not { } p) return;
                        points[k] = p;
                    }
                    var colours = Array.ConvertAll(corners, c => Colour(c.Colour.Red, c.Colour.Green, c.Colour.Blue));
                    // Where the retail links the quad in its ordering table (see TaskQuadDepth): at the depth of its last
                    // vertex, at the average of its four, or over everything else of the frame.
                    float distance = quad.Depth switch
                    {
                        TaskQuadDepth.LastVertex => DepthAt(quad.V3.Point.X, quad.V3.Point.Y, quad.V3.Point.Z),
                        TaskQuadDepth.Average => (DepthAt(quad.V0.Point.X, quad.V0.Point.Y, quad.V0.Point.Z)
                            + DepthAt(quad.V1.Point.X, quad.V1.Point.Y, quad.V1.Point.Z)
                            + DepthAt(quad.V2.Point.X, quad.V2.Point.Y, quad.V2.Point.Z)
                            + DepthAt(quad.V3.Point.X, quad.V3.Point.Y, quad.V3.Point.Z)) / 4,
                        _ => 0,
                    };
                    Quad(points, colours, null, (ushort)((int)(quad.Blend ?? 0) << 5), 0, false, quad.Blend != null, distance);
                    break;
                }
                case TaskPointDot dot:
                {
                    if (host._camera.Project(dot.At.X << 8, dot.At.Y << 8, dot.At.Z << 8) is not { } centre) return;
                    var a = new Vector2(MathF.Floor(centre.X) + dot.OffsetX, MathF.Floor(centre.Y) + dot.OffsetY);
                    var colour = Colour(dot.Colour.Red, dot.Colour.Green, dot.Colour.Blue);
                    Quad([a, a + new Vector2(1, 0), a + new Vector2(0, 1), a + new Vector2(1, 1)], [colour, colour, colour, colour], null,
                        (ushort)((int)dot.Blend << 5), 0, false, true, DepthAt(dot.At.X, dot.At.Y, dot.At.Z));
                    break;
                }
                case TaskAnchoredSprites sprites:
                {
                    if (host._camera.Project(sprites.X << 8, sprites.Y << 8, sprites.Z << 8) is not { } origin) return;
                    foreach (var quad in sprites.Quads)
                    {
                        Vector2 At(OverlayVertex v) => origin + new Vector2(v.X, v.Y);
                        Color Lit(OverlayVertex v) => Colour(v.Red, v.Green, v.Blue);
                        Quad([At(quad.A), At(quad.B), At(quad.C), At(quad.D)], [Lit(quad.A), Lit(quad.B), Lit(quad.C), Lit(quad.D)],
                            [new(quad.A.U, quad.A.V), new(quad.B.U, quad.B.V), new(quad.C.U, quad.C.V), new(quad.D.U, quad.D.V)],
                            quad.TexturePage, quad.Clut, textured: true, semi: true, DepthAt(sprites.X, sprites.Y, sprites.Z));
                    }
                    break;
                }
                case EffectMeshQuad mesh:
                {
                    // The quad's own rotation (4096ths, row by row) and translation, then the field's perspective
                    // (H · X / Z, H · Y / Z from the projection's centre, which a kind-15 room shifts), plus the quad's screen
                    // offset; corners behind the plane skip it.
                    var corners = new[] { mesh.A, mesh.B, mesh.C, mesh.D };
                    var points = new Vector2[4];
                    var r = mesh.Rotation; var t = mesh.Translation;
                    float h = host._camera.ProjectionDistance;
                    for (int k = 0; k < 4; k++)
                    {
                        var c = corners[k];
                        float x = (r[0] * c.X + r[1] * c.Y + r[2] * c.Z) / 4096f + t[0];
                        float y = (r[3] * c.X + r[4] * c.Y + r[5] * c.Z) / 4096f + t[1];
                        float z = (r[6] * c.X + r[7] * c.Y + r[8] * c.Z) / 4096f + t[2];
                        if (z < 1) return;
                        points[k] = host._camera.ProjectionCentre + new Vector2(h * x / z + mesh.OffsetX, h * y / z + mesh.OffsetY);
                    }
                    var lit = mesh.RawTexture ? Colour(128, 128, 128) : Colour(mesh.Colour.Red, mesh.Colour.Green, mesh.Colour.Blue);
                    Quad(points, [lit, lit, lit, lit], Array.ConvertAll(corners, c => new Vector2(c.U, c.V)), mesh.TexturePage, mesh.Clut, textured: true, semi: mesh.SemiTransparent);
                    break;
                }
                case TaskTexturedFieldQuad textured:
                {
                    var corners = new[] { textured.V0, textured.V1, textured.V2, textured.V3 };
                    var points = new Vector2[4];
                    for (int k = 0; k < 4; k++)
                    {
                        if (host._camera.Project(corners[k].Point.X << 8, corners[k].Point.Y << 8, corners[k].Point.Z << 8) is not { } p) return;
                        points[k] = p;
                    }
                    var lit = Colour(textured.Colour.Red, textured.Colour.Green, textured.Colour.Blue);
                    Quad(points, [lit, lit, lit, lit], Array.ConvertAll(corners, c => new Vector2(c.U, c.V)), textured.TexturePage, textured.Clut, textured: true, semi: true,
                        (DepthAt(corners[0].Point.X, corners[0].Point.Y, corners[0].Point.Z) + DepthAt(corners[1].Point.X, corners[1].Point.Y, corners[1].Point.Z)
                        + DepthAt(corners[2].Point.X, corners[2].Point.Y, corners[2].Point.Z) + DepthAt(corners[3].Point.X, corners[3].Point.Y, corners[3].Point.Z)) / 4);
                    break;
                }
                case TaskAnchoredQuads anchored:
                {
                    if (host._camera.Project(anchored.X << 8, anchored.Y << 8, anchored.Z << 8) is not { } origin) return;
                    foreach (var quad in anchored.Quads)
                    {
                        Vector2 At(ScreenVertex v) => origin + new Vector2(v.X, v.Y);
                        Color Lit(ScreenVertex v) => Colour(v.Colour.Red, v.Colour.Green, v.Colour.Blue);
                        Quad([At(quad.A), At(quad.B), At(quad.C), At(quad.D)], [Lit(quad.A), Lit(quad.B), Lit(quad.C), Lit(quad.D)], null,
                            (ushort)((int)(quad.Blend ?? 0) << 5), 0, false, quad.Blend != null, DepthAt(anchored.X, anchored.Y, anchored.Z));
                    }
                    break;
                }
                case TaskScreenDisc disc:
                {
                    if (host._camera.Project(disc.X << 8, disc.Y << 8, disc.Z << 8) is not { } centre) return;
                    var middle = Colour(disc.Centre.Red, disc.Centre.Green, disc.Centre.Blue);
                    var rim = Colour(disc.Rim.Red, disc.Rim.Green, disc.Rim.Blue);
                    for (int k = 0; k < 8; k++)
                    {
                        Vector2 Rim(int angle) => centre + new Vector2(FieldOverlay.Cosine(angle) * disc.Radius >> 12, -(FieldOverlay.Sine(angle) * disc.Radius >> 12));
                        var a = Rim(k * 512);
                        var b = Rim((k + 1) * 512);
                        Quad([centre, a, b, b], [middle, rim, rim, rim], null, (ushort)((int)ScreenBlend.Add << 5), 0, false, true, DepthAt(disc.X, disc.Y, disc.Z));
                    }
                    break;
                }
                case TaskScreenRing ring:
                {
                    if (host._camera.Project(ring.X << 8, ring.Y << 8, ring.Z << 8) is not { } centre) return;
                    var inside = Colour(ring.Inner.Red, ring.Inner.Green, ring.Inner.Blue);
                    var outside = Colour(ring.Outer.Red, ring.Outer.Green, ring.Outer.Blue);
                    Vector2 At(int angle, int radius) => centre + new Vector2(FieldOverlay.Cosine(angle) * radius >> 12, FieldOverlay.Sine(angle) * radius >> 12);
                    for (int k = 0; k < 16; k++)
                        Quad([At(k * 256, ring.InnerRadius), At((k + 1) * 256, ring.InnerRadius), At(k * 256, ring.OuterRadius), At((k + 1) * 256, ring.OuterRadius)],
                            [inside, inside, outside, outside], null, (ushort)((int)ScreenBlend.Add << 5), 0, false, true, DepthAt(ring.X, ring.Y, ring.Z));
                    break;
                }
                case TaskWorldLine line:
                {
                    // A one-pixel line between the projected ends, each end in its colour (the GPU's lines are a pixel wide).
                    if (host._camera.Project(line.From.Point.X << 8, line.From.Point.Y << 8, line.From.Point.Z << 8) is not { } from
                        || host._camera.Project(line.To.Point.X << 8, line.To.Point.Y << 8, line.To.Point.Z << 8) is not { } to) return;
                    var along = to - from;
                    var across = (along.LengthSquared() > 0 ? new Vector2(-along.Y, along.X).Normalized() : new Vector2(1, 0)) * 0.5f;
                    var start = Colour(line.From.Colour.Red, line.From.Colour.Green, line.From.Colour.Blue);
                    var end = Colour(line.To.Colour.Red, line.To.Colour.Green, line.To.Colour.Blue);
                    Quad([from - across, to - across, from + across, to + across], [start, end, start, end], null,
                        (ushort)((int)(line.Blend ?? 0) << 5), 0, false, line.Blend != null,
                        (DepthAt(line.From.Point.X, line.From.Point.Y, line.From.Point.Z) + DepthAt(line.To.Point.X, line.To.Point.Y, line.To.Point.Z)) / 2);
                    break;
                }
                case TaskDustPuff puff:
                {
                    if (host._camera.Project(puff.X << 8, puff.Y << 8, puff.Z << 8) is not { } centre) return;
                    // 0xC000 / Z pixels, where Z is the game's depth register (the camera gives H / depth pixels a
                    // unit, and the register is four times the depth). Retail adds 0 or 1 at random; 0 here.
                    float projection = (host._camera as FieldCameraRig)?.ProjectionDistance ?? FieldCameraRig.DefaultProjectionDistance;
                    float size = MathF.Floor(puff.Size * host._camera.ScaleAt(puff.X << 8, puff.Y << 8, puff.Z << 8)
                        / projection / FieldCameraRig.DepthRegisterScale);
                    if (size <= 0) return;
                    var colour = Colour(puff.Colour.Red, puff.Colour.Green, puff.Colour.Blue);
                    var a = centre - new Vector2(size / 2, size / 2);
                    Quad([a, a + new Vector2(size, 0), a + new Vector2(0, size), a + new Vector2(size, size)], [colour, colour, colour, colour],
                        [new(0, 72), new(32, 72), new(0, 104), new(32, 104)], DustPage, DustClut, true, true, DepthAt(puff.X, puff.Y, puff.Z));
                    break;
                }
            }
        }

        /// <summary>The dust puff's texture page (47: page x 15, y 0, 4-bit, blend rule 1) and colour table (0x7A83).</summary>
        private const ushort DustPage = 47, DustClut = 0x7A83;

        private static Color Colour(byte red, byte green, byte blue) => new(red / 255f, green / 255f, blue / 255f);

        /// <summary>
        /// One GPU quadrilateral (corners in the GPU's order: 0-1 one edge, 2-3 the opposite, triangles 0-1-2 and
        /// 1-3-2) with the raw page word (blend rule in bits 5–6, depth in bits 7–8) and colour table word. A
        /// semi-transparent textured quad takes an opaque pass (its texels without bit 15) and a blend pass; an untextured
        /// one only the pass its transparency says.
        /// </summary>
        private void Quad(Vector2[] points, Color[] colours, Vector2[]? uvs, ushort page, ushort clut, bool textured, bool semi,
            float distance = 0)
        {
            int rule = page >> 5 & 3;
            if (textured || !semi) Pass(0, points, colours, uvs, page, clut, textured, semi, distance);
            if (semi) Pass(1 + rule, points, colours, uvs, page, clut, textured, semi, distance);
        }

        private static readonly int[] Triangles = [0, 1, 2, 1, 3, 2];

        private void Pass(int pass, Vector2[] points, Color[] colours, Vector2[]? uvs, ushort page, ushort clut, bool textured, bool semi,
            float distance)
        {
            var key = (pass, textured ? page : (ushort)0, textured ? clut : (ushort)0, textured, semi);
            if (!_materials.TryGetValue(key, out var material))
            {
                material = new ShaderMaterial { Shader = ShaderOf(pass) };
                material.SetShaderParameter("vram", _vram!);
                material.SetShaderParameter("source", new Vector4I((page & 0xF) * 64, (page >> 4 & 1) * 256, (clut & 0x3F) * 16, clut >> 6 & 0x1FF));
                material.SetShaderParameter("depth", textured ? Math.Min(page >> 7 & 3, 2) : -1);
                material.SetShaderParameter("semi_transparent", semi);
                Apply(material);
                _materials[key] = material;
            }
            // The draw's distance rides in the vertex colour's alpha, which nothing else uses: the shader reads it back
            // to test the draw against the room's depth picture.
            if (distance > 0)
                for (int i = 0; i < colours.Length; i++)
                    colours[i] = new Color(colours[i].R, colours[i].G, colours[i].B, distance / (255f * DistanceStep));
            if (_used == _items.Count)
            {
                var created = RenderingServer.CanvasItemCreate();
                RenderingServer.CanvasItemSetParent(created, GetCanvasItem());
                _items.Add(created);
            }
            var item = _items[_used];
            RenderingServer.CanvasItemClear(item);
            RenderingServer.CanvasItemSetDrawIndex(item, _used);
            RenderingServer.CanvasItemSetMaterial(item, material.GetRid());
            RenderingServer.CanvasItemAddTriangleArray(item, Triangles, points, colours, uvs ?? new Vector2[4]);
            _used++;
        }

        private static Shader ShaderOf(int pass) => Shaders[pass] ??= new Shader
        {
            Code = "shader_type canvas_item;\nrender_mode " + pass switch { 0 or 1 => "blend_mix", 3 => "blend_sub", _ => "blend_add" } + ";\n"
                + (pass == 0 ? "" : $"#define BLEND_PASS\n#define BLEND_MODE {pass - 1}\n")
                + $"#define DEPTH_RANGE {FieldRoomView.DepthRange:0.0}\n#define DISTANCE_STEP {DistanceStep:0.0}\n"
                + $"#include \"{ShaderInclude}\"\n",
        };
    }
}
