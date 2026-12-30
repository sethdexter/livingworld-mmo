// A thing that lies or flies about: painted as the people are, a darker line where it turns away and a lit side told softly from a shaded one, and no shine.
shader_type spatial;
render_mode cull_disabled;
uniform sampler2D atlas : source_color, filter_linear_mipmap, repeat_disable;
uniform vec3 tint : source_color = vec3(1.0);
uniform vec3 glow : source_color = vec3(0.0);
void fragment() {
	vec3 c = texture(atlas, UV).rgb * tint;
	ALBEDO = c * (1.0 - 0.55 * smoothstep(0.62, 0.92, 1.0 - abs(dot(normalize(NORMAL), VIEW))));
	EMISSION = glow * (0.4 + c); ROUGHNESS = 0.9; SPECULAR = 0.0;
}
void light() {
	DIFFUSE_LIGHT += (0.12 + 0.72 * smoothstep(0.30, 0.62, dot(NORMAL, LIGHT) * 0.5 + 0.5)) * ATTENUATION * LIGHT_COLOR / PI;
}
