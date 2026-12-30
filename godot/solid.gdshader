// One shader for every building, person and prop: flat vertex colours, tinted per instance.
shader_type spatial;
render_mode cull_disabled;
#include "res://rise.gdshaderinc"

uniform float rough = 0.85;
uniform float rises = 1.0;      // 0 for whatever has already been set down at the height of the land
uniform vec3 second_color : source_color = vec3(0.55, 0.4, 0.33);
uniform vec3 ember_color : source_color = vec3(1.0, 0.5, 0.1);
uniform float glow = 0.0;
// For someone on foot among trees: where they stand (x, z), then how near a tree must be for its leaves to be left
// out altogether, and how far for them to be whole. Nothing is left out while the last number is 0.
uniform vec4 clearing = vec4(0.0);
// From trees alone, whatever stands between the walker and the camera is left out: where the walker is (x, y, z), and how
// far round the line of sight it is clear. The foot of a trunk stays, and so does its shade.
uniform vec4 sight = vec4(0.0);
// The weather on fields and woods: how wet, how white with frost and how burnt by a dry summer.
uniform vec3 sky_on = vec3(0.0);
global uniform float snow_lies;
uniform float snowed = 0.0;     // 1 for what lies outside under the sky, 2 for fields, where it lies between the furrows too
uniform float shade = 1.0;      // below 1 for what belongs to the ground, fields and undergrowth, to be as dark as the ground is
varying vec3 spot;
varying float flag;
varying float ember;
varying float gone;
varying float faces;

void vertex() {
	faces = normalize(mat3(MODEL_MATRIX) * NORMAL).y; flag = UV.x; ember = UV.y; spot = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	if (rises > 0.5) { float up = rise_at(spot.xz); VERTEX += rise_in(MODEL_MATRIX, up); spot.y += up; }
	// Leaves are the faces whose colour has no alpha. A tree's leaves thin out all together, by how far its foot is
	// from the walker, so that treetops never stand between the walker and the camera.
	float away = distance(MODEL_MATRIX[3].xz, clearing.xy);
	gone = COLOR.a < 0.5 && clearing.w > 0.0 ? 1.0 - smoothstep(clearing.z, clearing.w, away) : 0.0;
}

void fragment() {
	if (gone > 0.0) {
		// Leaves that are left out cast no shade either, so the walker stands in a glade and can see the ground.
		float grain = IN_SHADOW_PASS ? 0.5 : fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
		if (gone > grain) discard;
	}
	if (sight.w > 0.0 && !IN_SHADOW_PASS) {
		vec3 to = CAMERA_POSITION_WORLD - sight.xyz; vec3 off = spot - sight.xyz; float along = dot(off, to) / dot(to, to);
		float near = 1.0 - smoothstep(sight.w * 0.6, sight.w, length(off - to * along));
		if (along > 0.02 && spot.y > sight.y - 0.9 && near > fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))))) discard;
	}
	// Colours are given as they look. The renderers that light in linear colour need them turned; the older one does not.
	vec3 c = mix(OUTPUT_IS_SRGB ? COLOR.rgb : pow(COLOR.rgb, vec3(2.2)), second_color, flag);
	c *= shade; float grey = dot(c, vec3(0.3, 0.5, 0.2)); c = mix(c, grey * vec3(1.5, 1.2, 0.65), sky_on.z * 0.6) * (1.0 - 0.25 * sky_on.x); c = mix(c, vec3(0.62, 0.68, 0.74), sky_on.y * 0.4);
	c = mix(c, vec3(0.41, 0.47, 0.55), min(snowed, 1.0) * snow_lies * 0.9 * smoothstep(0.45, 0.8, faces + 0.45 * max(snowed - 1.0, 0.0)) * (1.0 - ember) * (0.72 + 0.28 * sin(spot.x * 1.9 + sin(spot.z * 1.3) * 2.0) * sin(spot.z * 2.3)));
	ALBEDO = c * (1.0 - ember);
	ROUGHNESS = rough;
	SPECULAR = 0.0;
	EMISSION = c * glow + ember_color * ember * 3.0;
}
