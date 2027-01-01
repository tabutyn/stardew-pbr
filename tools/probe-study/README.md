# Probe performance and redesign

## Farm streaming and lighting reuse

Tested on Windows with a GTX 1080, Adaptive 4 × 32 × 5, aperture on, orb off. Original saves were hashed before and after each native test. The timed copy walks row 18 between tiles 62 and 30. Both endpoints use the same world grid. Discard the first ten frames of each leg. Changing zoom affects visible receivers even though probe residency is provisioned for the wider view.

### Development runs

Each row includes the preceding changes. The instrumented build uses GPU timestamps. Times are means per frame. Peak MiB covers GPU volume and surface textures including the staging buffer. It excludes the game, driver, other render targets and ordinary RAM.

| Build step | West 100% ms | East 75% ms | Direct GPU ms west / east | Peak MiB |
| --- | ---: | ---: | ---: | ---: |
| 9d02fd85 | 28.30 | 35.82 | 4.43 / 5.07 | 985.8 |
| Bound spare capacity | 28.47 | 35.58 | 4.41 / 5.05 | 914.8 |
| Prepare neighboring pages | 28.48 | 35.82 | 4.42 / 5.07 | 914.8 |
| Separate caster footprints | 27.40 | 34.97 | 3.35 / 4.02 | 914.8 |
| Time both gathers | 27.24 | 33.58 | 3.35 / 3.99 | 914.8 |
| Repay deferred rows and reserve after pose insertion | 28.09 | 36.24 | 3.56 / 4.20 | 914.8 |

The last run retained 2.93 million active contacts. Its longest region update was 24.54 ms versus 37.97 ms at baseline. Surface CPU arrays peaked at 319.2 versus 321.5 MiB. Sampled private process memory was 4,753 versus 4,854 MiB. Scheduling changed the division of work between frames. The faster intermediate result also completed fewer sweeps within the walk. A full return still requires many frames. A one-shot allocation failure injected in the second outdoor sheet forced compact recovery. Both legs and idle finished on hardware with the original grid. Compact mode can stall during later texture growth. A second allocation failure still propagates to the existing renderer fallback.

### Validation

At six points in motion across both zooms, the GPU recomputed direct illumination over every atlas row using the exact same poses, daylight and shadow maps. The cached draw agreed exactly on 34,576,384 oriented texels, including padding. At three points eligible for outgoing reuse, forcing a full exchange with the same incoming field also agreed on all 17,573,888 texels. These comparisons check reuse at fixed bounce state. They do not establish equal convergence time across schedules. The separate furniture test covers adding, moving and removing a table and moving the farmer. The mixed-light comparison covered 737,280 oriented texels with zero differences.

Turning at the farmhouse window with zero, one and four panels averaged 60.00, 59.87 and 59.14 FPS respectively. Frame p95 was 17.61, 17.96 and 19.23 ms. These are 430 frames each after 130 frames for the room to settle. GPU volume and surface storage peaked at 198.3 MiB in the room.

The in-game Performance panel now reports CPU submission time for context entry, exit, receiver upload, polling completed probe timers and drawing the overlay. These measurements exclude physical display scan-out. The shared texture fence is waited on immediately before writing the game textures. Private shadow and probe draws can be submitted before that dependency.

Run `dotnet run --project tests -c Release -- --frame-check` for the camera scroll, cold-upload and frame comparisons, and `--panel-check` for moving furniture. The existing `--gpu-check` retains the full transport suite.

### Four-leg outdoor replay

The final replay used normal rendering without the detailed GPU timers. CPU submission samples were taken every fifth frame. Each walking leg has 333–337 measured frames. FPS is the reciprocal of mean frame time.

| Route | FPS | Median ms | p95 ms | Max ms |
| --- | ---: | ---: | ---: | ---: |
| West 100% | 34.52 | 26.89 | 38.64 | 140.67 |
| East 75% | 27.63 | 35.64 | 48.66 | 141.35 |
| West 75% | 27.76 | 35.11 | 49.48 | 90.34 |
| East 100% | 36.21 | 26.00 | 38.47 | 76.43 |
| Stationary 100% | 44.48 | 22.50 | 32.29 | 39.73 |

Peak measured probe GPU storage was 915.3 MiB, CPU surface storage 321.7 MiB, process working set 2,724 MiB and private bytes 4,785 MiB. The walk and idle interval completed seven global sweeps. Local refresh and full-field convergence run on different schedules.

Splitting camera uploads into bounded batches reduced sampled CPU upload p95 from 5.42 to 1.93 ms and the sampled maximum from 22.99 to 4.71 ms versus the preceding four-leg run. Context entry and exit averaged 0.26 and 0.13 ms. Walking FPS ranges overlapped between runs. A 337 ms outlier before batching did not recur, but the remaining spikes above 100 ms are still unexplained. One 110 ms frame spent 79 ms in probe work. Other spikes had little recorded probe or region work. The outdoor target of 16.67 ms per frame is unmet. Before changing lighting quality, isolate wider-view receiver generation, GPU shading, probe work and waits outside the measured submission sections on those slow frames.

The Release suite passed 3,705 checks. The focused hardware runs passed 99 frame checks and 18 panel checks, including overlapping tests. Both outputs of a camera transfer crossing the staging buffer limit matched a fresh upload. The broader hardware run was stopped after 105 passes on the preceding build. The full transport suite was not repeated for the batching change.

## Window and outdoor frame audit

