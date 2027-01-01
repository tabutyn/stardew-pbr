# Rendering performance audit

## Why depth came back to the CPU

The earlier renderer used instanced draws to fill a depth buffer, then transferred the whole changed atlas to a managed float array. The CPU compared each visible point with that depth, shaded it, packed two RGBA images and sent them back to MonoGame. That transfer also made the caller wait for the driver. The depth comparison code now lives in [the test harness](core/DepthComparison.cs).

## Current path

| Stage | Execution | Reuse and remaining cost |
| --- | --- | --- |
| Map capture and model selection | Game thread and CPU workers | Reads native art and metadata. The capture path and initial sprite masks still access pixels on the CPU. |
| Geometry | CPU assembly, persistent GPU buffers | Landscape batches and repeated instances share indexed meshes. Poses choose a model and transform. |
| Visibility and materials | CPU | The native camera uses registered sprite surfaces. Orbit still rasterizes material visibility and pick depth on the CPU. Changed receiver bands upload to a floating-point texture. |
| Shadows | GPU | Static and moving sunlight and cursor depth cache independently. Each populated cursor layer has six 256 × 256 faces in Cascades or six 128 × 128 faces per origin in the hard and comparison modes. Fixture cubes use 96 by 96. |
| Ambient occlusion | GPU | A half-float RGBA texture stores the geometric normal and unweighted cover. Changes to visible positions, faces or view layout invalidate it. Skip the pass at zero weight. |
| Light and composition | GPU | A shader applies ambient visibility, diffuse light, roughness highlights and additive emission. It writes directly into MonoGame textures. GPU fences order the two contexts. Native blending preserves world alpha, and preview receives RGB. |
| Reflections | Hybrid | CPU water sampling prepares tint, reflected artwork and wave attributes. The shader combines them with visible lighting. Reflections do not render a fully lit second world. |
| Aperture | Hybrid | CPU depth spans feed 16 GPU projections at 0.35°. |
| Menu | Hybrid | CPU caches atlas pixels and surface attributes. The shader computes pointer illumination and composition. The aperture uses the same settings as the world. |

World shadow depth and finished lighting textures stay on the GPU. The remaining CPU visibility, scene capture and sprite data access mean the entire game is still a hybrid renderer. The software path uses a single cursor source when no shared DesktopGL context is available. The test suite retains the CPU reference channels. The CPU metallic bounce diagnostic has no equivalent secondary-ray pass in the GPU compositor.

## GPU fixture lighting

Walking and lit orbit share the DesktopGL compositor. The game thread samples torch placement and campfire state, the active TV frame and the visible Joja sign tiles. Screen colors follow elapsed time. When the sign is partly out of view the last complete sample stays active. Static fixtures in a captured scene remain available in tools without live objects. The existing cursor, daylight and ambient occlusion controls work independently.

- [Fixture lists](src/Rendering/FixtureAtlas.cs) address a float texture in 32-unit world cells. A view can pass 64 lights without switching to software. All reachable fixtures contribute. A new static shadow slot renders six faces of the actual world triangles. Motion and color changes reuse the static depth. Offscreen lights stop shading and retain their depth until another light needs the space or the landscape changes. A cold view fills up to eight missing slots per draw, nearest first. A waiting lamp stays dark until it has valid depth.
- Each occupied moving cell nominates up to three lamps by expected brightness, distance and landscape visibility. The shared moving atlas holds up to twelve winners including fades. A 10% preference for existing sources reduces switching. Nearby shadow tests use the moving triangles. Distant cached spill uses static shadows.
- Projected [probe updates](src/Rendering/ProbeLighting.cs) track world patches of 128 source pixels per side. Nearby patches go first and waiting time raises priority. The default budget is three traces per draw, two after an 18 ms interval, one after 24 ms. Up to three cheap fade copies per trace slot can run in the same draw. Submission stops after a job crosses 0.65 ms of host work. This bound excludes GPU execution. Four blend steps seven draws apart ease in reflected color. Removing the last light clears the field immediately if the cursor, sky and room fill are also inactive.
- [GPU sampling](src/Rendering/ProbeShader.cs) blends exact point lighting into cached diffuse light over 28–48 physical units on matching flat surfaces. Height and face tests reject incompatible receivers. Unmatched surfaces keep direct evaluation.

### Live area shadows

With **Cast shadows** enabled, [the live solver](src/Rendering/AreaCursor.cs) starts with a single cursor center. A sphere of radius one source pixel presents a filled disk perpendicular to each light ray. A placed fireplace presents an upright 12 × 8 opening. The shader samples the actual indexed world and moving geometry via their independent depth cubes. Up to four active hearths can share the visibility texture with the cursor, subject to its row budget and valid fixture atlas slots. Further fixtures keep their ordinary shadow and indirect paths. The sun retains its directional depth filter.

The four receiver grids have strides 1, 2, 4 and 8, with 4, 8, 16 and 32 angular bins. If the first blocker lies a fraction t of the way from the light to a receiver, its apparent offset in the central projection scales with 1/t − 1. Consecutive intervals split at offsets 0.4, 1.4 and 3.6. Each sector multiplies near RGB transmission by the compatible far contribution. The shader averages paired bins before passing them to the finer grid. Overlap at the interval boundaries protects opaque edges. Colored transmission is charged in one interval. A thin branch with no compatible neighbor finishes the trace locally. Distance, facing and specular response use the source center once.

This estimates extended-source visibility from the first depths seen at the center. A second blocker hidden from there can be missed.

The film gets immediate direct visibility, including the surface behind the player. The world chart gets a bounded patch centered on each source, including receivers outside the camera. Small movements can share six draws of indirect work. Changing a flame's color reuses visibility. Both paths keep the intermediate textures on the GPU. A 4 × 4 source cell records only active TV or sign pixels owned by its sprite. Shutters and daylight control the window contribution. The existing directional cascades propagate those sources along with the other direct illumination. **Cursor visibility** displays RGB transmission. **Bounce direction** encodes the normalized first angular moment as RGB.

**Historical Mac comparison.** Apple M4 DesktopGL, `--composite-bench`, 320 × 180, 150 repeated panels, five warmup frames and 30 synchronized measurements. Values are median / p95 milliseconds for the compositor.

| Triangles | Cursor | 16 origins | One center with cascades |
| ---: | --- | ---: | ---: |
| 300 | Still | 0.76 / 0.84 | 0.83 / 0.85 |
| 300 | Moving | 1.05 / 1.13 | 1.31 / 1.36 |
| 79,200 | Still | 0.81 / 0.84 | 0.85 / 0.95 |
| 79,200 | Moving | 1.05 / 1.14 | 1.32 / 1.35 |

Each populated caster layer went from 96 depth faces to six. Moving the cursor allocated 5,698 bytes per frame on the caller, down from 12,474. Both paths transferred zero receiver bytes after warmup. The four extra passes cost 0.26–0.27 ms net on moving panels even with fewer depth submissions. These measurements cover a synthetic scene. A separate ten-lamp mine with a moving rock and cursor measured 9.08 ms with all soft lighting and 4.94 ms with hard shadows. That earlier switch also changed the fixture region count.

### Emitting volumes in the mines

The wall sprite owns the lantern and its light. The same [emission profiles](src/Rendering/MineEmission.cs) feed the gameplay and orbit renderer. Each profile has an 8 × 8 × 8 premultiplied emission texture, measured in the light's local coordinates. Glass, flames, a broad campfire, the hand light, shafts and indicators have different extents and distributions. The shade and retaining ring filter outgoing light by elevation. Glass can send light independently of the rock's color.

