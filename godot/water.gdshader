// The top of the water: level across a river and falling along it, flat over the sea. The ground under it is cut lower, so there is
// real depth, whoever wades stands in it, and the bank is wherever the two meet. Looks only: no rule asks how deep it is.
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, specular_disabled;
#include "res://rise.gdshaderinc"
#include "res://water.gdshaderinc"
uniform sampler2D land : filter_linear, repeat_disable;
uniform float span = 16000.0;
uniform vec4 eyes = vec4(0.0);
global uniform float snow_lies;
global uniform float ice_bears;
varying vec3 world;
varying float over;       // how deep it is
varying float bank;       // how steeply the bed goes down there
varying vec2 falls;       // which way it runs, and how fast

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; float level = rise_water(world.xz), wet = textureLod(land, (vec2(world.x, -world.z) + span * 0.5) / span, 0.0).a, deep = rise_bed(world.xz, wet);
	falls = vec2(0.0); bank = 0.1;
	if (level > 0.02) level -= 8.0 * (1.0 - smoothstep(0.02, 0.2, wet));
	level = max(level, 0.0); over = level - deep;
	if (over > -4.0) {
		float e = max(2.0, distance(world.xz, MODEL_MATRIX[3].xz) * 0.05);
		bank = clamp(length(vec2(rise_bed(world.xz + vec2(e, 0.0), wet) - deep, rise_bed(world.xz + vec2(0.0, e), wet) - deep)) / e, 0.02, 1.0);
		if (level > 0.3) falls = -vec2(rise_water(world.xz + vec2(12.0, 0.0)) - rise_water(world.xz - vec2(12.0, 0.0)), rise_water(world.xz - vec2(0.0, 12.0)) - rise_water(world.xz + vec2(0.0, 12.0))) / 24.0;
	}
	world.y = level; VERTEX.y += level; NORMAL = vec3(0.0, 1.0, 0.0);
}

void fragment() {
	if (over < -0.3) discard;
	vec2 p = vec2(world.x, -world.z); bool sea = world.y < 0.3; float far = distance(world, CAMERA_POSITION_WORLD), near = smoothstep(240.0, 60.0, far), fall = length(falls);
	// How far off the bank is, in metres, more or less.
	float out_ = max(over, 0.0) / bank, lap = 0.5 + 0.5 * sin(TIME * 0.9 + noise(p * 0.12) * 9.0), into = sea ? 1.0 - exp(-max(over, 0.0) * 0.28) : 1.0 - exp(-max(over, 0.0) * 1.1);
	vec2 runs = sea ? vec2(0.45, 0.2) : falls / max(fall, 0.001) * min(fall * 30.0, 2.0) + vec2(0.22, 0.10);
	float quick = sea ? 0.0 : smoothstep(0.05, 0.16, fall) * smoothstep(0.02, 0.2, over), froth = 0.75 * (1.0 - smoothstep(0.15, 0.55 + 0.35 * lap, out_));
	if (sea) {
		// Waves come in, line behind line, and break on the sand.
		float line = fract(out_ * 0.11 + TIME * 0.10 + noise(p * 0.045) * 1.6), broken = smoothstep(0.30, 0.55, noise(p * 0.13 + vec2(TIME * 0.05, 0.0)));
		froth = max(1.0 - smoothstep(0.3, 1.2 + 1.4 * lap, out_), 0.85 * smoothstep(0.0, 0.05, line) * smoothstep(0.20, 0.08, line) * broken * smoothstep(34.0, 10.0, out_));
	}
	vec3 col = water_paint(p, into, runs, quick, froth, near);
	// From low down it gives back the grey of the sky, without a shine.
	float along = 1.0 - clamp(normalize(CAMERA_POSITION_WORLD - world).y, 0.0, 1.0); along *= along * along; col = mix(col, vec3(0.15, 0.22, 0.29), 0.5 * along);
	float thick = clamp(mix(0.45, 1.0, smoothstep(0.0, sea ? 2.5 : 0.9, over)) + 0.5 * along + froth + quick * 0.3, 0.0, 1.0);
	// In a hard winter still water skins over by the bank.
	if (!sea && snow_lies > 0.3) { float ice = smoothstep(0.3, 0.8, snow_lies) * (1.0 - quick) * (1.0 - smoothstep(2.0, 2.6, out_ + (grain(p * 0.35) - 0.5) * 4.0)); col = mix(col, vec3(0.27, 0.35, 0.41) * (0.85 + 0.3 * grain(p * 0.8)), 0.9 * ice); thick = max(thick, ice); }
	// Frozen hard: a pale lid from bank to bank, mottled, with white cracks, and nothing moves.
	float hard = sea ? 0.0 : ice_bears;
	col = mix(col, mix(vec3(0.33, 0.42, 0.48) * (0.85 + 0.3 * grain(p * 0.25)), vec3(0.55, 0.62, 0.66), curl(p * 0.22) * 0.6), hard); thick = max(thick, hard);
	if (eyes.w > 0.0) col += vec3(0.02, 0.03, 0.035) * eyes.w * smoothstep(24.0, 5.0, distance(world.xz, eyes.xz));
	vec2 q = p * 0.55 - runs * TIME * 0.5, rocks = (vec2(noise(q), noise(q + 9.0)) - 0.5) * 0.35 * near * (1.0 - hard);
	NORMAL = normalize((VIEW_MATRIX * vec4(rocks.x, 1.0, rocks.y, 0.0)).xyz);
	ALBEDO = col; ROUGHNESS = 1.0; SPECULAR = 0.0;
	ALPHA = thick * smoothstep(0.0, 0.05, over) * (sea ? 1.0 : smoothstep(310.0, 230.0, far) * smoothstep(0.05, 0.14, texture(land, (p + span * 0.5) / span).a));
}
