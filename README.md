# Stardew Physically Based Rendering

Move a lantern over your own farm, watch shadows move behind the buildings and see how light glints off chest hardware. Zoom in to inspect individual pixels or switch between the generated surface maps.

## Try the preview

This experimental SMAPI mod adds live lighting and depth of field indoors and outdoors in single-player. A small pixel ring follows the surface under the mouse. Try moving up a tree from its roots into its leaves, then through a gap in the branches. Press **R** to switch the light orb on or off while playing or orbiting. The ring stays on the selected surface. The orb brightens with daylight, dims after dusk and stays steady in caves. Under **X → Graphics → Lighting**, set **Orb size** from 50% to 200% and **Orb brightness** from 0% to 200%. Use **Save as Default** to keep your choices. When you hand-pick fruit, the visible pickup briefly lights its surroundings in the fruit’s color.

The title screen and open game menus use their native sprites for surface normals, metalness, roughness and depth. Move the pointer to aim the menu light. Interactive menus keep their text in focus. In menus, **Q** compares the artwork and **C** cycles through the material channels. The occlusion map appears in world views. Choose **X → Graphics → Scene → Aperture camera** in the world to change focus effects. The renderer prepares the destination scene during save loading and door transitions so the first revealed world frame already has lighting.

In dialogue, the speaker’s current portrait gets a fine relief mesh and a normal map. Each visible source pixel contributes two triangles. Contours and painted shading estimate depth. Move the pointer across the portrait to change the light, or select the normal view with **C**. Text and the dialogue frame keep their native graphics.

1. Install SMAPI 4.5.2 for Stardew Valley 1.6.15.
2. Build the mod as described below or unpack the test ZIP. Put the StardewPBR folder in Mods. Check that StardewPBR.dll and manifest.json are directly inside that folder.
3. Launch through SMAPI and go outdoors on your farm. Allow a moment for surface maps and torch lighting to build. Held tools cast a shadow from the current swing pose.
4. Press **Q** to crossfade between **Original** and **Remastered** (lit RGB). Press it again during the transition to reverse the fade. Press **C** to cycle your favorites. From any diagnostic view, **Q** goes to Original and another **Q** returns to RGB. While these shortcuts are active, use a left click for tools.
5. Left-drag a roof, sprite or cliff to enter model preview and orbit around that point. Click without dragging to use the selected item. Walk with **WASD**. The camera follows your farmer and keeps your pan, zoom and rotation. Drag sideways to turn, up or down to tilt, or drag a different surface to change the pivot. **Shift+left-drag** or middle-drag pans. Scroll to zoom and use **Home** or **X → Scenes → Reset camera** to reset the framing. Choose **Untextured mesh** in Graphics to inspect the shape. **Q** keeps the camera angle and shows the unlit textures. **Esc** returns to the lit game.
6. Press **X** to browse scenes or change graphics in place.

### One launcher and one world

[Stardew PBR - Latest](tools/launch/README.md) updates the mod and opens the configured Standard Farm. A normal SMAPI launch also has the tools. Press **X** while walking or orbiting. The panel keeps the current camera and zoom. Drag in the world to move the camera, Shift-drag to pan and scroll over the world to zoom. Over the panel the light stays put.

Click a section heading to fold or expand it. **−** shrinks the panel to a small tab below the clock. Click the tab or press **X** to restore it. **Esc** closes the panel. Scenes and Graphics remember their own scroll positions and open sections during the session. Scroll long lists with the wheel, drag the scrollbar, or use **Prev** and **Next**. **Back** returns to your previous position in the scene list.

| Control | Action |
| --- | --- |
| X | Open, restore or close Scenes and Graphics |
| Q | Crossfade Original and remastered RGB |
| C | Cycle starred inspection views |
| Comma and period | Animate to the previous or next lighting stop. Hold Shift for ten minutes. |
| Z | Add or edit a note at the pointer |
| P | Approve or revoke the current model revision at the pointer |
| Esc | Close X first, then leave orbit |

Use **X → Scenes → By place** or **By topic** to reach the same landmarks. Only locations registered in the current world with the matching native map appear. Travel requires single-player, free movement and a clear landing within eight tiles. It leaves orbit and moves your farmer, so normal game interactions apply. For example, select **By topic → Water → Town SW bend** in a save with the regular Town map. See the [water checklist](tools/water-audit/REVIEW.md).

**Graphics → Inspection views** selects RGB, Original, normals, metalness, roughness, ambient occlusion, untextured geometry, height, sun shadows, reflections, cursor visibility, bounce direction, direct, indirect or outgoing light. **C** keeps the current camera, including in Untextured mesh. Left-drag to enter orbit. Click **+** beside a view to include it in **C**, or **\*** to remove it. GPU diagnostics require an active GPU compositor. In orbit, change **Orbit water** to inspect the bed.

Try settings live. **Reset to Default** restores the saved settings. **Save as Default** stores the graphics settings in [graphics-defaults.json](graphics-defaults.json). Stars save immediately without saving any trial adjustments. Commit and sync this file to share it between machines. The clock preview, selected view and travel history stay local to a session.

### Graphics controls

In **X → Graphics → Lighting**, **Auto brightness** sets how strongly the GPU adjusts the whole scene in play and lit orbit. **Gain limit** caps the adjustment in either direction. The defaults are 85% and 2 EV (0.25× to 4×). The view brightens gradually when entering a dim room and recovers faster in sunlight. Set either slider to zero to turn it off. **Save as Default** remembers your choice. The meter reads every pixel of the scene before the HUD, eases into changes, and leaves lighting inspection views alone.

Use **Q** to switch rendering. **Scene** groups the aperture camera, fish and orbit water. **Lighting** controls the orb, occlusion, normal maps, shadows, brightness and fixtures. **Time of day** lets you preview or sweep the clock. **Performance** shows probe timings, memory and pending work.

| Control | Default | Effect |
| --- | --- | --- |
| Aperture camera | On | Follows the farmer in cutscenes and the cursor during play. |
| Visible fish | On | Show fish and their underwater shadows in RGB, and inspect moving fish in Normal. |
| Time of day | Live | Auto sweeps from 6 AM to 2 AM and back in 24 seconds. Use game clock ends the preview. |
| Occlusion | 100% | Try 0% for no contact shading, 250% for stronger shading or 600% to inspect edges. |

