shader_type spatial;
render_mode unshaded, depth_draw_never, shadows_disabled, fog_disabled;
void fragment() {
	float r = length(UV * 2.0 - 1.0);
	ALBEDO = COLOR.rgb * 1.6;
	ALPHA = smoothstep(0.74, 0.8, r) * smoothstep(1.0, 0.94, r) + smoothstep(0.8, 0.2, r) * 0.1;
}
