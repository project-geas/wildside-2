// SPDX-License-Identifier: AGPL-3.0-only
using System.Collections.Generic;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// One thing a task handler drew this frame. Every kind is declared in this file, the one model of what the handlers
/// draw; see <see cref="FieldOverlay.Draws"/> for the frame order and the projection contract.
/// </summary>
public abstract record TaskDraw;

/// <summary>The task handlers' presentation: the one owner of what they draw each frame.</summary>
/// <remarks>
/// <para>The retail handlers build GPU primitives (or call the executable's object service) while they run, and the
/// frame's ordering table draws them with the field. Here a handler adds a typed <see cref="TaskDraw"/> to
/// <see cref="Draws"/> instead and keeps no list of its own, so every handler's output reaches the field scene the same
/// way.</para>
/// <para>The field scene's frame, in order: it runs the event programs (the flow runtime, presenting their
/// <see cref="EventCommand"/>s on its <see cref="IFieldStage"/>); sets <see cref="FieldWorld.HandlerPhase"/>; calls
/// <see cref="RunTasks"/>, which clears <see cref="Draws"/> and runs each running record's handler in record order; then
/// draws the field with the camera's applied values and the display offset (<see cref="FieldWorld.DisplayX"/>,
/// <see cref="FieldWorld.DisplayY"/>) the scripts and handlers left, and this frame's <see cref="Draws"/> in their
/// ordering-table places. Whether retail steps the scripts before or after the tasks within a frame is not
/// established; this order keeps a task's draws from the same frame's state.</para>
/// <para><b>The projection contract.</b> A draw is placed in one of three ways:
/// <list type="bullet">
/// <item><b>Field points</b> (<see cref="TaskPoint"/>, and the X, Y, Z of <see cref="FieldGlow"/>,
/// <see cref="TaskActorSprite"/>, <see cref="TaskObject"/> and <see cref="TaskScreenRing"/>): whole field units, the
/// actors' positions shifted right by 8, which the scripts call script units and some routines map units. The field
/// scene projects every one of them with the same transform, the field camera's: the retail routines load the GTE with
/// the field's rotation, translation and projection plane and use RTPS/RTPT, giving a screen point (sx, sy) and a depth
/// SZ. Each record's documentation then says only what primitive retail builds from the projected points and which
/// ordering-table entry (a function of SZ) it is linked into; the records carry no screen coordinates of their
/// own.</item>
/// <item><b>Model points</b> (<see cref="EffectMeshCorner"/>): the effect meshes load their own rotation and
/// translation into the GTE (carried in the <see cref="EffectMeshQuad"/>) before the same perspective projection.</item>
/// <item><b>Screen pixels</b> of the 320 × 224 field picture (<see cref="OverlayQuad"/>, <see cref="TaskPrimitive"/>,
/// <see cref="ShiftedPicture"/>) and VRAM coordinates (<see cref="PictureCopy"/>): not projected.</item>
/// </list>
/// Lines and quads at field points are one record each, whichever handler draws them: <see cref="TaskWorldLine"/> and
/// <see cref="TaskFieldQuad"/>.</para>
/// </remarks>
public sealed partial class FieldOverlay
{
    /// <summary>
    /// The draws the task handlers made this frame, in the order they made them. <see cref="RunTasks"/> clears it before
    /// the first record runs, so after it returns the list holds exactly that frame's draws.
    /// </summary>
    public readonly List<TaskDraw> Draws = new();
}

// ---- field points ----------------------------------------------------------------------------------------------------

/// <summary>A field point of a task draw in whole field units (see the projection contract on <see cref="FieldOverlay.Draws"/>).</summary>
public readonly record struct TaskPoint(short X, short Y, short Z);

/// <summary>A <see cref="TaskPoint"/> with the colour the primitive has there.</summary>
public readonly record struct TaskVertex(TaskPoint Point, ScreenColor Colour);

/// <summary>
/// A flat dot a task handler draws at a field point. The retail handler projects the point (one RTPS) and draws a flat
/// semi-transparent four-cornered primitive (GP0 0x2A) with corners (sx, sy), (sx + 2, sy), (sx, sy + 2) and
/// (sx + 2, sy + 2) in <paramref name="Colour"/>, after a draw-mode word of 0xE1000220 (blend rule 1, the picture plus
/// the dot: <see cref="ScreenBlend.Add"/>, dithered), linked into the ordering table at entry 2 · (sz / 8).
/// </summary>
public sealed record TaskFieldDot(TaskPoint At, ScreenColor Colour) : TaskDraw;