In **gameplay**, use **,** and **.** while walking or orbiting to move the sun through 6 AM, 9 AM, noon, 4 PM, 7:30 PM and 10 PM. Indoor previews also stop at 5 and 6 PM. Time moves at three game hours per 1.15 seconds between stops. Tap again to aim for the next stop, or hold **Shift** for quick ten-minute steps. Wrapping overnight skips the intervening day. Typing notes pauses these shortcuts.

The HUD clock and dial follow the lighting preview. Remastered lighting previews clear the storm tint and hide precipitation so you can compare the same sun angle even on a rainy day. Each new day starts on the game clock. **X → Graphics → Time of day** shows Live, Preview or Auto. Choose **Use game clock** to end a time override immediately. Lighting controls leave save time, schedules, weather and crops alone.

**Ceiling light.** In an ordinary room, open **X → Graphics → Ceiling light**. Choose a square, strip, two strips or ring. **Panel layout** cycles through one panel, 2 × 2 or 3 × 3. **Room power** (0–1,000%) is shared equally within each room. **Panel size** (4–96 art pixels) applies per panel. **Fitted size** appears when the available space limits it. **Isolate ceiling light** shows the fixture's shape and temporarily disables daylight, the orb and other fixtures. The fixture sits six units below the lighting ceiling, which is 24 units above the highest wall trim in the room. Try 0% power to check for stray light. The size and power can be saved as defaults. Isolation stays local to the session. The GPU uses the same 3D shadow casters and cascades throughout.

**Probe grid.** Open **X → Graphics → Probe grid** to try a different grid without leaving the room. Click **Base face** to cycle through 1, 2, 4, 8 and 16 pixels per side. **Probe density** changes the number of cells per axis. **Layers** cycles from 3 to 8. Check the node count and estimated grid memory, then choose **Apply grid**. The first four rows are presets. **Adaptive (default)** starts with 4 px, 0.25× and five layers, then adds fine blocks and nine spherical harmonic coefficients for diffuse light. **Balanced** stages 2 px, 0.5×, six layers. **Fast grid** stages 2 px, 0.25×, five layers. **Full reference** stages the original 4 px, 1×, seven layers. The controls are session-only. A new grid starts with fresh indirect light. On outdoor maps with sufficient memory, zooming in retains lighting coverage for 75% zoom at the same world-space spacing. Wait for the bounce counter in **Performance** to advance before comparing the same room.

| Density | Base grid | Maximum layers |
| --- | --- | --- |
| 0.25× | 32 × 32 × 17 | 5 |
| 0.5× | 64 × 64 × 33 | 6 |
| 1× | 128 × 128 × 65 | 7 |
| 2× | 256 × 256 × 129 | 8 |

Each coarser grid halves the number of intervals along all three axes and doubles face width. The last grid needs a floor and a ceiling. An incompatible layer count, oversized texture or insufficient memory blocks the change. The estimate includes inspection buffers and two histories. **Performance** shows actual probe texture allocation including the separate surface data.

Compare the same wall and a moving character after two returns. **Elapsed / sweep** measures the time to trace a complete field. Delivering it to all surfaces and blending also take time. See the [probe experiments and measurements](tools/probe-study/README.md) for frame times, errors and memory.

**Surface probes.** Open **X → Graphics → Probe images → Surface probes**. Start with **Room → Outgoing**. Compare **Albedo** (paint), **Direct** (first response to lights), **Incoming** (light from the latest local or whole-grid return) and **Outgoing** (what the surface sends to the next grid). On Adaptive, nearby surfaces can change before a sweep completes. Pin a surface to see its SH9 block and age in local updates. A whole sweep has 36 slices on Adaptive and Fast, 69 on Balanced and 134 on Full reference. A slice can span several frames. **Layer** cycles through the room, floor beneath furniture, ceiling, four side views, actors and underside. **Depth** steps through overlapping surfaces. Hover or click to pin a map point and inspect its side and linear RGB. The room view hides the front wall and light panel for visibility. Both still affect the solve.

At a pinned surface, **Outgoing** is the linear diffuse color sent back into the volume. The **Camera** readout applies the display curve and exposure to that color. It excludes highlights, haze and focus blur. The preview scale button switches between raw, camera and enhanced views. The raw numbers stay linear.

