# Stardew Physically Based Rendering

Move a lantern over your own farm, watch shadows move behind the buildings and see how light glints off chest hardware. Zoom in to inspect individual pixels or switch between the generated surface maps.

## Try the preview

This experimental SMAPI mod adds live lighting and depth of field indoors and outdoors in single-player. A small pixel ring follows the surface under the mouse. Try moving up a tree from its roots into its leaves, then through a gap in the branches. The ring casts a warm light at 50% strength with any tool or an empty hand, rising to 80% in caves. When you hand-pick fruit, the visible pickup briefly lights its surroundings in the fruit’s color.

The title screen and open game menus use their native sprites for surface normals, metalness, roughness and depth. Move the pointer to aim the menu light. Interactive menus keep their text in focus. In menus, **Q** compares the artwork and **C** cycles through the material channels. The occlusion map appears in world views. Choose **X → Graphics → Scene → Aperture camera** in the world to change focus effects. The renderer prepares the destination scene during save loading and door transitions so the first revealed world frame already has lighting.

1. Install SMAPI 4.5.2 for Stardew Valley 1.6.15.
2. Build the mod as described below or unpack the test ZIP. Put the StardewPBR folder in Mods. Check that StardewPBR.dll and manifest.json are directly inside that folder.
3. Launch through SMAPI and go outdoors on your farm. Allow a moment for surface maps and torch lighting to build. Held tools cast a shadow from the current swing pose.
4. Press **Q** to crossfade between **Original** and **Remastered** (lit RGB). Press it again during the transition to reverse the fade. Press **C** to cycle your favorites. From any diagnostic view, **Q** goes to Original and another **Q** returns to RGB. While these shortcuts are active, use a left click for tools.
5. Left-drag a roof, sprite or cliff to enter model preview and orbit around that point. Click without dragging to use the selected item. Walk with **WASD**. The camera follows your farmer and keeps your pan, zoom and rotation. Drag sideways to turn, up or down to tilt, or drag a different surface to change the pivot. **Shift+left-drag** or middle-drag pans. Scroll to zoom and use **X → Scenes → Reset camera** to reset the framing. Choose **Untextured mesh** in Graphics to inspect the shape. **Q** keeps the camera angle and shows the unlit textures. **Esc** returns to the lit game.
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
| [ and ] | Previous and next stop on the selected route or review queue |
| Esc | Close X first, then leave orbit |

**Scenes → By place → Town → Town north falls** and **Scenes → By topic → Water → Town north falls** take you to the same Town location. The selected list determines where the brackets go. Choose **Return to starting spot** to restore your position and facing. For stair framing use **By topic → Stairs**. For the terrain editor use **Edit terrain here** or **By topic → Terrain**.

**Graphics → Inspection views** selects RGB, Original, normals, metalness, roughness, ambient occlusion, untextured geometry, height, sun shadows, reflections, cursor visibility, bounce direction, direct, indirect or outgoing light. **C** keeps the current camera, including in Untextured mesh. Left-drag to enter orbit. Click **+** beside a view to include it in **C**, or **\*** to remove it. GPU diagnostics require an active GPU compositor. In orbit, change **Orbit water** to inspect the bed.

Try settings live. **Reset to Default** restores the saved settings. **Save as Default** stores the graphics settings in [graphics-defaults.json](graphics-defaults.json). Stars save immediately without saving any trial adjustments. Commit and sync this file to share it between machines. The clock preview, selected view and travel history stay local to a session.

### Graphics controls

In **X → Graphics → Lighting**, **Auto brightness** sets how strongly the GPU adjusts the whole scene in play and lit orbit. **Gain limit** caps the adjustment in either direction. Start at 45% and 0.7 EV (about 0.62× to 1.62×). Set either slider to zero to turn it off. **Save as Default** remembers your choice. The meter reads every pixel of the scene before the HUD, eases into changes, and leaves lighting inspection views alone.

Choose **X → Graphics → Scene → Dynamic lighting audit** in Remastered RGB and close X. Cyan marks pixels owned by live meshes. An orange outline identifies a native draw the observer could not match to a body. It can also be an attachment or a separate effect. Pink marks a mismatch between live coverage and the GPU inputs. Point at a highlighted area for the instance, source rectangle and frame revision. The audit reads the prepared inputs on the CPU and leaves the GPU outputs on the device. A clean count cannot detect art already captured on the ground. Check orange outlines when a silhouette remains.

**Scene** groups geometry, focus, soft shadows, fish and orbit water. **Time of day** lets you preview or sweep the clock. **Lighting** controls occlusion, indirect light, normal maps, shadows and fixtures. **Probes & air** shows Cascades and controls light scattering. Folded headings show the active view, time and lighting settings.

| Control | Default | Effect |
| --- | --- | --- |
| Aperture camera | On | Focus follows the cursor. |
| 3D geometry | On | Turn it off to project the native 2D world onto one level ground plane. Aperture can still focus on the row under the cursor. Turn it back on to use 3D lighting, model picking and the terrain editor. |
| Soft shadows | On | The cursor uses one spherical light with a radius of one source pixel. Four visibility cascades soften its shadows and those of nearby fireplaces. Off gives the cursor a hard edge at the same power. |
| Visible fish | On | Show fish and their underwater shadows in RGB, and inspect moving fish in Normal. |
| Time of day | Live | Auto sweeps from 6 AM to 2 AM and back in 24 seconds. Use game clock ends the preview. |
| Occlusion | 100% | Try 0% for no contact shading, 250% for stronger shading or 600% to inspect edges. |

