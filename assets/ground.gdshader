shader_type spatial;
uniform sampler2D noise : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D bumps : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D blood : hint_default_black, repeat_disable, filter_linear; // red: troopers, green: bugs, blue: Slingers
varying vec3 world;
varying vec3 up;

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	up = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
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
	vec3 much = texture(blood, (p + tear * 0.7 + tear2 * 0.22 + 180.0) / 360.0).rgb;
	float grit = texture(noise, p * 2.3).r * 0.5 + texture(noise, p * 7.1).r * 0.5;
	vec3 spill = smoothstep(0.4, 0.45, much * 1.25 + (grit - 0.5) * 1.5 * smoothstep(0.03, 0.25, much) + 0.06);
	spill = max(spill, smoothstep(0.02, 0.2, much) * smoothstep(0.6, 0.65, texture(noise, p * 11.0).r));
	vec3 thick = smoothstep(0.3, 0.85, much + (grit - 0.5) * 0.4);
	ALBEDO = mix(ALBEDO, mix(vec3(0.17, 0.075, 0.01), vec3(0.045, 0.019, 0.004), thick.g), spill.g * 0.94);
	ALBEDO = mix(ALBEDO, mix(vec3(0.24, 0.4, 0.03), vec3(0.09, 0.19, 0.012), thick.b), spill.b * 0.94);
	ALBEDO = mix(ALBEDO, mix(vec3(0.19, 0.006, 0.004), vec3(0.06, 0.002, 0.002), thick.r), spill.r * 0.96);
	float any = max(spill.r, max(spill.g, spill.b));
	wet = max(wet, any);
	ROUGHNESS = mix(ROUGHNESS, mix(0.42, 0.26, max(thick.r, max(thick.g, thick.b))), any);
	vec3 a = texture(bumps, p * 0.35).xyz, b = texture(bumps, p * 0.05).xyz;
	NORMAL_MAP = mix(a, b, 0.45);
	NORMAL_MAP_DEPTH = mix(1.3, 0.5, wet);
}
