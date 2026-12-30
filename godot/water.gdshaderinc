// The noises the ground and the water are painted with, and how moving water is painted.
float hash(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

// Several sizes of it, each turned from the last, so that no rows or squares show.
float grain(vec2 p) {
	float sum = 0.0, part = 0.5;
	for (int i = 0; i < 3; i++) { sum += part * noise(p); p = mat2(vec2(1.62, 1.18), vec2(-1.18, 1.62)) * p + 11.3; part *= 0.5; }
	return sum / 0.875;
}

// The painted lines of light on moving water: thin, curled, and never in rows.
float curl(vec2 p) { float n = noise(p) * 0.62 + noise(mat2(vec2(1.62, 1.18), vec2(-1.18, 1.62)) * p + 7.0) * 0.38; return 1.0 - smoothstep(0.012, 0.06, abs(n - 0.5)); }

// Water: `into` is 0 at the bank and 1 where it is deep; it runs the way `runs` says, in metres a second. `quick` is how far it breaks white.
vec3 water_paint(vec2 p, float into, vec2 runs, float quick, float froth, float near) {
	// The bed shows through by the bank, then green, then dark: in soft steps, as a brush would lay them.
	float d = clamp(into + (noise(p * 0.16) - 0.5) * 0.22, 0.0, 1.0) * 4.0; d = (floor(d) + smoothstep(0.3, 0.7, fract(d))) / 4.0;
	vec3 col = d < 0.5 ? mix(vec3(0.125, 0.165, 0.120), vec3(0.050, 0.150, 0.155), d * 2.0) : mix(vec3(0.050, 0.150, 0.155), vec3(0.022, 0.075, 0.115), d * 2.0 - 1.0);
	col *= 0.86 + 0.28 * noise(p * 0.05 + 20.0);
	if (near > 0.0) {
		// Carried along for a while, then let go while a second lot takes over, so that nothing is ever drawn out.
		float t = TIME * 0.22, a = fract(t), b = fract(t + 0.5), over = abs(a * 2.0 - 1.0); vec2 far = runs / 0.22;
		vec2 pa = p - far * a + floor(t) * 3.7, pb = p - far * b + floor(t + 0.5) * 3.7 + 31.0;
		float broad = mix(noise(pa * vec2(0.42, 0.42)), noise(pb * vec2(0.42, 0.42)), over), fine = mix(curl(pa * 1.15), curl(pb * 1.15), over);
		col *= 1.0 + (broad - 0.5) * 0.55 * near;
		col = mix(col, vec3(0.20, 0.32, 0.34), fine * near * (0.08 + 0.42 * smoothstep(0.42, 0.75, broad)));
		float white = mix(noise(pa * 1.7), noise(pb * 1.7), over);
		col = mix(col, vec3(0.50, 0.57, 0.58), near * quick * 0.75 * max(smoothstep(0.60, 0.80, white) * smoothstep(0.25, 0.7, mix(noise(pa * 5.0), noise(pb * 5.0), over)), fine * 0.7));
		froth *= 0.35 + 0.65 * smoothstep(0.32, 0.55, white);
	}
	return mix(col, vec3(0.50, 0.57, 0.58), clamp(froth, 0.0, 1.0));
}
