shader_type spatial;
uniform sampler2D noise : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D bumps : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D fresh : hint_default_black, repeat_disable, filter_linear; // the same channels, but this one fades: how much bug blood still glows
uniform sampler2D blood : hint_default_black, repeat_disable, filter_linear; // red: troopers, green: bugs, blue: Slingers
uniform int gore = 2; // 0: no blood at all, 1: flat, 2: all of it
varying vec3 world;
varying vec3 up;

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	up = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

// How thick the goo lies (x: bugs, y: Slingers). The map is blurred by a hand's width, so drops run together into round puddles.
vec2 goo_at(vec2 p) {
	vec2 q = (p + (vec2(texture(noise, p * 0.11).r, texture(noise, p * 0.11 + 0.43).r) - 0.5) * 1.6 + 180.0) / 360.0; const float w = 0.22 / 360.0;
	vec2 h = texture(blood, q).gb * 0.28 + (texture(blood, q + vec2(w, 0.4 * w)).gb + texture(blood, q + vec2(-0.4 * w, w)).gb + texture(blood, q + vec2(-w, -0.4 * w)).gb + texture(blood, q + vec2(0.4 * w, -w)).gb) * 0.18;
	return h + (texture(noise, p * 0.17 + 0.2).r - 0.5) * 0.55 * smoothstep(0.0, 0.2, h);
}

