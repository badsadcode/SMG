shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
// The exhaust under an engine: brightest at the nozzle, gone at the tip.
void fragment() {
	float down = UV.y * 2.0, facing = abs(dot(normalize(NORMAL), VIEW)); // a cylinder's side uses the upper half of its picture
	float burn = pow(clamp(1.0 - down, 0.0, 1.0), 1.7) * smoothstep(0.0, 0.75, facing) * (0.82 + 0.18 * sin(down * 26.0 - TIME * 70.0));
	ALBEDO = mix(vec3(0.9, 0.25, 0.05), vec3(0.75, 0.75, 1.0), pow(clamp(1.0 - down, 0.0, 1.0), 3.0)) * burn * 1.5;
}
