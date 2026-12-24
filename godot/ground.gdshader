// The whole land in one shader: biomes, fields, streets, roads and the river, all from world position.
// Colours are written in sRGB, as a painter would pick them, and converted once at the end.
shader_type spatial;
render_mode cull_disabled;

uniform float town_radius = 700.0;
// The town's streets and square, from Scenery.cs: red is how far a spot is from the edge of the nearest street and
// green how far from the edge of the square, each from five metres inside (0) to thirty-five outside (1).
uniform sampler2D town_map : filter_linear, repeat_disable;
uniform float town_map_span = 1680.0;
// Where feet have worn the grass down, from the simulation: 0 is grass and 1 bare earth. The box is its west and
// south edges and how far it reaches east and north. Nothing is worn until the last number is set.
uniform sampler2D worn : filter_linear, repeat_disable;
uniform vec4 worn_box = vec4(0.0);
// The same in the town, where the lanes are narrow: a finer picture over a smaller box.
uniform sampler2D worn_fine : filter_linear, repeat_disable;
uniform vec4 fine_box = vec4(0.0);
uniform float season = 0.0;
uniform vec4 roads[16];
uniform float road_width[16];
uniform int road_count = 0;
uniform vec3 farms = vec3(-1050.0, -900.0, 600.0);
uniform vec3 marsh = vec3(700.0, -1500.0, 380.0);
uniform vec2 river = vec2(1250.0, 1150.0);
uniform vec4 forest = vec4(-1700.0, 1190.0, 1210.0, 2700.0);   // west, east, south, north edges of the thick woods
// For someone on foot among trees, as in the tree shader: where they stand (x, z), and from how near to how far the
// leaves overhead are thinned out. Nothing changes while the last number is 0.
uniform vec4 clearing = vec4(0.0);
varying vec3 wp;

float hash(vec2 p) { vec3 p3 = fract(vec3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return fract((p3.x + p3.y) * p3.z); }
float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y); }
float fbm(vec2 p) { float a = 0.5, s = 0.0; for (int i = 0; i < 4; i++) { s += a * noise(p); p *= 2.03; a *= 0.5; } return s; }
float seg(vec2 p, vec2 a, vec2 b) { vec2 pa = p - a, ba = b - a; return length(pa - ba * clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0)); }

