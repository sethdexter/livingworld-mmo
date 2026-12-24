// The people and trolls. Each kind is one mesh drawn thousands of times, and its arms and legs swing about
// their joints here, on the graphics card, so a crowd walks without anything being worked out per limb.
shader_type spatial;
render_mode cull_disabled;

uniform sampler2D atlas : source_color, filter_linear_mipmap, repeat_disable;
uniform vec3 pivot[6];              // where the body, head, arms and legs turn, in the figure's own space
uniform float cloth_gain = 1.0;

varying float mask;
varying vec3 tint;

// Turns a point about the axis that runs from one side of the body to the other. The figure faces +X.
vec3 swing(vec3 p, vec3 about, float angle) {
	float c = cos(angle), s = sin(angle);
	vec3 d = p - about;
	return about + vec3(d.x * c - d.y * s, d.x * s + d.y * c, d.z);
}

void vertex() {
	// Per person: the colour of their clothes, and how they move just now: where they are in their stride,
	// how long the stride is, and how far the right and the left arm are raised.
	int part = int(UV2.x + 0.5);
	vec4 move = INSTANCE_CUSTOM;
	float stride = sin(move.x) * move.y;
	float angle = 0.0;
	if (part == 2) angle = -0.55 * stride + move.w;
	else if (part == 3) angle = 0.55 * stride + move.z;
	else if (part == 4) angle = 0.65 * stride;
	else if (part == 5) angle = -0.65 * stride;
	if (part >= 2) {
		VERTEX = swing(VERTEX, pivot[part], angle);
		NORMAL = swing(NORMAL, vec3(0.0), angle);
	}
	mask = UV2.y;
	tint = pow(COLOR.rgb, vec3(2.2));
}

void fragment() {
	vec3 c = texture(atlas, UV).rgb;
	ALBEDO = c * mix(vec3(1.0), tint * cloth_gain, mask);
	ROUGHNESS = 0.9;
	SPECULAR = 0.2;
}