On Windows, GTX 1080, Adaptive 4 × 32 × 5, aperture on, cursor orb off. The figures below include the actual frame intervals in an offline copy. The GPU column spans the mod's timed GPU work. Submission, rendering and presentation overlap, so adding the CPU and GPU times would overcount. A long GPU interval can also include a wait for new commands. The 60 FPS target is 16.67 ms per frame.

| Route | Frames | Average FPS | Median ms | p95 ms | p99 ms | Mean GPU ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| FarmHouse1 window, empty ceiling | 430 | 60.02 | 16.64 | 18.22 | 19.30 | 9.65 |
| Same walk, one panel | 430 | 59.58 | 16.65 | 17.74 | 18.82 | 10.77 |
| Same walk, four panels | 430 | 58.78 | 16.63 | 19.38 | 33.21 | 13.59 |
| Farm west at 100% | 337 | 34.49 | 27.73 | 37.16 | 55.43 | 21.84 |
| Farm east at 75% | 333 | 27.40 | 34.74 | 50.36 | 62.93 | 26.06 |
| Farm stationary at 75% | 210 | 34.88 | 29.13 | 42.53 | 46.04 | 20.33 |

**Window.** The furnished 7:30 AM test paces the same stretch at y=352 game units and x=540–604, including pose changes. Each run discards 130 frames for the layout reload. All manual panels use 48 samples, 48 px width and the same individual power. The temporary layouts were removed. The prior build's automatic four-panel pass measured 17.28 ms on average and 19.33 ms p95. Its placement and power distribution differ from the manual run.

With four manual panels, ceiling work averaged 3.32 ms, other direct lighting 2.40 ms and probe work 4.57 ms. Nine of 419 matched GPU intervals exceeded 16.67 ms. On those intervals the global gather rose from 0.22 to 2.40 ms, local gather from 1.21 to 2.04 ms and the cascade slice from 1.99 to 2.41 ms. Panel rays went from 2.25 to 2.30 ms. The empty ceiling still misses the pacing target. One single-panel frame took 79.69 ms, with 62.29 ms between acquiring the graphics context and the first shading timestamp. That interval covers light resolution and timing instrumentation. It does not establish which call stalled. No reported collection pause exceeded 3 ms on this repeat. Rare much longer application stalls occurred on an earlier run. More tracing of waits and presentation is needed.

**Farm.** The outdoor baseline uses af4730fd, walking across row 18 between tiles 62 and 30 and reversing at the wider zoom. The first ten frames of each leg are omitted. The two directions and different visible objects confound a direct zoom comparison. The visible frame grows from 546 × 336 to 706 × 426, while the probe coverage is already sized for 75% zoom. At 75% while moving, probe work averaged 8.48 ms including 4.13 ms local gather, 2.08 ms global gather and 1.75 ms cascade tracing. Direct lighting used 5.04 ms. Pose, final shading and lens used 1.74, 1.75 and 1.42 ms. CPU submission averaged 16.52 ms and reached 26.75 ms p95. All 327 matched GPU intervals were over budget. Even standing still cost 9.11 ms of probe work.

Moving the surface region adds a second, intermittent problem. At 100% the nine shifts averaged 63.35 ms per frame versus 28.06 ms on other matched frames. The largest 176.92 ms frame spent 135.63 ms moving the region. At 75%, seven shifts averaged 57.71 ms versus 36.11 ms. A scheduling change alone cannot recover the steady outdoor deficit.

### Plan for consistent 60 FPS

1. **Measure presentation and remove waits.** Timestamp each side of context changes, timer query retrieval, buffer reuse and present. Read completed GPU queries asynchronously. Verify long stalls in a repeat with instrumentation disabled. Aim for less than 12 ms of CPU submission and 13 ms of GPU work at p95 to leave time for the base game.
2. **Prepare the next strip while walking.** In ProbeSolids.Move, prepare incoming world pages and their interpolation border off the render thread. Reuse stationary cells and queue only changed uploads. Swap complete pages together, retain the previous set through a reversal and measure memory at 75% zoom. Target under 2 ms of foreground work per shift.
3. **Stop shading unchanged receivers.** Track changes to occluders, emitters, sunlight and old and new actor footprints in LightSurfaces. Reuse stationary visibility, material and light contributions. Recompute every affected pixel including furniture shadows, off-screen casters and both sides of a window. Batch pose and receiver transfers.
4. **Schedule both gathers together.** In Receive and GatherRuns, coalesce dirty rows, reuse unchanged interpolation weights, and schedule global rows around urgent local bounce work. Publish a contiguous completed neighborhood. Preserve every direction, sample, bounce and grid level. Track the time to first response and full convergence to catch deferred lighting lag.
5. **Validate end to end.** Replay both directions at both zooms, stop, reverse, turn in the sunbeam, change the time and move furniture. Compare with full tracing at matching bounce counts, including hidden surfaces. Require unchanged shadow masks and direct colors, no increased indirect error or response latency, and sustained p95 and p99 under 16.67 ms. Record worst hitches separately. The table above is the baseline for these targets.

**Choose Adaptive in X → Graphics → Probe grid** for independent block updates and directional diffuse light. The four presets appear above the custom settings. Select a preset and choose **Apply grid**. Adaptive is the startup default. **Fast grid**, **Balanced** and **Full reference** retain the six-axis method for comparison. An unsafe allocation leaves the current grid running.

**Inspecting local updates.** In **Probe images → Surface probes**, select **Room → Incoming** and pin a lit surface near a moving actor. The readout shows the block index and how many local updates have elapsed since publication. The global counter can be unchanged while this probe changes. **Base SH9** means the point has no finer block. The cube inspector shows the underlying cascades. A directory entry tells you where the point is resident. A blocked interpolation path may still use the coarse estimate.

