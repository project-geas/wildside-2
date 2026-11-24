// SPDX-License-Identifier: AGPL-3.0-only
// The body of the field room's shaders (FieldRoomView.cs adds shader_type, render_mode and BLEND_PASS / BLEND_MODE).
// Textures are sampled the way the PlayStation GPU does: the room's whole VRAM is one 1024x512 texture of halfwords
// (low byte in red, high byte in green), each fragment reads its texel from the primitive's texture page, looks 4- and
// 8-bit texels up in the primitive's colour table, treats the halfword 0 as transparent and modulates the texel by
// the vertex colour (128 is 1.0). Bit 15 of the texel chooses, for semi-transparent primitives, whether that texel is
// blended (BLEND_PASS) or drawn opaque (the opaque pass).

uniform sampler2D vram : filter_nearest, repeat_disable;

varying flat vec4 page;  // texture page x, y; colour table x, y (VRAM halfwords)
varying flat vec2 kind;  // x: texel depth (0, 1, 2), or -1 when untextured; y: 1 when semi-transparent

void vertex()
{
	page = CUSTOM0;
	kind = CUSTOM1.xy;
}

uint halfword(int x, int y)
{
	vec2 t = texelFetch(vram, ivec2(clamp(x, 0, 1023), clamp(y, 0, 511)), 0).rg;
	return uint(round(t.r * 255.0)) | (uint(round(t.g * 255.0)) << 8u);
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
		ivec2 uv = ivec2(floor(UV)) & ivec2(255);
		int px = int(page.x), py = int(page.y) + uv.y;
		uint texel;
		if (kind.x < 0.5)
		{
			uint index = (halfword(px + uv.x / 4, py) >> uint((uv.x & 3) * 4)) & 15u;
			texel = halfword(int(page.z) + int(index), int(page.w));
		}
		else if (kind.x < 1.5)
		{
			uint index = (halfword(px + uv.x / 2, py) >> uint((uv.x & 1) * 8)) & 255u;
			texel = halfword(int(page.z) + int(index), int(page.w));
		}
		else texel = halfword(px + uv.x, py);
		if (texel == 0u) discard;
		// Only texels with bit 15 set are semi-transparent; the rest of a semi-transparent primitive is opaque.
		blended = blended && (texel & 0x8000u) != 0u;
		vec3 rgb = vec3(float(texel & 31u), float((texel >> 5u) & 31u), float((texel >> 10u) & 31u)) / 31.0;
		colour = min(rgb * COLOR.rgb * (255.0 / 128.0), vec3(1.0));
	}
#ifdef BLEND_PASS
	if (!blended) discard;
#if BLEND_MODE == 0
	ALPHA = 0.5;
#else
	ALPHA = 1.0;
#endif
#if BLEND_MODE == 3
	colour *= 0.25;
#endif
#else
	if (blended) discard;
#endif
	ALBEDO = linear_of(colour);
}
