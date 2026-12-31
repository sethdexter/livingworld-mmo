// Buildings put together from the modular kit. Every piece is straight; this shader stands it in its place in the
// building and then bends the whole building, so each house is crooked in its own way and its pieces still meet.
// The same sums are in Wonk.cs, for anything that has to know where a bent wall really is.
shader_type spatial;
render_mode cull_back;
#include "res://rise.gdshaderinc"

uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float rough = 0.9;
uniform float glass = 0.0;          // 1 for window panes, which glow when someone is home
uniform float lit_share = 0.5;      // how many homes have a light on at this hour
uniform float glow = 1.6;
uniform vec3 wash : source_color = vec3(1.0);
uniform vec4 sight = vec4(0.0);     // the player's chest, and how wide a hole to open in whatever hides it from the camera
global uniform float snow_lies;
uniform vec4 ghost = vec4(0.0);     // for a piece the builder has not put up yet: its colour, and how strongly it glows
uniform float cap = 0.0;            // 1 for anything solid: where a wall is cut open, its inside shows as dark fill, not as a hollow shell

varying float height;
varying float built;
varying float lit;
varying vec3 tint;
varying float up;                   // how far a face looks up, for the snow: below nothing for whatever is under a roof

uint mix_bits(uint x) {
	x ^= x >> 16u; x *= 2146121005u; x ^= x >> 15u; x *= 2221713035u; x ^= x >> 16u;
	return x;
}

float chance(uint seed, uint n) {
	return float(mix_bits(seed * 16u + n) >> 8u) / 16777216.0;
}

vec3 wonk(vec3 p, uint seed, float half_x, float roof_y) {
	float lean_x = (chance(seed, 0u) < 0.5 ? -1.0 : 1.0) * mix(0.03, 0.065, chance(seed, 1u));
	float lean_z = (chance(seed, 2u) < 0.5 ? -1.0 : 1.0) * mix(0.02, 0.05, chance(seed, 3u));
	float twist = mix(-0.02, 0.02, chance(seed, 4u));
	float sag = mix(0.35, 0.6, chance(seed, 5u));
	float flare = mix(0.13, 0.2, chance(seed, 6u));
	vec3 phase = 6.28 * vec3(chance(seed, 7u), chance(seed, 8u), chance(seed, 9u));

	float slim = 2.0 / max(half_x, 2.0);                                  // big buildings overhang no more than small ones
	float h = min(p.y, 6.0);                                              // above two storeys nothing gets any more crooked: a tower is tall enough already
	float swell = flare * smoothstep(0.0, 1.0, p.y - 2.5) * slim + 0.012 * h;
	float x = p.x * (1.0 + swell), z = p.z * (1.0 + swell);
	float a = twist * p.y * slim, c = cos(a), s = sin(a);
	vec2 q = vec2(x * c + z * s, -x * s + z * c);
	float k = p.y * (1.0 + 0.08 * h);                                     // the lean grows faster higher up
	q.x += lean_x * k + 0.09 * sin(0.9 * p.y + phase.x) * min(p.y, 1.0);
	q.y += lean_z * k + 0.09 * sin(1.1 * p.y + phase.y) * min(p.y, 1.0);
	float y = p.y + 0.035 * h * sin(0.8 * p.x + 0.6 * p.z + phase.z);     // floors are not level
	y -= sag * smoothstep(0.0, 1.0, (p.y - roof_y) / 1.2) * cos(PI * p.x / (2.0 * half_x + 1.6));     // the ridge sags in the middle
	return vec3(q.x, y, q.y);
}