The probe count reports how many grid nodes contribute to the most recent incoming sample on that side. One can be valid at a boundary. Repeated zeros on an exposed surface mean the grid could not find an unobstructed neighbor. Try increasing density. **Sky estimate** means an analytic sky value is in use, which is zero indoors. During handoff the count describes the new field while the displayed light blends between fields. See the [lighting audit](RENDERING.md#native-surface-lighting) for measurements.

**Checking bounce.** In a room with a sunbeam, pin a shaded floor pixel beside the beam. Look for a positive **Incoming** value and more light in **Outgoing** than in **Direct** on a matte surface. Walk the farmer across the beam. The direct shadow should move first, then nearby shaded surfaces should pick up the changed reflected color. Wait two or three sweeps. Use a fixed time, fixed image gain and the same pixel when comparing grids. Coarse spatial spacing can cause blocky light or leaking around walls. Too few directions can miss a narrow opening or make its reflection flicker. A stale image during a sweep indicates latency.

**3D probe grid.** Open **X → Graphics → Probe images → 3D probe grid**. This view shows the underlying cascades. Inspect individual local returns in **Surface probes**. On Balanced choose L0 for closely spaced probes with 2 × 2 faces or L5 for widely spaced probes with 64 × 64 faces. Full reference ranges from 4 × 4 to 256 × 256. Click the Z ruler to jump to a height or use **−** and **+** to step one slice. On Balanced, L0 has 64 × 64 probes at each of 33 heights. L5 has 2 × 2 at each of two heights. The map shows integrated light. Select a cell and click any face to enlarge it. Click again to return. **First hit** shows the view from the probe, including moving actors and lit ceiling panels. Hover for the surface name and RGB. A nearby body can be visible here while falling entirely inside the near boundary of the selected layer. A star marks hits inside that distance range. **Merged** shows the light that continues toward the finer grid. The performance section reports grid texture memory, progress through the current set of slices, and GPU and elapsed time per complete sweep where timing is supported.

**Projected grids.** X → Graphics → Projected grids shows the four projected levels on the rendered surfaces. Switch between mean incoming radiance and blocked rays. Cyan dots mark probes and purple areas are updating.

**Projected diagnostics.** These separate images show the older projected light field. For the diffuse light used on a matched 3D surface use **Surface probes** above. To inspect the projected field choose **Outgoing light** or **Returned light** and click a cell on the image. Its four strips start at east and turn clockwise. The mint line under a bin shows the fraction of light that can pass. Hover over the image for the measured RGB values. **Image gain** affects only the preview. **Ceiling probes** shows the selected neighborhood after diffusion. **Through windows** shows exterior input before diffusion. **Front wall** shows each hidden wall plane in its own band, with the top of the wall first.

**Outside the window.** In the farmhouse, compare **Farm texture**, **Sun visibility** and **Lit ground** without moving the clock. Use **Ground view** to see the full Farm or the house area. White sees the sun. Black means that the farmhouse blocks the direct sun. The ground in shade can still receive skylight. The image uses the same reduced seasonal ground texture as the lighting solver. See [the inspection guide](RENDERING.md#inspecting-the-production-lighting) for limits and sample layout.

**Light in air.** Use **Graphics → Light in air** to compare Off, Soft, Strong, Only and Shafts. Switch **Air light source** between all lights, sun, cursor and fixtures. Try moving the cursor beside the fireplace at night. For outdoor tests, look between two roofs or through trees at 6 AM, then compare 6 PM. Shafts isolates lit openings at 25% of the previous intensity. Strong keeps some light in the surrounding air.

### Inspect projected Cascades

The projected diagnostics use four grids on visible surfaces. At spacings of 4, 8, 16 and 32 art pixels, each probe samples 8, 16, 32 and 64 directions respectively. Close detail comes from the dense grid. The wider grids carry light from farther away. These charts can miss surfaces hidden behind the artwork. The 3D solver stores both sides of covered surfaces in its own sheet.

**Daylight and rooms.** Try the same view at dawn, noon and night. Indoors, the constant ambient term is zero. Each detected room has a configurable ceiling light under **Fixture lights**. It brightens gradually through dusk to 2.5 times its daytime output. In lit view, the glowing orb shows the moving lamp's position and size. The ring marks the surface under your pointer. Turn fixtures off and press **R** to switch off the orb to isolate daylight. The starter farmhouse admits morning sun to the right of the door. Step into the beam and watch the shaded floor nearby. Clothing changes the reflected color and the body blocks the light on the floor behind it. The rear window looks out on the seasonal Farm. The roof shades the yard behind the house in the morning. At noon more of the yard reflects daylight back inside. Later the rear window projects a bright patch onto the floor.

**Mines.** Caves have no general ceiling lights or constant fill. Lanterns light the rock and floor, and the cascades use those lit surfaces and an occlusion-tested ceiling to carry their color deeper into the chamber. In **Indirect light**, look beyond a lantern’s reach for the reflected glow. In **RGB**, a rock in overlapping pools casts a separate shadow away from each visible lantern. A wall can block one of those paths.

Use **X → Graphics → Inspection views**. In **Direct light**, check the window shadow on the rug. In **Outgoing light**, check the color the rug sends. In **Indirect light**, look at the wall beside it after the probes settle. Return to **RGB** for the combined view. To isolate beams, select **Light in air → Air light source → Sun** and compare **Strong** and **Shafts**.

### How the aperture works

Sixteen orthographic views form a ring with a 0.35° radius and converge at the focus plane. During scripted cutscenes the focus plane follows the farmer’s painted torso immediately, even when a pan or foreground object crosses the screen. If no farmer pixels are available, the lens estimates chest height from the farmer’s map position. During ordinary play and player-controlled festivals, the cursor sets the target and the lens eases toward it. The ring is rotated slightly so even a straight fence gets sixteen different offsets along each axis. The game draws and lights the world once. The GPU projects that frame through a shared depth mesh into sixteen smaller views and combines them. The full-resolution image stays sharp at the focus plane.

In crowded views, lighting and aperture share the current frame’s depth. The CPU can prepare lens geometry while shading the scene. Adjacent samples on the same side of focus can share a strip when the projected difference is less than a quarter of a game pixel. The limit is tighter near focus.

Each view resolves the closest surface before averaging. A small filter within each view softens repeated outlines on thin rails. When a view reveals a narrow strip behind a tree or roof, the renderer extends the neighbouring background colour into it. Very bright or distant edges can still show faint doubling.

For comparison tests, the renderer also accepts a 4×4 square grid with the same mean squared lens radius. Gameplay uses the ring.

### Inspecting terrain

The builder reads native map layers and places reusable models. The [saved drawings](terrain-edits) and [seasonal surveys](src/TerrainSeeds) are archived for all maps. Inspect the published elevations in **X → Graphics → Inspection views → Height**. Orbit the same location to compare a stair landing or a cliff join with its neighbors. Press **Z** at the exact surface to report a mismatch. The map scanners and game consume the same placement code. See [Architecture](ARCHITECTURE.md) for repro steps.

### World notes

In model preview, point at a surface and press **Z** to add a note. On bare ground, the title starts with the native sprite number. The note stores the tile layer and sheet too. While walking, use **Z** to start a note and **Enter** to save it. Point at a marker and press **Z** to edit it. Gold markers are open and green markers are fixed. The larger description field wraps automatically and scrolls for longer notes. Enter adds a line, Ctrl+Enter saves, and Escape cancels. Hold **Backspace** to repeat deletion. **Option+Backspace** on Mac and **Ctrl+Backspace** on Windows or Linux delete the previous word. Use **Mark fixed** or **Reopen** to change status, or **Delete** to remove a note. Fixed notes retain their original comment and location for review. **Shift+left-drag** or middle-drag pans the view. Left-drag to rotate.

**New pins capture what you pointed at.** Press **Z** over the surface in gameplay or orbit. A hollow magenta cross marks the pixel in a game-only screenshot taken before the text panel. “Screenshot ready” shows the ID. Saving writes the PNG to `world-note-images/<note ID>.png` beside `world-notes.json` on this machine. Cancel discards the image. Editing keeps the first image and deleting the note locally removes it. If capture fails, the panel warns you and you can still save your text and target.

**Identifying a model.** The JSON carries `ModelId`, the picked part in `Evidence.Surface`, the camera, channel, available build revision and the zero-based image pixel in `Screenshot.X` and `Y` measured from the top left. A model can contain several parts. For uncatalogued geometry, the ID describes its design, native tile, sprite source or a fallback surface. The owner number is local to that frame. Use the ID, map coordinates and pose together. PNGs stay local and are ignored by Git. Older pins and pins from other machines may have no local picture.

Notes are stored as JSON with the save ID, map name and world-space X, Y and Z in source pixels. Z is height. The default `world-notes.json` lives in the installed StardewPBR folder. To share notes with a source checkout, set `NotesFile` in the mod's `config.json` to the absolute path of the checkout's `world-notes.json`. Commit that file with the fixes. Commit [`world-note-deletions.json`](world-note-deletions.json) with deletions so older copies of notes stay hidden. Agents record the resolution and source commit on each fixed note. The viewer reloads the file when you open a note.

### Model approvals

Point at a catalogued model in the live world and press **P** to approve its current geometry revision. Press **P** again to revoke it. An open comment or missing revision prevents approval. Use **Z** for feedback on any picked surface. Approvals in [the inventory](sprite-inventory.json) are tied to stable model IDs and revisions. A new revision requires a new decision.

Move the pointer across visible water to push out a wake. The crests and troughs tilt the light, refract fish and bend the reflected image as they pass. Reflected sprites stay sharp at the bank and soften over the first tile of water. In still water the farmer’s reflection retains at least 90% of each original pixel even offshore. Fish become clearer as they rise and fade gradually as they dive. Their depth has no effect on reflection strength. In orbit, both RGB and Mesh show the moving water geometry. Banks stay anchored. Original and material views keep the water flat. Fishing retains the game’s own water effects.

### Shared outdoor terrain assembly

The Standard Farm, Backwoods, Town and Cindersap Forest read the full tile grid before selecting a camera window. Other outdoor maps, including Mountain, use the same assembly when the Buildings layer contains a recognized stone course at least two pieces tall above its foot. Maps with other tile families keep their existing models. Openings, separate bridge decks, water and explicit map elevations can reserve a surface. The normalized tilesheet family and frame number select the source model. Connected columns share a lower elevation. Where native contacts require a longer course, a turn or an exposed end, the builder selects a baked profile and adapts adjacent soil. Track beds retain their lower support under crossing rock. The [Sprite Atlas](tools/sprite-atlas/README.md#orbit-and-terrain-review) shows the resulting model and layer in orbit. Different sheets can reuse the same numeric ID.

Flat ground tiles share a plane. A shared slope handles straight grades. The [terrain library](tools/terrain-bake/README.md) supplies indexed sprite models and a ground grid for cutouts. The builder measures connected ground between fixed supports before selecting a camera window. Trees use the resulting ground at their roots. A wide building rests on the most common dry level under its front half. Run `pbr_terrain_inventory` in the SMAPI console to list placements by sheet, ID, layer and use and check for height gaps between dry ground tiles. Unassigned structural pieces produce a warning. To inspect both terraces around the carpenter shop, select **Mountain → Terrain → Robin’s house** in X.

Each structural layer keeps its own source frame. Where two or more terrain sprites overlap, opacity selects the visible surface at each of the 16×16 source pixels. Pixels below 128 alpha reveal the next layer. If the texture is unavailable, its shape stays solid. The builder clips the reusable meshes to these masks and shares matching pieces. Picking, lighting and shadows use this same partition. At the original camera angle the game keeps its composited colors. In orbit a cut surface reads the underlying sprite directly.

For example, at Town’s west stairs, the openings in rock 494 expose stair 737 on the Back layer. Those pixels follow the adjacent stair flight and use the tread material. The surrounding rock keeps its rigid profile. A stair sprite away from any flight doesn't impose a slope. Trees, other objects and decorative overlays keep their own rendering paths.

The first and last boards determine the width of each timber stairway. A complete center board adds a column, as on the three-wide Backwoods flight. On each side, the builder traces the rock to its corner before merging level fields. This preserves bends even when the upper ground is continuous. Opaque corner pixels keep the high shelf. Exposed tread pixels meet the stair profile and the rock below the treads is clipped. Each side can turn on a different row.

The assembler first connects matching [crest edges](src/World/CrestRuns.cs) across map layers. A turn, a side and an inside corner can belong to one continuous rim even if the ground connects around them. Each connected rim supplies constraints to the field solver and moves as a unit. Equal field heights never erase a classified cliff. The [world scanner](tools/world-audit/README.md#rigid-rocks) traces structural sprites from the original map through to the published triangles.

The assembler groups stone layers into courses and pairs timber and stone stair frames. Each complete course contributes one calibrated rise. Stairs keep a 45° pitch and a level top tread. Town sprites 998 and 999 meet the lower field five pixels into the frame. The remaining eleven rows stay level. A dip can spread from the top tread into adjoining upper ground up to the rim or an intervening wall. See [the Standard Farm example](ARCHITECTURE.md#how-the-standard-farm-gets-its-heights) for the placement rules.

The large stones on the outdoor wall and foot sprites have rounded relief. The raised surfaces and undersides are part of the shared mesh, with fixed seams at tile boundaries. Their depth and height move together to preserve the original game view.

The builder seats matching courses at a common landing. It can grade the ground between fixed contacts. It leaves the original rock vertices in place when the endpoints disagree. A change of camera never adds a side or rear wall.

Height Map, picks, support, orbit and GPU shadows use the resulting placements. Where stairs connect the largest field to both higher and lower ground, the builder treats it as the middle landing. This applies on the Forest and its Ice Festival layouts. The open western flight and the sewer steps use the same stair model as Town.

The outdoor 324 at the Forest farm trail bend and its counterpart in Town share the same stone body. Check a mismatch by comparing each placed part with its source model, then compare both sides of the join. Fix shared profiles in the library and rebuild them together.

The native map determines exposure at each of the 16 segments. Fully opaque, static Front and AlwaysFront pixels drawn above the rock can hide a segment on either side. An exposed segment keeps both corner constraints. Missing alpha, translucent pixels, animated overlays and moving objects give no exemption. Hidden rock still supports the terrain and casts shadows. Orbit can reveal a step that the game camera hides. Run `pbr_terrain_inventory joints 324` to inspect exposed height differences on either side of a frame. Omit the ID for all frames. The coverage mask starts at bit zero at the north or west end. Remaining differences can include intentional cuts.

For a full-map replay, run `dotnet run --project tests/Tests.csproj -c Release -- --town-survey <directory>` with a local Town `tiles.txt` dump, or use `--forest-survey`, `--farm-survey` or `--backwoods-survey` with the corresponding map dump. Supply one space-separated record per tile with layer, X, Y, sheet, first frame, sheet width and animation flag. The command writes `usage.tsv`, the placements in `seats.tsv` and an 8-bit `world.raw` diagnostic in that directory. Town and Forest also report remaining rock steps in `joints.tsv`. By default the replay treats every structural join as exposed. For layer cutouts and static foreground coverage, add `masks.tsv` beside `tiles.txt`. Each space-separated line gives the sheet name, frame number and 256 alpha bytes encoded as one hexadecimal string in row order. The replay excludes water and props. The ordinary regression suite uses synthetic layouts and needs no game data.

Cliff profiles use the native stack of crest, wall and base tiles. A shoreline profile fits the surrounding land and water, including the stationary frame and its foam animation. Compare these joins in the live location from both camera angles. Seasonal paints can share an ID.

With an absolute `NotesFile`, the mod saves approvals to `sprite-inventory.json` beside the shared notes. Set `SpriteInventoryFile` to override that path. Standalone installations keep decisions in the mod folder. Commit local decisions to share them with the other machines.

To bring decisions from a separate inventory into a current checkout, run the following from its root. Replace the first path with the inventory from the reviewing machine.

```sh
dotnet run --project tests/Tests.csproj -c Release -- --merge-approvals /path/to/saved/sprite-inventory.json sprite-inventory.json
```

The command copies the latest dated decisions for matching IDs and keeps the destination geometry. An older approval leaves the new revision awaiting review. Removing an approval records `revokedUtc` so an older approval cannot restore it. Check the inventory diff and commit the decisions with the review handoff. Resolving a comment leaves approval to the reviewer.

### Checking the shapes

Turn the camera to see the ground behind cutouts, angled rock faces, walls and roofs. In a rotated color view, each exposed surface gets light from the sky, sun, lantern and nearby torches at its own position. Shadows fall across newly revealed surfaces. The lantern stays where it was when you began rotating. Normal view shows the directions the lighting uses, including texture detail on building fronts and roofs, indoor walls and floors.

The mod reads the location’s placed objects and map layers before checking which sprite is visible. Stones and standard big craftables retain their own sprite data even behind a tree. Connected posts, rails and gates have depth in both directions, so light can pass between rails. Common single-sprite processors such as kegs, furnaces, preserves jars and cheese presses use the game's placement and current sprite frame. Adding, replacing or removing one updates its tile before the next draw. The underlying ground stays in place. A ready machine has an opaque output bubble with its product on a separate plane just in front. These indicators cast no shadows.

In barns, coops, sheds, farmhouses and the Slime Hutch, the painted rear wall sets the height of the whole perimeter. The rim follows the front and side trim around corners and recessed doors. The dotted guide and its diamond stay within one lamp height of the cursor, even when the pointer passes beyond the room. Enter a building and rotate the model to check the wall tops and the barn stall divider.

For player-placed furniture, the game supplies the tile, footprint, facing and active frame. Wall hangings use the wallpaper region at their mounting tile. Their backs meet the wall even when a frame is partly transparent or a sconce projects into the room. Floor furniture uses the base of its placement rectangle for elevation. Rugs stay flat.

Stardew records which item a table holds. Walking and orbit use that relationship for supported items, including small furniture. The item shares the table’s footing, and its height comes from the tabletop mesh. Try turning a dining table, then removing the display item. Its shadow should clear while the table stays put.

Stardew supplies 2D placements. The mod supplies the physical dimensions. Custom furniture draws, animated layers and scenery painted directly into map tiles may need their own model or a background refresh.

On the standard farm, the outdoor tiles identify the shelf behind the northern rock face and separate adjacent side ledges. Other tilesets can use different conventions. Shapes approximate the depth of 2D art. Building faces outside the original game camera’s view appear as plain gray in orbit.

Left-drag a roof to inspect its shape. Scroll to zoom, Shift-drag to pan, and choose **Scenes → Reset camera** to reset the orbit.

Choose **Graphics → Inspection views → Normal** to inspect world-space normals from either view. Red encodes X, green encodes negative Y and blue encodes height direction Z. Horizontal ground is periwinkle and a vertical surface facing down the map is dark purple. The colours stay tied to the world when you rotate.

To check the detail, start in RGB inside the Cabin. Move the light across the back wall and floorboards. Press **Q** for the unlit artwork, then select **Normal** in Graphics. Select **RGB** to return to lighting. Compare the seams in the boards with the stonework outside and the red siding on the Big Barn. The mod derives these grooves from nearby pixels in the same sprite. They change how light falls across the surface. The solid mesh still determines cursor contact and cast shadows. Unpainted sides stay smooth.

On the outdoor tilesheet, dirt is the local ground level. Light grass rises two source pixels above it and dark grass rises four. A narrow bevel follows the painted borders, including grass laid over another tile. The same borders stay in place through season and lighting changes. Rotate the preview near a path to check the transitions.

Outside, compare grass, dirt and beach sand in **Normal**. The mod takes the pattern from the terrain sprites and adds fine, world-anchored grain to sparse surfaces. Tall grass follows the highlights on each blade, including mirrored patches. Wood and paving follow their painted joints. Move the light across the ground in RGB or rotate the preview to check the texture. **Original** keeps the game art unchanged.

In orbit, turn the camera down to a low angle and sweep the pointer across the river. In Mesh, watch the crest rise above the water and the trough drop below it. In RGB, follow the reflection as the smaller return wave passes. Holding still produces expanding rings. Dry land breaks the stroke, and the wake fades when you move away.

Trees have a normal map derived from their silhouettes and painted details. The trunk rounds out across its width. The canopy curves around clusters of leaves at several scales. The map changes how the tree catches light, while its shadow and the lantern contact stay on the upright silhouette.

On the Hill-top Farm, look down on the bridge stairs to see the opening widen and narrow with the rock edges. Tilt the camera towards the ground to see where the front of each rock ends and the slope meets it. The incline begins on the first painted tread and ends at the bottom of the last one.

At a bridge, light can pass under the boards and through gaps in the wood. The planks have a one-pixel underside. Sunlight and the mouse lantern cast shadows on the river below. The water continues under the deck when you rotate the view.

For a closer look at cliffs, left-drag the rim to open model preview and select **Graphics → Inspection views → Untextured mesh**. The renderer samples each source column of recognized outdoor rock stacks before foliage covers it. Only grass connected to the crest can raise the rim. Isolated weeds remain painted on the wall. The rim drops vertically, then short bevels blend the outline into a shared flat face. The two side outlines follow the exposed pixels independently. Horizontal cuts follow the sides of the stair opening. At the Hill-top bridge, inspect the left cliff from above and from the front. The grass edge and the foot of the diagonal follow separate pixel outlines, while its middle stays on the slanted wall. Open ends reveal the path below. The unlit rock pixels supply a normal map for broad highlights and fine cracks, so a painted crack changes the light without displacing a wall or the cursor. Unrecognized stacks and explicit height overrides retain the existing terrain fit.

In Town, move the light across the street to check how the cobbles and curbs rise above the mortar. These surfaces follow the map tiles in both normal play and visits through Scenes. On trees, check the trunk from the side as well as the front. The trunk centers over the root tips where they meet the ground.

Fallen twigs follow the ground and rise along the thicker parts of the branch. Bushes and clumps of weeds have rounded fronts and backs. Their silhouettes preserve openings between stems and leaves. Hidden depth is estimated from the sprite, so a side view is an approximation. The models affect lighting and inspection only.

On the standard farm, the western cliff bends at 45 degrees. Move the lantern from the grass down the angled rock to the dirt. The contact ring follows the face and the light moves outward along its normal. You can inspect the same continuous slope in the rotating geometry view.

## How it works

The mod asks the game to render a map at one pixel per source texel. It records the sprite draws and reads the color buffer, with an in-memory PNG fallback. Alpha coverage and draw order identify the visible sprite at each pixel. A per-surface estimator combines that silhouette, the sprite category and local colour gradients to infer height, normals, metalness and roughness.

The calibrated orthographic art camera looks down at 30°. Physical elevation is scaled by the tangent of 30° to retain the game projection (X, Y − Z) in sprite coordinates. Compare with **Q** and use **Untextured mesh** to inspect the profile.

Building shapes follow roof ridges, porches and wall corners measured in the native sprite view. Flat details such as painted shutters and barn braces stay on the wall. Rotate around the farm to see the open chicken pen, the mill sails attached to the hub and the exposed foundation of the greenhouse before repair. Inside the greenhouse, the native window bays, timber rim and angled front corners define the walls. The entry stays open between the jambs.

Look down the right side of the barn to check the two low stacks. From a side view the well ridge should line up with the center of the stone ring. In the lit view the mill casts from a flat stone base with clipped corners. Completed buildings with a recognized PBR model use the generated caster during live lighting. Turning off live lighting restores the game’s contact shadows.

Placeables include arched chests, tapered drums, inclined solar panels and irregular decorations measured at eight heights. The common scene assembles terrain patches once per captured landscape, shares indexed physical meshes between placements and attaches moving sprites to their posed models. In orbit, **Graphics → Inspection views → Untextured mesh** shows the physical caster. The native art pass retains the painted silhouettes. Custom artwork can still require a first-use fit.

In outdoor PBR views the sun casts shadows from each model’s triangles. At 6 AM and seasonal dusk, a vertical object on level ground casts a shadow four times its physical height. The sun follows a constant angular speed between dawn and dusk. Its direction crosses overhead halfway through daylight. Raised grass and sand both receive these shadows. The long evening shadows hold their direction as the direct light fades to dim, cool ambient light. Torches and the cursor lamp stay active. Look at a loose stone with the cursor well away from it at sunrise and again in the afternoon. The shadow changes sides and disappears when the stone is picked up. Cloud cover softens the contrast. Interiors use local lights.

World draws and geometry use private copies of the stock sheets with identified translucent ground marks removed. This covers loose items, craftables, fences, furniture, vegetation and buildings. Original view and menus retain the installed art. Unrecognized textures and opaque painted details are left intact.

The sun uses orthographic depth maps. Terrain, buildings and moving models share a 6×6 weighted shadow filter. The filter accounts for the slope of each receiving surface so low sun stays smooth on open ground. Auto samples the nearest in-game minute when a frame is prepared. The cursor uses one centered depth cube for each populated caster layer. Four GPU passes integrate the visible disk of the light at each receiver. The same solver supplies lighting to the surfaces that bounce light into the room. See [live area shadows](RENDERING.md#live-area-shadows) for the approximation and timing measurements.

Gameplay and Model Preview submit the same world geometry to the GPU compositor. Static and moving sunlight and cursor shadows cache separately. Camera movement alone preserves the maps. The private OpenGL context shares output textures with MonoGame and orders access with GPU fences. It retains vertex and index buffers and batches repeated placements. The fragment shader samples the depth maps and produces the lighting textures directly. The game still draws the original art. The CPU prepares the scene and visible surface attributes. See the [render pipeline audit](RENDERING.md) for measurements, remaining transfers and fallback behavior.

Run `dotnet run --project tests/Tests.csproj -c Release -- --gpu-check` in a graphics session to check native instancing, cache invalidation, depth and cutout coverage. On Windows or Linux set `PBR_SDL_DIRECTORY` to the folder containing the game's SDL2 library if the standalone check cannot locate SDL2. The check fails on fallback or a recognized software GL renderer. The ordinary tests run the CPU reference without opening a window.

The Release tests cover 69 craftable objects at their measured sprite sizes. Each case checks the selected model, compares its 45° projection with picking, and checks the shadow footprint. These checks run without the game.

The cursor light targets a point 18 units along the surface normal at either brightness. The lantern eases toward it and slides along reconstructed obstacles as a small sphere. The gold marker shows the position used by the light field. The selector follows the visible surface and bends along the sprite’s outline, including indoors. The moving light produces roughness-dependent specular highlights.

Chop a tree and wait for the crown to fall. The lighting refreshes for the stump even when the tree stays in the same map tile. Flying leaves, item drops and temporary animations remain visible in play and stay out of the static shadow and reflection maps.

Trees and decorations keep their sprite outlines. Characters and equipped tools cast shadows from separate moving volumes. The watering can follows the current sprite, with a rounded tank and a narrow spout. When Stardew hides a rear-facing axe, hoe or pickaxe at impact, the mod uses its active tool frame and target to place the head at ground level and the grip in the farmer’s hand. Grass and crops keep their openings in the geometry and cast from shallow volumes. During live lighting the original flat shadows under mature wild trees are suppressed. Native grass uses the game’s blade positions, sprite frames and flips. Cutting, grazing and adding tufts update just the grass layer. Geometry stays still while the art sways. Custom grass with an unsupported draw method falls back to the map capture. The horizontal axis stays fixed as the light moves. Place the lantern level with the roots for a thin shadow, then move above or below them to see the branches. The stump and crown share a tile anchor.

Along the southern edge of the standard farm, the mod joins the painted tree tiles into upright silhouettes. The cliff uses a continuous rock face with a rounded lip. The raised grass sits two tiles above the path. A lantern on the lower ground cannot cast the farmer's shadow onto that upper surface. Drag in the geometry view to see where the trunks meet the ledge.

On the west and east edges, move the lantern across a raised grass bank to see its shadow lengthen as the light moves back from the lip. The mod traces the complete grass edge before placing trees on the upper shelf. The inspector keeps the ground beneath the trees and buildings as you rotate. Fences and paths keep their own geometry.

The geometry view shows ponds in blue. On Standard and Riverland farms, the water sits four source pixels below the surrounding dirt. The Farm shoreline assembly and review river use that same drop. Rotate around a pond to see the bank on the far side and how it meets the water. This drop is an estimate for lighting and picking. Water tiles and the captured shoreline supply the outline.

During gameplay the mod reads the animated sprite layers drawn for the farmer and animals. Clothing and hats contribute to the farmer silhouette. Their shadows move under both the lantern and nearby torches, even with a stationary mouse. Live lighting replaces the farmer's usual oval shadow. Switching it off restores the oval.

In live mode the mod captures the landscape without the farmer, farm animals or equipped tools. The game thread records sprite draws, texture pixels and object placement. A background worker uses those copies to build the geometry and prepare lighting for the visible area. The game then applies the current frame's silhouettes, shadows and highlights before drawing the HUD. Loose forage, truffles, breakable stones, twigs and weeds have individual proxies keyed to their game tiles. Stardew's object list events update those proxies in batches. Single-tile resources share shapes derived from the actual item sprite and its flip state. Collecting or breaking them leaves the terrain and stationary light field in place. Machine indicators read the held item and harvest flag when the scene first appears and every four game ticks thereafter. Single and double gates on straight runs follow the game’s open or closed state. Each leaf has a moving arm and latch that cast shadows even where a post hides the artwork. Placing or removing a wood, hardwood, stone or iron post updates its tile and the four adjacent rail connections. Gates and posts share the same geometry for shadows, reflections and the inspector. Opening a gate reuses the existing landscape.

Standard wood, stone and big player chests follow placement, removal, dye and lid changes without a landscape capture. A moving chest rises above the floor and lands on its new tile. Its body follows the kick while the game's draw handles the tiny randomized shake. Special containers and custom draw overrides use the captured view.

The mod follows each tilled plot and its crop. Adding or removing ordinary soil updates that plot directly. In orbit, the connected edges, moisture and fertilizer come from the same layers the game draws on the ground. Planting, growth, regrowth, death and harvest update the affected plants and their shadows on the next draw. Identical plants share a model, including their trellis openings, flower colours and seed offsets. The game still draws the swaying leaves. The proxy uses the resting pose.

Stumps, hollow logs, boulders, meteorites and giant crops follow the location's resource collection. Each one keeps its own position and shares its sprite and mesh with matching objects. The renderer checks tile and sprite changes on existing objects before drawing, including while a new section loads. Removing mature trees, changing large structures, and unsupported custom resources or crop art can still require a fresh capture.

Wild tree seeds, sprouts and saplings follow the growth stage, orientation and fertilizer tint of the tree on their tile. Replacing a crop, grass or young tree with another of these updates the affected tiles before the next draw. The young tree uses its resting pose. At maturity the scene refreshes to include the full crown.

Trees use their terrain feature tile for depth, so a mushroom cap shares its stem’s root. On the standard farm the mod matches upper and lower fence tiles into upright panels and builds the receding rails between rows. The shrinking courses of rock at the end of a ridge form a slope back to ground level.

The lighting worker reuses the lantern field while both the cursor and its 3D hit stay still. Sun depth stays valid while the light direction and the corresponding geometry stay unchanged. The current draw supplies moving shadows and reflected sprites, so picking up an item can clear both before the next wave update. Bank faces, scenery and moving sprites compete by reflected depth, and dry foreground paint clips the water surface. At a painted shoreline, the waterline separates the horizontal water and foam from the dry rock face. Their premultiplied layers recover the game-angle color. The rotated view puts the foam on the water plane, and the river reflects the dry rock texture.

When the farmer moves between the four screen pixels of a lighting texel, the mod resolves the area around the farmer at screen resolution. The underlying dirt stays in place, and additive highlights stay off the character outline.

### Fish below the surface

Try the Mountain lake, the Beach pier or the Standard Farm pond in the lit view. Move the lamp past a swimming fish. Its shadow moves over the bed, and ripples and reflections pass over the fish. Orbit changes the viewing angle through the water. Original view retains the game artwork.

From RGB, press **C** once to see **Normal**, or select **Normal** in Graphics. The colors on a swimming fish show the surface directions used by the sun and lantern. These follow the body and fins as they bend and turn. Metal and Roughness show the scales, which catch small highlights from the sun and cursor lamp. The cursor stays on the water surface. Switch back to RGB to inspect the shadow on the bed.

PBR reads Stardew’s location and fish data, including fishing areas, local season, conditions, hours and weather. It uses the game’s aquarium art at runtime. Fish swim mostly left and right, keeping their broad side toward the surface. They mirror horizontally at each turn so their fins stay upright. The game camera shows each painted texel at its original scale while the tail flexes. Fish rise over sloping banks and can dive farther into a wide pond. Their fins and bodies cast shadows from the sun and lantern onto the actual bed triangles. The bottom and each fish fade according to their own depth below the local surface.

The schools are decorative. They use supported swimming species with direct item IDs and enough open water to turn. Catch rolls, inventories and saves are unaffected. The review channel uses the Mountain pool and shore reviews use the Beach pool. During a cast, PBR leaves the native line and bobber clear.

Use **3D → Visible fish** to turn the school on or off. Until the first switch is saved, PBR honors the earlier `UnderwaterFish` preference in `config.json`. PBR yields to Visible Fish if SMAPI loads that mod. No separate download is required.

### Water and elevation preview

Walk north from the Hill-top Farm bridge through the stairs. The 3D viewer uses a 30° camera and a square ground grid. It scales vertical heights to about 58% of the old 45° reconstruction while keeping the original sprite positions. Turn the preview sideways to see the physical proportions without the front camera’s vertical stretch. Detected front stairs rise at about 45° across the painted treads. The Hill-top flight spans 71 painted rows, with about 25 units of rise and 28 of horizontal travel. A short upper approach connects it to the terrace and the lower landing stays level. The renderer recognizes native stair art and its adjoining cliff ends. Rear and custom stairs keep their existing profiles. Movement and collision still follow the game map.

Inspect the diagonals on either side of the stairs north of the Hill-top Farm bridge. Their two halves should meet without a step, and the lamp should point outward on each side. At the north end of the bridge, sweep the lamp down from the soil over the lip to the river. Compare the two sides of the bridge and the gaps between planks. **C** cycles to normals with the initial favorites. In the inspector, press 9 and drag to view the height difference from the side.

The mod reads the map’s water flags, wave draws and underlying tile colors before the game applies its nighttime tint. Translucent foam can move while the bank stays in place. For snowy shores the mod checks the matching spring tile to distinguish blue snow from water while displaying the winter art. Rain, snowflakes and windblown debris stay out of the terrain capture. Custom palettes can still confuse the automatic shoreline detection. Use the tile properties below for exceptions.

On automatic shores the bank climbs away from the closest water edge, rising four source pixels for every five travelled inland. Other maps default to eight source pixels below ground unless the map specifies a water level. The projected terrain, surface normals and cursor use the same slope. Authored height overrides and bridge decks remain separate. For a world point (X, Y, Z) at or above level L, the mirror projects to (X, Y + Z − 2L). The receiver must be visible water on that plane. Reflections stay aligned with the water plane. Fine surface normals vary continuously across tiles. Cursor wakes travel through one another. The local wave slope shifts the view of the fish and bed shadows by up to 2.52 source pixels. Still water leaves the silhouette in place. The opaque pixels of floating lily pads and flowers block the sun and lantern. Their translucent rings stay open to the light. Water shares the land’s changing daylight and weather. The water overlay pauses during rod use to keep fishing tackle visible.

Map makers can add the following per-tile properties to Back or Buildings. Buildings takes precedence. One tile is 16 source pixels. Hints only change rendering.

| Property | Value |
| --- | --- |
| StardewPBR.Height | Integer ground or deck height from −64 to 96 |
| StardewPBR.WaterZ | Integer water level from −64 to 96 |
| StardewPBR.Deck | true for planks over water, false to cancel automatic deck detection |
| StardewPBR.Material | water, ground, wood, stone or cliff |

Set Deck to true and Height to 12 on a bridge to raise the planks independently of the river. Leave Material unset for automatic detection of visible gaps. Invalid values fall back to inference. Check the game log for the first five warnings in each capture.

### Limits of the alpha

* Live effects run in solo locations. Rooms start with zero ambient light. On the GPU, open windows admit daylight alongside local lamps and ceiling lights. Split-screen and multiplayer are excluded. The inspector and live view capture at most 1536 × 1280 source pixels each. New sections can take a moment to build. Opening the inspector uses extra memory.
* Hidden faces, overhanging scenery and painted detail are estimates. Shoreline and cliff recognition depends on tile conventions, sprite colours and visible geometry. Directional shadows have a finite range. Custom art, irregular cliffs, occluded banks and submerged objects need further testing.
* Water samples the captured scenery and current visible actors. With a steady camera and lamp, only the water pixels need fresh wave samples between sky updates. PBR supplies the outdoor day and night tint in the lit view. Original retains the native lighting. Differences between snapshots and gameplay are possible. The preview cannot reconstruct every hidden surface or offscreen character.
* Standard farmer layers, character, animal and critter textures are sampled. Unusual texture names, mixed sheets and custom draw effects can be missed. Actor anchors are estimates. A fast pose change can lead the worker by a frame or more.
* At a new location the game draws normally while a worker builds the lighting scene. Lighting and focus fade in together over about a fifth of a second once the new view is covered. Capturing a large map can still cause a brief pause. Structural changes such as placing a multi-part machine, attaching a torch to a post or removing a mature tree can still trigger a new capture. The existing lighting stays active until the replacement is ready. Custom pickup art outside the standard 16 × 16 item format may lack a proxy. Revisit the location to refresh other edits, such as changing a tile in place.
* Capture relies on specific game and MonoGame internals. If the hooks are incompatible the mod logs an error and leaves the preview disabled.
* The mod keeps the snapshot local in memory. It has no network or save-writing features. Close the game and remove Mods/StardewPBR to uninstall.

## Development

Use the [shared task list](TODO.md) for claims, handoffs and verification across platforms. The [architecture guide](ARCHITECTURE.md) covers module ownership, focused checks and full-map verification.

The project targets Stardew Valley 1.6.15 and SMAPI 4.5.2 on Windows, macOS and Linux. Use the .NET 8 SDK with .NET 6 reference packs. Build against your own SMAPI game directory. The build never deploys into the game.

    dotnet run --project tests -c Release
    dotnet build src -c Release -p:GamePath="/path/to/Stardew Valley"

GamePath should contain StardewModdingAPI.dll and smapi-internal. On macOS point it at the directory inside the game bundle containing those files. Copy StardewPBR.dll and manifest.json from src/bin/Release/net6.0 into a folder named StardewPBR. Include LICENSE and README.md when packaging.

Tests use synthetic pixels and run independently of Stardew Valley. They cover materials, tree normals, cliff shadows, pond elevation, occlusion, moving lights, actor alignment, cache invalidation, surface picking, camera rotation, aperture convergence, blur across silhouettes and all eleven layers.

For fixed ground shadows, see the [native shadow audit and read-only sprite scanner](tools/shadow-audit/README.md).

### Measuring crowded views

Use `dotnet run --project tests -c Release -- --composite-bench` to time the production GPU compositor and `--render-bench` for the CPU reference. The historical `--gpu-bench` explicitly reads back depth in the test assembly for comparisons with the previous implementation. The mod excludes this code. Compare measurements on the same hardware and workload.

## License

MIT © BallRoller Games. This repository contains original code only. No game files, save data or farm captures are distributed.