Divide each steady fixture into four regions. Integrate their colors and centers of emission once and conserve the original RGB power. The GPU renders their separate depth views against the same static and moving meshes. The moving hand light uses the same single center for direct, outgoing and air lighting, with the angular distribution of its texture. Short pickup flashes stay in the current presentation to avoid a cached trail.

The fixture list still uses three texels per entry. In caves the integer part of the third texel's W selects the profile. Its fractional eighths select a region, with zero for a single sample. Slots 1 and 2 identify bulbs and wall lanterns. Zero and negative values bypass mine profiles, leaving negative indices for the shared hearth field. Direct and outgoing lighting apply the hand texture once at the common cursor center. The 16 hand offsets and flux weights apply only with multiple cursor cubes. The last 24 rows of the existing light table hold the profiles, including in a room with only a cursor. The texture lookup evaluates the same lamp for direct lighting, room return and outgoing radiance. Colored indirect light comes from the existing shared cascade solver. Emission drawn along the viewing ray never feeds back into the next frame.

Use `pbr_probes send`, `pbr_probes bounce` and `pbr_probes combined` to distinguish outgoing color, reflected light and the final image. The composite benchmark includes a ten-lamp cave with a moving hand light and a rock.

### Lit rooms

The cursor light runs at 50% power, rising to 80% in caves. Its intensity is independent of your inventory. The same gain scales direct illumination, glints, underwater lighting, air and outgoing radiance. A change in gain refreshes the local probes even when the pointer stays still. Unchanged geometry and emitter positions reuse the previous shadow maps. A fitted [room socket](src/Content/RoomHardware.cs) binds the current native furniture footprint to its measured lamp or firebox. Gameplay and orbit substitute the live state for its captured state. Two native animated flame frames share a light at the projected midpoint, just inside the mouth. Frame colors are sampled outside the draw hook and smoothed. An RGB change smaller than 0.012 in vector length can reuse the indirect field. Small changes accumulate against the last traced value. Direct lighting keeps the current tint and switching off removes the emitter immediately.

[Built-in lights](src/Rendering/IndoorLights.cs) read the current location’s native map markers and fireplace switches on the game thread. The tile sheet and animation sequence identify the fixture. Bright pixels alone never create a light. A recognized luminous patch supplies its center and color from the captured art. The center moves toward the camera just enough to clear its housing, keeping its projection. Two pins on the halves of one table lantern, mine light or furnace share a single source. A marker without a recognized bulb supplies soft overhead light at its native footprint. Map art is sampled once per scene and marker. Live presence, radius and tint follow the game’s light list each draw. Player lights, window masks and placed furniture have separate owners.

In a private Debian SMAPI run, the Saloon, Guild, museum, Wizard’s Tower, ranch, Leah’s cottage and General Store kept the same scene while the test removed the active fire sources, restored them, then cleared the room light list. All 21 changes reached the GPU by the next sampled draw. The probe queue was empty by sample 60 in each case. With fixed framing, removing and restoring the fires changed the bounce view by 4.5–20.2 levels on average near the hearth, measured as the largest absolute RGB difference at every other pixel in a 192 × 140 crop. All 47,040 settled bounce samples returned to their original values after relighting. This test changed the light list, leaving the decorative flame animation in place. The tower test includes the cauldron.

Indoor cascades estimate diffuse return from the ceiling omitted by the cutaway art. [RoomTransport](src/Rendering/RoomTransport.cs) gathers outgoing surface radiance on a one-tile grid at the room ceiling. Five separable filter steps propagate it through connected cells. The shader returns light through nine weighted samples per receiver. A second projected depth view distinguishes a hidden front wall from a blocker between a floor point and the ceiling. This is a bounded approximation of the upper hemisphere. The ceiling is a lighting boundary. The spatial grids described below handle feedback across frames. Thin dividers and overhangs can still be missed. Tests cover a full-height partition, an open receiver and a patch seam.

The chart caches nine paths out and nine return paths once per static chart. Two nine-bit masks and the east and south connections fit in a half-float texture, eight bytes per 4 × 4 art sample. Moving a light updates outgoing radiance and the ceiling solution while preserving these geometric tests. Geometry changes discard both. Adjacent patches can share a solution only while the aligned bounds, fill and outgoing radiance stay unchanged. Two empty texels at the trimmed map edges prevent texture clamping from repeating bright walls.

In a previous Debian comparison of projected lighting against the uncached path, each GPU reproduced all 300 settled channel frames exactly. With a 480 × 270 receiver target and a 1216 × 784 room, the Mesa NV177 median fell from 16.73 to 11.81 ms over 576 moving frames per build. In the longer Iris Xe run at a 60 Hz target the median went from 4.19 to 4.11 ms. Neither path exceeded 16.67 ms in those 1,800 samples. Under unpaced load Iris median increased from 2.96 to 3.25 ms while frames over 16.67 ms fell from 86 to 34 out of 4,200. These synchronized timings cover the compositor after warmup. Full game costs and other drivers may differ.

Before caching, on Debian with Mesa NV177 a 320×180 moving-cursor test measured 3.90–3.97 ms median with the ceiling off and 4.00–4.39 ms on. The 95th percentile rose from 5.12–5.27 to 8.38–8.74 ms. These are synchronized compositor measurements. In the furnished 4 PM SMAPI study at 6×, swapping red and green rugs with the cursor parked changed at least one channel by two or more byte values on 550 of 550 table samples and 1,320 of 1,320 far-floor samples. The dresser changed much less. These are sample regions in one view, with the diagnostic gain amplified.

### Light in air

The optional GPU effect in `AirScattering.cs` runs in the combined lighting pass for walking and orbit. A point in shadow can still have a lit shaft in front of it. Starting at the visible surface, follow the ray toward the eye. Convert physical distance to world coordinates using the same vertical scale as the surface lighting. Test both the landscape and current moving triangle maps at the positions on that ray. A shadow can extend past the caster along the light direction, so a sample beyond the last depth still needs the comparison when it is inside the projected map.

- **Outdoors.** The density at physical height $h$ above local ground is $e^{-h/28}$. Stop at height 48 or after 72 physical units, whichever comes first. Use the surface's local ground for the segment. This approximation can miss a change in ground level between the surface and the eye.
- **Sun.** Divide the segment into 40 intervals of equal integrated density, shorter near the ground. Project four consecutive endpoints at a time. Where shadow visibility changes, evaluate the four half steps too. At a grazing angle, a slit can fall between adjacent endpoints. Blend in those extra samples even across apparently uniform groups as the camera drops from about 29° to 21°. The positions stay fixed in optical depth as the blend changes. No temporal history or random sample pattern is required.
- **Sunrise.** Low morning sunlight comes from behind the camera. Shafts boosts openings with dark neighbors. Strong boosts partially shadowed columns and leaves uninterrupted outdoor light unchanged. This uses the existing visibility samples. The boost fades as the sun climbs, more quickly through glass. Shafts applies 25% gain to the combined scattered light after the local highlight limit, including at sunset. This leaves surface illumination and the other modes unchanged.
- **Interiors.** Keep density uniform up to the measured room ceiling, with a maximum reach of 64 physical units. Walk the projected pane texels and integrate the length seen through each opening. When pane projections overlap, use a sampled union so the same sunlight cannot count twice.
- **Point lights.** Clip to the part of the ray inside each light volume. The cursor uses 12 midpoints. Nearby fixtures use eight and keep a shorter outdoor reach of 48 for the spatial lookup. Static and moving shadow tests use the existing cube maps where available. Air tests centered cursor depth. The legacy comparison samples the first ring point outdoors or four hand taps in a mine.
- **Indirect light.** The incident RGB and first angular moment at the receiver supply a short, direction-dependent scattering term near the surface. This approximation has no separate volume history. Choose **Air light source → Indirect** and **Air only** to isolate it.
- **Display.** Apply transmittance to the surface and add scattered light with a highlight limit in the existing display space. This is an approximation of single scattering. It adds no new emitters or geometry to the radiance cascades. Air only displays 2.5 times the Strong scattered component on black. This keeps narrow channels visible at grazing angles after raising Strong density outdoors from 0.193 to 0.30 and indoors from 0.121 to 0.19. Soft is unchanged. Source filtering acts only on this pass. Off skips the ray work.

