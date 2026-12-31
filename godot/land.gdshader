// The wider land: meadow, forest, heath, marsh, rock and water from the simulation's own map, and on top of it
// the ground people have worn bare by walking. Nothing here is laid out by hand.
shader_type spatial;
#include "res://rise.gdshaderinc"
#include "res://water.gdshaderinc"

uniform sampler2D land : filter_linear, repeat_disable;        // colour of each 20 m cell; alpha is 1 for water
uniform sampler2D trees : filter_linear, repeat_disable;       // how much wood stands on each cell
uniform sampler2D worn_far : filter_linear, repeat_disable;    // the whole land, coarse
uniform sampler2D worn_near : filter_linear, repeat_disable;   // round the camera, 2 m cells
uniform vec4 near_box = vec4(0.0);                             // west, south, and how far it reaches east and north
uniform sampler2D lie : filter_linear_mipmap, repeat_disable; // which way the ground leans every 10 m, east and north, and how open it lies: 1 on a ridge, 0 in a gully
// The art thread's paintings of the ground, laid over the colours close by: only their light and dark and their shifts of hue are taken.
uniform sampler2D grass_paint : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D earth_paint : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D stone_paint : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float painted = 0.0;                                   // 1 once there are such paintings
uniform float span = 16000.0;
uniform float season = 0.0;
uniform float shade = 0.6;                                      // how light the bare paint of the ground is: dark, to go with the houses and the people on it
uniform vec4 eyes = vec4(0.0);                                 // where somebody on foot stands, and how much they need eyes used to the dark
uniform float surface = 0.0;                                   // 1 where water has a surface of its own over the bed (water.gdshader)
uniform float dots = 2.0;         // how far apart the net's dots are close by
global uniform float snow_lies;
global uniform float ice_bears;
uniform vec3 sky_on = vec3(0.0);                                // how wet the ground is, how white with frost, and how burnt by a dry summer
varying vec3 world;
varying float deep;
varying vec2 lean;                // how much the ground rises toward the east and the north

// The same through the depth of the rock, for steep sides, where a pattern laid on from above would be drawn out into streaks.
float noise3(vec3 p) { float i = floor(p.z), f = p.z - i; f = f * f * (3.0 - 2.0 * f); return mix(noise(p.xy + i * 17.7), noise(p.xy + (i + 1.0) * 17.7), f); }
float stone(vec3 p) { return 0.5 * noise3(p) + 0.3 * noise3(p.yzx * 2.3 + 5.0) + 0.2 * noise3(p.zxy * 5.1 + 9.0); }

// How a painting differs from its own middle colour. It is laid twice, turned and at two sizes, in patches, so that its squares do not show.
vec3 paint(sampler2D from, vec2 p, float wide, float patches) {
	vec2 a = vec2(p.x, -p.y) / wide, b = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * p / (wide * 1.31) + 0.37;
	return mix(texture(from, a).rgb / max(textureLod(from, a, 10.0).rgb, vec3(0.01)), texture(from, b).rgb / max(textureLod(from, b, 10.0).rgb, vec3(0.01)), patches);
}

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	deep = surface > 0.0 ? rise_bed(world.xz, textureLod(land, (vec2(world.x, -world.z) + span * 0.5) / span, 0.0).a) : rise_deep(world.xz);
	world.y = surface > 0.0 ? max(deep, -30.0) : max(deep, 0.0);
	VERTEX.y += world.y;
	float e = max(3.0, dots * max(1.0, distance(world.xz, MODEL_MATRIX[3].xz) / (90.0 * dots)));
	lean = vec2(rise_at(world.xz + vec2(e, 0.0)) - rise_at(world.xz - vec2(e, 0.0)), rise_at(world.xz - vec2(0.0, e)) - rise_at(world.xz + vec2(0.0, e))) / (2.0 * e);
	NORMAL = vec3(0.0, 1.0, 0.0);
}

