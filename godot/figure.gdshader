// The people and trolls. Each kind is one mesh drawn many times. Nobody has a skeleton: the body, the head, the
// arms and the legs each turn about their own joint, a forearm about its elbow and a shin about its knee, and
// how far each has turned at every moment of every movement is read from a small texture here, on the graphics
// card, so a crowd moves without anything being worked out per limb. Figures.cs writes that texture from the
// art thread's poses.
shader_type spatial;
render_mode cull_disabled;
#include "res://rise.gdshaderinc"

uniform sampler2D atlas : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D mask : filter_linear_mipmap, repeat_disable;      // where the cloth is dyed: red the wearer's own colour, green the town's
uniform float skirted = 0.0;        // 1 for whoever wears a skirt or a robe to the ground: a knee does not come through it in walking
uniform float masked = 0.0;         // 1 for those who have such a picture
uniform sampler2D clips : filter_linear, repeat_disable;       // a column for each joint, a block of rows for each movement
uniform vec3 pivot[10];             // where the body, head, arms, legs, forearms and shins turn, in the figure's own space
uniform vec3 hood_at;               // the middle of the hood, and how far from it the head may reach while it is up; nothing for whoever has none
uniform vec3 hood_wide = vec3(0.0);
uniform float cloth_gain = 1.0;
uniform float frost = 0.0;          // how far freezing has got with them: rime on whatever faces the sky, and a shiver
varying float rimed;
uniform float dye_all = 0.0;        // 1 for a body that takes its colour all over, as a troll's hide does
uniform vec3 livery : source_color = vec3(0.52, 0.17, 0.15);       // the town's colour, worn by its guards

const float ROWS = 33.0;            // moments stored for each movement, as in Figures.cs

varying vec2 dyed;                  // how far this spot takes the wearer's own colour, and the town's
varying vec3 tint;
varying float torch;               // of the torch: 3 wood, 4 pitched cloth, 5 iron, 6 the flame, 7 its heart; 0 for all else
varying float glows;               // 1 on a lit lantern, whose horn panes shine
varying float wooden;              // 1 on a leg that is a wooden peg

// Turns a point by a turn written as four numbers.
vec3 turned(vec4 q, vec3 v) {
	return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v);
}

// One joint at one moment of one movement. Between two stored moments the graphics card blends for us.
vec4 pose(float column, float clip, float moment) {
	vec2 size = vec2(textureSize(clips, 0));
	return textureLod(clips, vec2((column + 0.5) / size.x, (clip * ROWS + 0.5 + clamp(moment, 0.0, 1.0) * (ROWS - 1.0)) / size.y), 0.0);
}

// The movements lower the hips by a grown body's metres. A child (short_legs below 1) comes down as far as their own legs are
// long on the ground, but a seat is as high for them as for anyone, so on one they drop only as far as brings their hips to it.
uniform float short_legs = 1.0;
vec3 lowered(vec3 s) {
	if (short_legs < 1.0) s.y = s.y < -0.25 && s.y > -0.5 ? min(0.0, s.y + 0.85 * (1.0 - short_legs)) : s.y * short_legs;
	return s;
}

// Part of the way from one turn to another, by the shorter way round.
vec4 between(vec4 a, vec4 b, float part) {
	return mix(a, b * (dot(a, b) < 0.0 ? -1.0 : 1.0), part);
}