`AirChecks.cs` tests against the analytic illuminated length under paired roofs and alternating one-pixel slits. The reference clips rays to the known rectangular blockers and integrates density independently of the GPU shadow maps. The fixture, sash and blocker checks cover indoor visibility. Use `dotnet run --project tests/Tests.csproj -c Release -- --gpu-check` on hardware with a working SDL/OpenGL context.

#### Debian air measurements

With the stronger density and 2.5× display, both laptop GPUs resolved the paired roof reference to within one level and the 2,640 thin gaps to within six levels (RMS at most 1.07). Six views across both window orientations agreed with a 4,096-sample reference to within one level.

The following measurements predate that density adjustment. The 30° walking camera and lower orbit views use the same shader. The paired roof check measured at most one brightness level of error across 1,188 rays. Across 2,640 narrow slit samples, the worst difference was 7 levels and the RMS error was 1.17 in the 4× diagnostic view. Both Mesa drivers agreed.

A private SMAPI replay captured seven locations at 4 PM and 6 PM and reused the same frame buffers, poses and lights. The dense reference used 384 sun samples and 192 local light samples. Across 2,385,792 Air only pixels per adapter, the fraction with a maximum RGB error over 8/255 dropped from 0.305% for an early 24-step exponential prototype to 0.020% for the adaptive version. With air off, the additive output was byte-identical in RGB to the previous release.

The timing baseline below is the uniform air shader from `ba9b4f7`. Each entry shows extra milliseconds above Off for the lighting composite on the internal light grid. The replay timed submission through GPU completion after six warmups, using two medians of 34 draws in opposite pass orders and averaging the 14 views.

| Mesa adapter | Sun only | Fixtures only | All sources at Strong |
| --- | --- | --- | --- |
| Intel Iris Xe | 0.610 → 0.512 | 0.099 → 0.211 | 0.893 → 0.592 |
| NV177 | 3.142 → 2.029 | 0.989 → 0.719 | 4.373 → 2.914 |

The fixture-only replay got slower on Intel. The all-source measurement includes the cursor and shares work between sources. Timings include driver overhead and fluctuate with clock speeds.

A separate offscreen game test at 1920 × 1080 used a moving cursor with two visits per mode, 120 warmup frames and 360 measured intervals each. On Intel with Strong, barn row, farm trees and the Saloon held about 60 FPS. The forest ran at 48.7 FPS and Mountain lake at 32.2, close to their 47.6 and 31.8 with air off. On NV177 the same five Strong views ran at 29.9, 33.1, 43.0, 30.2 and 24.9 FPS respectively. Measure the intended location and machine before choosing a default.

### Inspecting the production lighting

For the GPU image actually used by a matched receiver, open **Surface probes** and select **Outgoing**. Switch the scale button to **Camera** to include the display curve and current exposure. **Linear 0 to 1** clips for display only. **Enhanced** lifts dim values to inspect weak contributions. Read the numeric value to compare energy. **3D probe grid** stores incoming directions at a point in empty space. A dark red board naturally sends back less light than a probe looking at a white panel sees.

**X → Graphics → Probe images** reads [snapshots of GPU targets](src/Rendering/LightImages.cs). The inspector is off by default. Close it before timing the renderer because pixel reads can synchronize CPU and GPU. **Performance** separates host submission time, the last completed GPU query where supported, and elapsed time to drain the patch queue, including fades.

The following projected views and room charts help diagnose the earlier path and remaining unregistered receivers. They cannot verify the full spatial solve on their own.

- **Outgoing light** shows direct illumination reflected by the surface plus local emission. **Returned light** shows the resolved incoming indirect field before the final receiving material. The image uses a compressed display curve. Hover for the actual floating-point RGB values. A click selects a surface sample. Four rows show the associated direction bins clockwise from east with extra display gain. Each mint underline indicates remaining transmission. The inspector reads one row of each interval texture before the next pass reuses it.
- **Through windows** shows the exterior contribution reaching the ceiling through open panes. **Ceiling probes** shows the local ceiling solution after diffuse spreading. Each sample is 16 art pixels apart at the lighting ceiling. Five pairs of horizontal and vertical filtering passes approximate scattering between connected cells. A floor or farmer can reflect sunlight to the ceiling, which returns it to another surface. This surface chart computes a limited second reflection. Merging four ray intervals and filtering five times do not imply four or five physical bounces.
- **Front wall** shows the camera-facing boundary from inside. [FrontWallChart](src/Rendering/FrontWallLight.cs) rasterizes inward-facing solid triangles at source resolution and reduces them to coverage-weighted four-pixel cells. Each wall plane has a band covering its wall height in four-pixel rows. A doorway or clear pane contributes zero coverage. Light can return to nearby surfaces and the ceiling, subject to room depth tests. This unpainted surface uses neutral diffuse pigment. The visibility test and finite gather radius can miss thin details or distant contributions.
- **Farm texture**, **Sun visibility** and **Lit ground** use the same seasonal ground and roof depth result as the window calculation. The reduced texture is a four-by-four average per sample, with 16 samples per tile. The directional shadow includes the house model. Other outdoor objects do not currently cast into this indoor yard calculation. Skylight remains in shadow. **Lit ground** shows illuminated pigment before the diffuse return curve and window integration.

### Spatial radiance cascades

The default preset uses [seven grids](src/Rendering/ProbeLattice.cs) anchored to the captured world, including its offscreen margin. Level n samples a square of 128 / 2ⁿ cells on each horizontal axis and 1 + 64 / 2ⁿ heights. X and Y use cell centers, while Z includes both physical endpoints. All 1,220,216 nodes are addressed by integer coordinates. Face widths grow from 4 to 256 texels, doubling per level. A direction can be skipped when its entire interval starts beyond the capture. Window directions retain access to the exterior.

[ProbeQuality](src/Rendering/ProbeQuality.cs) sets base width, face width and level count. The number of vertical intervals at L0 is half the horizontal count. Width × face width stays constant across levels. Let p be the largest base spacing in physical units, N the horizontal count and s = 3(2ⁿ − 1). Band n begins at p·s/(1 + s/N) and ends where n + 1 begins. The first near distance is zero. The last interval runs to the world boundary. Adding layers splits the distant interval without shifting earlier boundaries. A cubemap face is skipped only when its innermost corner ray cannot reach the volume, accounting for the signed position of the grid within the capture. Individual rays clip to the volume and to the occupied vertical range. A clear window ray evaluates the exterior at its intersection with the Farm plane. [ProbeResize](src/Rendering/ProbeResize.cs) checks maximum texture dimensions, memory for the entire new grid plus inspector scratch space and the available driver budget before replacing GPU grids. A conservative allowance applies where the driver exposes no free-memory counter. Allocation is staged while the active grid remains usable. A successful swap resets history and invalidates outstanding timing queries.

At the default settings each horizontal slice has six 512 × 512 face atlases in one RGBA16F image. Skipped directions reserve slots within that slice. The sweep reuses one L0 slice and two slices per coarser level, totaling 156 MiB. Both complete irradiance images together use another 97.5 MiB. Each packs 65 L0 slices in five columns and thirteen rows with six cosine lobes per cell. The performance panel also counts the solid grid, window records and inspector textures. Driver overhead and CPU copies are separate.

