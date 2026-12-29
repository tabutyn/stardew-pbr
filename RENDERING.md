# Rendering performance audit

## Why depth came back to the CPU

The earlier renderer used instanced draws to fill a depth buffer, then transferred the whole changed atlas to a managed float array. The CPU compared each visible point with that depth, shaded it, packed two RGBA images and sent them back to MonoGame. That transfer also made the caller wait for the driver. The depth comparison code now lives in [the test harness](tests/DepthComparison.cs).

## Current path

| Stage | Execution | Reuse and remaining cost |
| --- | --- | --- |
| Map capture and model selection | Game thread and CPU workers | Reads native art and metadata. The capture path and initial sprite masks still access pixels on the CPU. |
| Geometry | CPU assembly, persistent GPU buffers | Landscape batches and repeated instances share indexed meshes. Poses choose a model and transform. |
| Visibility and materials | CPU | The native camera uses registered sprite surfaces. Orbit still rasterizes material visibility and pick depth on the CPU. Changed receiver bands upload to a floating-point texture. |
| Shadows | GPU | Static and moving sunlight and cursor depth cache independently. A moving cursor updates nearby cubes. Each point renders six faces at 128 by 128. Fixture cubes use 96 by 96. |
| Light and composition | GPU | A shader computes occlusion, diffuse light, roughness highlights and additive emission. It writes directly into MonoGame textures. GPU fences order the two contexts. Native blending preserves world alpha, and preview receives RGB. |
| Reflections | Hybrid | CPU water sampling prepares tint, reflected artwork and wave attributes. The shader combines them with visible lighting. Reflections do not render a fully lit second world. |
| Aperture | Hybrid | CPU depth spans feed 16 GPU projections at 0.35°. With geometry off, up to four coplanar quads project the native frame at ground depth. They split where the focus weight changes slope. |
| Menu | Hybrid | CPU caches atlas pixels and surface attributes. The shader computes pointer illumination and composition. The aperture uses the same settings as the world. |

World shadow depth and finished lighting textures stay on the GPU. The remaining CPU visibility, scene capture and sprite data access mean the entire game is still a hybrid renderer. The software path uses a single cursor source when no shared DesktopGL context is available or a view exceeds 64 fixtures. The F9 diagnostic channels still have CPU reference paths. The CPU metallic bounce diagnostic has no equivalent secondary-ray pass in the GPU compositor.

## Measurements

Run `dotnet run --project tests/Tests.csproj -c Release -- --composite-bench` on hardware. The benchmark uses a separate consumer context, five warmups and 30 synchronized timings per case. The check reads back only test textures to verify their content. Timing contains no pixel reads. Set `PBR_SDL_DIRECTORY` to the directory containing the game’s SDL2 on Windows or Linux if required. Use `--gpu-check` for depth reference comparisons followed by the shared-texture checks.

Historical comparison before locking the sample counts. The current benchmark compares one centered light with 16 points at a one-pixel radius.

Apple M4, 320×180 receivers, 150 instances of one synthetic wall. The lamp moves one pixel per step. These measurements exclude Stardew updates, initial capture, lens and display. They cannot predict gameplay FPS.

| Point count | Moving lamp median | Moving lamp p95 |
| --- | ---: | ---: |
| 1 | 0.57 ms | 0.74 ms |
| 4 | 0.71 ms | 0.76 ms |
| 8 | 0.87 ms | 0.91 ms |
| 16 | 1.20 ms | 1.25 ms |

At 16 points an unchanged submission took 0.46 ms median. Moving only the lamp transferred zero receiver bytes after warmup, down from 5,529,600 bytes in the initial full-upload implementation. A second fixture alternated 96 moving cutouts with sunlight, a torch and the cursor. Including live receiver preparation, it took 2.22 ms median and 6.63 ms p95. It uploaded 4,285,440 bytes per frame and allocated 29,072 bytes on the caller. This workload differs from the historical depth-readback benchmark.

## Priorities

1. **Reduce moving surface traffic.** Each receiver occupies 96 bytes. A single changed pixel takes one column of a 16-row band, but far-apart sprites can span the band. Store static surfaces separately and update compact pose rectangles. Pack normals, flags and material values. Retain full precision for positions. Check fractional farmer steps, removals and animated water when measuring tail latency.
2. **Move visible-surface rasterization to GPU buffers.** Add material indices and atlas UVs to the shared world mesh. Preserve native draw order, cutouts and coverage. Keep a CPU spatial query for the cursor so picking never needs a framebuffer download. Compare both cameras against current contact tests.
3. **Cull more light work.** Cluster fixture candidates per screen tile, split stationary fixture depth from moving casters and page the fixture atlas. Reuse cube projections and scratch storage. Profile on real wooded and indoor maps before changing resolution or sample defaults.
4. **Measure the lens and presentation separately.** Record per-stage GPU timestamps, capture latency, dirty upload bytes, and end-to-end p95 and p99 frame time during a warp, a dense harvest and a camera rotation. Compare the 16-view lens in flat and 3D modes at desktop resolution on all three systems.