void vertex() {
	// Each corner knows its part, and whether it belongs to something that is only sometimes carried.
	float tag = UV2.x + 0.5;
	float carried = floor(tag / 16.0);
	int part = int(tag - carried * 16.0);
	// A forearm hangs from its arm and a shin from its leg, four places before it in the list.
	bool hangs = part > 5;
	int upper = hangs ? part - 4 : part;
	// Per person: the colour of their clothes, the movement they are in and how far through it, what they
	// hold, and a second movement that is fading out or in.
	vec4 move = INSTANCE_CUSTOM;
	// Whoever holds up a lit torch has 2 more in the last number.
	bool lit = move.w > 1.5;
	if (lit) move.w -= 2.0;
	float first = floor(move.x + 0.5);
	// Limbs lost for good ride above everything else in the first number: 1 a leg, 2 an arm.
	float lost = floor(first / 1024.0);
	first -= lost * 1024.0;
	float held = floor(first / 64.0), clip = first - held * 64.0;
	float second = floor(move.z + 0.5), steps = floor(second / 64.0), other = second - steps * 64.0;
	float mixed = steps / 31.0;

	float column = float(upper) + 2.0, below = float(part) + 2.0;
	vec4 limb = pose(column, clip, move.y), body = pose(2.0, clip, move.y), whole = pose(0.0, clip, move.y);
	vec4 bend = hangs ? pose(below, clip, move.y) : vec4(0.0, 0.0, 0.0, 1.0);
	vec3 shift = lowered(pose(1.0, clip, move.y).xyz);
	if (mixed > 0.0) {
		limb = between(limb, pose(column, other, move.w), mixed);
		if (hangs) bend = between(bend, pose(below, other, move.w), mixed);
		body = between(body, pose(2.0, other, move.w), mixed);
		whole = between(whole, pose(0.0, other, move.w), mixed);
		shift = mix(shift, lowered(pose(1.0, other, move.w).xyz), mixed);
	}

	// The left arm holds the torch up before the shoulder, and only sways with whatever the rest of the body does.
	if (lit && upper == 2 && lost < 1.5) {
		limb = between(normalize(limb), vec4(0.14, -0.051, 0.339, 0.929), 0.88);
		if (hangs) bend = between(normalize(bend), vec4(0.0, 0.0, 0.682, 0.732), 0.94);
	}

	// The forearm or shin about its elbow or knee, the limb about its joint, then everything with the body, then
	// the whole figure about the spot between its feet.
	vec3 p = VERTEX, n = NORMAL;
	// A lost leg ends at the knee in a wooden peg: the left shin drawn thin. A lost arm ends at the elbow: the left
	// forearm, and whatever that hand carried, is drawn to nothing there.
	wooden = part == 8 && mod(lost, 2.0) > 0.5 ? 1.0 : 0.0;
	if (wooden > 0.5) p.xz = pivot[8].xz + (p.xz - pivot[8].xz) * 0.3;
	if (part == 6 && lost > 1.5) p = pivot[6];
	// Under a hood that is up, whatever stands out from the head is pressed in: hair, and the brim of a hat.
	bool hooded = COLOR.a < 0.5 && hood_wide.x > 0.0, hood = carried > 14.5, brand = carried > 13.5 && !hood;
	torch = brand ? UV2.y : 0.0;
	glows = !brand && UV2.y > 7.5 ? 1.0 : 0.0;
	if (brand && torch > 5.5) {
		// The flame licks about, more the higher up it is.
		float t = TIME * 9.0 + float(INSTANCE_ID) * 1.7 + UV.y * 9.0;
		p += vec3(0.0, sin(t) + 0.5 * sin(t * 2.3), cos(t * 1.3)) * UV.y * 0.16;
	}
	if (hooded && part == 1 && !hood) {
		vec3 from = (p - hood_at) / hood_wide;
		p = hood_at + hood_wide * from / max(1.0, length(from));
	}
	if (hangs) {
		bend = normalize(bend);
		p = pivot[part] + turned(bend, p - pivot[part]);
		n = turned(bend, n);
	}
	if (upper > 0) {
		limb = normalize(limb);
		p = pivot[upper] + turned(limb, p - pivot[upper]);
		n = turned(limb, n);
	}
	if (skirted > 0.0 && (upper == 4 || upper == 5)) {
		// The legs keep inside the cloth down to the hem, unless they are bent far, as in sitting.
		float low = clamp(0.83 * skirted - p.y, 0.0, skirted) , keep = smoothstep(0.84, 0.92, abs(limb.w)) * smoothstep(0.12 * skirted, 0.24 * skirted, p.y);
		float out_by = length(p.xz / vec2(0.23 * skirted + 0.2 * low, 0.27 * skirted + 0.22 * low));
		p.xz /= mix(1.0, max(1.0, out_by), keep);
	}
	body = normalize(body);
	whole = normalize(whole);
	p = turned(whole, pivot[0] + turned(body, p - pivot[0])) + shift;
	n = turned(whole, turned(body, n));
	// Whatever is not in hand just now shrinks to nothing.
	bool own = carried > 12.5 && !hood && !brand;      // the tool a trade was modelled with, put away while there is something else in hand
	if (hood ? !hooded : brand ? !lit || lost > 1.5 : own ? abs(held - 13.0) < 0.5 : carried > 0.5 && abs(carried - held) > 0.5) p = shift;
	rimed = clamp(n.y * 0.9 + 0.35, 0.0, 1.0);
	if (frost > 0.0 && p.y > 0.15) p.xz += vec2(sin(TIME * 41.0 + float(INSTANCE_ID)), sin(TIME * 33.0 + float(INSTANCE_ID) * 2.0)) * 0.006 * frost;
	VERTEX = p + rise_in(MODEL_MATRIX, rise_at(MODEL_MATRIX[3].xz));
	NORMAL = n;

	float marks = brand ? 0.0 : UV2.y > 7.5 ? 0.0 : floor(UV2.y + 0.5), town = floor(marks / 2.0);
	dyed = vec2(max(marks - town * 2.0, dye_all), town);
	// Colours are given as they look. The renderers that light in linear colour need them turned; the older one does not.
	tint = OUTPUT_IS_SRGB ? COLOR.rgb : pow(COLOR.rgb, vec3(2.2));
	if (hood) tint *= 0.72;      // thicker cloth than the rest, and darker for it
}