[The scheduler](../../src/Rendering/LocalProbes.cs) tracks up to 24 blocks, with an 11³ texture per block including a one-sample halo. World positions determine their keys. Age and scene features determine which one runs next. Complete live rays sample the current surface sheet, independently of the pinned global solution. The next exchange revisits affected surface samples and updates both sides of a pending blend. Admission and eviction include adjacent blend strips. The directory checks full keys before sampling and retires unused entries. In large locations (over 512 game pixels along either axis) each local face uses 2 × 2 directions. Smaller locations use 4 × 4. The local textures reserve about 3.42 MiB including scratch and directory. See [the diffuse basis and visibility checks](../../RENDERING.md).

## Farmer paint and ceiling shadows on the GTX 1080

The game-camera receiver and the surface sheet now carry the same pose token and source texel. A camera lookup for a painted moving pixel can only choose a matching site. Geometric distance selects a side or a sample within that identity. The farmer keeps the exact painted point and normal when the nearby triangle would change its orientation. Orbit still resolves unpainted surfaces by their 3D contacts.

Each [ceiling source](../../src/Rendering/PanelVisibility.cs) keeps two 24-bit visibility masks per stationary surface side. Furniture keeps a mask while its model and transform stay resident. A change of furniture invalidates the affected room cache. The dense ceiling above the lamps takes no mask space. A moving caster invalidates its old and new contact bounds. The shader tests the swept bounds against the light cone, schedules possible caster intersections separately for each panel, and reuses stationary visibility outside the moving interval. The panel sum still combines the complete set of sources at each changed receiver. Moving receivers retain full traces against the room and themselves, in parallel across the source samples. The front and reverse sides share a binary visibility result for a given ray because only one can face it. If scratch space is unavailable, the shader can trace inline.

In a room with an active 3D surface solution, the normal game view can defer the older 2D lighting chart. Daylight changes, exterior updates and chart inspection refresh it. The current direct lighting, moving shadows, surface exchange and SH9 volume remain active. Enclosed rooms stage incremental surface uploads in chunks of up to 256 KiB.

### Earlier movement replay

Private furnished Standard Farm copy at 07:30 with 15 furnishings, fireplace, 100% zoom, Adaptive 4 × 32 × 5, aperture enabled, orb disabled and normal maps enabled. Four warm ceiling panels, size 45, power 720, 48 samples per panel. Wall-clock times include presentation. GPU timestamps measure the ray and panel passes together. Debug readback runs are separate.

| Short replay milestone | Entrance mean | Center mean | Entrance ceiling | Center ceiling |
| --- | ---: | ---: | ---: | ---: |
| Earlier entrance audit | 50.62 ms | — | 29.90 ms | — |
| Parallel ray evaluation | 30.81 ms | 45.93 ms | 9.01 ms | 25.08 ms |
| Per-panel batches | 28.83 ms | 32.43 ms | 7.34 ms | 12.90 ms |
| Staged surface updates | 26.07 ms | 31.92 ms | 7.32 ms | 12.89 ms |

Short samples include 22 timed frames at the entrance and 17 in the center. The sustained replay below includes all frame intervals after the first ten frames of each segment, with 55 stationary frames and 231 per walk. The window and hearth walks also change facing and animation. The two longer replays used the same path.

| Final replay | FPS | Mean frame | 95th percentile | Mean ceiling GPU | Peak tracked volume storage |
| --- | ---: | ---: | ---: | ---: | ---: |
| Stationary | 60.06 | 16.65 ms | 17.52 ms | 0.01 ms | 144.0 MiB |
| Entrance | 49.80 | 20.08 ms | 23.88 ms | 5.60 ms | 149.5 MiB |
| Center | 37.82 | 26.44 ms | 29.98 ms | 11.74 ms | 151.8 MiB |
| Window | 35.17 | 28.43 ms | 32.61 ms | 13.75 ms | 153.5 MiB |
| Furniture by the hearth | 37.99 | 26.32 ms | 30.19 ms | 11.57 ms | 153.7 MiB |

