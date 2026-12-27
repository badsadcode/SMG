shader_type spatial;
render_mode unshaded, depth_draw_never, shadows_disabled, fog_disabled, world_vertex_coords, cull_disabled;
// Marks that lie on the ground: every corner is put on the height map, so slopes, craters and trenches don't swallow them.
// COLOR: a = strength. shape: 0 a ring, 1 an arrow along +Z, 2 a drop zone
uniform sampler2D heights : repeat_disable, filter_nearest;
uniform float half_size = 180.0;
uniform int shape = 0;
uniform float hold = 0.0; // how much of a drop zone is secured
uniform vec4 tint : source_color = vec4(1.0);
varying vec2 size;

float ground(vec2 p) {
	vec2 g = clamp(p + half_size, vec2(0.0), vec2(half_size * 2.0 - 0.001)); ivec2 i = ivec2(floor(g)); vec2 f = fract(g);
	float a = texelFetch(heights, i, 0).r, b = texelFetch(heights, i + ivec2(1, 0), 0).r, c = texelFetch(heights, i + ivec2(0, 1), 0).r, d = texelFetch(heights, i + ivec2(1, 1), 0).r;
	return max(mix(mix(a, b, f.x), mix(c, d, f.x), f.y), f.x + f.y < 1.0 ? a + (b - a) * f.x + (c - a) * f.y : d + (c - d) * (1.0 - f.x) + (b - d) * (1.0 - f.y));
}

void vertex() {
	VERTEX.y = ground(VERTEX.xz) + 0.07;
	// a little nearer to the eye than it is, so the ground between two corners doesn't cover it
	vec3 eye = CAMERA_POSITION_WORLD - VERTEX; VERTEX += normalize(eye) * min(0.25, length(eye) * 0.01);
	size = vec2(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[2].xyz));
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0; float a;
	if (shape == 0) { float r = length(p); a = smoothstep(0.74, 0.8, r) * smoothstep(1.0, 0.94, r) + smoothstep(0.8, 0.2, r) * 0.1; }
	else if (shape == 2) {
		// 11.55 metres from the middle to the edge of the sheet
		vec2 m = p * 11.55; float r = length(m), turn = atan(m.x, -m.y) / TAU + 0.5, line = smoothstep(0.24, 0.16, abs(r - 10.9)), track = smoothstep(0.34, 0.26, abs(r - 10.0));
		float dash = smoothstep(0.45, 0.5, abs(fract(turn * 36.0 + TIME * 0.05) - 0.5) * 2.0);
		vec2 q = abs(m); float bars = step(1.9, q.x) * step(q.x, 2.7) * step(q.y, 4.2) + step(q.x, 1.9) * step(q.y, 0.42); // an H, as for helicopters
		a = max(line * mix(dash, 1.0, step(0.999, hold)), track * step(turn, hold) * step(hold, 0.999)); a = max(a, bars * 0.22) + smoothstep(10.9, 4.0, r) * 0.035;
	}
	else {
		// in metres: across, and how far is left to the tip
		float x = abs(p.x) * size.x * 0.5, left = (1.0 - UV.y) * size.y, head = size.x * 0.75, wide = left < head ? left / head * size.x * 0.5 : size.x * 0.17;
		float inside = wide - x; if (left >= head) inside = min(inside, size.y - left); else inside = min(inside * 0.8, head - left + max(0.0, size.x * 0.17 - x) * 9.0);
		a = smoothstep(0.0, 0.08, inside) * (0.3 + 0.7 * smoothstep(0.3, 0.16, inside)) * smoothstep(0.0, 0.35, UV.y + 0.05);
		a *= 0.8 + 0.2 * sin((left * 1.6 + TIME * 6.0));
	}
	ALBEDO = COLOR.rgb * tint.rgb * 1.6; ALPHA = clamp(a, 0.0, 1.0) * COLOR.a * tint.a;
}