void fragment() {
	vec3 c = texture(atlas, UV).rgb;
	// The brightening is a number for linear colour too, so it is turned the other way for the older renderer.
	float gain = OUTPUT_IS_SRGB ? pow(cloth_gain, 1.0 / 2.2) : cloth_gain;
	vec2 cloth = masked > 0.5 ? texture(mask, UV).rg : dyed;
	vec3 dye = mix(mix(vec3(1.0), tint * gain, cloth.x), livery * gain, cloth.y);
	ALBEDO = wooden > 0.5 ? vec3(0.2, 0.13, 0.08) : c * dye;
	ROUGHNESS = 0.9;
	SPECULAR = 0.0;       // no shine: everything is painted, metal too
	// A darker line where a shape turns away, as the painter would draw round it.
	ALBEDO *= 1.0 - 0.55 * smoothstep(0.62, 0.92, 1.0 - abs(dot(normalize(NORMAL), VIEW)));
	if (frost > 0.0) {
		float speck = 0.5 + 0.25 * (sin(UV.x * 1700.0 + 3.0 * sin(UV.y * 610.0)) + sin(UV.y * 1900.0 + 3.0 * sin(UV.x * 530.0)));
		ALBEDO = mix(ALBEDO, ALBEDO * vec3(0.8, 0.9, 1.15), frost * 0.8);      // the blood gone out of them
		ALBEDO = mix(ALBEDO, vec3(0.62, 0.70, 0.80), frost * 0.75 * smoothstep(0.3, 1.15, rimed + (speck - 0.5) * 0.18));
	}
	if (glows > 0.5) EMISSION = vec3(1.0, 0.58, 0.2) * 1.5 * smoothstep(0.06, 0.24, c.r - c.b);      // the panes are the only yellow on it
	if (torch > 2.5) {
		ALBEDO = torch < 3.5 ? vec3(0.23, 0.15, 0.09) : torch < 4.5 ? vec3(0.06, 0.045, 0.035) : torch < 5.5 ? vec3(0.14, 0.14, 0.15) : vec3(0.0);
		if (torch > 5.5) EMISSION = torch > 6.5 ? vec3(1.0, 0.78, 0.32) * 2.2 : mix(vec3(1.0, 0.42, 0.08), vec3(0.8, 0.12, 0.02), clamp(UV.y * 2.6, 0.0, 1.0)) * 1.8;
	}
}

// The light and shade of the folds is in the paint already. The sun only tells a lit side from a shaded one, softly, so that nobody looks like a ball of clay.
void light() {
	DIFFUSE_LIGHT += (0.12 + 0.72 * smoothstep(0.30, 0.62, dot(NORMAL, LIGHT) * 0.5 + 0.5)) * ATTENUATION * LIGHT_COLOR / PI;
}
