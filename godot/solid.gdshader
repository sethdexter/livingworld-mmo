// One shader for every building, person and prop: flat vertex colours, tinted per instance.
shader_type spatial;
render_mode cull_disabled;

uniform float rough = 0.85;
uniform vec3 second_color : source_color = vec3(0.55, 0.4, 0.33);
uniform vec3 ember_color : source_color = vec3(1.0, 0.5, 0.1);
uniform float glow = 0.0;
varying float flag;
varying float ember;

void vertex() { flag = UV.x; ember = UV.y; }

void fragment() {
	vec3 c = mix(pow(COLOR.rgb, vec3(2.2)), second_color, flag);
	ALBEDO = c * (1.0 - ember);
	ROUGHNESS = rough;
	SPECULAR = 0.35;
	EMISSION = c * glow + ember_color * ember * 3.0;
}
