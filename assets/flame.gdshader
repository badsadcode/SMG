shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_premul_alpha, shadows_disabled, fog_disabled;
// One tongue of fire: a card along its flight that faces the camera. Hot parts add light, cool parts turn into smoke.
// INSTANCE_CUSTOM: x = age 0..1, y = a number of its own, z = 0 in flight, 1 rising from something that burns, w = brightness
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;
uniform sampler2D depth : hint_depth_texture, repeat_disable, filter_nearest;
varying vec4 me;

void vertex() {
	vec3 along = MODEL_MATRIX[1].xyz; float tall = max(length(along), 0.0001), wide = length(MODEL_MATRIX[0].xyz); along /= tall;
	vec3 at = MODEL_MATRIX[3].xyz, eye = normalize(CAMERA_POSITION_WORLD - at), side = normalize(cross(along, eye) + vec3(0.00001));
	// looked at from the end, a card along the flight would be a line: turn it into a round one
	vec3 up = normalize(cross(eye, side)); float end = abs(dot(along, eye)); along = normalize(mix(along, up, smoothstep(0.75, 0.97, end))); tall = mix(tall, wide, smoothstep(0.75, 0.97, end));
	vec3 w = at + side * VERTEX.x * wide + along * VERTEX.y * tall;
	VERTEX = (VIEW_MATRIX * vec4(w, 1.0)).xyz; POSITION = PROJECTION_MATRIX * vec4(VERTEX, 1.0); me = INSTANCE_CUSTOM;
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0; float rise = 1.0 - UV.y, t = TIME * mix(0.5, 1.15, me.z), id = me.y * 17.0;
	vec2 bend = (texture(noise, vec2(UV.x * 0.35 + id, UV.y * 0.35 + t * 0.6)).rg - 0.5);
	float body = texture(noise, vec2(UV.x * 0.5 + id, UV.y * 0.42 + t) + bend * 0.22).r * 0.62 + texture(noise, vec2(UV.x * 1.3 - id, UV.y * 1.05 + t * 1.7) + bend * 0.3).r * 0.38;
	p.x += bend.x * (0.5 + rise * me.z);
	float round_ = 1.0 - smoothstep(0.15, 1.0, length(p)), tongue = (1.0 - smoothstep(0.05, 0.85 - rise * 0.55, abs(p.x))) * smoothstep(0.0, 0.16, UV.y) * smoothstep(0.0, 0.14, rise);
	float shape = mix(round_, tongue, me.z), old = me.x;
	float hot = shape * 1.7 + (body - 0.5) * 2.3 - 0.45 - old * old * mix(1.25, 0.8, me.z);
	float a = smoothstep(0.0, 0.32, hot) * smoothstep(0.0, 0.1, shape);
	// soft where it meets the ground and whoever stands in it, and close to the eye
	float raw = texture(depth, SCREEN_UV).r; vec4 back = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, raw, 1.0); float behind = -back.z / back.w, here = -VERTEX.z;
	a *= smoothstep(0.0, 0.35, behind - here) * smoothstep(0.25, 0.75, here);
	float heat = clamp(hot * mix(1.0, 0.8, me.z) - old * 0.35, 0.0, 1.0);
	vec3 glow = mix(vec3(0.3, 0.022, 0.002), vec3(0.85, 0.17, 0.014), smoothstep(0.05, 0.5, heat)); glow = mix(glow, vec3(1.25, 0.52, 0.1), smoothstep(0.5, 1.0, heat));
	float smoke = smoothstep(0.55, 1.0, old) * (1.0 - me.z);
	ALBEDO = mix(glow * me.w, vec3(0.035, 0.03, 0.028), smoke) * a;
	ALPHA = a * mix(mix(0.72, 0.85, smoothstep(0.5, 0.0, heat)), 0.45, smoke);
}
