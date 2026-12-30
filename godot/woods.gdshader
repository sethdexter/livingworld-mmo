// Trees, bushes and what grows under them, out of assets/v1/folk/woods.py: painted leaves in sprays, bark, blades. The colour of a corner says
// how light it is painted (r), how far the wind moves it (g), whether it turns in autumn and falls (b), and leaves have no alpha.
shader_type spatial;
render_mode cull_disabled;

uniform sampler2D atlas : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform float shade = 0.8;
uniform float season = 1.0;     // 0 spring, 1 summer, 2 autumn, 3 winter
uniform float wind = 1.0;
uniform vec3 sky_on = vec3(0.0);        // how wet, how white with frost, how burnt by a dry summer
// Whatever stands between the walker and the camera is left out: where the walker is, and how far round the line of sight it is clear.
uniform vec4 sight = vec4(0.0);
// For a tree that falls: where it stands and how far its leaves have come back, as in solid.gdshader.
global uniform float snow_lies;
uniform vec4 clearing = vec4(0.0);
varying vec3 spot;
varying flat float whose;       // each plant's own number, for its own colour
varying float gone;
varying float up;                // how far a face looks up

float grain(vec2 at) { return fract(52.9829189 * fract(dot(at, vec2(0.06711056, 0.00583715)))); }

void vertex() {
	vec3 foot = MODEL_MATRIX[3].xyz; spot = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; whose = fract(sin(dot(floor(foot.xz * 4.0), vec2(12.9898, 78.233))) * 43758.5453);
	up = normalize(mat3(MODEL_MATRIX) * NORMAL).y;
	// The whole crown leans with a gust that travels over the land, and every spray shivers by itself.
	float gust = sin(TIME * 0.9 + foot.x * 0.05 + foot.z * 0.07 + whose * 2.0) * 0.6 + sin(TIME * 0.37 + foot.x * 0.021) * 0.4;
	vec3 blown = vec3(0.10 * gust + 0.035 * sin(TIME * 2.6 + UV2.x * 40.0), 0.03 * sin(TIME * 3.1 + UV2.x * 60.0), 0.06 * gust + 0.03 * cos(TIME * 2.2 + UV2.x * 50.0)) * COLOR.g * wind;
	VERTEX += (blown * mat3(MODEL_MATRIX)) / max(dot(MODEL_MATRIX[1].xyz, MODEL_MATRIX[1].xyz), 1e-6); spot += blown;
	gone = COLOR.a < 0.5 && clearing.w > 0.0 ? 1.0 - smoothstep(clearing.z, clearing.w, distance(foot.xz, clearing.xy)) : 0.0;
}

void fragment() {
	bool leaf = COLOR.a < 0.5; vec4 paint = texture(atlas, UV); float turns = leaf ? COLOR.b : 0.0;
	// Far off a spray is only a few dots: what is left of it is kept fuller, or woods would grow thin with distance.
	vec2 dots = UV * vec2(textureSize(atlas, 0)); float far = max(0.0, 0.5 * log2(max(dot(dFdx(dots), dFdx(dots)), dot(dFdy(dots), dFdy(dots))) + 1e-6));
	if (leaf && paint.a * (1.0 + 0.30 * far) < 0.45) discard;
	if (gone > (IN_SHADOW_PASS ? 0.5 : grain(FRAGCOORD.xy))) discard;
	if (sight.w > 0.0 && !IN_SHADOW_PASS) {
		vec3 to = CAMERA_POSITION_WORLD - sight.xyz; vec3 off = spot - sight.xyz; float along = dot(off, to) / dot(to, to);
		float near = 1.0 - smoothstep(sight.w * 0.6, sight.w, length(off - to * along));
		if (along > 0.02 && spot.y > sight.y - 0.9 && near > grain(FRAGCOORD.xy)) discard;
	}
	// The sun comes through a crown in spots: its dark inside and two sprays in three throw no shade.
	if (leaf && IN_SHADOW_PASS && (UV2.x > 1.5 || fract(UV2.x * 13.7) > 0.30)) discard;
	// In winter most leaves are down; a few brown ones hang on.
	if (season > 2.5 && turns > 0.5 && (UV2.x > 1.5 || fract(UV2.x * 7.31 + whose) > 0.05)) discard;
	vec3 c = paint.rgb; float light = dot(c, vec3(0.3, 0.55, 0.15));
	if (turns > 0.5) {
		// No two trees are of quite the same green; in autumn each goes its own way, some early, some hardly at all.
		c *= mix(vec3(0.86, 0.94, 1.05), vec3(1.16, 1.04, 0.80), whose);
		if (season < 0.5) c = mix(c, light * vec3(1.15, 1.55, 0.55), 0.35);
		else if (season > 1.5) { vec3 dry = mix(vec3(1.75, 1.05, 0.34), vec3(1.65, 0.68, 0.32), smoothstep(0.35, 0.9, fract(whose * 5.7))); c = mix(c, light * dry, season > 2.5 ? 0.8 : clamp(0.35 + 0.75 * fract(whose * 3.3) + 0.25 * (UV2.x - 0.5), 0.0, 0.95)); }
	} else c *= 0.92 + 0.16 * whose;
	c *= COLOR.r * 1.3 * shade; float grey = dot(c, vec3(0.3, 0.5, 0.2));
	c = mix(c, grey * vec3(1.5, 1.2, 0.65), sky_on.z * 0.6) * (1.0 - 0.25 * sky_on.x); c = mix(c, vec3(0.62, 0.68, 0.74), sky_on.y * (leaf ? 0.45 : 0.25));
	// Snow lies on whatever looks up, thickest on the strokes that catch the light, so that leaves still show dark between.
	if (snow_lies > 0.0) {
		float lies = leaf ? 1.0 - (0.35 + 0.6 * snow_lies) * smoothstep(0.62, 0.95, up * 0.75 + 0.45 * COLOR.r + 2.6 * light - 0.75 * (1.0 - snow_lies) - 0.10) : smoothstep(0.70, 0.45, up + 0.25 * snow_lies + 0.4 * light - 0.10);
		c = mix(vec3(0.42, 0.48, 0.56) * (0.62 + 2.2 * min(light, 0.25)), c, lies);
	}
	// Leaves are lit as the crown they belong to is, from whichever side they are seen.
	if (leaf && !FRONT_FACING) NORMAL = -NORMAL;
	ALBEDO = c; ROUGHNESS = 0.95; SPECULAR = 0.0;
}
void light() { DIFFUSE_LIGHT += (0.16 + 0.84 * smoothstep(0.22, 0.72, dot(NORMAL, LIGHT) * 0.5 + 0.5)) * ATTENUATION * LIGHT_COLOR / PI; }
