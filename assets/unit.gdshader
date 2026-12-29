shader_type spatial;
// INSTANCE_CUSTOM: x = step phase, y = how fast it walks (0..1), z = just hit, w = 1 when dead, 2 when burnt, below 0 the place of a hit (BattleView.Wound)
uniform float stride = 0.3;
uniform float lift = 0.16;
uniform float shine = 0.0;
uniform float flap = 0.0; // wings
uniform float wound = 0.6; // how wide a hit shows, and how deep it dents
uniform float dent = 0.0;
uniform vec3 home = vec3(0.0); // where a loose limb was on the body
varying vec4 look;
varying vec3 spot;
varying float dead;

void vertex() {
	float t = INSTANCE_CUSTOM.x + UV.x, w = UV.y * INSTANCE_CUSTOM.y;
	dead = max(INSTANCE_CUSTOM.w, 0.0);
	float near = 0.0;
	if (INSTANCE_CUSTOM.w < 0.0) {
		float n = -INSTANCE_CUSTOM.w - 1.0;
		vec3 at = vec3(mod(n, 256.0), mod(floor(n / 256.0), 256.0), floor(n / 65536.0)) / 255.0 * 16.0 - 8.0;
		near = exp(-dot(VERTEX - at, VERTEX - at) / (wound * wound));
		VERTEX -= NORMAL * near * INSTANCE_CUSTOM.z * dent;
	}
	VERTEX.y += sin(t) * w * flap;
	VERTEX.z += sin(t) * w * stride;
	VERTEX.y += max(0.0, cos(t)) * w * lift + abs(sin(INSTANCE_CUSTOM.x)) * INSTANCE_CUSTOM.y * lift * 0.18;
	// legs of the dead curl up
	VERTEX.x *= 1.0 - 0.55 * UV.y * min(dead, 1.0) * shine;
	VERTEX.y *= 1.0 - 0.4 * UV.y * min(dead, 1.0) * shine;
	look = vec4(UV2, INSTANCE_CUSTOM.z, near);
	spot = VERTEX + home;
}

float grain(vec3 p) {
	vec3 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	vec4 h = fract(sin(vec4(0.0, 157.0, 113.0, 270.0) + dot(i, vec3(1.0, 157.0, 113.0))) * 43758.5453);
	vec4 g = fract(sin(vec4(1.0, 158.0, 114.0, 271.0) + dot(i, vec3(1.0, 157.0, 113.0))) * 43758.5453);
	vec4 m = mix(h, g, f.x);
	return mix(mix(m.x, m.y, f.y), mix(m.z, m.w, f.y), f.z);
}

void fragment() {
	vec3 c = pow(COLOR.rgb, vec3(2.2));
	float worn = grain(spot * 14.0) * 0.6 + grain(spot * 37.0) * 0.4;
	float mud = smoothstep(0.55, 0.0, spot.y) * 0.6;
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	ALBEDO = mix(c * mix(0.7, 1.1, worn), vec3(0.09, 0.07, 0.06), mud) + shine * rim * vec3(0.06, 0.2, 0.3);
	float burnt = clamp(dead - 1.0, 0.0, 1.0); ALBEDO *= mix(1.0, mix(0.06, 0.3, worn), burnt);
	ROUGHNESS = clamp(look.y + (worn - 0.5) * 0.3 + mud * 0.4, 0.1, 1.0);
	METALLIC = shine * 0.35 * (1.0 - mud);
	EMISSION = c * look.x * (1.0 - min(dead, 1.0) * 0.96) + vec3(1.0, 0.62, 0.36) * look.z * (0.012 + 0.2 * rim + 0.9 * look.w) * (1.0 - min(dead, 1.0)) + vec3(1.0, 0.2, 0.02) * burnt * smoothstep(0.68, 0.8, worn) * 0.9;
}
