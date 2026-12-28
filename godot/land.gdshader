// The wider land: meadow, forest, heath, marsh, rock and water from the simulation's own map, and on top of it
// the ground people have worn bare by walking. Nothing here is laid out by hand.
shader_type spatial;

uniform sampler2D land : filter_linear, repeat_disable;        // colour of each 20 m cell; alpha is 1 for water
uniform sampler2D trees : filter_linear, repeat_disable;       // how much wood stands on each cell
uniform sampler2D worn_far : filter_linear, repeat_disable;    // the whole land, coarse
uniform sampler2D worn_near : filter_linear, repeat_disable;   // round the camera, 2 m cells
uniform vec4 near_box = vec4(0.0);                             // west, south, and how far it reaches east and north
uniform float span = 16000.0;
uniform float season = 0.0;
uniform vec4 eyes = vec4(0.0);                                 // where somebody on foot stands, and how much they need eyes used to the dark
uniform vec3 sky_on = vec3(0.0);                                // how wet the ground is, how white with frost, and how burnt by a dry summer
varying vec3 world;

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	vec2 p = vec2(world.x, -world.z);
	// Edges between kinds of ground wander, so no square of the map shows.
	vec2 wob = (vec2(noise(p * 0.013), noise(p * 0.013 + 7.0)) - 0.5) * 46.0 + (vec2(noise(p * 0.11), noise(p * 0.11 + 3.0)) - 0.5) * 9.0;
	vec2 uv = (p + wob + span * 0.5) / span;
	vec3 col = vec3(0.045, 0.085, 0.14);
	float water = 1.0;
	bool inside = all(greaterThan(uv, vec2(0.0))) && all(lessThan(uv, vec2(1.0)));
	if (inside) {
		vec4 l = texture(land, uv);
		col = l.rgb; water = smoothstep(0.35, 0.65, l.a);
		float wood = texture(trees, uv).r;
		// Under a wood the ground is dark litter and shade; from far off this is what makes it read as forest.
		float roof = smoothstep(0.03, 0.18, wood) * (0.75 + 0.25 * noise(p * 0.11));
		col = mix(col, vec3(0.035, 0.06, 0.035), roof * 0.92 * (1.0 - water));
	}
	float tuft = noise(p * 0.9), patchy = noise(p * 0.045);
	col *= mix(1.0, 0.86 + 0.28 * tuft, 1.0 - water) * (0.9 + 0.2 * patchy);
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
	// The weather on it: a dry summer turns the grass to straw, rain darkens the ground and stands in the ruts, and frost lies white.
	col = mix(col, vec3(0.42, 0.36, 0.2) * (0.75 + 0.5 * tuft), sky_on.z * 0.6 * (1.0 - water) * (1.0 - road));
	float puddle = sky_on.x * road * (1.0 - water) * smoothstep(0.6, 0.7, noise(p * 0.55 + 3.0));
	col = mix(col * (1.0 - 0.3 * sky_on.x * (1.0 - water)), vec3(0.3, 0.34, 0.4), puddle * 0.7);
	col = mix(col, vec3(0.55, 0.62, 0.68), sky_on.y * (1.0 - water) * (0.2 + 0.4 * tuft));
	// At night the ground close about whoever is on foot can be made out, and past that there is only the dark.
	if (eyes.w > 0.0) col = max(col, vec3(0.0)) + vec3(0.055, 0.07, 0.065) * (0.6 + 0.8 * tuft) * eyes.w * smoothstep(24.0, 5.0, distance(world.xz, eyes.xz)) * (1.0 - road);
	ALBEDO = col;
	ROUGHNESS = mix(0.96 - 0.35 * sky_on.x, 0.25, max(water, puddle));
	SPECULAR = mix(0.2, 0.6, water);
}
