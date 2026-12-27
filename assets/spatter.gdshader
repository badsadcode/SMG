shader_type spatial;
render_mode cull_disabled, depth_prepass_alpha;
// One flying sheet of blood: a card along its flight that faces the camera and tears into strings as it ages.
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;
uniform vec3 ink : source_color;
uniform float glow = 0.0;
varying float age;
varying vec2 pick;

void vertex() {
	vec3 along = MODEL_MATRIX[1].xyz; float size = max(length(along), 0.0001); along /= size;
	vec3 at = MODEL_MATRIX[3].xyz, eye = normalize(CAMERA_POSITION_WORLD - at), side = normalize(cross(along, eye) + vec3(0.00001));
	age = INSTANCE_CUSTOM.y;
	float stretch = 1.0 + age * 1.3;
	vec3 w = at + (side * VERTEX.x * (1.0 - age * 0.35) + along * VERTEX.y * stretch) * size;
	VERTEX = (VIEW_MATRIX * vec4(w, 1.0)).xyz; NORMAL = normalize((VIEW_MATRIX * vec4(eye, 0.0)).xyz);
	POSITION = PROJECTION_MATRIX * vec4(VERTEX, 1.0);
	pick = fract(vec2(float(INSTANCE_ID) * 0.6180, float(INSTANCE_ID) * 0.7549));
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	vec2 bend = (texture(noise, UV * 0.22 + pick).rg - 0.5) * 0.9;
	float strings = texture(noise, vec2(UV.x * 0.62, UV.y * 0.1) + pick.yx + bend * 0.16).r, holes = texture(noise, UV * 0.55 + pick).r;
	float shape = 1.0 - smoothstep(0.25, 1.0, length(vec2(p.x + bend.x * 1.2, p.y * 0.95)));
	float body = shape * 1.05 + (strings - 0.5) * 2.4 + (holes - 0.5) * 1.1 - 0.42 - age * 0.75;
	float a = smoothstep(0.0, 0.07, body) * step(0.02, shape);
	if (a < 0.05) discard;
	float thick = smoothstep(0.0, 0.7, body);
	ALBEDO = mix(ink, ink * 0.28, thick); ROUGHNESS = mix(0.16, 0.06, step(0.01, glow)); SPECULAR = 0.6; EMISSION = ink * glow * mix(1.5, 0.75, thick);
	NORMAL = normalize(NORMAL + vec3(dFdx(body), dFdy(body), 0.0) * 5.0 * vec3(-1.0, 1.0, 0.0));
	ALPHA = a * mix(0.8, 1.0, thick);
}