[VolumeShader](src/Rendering/VolumeShader.cs) traces through a compact occupancy grid of the published triangles. It skips empty 8³ bricks and bounds traversal by the number of coordinate planes crossed. Each direction locates up to eight parent nodes using the actual phase of both grids. Each parent supplies a 2 × 2 block of higher-resolution directions. On faces at least four texels wide the rays can share the start of the interval. Each branch then traces to the exact start of its parent subray. Backward connectors are rejected. A hit returns the local surface color, including black for an unlit occluder. A clear path continues with the parent's merged radiance. Cube solid angle and trilinear distance weight the branches after visibility. The solver reads exact texel centers within each face.

[VolumeLighting](src/Rendering/VolumeLighting.cs) advances a strip of a horizontal slice per eligible gameplay frame. It uses previous GPU times for that level to target 5 ms of tracing. This is a soft budget. The sweep (69 slices on Balanced, 134 on Full reference) computes each parent plane before its finer neighbors and retains it until both sides have used it. All base L0 slices become visible together. The local pass can publish independently. [GPU timing](src/Rendering/VolumeTiming.cs) sums asynchronous elapsed queries over the sweep and reports wall time separately. The camera uses the completed volume for diffuse return inside the published region. A new indoor surface starts with direct light alone. Outside, the initial return is the analytic sky hemisphere on that side until a valid return arrives. The coarse chart remains available for legacy receivers. Local translucent scattering stays separate. A perfectly flat outdoor plane without actors keeps its analytic sky response unless inspected.

For live outdoor lighting [the coverage calculation](src/Rendering/ProbeRegion.cs) uses the 75% zoom footprint from the display size and actual zoom. This preserves coverage on a closer crop without increasing the number of probes per game pixel. A wider custom view always fits first. The map extent clamps the footprint. Walking still streams pages, with directional prefetch. A device below the prefetch budget falls back to current-view demand. The projection and compositing passes keep the actual display crop. Growth of a large surface atlas preserves both the latest return and any partially gathered successor where the site layout is unchanged.

[Adaptive](src/Rendering/LocalProbes.cs) adds a world-space directory of up to 24 blocks, each with eight intervals per axis and a halo of one sample on each side. A block covers 16–40 game pixels across. Camera motion changes demand. An exact address check keeps wrapped slots from lighting a different location. Each update chooses a block using current demand, age, actor footprints, projected sun, light sources and height changes. It traces complete first hits against the current lit sheet while the main cascade continues to use its pinned snapshot. Only a complete block becomes addressable. The following exchange refreshes affected surface rows and any overlapping pending blend. Open boundaries fade over one cell. When no refined links pass the visibility test, surfaces use the coarse solution.

[The diffuse pass](src/Rendering/VolumeShader.cs) stores degree-two spherical harmonics in an equivalent polynomial basis. For an incoming unit direction d, the normalized cosine convolution uses 3/8 + 2t + 15t²/8 where t is the dot product of d and the normal. Six axis evaluations encode the constant, linear and diagonal terms. Three mixed coefficients encode xy, yz and zx. Signed RGB is retained until evaluation and six alpha values carry clearance. Direct shadows, specular response, ray visibility and the directional cube inspector stay independent of this approximation.

In **3D probe grid**, **First hit** shows what the selected point sees along straight rays, including contacts outside the selected distance interval. The star marks contacts in that interval. **Merged** reads the actual directional result for the current level and farther levels. The Z slice integrates that result over solid angle. Skipped faces have zero weight in the stored light sum.

### Native surface lighting

A sweep pins one generation of the surfaces until the last strip. A new large streaming sheet can copy retained rows from that GPU snapshot. Pose changes update the old and new shadow regions for ceiling panels and stable sunlight. Light changes, layout changes and unsupported shadow combinations trigger broader recomputation. Camera records wrap on both axes while the actor patch has independent storage. See [measurements and remaining costs](tools/probe-study/README.md).

[SurfaceAtlas](src/Rendering/SurfaceAtlas.cs) rasterizes the published triangles on each triangle's dominant axis. A flat 16 × 16 tile has 256 samples even when an object covers it. Distinct sheets within a cell link to separate records. Each record carries a map position, paint, material, normal and link. Two adjacent lighting texels hold the opposing sides. [ProbeContacts](src/Rendering/ProbeContacts.cs) adds posed bodies, the farmer's own paint and any active ceiling fixture. Physical cutaways and a ceiling sheet participate when hidden from the camera. Unpainted surfaces use the underlying artwork where available and otherwise a neutral pigment. The grid approximates subpixel geometry with local tangent planes and visits up to 16 overlapping contacts per cell.

**Lighting at one sample.** The [sender pass](src/Rendering/ProbeShader.cs) lights each side at the surface position. The sun uses pane visibility and filtered stationary and moving depth. Colored transmission stays in RGB. The orb and fixtures evaluate the emitting shape at the contact. A ceiling panel is integrated over its emitting footprint using visibility to individual positions on that footprint. The visible angular moment also controls the width and direction of its highlight. The emitter remains visible in first-hit images. Its direct contribution is excluded from the diffuse return to prevent counting it twice.

The shader converts pigment from sRGB to linear reflectance, using 0.96 × (1 − metalness) × linear pigment for diffuse reflection. In the renderer's normalized irradiance units the outgoing value is emission + reflectance × (direct + incoming). The local gel model can add a short-range scattered term to incoming. There is no global per-bounce brightness multiplier at 100% indirect. Each encounter absorbs energy according to the surface. Only diffuse light and emission feed the next sweep. A bare metal mirror's reflected scene is outside this approximation.

**Surface return.** Six cosine integrals at each fine node approximate an arbitrary receiver direction. Opposite integrals separate the linear directional term from the symmetric term, which uses squared normal components. With a white upper sky and black ground the expected irradiance at 60° is 0.75. Squaring both terms previously gave 0.625. Each trilinear link must be on the correct side and clear of geometry. For strong axial normals, a depth mismatch over half a cell reduces weights across low overhangs. If all links fail, the search widens to a 3 × 3 × 3 neighborhood. Rays still start at the receiver. If no probe can see it, the return stays black.

**Time.** A sweep pins one set of surfaces and their outgoing radiance. The current pose, shadows and direct lighting keep updating for the camera. All heights publish together. Large surface sets gather the new result in batches of 112 rows. When a second incoming buffer fits, a smooth transition over 3–16 presentations blends returns at stable surface addresses before the next snapshot. An unchanged scene can stop after ten returns. This is a work limit. It does not certify convergence. Opening the grid or surface inspector keeps the solve active.

**Presentation.** The live and orbit cameras resolve visible contacts to the same side of the same outgoing sheet. Sun and panel highlights use the measured transmission and the view direction. View-only gloss, overlays, aerial scattering, exposure and optical blur do not feed the diffuse solution. [SurfaceRadiometry](src/Rendering/SurfaceRadiometry.cs) uses a single shoulder above 0.75 followed by sRGB encoding. Adaptation still runs on the displayed frame. The surface inspector's Camera number includes the display transform and current gain on the outgoing term. Water, unregistered trim and uncalibrated receivers can still use the older composite path. The older chart and its debug images are separate from the new sheet.

