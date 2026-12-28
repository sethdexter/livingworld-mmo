// The people and trolls. Each kind is one mesh drawn many times. Nobody has a skeleton: the body, the head, the
// arms and the legs each turn about their own joint, a forearm about its elbow and a shin about its knee, and
// how far each has turned at every moment of every movement is read from a small texture here, on the graphics
// card, so a crowd moves without anything being worked out per limb. Figures.cs writes that texture from the
// art thread's poses.
shader_type spatial;
render_mode cull_disabled;

uniform sampler2D atlas : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D clips : filter_linear, repeat_disable;       // a column for each joint, a block of rows for each movement
uniform vec3 pivot[10];             // where the body, head, arms, legs, forearms and shins turn, in the figure's own space
uniform vec3 hood_at;               // the middle of the hood, and how far from it the head may reach while it is up; nothing for whoever has none
uniform vec3 hood_wide = vec3(0.0);
uniform float cloth_gain = 1.0;
uniform float dye_all = 0.0;        // 1 for a body that takes its colour all over, as a troll's hide does
uniform vec3 livery : source_color = vec3(0.52, 0.17, 0.15);       // the town's colour, worn by its guards

uniform float over = 0.0;           // 1 for a weapon or a suit of armour, drawn over somebody

const float ROWS = 33.0;            // moments stored for each movement, as in Figures.cs

varying vec2 dyed;                  // how far this spot takes the wearer's own colour, and the town's
varying vec3 tint;

// Turns a point by a turn written as four numbers.
vec3 turned(vec4 q, vec3 v) {
	return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v);
}

// One joint at one moment of one movement. Between two stored moments the graphics card blends for us.
vec4 pose(float column, float clip, float moment) {
	vec2 size = vec2(textureSize(clips, 0));
	return textureLod(clips, vec2((column + 0.5) / size.x, (clip * ROWS + 0.5 + clamp(moment, 0.0, 1.0) * (ROWS - 1.0)) / size.y), 0.0);
}

// Part of the way from one turn to another, by the shorter way round.
vec4 between(vec4 a, vec4 b, float part) {
	return mix(a, b * (dot(a, b) < 0.0 ? -1.0 : 1.0), part);
}

// How far a shaft is laid level in a movement: Thrust, Guard and Fork, numbered as in Figures.cs. A thrust starts and ends with it upright.
float levelled(float clip, float moment) {
	return clip == 11.0 ? smoothstep(0.0, 0.22, moment) * (1.0 - smoothstep(0.8, 1.0, moment)) : clip == 12.0 || clip == 14.0 ? 1.0 : 0.0;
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
	float first = floor(move.x + 0.5), held = floor(first / 64.0), clip = first - held * 64.0;
	float second = floor(move.z + 0.5), steps = floor(second / 64.0), other = second - steps * 64.0;
	float mixed = steps / 31.0;

	float column = float(upper) + 2.0, below = float(part) + 2.0;
	vec4 limb = pose(column, clip, move.y), body = pose(2.0, clip, move.y), whole = pose(0.0, clip, move.y);
	vec4 bend = hangs ? pose(below, clip, move.y) : vec4(0.0, 0.0, 0.0, 1.0);
	vec3 shift = pose(1.0, clip, move.y).xyz;
	if (mixed > 0.0) {
		limb = between(limb, pose(column, other, move.w), mixed);
		if (hangs) bend = between(bend, pose(below, other, move.w), mixed);
		body = between(body, pose(2.0, other, move.w), mixed);
		whole = between(whole, pose(0.0, other, move.w), mixed);
		shift = mix(shift, pose(1.0, other, move.w).xyz, mixed);
	}

	// The forearm or shin about its elbow or knee, the limb about its joint, then everything with the body, then
	// the whole figure about the spot between its feet.
	vec3 p = VERTEX, n = NORMAL;
	float marks = floor(UV2.y + 0.5);
	// A spear or a hay fork is carried upright and laid level to be used, about the hand that holds it.
	if (marks > 3.5) {
		float level = mix(levelled(clip, move.y), levelled(other, move.w), mixed);
		vec3 grip = pivot[7] + vec3(0.03, -0.345, 0.012), r = p - grip;
		r.z -= 0.13 * r.y * level;
		float s = sin(level * 1.5708), c = cos(level * 1.5708);
		p = grip + vec3(r.x * c + r.y * s, r.y * c - r.x * s, r.z);
		n = vec3(n.x * c + n.y * s, n.y * c - n.x * s, n.z);
	}
	// Under a hood that is up, whatever stands out from the head is pressed in: hair, and the brim of a hat.
	bool hooded = COLOR.a < 0.25, hood = carried > 14.5;
	if (COLOR.a < 0.75 && hood_wide.x > 0.0 && part == 1 && !hood) {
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
	body = normalize(body);
	whole = normalize(whole);
	p = turned(whole, pivot[0] + turned(body, p - pivot[0])) + shift;
	n = turned(whole, turned(body, n));
	// Whatever is not in hand just now shrinks to nothing.
	if (hood ? !hooded : carried > 0.5 && abs(carried - held) > 0.5) p = shift;
	VERTEX = p;
	NORMAL = n;

	if (over > 0.5 && hooded && part == 1) p = shift;       // a hood goes over the clothes and hides the helmet
	VERTEX = p;
	float town = mod(floor(marks / 2.0), 2.0);
	dyed = vec2(max(mod(marks, 2.0), dye_all), town);
	// Colours are given as they look. The renderers that light in linear colour need them turned; the older one does not.
	tint = OUTPUT_IS_SRGB ? COLOR.rgb : pow(COLOR.rgb, vec3(2.2));
	if (hood) tint *= 0.72;      // thicker cloth than the rest, and darker for it
}

void fragment() {
	vec3 c = texture(atlas, UV).rgb;
	// The brightening is a number for linear colour too, so it is turned the other way for the older renderer.
	float gain = OUTPUT_IS_SRGB ? pow(cloth_gain, 1.0 / 2.2) : cloth_gain;
	vec3 dye = mix(mix(vec3(1.0), tint * gain, dyed.x), livery * gain, dyed.y);
	ALBEDO = c * dye;
	ROUGHNESS = 0.9;
	SPECULAR = 0.2;
}
