// How high the ground stands at a spot, in metres. The rules of the game and its walls are worked out on flat ground; every
// shader lifts what it draws by this, so a figure, a house and the hill under them all rise together. Rise.cs keeps the
// pictures read here and does the same sums, for lights, the camera and the mouse.
global uniform highp sampler2D rise_land;      // the whole land, a dot for every 10 m
global uniform highp sampler2D rise_near;      // round the camera, a dot for every 2 m: what houses and bridges have levelled
global uniform highp vec4 rise_box;            // west and south edge of the near picture, its width, and the width of the land; no land, no hills

float rise_blend(highp sampler2D from, vec2 at) {
	ivec2 most = textureSize(from, 0) - 1, i = ivec2(floor(at));
	vec2 f = at - floor(at);
	float a = texelFetch(from, clamp(i, ivec2(0), most), 0).r, b = texelFetch(from, clamp(i + ivec2(1, 0), ivec2(0), most), 0).r;
	float c = texelFetch(from, clamp(i + ivec2(0, 1), ivec2(0), most), 0).r, d = texelFetch(from, clamp(i + ivec2(1, 1), ivec2(0), most), 0).r;
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

// Below the sea it is less than nothing.
float rise_deep(vec2 xz) {
	if (rise_box.w <= 0.0) return 0.0;
	vec2 p = vec2(xz.x, -xz.y);
	float up = rise_blend(rise_land, (p + rise_box.w * 0.5) / 10.0 - 0.5);
	vec2 q = p - rise_box.xy;
	if (all(greaterThan(q, vec2(2.0))) && all(lessThan(q, vec2(rise_box.z - 2.0)))) up += rise_blend(rise_near, q / 2.0 - 0.5);
	return up;
}
global uniform highp sampler2D water_lies;     // how high the top of the water stands, a dot for every 20 m: nothing where there is none, and at sea
float rise_water(vec2 xz) { return rise_box.w <= 0.0 ? 0.0 : rise_blend(water_lies, (vec2(xz.x, -xz.y) + rise_box.w * 0.5) / 20.0 - 0.5); }
// The ground as it lies, before anything was levelled: `wet` is how far a spot belongs to a river, and there the bed goes on under a bridge.
float rise_bed(vec2 xz, float wet) {
	float up = rise_deep(xz), over = smoothstep(0.16, 0.30, wet);
	if (over <= 0.0 || rise_box.w <= 0.0) return up;
	// Only where the water stands over it: the dry bank is built up to the end of the bridge.
	float bed = rise_blend(rise_land, (vec2(xz.x, -xz.y) + rise_box.w * 0.5) / 10.0 - 0.5);
	return mix(up, bed, over * smoothstep(-0.15, 0.15, rise_water(xz) - bed));
}
float rise_at(vec2 xz) { return max(rise_deep(xz), 0.0); }

// The same lift in the measure of something that is itself turned and scaled.
vec3 rise_in(mat4 model, float up) { return vec3(model[0].y, model[1].y, model[2].y) * up / max(dot(model[1].xyz, model[1].xyz), 1e-6); }
