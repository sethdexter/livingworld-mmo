// Footprints: each a flat patch laid on the ground that darkens what is under it. Treads.cs says where and when.
shader_type spatial;
render_mode blend_mix, specular_disabled, depth_draw_never, cull_disabled, shadows_disabled;
#include "res://rise.gdshaderinc"

uniform sampler2D land : filter_linear, repeat_disable;        // alpha is 1 for water
uniform sampler2D worn_near : filter_linear, repeat_disable;   // where the ground is trodden bare, as land.gdshader has it
uniform vec4 near_box = vec4(0.0);
uniform float span = 16000.0;
uniform float now = 0.0;
uniform float lasts = 150.0;
uniform float wet = 0.0;
global uniform float snow_lies;
varying float deep;               // how dark it is
varying vec2 kind;                // a left foot; a bare one, with toes

void vertex() {
	vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz, middle = MODEL_MATRIX[3].xyz;
	vec2 p = vec2(middle.x, -middle.z), at = (p - near_box.xy) / max(near_box.zw, vec2(1.0));
	float bare = near_box.z > 0.0 && all(greaterThan(at, vec2(0.0))) && all(lessThan(at, vec2(1.0))) ? smoothstep(0.07, 0.42, textureLod(worn_near, at, 0.0).r) : 0.0;
	float dry = 1.0 - smoothstep(0.2, 0.26, textureLod(land, (p + span * 0.5) / span, 0.0).a);
	deep = dry * mix(0.18 + 0.4 * snow_lies, 0.32 + 0.12 * wet, bare) * smoothstep(lasts, lasts * 0.4, now - INSTANCE_CUSTOM.x);
	kind = INSTANCE_CUSTOM.yz;
	VERTEX += rise_in(MODEL_MATRIX, rise_at(world.xz) + 0.03);
	if (deep <= 0.0) VERTEX = vec3(0.0);
}

float oval(vec2 p, vec2 at, vec2 wide) { return 1.0 - smoothstep(0.72, 1.05, length((p - at) / wide)); }

void fragment() {
	// Across from -1 to 1, the inner side of the foot positive; along from -1 at the heel to 1 at the toe.
	vec2 p = vec2((UV.x * 2.0 - 1.0) * (kind.x > 0.5 ? -1.0 : 1.0), UV.y * 2.0 - 1.0);
	float sole = oval(p, vec2(0.04, 0.3), vec2(0.8, 0.62)), heel = oval(p, vec2(-0.04, -0.62), vec2(0.62, 0.34)), print = max(sole, heel);
	if (kind.y > 0.5) {
		print = max(oval(p, vec2(0.0, 0.1), vec2(0.72, 0.5)), oval(p, vec2(-0.05, -0.5), vec2(0.58, 0.45)));
		for (int i = 0; i < 4; i++) print = max(print, oval(p, vec2(0.6 - 0.4 * float(i), 0.82 - 0.05 * float(i * i)), vec2(0.2, 0.16)));
	}
	ALBEDO = mix(vec3(0.06, 0.045, 0.032), vec3(0.16, 0.20, 0.28), snow_lies);
	ROUGHNESS = 1.0;
	ALPHA = print * deep;
}
