shader_type spatial;
// CUSTOM0 = four bones, CUSTOM1 = their weights. INSTANCE_CUSTOM: x = row of the pose, y = row of the last clip, z = how much of that is left, w = just hit
// COLOR (per soldier): rgb = tint, a = 1 - blood on the armour
uniform sampler2D poses : filter_nearest, repeat_disable;
uniform sampler2D colour : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D bumps : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D surface : filter_linear_mipmap_anisotropic;
uniform sampler2D light : source_color, hint_default_black, filter_linear_mipmap;
varying vec3 spot;
varying float hit;

void add(bool flat_out, vec4 who, vec4 how, float row, float share, inout vec4 a, inout vec4 b, inout vec4 c) {
	int r = int(row); float next = flat_out ? 0.0 : fract(row);
	for (int i = 0; i < 4; i++) {
		if (how[i] < 0.004) continue;
		int x = int(who[i] + 0.5) * 3; float w0 = how[i] * share * (1.0 - next), w1 = how[i] * share * next;
		a += texelFetch(poses, ivec2(x, r), 0) * w0; b += texelFetch(poses, ivec2(x + 1, r), 0) * w0; c += texelFetch(poses, ivec2(x + 2, r), 0) * w0;
		if (w1 > 0.0) { a += texelFetch(poses, ivec2(x, r + 1), 0) * w1; b += texelFetch(poses, ivec2(x + 1, r + 1), 0) * w1; c += texelFetch(poses, ivec2(x + 2, r + 1), 0) * w1; }
	}
}

void vertex() {
	float flip = dot(cross(NORMAL, TANGENT), BINORMAL) < 0.0 ? -1.0 : 1.0; vec4 a = vec4(0.0), b = vec4(0.0), c = vec4(0.0); float old = INSTANCE_CUSTOM.z * INSTANCE_CUSTOM.z;
	spot = VERTEX;
	add(IN_SHADOW_PASS, CUSTOM0, CUSTOM1, INSTANCE_CUSTOM.x, 1.0 - old, a, b, c);
	if (old > 0.001) add(IN_SHADOW_PASS, CUSTOM0, CUSTOM1, INSTANCE_CUSTOM.y, old, a, b, c);
	vec4 p = vec4(VERTEX, 1.0); VERTEX = vec3(dot(a, p), dot(b, p), dot(c, p));
	NORMAL = normalize(vec3(dot(a.xyz, NORMAL), dot(b.xyz, NORMAL), dot(c.xyz, NORMAL)));
	TANGENT = normalize(vec3(dot(a.xyz, TANGENT), dot(b.xyz, TANGENT), dot(c.xyz, TANGENT)));
	BINORMAL = cross(NORMAL, TANGENT) * flip;
	hit = INSTANCE_CUSTOM.w;
}

float grain(vec3 p) {
	vec3 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	vec4 h = fract(sin(vec4(0.0, 157.0, 113.0, 270.0) + dot(i, vec3(1.0, 157.0, 113.0))) * 43758.5453), g = fract(sin(vec4(1.0, 158.0, 114.0, 271.0) + dot(i, vec3(1.0, 157.0, 113.0))) * 43758.5453), m = mix(h, g, f.x);
	return mix(mix(m.x, m.y, f.y), mix(m.z, m.w, f.y), f.z);
}

void fragment() {
	vec3 c = texture(colour, UV).rgb * COLOR.rgb, s = texture(surface, UV).rgb;
	float spill = grain(spot * 7.0) * 0.6 + grain(spot * 19.0) * 0.4, blood = smoothstep(0.0, 0.05, (1.0 - COLOR.a) * 0.75 - spill);
	c = mix(c, vec3(0.16, 0.006, 0.004), blood * 0.92);
	c = mix(c, vec3(0.1, 0.075, 0.055), smoothstep(0.5, 0.0, spot.y) * 0.45); // dust on the boots
	ALBEDO = c; AO = s.r; ROUGHNESS = mix(s.g, 0.22, blood); METALLIC = s.b * (1.0 - blood);
	NORMAL_MAP = texture(bumps, UV).xyz;
	EMISSION = texture(light, UV).rgb * 1.6 + vec3(0.35, 0.03, 0.01) * hit * 0.35;
}