/// <summary>
/// A one-pixel dot a task handler draws at a screen offset from a projected field point: the retail handler projects
/// the point (one RTPS) and draws a semi-transparent 1 × 1 rectangle (GP0 0x6B) at the projected point plus
/// (<paramref name="OffsetX"/>, <paramref name="OffsetY"/>) picture pixels in <paramref name="Colour"/>, blended by the
/// draw mode in force: <paramref name="Blend"/>, which is <see cref="ScreenBlend.Add"/> after the usual draw-mode word
/// of 0xE1000220 (blend rule 1) and <see cref="ScreenBlend.Average"/> under slot 24's rain (0xE1000200).
/// </summary>
public sealed record TaskPointDot(TaskPoint At, short OffsetX, short OffsetY, ScreenColor Colour, ScreenBlend Blend = ScreenBlend.Add) : TaskDraw;

/// <summary>
/// A line a task handler draws between two field points, with the colour at each end and its semi-transparency rule
/// (null: opaque). Where both colours are equal retail builds a flat line (GP0 0x42, mono, semi-transparent) preceded
/// by a draw-mode primitive 0xE1000220 (blend rule 1, the picture plus the line, dithered), both linked at the head of
/// ordering-table entry <c>2 · ((sz0 + sz1) / 16)</c> of the two projected depths, so lines in one entry draw
/// last-linked first: slot 43's drips and splashes and the spark fountain's rings. Slot 35's light line is a gouraud
/// line (GP0 0x52) with no draw mode of its own; it takes the mode in force (additive is assumed) and its entry is not
/// established.
/// </summary>
public sealed record TaskWorldLine(TaskVertex From, TaskVertex To, ScreenBlend? Blend) : TaskDraw;

/// <summary>Where a <see cref="TaskFieldQuad"/> is linked into the ordering table.</summary>
public enum TaskQuadDepth : byte
{
    /// <summary>Entry <c>SZ(vertex 3) / 4 + DepthBias</c> (the shift rounds down): the actor ring's curtain.</summary>
    LastVertex,
    /// <summary>By the average depth of the four vertices: slot 35's light glow and slot 70's truck shadow.</summary>
    Average,
    /// <summary>At ordering-table entry 1, over everything else of the frame: slot 23's pair of diamonds.</summary>
    Front,
}

/// <summary>
/// A gouraud-shaded quadrilateral a task handler draws at four field points (vertex order 0, 1, 2, 3 as the GPU takes
/// them: 0-1 one edge, 2-3 the opposite one, so 1 and 2 share the diagonal), each with its colour, semi-transparent with
/// <paramref name="Blend"/> (null: opaque) and dithered, after a draw-mode primitive selecting the blend. It is linked
/// into the ordering table by <paramref name="Depth"/>, with <paramref name="DepthBias"/> for
/// <see cref="TaskQuadDepth.LastVertex"/>. Where the four colours are equal retail may build a flat quad instead (GP0
/// 0x2B under draw mode 0xE1000200: slot 70's truck shadow, black and <see cref="ScreenBlend.Average"/>, by the
/// average depth), which draws the same.
/// </summary>
public sealed record TaskFieldQuad(TaskVertex V0, TaskVertex V1, TaskVertex V2, TaskVertex V3, ScreenBlend? Blend, TaskQuadDepth Depth, int DepthBias) : TaskDraw;

/// <summary>
/// A dotted closed loop a task handler draws this frame at field points. The scene projects every point, then for each segment <c>i</c> from point i to point
/// <c>(i + 1) mod n</c> draws <see cref="DotsPerSegment"/> dots: dot <c>s</c> (0..7) lies at <c>(t × P[i + 1] + u × P[i]) / 4096</c>
/// in screen pixels and depth, with <c>u = 512 s</c> and <c>t = 4096 - u</c> (so the first dot is on point i + 1 and the
/// loop's points themselves only as the next segment's first dot). Each dot is a 2 × 2 flat rectangle whose top left
/// is one pixel up and left of that place, in the segment's colour, semi-transparent with <see cref="Blend"/> and
/// dithered, linked into ordering-table entry depth / 4 (rounded towards zero).
/// </summary>
public sealed record TaskDottedLoop(TaskPoint[] Points, ScreenColor[] SegmentColours, ScreenBlend Blend) : TaskDraw
{
    public const int DotsPerSegment = 8;
}

