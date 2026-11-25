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
