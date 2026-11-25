// SPDX-License-Identifier: AGPL-3.0-only
// The body of the task draws' canvas shaders (FieldHost.TaskDrawLayer adds shader_type, render_mode and BLEND_PASS /
// BLEND_MODE). One material is one GPU primitive state: its texture page and colour table (source, in VRAM halfwords),
// its texel depth (0 4-bit, 1 8-bit, 2 15-bit; -1 untextured) and whether it is semi-transparent. The vertex colour is
// the primitive's (0..255 as 0..1); UV is the GPU's texel coordinate. Textured: the texel (Vram.gdshaderinc), 0
// transparent, times the colour / 128. Semi-transparent: untextured, every pixel is blended; textured, the texels with
// bit 15 (the others are opaque). The opaque pass draws what is not blended; a blend pass draws the blended pixels
// with rule BLEND_MODE: 0 (B + F) / 2, 1 B + F, 2 B - F, 3 B + F / 4. The 2D canvas holds the PlayStation's own
// colour values (no linear conversion), as its frame buffer does.

#include "res://runtime/field/Vram.gdshaderinc"

uniform ivec4 source;
uniform int depth = -1;
uniform bool semi_transparent;

void fragment()
{
	vec3 colour = COLOR.rgb;
	bool blended = semi_transparent;
	if (depth >= 0)
	{
		uint texel = vram_texel(source.xy, source.zw, depth, ivec2(floor(UV)));
		if (texel == 0u) discard;
		blended = blended && (texel & 0x8000u) != 0u;
		colour = min(vram_rgb(texel) * COLOR.rgb * (255.0 / 128.0), vec3(1.0));
	}
	float alpha = 1.0;
#ifdef BLEND_PASS
	if (!blended) discard;
#if BLEND_MODE == 0
	alpha = 0.5;
#endif
#if BLEND_MODE == 3
	colour *= 0.25;
#endif
#else
	if (blended) discard;
#endif
	COLOR = vec4(colour, alpha);
}
