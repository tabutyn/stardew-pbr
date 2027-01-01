# Shared surface lighting on Windows

For a first review, open **X → Graphics → Probe grid**. Try **4 × 4** for Base face, **0.5×** for Probe density and **3** for Layers. Choose **Apply grid**. For a deliberate comparison, keep the same density and layers and switch the face to **8 × 8**. These measurements predate time slicing. **Full reference** selects the original **4 × 128 × 7** preset. Choose **Balanced** for **2 × 64 × 6**, or **Adaptive (default)** for **4 × 32 × 5** with local SH9 updates. See the [new measurements and next steps](tools/probe-study/README.md). The notation is **base face width × horizontal probe count × levels**. A face width of 4 means 16 directions on each of six faces. A horizontal count of 64 means 64 × 64 × 33 positions at level zero, spaced according to the physical dimensions of this map. It does not mean 64 positions across the screen.

These measurements used a GeForce GTX 1080 with 8 GiB, OpenGL 3.2, NVIDIA 582.66, .NET SDK 8.0.428 and a Release build. The renderer and the probe inspector used the same surface buffers. The timings describe this machine and these scenes. See [the rendering guide](RENDERING.md#native-surface-lighting) for the light exchange and [the test commands](#reproduction) below.

## What to look for in X

1. Open **Graphics → Probe images → Surface probes**. Pick **Room → Outgoing** and pin a board next to the shadow. **Direct** shows its first response to the light sources. **Incoming** shows the incident return before the board absorbs any of it. **Outgoing** includes the reflected fraction. Compare the **Camera** readout with an unblurred, matte patch. Bright highlights, overlays, fog and depth of field are camera effects.
2. Isolate one panel. A post should produce one shadow that gets softer with distance from its contact. Two separated panels can cast two shadows. Look for sharp copies of the shadow under a single broad panel. This was a defect in the earlier emitter sampling.
3. Let the grid finish at least one sweep. Watch the same pin over several returns. A new pose changes its direct light immediately. Its contribution to the rest of the room arrives later. On a coarse grid, look for a dark band under a low overhang, missing incoming light on the side of the bed or a jump as the character crosses a cell. A contributor count of zero on an exposed surface is useful evidence. A dark outward face at the map boundary can legitimately have no inward connection.
4. Walk and zoom. A delayed change in reflected light is different from a shadow that slides with the camera. The latter indicates an address or projection problem. The renderer covers the current view plus a margin in map coordinates and reserves extra space ahead of travel.

## Why a single square could cast two shadows

In `aca7c866`, `CeilingPanel.Samples` registered four lights per square. Each carried one quarter of the power, offset by ±size/√12 along each axis. Near the farmer, one pair of projected edges could overlap while another separated. That is one way the pictured double edge can arise even under isolation. The new solver registers one fixture and integrates visibility over the panel. At a gap between the farmer and floor, a broad panel should make a broad, continuous transition. Two genuinely separated light sources can still cast separate shadows.

There were three other reasons the original preview and room could disagree.

- The surface preview used eightfold gain followed by a square root of the compressed value. A direction image could use a different gain again. These were visibility aids.
- The earlier camera recomputed local lighting, attenuated it by the combined blocked power, then separately compressed returned light. The surface sender had a different response. Registered receivers now read the outgoing result directly, before eye-specific effects.
- The old surface return multiplied the stored paint by 0.52 and the nonmetal fraction. The new response decodes paint to linear light first. Shifting to the new model does not brighten every material. With metalness zero, half-gray paint returns roughly 21% of incoming diffuse energy and white paint returns 96%.

## Follow one pixel

| Stage | Where to look | What it changes |
| --- | --- | --- |
| Surface | [SurfaceAtlas](src/Rendering/SurfaceAtlas.cs) | Samples the physical triangles, including both sides and hidden surfaces. The two cameras select among these samples. |
| First light | [ProbeShader](src/Rendering/ProbeShader.cs) and [VolumeShader](src/Rendering/VolumeShader.cs) | Filter sunlight through panes and shadow maps. Integrate the exposed area of each ceiling panel. Include the cursor, local fixtures and active emissive material. |
| Material | [SurfaceRadiometry](src/Rendering/SurfaceRadiometry.cs) | Decode sRGB paint. Diffuse reflectance is 0.96 × linear paint × (1 − metalness). Outgoing diffuse light equals emission plus reflectance times the combined direct and returned incident light. |
| Travel | [ProbeLattice](src/Rendering/ProbeLattice.cs) and [VolumeShader](src/Rendering/VolumeShader.cs) | Each direction reads a surface, an outdoor endpoint or darkness. A clear interval continues into a weighted combination of farther rays. The last layer ends at the physical boundary. |
| Next return | [ProbeContacts](src/Rendering/ProbeContacts.cs) | Gather incoming light at the receiver from visible nearby probes. Only completed returns reenter the next sweep. Interpolation takes place at persistent surface addresses. |
| Camera | [GpuShader](src/Rendering/GpuShader.cs) | A registered pixel reads the same outgoing value as the solver. The normal view adds view-dependent highlights, air and native overlays. The diffuse inspection channel omits them. |
| Display | [ProbeViewer](src/Game/Developer/ProbeViewer.cs) and [ExposureMeter](src/Rendering/ExposureMeter.cs) | Camera uses a highlight shoulder, sRGB and current exposure. Enhanced multiplies surface values by eight, compresses and takes the square root. The exposure meter measures the whole unadjusted game image. Neither adaptation nor optical blur feeds back into light transport. |

For example, 0.01 linear intensity in a single channel displays as about 25 out of 255 at zero exposure adjustment. The enhanced surface preview shows about 69. The same underlying light can therefore look almost three times brighter. A probe looking directly at a source and a shadowed board also measure different physical quantities. Compare **Outgoing** and **Camera** at the same surface before judging the energy.

## Check the energy before comparing screenshots

In the controlled room, all 57,600 floor samples matched the outgoing surface sheet exactly before view effects in every tested grid. Display conversion differed by at most one 8-bit step in the comparison area outside the debug lamp. For an isolated single panel the test compared the shader with independent 192 × 192 integration of the emitter. Error was 0.46% in the open and 0.59% in the penumbra. The largest direct plus reflected closure residual was 0.000031 in linear units.

On the native 7:30 AM captures with adaptation disabled, the same small patch in the farmer's shadow averaged 1.4 out of 255 with direct light alone and 10.6 with the bounce enabled. A lit floor patch went from 55.2 to 56.3. Those values measure displayed luma, using 0.2126 R + 0.7152 G + 0.0722 B. The numeric inspector uses linear units.

The private 7:30 AM starter room contained 130,954 surface samples. On the full grid the camera matched 33,280 of 36,632 candidate pixels, including 308 of 308 farmer pixels. The other 3,352 samples belonged to the top wall trim at Z = 45. At the projected art coordinates, 165 had a channel above 5 out of 255. The rest were black or nearly black. These are recorded as misses even when dark. The room result does not establish complete coverage of every asset. Water, unmapped art, overlays and uncalibrated receivers can still use the older composite path. A separate 64-wide test read eight overlap depths on the inward-facing side of the near wall. All 3,288 samples at the room boundary received a return. The reverse side can be dark.

## Grid quality and cost

The room has a single white panel, a red rug, a narrow post and a full-height partition. Incoming error is the RGB norm of the difference divided by the RGB norm of the **8 × 128 × 7** result, over the lit side of the floor excluding the boundary. This is a comparison to a more finely sampled solution. The wall test has an independent reference. It integrates the cosine-weighted solid angle blocked by a finite rectangle against a white sky above a black floor. Wall errors are fractions of unobstructed sky.

| Grid | Room sweep | GPU memory | Incoming error | Wall RMS | Worst wall error |
| --- | ---: | ---: | ---: | ---: | ---: |
| 1 × 128 × 7 | 587 ms | 132.5 MiB | 39.5% | 4.08% | 13.78% |
| 1 × 256 × 8 | 2,058 ms | 850.2 MiB | 42.8% | 4.47% | 11.19% |
| 2 × 64 × 6 | 378 ms | 45.8 MiB | 16.9% | 4.33% | 8.04% |
| 4 × 32 × 3 | 178 ms | 30.6 MiB | 5.3% | 2.21% | 10.56% |
| 4 × 64 × 3 | 609 ms | 52.6 MiB | 3.8% | 1.38% | 4.09% |
| 8 × 64 × 3 | 1,755 ms | 97.6 MiB | 2.8% | 0.77% | 2.89% |
| 4 × 128 × 7 | 3,643 ms | 278.7 MiB | 3.3% | 1.49% | 4.57% |
| 8 × 32 × 3 | 436 ms | 41.9 MiB | 3.8% | 1.58% | 9.49% |
| 16 × 32 × 5 | 1,379 ms | 134.9 MiB | 3.6% | 1.39% | 9.48% |
| 8 × 128 × 7 | 11,519 ms | 746.7 MiB | Reference | 0.80% | 4.32% |

The room sweep is the elapsed time averaged over three completed sweeps after warmup with a GPU synchronization on every draw. GPU memory counts the grid, surface sheet and indexing resources. It excludes general rendering targets, CPU allocations, driver overhead and other applications. A measured allocation is not a safe budget for resizing. Both old and new grids and temporary inspection targets can be live during a change.

Of 28 room tests, none returned measurable red light behind the partition. Direct lighting dominated the final image. Even the 1 × 256 × 8 grid with 42.8% return error differed by at most three color steps from the reference. A screenshot of the lit floor can hide a bad diffuse solution.

The 75 wall trials and 21 distinct rotated, offset configurations exposed two different limits. Increasing directions at width 32 improved distant faces but left roughly 9–11% worst error near the wall. Adding positions with only one texel per face missed angular variation in the room. Rotation and a shifted map origin changed wall RMS for 4 × 64 × 3 from 1.38% to 1.72% and for 4 × 128 × 7 from 1.49% to 1.61%. With 8 × 64 × 3, RMS was 0.77% in the original orientation and 0.64% after rotation and translation. There is no consistent advantage to adding levels at a fixed width.

## Near, far and sloped surfaces

The first interval begins at zero. Near and far handoffs use one physical radius on all six faces. The last interval terminates at a surface, the outdoor boundary or the sky. A valid window ray can continue beyond the room to the exterior ground. The grid keeps the two vertical endpoints even on its coarsest layer. In a shifted view, each layer uses its own map-aligned origin.

For a full-map grid at the origin with 4 × 128 × 7 settings, the final layer has eight positions with 256 × 256 directions on each of six faces. Its 3,145,728 candidate directions start 763.15 units out on the Farm, or 114.47 units out in the bedroom. Counting every direction by its near endpoint leaves 74,776 (2.38%) inside the Farm and 167,616 (5.33%) inside the bedroom. The other directions have already left the volume by that radius. A shorter interval supplies their boundary condition. This counts potential directions before camera residency and occlusion. Skipping the trace still leaves storage and dispatch overhead.

The solver checks up to eight parent positions and four subdirections per position. Higher angular resolutions share the start of each interval, then trace separate connectors. This saves work and approximates the cone. Thin objects and grazing angles are demanding cases. A probe and a receiver need a clear segment on the same side of the surface. Near strong overhangs, a mismatch in free space reduces interpolation weight.

- On a tilted floor under a white sky the exact response is (1 + cos θ)/2. At 60° that is 0.75. The old reconstruction squared a term that should have stayed linear. Across five grids the largest absolute error fell from 0.13042 to 0.00591.
- With a low black overhang two units above the floor, the 4 × 64 × 5 worst error fell from 0.38650 to 0.09900. A narrow space between surfaces remains a harder case than a broad wall.
- Idle work can stop after ten returns. In the stationary private bedroom the mean over 3,701 points was 0.00968764 after ten returns and 0.00968864 after twelve. That measures this scene only. The stop condition is a work cap.

## Standard Farm in motion

A private copy of the offline Farm ran at 1920 × 1080 with 9:30 AM lighting. The farmer walked west along row 18 from tile 62 to tile 30 and east again at 75% zoom. The test called the native movement and collision routine once per presented frame. On the return more world area is visible. Each timing series excludes the first nine frames of the leg and the capture and readback frames. FPS is 1,000 divided by mean frame time in ms. P95 is the 95th percentile of frame duration. The last column is peak GPU allocation for probes and surface data across both legs.

| Grid | West FPS | West median / P95 | East FPS | East median / P95 | Probe MiB |
| --- | ---: | ---: | ---: | ---: | ---: |
| 4 × 32 × 3 | 26.7 | 34.6 / 57.2 ms | 19.3 | 49.8 / 77.7 ms | 792 |
| 2 × 64 × 6 | 30.6 | 31.1 / 46.3 ms | 22.2 | 44.0 / 59.2 ms | 867 |
| 4 × 64 × 3 | 25.6 | 38.3 / 59.5 ms | 19.9 | 48.2 / 71.3 ms | 886 |
| 4 × 64 × 3 with orb | 23.0 | 42.4 / 62.8 ms | 17.7 | 54.6 / 77.3 ms | 850 |
| 8 × 32 × 3 | 22.7 | 43.8 / 61.8 ms | 16.7 | 57.8 / 86.0 ms | 803 |
| 8 × 64 × 3 | 16.3 | 48.3 / 129.0 ms | 13.6 | 60.8 / 151.2 ms | 931 |
| 4 × 128 × 7 | 15.5 | 61.2 / 122.5 ms | 13.0 | 71.1 / 143.1 ms | 1,184 |

The 4 × 64 × 3, 8 × 64 × 3 and 4 × 128 × 7 runs without the orb include the final trailing reserve. The others are earlier trials. Run-to-run differences include animation, system load and placement of updates within each leg.

Walking among barns cost much more than the small empty test floor. The two full-grid legs peaked at 334 MiB of CPU surface arrays. Incremental uploads to the camera averaged 0.17 MiB per frame west and 0.54 MiB east. The visible contact checks matched all 968,201 candidates at the four sampled frames on that route. This does not establish full coverage of the map.

The full grid first blended in reflected lighting after 159 recorded frames (10.85 seconds), including the stationary start. The longest measured intervals between updates were about 11.4 and 14.1 seconds. The 4 × 64 × 3 grid first blended in after 81 frames (3.53 seconds) and took up to 3.8 and 5.3 seconds between updates. At 8 × 64 × 3 the first blend took 5.48 seconds. Refresh intervals reached 5.7 and 7.8 seconds. That setting improved the controlled accuracy measurements, but P95 frame times were worse than the default. These numbers describe the **bounce**. Direct lighting and moving shadows update every frame. A smooth handoff hides a step but cannot recover current indirect illumination before a new solution exists.

Before prefetch, earlier trials lost up to 12.3% of the west view and 22.7% of the zoomed view. Prefetch covered the new field. In a later run the fading field was still 3.5 game pixels short for three frames after reversing and zooming. A trailing page cost another 29 MiB at 4 × 64 × 3 and 15 MiB at 4 × 128 × 7. With this reserve both displayed fields covered the view on every measured frame after initialization. The coverage test checks bounds in world coordinates, including both rectangles when blending. It does not test visibility inside every voxel.

### Comparison with the earlier renderer

At 4 × 64 × 3 on the same route and seed, build `aca7c866` measured 19.3 and 14.2 FPS. P95 frame times were 95.6 and 120.2 ms. The new renderer cut those to 59.5 and 71.3 ms while increasing peak probe allocation from 360 to 886 MiB. The old camera uploaded 17.53 and 26.83 MiB per frame on average, versus 0.17 and 0.50 MiB with incremental updates. This counts the camera receiver upload only. The new pipeline also transferred an average of 1.39 and 1.84 MiB per frame into the surface sheet. Large changes to the resident area still produce spikes.

On the default 4 × 128 × 7 grid, mean rates changed from 15.3 to 15.5 FPS west and from 11.8 to 13.0 FPS east. The west difference is too small to draw a speed conclusion from one replay. Median frame times increased from 50.9 to 61.2 ms west and from 67.3 to 71.1 ms east. P95 improved from 144.1 to 122.5 ms west and from 177.9 to 143.1 ms east. Peak probe memory rose from 576 to 1,184 MiB. The largest measured frame time fell from 343.0 to 174.7 ms. The full grid still costs too much for a smooth walk on this hardware.

Two synchronized workloads show why the walk alone is insufficient. With 96 moving cutouts, a cursor, sunlight and a torch, median frame time rose from 26.01 to 33.50 ms. P95 fell from 63.56 to 57.49 ms. With ten mine lamps and a moving hand light and rock, median frame time fell from 17.41 to 15.97 ms and P95 from 49.02 to 30.27 ms. The older renderer's timing can be reproduced at `aca7c866` with `--composite-bench`.

### Camera consistency

The normal camera and four orbit captures sampled 704,860 eligible surfaces in the same Farm scene, including 8,646 moving samples. All found a matching surface. An earlier pass missed 191 samples where narrow curved facets or the backs of objects extended past the native artwork.

For a second test, return to the original orbit angle after two other viewpoints. Compare static samples with identical paint, normals with dot product at least 0.995 and positions in the same 1 × 1 × 0.25 world cell. Of 107,082 pairs, the median absolute change in sRGB-encoded diffuse luminance was zero and P99 was 0.18 on a 0–255 scale. Seven changed by more than two steps. Moving time, actors and differences in the exact hit point still matter. Across different angles, P99 stayed under 0.77 but the largest individual change was 28.58. These checks exclude specular response and exposure.

With the camera stationary at 2 × 64 × 6, the largest RMS change between consecutive diffuse readings fell from 16.40 to 1.47 outdoors and from 2.68 to 0.36 in the bedroom after the handoff changes. This is the change in the encoded luminance of tracked points at startup. The renderer interpolates successive indirect estimates at persistent surface addresses over 3–16 frames. It does not blend the final framebuffer.

## Reproduction

Use a Release build and the native SDL2 directory described in [Development](README.md#development). Run the hardware suite without a competing game. The study writes to a supplied directory, overwriting files with the same grid name. Use a separate directory per experiment.

```text
dotnet run --project tests/Tests.csproj -c Release
dotnet run --project tests/Tests.csproj -c Release -- --gpu-check --timings
dotnet run --project tests/Tests.csproj -c Release -- --transport-study measurements/energy energy
dotnet run --project tests/Tests.csproj -c Release -- --transport-study measurements/room 1x128x7 2x64x6 4x32x3 4x64x3 4x128x7 8x32x3 8x64x3 8x128x7
dotnet run --project tests/Tests.csproj -c Release -- --transport-study measurements/wall sky-ao 4x64x3 4x128x7
dotnet run --project tests/Tests.csproj -c Release -- --transport-study measurements/turned sky-across-shift-ao 4x64x3 4x128x7 8x64x3
dotnet run --project tests/Tests.csproj -c Release -- --transport-study measurements/tilt sky-tilt-ao 4x64x3 4x128x7
dotnet run --project tests/Tests.csproj -c Release -- --transport-study measurements/cover sky-roof2-ao 4x64x5
```

[Room outputs](tests/TransportStudy.cs) start with two little-endian 32-bit integers for width and height. Each row-major pixel holds three float32 linear incoming components followed by the packed camera value (R in the lowest byte, then G and B). The incoming error region above is x = 118…318 and y = 1…178 inclusive. [Wall outputs](tests/SkyStudy.cs) include the reference and the measured light on the center scanline. The log reports errors for the sampled area. [Energy checks](tests/SurfaceLightChecks.cs) exercise panel integration, independent occlusion at coincident image positions, material response and the display transform. Native screenshots, game data and saves stay local.