In **gameplay and the yard**, use **,** and **.** while walking or orbiting to move the sun through 6 AM, 9 AM, noon, 4 PM, 7:30 PM and 10 PM. Indoor previews also stop at 5 and 6 PM. Each change takes 1.15 seconds. Tap again to aim for the next stop, or hold **Shift** for quick ten-minute steps. Wrapping overnight skips the intervening day. Typing notes pauses these shortcuts.

The HUD clock and dial follow the lighting preview. Remastered lighting previews clear the storm tint and hide precipitation so you can compare the same sun angle even on a rainy day. Each new day starts on the game clock. **X → Graphics → Time of day** shows Live, Preview, Auto or Paused. Choose **Use game clock** to end a time override immediately. Leaving the yard restores your previous preview. Lighting controls leave save time, schedules, weather and crops alone.

**Live cursor shadows.** In any room or outdoors, open **X → Graphics → Lighting**. With **3D geometry**, **Soft shadows** and **Cast shadows** on, **Cursor shadows** switches between **Cascades** (default) and the old **16-point ring** for this session. **Cursor depth** counts the six faces for each populated layer of static or moving geometry. An unchanged layer reuses that depth. In **Inspection views**, try **Cursor visibility** to see blocked, partly lit and clear areas or **Bounce direction** to see where the indirect light comes from. Under **Probes & air**, choose **Air light source → Indirect** and **Air only** to isolate the scattered bounce. Leave **Isolate emitter** off for these checks.

**Window study.** Choose **Scenes → By topic → Interiors → Window study** with GPU lighting and 3D geometry on. Use Scenes to change the layout, shutters, floor, finish, lamp, ceiling, TV or fireplace. Some controls appear only in layouts containing that item. You can also interact with objects in the room. Leave through the door or return through Scenes.

**Area lights and soft shadows.** Enter Window study and open **X → Scenes → Room layout**. Choose **Shadow bench** for a pillar, armchair and table, or **Narrow opening** for a strip of light between bookcases. Open **X → Graphics → Lighting lab** and turn on **Isolate emitter**. Turn it off to restore the usual room lighting. The lab uses the same world models, moving poses and compositor in gameplay and orbit.

1. Start with **Rectangle**, **42 × 24 px**, **Slide along wall +8 px**, **Neutral**, **100%** total power and **1×** indirect. Keep **Cast shadows** enabled. Compare **Center point**, **16 samples**, **Cascades** and **256 samples** with the same pose. Wait for **256 / 256**. Look for a sharp shadow at each foot and softer edges farther away. Walk across the light, then stop.
2. Try **Ring**, **Disk**, **Two panels** and **Window mesh**. Close and open the windows in Scenes. For **Live fireplace**, select **Use Fireside** if the room has no fireplace. Toggle the fire in Scenes. The lab follows its live color.
3. Open **Graphics → Inspection views** and star the views to include in **C**. Compare **Light visibility**, **Direct light**, **Outgoing light**, **Indirect light** and **Reference error ×4**. Brighter error means larger disagreement. The 256-sample setting compares the 16-sample estimate to the reference. Try the red rug, green rug and bare floor with the same light. Return to **RGB** to judge the combined result.
4. Use **Q** to compare with the original game. Leave the room to end the experiment. Source settings are local to the visit. The indirect slider controls the existing shared rendering setting.