void fragment() {
	vec2 p = vec2(world.x, -world.z);
	// Edges between kinds of ground wander, so no square of the map shows.
	vec2 wob = (vec2(noise(p * 0.013), noise(p * 0.013 + 7.0)) - 0.5) * 46.0 + (vec2(noise(p * 0.11), noise(p * 0.11 + 3.0)) - 0.5) * 9.0;
	vec2 uv = (p + wob + span * 0.5) / span;
	vec3 col = vec3(0.045, 0.085, 0.14);
	float water = 1.0, wet = 1.0;
	bool inside = all(greaterThan(uv, vec2(0.0))) && all(lessThan(uv, vec2(1.0)));
	if (inside) {
		vec4 l = texture(land, uv);
		// Water keeps to its own bed, which is cut into the ground, so it does not wander with the rest. Its banks are bare and wet.
		wet = texture(land, (p + (vec2(noise(p * 0.11), noise(p * 0.11 + 3.0)) - 0.5) * 5.0 + span * 0.5) / span).a;
		col = mix(l.rgb, vec3(0.2, 0.17, 0.12), smoothstep(0.12, 0.24, wet) * 0.75); water = smoothstep(0.24, 0.3, wet) * mix(1.0, smoothstep(-0.12, 0.06, rise_water(world.xz) - deep), surface);
		col = mix(col, vec3(0.055, 0.13, 0.17) * (0.85 + 0.3 * noise(p * 0.06 + 20.0)), water);
		float wood = texture(trees, uv).r;
		// Under a wood the ground is dark litter and shade; from far off this is what makes it read as forest.
		float roof = smoothstep(0.03, 0.18, wood) * (0.75 + 0.25 * noise(p * 0.11));
		col = mix(col, vec3(0.035, 0.06, 0.035), roof * 0.92 * (1.0 - water));
	}
	// The sea keeps to its own line, whatever the map's squares say; above it lies a strip of sand, and shingle where the shore is cold.
	float shore = smoothstep(0.0, 0.25, deep + (noise(p * 0.35) - 0.5) * 0.2);
	if (inside && rise_box.w > 0.0) {
		float sand = shore * smoothstep(3.6, 1.6, deep + (noise(p * 0.05) - 0.5) * 2.2);
		// Squares the map calls sea, but which stand above it, are beach.
		if (surface > 0.0) sand = max(sand, shore * smoothstep(0.0, 0.10, wet) * smoothstep(0.3, 0.05, rise_water(world.xz)));
		col = mix(col, vec3(0.42, 0.37, 0.26), sand * 0.85 * step(deep, 5.0)); water = mix(water, 0.0, sand);
		water = mix(1.0, water, shore); col = mix(mix(vec3(0.09, 0.2, 0.23), vec3(0.04, 0.085, 0.145), smoothstep(-1.0, -24.0, deep)), col, shore);
	}
	// Close by the ground leans as it is drawn; further off, where the net is wide, as the picture of the whole land says.
	vec4 lies = texture(lie, (p + span * 0.5) / span);
	vec2 slope = mix(lean, (lies.rg - 0.5) * 4.0, inside && rise_box.w > 0.0 ? smoothstep(60.0, 160.0, distance(world.xz, NODE_POSITION_WORLD.xz)) : 0.0);
	float steep = length(slope), high = world.y + (grain(p * 0.011) - 0.5) * 130.0, rough = steep > 0.25 ? mix(grain(p * 0.3), stone(vec3(p, world.y) * 0.3), smoothstep(0.25, 0.45, steep)) : grain(p * 0.3), dry = 1.0 - water;
	// Uphill the grass thins to heather and moss, then to bare stony ground; loose stones lie below the crags; snow keeps to the tops and the ledges.
	col = mix(col, vec3(0.24, 0.215, 0.145) * (0.75 + 0.5 * rough), smoothstep(110.0, 230.0, high) * 0.8 * dry);
	col = mix(col, vec3(0.285, 0.28, 0.265) * (0.7 + 0.6 * rough), smoothstep(210.0, 330.0, high) * 0.85 * dry);
	col = mix(col, vec3(0.31, 0.295, 0.265) * (0.62 + 0.76 * grain(p * 0.8)), smoothstep(0.36, 0.6, steep + (rough - 0.5) * 0.35) * 0.8 * dry);
	// Bare rock, in beds that lie one on another and dip a little.
	float beds = world.y + p.x * 0.09 - p.y * 0.05 + (grain(p * 0.035) - 0.5) * 34.0 + (rough - 0.5) * 7.0, bed = 0.25 + 0.3 * noise(vec2(beds * 0.17, 3.0)) + 0.2 * noise(vec2(beds * 0.7, 9.0));
	float rock = smoothstep(0.58, 0.8, steep + (rough - 0.5) * 0.4) * dry;
	col = mix(col, mix(vec3(0.17, 0.165, 0.165), vec3(0.37, 0.355, 0.33), bed) * (0.6 + 0.8 * rough), rock);
	float snow = smoothstep(285.0, 370.0, high + (lies.b - 0.5) * -90.0) * (1.0 - smoothstep(0.62, 0.95, steep + (rough - 0.5) * 0.5)) * dry;
	col = mix(col, vec3(0.57, 0.61, 0.67) * (0.93 + 0.1 * rough), snow);
	// Gullies are dark and ridges catch the light.
	if (inside && rise_box.w > 0.0) col *= mix(1.0, 0.62 + 0.76 * lies.b, dry);
	// Rough ground breaks the light up. The light is a grey sky's, so gentle slopes are leaned a little further than they are, to be seen.
	float close = smoothstep(500.0, 90.0, distance(world, CAMERA_POSITION_WORLD));
	vec2 bump = vec2(0.0);
	if (close > 0.0 && steep > 0.45) bump = vec2(stone(vec3(p + vec2(0.35, 0.0), world.y + 0.35 * slope.x) * 0.3) - rough, stone(vec3(p + vec2(0.0, 0.35), world.y + 0.35 * slope.y) * 0.3) - rough);
	else if (close > 0.0) bump = vec2(grain(p * 0.3 + vec2(0.3, 0.0)) - rough, grain(p * 0.3 + vec2(0.0, 0.3)) - rough) * (1.0 - smoothstep(0.25, 0.45, steep));
	bump *= close * mix(0.25, 3.4, max(rock, smoothstep(0.4, 0.65, steep) * 0.6)) * dry * (1.0 - 0.75 * snow);
	vec2 shown = slope * mix(1.9, 1.15, smoothstep(0.2, 0.8, steep)) + bump;
	NORMAL = normalize((VIEW_MATRIX * vec4(-shown.x, 1.0, shown.y, 0.0)).xyz);
	float tuft = mix(0.5, grain(p * 1.3), smoothstep(400.0, 60.0, distance(world, CAMERA_POSITION_WORLD))), patchy = grain(p * 0.03);
	col *= mix(1.0, 0.76 + 0.48 * tuft, 1.0 - water) * (0.75 + 0.5 * patchy);
	if (season > 2.5) col = mix(col, vec3(0.5, 0.52, 0.55), 0.35 * (1.0 - water) * smoothstep(0.3, 0.7, noise(p * 0.02 + 40.0)));
	else if (season > 1.5) col = mix(col, col * vec3(1.18, 1.0, 0.72), 0.5 * (1.0 - water));

	vec2 flat_uv = (p + span * 0.5) / span;
	float trodden = 0.0;
	if (all(greaterThan(flat_uv, vec2(0.0))) && all(lessThan(flat_uv, vec2(1.0)))) trodden = texture(worn_far, flat_uv).r * 0.8;
	if (near_box.z > 0.0) {
		vec2 near_uv = (p + (vec2(noise(p * 0.7), noise(p * 0.7 + 5.0)) - 0.5) * 1.3 - near_box.xy) / near_box.zw;
		vec2 edge = min(near_uv, 1.0 - near_uv);
		float within = smoothstep(0.0, 0.04, min(edge.x, edge.y));
		if (within > 0.0) trodden = mix(trodden, texture(worn_near, near_uv).r, within);
	}
	float road = smoothstep(0.07, 0.42, trodden + (noise(p * 1.7) - 0.5) * 0.16);
	vec3 earth = vec3(0.3, 0.25, 0.185) * (0.85 + 0.3 * tuft);
	col = mix(col, earth, road * (1.0 - water) * 0.92);
	float seen = painted * smoothstep(150.0, 40.0, distance(world, CAMERA_POSITION_WORLD)) * (1.0 - water) * (1.0 - 0.8 * snow);
	if (seen > 0.0) {
		float patches = smoothstep(0.42, 0.58, noise(p * 0.23 + 21.0)), stony = max(rock, max(smoothstep(0.36, 0.6, steep), smoothstep(230.0, 330.0, high) * 0.8)) * (1.0 - road);
		vec3 strokes = paint(grass_paint, p, 5.0, patches);
		if (road > 0.0) strokes = mix(strokes, paint(earth_paint, p, 5.5, patches), road);
		if (stony > 0.0) strokes = mix(strokes, paint(stone_paint, p, 6.0, patches), stony);
		col *= mix(vec3(1.0), clamp(strokes, 0.3, 1.7), seen * 0.85);
	}
	col *= mix(1.0, mix(shade, 1.0, 0.45 * snow), 1.0 - water);
	// The weather on it: a dry summer turns the grass to straw, rain darkens the ground and stands in the ruts, and frost lies white.
	col = mix(col, vec3(0.42, 0.36, 0.2) * shade * (0.75 + 0.5 * tuft), sky_on.z * 0.6 * (1.0 - water) * (1.0 - road));
	float puddle = sky_on.x * road * (1.0 - water) * smoothstep(0.6, 0.7, noise(p * 0.55 + 3.0));
	col = mix(col * (1.0 - 0.3 * sky_on.x * (1.0 - water)), vec3(0.3, 0.34, 0.4), puddle * 0.7);
	col = mix(col, vec3(0.55, 0.62, 0.68), sky_on.y * (1.0 - water) * (0.2 + 0.4 * tuft));
	// Winter's snow: in patches while it is thin, less under trees and on steep ground, and trodden to slush where people go.
	if (snow_lies > 0.0) {
		float under = inside ? smoothstep(0.05, 0.4, texture(trees, uv).r) : 0.0, lies = smoothstep(0.0, 0.30, snow_lies * 1.25 - 0.42 * grain(p * 0.09) - 0.22 * tuft - 0.22 * under - 0.75 * smoothstep(0.45, 0.85, steep) - road * mix(0.75, 0.62, snow_lies) * (0.75 + 0.5 * grain(p * 0.5)));
		vec3 white = vec3(0.41, 0.47, 0.55) * (0.84 + 0.12 * tuft + 0.14 * patchy); col = mix(col, white, lies * (1.0 - water)); col = mix(col, vec3(0.20, 0.20, 0.205) * (0.8 + 0.4 * tuft), 0.6 * road * snow_lies * (1.0 - lies) * (1.0 - water));
	}
	// At night the ground close about whoever is on foot can be made out, and past that there is only the dark.
	if (eyes.w > 0.0) col = max(col, vec3(0.0)) + vec3(0.055, 0.07, 0.065) * (0.6 + 0.8 * tuft) * eyes.w * smoothstep(24.0, 5.0, distance(world.xz, eyes.xz)) * (1.0 - road);
	if (water > 0.0) {
		bool sea = !inside || rise_box.w > 0.0 && shore < 0.5; float far = distance(world, CAMERA_POSITION_WORLD), bed = surface * (sea ? 1.0 : smoothstep(320.0, 240.0, far));
		vec3 wave = water_paint(p, sea ? smoothstep(0.0, 13.0, inside ? -deep : 30.0) : smoothstep(0.27, 0.85, wet), clamp(-slope * 9.0, vec2(-1.6), vec2(1.6)) + vec2(0.28, 0.12), 0.0, 0.0, smoothstep(240.0, 60.0, far) * (1.0 - bed));
		if (!sea) wave = mix(wave, vec3(0.40, 0.49, 0.55) * (0.9 + 0.2 * grain(p * 0.25)), ice_bears);
		// Under the water lies its bed: mud and pebbles, or sand.
		vec3 floor_ = (sea ? vec3(0.27, 0.245, 0.175) : vec3(0.150, 0.135, 0.095)) * (0.70 + 0.60 * grain(p * 0.9)); if (!sea) floor_ = mix(floor_, vec3(0.165, 0.16, 0.14), 0.6 * smoothstep(0.66, 0.74, noise(p * 5.0)) * smoothstep(60.0, 20.0, far));
		col = mix(col, mix(wave, floor_, bed), water); NORMAL = normalize((VIEW_MATRIX * vec4(mix(vec4(-shown.x, 1.0, shown.y, 0.0), vec4(0.0, 1.0, 0.0, 0.0), water * (1.0 - bed)))).xyz);
	}
	ALBEDO = col;
	ROUGHNESS = mix(0.96 - 0.35 * sky_on.x, 0.25, puddle);
	SPECULAR = 0.6 * puddle;
}