Without furniture receiver masks the window and hearth walks averaged 39.06 and 32.36 ms. **The 16.67 ms p95 target remains open.** The window ceiling pass alone uses 13.75 ms. See the [subsequent overlap measurements](#overlapping-ceiling-panels-and-moving-furniture) for the separate accumulation and ray costs.

### Quality checks

- In a separate native pass, all 38,583 sampled farmer pixels matched the assigned paint, including 29,568 from the 16 quarter-pixel offsets and the rest from turns and animation. The earlier half-pixel face sample changed from yellow-green (88, 108, 6) to (85, 15, 3) against (83, 16, 4) aligned. The blue trouser sample changed from (18, 86, 23) to (17, 18, 28) against (14, 16, 26) aligned. These values use the actual pre-lens multiply and add buffers. Lighting still changes with motion. Of 1,848 paired pixels, 22 shifted by more than 30 levels in a channel even though the paint matched.
- Compare both lighting and direction on the same sheet against a full panel pass. Of 7,750,980 surface sides over eleven poses, two fixed sides differed near the hearth, one in flux. The maximum vector differences were 0.001471 for the four-component illumination record and 0.000910 for direction. All moving sides matched. The GPU regression also checks the opposite side of the fixed room, the old and new floor shadows, dye transfer to nearby probes and all 16 pose offsets.

### Overlapping ceiling panels and moving furniture

This rerun used the same furnished room, settings and four walks above. Each walk includes 231 frame intervals after warmup. The baseline was 239defe5. The test used the GTX 1080, 1920 × 1080, four panels with all 48 samples each, full surface resolution, Adaptive SH9 and the fireplace. GPU timings include all ceiling shadow work. Frame intervals include the rest of the game and presentation.

| Walk | Prior FPS | Updated FPS | Mean frame | 95th percentile | Prior ceiling | Updated ceiling |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Entrance | 49.72 | 59.94 | 16.68 ms | 18.00 ms | 5.61 ms | 2.10 ms |
| Center | 37.61 | 58.95 | 16.96 ms | 19.52 ms | 11.90 ms | 3.61 ms |
| Window | 35.24 | 57.86 | 17.28 ms | 19.33 ms | 13.54 ms | 4.12 ms |
| Hearth | 38.03 | 58.95 | 16.96 ms | 19.32 ms | 11.42 ms | 3.34 ms |

Over 924 intervals, the mean fell from 25.34 to 16.97 ms and p95 from 30.89 to 19.29 ms. The worst interval was 33.99 ms. The 16.67 ms target remains open. Tracked peak lighting allocations grew from 153.7 to 200.7 MiB. Full grid refreshes took 2.46–2.60 s across six intervals compared with 2.16–3.36 s previously. The window pass spent 3.08 ms in moving visibility, 0.99 ms combining panels, 2.61 ms on other direct sources and 4.61 ms on local and global transport.

The window walk took 13.54 ms of ceiling work originally, 12.22 ms with compact batches, 10.23 ms after caching stationary energy and direction, and 5.47 ms with a dedicated visibility shader and empty-space traversal. The renderer also groups front and back samples separately in the direct pass. The surface inspector and final lighting convert them back to the same paired addresses. The global update learns the cost at each height and paces complete rows. Local updates continue independently. We rejected a lower time budget that stretched global updates past four seconds.

The stationary cache stores visibility, weight, transmitted energy and the angular moment for each source at each stationary surface. Lamp power, material response and bounce still update at runtime. Walking recomputes the affected light paths. A moved prop changes the stationary cache along the old and new shadow cones, including walls, floor and other furniture. A layout change, missed update or insufficient space for new furniture can require a full rebuild. If the cache cannot fit, the shader traces directly.

A separate native run added an oak table at (11, 9), moved it to (14, 9) and removed it. Shadow cache updates cost 11.09, 15.15 and 8.35 ms respectively. The longest frame interval at the edit or the following frame was 37.28, 32.31 and 24.73 ms respectively. These single edits can still miss a refresh. Timing runs exclude screenshots and reference readbacks.

In the native quality run, all 10,627,028 active surface sides across 15 comparisons matched the full trace for ceiling lighting, visibility and direction. The test used the same live surface set with the farmer walking and the table being added, moved and removed. This is a comparison of the ceiling pass before bounce, lens and exposure. It does not measure physical lighting accuracy or guarantee identical final frames with different timing.

Run `dotnet run --project tests -c Release -- --panel-check` with the game SDL library available to repeat the focused GPU checks. The test compares both sides of the same surface set, including hidden surfaces. It checks floor restoration, brightness changes and the effect of the hearth on adjacent floor samples.

## Farm frame budget

The game builds a visibility cache as the world enters the renderer. Sprite Atlas and iPad continue to author assets without allocating or tracing any probes. The cache is local to a resident scene. No probe values or environment-specific link data go into a shared asset, a save or a map file.

1. [Surface ownership](../../src/Rendering/LocalProbes.cs) includes every intersecting live pose, even when streamed terrain has taken higher slot numbers. Cells and hit lists keep their world addresses.
2. [Surface links](../../src/Rendering/SurfaceLinks.cs) store the visible subset of the eight primary interpolation corners on each side, separately for the coarse and local fields. The first complete gather fills the masks. The shader derives neighbor indices and weights from the immutable surface point and grid spacing, and evaluates the current radiance and clearance. Geometry stamps cover old and new pose footprints plus path reach. The 27-node rescue ring always traces. Full reference bypasses the cache, as do analytic planes and insufficient cache budgets.
3. The [return schedule](../../src/Rendering/ProbeContacts.cs) combines edits and local publications, writing both sides of an active transition in one pass where needed. A separate global strip advances the frozen field. The renderer publishes completed histories together and drops incomplete visibility buffers on resize.
4. Direct light at a surface survives outside swept solar shadows and the affected lamp disks. Old and new footprints include cursor movement, changed fixtures, shadow fades and removals. If the dynamic sun projection changes, even stationary casters need fresh shadow samples. [Light footprints](../../src/Rendering/LightFootprints.cs) use inline disks for up to 16 changes and a conservative 8 × 8 world-space mask for larger sets. Global input changes, spectral shadows and gel lighting can still require a complete evaluation.
5. [Camera receivers](../../src/Rendering/GpuFrame.cs) reuse unchanged actor records and skip empty spans. Partial uploads share up to 4 MiB of staging space. Larger changes can still transfer directly.
6. [Streaming](../../src/Rendering/SurfaceStreaming.cs) prepares one outdoor strip on a worker. The graphics thread accepts only the exact required extent and rebuilds immediately on a miss. Larger budgets allow preallocating the second surface sheet. On reuse, upload the rows changed since that sheet's own epoch.
7. [GPU timing](../../src/Rendering/VolumeTiming.cs) adjusts the global strip size with asynchronous queries. Preserve the previous minimum gather progress and prioritize local work. A lower trial floor stretched one sweep to 6.8 s on the Farm, so the final schedule reserves 4–5 ms for tracing or return work. Actual frame times can exceed this target.

### Matched GTX 1080 walks

One isolated Standard Farm replay for each build at 09:30, Adaptive, 4 × 4 base faces, 32 × 32 × 17 base nodes, 5 levels, aperture on, cursor off. The same 706 × 426 wide-view coverage was requested at both zooms. Exclude the first nine frames of each segment and screenshot intervals. FPS is 1,000 divided by the mean elapsed frame time. Measurements use the lighting changes through 0ef8f6e8 against 1efb62bf. The later Atlas integration was separate.

| Build | West at 100%, 331 frames | East at 75%, 327 frames | Standing at 75%, 204 frames |
| --- | ---: | ---: | ---: |
| Original | 26.51 FPS | 20.56 FPS | 23.71 FPS |
| Through phase 4 | 29.39 FPS | 21.93 FPS | 26.61 FPS |
| Through phase 6 | 33.79 FPS | 25.25 FPS | 29.50 FPS |
| Final | 34.40 FPS | 26.52 FPS | 32.50 FPS |

West and east 95th percentile frame times fell from 49.12 and 62.30 ms to 40.41 and 52.45 ms. Worst walking frames were 74.22 and 82.20 ms. Peak walking probe GPU allocation rose from 880.7 to 980.7 MiB, CPU surface storage from 298.7 to 320.5 MiB and process working set from 2,864 to 3,260 MiB. The new walk kept the baseline's three completed global sweeps and 325 and 324 local updates. The worst measured surface transfer fell from 95.29 to 19.43 ms. There is still a gap to 16.67 ms, particularly for direct and reflected surface lighting across large fields.

A separate instrumented replay counted zero missed retained contacts over 658 moving frames and 204 stationary frames. The CPU suite compares prefetched strips and changed-zoom recovery with fresh construction. The hardware test reads back the same frozen surface field with and without cached visibility and compares the linear values before exposure. These targeted checks do not establish pixel identity for every scene.

## Furnished farmhouse

A GPU timestamp replay of the merged renderer at 9b9ab212 found a full ceiling shadow rebuild whenever a pose changed while the fireplace flickered. [Surface lighting](../../src/Rendering/ProbeContacts.cs) now keeps the last frame's fixtures until the panel pass has compared just the ceiling emitters. Hearth, cursor and other lamp changes still update direct lighting. The [panel shader](../../src/Rendering/VolumeShader.cs) clips the area light against the old and new caster bounds. Horizontal and vertical overlap in the floor plan must occur at a common height. Each surviving receiver still integrates the same emitter shape with the same shadow samples.

On the GTX 1080, the private upgraded farmhouse had 15 furniture items, four ceiling panels and a hearth. Adaptive, 100% zoom, 07:30, aperture on, cursor off, one panel per room, 48 samples per panel. The test moved the farmer four game world pixels per rendered frame along a short horizontal path near the entry, then reversed. These are 16 matched movement frames (10–25) before the diagnostic switched modes, with identical recorded positions. The GPU times come from timestamp queries. The results describe this particular movement stress test.

| Mean time | Original | Local invalidation and clipped cone |
| --- | ---: | ---: |
| Ceiling pass | 1,035.84 ms | 159.30 ms |
| Remaining GPU work | 17.63 ms | 15.92 ms |
| Frame | 1,057.18 ms | 178.66 ms |
| FPS | 0.95 | 5.60 |

The hardware checks compare each direct floor pixel after a move with a fresh visibility solve. Both the isolated ceiling test and the diagonal step with an added hearth passed. These checks cover the tested floor layouts only.

### Per-panel visibility and surface updates

[Panel visibility](../../src/Rendering/PanelVisibility.cs) caches one bit per static site side and source sample. Each panel owns an independent texture band. Two 32-bit floating-point channels hold exactly 24 integer mask bits each. A room change, panel geometry change, shutter change or change to the sample pattern invalidates affected masks. Brightness and color remain live. The visibility texture has a 256 MiB limit and must also fit the current GPU budget. If it cannot fit, the renderer uses complete traces. Initial entry still pays for tracing static geometry.

During motion the shader checks the departing and arriving shadow regions. A static receiver reuses its baked visibility and tests only the portion of each exposed ray that could intersect a moving body. Moving receivers still trace through the full scene. Excess caster bounds are combined conservatively. The shader keeps the same area samples, shadow weighting, incident direction and specular response.

[Surface returns](../../src/Rendering/SurfaceReturns.cs) track individual site addresses and submit runs of adjacent sites in batches. The renderer groups them by update type and history destination. Both sides of a site stay together. Uploads retain row granularity, and the global bounce sweep still progresses independently.

In a separate reference run, panel energy and incident direction matched full tracing on 2,111,634 occupied sides at three farmer positions, including hidden surfaces. A Farm walk compared 9,146,580 direct lighting values with complete redraws and 1,304,576 returned values with full rows. All compared values matched before exposure. Readbacks were disabled during timing runs.

### Follow-up on the GTX 1080

The same furnished house at 07:30 used Adaptive, aperture on, cursor off and four ceiling panels. The stationary segment contains 52 warmed frames. The two short walks near the entry have 22 and 17 measured frames, respectively. The longer 09:30 Farm replay uses 331 frames at 100% and 327 at 75%. Each pair used the same timing windows, zoom coverage and rendering settings. Values are from individual runs, so small differences can reflect run-to-run variation.

| Segment | Prior FPS | Updated FPS | Prior mean ms | Updated mean ms | Updated p95 ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| House, stationary | 60.11 | 60.12 | 16.64 | 16.63 | 17.53 |
| House, walking | 5.50 | 19.76 | 181.89 | 50.62 | 57.39 |
| House, returning | 4.95 | 19.15 | 202.16 | 52.21 | 58.59 |
| Farm, west at 100% | 33.15 | 35.05 | 30.16 | 28.53 | 38.75 |
| Farm, east at 75% | 25.80 | 27.98 | 38.75 | 35.74 | 47.80 |

For the first indoor walk, caching panel visibility alone reduced the panel pass from 161.4 to 45.3 ms. Clipping moving tests reduced it to 30.9 ms in isolation and 29.9 ms in the final run with the two-channel cache. Peak tracked probe textures rose from 127.5 to 142.1 MiB in the house. The private replay took 2.53 s from requesting entry to the first indoor grid selection, including scene setup, compared with 2.33 s earlier. That interval does not isolate the visibility build. The remaining 29.9 ms of panel work exceeds the entire 16.67 ms target. A useful next measurement would split moving receivers from static receivers with moving occluders.

The outdoor light mask reduced full direct redraws from 193 to 8 on the west walk and from 279 to 7 on the east walk. Measured alone, the mask reached 33.39 and 26.23 FPS. Uploading each run separately lost most of that improvement. Batching spans by shared draw state removed that overhead. The final measurements include the additional shadow refreshes. Peak tracked probe textures at wide zoom changed from 980.7 to 980.8 MiB and CPU surface storage from 320.5 to 321.2 MiB.

## Adaptive measurements

The bedroom run on the GTX 1080 at 07:30 used 4 × 4 base faces, 32 × 32 × 17 base nodes and five distance levels. The inspector was closed for frame timing. Across 422 frames the mean was 17.08 ms (58.53 FPS), the 95th percentile was 19.85 ms and the largest frame was 39.81 ms. The same startup and capture exclusions described below apply. The complete recording reached 434 local publications, 11 resident blocks and six global sweeps. The median reported sweep took 1.12 s elapsed and 194 ms of GPU trace time. Local updates, surface shading and all other rendering are outside that GPU timer. The probe GPU allocation peaked at 53.8 MiB, CPU surface storage at 12.7 MiB and process working set at 2,041 MiB.

The hardware test measures a change in floor red minus blue within seven submissions after changing the farmer's shirt, before the first full field finishes. It also evaluates a diagonal normal in two ways, directly from captured local rays with a second-order cosine kernel and from the nine packed responses. This tests the GPU encoding separately from the approximation error against a full cosine integral.

We compared incoming linear luminance after two whole-field returns on the merged sunlight code. These comparisons include whatever local returns were ready by then. They measure differences against Full reference, which is itself an approximation. The relative error is mean absolute difference divided by mean reference luminance at 30,536 matched surfaces or 308 farmer contacts.

| Local SH9 grid | All surfaces | Farmer | Probe GPU peak |
| --- | ---: | ---: | ---: |
| 2 × 32 × 5 | 10.69% | 19.25% | 48.7 MiB |
| 4 × 32 × 5 | 7.31% | 18.90% | 53.8 MiB |
| 2 × 64 × 6 | 9.61% | 19.42% | 71.3 MiB |
| 4 × 64 × 4 | 5.29% | 19.19% | 84.1 MiB |

The 4 × 32 × 5 default improves the first trial for about 5 MiB. The denser 4 × 64 × 4 grid gives better room agreement. All four miss the initial farmer error target. The local solves use independent first-hit rays and can update much faster than the reference. Compare the same surfaces and light settings when evaluating them.

### Widest zoom

Outdoor probes reserve the 75% footprint where the device budget allows. The Farm replay recorded 706 × 426 pixels of lighting demand at both zooms. The actual padded view changed from 546 × 336 to 706 × 426. The same exact world coordinates keep their spacing. Direct camera projection still follows the crop. Atlas growth preserves incoming texture rows when the surface layout is stable.

| Farm walking phase | Frames | FPS | 95th percentile | Longest frame | Peak probe GPU | Peak process working set |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 100% | 331 | 27.99 | 49.17 ms | 163.43 ms | 882.3 MiB | 2,749 MiB |
| 75% | 327 | 21.20 | 61.48 ms | 89.06 ms | 884.2 MiB | 2,735 MiB |

Before reserving the wide view, a trial hit 613 ms during buffer expansion at 75%. The final walk had one frame over 100 ms at 100% and none at 75% after excluding initial load and screenshot readbacks. This is one replay. The earlier Balanced control on the merged renderer ran at 31.99 and 24.39 FPS respectively, without the latest coverage change. Adaptive is still slower on this route. Surface storage and whole-field returns remain significant costs. These GPU numbers track textures allocated by the probe system and exclude other GPU allocations and driver overhead.

## What changed

- [The volume scheduler](../../src/Rendering/VolumeTiming.cs) polls GPU timer queries and estimates the next strip height separately for each level. It targets 5 ms of tracing on an eligible frame. Cold starts use an estimate of about 65,536 directions. This is a soft target. Expensive rays, resolving a slice, surface work, image readback and the rest of the frame can exceed it.
- [The sweep](../../src/Rendering/VolumeLighting.cs) keeps the same surface snapshot, direction and parent pages while a slice is incomplete. Only an entire new field can replace the previous field. The material return is gathered in batches of at most 48 rows in the paced path when a second incoming buffer is available. Initialization and changes of layout can still require a full pass.
- [Surface contacts](../../src/Rendering/ProbeContacts.cs) include the old and new actor bounds and the actual painted contacts. For stable directional lighting, the renderer extends that region in the shadow direction. Unaffected pixels in the direct buffer keep their previous value. The outgoing pass can also retain them when the same sheet is current and the indirect field is unchanged. This saves shader work. The draws still cover the atlas. Changes to sunlight, fixtures, cursor, glass transmission, layout or the field can require wider work.
- [Panel visibility](../../src/Rendering/VolumeShader.cs) tests whether the volume from a surface to any ceiling panel can intersect those bounds. If every panel misses, the old integral and directional moment stay valid. A changed emitter, a different layout or an invalid cache causes a full solve.
- When a large outdoor surface sheet switches, the other GPU sheet can supply unchanged world data and rows missed while the destination was pinned. Newly exposed or modified rows still come from the CPU. [The camera cache](../../src/Rendering/GpuFrame.cs) wraps horizontally and vertically, independently of the world grid. It moves a byte mask, retains full records, and sends exposed strips and edited bands. The actor patch has its own address range.

## Earlier native measurements before adaptive updates

Windows, GeForce GTX 1080, OpenGL 3.2. Release build, disposable offline copy. Same Farm path at 09:30, walking west at 100% zoom and back east at 75%. The bedroom is the starter farmhouse at 07:30 with the farmer, window and bed. The orb was off. Aperture and 20% leveling were on. Each phase excludes the first ten frames and the screenshot frame plus two following frames. FPS is the reciprocal of mean frame time. A higher 95th percentile means more visible long frames.

| Scene | Grid | Frames | FPS | 95th percentile | Frames over 100 ms | Lighting GPU peak |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Bedroom | Previous full | 422 | 33.99 | 61.20 ms | 0 | 294.6 MiB |
| Bedroom | Balanced | 422 | 59.44 | 19.50 ms | 0 | 61.7 MiB |
| Farm 100% | Previous full | 331 | 15.02 | 125.00 ms | 48 | 1181.6 MiB |
| Farm 100% | Fast | 331 | 30.27 | 51.52 ms | 0 | 795.5 MiB |
| Farm 100% | Balanced | 331 | 33.02 | 41.97 ms | 1 | 876.2 MiB |
| Farm 75% | Previous full | 327 | 12.45 | 144.29 ms | 83 | 1183.5 MiB |
| Farm 75% | Fast | 327 | 22.15 | 64.73 ms | 0 | 829.8 MiB |
| Farm 75% | Balanced | 327 | 24.10 | 55.04 ms | 0 | 878.1 MiB |

The Farm control used the merged build at 2f02128d. The previous bedroom trace had additional profiler instrumentation. These comparisons combine scheduling, caching and resolution changes. An earlier instrumented walk with the same 2 × 64 × 6 grid measured 28.17 and 20.88 FPS. Each run is a sample on one machine. Lighting memory here is the renderer's texture and staging counter, excluding other GPU resources. The process working set on the two final Balanced walks peaked at 2,816 and 2,990 MiB. Initial map loading and zoom transitions can still stall.

Fast finished ten sweeps over the complete Farm recording including the stationary portions. Balanced finished five. The full grid with the 5 ms target did not finish the first sweep during a separate Farm recording. The first Balanced result took 4.05 s, with 5.78 to 9.00 s between subsequent publications. That interval includes surface gathering and blending. The camera and direct shadows keep updating during the wait. A smooth frame rate can hide a stale bounce.

During the walking samples, the largest CPU upload to the surface atlas fell from 175.38 MiB to 21.94 MiB at 100% zoom and from 76.25 MiB to 20.34 MiB at 75%. The first load still needs the entire atlas. An intermediate version sent many disjoint row copies to the GPU. Two frames took 891 and 920 ms during buffer changes at 75%. Combining those copies into a single span per texture reduced the worst frame in that walk to 92 ms. One 137 ms frame remained at 100%, with 113 ms spent in the upload stage. We still need to reduce peak frame time.

A second walk on the same final binary returned **32.74 FPS at 100%** and **24.29 FPS at 75%**, with 95th percentiles of 41.44 and 55.37 ms. Again a single 100% frame exceeded 100 ms (113 ms, including 85 ms in surface upload). No 75% frame exceeded 89 ms. The interval between completed returns was 5.82 to 8.86 s. The GPU lighting peak was 815.6 MiB. Allocations vary with when the outdoor surface buffers grow. The next scheduling experiment should prefill the alternate buffer before it is needed, while keeping the current sweep snapshot immutable.

## Quality at a fixed bounce count

A separate 07:30 replay cycled the settings in one room. Each capture reads **Room → Incoming** after two completed volume returns and their handoff, before paint, exposure and camera effects. The reference ran with whole slices. Its paced replay returned byte-identical sample data. In this table GPU time and wall time describe the second trace sweep. They exclude most of the surface handoff and the time to reach a stable multibounce solution.

| Face width × XY count × levels | Trace GPU | Trace elapsed | GPU peak | Room error | Farmer error |
| --- | ---: | ---: | ---: | ---: | ---: |
| 4 × 128 × 7, whole slices | 3261 ms | 3.98 s | 294.6 MiB | reference | reference |
| 4 × 128 × 7, paced | 3830 ms | 14.47 s | 294.6 MiB | 0% | 0% |
| 2 × 128 × 6 | 1390 ms | 6.33 s | 171.6 MiB | 5.01% | 15.48% |
| 4 × 64 × 4 | 693 ms | 3.32 s | 74.5 MiB | 4.88% | 18.82% |
| **2 × 64 × 6** | **299 ms** | **1.88 s** | **61.7 MiB** | **6.12%** | **18.97%** |
| 2 × 64 × 4 | 272 ms | 1.85 s | 58.7 MiB | 6.77% | 19.29% |
| 1 × 64 × 4 | 89 ms | 1.07 s | 54.8 MiB | 16.54% | 32.59% |
| 4 × 32 × 4 | 162 ms | 1.08 s | 48.0 MiB | 6.45% | 28.28% |
| 2 × 32 × 5 | 68 ms | 0.60 s | 44.5 MiB | 8.18% | 23.53% |

Error is the sum of absolute linear luminance differences divided by summed reference luminance over the same 30,536 nonempty room samples or the 308 farmer samples. The full grid is an internal reference with its own discretization error. These percentages describe incoming light. They do not measure final image differences or physical accuracy. A 1 × 1 face lost too much information. Increasing local spatial resolution around the farmer looks more useful than dropping two distant levels.

## Would spherical harmonics help?

The six cube faces contain sharp directional information while rays are being traced. The fine grid then integrates them into six RGB hemisphere values and six clearance numbers. The shader reconstructs a directional response from those axes. A slanted surface can miss light concentrated between two axes.

Spherical harmonics (SH) express a function on the sphere as weights on directional patterns. The first coefficient describes the average. Three more describe directional bias. The next five describe quadratic variation, including diagonal lobes. [Ramamoorthi and Hanrahan](https://graphics.stanford.edu/papers/envmap/) describe why this low-frequency representation works for diffuse irradiance.

The offline comparison used 56 merged L0 cubes from different heights and XY locations in the bedroom after two returns. Each cube had 96 incoming directions. For each probe we computed a solid-angle-weighted, normalized cosine sum from those exact directions for 256 test normals and the six axis normals. The table gives RMS reconstruction error divided by RMS of that direct sum. No extra rays were added. These are errors in representing a single probe, separate from errors in placing or interpolating probes.

| Representation | Varied normals | Six axes | Synthetic narrow diagonal opening |
| --- | ---: | ---: | ---: |
| Current six | 6.68% | 0% | 33.22% |
| Four SH coefficients | 9.51% | 10.28% | 30.05% |
| Nine SH coefficients | 0.72% | 1.17% | 7.27% |
| Six plus three mixed terms | 1.30% | 0% | 12.19% |

For an artist, the difference is most visible on a curved rock or a sleeve lit diagonally through the window. A flat floor facing straight up already gets an exact result from the six stored integrals for the sampled rays. A better angular representation cannot move a sample from the far side of the wall or make an old probe current.

The hybrid preserves exact axial integrals and adds the xy, yz and zx terms of the degree-two cosine kernel. It is a candidate for normal-mapped surfaces. Even SH9 produced a small false response on the dark side of the synthetic opening. Keep independent visibility and shadow tests. At the current half-float layout, six RGBA values cost 48 bytes per probe per history. Nine RGB coefficients and six clearance values would need 72 bytes when padded to RGBA. More coefficients alone cannot save the cost of marching rays.

Run `node tools/probe-study/diffuse.cjs` for synthetic cases. Supplying a folder of private merged cube dumps repeats the directional comparison. Each `cubeN.bin` contains six square faces of little-endian RGB float32 samples in east, west, south, north, up, down order. Captures and save data stay local.

## Original targets and remaining work

1. **Measure the delay at a material.** Add a generation number and age to the inspector for each active region, plus timing for the trace, surface gather, blend and first visible change. Move the farmer into a shaft of sunlight. Track the farmer, the floor beside the farmer and the other side of the wall. The key number is time until the floor changes color.
2. **Keep a coarse field ready and refine locally.** Start from a 32 × 32 × 17 grid with 2 × 2 faces and five levels. Use a directory of world-aligned blocks of 8 × 8 × 8 intervals. Refine to the 64 or 128 lattice near openings, moving silhouettes, depth breaks and large changes in radiance. Use consistent world coordinates for shared samples. Leave large uniform areas coarse. Use zoom and likely walking direction to prefetch blocks. Keep a halo for off-screen light and retire cold blocks only after readers release them.
3. **Publish complete neighborhoods as they finish.** Queue changed emitters and old and new caster footprints first. Solve matching parent directions and the interpolation border before exposing a block. Use the last valid parent result if the finer neighborhood is incomplete. Match visibility to the geometry revision and invalidate stale light on newly occluded paths. Read the previous complete local surface return while writing the next. Limit material reflectance below unity and periodically refresh quiet regions. Preserve one surface record per painted game pixel, including hidden walls and the ceiling.
4. **Test angular compression at the diffuse handoff.** Keep first hits, parallax-correct interval joins, sun, lamp shadows, sky visibility and specular lighting directional. Compare the existing six, SH9 and the hybrid on the same recorded rays before changing the live format. Start with mixed terms only in refined blocks. Use distance and occlusion independently when gathering nearby probes. [Visibility-aware probe interpolation](https://jcgt.org/published/0008/02/01/) and [production probe volume techniques](https://jcgt.org/published/0010/02/01/) are relevant precedents.
5. **Gate rollout on motion and correctness.** Proposed first targets on the GTX 1080 are a local bounce response under 250 ms, 95th-percentile Farm frames under 33 ms at both zooms, below 5% room and 10% farmer error against the full grid, and no regression in thin-wall or moving shadow tests. Treat 16.7 ms as the longer-term frame goal. Compare both cameras, a closed window, a moving farmer and bed, the mine lamps and a fast zoom reversal. Budget memory for both the replacement and the old live blocks during transitions. Keep the current reference selectable until the new path passes.

The current implementation uses importance and age to schedule blocks. Explicit motion prediction for local blocks, measured radiance gradients and a target for time to first response at every material remain open.
