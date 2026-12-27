shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never;
// The field of an energy barrier. power: 0..1 how healthy, hit: just struck
instance uniform float power = 1.0;
instance uniform float hit = 0.0;
varying vec3 at;
void vertex() { at = VERTEX; }
void fragment() {
	vec2 p = at.xy * 2.6; vec2 s = vec2(1.0, 1.732); vec2 a = mod(p, s) - s * 0.5, b = mod(p - s * 0.5, s) - s * 0.5; vec2 g = dot(a, a) < dot(b, b) ? a : b;
	float edge = max(abs(g.x), dot(abs(g), normalize(s))), cell = smoothstep(0.4, 0.5, edge); vec2 id = p - g;
	float shimmer = 0.5 + 0.5 * sin(TIME * 2.0 + id.x * 1.3 + id.y * 2.1), sweep = smoothstep(0.12, 0.0, abs(fract(at.y * 0.35 - TIME * 0.22) - 0.5));
	float rim = smoothstep(0.35, 0.0, UV.y) + smoothstep(0.75, 1.0, UV.y);
	float flicker = power > 0.35 ? 1.0 : step(0.3, fract(sin(floor(TIME * 18.0)) * 437.5));
	vec3 c = mix(vec3(1.0, 0.35, 0.12), vec3(0.2, 0.75, 1.0), smoothstep(0.1, 0.6, power));
	ALBEDO = c * (cell * (0.35 + shimmer * 0.35) + 0.05 + sweep * 0.18 + rim * 0.22 + hit * 0.9) * flicker * 1.3;
}