void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	vec2 p = vec2(wp.x, -wp.z);
	float r = length(p);
	float px = length(fwidth(p));                      // metres covered by one pixel: fine patterns fade as this grows
	float n1 = fbm(p * 0.004), n2 = fbm(p * 0.05), n3 = noise(p * 0.9);
	float tuft = mix(0.5, noise(p * 2.3), clamp(1.0 - px * 1.2, 0.0, 1.0));

	// Lowland: dark moss with peat showing through.
	vec3 col = mix(vec3(0.19, 0.25, 0.15), vec3(0.26, 0.29, 0.17), n1);
	col = mix(col, vec3(0.27, 0.23, 0.16), smoothstep(0.45, 0.7, n2) * 0.55);

	// Forest floor north of the river, darkest under the thick woods.
	float north = smoothstep(river.y, river.y + 220.0, p.y + (n1 - 0.5) * 260.0);
	vec3 litter = mix(vec3(0.15, 0.19, 0.12), vec3(0.23, 0.18, 0.12), smoothstep(0.35, 0.65, n2));
	col = mix(col, litter, north * 0.9);
	float woods = smoothstep(forest.x - 300.0, forest.x, p.x) * (1.0 - smoothstep(forest.y - 30.0, forest.y + 10.0, p.x)) * step(forest.z, p.y) * (1.0 - smoothstep(forest.w, forest.w + 500.0, p.y + (n1 - 0.5) * 400.0));
	// The floor is painted dark for the shade of the leaves. Where they are thinned round a walker it shows as it is.
	float glade = clearing.w > 0.0 ? 1.0 - smoothstep(clearing.z, clearing.w, distance(wp.xz, clearing.xy)) : 0.0;
	col = mix(col, col * 0.72, woods * (1.0 - glade));
	col *= 1.0 + 0.5 * glade * north;

	// Highlands east of the river: scree and bare rock, with thin grass.
	float east = smoothstep(river.x + 40.0, river.x + 1100.0, p.x + (n1 - 0.5) * 500.0);
	float n4 = fbm(p * 0.013 + 11.0);
	vec3 scree = mix(vec3(0.27, 0.27, 0.28), vec3(0.4, 0.4, 0.41), n2);
	scree = mix(scree, vec3(0.27, 0.22, 0.25), smoothstep(0.48, 0.62, n4) * 0.6);                 // heather
	scree = mix(scree, vec3(0.25, 0.29, 0.19), (1.0 - smoothstep(0.38, 0.5, n4)) * 0.65);         // thin grass in the hollows
	col = mix(col, mix(scree, vec3(0.27, 0.3, 0.2), smoothstep(0.5, 0.7, n1) * 0.6), east);

	// Strip fields around the farms, changing with the season.
	float farm = 1.0 - smoothstep(farms.z * 0.92, farms.z * 1.05, length(p - farms.xy) + (n2 - 0.5) * 80.0);
	vec2 strip = p / vec2(90.0, 60.0), in_strip = fract(strip);
	float fh = hash(floor(strip));
	float furrow = mix(0.5, 0.5 + 0.5 * sin((fh > 0.5 ? p.x : p.y) * 1.3), clamp(1.0 - px * 0.5, 0.0, 1.0));
	vec3 crop = season < 0.5 ? vec3(0.27, 0.35, 0.16) : season < 1.5 ? vec3(0.4, 0.41, 0.2) : season < 2.5 ? vec3(0.47, 0.39, 0.2) : vec3(0.27, 0.23, 0.18);
	vec3 soil = vec3(0.25, 0.2, 0.15);
	vec3 field = mix(soil, crop, (0.3 + 0.7 * furrow) * (0.45 + 0.55 * fh));
	if (fh < 0.14) field = mix(soil, vec3(0.24, 0.3, 0.16), 0.6);                // fallow, gone to grass
	float hedge = clamp(step(in_strip.x, 0.035) + step(in_strip.y, 0.05), 0.0, 1.0);
	field = mix(field, vec3(0.13, 0.18, 0.1), hedge);
	col = mix(col, field, farm);

	// The marsh: black peat and standing water with a purple haze on it.
	float mar = 1.0 - smoothstep(marsh.z * 0.7, marsh.z * 1.1, length(p - marsh.xy) + (n2 - 0.5) * 150.0);
	col = mix(col, vec3(0.16, 0.19, 0.15), mar * 0.85);
	float pool = mar * smoothstep(0.5, 0.56, fbm(p * 0.02 + 7.0));

	col *= 0.86 + 0.28 * tuft;

	// The town: mud streets, trodden earth round the houses, and kitchen gardens behind them.
	float town = 1.0 - smoothstep(town_radius + 12.0, town_radius + 55.0, r);
	vec2 map_uv = p / town_map_span + 0.5;
	vec2 mapped = (all(greaterThan(map_uv, vec2(0.0))) && all(lessThan(map_uv, vec2(1.0)))) ? texture(town_map, map_uv).rg * 40.0 - 5.0 : vec2(35.0);
	float lane = mapped.x, plaza = mapped.y;
	vec3 garden = mix(vec3(0.19, 0.25, 0.14), vec3(0.25, 0.21, 0.15), step(0.55, noise(p * 0.11)) * 0.8) * (0.85 + 0.3 * tuft);
	vec3 earth = vec3(0.27, 0.23, 0.18) * (0.9 + 0.2 * tuft);
	vec3 ground = mix(earth, garden, smoothstep(13.0, 17.0, lane + (n2 - 0.5) * 6.0));
	col = mix(col, ground, town * (1.0 - smoothstep(26.0, 34.0, lane + (n2 - 0.5) * 8.0)));

	float road = 0.0;
	// No street is laid out. The paths are where people have walked: the more feet, the barer the earth.
	if (worn_box.z > 0.0) {
		vec2 worn_uv = (p + vec2(noise(p * 0.35) - 0.5, noise(p * 0.35 + 5.0) - 0.5) * 3.0 - worn_box.xy) / worn_box.zw;
		float trodden = (all(greaterThan(worn_uv, vec2(0.0))) && all(lessThan(worn_uv, vec2(1.0)))) ? texture(worn, worn_uv).r : 0.0;
		if (fine_box.z > 0.0) {
			vec2 fine_uv = (p + vec2(noise(p * 0.7) - 0.5, noise(p * 0.7 + 5.0) - 0.5) * 1.2 - fine_box.xy) / fine_box.zw;
			if (all(greaterThan(fine_uv, vec2(0.01))) && all(lessThan(fine_uv, vec2(0.99)))) trodden = texture(worn_fine, fine_uv).r;
		}
		road = max(road, smoothstep(0.1, 0.5, trodden + (n3 - 0.5) * 0.12));
	} else road = max(road, (1.0 - smoothstep(-0.8, 1.6, lane + n3 * 0.8 + (n2 - 0.5) * 1.5)) * mix(0.45, 1.0, town));
	for (int i = 0; i < road_count; i++)
		road = max(road, 1.0 - smoothstep(road_width[i], road_width[i] + 2.2, seg(p, roads[i].xy, roads[i].zw) + n3 * 1.2 + (n2 - 0.5) * 3.0));
	vec3 mud = mix(vec3(0.29, 0.24, 0.19), vec3(0.38, 0.31, 0.24), n2) * (0.88 + 0.24 * noise(p * 1.4));
	col = mix(col, mud, road);

	// The market square is cobbled.
	float square = 1.0 - smoothstep(-1.0, 2.0, plaza + (n2 - 0.5) * 2.0);
	vec2 c = p * 1.5; c.x += 0.5 * mod(floor(c.y), 2.0);
	vec2 cf = fract(c);
	float joint = smoothstep(0.0, 0.1, min(min(cf.x, 1.0 - cf.x), min(cf.y, 1.0 - cf.y)));
	vec3 stone = vec3(0.37, 0.37, 0.38) * (0.82 + 0.36 * hash(floor(c)));
	vec3 cobble = mix(vec3(0.36, 0.36, 0.37), mix(vec3(0.2, 0.19, 0.18), stone, joint), clamp(1.0 - px * 2.2, 0.0, 1.0)) * (0.9 + 0.2 * n2);
	cobble = mix(cobble, vec3(0.22, 0.185, 0.15) * (0.9 + 0.2 * tuft), smoothstep(0.52, 0.64, fbm(p * 0.08 + 4.0)) * 0.6);     // mud trodden in from the streets
	col = mix(col, cobble, square);

	// The river bends round the town: west to east along the north, then south down the east side.
	vec2 q = p + vec2(sin(p.y * 0.004) * 18.0, sin(p.x * 0.005) * 18.0);
	float corner = length(q - river);
	float dr = min(q.x < river.x ? abs(q.y - river.y) : corner, q.y < river.y ? abs(q.x - river.x) : corner);
	float water = 1.0 - smoothstep(25.0, 29.0, dr + (n2 - 0.5) * 6.0);
	col = mix(col, vec3(0.25, 0.21, 0.17), (1.0 - smoothstep(29.0, 44.0, dr)) * 0.8);
	float ripple = noise(q * vec2(0.09, 0.3) + vec2(TIME * 0.35, TIME * 0.12));
	vec3 wcol = mix(vec3(0.13, 0.18, 0.22), vec3(0.24, 0.3, 0.35), ripple * ripple);
	float wet = max(water, pool);
	col = mix(col, wcol, wet);

	// Small puddles that hold a little of the sky.
	float puddle = max(road, square * 0.8) * smoothstep(0.73, 0.78, noise(p * 0.55 + 3.0)) * (1.0 - wet) * clamp(1.5 - px * 0.6, 0.0, 1.0);
	col = mix(col, vec3(0.34, 0.38, 0.44), puddle * 0.6);
	if (season > 2.5) col = mix(col, vec3(0.6, 0.62, 0.66), 0.3 * (1.0 - max(wet, road)) * (0.4 + n2));

	// The colours above are as they look. The renderers that light in linear colour need them turned; the older one does not.
	col *= mix(0.88, 1.0, wet);
	ALBEDO = OUTPUT_IS_SRGB ? col : pow(col, vec3(2.2));
	ROUGHNESS = mix(mix(0.95, 0.6, max(road, square)), 0.1, max(wet, puddle));
	SPECULAR = mix(0.12, 0.5, max(max(wet, puddle), road * 0.4));
	EMISSION = vec3(0.16, 0.05, 0.3) * pool * 0.1;
}