See the [lighting audit, measurements and limitations](RENDERING.md#window-study-area-light-audit).

**Light in air.** Use **Graphics → Probes & air** to compare Off, Soft, Strong, Only and Shafts. Switch **Air light source** between all lights, sun, cursor and fixtures. Try closing the shutters at 5 PM, then moving the cursor beside the fireplace at night. For outdoor tests, look between two roofs or through trees at 6 AM, then compare 6 PM. Shafts isolates lit openings at 25% of the previous intensity. Strong keeps some light in the surrounding air.

**Indirect light.** Select a colored rug. Inspect Direct light, Outgoing light and Indirect light in turn. Wait for the probes to update between changes. Compare the color on the baseboard at 100% and 600% indirect gain. Return to RGB to see the combined result. See [the renderer notes](RENDERING.md) for console equivalents.

Lens and light sampling are fixed. With both 3D geometry and aperture off, the world stays in its original 2D view.

### Inspect projected Cascades

The GPU uses four grids on visible surfaces. At spacings of 4, 8, 16 and 32 art pixels, each probe samples 8, 16, 32 and 64 directions respectively. Close detail comes from the dense grid. The wider grids carry light from farther away. Hidden surfaces behind the artwork can miss indirect light.

In the mines, the base light stays at 20% of ordinary indoor lighting. Lanterns light the rock and floor, and the cascades use those lit surfaces and an occlusion-tested ceiling to carry their color deeper into the chamber. In **Indirect light**, look beyond a lantern’s reach for the reflected glow. In **RGB**, a rock in overlapping pools casts a separate shadow away from each visible lantern. A wall can block one of those paths.

Use **X → Graphics → Inspection views**. In **Direct light**, check the window shadow on the rug. In **Outgoing light**, check the color the rug sends. In **Indirect light**, look at the wall beside it after the probes settle. Return to **RGB** for the combined view. To isolate beams, select **Probes & air → Air light source → Sun** and compare **Strong** and **Shafts**.

### How the aperture works

Sixteen orthographic views form a ring with a 0.35° radius and converge at the focus plane. The cursor sets the target distance and the lens eases toward it in the world and in menus. The ring is rotated slightly so even a straight fence gets sixteen different offsets along each axis. The game draws and lights the world once. The GPU projects that frame through a shared depth mesh into sixteen smaller views and combines them. The full-resolution image stays sharp at the focus plane.

In crowded views, lighting and aperture share the current frame’s depth. The CPU can prepare lens geometry while shading the scene. Adjacent samples on the same side of focus can share a strip when the projected difference is less than a quarter of a game pixel. The limit is tighter near focus.

Each view resolves the closest surface before averaging. A small filter within each view softens repeated outlines on thin rails. When a view reveals a narrow strip behind a tree or roof, the renderer extends the neighbouring background colour into it. Very bright or distant edges can still show faint doubling.

For comparison tests, the renderer also accepts a 4×4 square grid with the same mean squared lens radius. Gameplay uses the ring.

### Terrain editor

Choose **X → Scenes → Edit terrain here**. The editor opens centered on your farmer in the normal game view. **Shift+left-drag** pans independently while the live farmer marker moves across the map. The wheel zooms, **Home** centers on the farmer and resets zoom, and **X → Scenes → Close elevation editor** returns to orbit. **V** switches between Height Map and the terrain art with foreground trees, foliage and debris hidden. Your guide lines remain gold for crests, cyan for bases and pink for side and back edges.

**M Sprites** toggles the map sprites over Height Map. Ground is gray, bases are cyan, walls and edges are purple, and crests are yellow. Hover to see the tile ID, sheet, layer and elevation. Turn sprites off for plain elevation shading from black (lowest) to white (highest).

Each area captures a read-only copy of its terrain sprites, including stacks outside the current camera view. The level solver and 3D cliff models read the same tile identities as the overlay. The editor shows the opaque pixels of recognized wall pieces. Unrecognized ground stays gray. **The Standard Farm, Backwoods, Town and Cindersap Forest use the shared sprite assembly.** In those areas, Crest, Base, Edge, stair lines and pins remain editable annotations. They do not change geometry or lighting. Other locations still use saved corrections.

The following controls edit the drawing. Height changes from drawing apply only on maps that still use the earlier solver.

- With **2 Cliff**, use **T** for Crest, **E** for Edge, or **B** for Base. Redraw a section with its tool to replace nearby ink. A redraw across a connected corner carries the adjoining endpoint with it. With Crest selected, right-click to sample the elevation or use **[** and **]** to adjust the height of a new crest. Draw across a gap and onto both sides to join them. End an Edge at a Crest or Base, or bring a Base to the tip of a Crest. A white dot with a dark border marks each connection in both views. Start erasing on an Edge connection dot to detach the Edge and keep the Crest or Base intact. Strokes snap to nearby cliff pixels. Edge strokes use horizontal and vertical pixel steps, including around sloped rock. Hold **Alt** (Option on Mac) when starting to trace manually. Connect both ends of a Base to the same Crest, directly or through Edges, to define a complete wall. Parallel runs keep the shelf level, an Edge sets the descent to the ground, and a shared Crest and Base tip tapers the rise to zero. A Crest and Base with matching left and right endpoints also define a wall before you draw the sides. To frame a doorway, draw an Edge up from the Base, over the opening and down to the Base again under a continuous Crest. The two feet can land on separate Base sections. The floor stays level inside the frame. Other partial outlines and areas with explicit height pins keep the existing height fitting.
- **Height Map** recalculates in the background as you drag. The shading can trail the line briefly. Release to save the stroke and switch to 3D to inspect the resulting surface.
- **3 Erase:** Drag the dotted circle over a guide or pin. The brush removes the guide sections it touches, including fitted joins. **Z** undoes the stroke.
- **4 Stairs** selects landing labels. Press **T** and drag across the top of the steps for a green line. Press **B** and drag across the base for a coral line. Hold **Alt** to disable snapping. Redraw over a label to replace it, start **3 Erase** on a label to remove it without cutting a cliff, or use **Z** to undo. A snapped landing extends or trims each end to meet a crossing cliff line within ten source pixels. On the Backwoods map the timber sprites determine the slope. Both stair labels save with the map for review.

**Backwoods** is directly north of the Standard Farm. Leave the editor with **Esc**, walk north through the exit, and choose **Edit terrain here** on the trail. The starting map has five connected cliff faces, the tunnel return, a partial rim at the southern border and labels across both ends of the wooden stairs. The northwest plateau is high, the trail and both stair shoulders share the middle level, and the road and the farm entrance are low. The southern staircase follows the three columns of treads down to the exit. **V** switches between art and heights. Existing drawings take priority.

**Cindersap Forest** is directly south of the Standard Farm. The initial drawing connects 26 rock faces and labels the steps near the Wizard’s Tower and the sewer. It keeps separate cliff outlines above and below the river. The editor fits the entire Forest in one view. Use the mouse wheel to zoom and **V** to switch between terrain art and heights. The Forest has five levels spaced one full Farm cliff apart. The north clearing, southern paths, river islands, bridge decks and southeast clearing share level 3. The two higher terraces rise above this walking surface. The southern bluffs descend to level 1, with the sewer landing and river gap on level 2. Each shoreline keeps its depth relative to the adjoining land. Stair marks and cliff outlines remain available for comparison.

The **Standard Farm** editor starts with the same seasonal survey used in play. Gold Crests, cyan Bases and pink Edges are editable. Draw a Base up to the side of a continuous Crest to join it with one dot. In the northwest, the strip beside the cave stays level with the ground above the cave. The Crest across the back of the next shelf marks a sharp step. On the Standard Farm and Backwoods, matched stone courses set the spacing of the terraces. A full course rises 54 height-map units, putting the lower, middle and upper ground at 0, 54 and 108. Existing drawings, including intentionally cleared drawings, take priority on reload.

Locations with a bundled survey open with editable native Cliff, Base and Edge guides on a fresh map model. Existing map files take precedence. On maps still using the earlier solver, redrawing a surveyed Crest or Base saves a terrain correction. Where a guide matches a registered cliff, the stone model supplies the lip, foot and surface used by lighting and shadows. Unmatched closed faces on those maps can still form new terrain.

On maps with editable heights, the renderer blends the surrounding ground into the existing map. A vertical join inside the edited terrain requires a cliff stroke. The editor saves cliff lines and stair labels to a terrain model file keyed by map asset, along with any existing height pins. The same map layout shares its corrections across saves, while alternate farm layouts and individual building instances have separate files. Every scene rebuild reloads those files. Edits affect the reconstructed geometry, lighting and foot support. Stardew's movement and collision rules still come from its map. Bridges, water and explicit map heights are protected.

When `NotesFile` is an absolute path, the editor uses the `terrain-edits` directory beside it. This includes the Windows **Stardew PBR - Latest** shortcut, which points at the checkout. Commit the map JSON files there to share corrections. Other installations default to `StardewPBR/terrain-edits` under Stardew's application data. Set `TerrainEditsDirectory` in the mod's config to use a different directory. An absolute path uses that directory directly and a relative path resolves under the same StardewPBR application data folder.

On first load, legacy edits for the active save and location are imported if that map has no shared model yet. This also checks earlier builds made by the Windows shortcut. Separate strokes merge with changes saved while the editor was open. If two edits change the same height pin, reopen the editor before retrying.

### World notes

In model preview, point at a surface and press **Z** to add a note. On bare ground, the title starts with the native sprite number. The note stores the tile layer and sheet too. This also works while walking in the developer yard. Point at a marker and press **Z** to edit it. Gold markers are open and green markers are fixed. The larger description field wraps automatically and scrolls for longer notes. Enter adds a line, Ctrl+Enter saves, and Escape cancels. Hold **Backspace** to repeat deletion. **Option+Backspace** on Mac and **Ctrl+Backspace** on Windows or Linux delete the previous word. Use **Mark fixed** or **Reopen** to change status, or **Delete** to remove a note. Fixed notes retain their original comment and location for review. **Shift+left-drag** or middle-drag pans the view. Left-drag to rotate.

**New pins capture what you pointed at.** Press **Z** over the surface in gameplay, the yard or orbit. A hollow magenta cross marks the pixel in a game-only screenshot taken before the text panel. “Screenshot ready” shows the ID. Saving writes the PNG to `world-note-images/<note ID>.png` beside `world-notes.json` on this machine. Cancel discards the image. Editing keeps the first image and deleting the note locally removes it. If capture fails, the panel warns you and you can still save your text and target.

**Identifying a model.** The JSON carries `ModelId`, the picked part in `Evidence.Surface`, the camera, channel, available build revision and the zero-based image pixel in `Screenshot.X` and `Y` measured from the top left. A yard model can contain several parts. For uncatalogued geometry, the ID describes its design, native tile, sprite source or a fallback surface. The owner number is local to that frame. Use the ID, map coordinates and pose together. PNGs stay local and are ignored by Git. Older pins and pins from other machines may have no local picture.

Notes are stored as JSON with the save ID, map name and world-space X, Y and Z in source pixels. Z is height. The default `world-notes.json` lives in the installed StardewPBR folder. To share notes with a source checkout, set `NotesFile` in the mod's `config.json` to the absolute path of the checkout's `world-notes.json`. Commit that file with the fixes. Commit [`world-note-deletions.json`](world-note-deletions.json) with deletions so older copies of notes stay hidden. Agents record the resolution and source commit on each fixed note. The viewer reloads the file when opening an editor.

### Developer yard

Open **X → Scenes → Developer yard**. Select a category, enter an aisle and choose **Exhibits in this aisle** for individual objects. **Next review** follows the inventory queue. Changes to reviews affect the itinerary while exhibit addresses stay fixed. Model-relative notes follow the same model. Unmatched old position-only pins remain available under the yard for manual identification.

Use tools, collect items and operate machines. Aisles keep their state through a visit, including trips into their buildings. Leaving the yard restores your backpack and energy and discards the visit's exhibits. Notes, approvals and saved terrain drawings survive. Use the configured offline development profile for testing. This safeguard covers the visit inventory and player resources, not arbitrary changes by other mods or story progression.

Normal locations follow the game clock while you review an area. The temporary developer yard pauses time on entry and uses a clear sky. Set an explicit preview for repeatable comparisons. Indoor pages keep their room lighting and admit sunlight through supported window furniture. Your save’s clock and weather stay intact.

Loose items such as coal, copper ore, copper bars and harvested parsnips use the same model in the developer yard, on the ground and in the farmer’s hands. The game controls drop size, bounce and pose. An ore node or a growing parsnip has its own model until it yields an item. Inventory and toolbar icons stay in 2D.

**By topic → Buildings and props** visits Town subjects in the world. For the [water checklist](tools/water-audit/REVIEW.md), choose **Water**. **Shoreline** contains the pond and river assemblies. **Cliffs** includes field stops and the assembled comparisons. The catalog uses live locations where the requested map is loaded. Alternate farm types, mine layouts, festival maps and cutaways use their native tiles in the yard through the same terrain and lighting systems.

In the native Hill-top stair arrangement, the first board reaches 80% of the rise and the full boards climb at about 45°. Each tread is level across the stair opening. Both grass shoulders stay at full height, with sharp drops beside the stairs and at the back. The shallow dip opens into the meadow to the north. At either end of a demonstration cliff the lower meadow continues under the shelf and the ends stay open.

In the review yard, right-click a Campfire to light it or put it out from across the channel. Press **Z** over it to leave a note. The cookout version keeps its cooking menu in regular gameplay.

Point at a model and press **P** to approve the displayed geometry revision. Press **P** again to remove that approval, even if there is now open feedback. Press **Z** over a model to leave feedback or over a marker to edit it. Both controls work in the yard and in model preview. Use the game’s action key or right-click in the game view to interact with an exhibit. Open feedback moves the model to Needs work. Resolution brings it back for review. Notes keep the model ID, revision, and model-relative X, Y, and Z so they follow the model when its station moves.

[`sprite-inventory.json`](sprite-inventory.json) starts with the installed game's object, craftable, and furniture registries plus the yard's buildings, crops, vegetation, and fences. A record with a `geometryRevision` is ready to review unless it has open feedback. `reviewedRevision` and `reviewedUtc` record an explicit approval. The inventory includes registered items whose stock type cannot be placed in the yard.

Move the pointer across visible water to push out a wake. The crests and troughs tilt the light, refract fish and bend the reflected image as they pass. Reflected sprites stay sharp at the bank and soften over the first tile of water. In still water the farmer’s reflection retains at least 90% of each original pixel even offshore. Fish become clearer as they rise and fade gradually as they dive. Their depth has no effect on reflection strength. In orbit, both RGB and Mesh show the moving water geometry. Banks stay anchored. Original and material views keep the water flat. Fishing retains the game’s own water effects.

### Shared outdoor terrain assembly

The Standard Farm, Backwoods, Town, Cindersap Forest and their walkthroughs read the full tile grid before selecting a camera window. Other outdoor maps, including Mountain, use the same assembly when the Buildings layer contains a recognized stone course at least two pieces tall above its foot. Maps with other tile families keep their existing models. A local structure such as the mine entrance, bridge bed or quarry can reserve its own footprint. The normalized tilesheet family and frame number select a reusable mesh. Seasonal paints, layer, map position and elevation do not change that mesh. Different sheets can reuse the same numeric ID.

Flat ground tiles share a plane. Where a path wraps around the end of a cliff, the builder measures distance through the connected ground from the upper rim and grades the field back to its surroundings. It keeps the rock foot and adjoining side rails fixed. Buried turns share their neighbors’ ground vertices. Trees use the resulting ground at their roots. A wide building rests on the most common dry level under its front half. Run `pbr_terrain_inventory` in the SMAPI console to list placements by sheet, ID, layer and use and check for height gaps between dry ground tiles. Unassigned structural pieces produce a warning. To inspect both terraces around the carpenter shop, select **Mountain → Terrain → Robin’s house** in X.

Each structural layer keeps its own source frame. Where two or more terrain sprites overlap, opacity selects the visible surface at each of the 16×16 source pixels. Pixels below 128 alpha reveal the next layer. If the texture is unavailable, its shape stays solid. The builder clips the reusable meshes to these masks and shares matching pieces. Picking, lighting and shadows use this same partition. At the original camera angle the game keeps its composited colors. In orbit a cut surface reads the underlying sprite directly.

For example, at Town’s west stairs, the openings in rock 494 expose stair 737 on the Back layer. Those pixels follow the adjacent stair flight and use the tread material. The surrounding rock keeps its rigid profile. A stair sprite away from any flight doesn't impose a slope. Trees, other objects and decorative overlays keep their own rendering paths.

The first and last boards determine the width of each timber stairway. A complete center board adds a column, as on the three-wide Backwoods flight. On each side, the builder traces the rock to its corner before merging level fields. This preserves bends even when the upper ground is continuous. Opaque corner pixels keep the high shelf. Exposed tread pixels meet the stair profile and the rock below the treads is clipped. Each side can turn on a different row.

The assembler groups stone layers into vertical courses, pairs timber and stone stair frames and finds connected fields. The strongest links between fields set their relative elevations. Each full storey contributes one calibrated rise. Diagonal pieces move the lip and toe together. A taper carries its upper slope into the field behind it. Stairs keep a 45° pitch and a straight, level top tread. The last tread and the pavement can share a single tile. Town sprites 998 and 999 meet the lower field five pixels into the frame. The remaining eleven rows and the paving beyond them stay level, including where a side wall exposes only part of the tile. The assembler follows each side wall to its rear corner and measures the connected rim. A smooth dip spreads from the full top tread into the adjoining upper ground, stopping at the rim and any intervening wall. Each cliff sprite specifies where the edge enters and leaves its tile. For example, 438 joins the northbound side of a stair to a westbound rear lip and 439 mirrors it. The upper grass stays level to the edge. The ground rises smoothly from the top tread. The distance from its middle to the farther closing corner sets the uphill radius. Open ground follows a Gaussian with zero slope at the cutoff. When the lip turns south, the remaining length of that side determines how much wall is still exposed at the corner. The lower ground rises along the side until it meets the level grass at the end of the sprite. Cubic curves with matching slopes continue across the turn into the adjacent dry ground. These distances are measured in horizontal world coordinates. Each map pixel intersects that surface along its camera ray. Hidden ground continues to the wall on the same surface. Floor queries sample the triangles along the same diagonal used for rendering. The same triangles go to orbit and shadow rendering. The layer masks still select the original paint. The mesh closes exposed side and rear cuts.

The large stones on the outdoor wall and foot sprites have rounded relief. The raised surfaces and undersides are part of the shared mesh, with fixed seams at tile boundaries. Their depth and height move together to preserve the original game view.

A complete cliff with a crest and toe keeps one rise even when a path around its end connects two different heights. Both sides of every staircase are fixed to the lower landing, including the caps and toes that frame the treads. Where two heights meet along an ordinary side edge, the builder groups contiguous strips of ground, fixes their heights at each wall and stair landing, and grades the intervening strips. The edge follows those strips on each side. This keeps the four-rock walls on both sides of Town’s western stairs and the wall at the back of Town the same height. The fit uses the full map before selecting the camera window.

Height Map, picks, support, orbit and GPU shadows use the resulting placements. The terrain JSON retains the original lines for comparison. On the Forest map the main paths and river island set the middle level, with two higher terraces and two lower drops. The open western flight and the sewer steps use the same stair model as Town.

The outdoor 324 at the Forest farm trail bend and its counterpart in Town share the same stone body. A turn has separate four-pixel end pieces. The assembler compares 17 vertices along each border. At the same level it can fit a reusable end piece to the next rock, provided the discrepancy fits within one course and the new corners preserve the other exposed contacts. The center stays fixed. Picking, the survey and GPU casters use the same installed parts.

The native map determines exposure at each of the 16 segments. Fully opaque, static Front and AlwaysFront pixels drawn above the rock can hide a segment on either side. An exposed segment keeps both corner constraints. Missing alpha, translucent pixels, animated overlays and moving objects give no exemption. Hidden rock still supports the terrain and casts shadows. Orbit can reveal a step that the game camera hides. Run `pbr_terrain_inventory joints 324` to inspect exposed height differences on either side of a frame. Omit the ID for all frames. The coverage mask starts at bit zero at the north or west end. Remaining differences can include intentional cuts.

For a full-map replay, run `dotnet run --project tests/Tests.csproj -c Release -- --town-survey <directory>` with a local Town `tiles.txt` dump, or use `--forest-survey`, `--farm-survey` or `--backwoods-survey` with the corresponding map dump. Supply one space-separated record per tile with layer, X, Y, sheet, first frame, sheet width and animation flag. The command writes `usage.tsv`, the placements in `seats.tsv` and an 8-bit `world.raw` diagnostic in that directory. Town and Forest also report remaining rock steps in `joints.tsv`. By default the replay treats every structural join as exposed. For layer cutouts and static foreground coverage, add `masks.tsv` beside `tiles.txt`. Each space-separated line gives the sheet name, frame number and 256 alpha bytes encoded as one hexadecimal string in row order. The replay excludes water and props. The ordinary regression suite uses synthetic layouts and needs no game data.

Cliffs entries identify frames by sheet family and tile number. Seasonal paints share one review ID. Outside the Town assembly, the game and yard match the full stack of crest, wall and base tiles before fitting a profile. They reuse the profile within the capture and fit its edges to the local landing heights. The grass stays level up to the painted rim. A narrow line of raised turf follows the blades. On ordinary outdoor courses, one slope of about 80° runs from crest to base. Local contrast shapes rounded stones from the rim to the foot. The base follows connected rock around notches, and loose stones rise separately from the floor. The front continues to the turn, where the narrow side uses extra vertices to keep the rock detail. Adjacent cells share vertices. The same fit follows the painted stair opening in gameplay and review. The yellow rim casts into the shallow upper landing. Shorter native flights meet their own first board, and staggered bases can end on different rows. Maps with measured landing heights keep those heights. Standard Farm and Backwoods use the same stone profiles in play and the terrain editor. The drawn outlines guide the adjoining flats, so changing the fill leaves the fitted rim, stone and rubble together. Incomplete stacks and unfamiliar sheets keep their existing terrain handling.

Shoreline entries identify the tilesheet and stationary frame. The nine `shoreJoin` values describe a map example in reading order. A dash marks land, a dot marks water without a bank sprite, and a frame number uses the same sheet unless prefixed by another sheet name. The mod fits the shoreline to the water neighbours on the current map. The yard keeps multi-tile turns and widening banks together. Where a tile has several alternatives, `shoreWidths` gives the number of dry pixels on the north, east, south and west edges in that order. The yard matches those widths across seams while keeping at least two copies of each variant available for review. This changes the assembly in Original and model preview without modifying the sprites. Where a sheet has no inner corner overlay, open water shows through between the adjoining banks. Beach and Island use seasonal beach sand and island sand respectively, including the walkways around the water. Beach keeps the pier trim on wood. In these two sets and in Marsh and Swamp, the review water is one source pixel below the surface. The other sets retain the eight-pixel drop. Each bank follows the stationary tile’s clear pixels, foam and material colors. Where a front bank has fewer painted rows than the drop, the vertical face starts inland just far enough to keep the water level and the mesh continuous. Seasons and foam animation share the same review ID.

With an absolute `NotesFile`, the mod saves approvals to `sprite-inventory.json` beside the shared notes. Set `SpriteInventoryFile` to override that path. The queue uses the geometry revisions packaged with the running build. Standalone installations keep approval decisions in their installed mod folder. The SMAPI log reports the inventory path and approval counts when the review queue opens. Pressing **P** saves locally. The other machines receive the decision once it reaches shared `main` and they launch the updated build.

To bring decisions from a separate inventory into a current checkout, run the following from its root. Replace the first path with the inventory from the reviewing machine.

```sh
dotnet run --project tests/Tests.csproj -c Release -- --merge-approvals /path/to/saved/sprite-inventory.json sprite-inventory.json
```

The command copies the latest dated decisions for matching IDs and keeps the destination geometry. A previous revision stays in the review queue. Removing an approval records `revokedUtc` so an older approval cannot restore it. Check the inventory diff and commit the decisions with the review handoff. Resolving a comment leaves approval to the reviewer.

Each fixed yard section has a stable map asset and its own terrain-model JSON. Choose **Edit terrain here** to author its ground in the elevation editor. The same section reloads those corrections when it is rebuilt or opened from a different save.

The review channel has a shallow basin with continuous banks and a level water surface. The game angle keeps the native bank art. Rotated views wrap the stone and sand across the shared slopes.

Use an exhibit’s front door to enter its interior. Walk out or choose **Back to aisle** in Scenes. Choose **Room with open notes** to visit an interior that needs attention. Each building variant keeps separate markers.

The first four fixed sections bring common farm fixtures, machines, crops, trees and furniture to the entrance. The rest of the catalog follows by category. The Fish Pond is the first exhibit, and every model has one station. Review map-specific scenery and live characters in their original locations by left-dragging to enter model preview.


### Checking the shapes

Turn the camera to see the ground behind cutouts, angled rock faces, walls and roofs. In a rotated color view, each exposed surface gets light from the sky, sun, lantern and nearby torches at its own position. Shadows fall across newly revealed surfaces. The lantern stays where it was when you began rotating. Normal view shows the directions the lighting uses, including texture detail on building fronts and roofs, indoor walls and floors.

The mod reads the location’s placed objects and map layers before checking which sprite is visible. Stones and standard big craftables retain their own sprite data even behind a tree. Connected posts, rails and gates have depth in both directions, so light can pass between rails. Common single-sprite processors such as kegs, furnaces, preserves jars and cheese presses use the game's placement and current sprite frame. Adding, replacing or removing one updates its tile before the next draw. The underlying ground stays in place. A ready machine has an opaque output bubble with its product on a separate plane just in front. These indicators cast no shadows.

In barns, coops, sheds, farmhouses and the Slime Hutch, the painted rear wall sets the height of the whole perimeter. The rim follows the front and side trim around corners and recessed doors. The dotted guide and its diamond stay within one lamp height of the cursor, even when the pointer passes beyond the room. In the developer yard, enter a building and rotate the model to check the wall tops and the barn stall divider.

For player-placed furniture, the game supplies the tile, footprint, facing and active frame. Wall hangings use the wallpaper region at their mounting tile. Their backs meet the wall even when a frame is partly transparent or a sconce projects into the room. Floor furniture uses the base of its placement rectangle for elevation. Rugs stay flat.

Stardew records which item a table holds. Walking and orbit use that relationship for supported items, including small furniture. The item shares the table’s footing, and its height comes from the tabletop mesh. Try turning a dining table, then removing the display item. Its shadow should clear while the table stays put. The farmhouse in the developer yard copies these relationships into a temporary room.

Stardew supplies 2D placements. The mod supplies the physical dimensions. Custom furniture draws, animated layers and scenery painted directly into map tiles may need their own model or a background refresh.

On the standard farm, the outdoor tiles identify the shelf behind the northern rock face and separate adjacent side ledges. Other tilesets can use different conventions. Shapes approximate the depth of 2D art. Building faces outside the original game camera’s view appear as plain gray in orbit.

Left-drag a roof to inspect its shape. Scroll to zoom, Shift-drag to pan, and choose **Scenes → Reset camera** to reset the orbit.

Choose **Graphics → Inspection views → Normal** to inspect world-space normals from either view. Red encodes X, green encodes negative Y and blue encodes height direction Z. Horizontal ground is periwinkle and a vertical surface facing down the map is dark purple. The colours stay tied to the world when you rotate.

To check the detail in the developer yard, start in RGB inside the Cabin. Move the light across the back wall and floorboards. Press **Q** for the unlit artwork, then select **Normal** in Graphics. Select **RGB** to return to lighting. Compare the seams in the boards with the stonework outside and the red siding on the Big Barn. The mod derives these grooves from nearby pixels in the same sprite. They change how light falls across the surface. The solid mesh still determines cursor contact and cast shadows. Unpainted sides stay smooth.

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

In outdoor PBR views the sun casts shadows from each model’s triangles. At 6 AM and seasonal dusk, a vertical object on level ground casts a shadow four times its physical height. The morning sun lights building fronts through noon, casting shadows mostly toward the top of the screen. In the afternoon the sun moves behind the buildings and shadows turn toward the camera. Raised grass and sand both receive these shadows. The long evening shadows hold their direction as the direct light fades to dim, cool ambient light. Torches and the cursor lamp stay active. Look at a loose stone with the cursor well away from it at sunrise and again in the afternoon. The shadow changes sides and disappears when the stone is picked up. Cloud cover softens the contrast. Interiors use local lights.

World draws and geometry use private copies of the stock sheets with identified translucent ground marks removed. This covers loose items, craftables, fences, furniture, vegetation and buildings. Original view and menus retain the installed art. Unrecognized textures and opaque painted details are left intact.

The sun uses orthographic depth maps. Terrain, buildings and moving models share a 6×6 weighted shadow filter. The filter accounts for the slope of each receiving surface so low sun stays smooth on open ground. Auto samples the nearest in-game minute when a frame is prepared. The cursor uses one centered depth cube for each populated caster layer. Four GPU passes integrate the visible disk of the light at each receiver. The same solver supplies lighting to the surfaces that bounce light into the room. See [live area shadows](RENDERING.md#live-area-shadows) for the approximation and timing measurements.

Gameplay, Model Preview and the lit review cameras submit the same world geometry to the GPU compositor. Static and moving sunlight and cursor shadows cache separately. Camera movement alone preserves the maps. The private OpenGL context shares output textures with MonoGame and orders access with GPU fences. It retains vertex and index buffers and batches repeated placements. The fragment shader samples the depth maps and produces the lighting textures directly. The game still draws the original art. The CPU prepares the scene and visible surface attributes. See the [render pipeline audit](RENDERING.md) for measurements, remaining transfers and fallback behavior.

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

Try the Mountain lake, the Beach pier or the water in front of the first developer yard aisle in the lit view. Move the lamp past a swimming fish. Its shadow moves over the bed, and ripples and reflections pass over the fish. Orbit changes the viewing angle through the water. Original view retains the game artwork.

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

* Live effects run in solo locations. Rooms keep the lantern and torch lighting under neutral ambient light. Sun and weather are outdoors only. Split-screen and multiplayer are excluded. The inspector and live view capture at most 1536 × 1280 source pixels each. New sections can take a moment to build. Opening the inspector uses extra memory.
* Hidden faces, overhanging scenery and painted detail are estimates. Shoreline and cliff recognition depends on tile conventions, sprite colours and visible geometry. Directional shadows have a finite range. Custom art, irregular cliffs, occluded banks and submerged objects need further testing.
* Water samples the captured scenery and current visible actors. With a steady camera and lamp, only the water pixels need fresh wave samples between sky updates. PBR supplies the outdoor day and night tint in the lit view. Original retains the native lighting. Differences between snapshots and gameplay are possible. The preview cannot reconstruct every hidden surface or offscreen character.
* Standard farmer layers, character, animal and critter textures are sampled. Unusual texture names, mixed sheets and custom draw effects can be missed. Actor anchors are estimates. A fast pose change can lead the worker by a frame or more.
* At a new location the game draws normally while a worker builds the lighting scene. Lighting and focus fade in together over about a fifth of a second once the new view is covered. Capturing a large map can still cause a brief pause. Structural changes such as placing a multi-part machine, attaching a torch to a post or removing a mature tree can still trigger a new capture. The existing lighting stays active until the replacement is ready. Custom pickup art outside the standard 16 × 16 item format may lack a proxy. Revisit the location to refresh other edits, such as changing a tile in place.
* Capture relies on specific game and MonoGame internals. If the hooks are incompatible the mod logs an error and leaves the preview disabled.
* The mod keeps the snapshot local in memory. It has no network or save-writing features. Close the game and remove Mods/StardewPBR to uninstall.

## Development

Use the [shared task list](TODO.md) for claims, handoffs and verification across platforms.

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
