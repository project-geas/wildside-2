// SPDX-License-Identifier: AGPL-3.0-only
// The room's depth picture, read by the canvas. The room's depth pass writes in each pixel of the picture the nearest
// opaque texel's camera distance d (field units) as 1 - d / range, its 8-bit steps in red and the remainder in green,
// and 0 where the room has nothing. The picture is a viewport's texture: its bytes are the sRGB encoding of what the
// depth pass wrote, and a canvas sampler does not decode that, so the reader decodes it here. (The depth pass writes
// the value as it is; the encoding is the render target's own.)
//
// The reader gives the room's distance at a picture point, in field units: how far the room's nearest surface there
// is from the camera. Zero where the room has nothing, which hides nothing.

float depth_srgb_to_linear(float c)
{
	return c <= 0.04045 ? c / 12.92 : pow((c + 0.055) / 1.055, 2.4);
}

float room_depth_distance(sampler2D picture, vec2 uv, float range)
{
	vec4 d = texture(picture, uv);
	float near = (depth_srgb_to_linear(d.r) * 255.0 + depth_srgb_to_linear(d.g)) / 255.0;
	return (1.0 - near) * range;
}
