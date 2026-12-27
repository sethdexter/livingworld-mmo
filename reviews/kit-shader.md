# Kit shader review

1. **Packed size can decode to a different width or storey count** (`godot/kit.gdshader:59`, `godot/Houses.cs:45`, `src/LivingWorld.Sim/Wonk.cs:28`). A fractional half-width can lose precision when added to `32 * storeys`. A half-width of `31.999998092651367` with one storey rounds to `64` in the buffer, which the shader decodes as zero width and two storeys. The CPU uses the dimensions passed to its constructor. If the kit permits widths near the packing boundary or requires arbitrary fractional widths to agree, pass width and storeys separately. If the kit uses a bounded width grid, enforce that grid and pass the same decoded dimensions to `Wonk`.
2. **The CPU and GPU bend formulas can round differently** (`src/LivingWorld.Sim/Wonk.cs:51`, `godot/kit.gdshader:29`). The CPU lerp evaluates `a + (b - a) * t`, while shader `mix` is defined as `a * (1 - t) + b * t`. The results can differ in float32 even with identical inputs. Use the same explicit lerp expression on both sides and compare positions with a tolerance for GPU contraction and `sin`/`cos` differences. If bitwise identity is required, compute bent positions once and share them.

**MultiMesh buffer and vertex color** — none found. The 3D Forward+ stride is 20 floats in the order written by `Batch.Put` (12 transform, 4 color, 4 custom). With no mesh vertex colors, vertex `COLOR` receives the instance float values without sRGB conversion or clamping. Values such as `1000` and `-1` survive.

**Remaining shader checks** — none found. The unsigned literals and wraparound match the CPU hash, the documented seed range makes the float-to-uint cast safe, and both `smoothstep` calls use edges `0` and `1`. The tangent axis avoids a zero cross product for a valid mesh normal. Normal reconstruction requires a nondegenerate bent tangent pair. The shadow depth pass honors `discard` using the interpolated height and built varyings.

**Remaining CPU/GPU parity checks** — none found. The hash constants, shifts, sample indices, bend constants, signs, and remaining expression order agree given the same dimensions and seed.

Changed file `reviews/kit-shader.md`.
