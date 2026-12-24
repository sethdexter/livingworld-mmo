// One shader for every building, person and prop: flat vertex colours, tinted per instance.
shader_type spatial;
render_mode cull_disabled;

uniform float rough = 0.85;
uniform vec3 second_color : source_color = vec3(0.55, 0.4, 0.33);
uniform vec3 ember_color : source_color = vec3(1.0, 0.5, 0.1);
uniform float glow = 0.0;
// For someone on foot among trees: where they stand (x, z), then how near a tree must be for its leaves to be left
// out altogether, and how far for them to be whole. Nothing is left out while the last number is 0.
uniform vec4 clearing = vec4(0.0);
varying float flag;
varying float ember;
varying float gone;

void vertex() {
	flag = UV.x; ember = UV.y;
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
	// Colours are given as they look. The renderers that light in linear colour need them turned; the older one does not.
	vec3 c = mix(OUTPUT_IS_SRGB ? COLOR.rgb : pow(COLOR.rgb, vec3(2.2)), second_color, flag);
	ALBEDO = c * (1.0 - ember);
	ROUGHNESS = rough;
	SPECULAR = 0.35;
	EMISSION = c * glow + ember_color * ember * 3.0;
}