/// <summary>
/// A flat ring a task handler draws around a point of the field this frame: the point in script units, which the field
/// scene projects with its camera; the radii in screen pixels (they do not scale with depth); and the inner and outer
/// colours. The retail handler builds it as 16 gouraud-shaded semi-transparent quads (GP0 0x3A), sector k joining
/// angles k × 256 and (k + 1) × 256 (in 4096ths of a turn; x offset <c>(cos · r) &gt;&gt; 12</c>, y offset
/// <c>(sin · r) &gt;&gt; 12</c>, so positive angles turn down the screen), inner corners first, each preceded by a draw
/// mode primitive 0xE1000220 (the picture plus the ring, dithered), all linked at the head of ordering-table entry
/// <c>depth / 16 + 1</c> of the projected point's depth.
/// </summary>
public sealed record TaskScreenRing(short X, short Y, short Z, short InnerRadius, short OuterRadius, ScreenColor Inner, ScreenColor Outer) : TaskDraw;

/// <summary>
/// A glowing disc a task handler draws around a point of the field this frame (script units, projected by the field
/// scene): 8 gouraud-shaded semi-transparent triangles (GP0 0x32) from the projected point in <paramref name="Centre"/>
/// to the rim at angles k × 512 and (k + 1) × 512 in <paramref name="Rim"/>, the rim <paramref name="Radius"/> screen
/// pixels out (x offset <c>(cos · r) &gt;&gt; 12</c>, y offset <c>-(sin · r) &gt;&gt; 12</c>), blended by addition (draw mode
/// 0xE1000220), linked at the projected depth / 4. Slot 70's converging sparks draw one each.
/// </summary>
public sealed record TaskScreenDisc(short X, short Y, short Z, short Radius, ScreenColor Centre, ScreenColor Rim) : TaskDraw;

/// <summary>
/// A glowing disc a slot's task handler draws at a point of the field (whole field units, before projection). The
/// retail handler projects the point with the camera's transform and, when the projected point (sx, sy) lies within
/// -64..384 by -64..288, draws with additive blending (draw mode 0xE1000220) twelve sectors of 30° from angle 0
/// counter-clockwise on screen: an inner gouraud quad from the centre (255, 255, 0) to dark red (128, 0, 0) at radius
/// r = (24576 / depth) * 3 / 4, and an outer one from dark red at r to black at R = 24576 / depth (integer divisions
/// toward zero; each corner at (sx + cos(a) * radius / 4096, sy - sin(a) * radius / 4096) with a = sector * 4096 / 12),
/// all in the ordering-table entry depth / 4. The field scene owns the projection, so it draws this from the point.
/// </summary>
public sealed record FieldGlow(int X, int Y, int Z) : TaskDraw;

/// <summary>
/// One puff of smoke or dust a task handler draws this frame: centred on the field point (X, Y, Z) in whole field units
/// (before projection), in <paramref name="Colour"/>. The retail handlers project the point with the camera's transform
/// and draw a semi-transparent textured quad (primitive 0x2E, texture page 47, colour table 0x7A83, texture rectangle
/// (0, 72)–(32, 104)) of width and height <paramref name="Size"/> / Z plus 0 or 1 at random (0xC000 for the dust trail
/// and slot 23's burst, 0x10000 for slot 70's shell), centred on the projected point, where Z is the game's depth
/// register (four times the field depth, <see cref="Wol.Games.Wild2.Runtime.Field.FieldCameraRig.DepthRegisterScale"/>).
/// Slot 70's dust trail colours it (3v / 128, v / 64, v / 64) for v = 4096 - life; slot 23's burst (128 - 4 age) grey. The
/// field scene owns the projection and the texture page, so it draws this from the point.
/// </summary>
public sealed record TaskDustPuff(int X, int Y, int Z, ScreenColor Colour, int Size = 0xC000) : TaskDraw;

