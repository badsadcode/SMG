shader_type spatial;
// COLOR: r = still glowing, g = a different shade for every stone, b = broken open just now
uniform sampler2D noise : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D bumps : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
instance uniform vec3 home = vec3(0.0); // where a loose piece came from, so that its pattern stays the same
varying vec3 world;
varying vec3 out_way;

void vertex() { world = VERTEX + home; out_way = NORMAL; }

vec4 three(sampler2D t, float s, vec3 w) { return texture(t, world.zy * s) * w.x + texture(t, world.xz * s) * w.y + texture(t, world.xy * s) * w.z; }

void fragment() {
	vec3 w = pow(abs(normalize(out_way)), vec3(4.0)); w /= w.x + w.y + w.z;
	float fine = three(noise, 0.55, w).r, broad = three(noise, 0.07, w).r, streak = texture(noise, vec2((world.x + world.z) * 0.5, world.y * 0.03)).r;
	vec3 c = mix(vec3(0.17, 0.155, 0.135), vec3(0.4, 0.365, 0.31), fine * 0.6 + broad * 0.4) * mix(0.8, 1.12, COLOR.g);
	c *= mix(1.0, 0.76, smoothstep(0.42, 0.75, streak) * (1.0 - w.y));          // rain marks
	c = mix(c, vec3(0.07, 0.11, 0.1), smoothstep(0.52, 0.66, broad) * 0.65);  // the same lichen as on the ground
	c = mix(c, vec3(0.15, 0.125, 0.1), smoothstep(0.6, 0.95, out_way.y) * 0.6); // dust on top
	c = mix(c, mix(vec3(0.36, 0.33, 0.28), vec3(0.58, 0.54, 0.47), fine), COLOR.b * 0.85);
	ALBEDO = mix(c, vec3(0.12, 0.06, 0.2), COLOR.r);
	ROUGHNESS = mix(0.95, 0.72, fine);
	vec3 n = three(bumps, 0.4, w).xyz * 2.0 - 1.0;
	NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(n.x, 0.0, n.y, 0.0)).xyz * 0.45);
	float alive = 0.55 + 0.45 * sin(TIME * 0.7 + world.x * 0.35 + world.z * 0.2);
	EMISSION = vec3(0.42, 0.16, 1.0) * COLOR.r * mix(0.25, 1.5, alive);
}
