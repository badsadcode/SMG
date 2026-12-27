shader_type spatial;
render_mode cull_disabled;
// Vertex colour, UV.y = how much the wind moves this point, UV2 = (glow, roughness)
varying vec2 look;
void vertex() {
	vec3 root = MODEL_MATRIX[3].xyz;
	float gust = sin(TIME * 1.3 + root.x * 0.12 + root.z * 0.07) * 0.6 + sin(TIME * 3.1 + root.x * 0.7 + VERTEX.y * 1.5) * 0.25;
	VERTEX.xz += vec2(0.9, 0.35) * gust * UV.y * 0.16;
	look = UV2;
}
void fragment() {
	vec3 c = pow(COLOR.rgb, vec3(2.2));
	ALBEDO = c;
	ROUGHNESS = look.y;
	BACKLIGHT = c * 0.5;
	EMISSION = c * look.x;
}