**Map addresses.** [ProbeRegion](src/Rendering/ProbeRegion.cs) expands the visible world footprint by at least 144 art pixels, rounded to 64-pixel map pages. On outdoor walks, reserve ahead of travel accounts for the age of a pinned snapshot, capped according to available GPU memory. On higher memory budgets a 64-pixel page also stays behind the farmer through a reversal. Zoom changes the footprint. Each grid aligns independently to the map origin. Resident rectangles include interpolation neighbors. Slice storage stays allocated while inactive nodes skip tracing. Overlapping fixed patches retain their slots, and retired slots are reused. Scene replacement resets history even where coordinates coincide.

**Diagnostics.** [Surface probes](src/Rendering/SurfaceInspection.cs) displays actual residency and per-side GPU values. The Room projection hides the camera-facing boundary and panel for inspection. Floor includes shadowed ground under the bed and farmer. Use Actors to isolate painted poses. Other probe images below describe the coarse chart and its separate timing. See [the shared-light measurements](LIGHTING-STUDY.md) for the current build.

#### Earlier bedroom measurements

The following measurements predate the shared sender and used a 192 × 192 starter bedroom at 7:30 AM with Surface probes open on a GTX 1080. Each row averages three sweeps after switching in place. The 137,369 sites included 709 farmer samples. Probe texture totals include about 17.2 MiB for surface data and indexing. The CPU site and cell arrays held 11.2 MiB. These figures exclude other render targets, inspector readback, the game and driver overhead.

| Base face | Density | Layers | GPU ms per sweep | Elapsed ms per sweep | Probe MiB | Dark farmer pixels of 308 |
| --- | --- | --- | --- | --- | --- | --- |
| 4 × 4 | 1× | 7 | 2529 | 3022 | 270.7 | 0 |
| 2 × 2 | 0.5× | 6 | 186 | 1150 | 37.8 | 0 |
| 1 × 1 | 0.25× | 3 | 39 | 518 | 19.1 | 4 |
| 4 × 4 | 0.25× | 5 | 116 | 602 | 25.6 | 4 |
| 8 × 8 | 0.25× | 4 | 341 | 600 | 39.9 | 4 |
| 16 × 16 | 0.25× | 3 | 1365 | 1482 | 78.9 | 4 |
| 1 × 1 | 2× | 8 | 1307 | 4392 | 842.2 | 0 |

Dark means the sum of outgoing RGB was at most 0.00001 after three sweeps. All 980 sampled bed-area pixels were above this threshold in every run. Quarter density missed four shaded farmer pixels even with wider faces. One slice advances per presented update, so reducing angular work can save GPU time without reducing elapsed time proportionally.

### Directional radiance cascades

