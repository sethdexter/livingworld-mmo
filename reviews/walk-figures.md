Only file changed was [reviews/walk-figures.md](H:/projects/livingworld-mmo/prototype/reviews/walk-figures.md).

1. `godot/Crowd.cs:175–193`, `godot/figure.gdshader:24–25` (certain). Compatibility packs `INSTANCE_CUSTOM` as half floats. Around a walker ID of 10,000, the unwrapped phase is already about 16,180 radians, where adjacent half floats are 8 radians apart. The limbs freeze and jump while the CPU-driven hop remains smooth.  
   Fix — wrap the phase to one revolution in double precision before casting and uploading it. Use the same wrapped phase for the hop. [Godot 4.7.2 Compatibility packing](https://github.com/godotengine/godot/blob/4.7.2-stable/drivers/gles3/storage/mesh_storage.cpp#L1896-L1900)

2. `godot/Figures.cs:36–46` (certain). If a named limb is a transform-only parent with separate meshes for the limb and tool, both meshes get the correct part number, but the pivot stays at the figure origin. The limb and tool then swing around the figure origin. A tool placed beside the limb under the figure root instead fails the part lookup and aborts loading.  
   Fix — resolve joint transforms from the named nodes themselves and validate each animated part's joint. Put tool meshes under an explicit hand or limb attachment.

3. `godot/Crowd.cs:26–27, 52` (certain). The custom AABB is set on the scene node, so the MultiMesh resource still recalculates its own bounds from instance transforms on upload. The scene node's 80,000-by-80,000 footprint also prevents Godot from culling off-screen subsets of a batch.  
   Fix — batch by kind and spatial cell, and set `MultiMesh.CustomAabb` to each cell's bounds padded for scaled figures, swung limbs and held tools. [Godot 4.7.2 bounds update](https://github.com/godotengine/godot/blob/4.7.2-stable/servers/rendering/renderer_rd/storage_rd/mesh_storage.cpp#L1961-L1967) · [MultiMesh culling](https://docs.godotengine.org/en/stable/classes/class_multimesh.html#description)

4. `godot/Crowd.cs:33, 51–53` (certain). Each nonempty batch marshals and uploads its entire allocated capacity every frame, including unused slots. The reused managed array still incurs a native allocation and copy. Ten thousand instances require at least 800 kB of marshalled data per frame before spare capacity.  
   Fix — keep batch capacity close to occupancy with hysteresis, and skip uploads for batches whose data is unchanged. [Godot 4.7.2 C# marshalling](https://github.com/godotengine/godot/blob/4.7.2-stable/modules/mono/glue/GodotSharp/GodotSharp/Core/NativeInterop/Marshaling.cs#L477-L482)

5. `godot/figure.gdshader:36–41`, `godot/Crowd.cs:39, 68–75` (certain across renderers). Godot passes the raw instance colour to the shader. The shader applies a linearized tint to `ALBEDO` even in Compatibility, which expects sRGB albedo and decodes it for lighting. This darkens cloth relative to Forward+ and Mobile.  
   Fix — define the palette's colour space and convert sRGB palette values once on the CPU. Multiply the tint and atlas in linear space, then encode the final albedo as sRGB when `OUTPUT_IS_SRGB` is true. [Godot instance colour](https://github.com/godotengine/godot/blob/4.7.2-stable/servers/rendering/renderer_rd/shaders/forward_clustered/scene_forward_clustered.glsl#L301-L305) · [Spatial shader colour space](https://docs.godotengine.org/en/stable/tutorials/shaders/shader_reference/spatial_shader.html#vertex-built-ins)

6. `godot/Crowd.cs:182–199` (certain). Work and combat angles come from global sine waves. A one-off chop can enter at any point in its swing, repeat while the flag is set, or snap back when the flag clears. The walking branch also suppresses the action whenever `moving` is true.  
   Fix — sample the pose from elapsed time since each action started, finish it after one cycle, and blend its arm angles with locomotion before packing the custom data.

7. `godot/Figures.cs:40–75`, `godot/Crowd.cs:135–148` (certain). Every tool mesh in the figure is baked into all instances of that kind. Builders, smiths, woodcutters and miners share one mesh, so they cannot choose a job-specific tool or show empty hands when the tool is put away.  
   Fix — use batches keyed by figure and equipped tool, or batch tools separately using the same hand transform as the figure.

8. `godot/Figures.cs:47–64`, `godot/figure.gdshader:4` (certain for scaled assets). A non-uniformly scaled part or tool gets incorrect baked normals from `Basis * normal`. A mirrored part reverses its triangle winding, which can flip its lighting even with culling disabled.  
   Fix — transform normals by the inverse transpose and reverse each triangle's indices when the baked basis has a negative determinant.

Checked — the 20-float row-major layout and custom channels agree, the +Z-to-+X turn preserves winding, the shader swings normals with the limbs, and Godot retains the vertex deformation for shadow rendering. [Buffer layout](https://docs.godotengine.org/en/stable/classes/class_renderingserver.html#class-renderingserver-method-multimesh-set-buffer) · [Godot shadow material selection](https://github.com/godotengine/godot/blob/4.7.2-stable/servers/rendering/renderer_rd/forward_clustered/scene_shader_forward_clustered.h#L274-L276)