void fragment() {
	vec2 p = world.xz;
	float broad = texture(noise, p * 0.008).r, mid = texture(noise, p * 0.06 + 0.3).r, fine = texture(noise, p * 0.4).r;
	float steep = smoothstep(0.9, 0.72, up.y);
	vec3 soil = mix(vec3(0.05, 0.05, 0.052), vec3(0.17, 0.145, 0.115), smoothstep(0.3, 0.7, mid * 0.6 + broad * 0.4));
	vec3 lichen = mix(vec3(0.04, 0.085, 0.085), vec3(0.12, 0.17, 0.15), fine);
	vec3 stone = mix(vec3(0.05, 0.052, 0.06), vec3(0.14, 0.135, 0.14), fine);
	float moss = smoothstep(0.5, 0.62, broad * 0.65 + fine * 0.35);
	ALBEDO = mix(mix(soil, lichen, moss * 0.8), stone, steep) * mix(0.65, 1.2, fine);
	float wet = smoothstep(0.42, 0.3, broad * 0.6 + mid * 0.4) * (1.0 - steep);
	// earth thrown up by a blast is dark and crumbly
	float dug = clamp(COLOR.r, 0.0, 1.0);
	ALBEDO = mix(ALBEDO, mix(vec3(0.028, 0.022, 0.019), vec3(0.095, 0.068, 0.05), fine), smoothstep(0.15, 0.75, dug + (fine - 0.5) * 0.5));
	wet *= 1.0 - dug;
	ALBEDO *= 1.0 - wet * 0.4;
	ROUGHNESS = mix(mix(0.95, 0.75, fine), 0.28, wet);
	// blood: the map says how much, about 9 cm to the pixel. The noise tears the edge and turns thin spray into fine droplets.
	vec2 tear = vec2(texture(noise, p * 0.9).r, texture(noise, p * 0.9 + 0.37).r) - 0.5, tear2 = vec2(texture(noise, p * 3.7).r, texture(noise, p * 3.7 + 0.61).r) - 0.5;
	vec3 much = texture(blood, (p + tear * 0.7 + tear2 * 0.22 + 180.0) / 360.0).rgb * (gore > 0 ? 1.0 : 0.0);
	float grit = texture(noise, p * 2.3).r * 0.5 + texture(noise, p * 7.1).r * 0.5;
	vec3 spill = smoothstep(0.4, 0.45, much * 1.25 + (grit - 0.5) * 1.5 * smoothstep(0.03, 0.25, much) + 0.06);
	spill = max(spill, smoothstep(0.02, 0.2, much) * smoothstep(0.6, 0.65, texture(noise, p * 11.0).r));
	spill.gb = vec2(0.0); // see below
	vec3 thick = smoothstep(0.3, 0.85, much + (grit - 0.5) * 0.4);
	ALBEDO = mix(ALBEDO, mix(vec3(0.19, 0.006, 0.004), vec3(0.06, 0.002, 0.002), thick.r), spill.r * 0.96);
	float any = spill.r;
	wet = max(wet, any);
	ROUGHNESS = mix(ROUGHNESS, mix(0.42, 0.26, thick.r), any);
	vec3 a = texture(bumps, p * 0.35).xyz, b = texture(bumps, p * 0.05).xyz;
	NORMAL_MAP = mix(a, b, 0.45);
	NORMAL_MAP_DEPTH = mix(1.3, 0.5, wet);
	// bug blood is goo: smooth puddles with a round edge, nearly black and wet, bubbles in them, and light from inside until they dry
	if (gore == 1) {
		vec2 flat_ = texture(blood, (p + tear * 0.5 + 180.0) / 360.0).gb, left = texture(fresh, (p + 180.0) / 360.0).gb; float green = step(flat_.x, flat_.y), cover = smoothstep(0.3, 0.36, max(flat_.x, flat_.y));
		ALBEDO = mix(ALBEDO, mix(vec3(0.004, 0.045, 0.038), vec3(0.04, 0.075, 0.006), green), cover * 0.92); ROUGHNESS = mix(ROUGHNESS, 0.22, cover); EMISSION = mix(vec3(0.015, 0.85, 0.6), vec3(0.5, 0.9, 0.03), green) * cover * (0.012 + max(left.x, left.y) * 0.3);
	}
	vec2 h = gore > 1 ? goo_at(p) : vec2(0.0); float top = max(h.x, h.y);
	if (top > 0.2) {
		const float e = 0.07; float edge = 0.34;
		float right = max(goo_at(p + vec2(e, 0.0)).x, goo_at(p + vec2(e, 0.0)).y), below = max(goo_at(p + vec2(0.0, e)).x, goo_at(p + vec2(0.0, e)).y);
		float cover = smoothstep(edge, edge + 0.03, top), deep = smoothstep(edge, 0.85, top), rim = 1.0 - smoothstep(edge, edge + 0.22, top), green = smoothstep(-0.08, 0.08, h.y - h.x);
		vec2 slope = vec2(top - right, top - below) / e * mix(0.12, 0.42, rim);
		// slow swell of the surface
		vec2 s = p * 0.07 + TIME * 0.0015; float n = texture(noise, s).r; slope += vec2(n - texture(noise, s + vec2(0.012, 0.0)).r, n - texture(noise, s + vec2(0.0, 0.012)).r) * 0.9;
		// bubbles: one in some of the cells of a grid, each growing until it bursts
		vec2 cell = floor(p * 2.6), in_cell = fract(p * 2.6) - 0.5; vec4 dice = fract(sin(vec4(dot(cell, vec2(12.99, 78.23)), dot(cell, vec2(39.35, 11.14)), dot(cell, vec2(73.16, 52.24)), dot(cell, vec2(9.71, 45.33)))) * 43758.5);
		float life = fract(TIME * (0.04 + dice.w * 0.06) + dice.z), size = (0.08 + 0.16 * dice.x) * smoothstep(0.0, 0.7, life) * step(0.62, dice.y) * step(0.12, deep); vec2 off = in_cell - (dice.zw - 0.5) * 0.4; float r = length(off), bubble = size > 0.02 ? smoothstep(size, size * 0.9, r) : 0.0;
		slope = mix(slope, off / max(size, 0.02) * 1.5, bubble);
		ALBEDO = mix(ALBEDO, mix(mix(vec3(0.008, 0.075, 0.062), vec3(0.002, 0.016, 0.016), deep), mix(vec3(0.07, 0.13, 0.01), vec3(0.018, 0.035, 0.003), deep), green), cover * mix(0.8, 0.98, deep));
		NORMAL_MAP = mix(NORMAL_MAP, normalize(vec3(slope.x, -slope.y, 1.0)) * 0.5 + 0.5, cover); NORMAL_MAP_DEPTH = mix(NORMAL_MAP_DEPTH, 1.0, cover);
		ROUGHNESS = mix(ROUGHNESS, 0.13, cover); SPECULAR = mix(0.5, 0.7, cover);
		vec2 left = texture(fresh, (p + 180.0) / 360.0).gb; float alive = max(left.x, left.y); alive *= alive;
		float clots = smoothstep(0.48, 0.72, texture(noise, p * 0.13 + (n - 0.5) * 0.12 + TIME * 0.001).r), beat = 0.8 + 0.2 * sin(TIME * 1.6 + broad * 60.0);
		EMISSION = mix(vec3(0.015, 0.85, 0.6), vec3(0.5, 0.9, 0.03), green) * cover * (0.012 + alive * beat * (0.05 + clots * deep * 1.7 + rim * 0.2 + bubble * 0.25));
	}
}
