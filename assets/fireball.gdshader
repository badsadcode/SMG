shader_type spatial;
render_mode unshaded, cull_front, depth_test_disabled, depth_draw_never, blend_premul_alpha, fog_disabled, shadows_disabled;
// A fire that cools into smoke, marched through 3D noise inside a unit sphere. Drawn on a 2 x 2 x 2 box.
uniform sampler3D noise : repeat_enable, filter_linear;
uniform sampler2D depth_map : hint_depth_texture, filter_nearest;
uniform int steps = 30;
uniform vec3 sun = vec3(0.6, 0.4, 0.6);
instance uniform float age = 1.0; // 0..1 over its whole life
instance uniform float seed = 0.0;
varying vec3 local;
varying flat vec3 eye;
varying flat float size;

void vertex() {
	local = VERTEX;
	eye = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.0)).xyz;
	size = length(MODEL_MATRIX[0].xyz);
}

float thick(vec3 p, out float heat) {
	float grow = 1.0 - exp(-age * 16.0);
	vec3 q = p - vec3(0.0, -0.42 + age * 0.55, 0.0);
	q.y *= 1.0 + 0.35 * age;
	float r = mix(0.12, 0.6, grow) + age * 0.16, d = length(q);
	vec3 s = q * 0.62 + vec3(seed, seed * 0.37 - age * 0.35, 0.0);
	float n = texture(noise, s).r * 0.65 + texture(noise, s * 2.7 + 0.4).r * 0.35;
	float body = smoothstep(0.0, 0.2, r - d + (n - 0.62) * mix(0.55, 0.95, age));
	heat = clamp(((n - 0.5) * 3.4 + (1.0 - d / r) * 0.7 + 0.42) * exp(-age * 5.5) * 1.25 - 0.1, 0.0, 1.0); // the noise decides where soot shows through
	return body * (1.0 - smoothstep(0.4, 1.0, age)) * mix(1.0, 0.5, age);
}

void fragment() {
	vec3 dir = normalize(local - eye);
	float b = dot(eye, dir), h = b * b - dot(eye, eye) + 1.0;
	if (h <= 0.0) discard;
	h = sqrt(h);
	float depth = textureLod(depth_map, SCREEN_UV, 0.0).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	float near = max(0.0, -b - h), far = min(-b + h, length(v.xyz / v.w) / size);
	if (far <= near) discard;
	float step_size = (far - near) / float(steps);
	float t = near + step_size * fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))) + TIME * 7.0);
	vec3 light = vec3(0.0);
	float through = 1.0;
	for (int i = 0; i < steps; i++) {
		vec3 p = eye + dir * t;
		float heat, other, d = thick(p, heat);
		if (d > 0.01) {
			float shade = exp(-(thick(p + normalize(sun) * 0.14, other) + thick(p + normalize(sun) * 0.32, other)) * 1.5);
			vec3 smoke = mix(vec3(0.012, 0.013, 0.017), vec3(0.24, 0.185, 0.145), shade);
			vec3 fire = mix(vec3(1.0, 0.07, 0.005), mix(vec3(1.0, 0.3, 0.025), vec3(1.0, 0.68, 0.22), smoothstep(0.6, 1.0, heat)), smoothstep(0.1, 0.55, heat));
			float a = 1.0 - exp(-d * step_size * 13.0);
			light += through * a * (smoke * (1.0 - heat) + fire * heat * heat * mix(3.6, 11.0, exp(-age * 30.0)));
			through *= 1.0 - a;
			if (through < 0.02) break;
		}
		t += step_size;
	}
	ALBEDO = light;
	ALPHA = 1.0 - through;
}