/// <summary>
/// A chain of sprites a task handler draws at a point of the field this frame: the anchor in script units (the scene
/// projects it with the field camera), the ordering-table layer (the routine links into entry 2045 - layer), the
/// colour the textures are modulated by, and the parts in chain order. Each part is put at the head of the layer's
/// list, so within a layer the last linked draws first.
/// </summary>
public sealed record TaskActorSprite(int X, int Y, int Z, int Layer, ScreenColor Colour, SpritePart[] Parts) : TaskDraw;

/// <summary>
/// One sprite of a chain (a 28-byte descriptor in the slot's data): its offset from the anchor and size in screen
/// pixels (+4..+0x0A), the texture page and CLUT VRAM coordinates (+0x0C..+0x12) and the texture rectangle (the low
/// bytes of +0x14..+0x1A). The routine draws it as a flat textured quad (GP0 0x2C) with the page bits and CLUT word below.
/// </summary>
public readonly record struct SpritePart(short X, short Y, short Width, short Height, short PageX, short PageY, short ClutX, short ClutY,
    byte U, byte V, byte UWidth, byte VHeight)
{
    /// <summary>The draw-mode bits: 8-bit CLUT, blend rule 1, page x <c>(PageX &gt;&gt; 6) &amp; 15</c> and page y bit <c>(PageY &gt;&gt; 4) &amp; 0x10</c>.</summary>
    public ushort TexturePage => (ushort)(((ushort)PageY >> 4 & 0x10) | ((ushort)PageX >> 6 & 0xF) | 0xA0);
    /// <summary>The CLUT word: <c>(ClutX &gt;&gt; 4) | ClutY &lt;&lt; 6</c> (ClutX taken as signed 16 bits).</summary>
    public ushort Clut => (ushort)((ClutX >> 4) | (ClutY << 6));
}

/// <summary>
/// An object a task handler draws this frame: an instance of object resource <paramref name="Resource"/> (service-table
/// entry 0x50 creates it, entry 0x54 draws it with the field camera) at a point in script units, with its colour.
/// </summary>
public sealed record TaskObject(int Resource, short X, short Y, short Z, ScreenColor Colour) : TaskDraw;

// ---- model points ----------------------------------------------------------------------------------------------------

/// <summary>One corner of an <see cref="EffectMeshQuad"/>: a point in the effect's model space and its texture coordinates.</summary>
public readonly record struct EffectMeshCorner(short X, short Y, short Z, byte U, byte V);

/// <summary>
/// A textured quad of one of the five effect meshes a slot's task handler draws (handler 0x3e38d37db5d0bde0). The
/// retail handler loads the GTE with the effect's own rotation and translation (<paramref name="Rotation"/>, nine 4096ths
/// row by row, and <paramref name="Translation"/>: <see cref="FieldOverlay.EffectRotation"/> and
/// <see cref="FieldOverlay.EffectTranslation"/> as they were that frame), projects the four corners (RTPT on A, B, C and
/// RTPS on D) with the field's projection, adds <paramref name="OffsetX"/>, <paramref name="OffsetY"/> to each projected
/// screen point (16-bit) and draws a flat-shaded textured quad (POLY_FT4) with the colour, the GPU's raw texture page and
/// palette attributes, semi-transparency (the blend rule is bits 5–6 of the page) and raw texture (no colour
/// modulation) as given. It is linked at the head of ordering-table entry <paramref name="OrderingEntry"/>, so within an
/// entry the quad drawn last this frame lies under the earlier ones. The field scene owns the projection.
/// </summary>
public sealed record EffectMeshQuad(EffectMeshCorner A, EffectMeshCorner B, EffectMeshCorner C, EffectMeshCorner D,
    short[] Rotation, int[] Translation, short OffsetX, short OffsetY, ScreenColor Colour, ushort TexturePage, ushort Clut,
    bool SemiTransparent, bool RawTexture, int OrderingEntry) : TaskDraw;

// ---- screen pixels and video memory ----------------------------------------------------------------------------------

/// <summary>One corner of an <see cref="OverlayQuad"/>: screen position, texture coordinate and colour (0x80 neutral).</summary>
public readonly record struct OverlayVertex(short X, short Y, byte U, byte V, byte Red, byte Green, byte Blue);

