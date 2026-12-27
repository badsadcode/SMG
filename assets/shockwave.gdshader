shader_type spatial;
render_mode unshaded, depth_draw_never, cull_back, fog_disabled, shadows_disabled;
// Bends what is behind it, strongest at the rim of the sphere.
uniform sampler2D screen : hint_screen_texture, filter_linear_mipmap;
instance uniform float strength = 0.0;
void fragment() {
	float rim = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	float ring = smoothstep(0.25, 0.7, rim) * smoothstep(0.98, 0.7, rim); // fades out before the edge, or it looks like a bubble
	ALBEDO = textureLod(screen, SCREEN_UV - NORMAL.xy * ring * strength * 0.07, 0.0).rgb * (1.0 + ring * strength * 0.06);
	ALPHA = smoothstep(0.0, 0.5, ring) * smoothstep(0.0, 0.25, strength);
}