This section describes the projected chart. For camera contacts resolved to native geometry, follow [Native surface lighting](#native-surface-lighting) and [Spatial radiance cascades](#spatial-radiance-cascades).
[Four fragment passes](src/Rendering/RadianceCascades.cs) trace contiguous intervals in a 2D field fixed to the art projection. Each probe is anchored at the physical position and normal of its surface. The chart includes fixtures beyond direct view to cover the outer rays and interpolation taps.

| Probe spacing in art pixels | Angular bins | Sample distances in art pixels, step 4 |
| ---: | ---: | ---: |
| 4 | 8 | 4–8 |
| 8 | 16 | 12–20 |
| 16 | 32 | 24–44 |
| 32 | 64 | 48–92 |

A direct-only outgoing texture supplies the color of a lit surface for one colored bounce. In cascades mode the incident light includes fixtures, the sun, the cursor lamp and 30% of the ambient sky or room tint. The sun uses the existing static triangle depth map. The soft cursor and eligible fireplaces resolve their own visibility on the world chart from static and posed triangles. Only the comparison mode uses four of the sixteen cursor views. Daylight adaptation applies once to the artificial sources. Moving the cursor updates direct light immediately. Nearby motion can share six draws of bounce work, followed by a final update at rest. A sky change refreshes the whole field through the same patch budget.

The resolve also estimates short-range light exchange on textured surfaces. Each 4×4 cell measures the spread of its detail normals relative to the mesh. It gathers direct color from four adjacent cells on the same plane, weighted by the relief at both ends and checked against the front depth. Smooth planes contribute zero through this path. A common response curve lifts faint returns while keeping strong colors bounded. The indirect inspection and combined lighting sample the same result.

Each direction stores RGB radiance and remaining transmittance. A hit blocks the continuation even if the surface is black. The march checks the native-resolution depth of the static triangles between chart samples and integrates up a continuous vertical face while it stays visible.

Starting with the farthest interval, each finer level interpolates compatible coarse probes and averages the two angular bins covering its direction. It composes `L = Lnear + Tnear × Lfar` and `T = Tnear × Tfar`. Only the final pass integrates the eight directions. Two reusable pairs of half-float textures carry RGB and transmittance alongside the energy-weighted direction. Dirty patches share direct updates and cache the resolved result for fades.

The preview clock displays whole minutes while the renderer uses fractional minutes. The direct pass, moving senders and static probes integrate a one-pixel footprint across four transmissive neighbors without sampling adjacent mask rows. Caster clipping and actual window geometry retain their hard boundaries.

At sunrise the main farmhouse uses the ground-floor glazing in the native 272×432 house atlas. The map doorway registers the exterior threshold to the inside face of the near wall. The cutaway can hide this wall without hiding the light. The collector checks for a corresponding wall run and samples blue glass inside the measured windows of the current upgrade. The cottage has an 18-pixel-wide opening split on a real mullion into two non-overlapping 16×32 masks. Roof windows, custom layouts and the exterior farm scene are outside this approximation. The GPU switches the receiving half-space, shadow clipping, pane traversal and probe send together as the sun changes sides.

For rear-wall window furniture the GPU projects the incoming daylight ray through the measured 16×32 pane mask at its wall mount. Both direct and sending passes use that mask. The sun depth pass clips the backing wall at the opening and retains geometry between it and the floor. A clear depth texel admits sunlight even beyond the farthest caster. Map artwork without a registered window and the CPU fallback keep an opaque roof.

A ray leaving the wall now integrates the visible floor beyond the first strip at its foot. Each strip is weighted by its apparent angular size and both surface orientations. A change of level, an intervening triangle or the end of the plane stops the search. At resolve, incompatible neighbors lose their weight and dark samples from the same plane keep theirs. This reduces dark grid seams without borrowing through a wall.

The sending pass samples the surface normal map, metalness and roughness at the center of each probe cell. It estimates a dominant reflected direction from the brightness-weighted incoming light. Broad sky fill and opposing lights reduce that direction’s strength. Each interval evaluates the reflected lobe toward the receiver. Low roughness concentrates the return, especially on metal. Diffuse relief remains broad. The geometry normal still determines whether two surfaces can see each other.

At resolve the GPU filters incoming direction with the same spatial and temporal weights as radiance. Each receiving pixel uses its detail normal, roughness, metalness and viewing direction. This first angular moment approximates a single lobe. It cannot separate two bright reflections arriving from opposite directions. Moving sprites look up the static chart at their supporting elevation under the receiving point and attenuate with height. An occluded support can leave gaps. Moving sprites do not become persistent bounce sources.

**Reflections** isolates view-dependent highlights and water reflections. **Indirect light** isolates the contribution after receiving material response. **Returned light** in the probe inspector gives the earlier incident field.

The foremost painted surface supplies most samples. Hidden floors, thin walls and bridge undersides can miss light or leak color. The front wall has its own chart. Moving bodies block direct light, and a body in a window beam also sends color into the ceiling. The software fallback omits these GPU passes.

In the SMAPI console, run `pbr_probes status` for device, fixture counts, queue age, CPU submission time and texture memory. Use `pbr_probes direct`, `send`, `bounce` or `combined` to inspect contributions. Send shows the unfiltered static source cells in cascades mode. Bright colors clip in the diagnostic display. Use **X → Graphics → Inspection views** to switch channels. Select **RGB** for the combined result. Q and C retain their graphics and material bindings.

Run `dotnet run --project tests -c Release -- --gpu-check` and `--composite-bench` on each target GPU. The synchronized 320×180 test measures the compositor separately from the complete game frame.

### Historical comparisons

The following measurements include retired renderers. The current build uses projected Cascades exclusively. Legacy settings for the old renderer are ignored. The live cube slices and atlas exporter depended on that renderer and have been removed.

### Visibility-checked handoffs on Debian

The previous 3D renderer (366f022) blended neighboring directions without verifying which surface they reached. The comparison below used the same offline SMAPI farm copy on Mesa NV177, 1920 × 1080, clear weather preview, air scattering off, 100 stationary frames and the same 120-frame moving cursor path after warmup. Numbers show previous → updated. The two runs were consecutive, so animations and frame pacing vary.

| Location | Time | Still FPS | Moving cursor FPS | Moving p95 ms | Grid 0 mean absolute luminance error |
| --- | --- | --- | --- | --- | --- |
| Farmhouse | 6 AM | 59.93 → 60.00 | 59.88 → 59.65 | 20.16 → 20.37 | 0.01454 → 0.00044 |
| Farmhouse | 6 PM | 60.31 → 60.01 | 59.77 → 59.79 | 19.08 → 20.13 | 0.01446 → 0.00039 |
| Barn row | 6 AM | 38.08 → 40.28 | 29.97 → 30.04 | 43.75 → 41.32 | 0.03448 → 0.00202 |
| Barn row | 6 PM | 37.57 → 38.53 | 30.80 → 29.25 | 42.10 → 44.50 | 0.03500 → 0.00170 |

For each live export, compare merged linear luminance (0.2126R + 0.7152G + 0.0722B) against its uninterrupted ray. The axial and old radial clips have different reach, so this comparison uses only matching grid positions, directions and identical exported signed first-hit distances, including shared misses. Across 3,005,602 of 3,145,728 grid 0 rays, mean absolute error fell from 0.02694 to 0.00130. All 3,145,728 updated grid 0 rays agreed with the reference on blocked versus open. This measures consistency with the static trace. It cannot certify the underlying scene or the final shading at a receiver.

At 6 AM the kitchen’s indirect preview mean luma rose from 15.49 to 20.26 on the 0–255 display scale, combined from 118.93 to 121.24. At 6 PM the barn front went from 22.96 to 29.59 indirect and 45.33 to 47.27 combined. Direct means changed by at most 0.01 in those samples. Measured every other pixel in each axis, kitchen [523,742) × [85,431) and barn [408,845) × [108,300).

Roughly 22% of distant grid 0 hits indoors and 25% outdoors could reuse a parent. Others used the cached original hit. Reported probe textures stayed at 21.52 MiB indoors and rose from 69.70 to 72.08 MiB outdoors with the extended triangle crop. The 320 × 180 compositor benchmark with 128 lights measured a median synchronized four-draw color refresh of 7.04 → 6.34 ms on Intel Iris Xe and 42.93 → 47.54 ms on NV177 across four runs per build. The barn scene still falls short of 60 FPS.

### 3D versus projected on Debian

This earlier comparison predates the visibility checks above. On Mesa NV177 (25.0.7, OpenGL 4.3), two consecutive offscreen SMAPI runs used the same disposable farm, a clear time preview, 1920 × 1080 and scattering in air disabled. The previous build used the projected solver. The new build used the live volume. Both used the same indirect strength and highlight response. Each cell below is **projected → 3D**. FPS was measured over 100 stationary frames and 120 frames on the same cursor path after warmup.

| Location | Time | Still FPS | Moving cursor FPS | Moving p95 frame ms | Probe textures MiB |
| --- | --- | --- | --- | --- | --- |
| Farmhouse | 6 AM | 60.00 → 59.95 | 59.16 → 59.66 | 21.43 → 21.59 | 1.65 → 21.52 |
| Farmhouse | 6 PM | 60.03 → 60.14 | 59.79 → 59.75 | 19.70 → 21.76 | 1.65 → 21.52 |
| Barn row | 6 AM | 38.35 → 34.10 | 29.17 → 27.25 | 53.33 → 45.96 | 14.20 → 69.26 |
| Barn row | 6 PM | 34.62 → 34.63 | 28.02 → 27.76 | 49.55 → 44.40 | 14.20 → 69.26 |

These are short game samples including frame pacing. Probe texture counts come from the renderer and exclude driver overhead, other render targets and any spare visibility buffer allocated after recentering. At the barns, even the stationary 95th percentile exceeded 70 ms in both builds.

At 6 AM the kitchen floor and living room direct images had identical sampled luma. The indirect channel averaged 20.99 → 12.36 on the kitchen tiles and 13.10 → 15.56 on the living room floor. In the 6 PM barn view the facade changed from 11.49 to 17.12 and the open path from 6.93 to below 0.01. These are display luma values on a 0–255 scale, sampled every other pixel in fixed crops. Flat ground can receive very little bounce when the upper hemisphere sees mostly sky. Brightness alone is not a measure of accuracy.

At the same high-detail farmhouse capture (80, 108, 0), all 8,101 previously unpainted hits in the first north-facing slice now returned nonzero color. All 4,882 open rays remained open. This checks coverage on that slice. Reconstructed artwork can still be approximate. The hardware regression independently checks a hidden ceiling, two receiver heights, colored rug bounce through window glass, stale light removal and agreement between live and independently traced opaque intervals.

The separate synchronized 320 × 180 compositor test used 128 lights and a moving occluder. Four rotating rounds on each GPU gave the following medians. Refresh includes every draw to settle a simultaneous retint. Steady time is the median of the four per-round medians. The cached 3D field took four draws to refresh, versus 23 for projected. Initial geometry and lighting took 28 versus 23 draws. These benchmark timings exclude the rest of the game.

| Mesa GPU | Steady frame ms, projected → 3D | Full color refresh ms, projected → 3D |
| --- | --- | --- |
| Intel Iris Xe | 1.59 → 1.69 | 56.44 → 9.55 |
| NV177 | 7.69 → 9.27 | 138.74 → 41.67 |

### Earlier projected bounce on Debian

Offline SMAPI compared the same 1920×1080 regions before and after the environment update, using the original four-level build at `68c3f49` and the updated renderer at `6c2c59b`. The table reports mean display luma in the indirect view (0–255, Rec. 709 weights on RGB bytes). It includes the native pointer when visible. The weather channel now tracks the mouse, so that pair also changes the lamp position.

| View | Before | Updated |
| --- | ---: | ---: |
| Farmhouse with TV off | 0.00 | 12.60 |
| Weather channel, above the dialogue | 0.16 | 18.87 |
| Greenhouse | 0.00 | 12.86 |
| Starter farm, 9 AM | 0.07 | 10.81 |
| Torch by the red barns, 10 PM | 1.46 | 11.51 |

The first four scenes used NV177. The last used Intel Iris Xe and the same 150×120 crop as the earlier barn comparison. Its combined luma changed from 78.51 to 83.57. Direct alone measured 77.89 and 77.79. Separate captures can differ slightly with animation.

In two updated runs on Intel, cascades measured 59.3–59.4 FPS stationary and 35.2–36.5 FPS on the moving route. Two grids measured 59.6–60.2 and 33.0–34.5 respectively. Another game session was open. Use these numbers for within-run context only. The standing window spans 180 frames per run and the moving window spans 360. Full cache refresh took 55–56 draws with cascades. The hardware test measured a red sum of 632 on Intel and 630 on NV177 through the open gap, and zero on both after closing the screen.

### Four-level comparison on Debian

The following measurements predate the environment and relief update.

The same Release build switched between the previous two-grid path and cascades in offline SMAPI, using a copy of a populated Standard Farm at a 10 PM preview. The Intel Iris Xe ran Mesa 25.0.7 with an offscreen 1920×1080 back buffer. Each of four runs (old, new, new, old) recorded 180 stationary frames and 360 frames moving laterally past torch-lit barns. Captures were outside the timed windows. Rates pool the two equal-length runs for each mode.

| Farm test | Two grids | Cascades |
| --- | ---: | ---: |
| Standing, FPS | 60.1 | 60.1 |
| Moving, FPS | 43.0 | 45.4 |
| Moving, p95 frame times by run | 32.61 / 30.92 ms | 25.13 / 29.78 ms |
| Full field after switching, mean | 1.17 s | 0.82 s |
| Stationary lights submitted, including offscreen sources | 25 | 34 |

Both paths fell below 60 FPS in motion. The scene, presentation timing and other laptop workloads affect these short samples. Resolving the field once per change allows subsequent fades to reuse the same result. The 1280×1040 chart needs about 5.9 MiB of extra GPU storage for depth, the resolved field and interval scratch.

Bounced light is subtle in combined color. In a 150×120 screen crop around one torch beside two red barns, 2,381 pixels crossed a red-channel threshold of 4/255 in the old indirect-only view and 5,174 did with cascades. Both runs repeated these counts. For a controlled comparison, [the GPU wall test](tests/ProbeChecks.cs) sums the red channel across 33 pixels at 42 and 62 art pixels from the face. The old result was 0 at both distances. Cascades returned 99 and 33. Closing a gap with triangles absent from the coarse grid reduced the 42-pixel sum from 99 to 0.

The separate 128-light compositor benchmark alternates order over four rounds per mode. Settled time is the median of four 100-draw medians. Retint time is the median total across all draws needed to settle after changing every source color, including synchronization. It spans multiple frames.

| Mesa renderer | Settled two grids → cascades | Retint two grids → cascades |
| --- | ---: | ---: |
| Intel Iris Xe | 1.55 → 1.59 ms | 39.30 → 40.86 ms |
| NV177 | 10.27 → 9.81 ms | 201.22 → 146.82 ms |

On Intel, the isolated compositor took slightly longer even though the farm route improved. Retint times varied from 32.70 to 74.94 ms on the new path. These are Linux driver measurements. Windows and macOS still need native checks.

## Debian fixture measurements

These earlier figures cover the two independent grids before the four-level merge.

On [24dcfb5](https://github.com/tabutyn/stardew-pbr/commit/24dcfb5228666ce1a43fa147812a18f4ee23fd26), a disposable SMAPI 4.5.2 session ran the Object Reviewer in Stardew Valley 1.6.15 on Intel Iris Xe, Mesa 25.0.7. The private game copy used system SDL2 for a GPU-backed offscreen 1920×1080 buffer. The test placed ordinary torches in a deliberately dense cluster at 10 PM. Times are intervals between game render callbacks, including game work, with no screenshot readbacks during measurement. There were 180 intervals per stationary sample and 399 per scripted sweep of about 34 tiles out and back.

| Run | Average FPS | Median ms | p95 ms | p99 ms |
| --- | ---: | ---: | ---: | ---: |
| Stationary, no fixtures | 59.0 | 16.48 | 24.77 | 28.08 |
| Stationary, 128 fixtures | 60.0 | 16.45 | 28.99 | 31.98 |
| Sweep, no fixtures | 58.2 | 17.22 | 22.92 | 25.92 |
| Sweep, 128 fixtures | 57.4 | 17.69 | 22.80 | 27.13 |

Treat small differences as run variation. The sweep missed the 60 FPS target. Individual frames also exceeded 16.7 ms at rest. Visible lights went from 128 to 60 and back with zero static cubes redrawn. The first lamp appeared on the next draw and finished updating after 27 draws (455 ms). Adding another 127 simultaneously took 72 draws (1.17 s) to settle. The active count fell to zero on the next draw after removal. Both cameras showed 128 lights, and the save clock stayed at 6 AM.

In three rotating benchmark rounds on the same Intel GPU, medians of the 100-draw medians were 1.21 ms for uncached direct only, 1.42 ms for one grid with bounce and 1.39 ms for two grids with bounce. The median synchronized time for the complete 128-light color change was 67.74 ms with one grid and 65.92 ms with two, spread across 23–24 draws. The two grids cut the number of far samples by about three quarters. Timing differences are small and occasional synchronized stalls exceeded 30 ms in all three modes. The benchmark allocated 31,715,328 bytes of fixture textures and 208,960 bytes of probe textures at this size.

Both Intel Iris Xe and NVIDIA NV177 passed the hardware checks on Debian with the game's SDL. Native Windows and macOS driver timings remain open. During development a separate native TV and Town route verified two weather frames, a controlled blue tint, immediate switch-off, two sign sources and no residual sign light back in the farmhouse.

## Room lighting and exposure

The capture uses the native floor groups in decorated interiors. Other interiors use connected floor regions after trimming a tile around their boundaries to separate narrow passages. Centers stay in map space when the view moves. Wall trim and wallpaper determine the room height. Window cuts preserve horizontal cap triangles. The lighting ceiling sits 24 units above the highest cap and the fixture hangs six units below the ceiling. A standard wall at Z 48 therefore has the light at 66 and the ceiling at 72. The default square spans 24 art pixels. The X panel also offers a strip, two strips and a ring. Each room uses its largest unobstructed floor rectangle for 1 × 1, 2 × 2 or 3 × 3 fixtures. Multiple panels leave up to one tile of clearance around the array for wall trim. Sizes range from 4 to 96 pixels within the available spacing. Power ranges from 0 to 1,000% per room and divides equally among the panels. Isolation suppresses sun, sky, moving light and other fixtures for this session. [CeilingPanel](src/Rendering/IndoorLights.cs) registers one physical fixture per panel. The old direct shadow estimate treated a broad light as four points. Those points could leave separate dark outlines around one farmer.

[LightPanels](src/Rendering/ProbeContacts.cs) distributes 48 visibility rays over a single panel, 12 per panel for a 2 × 2 array or eight per panel for a 3 × 3 array. [The panel integral](src/Rendering/VolumeShader.cs) weights each clear ray by source angle, receiver angle, distance and power share. The surface receives this direct light once. The fixture can appear in an inspection ray. Only the reflected part of the light should reenter the diffuse solve. All panels brighten through dusk to 2.5 times daytime output. Isolation draws the selected shape at the fixture height. The lighting ceiling still participates when the camera cuts it away.

The lit GPU view draws the moving lamp at its actual world position. A ray from the visible surface toward the camera clips the orb against foreground geometry. The radius comes from lamp collision and the core from the emitting source. The projection compensates for the vertical stretch of the game art as the camera rotates. The surface selection ring remains on the picked object. **R** toggles both the orb and its contribution to direct and indirect light. **X → Graphics → Lighting** scales the collision radius, visible body and finite source together. The brightness control multiplies the time and weather response. Caves keep their fixed baseline.

**Windows and shadows.** The rear furniture and the exterior facade supply the two transmission masks. The wall builder cuts the wallpaper, trim and sash at the same coordinates. A transmitting texel has no casting triangle. A narrow crossbar still blocks light. The painted window remains available to the game camera, with its stock glow excluded from the lit view and the private albedo capture. The renderer uses the original depth shader for successfully cut walls. Unresolved geometry retains the aperture discard fallback. The mask also limits sun to the interior half-space reached through a real opening, since the visual camera cuts away the ceiling.

**Farm exterior.** A room capture reads the seasonal Farm map. Each 4 × 4 source patch contributes a diffuse sample of Back. Buildings, Front and AlwaysFront supply the additional scenery visible through the glass. The sightline moves with the viewing direction. The exterior is a projected map, so live characters, crops and loose objects are absent. The outdoor sun pass uses the farmhouse model at its map placement, the same triangle depth projection as the room and a software raster of the yard shadow. The two depth fields keep the roof from covering the cutaway interior. Rear and front rays use the corresponding edges of the exterior foundation. Rooms without a mapped yard use neutral diffuse ground.

**What a downward probe sees.** In the spatial solve, a direction hits an interior surface, passes through a clear opening or leaves the active volume. Interior hits read the diffuse value from the pinned surface snapshot. A window ray continues to the seasonal exterior. [VolumeShader](src/Rendering/VolumeShader.cs) uses the outdoor ground response for a downward ray and the sky for an upward ray. Opaque mullions can interrupt a path. The world outside the room uses a mapped ground plane with house shadows.

**Projected chart.** The GPU integrates nearby indoor contacts and samples the smaller exterior solid angle separately through 4 × 4 patches of the opening. Each clear ray continues to the outdoor ground. Both surfaces use the sun direction, the cosine of incidence, shadow visibility, sky light and the same diffuse return curve. Shadowed yard samples receive only sky light. The indoor sender checks moving depth as well as static depth. The moving surface contributes its own albedo and normal from the current pose, with both depth tests applied again. The ceiling integrates that contribution before diffusion and the cascade resolve. Static visibility links survive changes to the sun, pose and color. A full partition stops the return. Neither the displayed scenery nor the old white glass is a source.

The exposure meter combines the logarithmic and linear averages of the unadjusted whole view. Its response times are 0.72 seconds when increasing gain and 0.38 seconds when decreasing gain. It preserves black pixels and rolls off bright areas without changing the underlying light probes.

## Ambient occlusion and lamp balance

The game and Model Preview share [the map pass](src/Rendering/GpuComposite.cs) and [the lighting shader](src/Rendering/GpuShader.cs). For each visible point the GPU samples three distances in each of eight directions. It keeps the strongest horizon in each direction. The normal comes from the surface geometry so a painted grass normal cannot occlude flat ground.

Ballroller's Ambient Lightmap Lab stores ambient occlusion separately from direct lighting and filters it within matching surface charts. The live camera also sees moving actors. Instead of requiring packed UV charts, the shader uses a 3 × 3 tent filter with the lab's 0.9 normal agreement threshold, matching surface types and limits on world distance and distance from the tangent plane. The filter runs when the map is sampled. Applying the weight after filtering lets the user adjust contrast without rebuilding geometry. The visibility affects the remaining outdoor base and the diffuse sky. Merged cascade rays estimate how much of the horizon is open, and nearby geometry controls the upper sky. Occluders hidden from the camera or outside the view can be missed. A static offline lightmap could capture those, but would need additional handling for moving and edited geometry.

The extra map takes eight bytes per receiver, including the patch behind the player. The renderer can reuse it across changes to the lamp, reflected color or weight when the visible surfaces stay fixed. A changed pose or full upload can require a new pass. No map readback is needed for play. The software fallback lacks the GPU map.

### Matched tests

- A private Fall 3, Year 2 farm copy supplied four views at 9 AM. Each comparison reused one camera, sky, lamp, actor set and native color buffer before aperture. A single ring missed wider contacts. Three distances preserved contacts farther from the walls. Filtering reduced the visible parallel lines along barn roofs at 600%. The slider defaults to 100%.
- In the 60 × 14 review path sample below, moving the cursor lamp onto the path raised mean brightness from 129.6 to 163.1. The previous build went from 149.4 to 169.2. The full daylight diffuse multiplier for the lamp is now 0.49. Matte and glossy highlight headroom are 0.055 and 0.185 respectively. No sampled path channels reached 255 in the spring morning, noon or winter tests.
- One Apple M4 run of 90 synchronized 320 × 176 moving-lamp composites measured 1.175 ms median and 1.435 ms p95 with steady receivers. This excludes setup, gameplay and aperture.
- Reflections of curved actors now project the two edge intersections and the triangle split of each opaque texel through the water plane. Continuous spans cover the curved body. Real gaps between limbs stay open and the bank still occludes farther rays.

## Daylight gain and lighting study

The following results document the earlier daylight study before the ambient map and revised lamp balance above.

Clear sun and the full-strength cursor used to add together before the output textures were packed. Lowering the lamp by itself left red at the display limit on almost all of the nearby yellow path. The shared [fragment shader](src/Rendering/GpuShader.cs) now limits peak lighting **before** the live blend or the preview art multiplication. This preserves variations in the underlying sprite. Original view and diagnostic material channels bypass the change.

- **Exposure.** [Epic's exposure guide](https://dev.epicgames.com/documentation/unreal-engine/auto-exposure-in-unreal-engine?lang=en-US) describes fixed and histogram-based metering. The mod knows local dusk, roof cover and cloud cover. It uses that sky state directly so hovering over a gem or panning across snow cannot change exposure for the whole scene. At full daylight, cursor diffuse power is 25.5% and regular fixture diffuse power is 53%. Glossy surfaces retain more specular light. The blend returns to the prior response at night and indoors.
- **Levels and color.** [Khronos PBR Neutral](https://github.com/KhronosGroup/ToneMapping/blob/main/PBR_Neutral/README.md) and [ACES 2 chroma compression](https://docs.acescentral.com/system-components/output-transforms/technical-details/chroma-compression/) informed the curve comparison. The shipping shader uses a simpler soft shoulder on the illumination of a white receiver. Above a peak gain of 0.925, the excess d becomes h × d / (h + d). Headroom h is 0.065 on matte surfaces and reaches 0.225 on smooth ones. A single ratio scales the channels together. Neither framebuffer sampling nor a second color transform is required. Emission and reflected sky can still reach white.
- **Surfaces.** The shading normal weights cool sky and warm ground light. Direct sunlight still uses triangle shadows. For short-range ambient occlusion, eight neighbors in the visible position buffer contribute according to physical distance and angle above the geometric face. This inexpensive approximation shares the screen-space limitation of techniques such as [XeGTAO](https://github.com/GameTechDev/XeGTAO). Hidden and offscreen objects cannot contribute to this small ambient term.
- **Glow.** [Unity HDRP bloom](https://docs.unity.cn/Packages/com.unity.render-pipelines.high-definition%4017.6/manual/Post-Processing-Bloom.html) motivated a comparison of threshold and energy redistribution methods. Four two-pass blur trials included selective specular glow, luminance and peak thresholds, and redistribution of 12% of the light field. Broad glow washed out snow and dirt. Redistribution softened pixel detail. Bloom, atmospheric haze, rim light and procedural cloud shadows stayed experimental.

### Controlled comparisons

A local OpenGL harness exercised over 25 variants in nine setups. It used the mod's basin, 13 pickup models, fixed light and 16-source moving lamp with seasonal art. The table uses the same 60 × 14 path sample in a 320 × 176 spring morning frame. A pixel counts once if any channel reaches 255. Brightness is the Rec. 709 weighted mean of display RGB. The spread is the population standard deviation. The test excludes native weather overlays, HUD, player and final aperture. Experimental RGB curves approximate linearization with gamma 2. They are independent trials, not a sequence of filters.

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

Historical point sampling measurements. The current benchmark compares [live area shadows](#live-area-shadows) with the former 16-point cursor.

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