/// <summary>
/// A textured four-cornered primitive a slot's task handler draws over the field: corners in the GPU's order (top
/// left, top right, bottom left, bottom right), <paramref name="TexturePage"/> and <paramref name="Clut"/> as the GPU's
/// raw 16-bit attributes (page x in 64-pixel units in bits 0–3, page y in bit 4, blend rule in bits 5–6, colour depth
/// in bits 7–8; palette x / 16 in bits 0–5 and y in bits 6–14), always semi-transparent. <paramref name="Gouraud"/>
/// is false when one colour (corner A's) modulates the whole primitive. The retail handlers link these into entry 1 of
/// the frame's ordering table, so they lie over the field.
/// </summary>
public sealed record OverlayQuad(OverlayVertex A, OverlayVertex B, OverlayVertex C, OverlayVertex D, ushort TexturePage, ushort Clut, bool Gouraud) : TaskDraw;

/// <summary>A corner of a <see cref="ScreenColourQuad"/>: a screen position of the 320 × 224 picture and its colour.</summary>
public readonly record struct ScreenVertex(short X, short Y, ScreenColor Colour);

/// <summary>
/// An untextured four-cornered primitive over the field in screen pixels of the 320 × 224 picture, corners in the GPU's
/// order (top left, top right, bottom left, bottom right), each in its colour (gouraud), blended by
/// <paramref name="Blend"/> (null: opaque). Slot 1's iris draws its rings so.
/// </summary>
public sealed record ScreenColourQuad(ScreenVertex A, ScreenVertex B, ScreenVertex C, ScreenVertex D, ScreenBlend? Blend) : TaskDraw;

/// <summary>
/// Screen quads a task handler draws round a point of the field this frame: the point in script units, which the field
/// scene projects with its camera, and the quads' corners in screen pixels relative to the projected point (they do not
/// scale with depth). Slot 70's sparkle starburst draws its rays and ring this way.
/// </summary>
public sealed record TaskAnchoredQuads(int X, int Y, int Z, ScreenColourQuad[] Quads) : TaskDraw;

/// <summary>
/// Textured screen quads a task handler draws round a point of the field this frame: the point in script units, which
/// the field scene projects, and each quad's corners in screen pixels relative to the projected point with their
/// texels (<see cref="OverlayQuad"/>: page, colour table, semi-transparent and modulated by the corners' colour). Slot
/// 72's drips draw this way.
/// </summary>
public sealed record TaskAnchoredSprites(int X, int Y, int Z, OverlayQuad[] Quads) : TaskDraw;

/// <summary>A field point of a <see cref="TaskTexturedFieldQuad"/> with its texel.</summary>
public readonly record struct TaskTexturedVertex(TaskPoint Point, byte U, byte V);

/// <summary>
/// A textured quadrilateral a task handler draws at four field points (vertex order as <see cref="TaskFieldQuad"/>),
/// flat-coloured <paramref name="Colour"/> modulating the texels of <paramref name="TexturePage"/> and
/// <paramref name="Clut"/>, semi-transparent by the page's blend (GP0 0x2E). Slot 72's floor grid draws 144.
/// </summary>
public sealed record TaskTexturedFieldQuad(TaskTexturedVertex V0, TaskTexturedVertex V1, TaskTexturedVertex V2, TaskTexturedVertex V3,
    ScreenColor Colour, ushort TexturePage, ushort Clut) : TaskDraw;

/// <summary>
/// An opaque gouraud quad (GP0 0x38) a handler links at the back of the ordering table (entry 1792), so the field is
/// drawn over it: the picture's backdrop, corners in the GPU's order over the 320 × 224 picture. Slot 25's sky draws
/// one.
/// </summary>
public sealed record ScreenBackdrop(ScreenVertex A, ScreenVertex B, ScreenVertex C, ScreenVertex D) : TaskDraw;

/// <summary>
/// An opaque textured quad (GP0 0x2C) a handler links at the back of the ordering table, so the field is drawn over it:
/// part of the picture's backdrop, corners in the GPU's order over the 320 × 224 picture with their texture
/// coordinates, the texture page and colour table as the GPU's raw attributes, and the corners' colours that modulate
/// the texels (128 neutral; a flat quad gives all four A's). Slot 24's night sky draws four; the world map's sky draws
/// its cells so (FieldHost.WorldMap.cs).
/// </summary>
public sealed record ScreenTexturedBackdrop(OverlayVertex A, OverlayVertex B, OverlayVertex C, OverlayVertex D, ushort TexturePage, ushort Clut) : TaskDraw;

