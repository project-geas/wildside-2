// SPDX-License-Identifier: AGPL-3.0-only
// The PlayStation GPU's texel fetch, the one shader copy of it (FieldVram.Texel is the CPU one): video memory is one
// 1024x512 texture of halfwords (low byte in red, high byte in green). A texel is read from a texture page at
// (page x, page y) in halfwords; 4- and 8-bit texels are indices into the colour table at (clut x, clut y). u and v
// wrap at 256. The halfword 0 is transparent and bit 15 marks a texel a semi-transparent primitive blends.
// Included by FieldRoom.gdshaderinc (the room) and TaskDraw.gdshaderinc (the task draws).

uniform sampler2D vram : filter_nearest, repeat_disable;

uint vram_halfword(int x, int y)
{
	vec2 t = texelFetch(vram, ivec2(clamp(x, 0, 1023), clamp(y, 0, 511)), 0).rg;
	return uint(round(t.r * 255.0)) | (uint(round(t.g * 255.0)) << 8u);
}

// depth: 0 4-bit, 1 8-bit, 2 15-bit direct.
uint vram_texel(ivec2 page_origin, ivec2 clut_origin, int depth, ivec2 uv)
{
	uv &= ivec2(255);
	int py = page_origin.y + uv.y;
	if (depth == 0)
	{
		uint index = (vram_halfword(page_origin.x + uv.x / 4, py) >> uint((uv.x & 3) * 4)) & 15u;
		return vram_halfword(clut_origin.x + int(index), clut_origin.y);
	}
	if (depth == 1)
	{
		uint index = (vram_halfword(page_origin.x + uv.x / 2, py) >> uint((uv.x & 1) * 8)) & 255u;
		return vram_halfword(clut_origin.x + int(index), clut_origin.y);
	}
	return vram_halfword(page_origin.x + uv.x, py);
}

// A texel's 15-bit colour as 0..1 per channel.
vec3 vram_rgb(uint texel)
{
	return vec3(float(texel & 31u), float((texel >> 5u) & 31u), float((texel >> 10u) & 31u)) / 31.0;
}

// The PlayStation's magnification (the GTE's texpage command 0xA0, its bit 0): the GPU reads the four
// texels round the point and mixes them by the fraction of the way into the texel it is. The field's
// ground is drawn this way: the footage's cobbles are a smooth gradient and not the flat two by two
// blocks a nearest fetch gives (the town of Meria's street at 5680.3 s of the longplay).
vec3 vram_magnified(ivec2 page_origin, ivec2 clut_origin, int depth, vec2 uv)
{
	vec2 base = floor(uv);
	vec2 frac = uv - base;
	ivec2 p = ivec2(base);
	uint t00 = vram_texel(page_origin, clut_origin, depth, p);
	uint t10 = vram_texel(page_origin, clut_origin, depth, p + ivec2(1, 0));
	uint t01 = vram_texel(page_origin, clut_origin, depth, p + ivec2(0, 1));
	uint t11 = vram_texel(page_origin, clut_origin, depth, p + ivec2(1, 1));
	// A texel of zero is transparent and takes no part in the mix.
	float w00 = t00 == 0u ? 0.0 : 1.0;
	float w10 = t10 == 0u ? 0.0 : 1.0;
	float w01 = t01 == 0u ? 0.0 : 1.0;
	float w11 = t11 == 0u ? 0.0 : 1.0;
	float sum = w00 * (1.0 - frac.x) * (1.0 - frac.y) + w10 * frac.x * (1.0 - frac.y)
		+ w01 * (1.0 - frac.x) * frac.y + w11 * frac.x * frac.y;
	if (sum <= 0.0) return vec3(0.0);
	vec3 c00 = vram_rgb(t00) * w00;
	vec3 c10 = vram_rgb(t10) * w10;
	vec3 c01 = vram_rgb(t01) * w01;
	vec3 c11 = vram_rgb(t11) * w11;
	return (c00 * (1.0 - frac.x) * (1.0 - frac.y) + c10 * frac.x * (1.0 - frac.y)
		+ c01 * (1.0 - frac.x) * frac.y + c11 * frac.x * frac.y) / sum;
}
