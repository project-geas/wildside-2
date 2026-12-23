// SPDX-License-Identifier: AGPL-3.0-only
// The body of the field room's shaders (FieldRoomView.cs adds shader_type, render_mode and BLEND_PASS / BLEND_MODE).
// Textures are sampled the way the PlayStation GPU does (Vram.gdshaderinc): each fragment reads its texel from the
// primitive's texture page and colour table, treats the halfword 0 as transparent and modulates the texel by
// the vertex colour (128 is 1.0). Bit 15 of the texel chooses, for semi-transparent primitives, whether that texel is
// blended (BLEND_PASS) or drawn opaque (the opaque pass).
//
// Every colour is finally the framebuffer's: the PlayStation draws into 15 bits a channel (five a colour), so the
// colour is floored to that grid before it is shown, as the retail's rooms are drawn there.

#include "res://runtime/field/Vram.gdshaderinc"

varying flat vec4 page;  // texture page x, y; colour table x, y (VRAM halfwords)
varying flat vec4 kind;  // x: texel depth (0, 1, 2), or -1 when untextured; y: 1 when semi-transparent
	// z: the texture page's magnification bit (the GTE's texpage command 0xA0)

// The GTE's depth cueing (the retail's room mesh's polygon draw, 0x8003A00C, runs the GTE's command
// 0x4A280030 after the RTPS): the vertex's colour is mixed toward the far colour by the depth, past
// the field's cueing start (StageMap.DepthCueingStart). The far colour the field's setup zeroes
// (0x80037FD4 and 0x80037FD8), so the cueing mixes toward black.

void vertex()
{
	page = CUSTOM0;
	kind = CUSTOM1.xyzw;
}

vec3 linear_of(vec3 c)
{
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), c));
}

void fragment()
{
	vec3 colour = COLOR.rgb;
	bool blended = kind.y > 0.5;
	if (kind.x >= 0.0)
	{
		uint texel = vram_texel(ivec2(page.xy), ivec2(page.zw), int(round(kind.x)), ivec2(floor(UV)));
		if (texel == 0u) discard;
		// Only texels with bit 15 set are semi-transparent; the rest of a semi-transparent primitive is opaque.
		blended = blended && (texel & 0x8000u) != 0u;
		// The texture page's magnification bit (the GTE's texpage command 0xA0): the GPU then mixes the four texels
		// round the point, and the field's ground is drawn that way -- the footage's cobbles are a smooth gradient
		// and not the flat two by two blocks a nearest fetch gives (the town of Meria's street at 5680.3 s).
		if (kind.z > 0.5)
			colour = min(vram_magnified(ivec2(page.xy), ivec2(page.zw), int(round(kind.x)), UV) * COLOR.rgb * (255.0 / 128.0), vec3(1.0));
		else
			colour = min(vram_rgb(texel) * COLOR.rgb * (255.0 / 128.0), vec3(1.0));
	}
#ifdef DEPTH_PASS
	// The depth pass (FieldRoomView.Depth): opaque texels only; 1 - d / range in two 8-bit steps. The picture is
	// sampled by the canvas (an sRGB texture, so the sampler decodes it), hence the value is written as it is: what
	// the sampler reads is the encoding itself.
	if (blended) discard;
	float d = clamp(1.0 - (-VERTEX.z / DEPTH_UNIT) / DEPTH_RANGE, 0.0, 1.0) * 255.0;
	ALBEDO = vec3(floor(d) / 255.0, fract(d), 0.0);
#elif defined(BLEND_PASS)
	if (!blended) discard;
#if BLEND_MODE == 0
	ALPHA = 0.5;
#elif BLEND_MODE == 2
	ALPHA = clamp(max(colour.r, max(colour.g, colour.b)) * 1.75, 0.0, 0.92);
	colour = vec3(0.0);
#else
	ALPHA = 1.0;
#endif
#if BLEND_MODE == 3
	colour *= 0.25;
#endif
#else
	if (blended) discard;
#endif
#ifndef DEPTH_PASS
	// The framebuffer holds five bits a channel: the colour the retail draws is floored to that grid.
	colour = floor(colour * 31.0) / 31.0;
	ALBEDO = linear_of(colour);
#endif
}