/// <summary>
/// A colour-table edit a handler makes in video memory (it stores the rectangle, changes it and loads it back), applied
/// by the field scene after the frame's tasks, before the frame is drawn. Slot 25's dissolve clears random colours so.
/// </summary>
public sealed record TaskClutEdit(ClutEdit Edit) : TaskDraw;

/// <summary>The kind of a <see cref="TaskPrimitive"/>.</summary>
public enum TaskPrimitiveKind : byte
{
    /// <summary>A flat rectangle at (X0, Y0) of size X1 × Y1.</summary>
    Rectangle,
    /// <summary>A flat one-pixel line from (X0, Y0) to (X1, Y1).</summary>
    Line,
}

/// <summary>
/// One flat 2D primitive a task handler draws over the field this frame, in screen pixels of the 320 × 224 field
/// picture, with its colour and semi-transparency rule (null: opaque).
/// </summary>
public sealed record TaskPrimitive(TaskPrimitiveKind Kind, short X0, short Y0, short X1, short Y1, ScreenColor Colour, ScreenBlend? Blend) : TaskDraw;

/// <summary>
/// The displayed field picture copied into video memory: the 320 × 224 rectangle at VRAM (0, <paramref name="SourceY"/>)
/// (the frame buffer on show) moves to (<paramref name="ToX"/>, <paramref name="ToY"/>), and the handler waits for the
/// GPU, so the copy is complete before anything of this frame is drawn. The retail handler calls the executable's
/// image move (service-table entry 0xA4) and then its draw sync (entry 0x40).
/// </summary>
public sealed record PictureCopy(short SourceY, short ToX, short ToY) : TaskDraw;

/// <summary>One line of a <see cref="RipplePicture"/>: where it lies on the picture and the texel row and pages it samples.</summary>
public readonly record struct RippleLine(short X, short Y, byte Row, short PageA, short PageB);

/// <summary>
/// Slot 1's ripple: the picture copy drawn back as 28 bands, band i a pair of opaque textured quads (GP0 0x2C, colour
/// 128, 128, 128) between line i and line i + 1: one from (X, Y) 255 pixels wide sampling texels 0..255 of texture page
/// <see cref="RippleLine.PageA"/>, one from X + 255 to X + 320 sampling 0..64 of <see cref="RippleLine.PageB"/>, rows
/// <see cref="RippleLine.Row"/> to Row + 8. The handler links them, a draw-mode word 0xE1000000, an opaque 320 × 224
/// quad in <paramref name="Background"/> and a copy of the frame (320 × 224) to VRAM (<paramref name="CopyX"/>, 0) at the
/// head of one ordering-table entry, so the GPU copies the frame first, then fills the background and draws the bands
/// over it. Screen pixels of the 320 × 224 picture.
/// </summary>
public sealed record RipplePicture(RippleLine[] Lines, ScreenColor Background, short CopyX) : TaskDraw;

/// <summary>
/// A picture held in video memory at (<paramref name="VramX"/>, <paramref name="VramY"/>) drawn back over the field
/// line by line: line n (0..223) is two opaque quads with raw texels of 15-bit direct colour, one 256 pixels wide from
/// texture page x <c>(VramX &gt;&gt; 6 &amp; 15) × 64</c> and one 64 wide from page <c>((VramX + 256) &gt;&gt; 6 &amp; 15) × 64</c>,
/// both at page y <c>VramY &amp; 256</c> and texel row n, placed at x <c>Offsets[n]</c> and <c>Offsets[n] + 256</c> and
/// y n of the picture. Under them (linked after them into the same ordering-table entry 1, so drawn first) is a black
/// opaque 320 × 224 rectangle. The retail handler adds the draw environment's offset (the block at service-table entry
/// 0x68, +0x08 and +0x0A) to every position; here positions are in picture pixels.
/// </summary>
public sealed record ShiftedPicture(short VramX, short VramY, sbyte[] Offsets) : TaskDraw
{
    public const int Lines = 224;
}