void vertex() {
	// Per building: its seed, its size (half its width plus 32 for each storey), how high it is built, and when its windows light.
	// Per piece: where it stands in the building and how far it is turned.
	vec4 house = COLOR;
	vec4 place = INSTANCE_CUSTOM;
	// Sails and wheels go round on their own axle, which is their own z. Kit.cs marks them by adding 16 to the turn.
	bool spins = place.w > 10.0;
	float turn = spins ? place.w - 16.0 : place.w;
	vec3 v = VERTEX, nv = NORMAL;
	if (spins) {
		float a = TIME * 0.5, ca = cos(a), sa = sin(a);
		v = vec3(v.x * ca - v.y * sa, v.x * sa + v.y * ca, v.z);
		nv = vec3(nv.x * ca - nv.y * sa, nv.x * sa + nv.y * ca, nv.z);
	}
	float c = cos(turn), s = sin(turn);
	vec3 p = vec3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c) + place.xyz;
	vec3 n = vec3(nv.x * c + nv.z * s, nv.y, -nv.x * s + nv.z * c);

	uint seed = uint(house.r + 0.5);
	float half_x = mod(house.g, 32.0), roof_y = floor(house.g / 32.0) * 3.0;
	vec3 along = normalize(abs(n.y) < 0.9 ? cross(n, vec3(0.0, 1.0, 0.0)) : cross(n, vec3(1.0, 0.0, 0.0)));
	vec3 across = cross(n, along);
	vec3 bent = wonk(p, seed, half_x, roof_y);
	NORMAL = normalize(cross(wonk(p + along * 0.06, seed, half_x, roof_y) - bent, wonk(p + across * 0.06, seed, half_x, roof_y) - bent));
	if (CUSTOM0.w > 1.5) {        // signs, posts and notice boards stand true: the lean only moves the point they hang or stand by
		vec3 by = vec3(CUSTOM0.x * c + CUSTOM0.z * s, CUSTOM0.y, -CUSTOM0.x * s + CUSTOM0.z * c) + place.xyz;
		bent = wonk(by, seed, half_x, roof_y) + (p - by);
		NORMAL = n;
	}
	if (spins) {        // a wheel keeps its shape as it turns, and goes where the building's lean takes its hub
		bent = wonk(place.xyz, seed, half_x, roof_y) + (p - place.xyz);
		NORMAL = n;
	}
	VERTEX = house.b < 0.0 ? vec3(0.0) : bent + rise_in(MODEL_MATRIX, rise_at(MODEL_MATRIX[3].xz));        // a building drawn some other way just now folds away to nothing

	// Roofs and awnings slope; floors lie flat and are left out, as is all that is low enough to stand indoors.
	up = (mat3(MODEL_MATRIX) * NORMAL).y / length(MODEL_MATRIX[1].xyz); up = p.y > max(1.9, roof_y - 0.3) && (up < 0.99 || p.y > roof_y + 0.6 && roof_y > 0.0) ? up : -1.0;
	height = p.y;
	built = house.b;
	lit = step(house.a, lit_share);
	float shade = chance(seed, 10u), warmth = chance(seed, 11u);
	tint = mix(vec3(0.8), vec3(1.08), shade) * mix(vec3(0.96, 1.0, 1.05), vec3(1.05, 1.0, 0.93), warmth);
}

void fragment() {
	if (height > built) discard;        // a house still going up, seen from far off, shows only as high as it has got
	bool inside = cap > 0.5 && !FRONT_FACING;
	if (inside && built > 900.0) discard;       // a whole building: nobody sees the inside of its walls
	if (sight.w > 0.0 && !IN_SHADOW_PASS) {
		vec3 you = (VIEW_MATRIX * vec4(sight.xyz, 1.0)).xyz;
		if (VERTEX.z > you.z + 0.4) {       // nearer the camera than the player is
			vec2 off = VERTEX.xy * (you.z / VERTEX.z) - you.xy;
			float grain = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
			if (length(off) < sight.w * (0.7 + 0.3 * grain)) discard;
		}
	}
	vec3 c = texture(tex, UV).rgb;
	float on = glass * lit;
	ALBEDO = mix(c * tint * wash, c * vec3(0.16, 0.19, 0.25), glass) * (1.0 - 0.7 * on);
	if (snow_lies > 0.0 && glass < 0.5 && ghost.a <= 0.0) { float light = dot(c, vec3(0.3, 0.55, 0.15)); ALBEDO = mix(ALBEDO, vec3(0.43, 0.49, 0.57) * (0.80 + 1.4 * min(light, 0.3)), smoothstep(0.42, 0.62, up + 0.30 * snow_lies + 0.5 * light - 0.10)); }
	ROUGHNESS = mix(rough, 0.35, glass);
	SPECULAR = 0.6 * glass;     // only window glass shines
	EMISSION = c * glow * on;
	if (inside) {
		ALBEDO = vec3(0.05, 0.043, 0.036);
		ROUGHNESS = 1.0;
		SPECULAR = 0.0;
		EMISSION = vec3(0.0);
	}
	if (ghost.a > 0.0) {
		// Every other dot is left out, so what stands behind shows through.
		if (mod(floor(FRAGCOORD.x) + floor(FRAGCOORD.y), 2.0) < 1.0) discard;
		ALBEDO = ghost.rgb * (0.55 + 0.45 * c);
		EMISSION = ghost.rgb * ghost.a;
		ROUGHNESS = 1.0;
		SPECULAR = 0.0;
	}
}
