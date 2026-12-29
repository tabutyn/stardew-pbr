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

## Daylight gain and lighting study

Clear sun and the full-strength cursor used to add together before the output textures were packed. Lowering the lamp by itself left red at the display limit on almost all of the nearby yellow path. The shared [fragment shader](src/GpuShader.cs) now limits peak lighting **before** the live blend or the preview art multiplication. This preserves variations in the underlying sprite. Original view and diagnostic material channels bypass the change.

- **Exposure.** [Epic's exposure guide](https://dev.epicgames.com/documentation/unreal-engine/auto-exposure-in-unreal-engine?lang=en-US) describes fixed and histogram-based metering. The mod knows local dusk, roof cover and cloud cover. It uses that sky state directly so hovering over a gem or panning across snow cannot change exposure for the whole scene. At full daylight, cursor diffuse power is 25.5% and regular fixture diffuse power is 53%. Glossy surfaces retain more specular light. The blend returns to the prior response at night and indoors.
- **Levels and color.** [Khronos PBR Neutral](https://github.com/KhronosGroup/ToneMapping/blob/main/PBR_Neutral/README.md) and [ACES 2 chroma compression](https://docs.acescentral.com/system-components/output-transforms/technical-details/chroma-compression/) informed the curve comparison. The shipping shader uses a simpler soft shoulder on the illumination of a white receiver. Above a peak gain of 0.925, the excess d becomes h × d / (h + d). Headroom h is 0.065 on matte surfaces and reaches 0.225 on smooth ones. A single ratio scales the channels together. Neither framebuffer sampling nor a second color transform is required. Emission and reflected sky can still reach white.
- **Surfaces.** The shading normal weights cool sky and warm ground light. Direct sunlight still uses triangle shadows. For short-range ambient occlusion, eight neighbors in the visible position buffer contribute according to physical distance and angle above the geometric face. This inexpensive approximation shares the screen-space limitation of techniques such as [XeGTAO](https://github.com/GameTechDev/XeGTAO). Hidden and offscreen objects cannot contribute to this small ambient term.
- **Glow.** [Unity HDRP bloom](https://docs.unity.cn/Packages/com.unity.render-pipelines.high-definition%4017.6/manual/Post-Processing-Bloom.html) motivated a comparison of threshold and energy redistribution methods. Four two-pass blur trials included selective specular glow, luminance and peak thresholds, and redistribution of 12% of the light field. Broad glow washed out snow and dirt. Redistribution softened pixel detail. Bloom, atmospheric haze, rim light and procedural cloud shadows stayed experimental.

### Controlled comparisons

A local OpenGL harness exercised over 25 variants in nine setups. It used the mod's yard basin, 13 pickup models, fixed light and 16-source moving lamp with seasonal art. The table uses the same 60 × 14 path sample in a 320 × 176 spring morning frame. A pixel counts once if any channel reaches 255. Brightness is the Rec. 709 weighted mean of display RGB. The spread is the population standard deviation. The test excludes native weather overlays, HUD, player and final aperture. Experimental RGB curves approximate linearization with gamma 2. They are independent trials, not a sequence of filters.

| Treatment | Pixels at limit out of 840 | Brightness | Spread |
| --- | ---: | ---: | ---: |
| Previous shader | 839 | 240.4 | 4.7 |
| Cursor diffuse at 20% | 828 | 204.6 | 9.8 |
| Per-channel Reinhard | 0 | 195.2 | 9.2 |
| [Fitted filmic curve](https://knarkowicz.wordpress.com/2016/01/06/aces-filmic-tone-mapping-curve/) | 15 | 228.7 | 5.5 |
| Neutral curve on sprite RGB | 0 | 202.0 | 7.2 |
| Graded lighting with broad bloom | 805 | 179.0 | 6.6 |
| New daylight | 0 | 169.2 | 7.3 |
| New daylight with cursor far away | 0 | 149.4 | 8.2 |

The whole winter frame fell from 77.99% to 0.04% of pixels reaching the limit. Bright source art can itself contain 255. Night and indoor lighting controls were byte-identical to the previous shader. These captures are local test results and include no changes to game assets.

On an Apple M4 with DesktopGL 2.1, five runs per build alternated between `a7ed899` and `cbf5221`. Each run warmed up for ten frames and synchronized 90 moving-lamp composites using cached receiver data. The median of run medians went from 1.097 to 1.107 ms. The median of run p95s went from 1.219 to 1.290 ms. This measures the compositor alone. Test readback was outside the timing loop. The shader adds no framebuffer readback, render pass or render target. The software fallback retains its previous response.

The committed `--composite-check` checks a brightly lit receiver, live/preview agreement across the frame, contact shade and distance rejection. The exposure checks also cover cloud, roof and dusk transitions.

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
