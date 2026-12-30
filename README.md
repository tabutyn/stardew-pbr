# Stardew Physically Based Rendering

Move a lantern over your own farm, watch shadows move behind the buildings and see how light glints off chest hardware. Zoom in to inspect individual pixels or switch between the generated surface maps.

## Try the preview

This experimental SMAPI mod adds live lighting and depth of field indoors and outdoors in single-player. A small pixel ring follows the surface under the mouse. Try moving up a tree from its roots into its leaves, then through a gap in the branches. The lantern targets a point 18 units along the surface normal. Its light spreads gently across the surrounding area. When you hand-pick fruit, the visible pickup briefly lights its surroundings in the fruit’s color.

The title screen and open game menus use their native sprites for surface normals, metalness, roughness and depth. Move the pointer to aim the menu light and focus the lens. In menus, **Q** compares the artwork and **C** cycles through the material channels. The occlusion map appears in world views. **F7** toggles the aperture. The renderer prepares the destination scene during save loading and door transitions so the first revealed world frame already has lighting.

1. Install SMAPI 4.5.2 for Stardew Valley 1.6.15.
2. Build the mod as described below or unpack the test ZIP. Put the StardewPBR folder in Mods. Check that StardewPBR.dll and manifest.json are directly inside that folder.
3. Launch through SMAPI and go outdoors on your farm. Allow a moment for surface maps and torch lighting to build. Move the mouse to aim the lantern while you walk and use tools. Held tools cast a shadow from the current swing pose.
4. Press **Q** to crossfade between **Original** and **Remastered** (lit RGB). Press it again during the transition to reverse the fade. Press **C** to cycle **RGB → Normal → Metal → Roughness → Ambient occlusion → RGB**. From any diagnostic view, **Q** goes to Original and another **Q** returns to RGB. From Original, **C** goes directly to Normal. While these shortcuts are active, use a left click for tools.
5. Left-drag a roof, sprite or cliff to enter model preview and orbit around that point. Click without dragging to use the selected item. Walk with **WASD**. The camera follows your farmer and keeps your pan, zoom and rotation. Drag sideways to turn, up or down to tilt, or drag a different surface to change the pivot. **Shift+left-drag** or middle-drag pans. Scroll to zoom and use **R** to reset the framing. In orbit, **M** switches between the untextured mesh and RGB. **Q** keeps the camera angle and shows the unlit textures. **Esc** returns to the lit game.
6. Press **F7** to toggle depth of field. Move the cursor from a nearby tree to the ground behind it. Focus follows the visible surface under the pointer, including the farmer when you point at them. The cursor and interface stay sharp. Depth of field stays on during pickups and menus. While a menu is open, the lantern and focus stay on the last world point so moving between buttons leaves the background steady. It pauses during inspection and when lighting is off.
7. Press **F8** to switch live lighting off or back on. Outdoors, press **F9** to inspect an interactive regional snapshot. Close it with Escape or F9 to resume playing.

### Launch Stardew PBR

The [desktop launchers](tools/launch/README.md) use the latest shared build.

| Shortcut | Opens |
| --- | --- |
| **Stardew PBR - Latest** | Modded Stardew at the title screen. |
| **Stardew PBR - Terrain Review** | The cliff editor on the offline save. It starts at the north cliff in Height Map by default, or at the [preferred map and view](tools/launch/README.md#terrain-review-start-view) for that profile. The clock stays fixed. Only the line editor hides trees, debris and placed objects. Orbit and normal play keep them visible and support tool clicks. Press **Page Down** or **Page Up** to [inspect seven stair landings in lit orbit](tools/launch/README.md#stair-review). |
| **Stardew PBR - Object Review** | The custom model review yard, starting at the first page of the current queue. |

### 3D controls

Select the **3D** tab immediately left of Exit in the game menu. Click a switch to toggle it, or select it with Up and Down and press Space. Left turns the selected switch off and Right turns it on. Scroll the page with the wheel, drag the scrollbar or use Page Up and Page Down. Moving through the controls with Up and Down also scrolls them into view.

| Control | Default | Effect |
| --- | --- | --- |
| Aperture camera | On | Focus follows the cursor. **F7** changes the same setting. |
| 3D geometry | On | Turn it off to project the native 2D world onto one level ground plane. Aperture can still focus on the row under the cursor. Turn it back on to use 3D lighting, model picking and the terrain editor. |
| Soft shadows | On | The cursor light uses 16 points on a circle with a radius of one source pixel. Off uses one centered light at full power. |
| Visible fish | On | Show fish and their underwater shadows in RGB, and inspect moving fish in Normal. |
| Time of day | Live | **Auto** sweeps from 6 AM to 2 AM and back in 24 seconds, repeating until you click **Stop** or drag the slider. The tick marks noon. Left and Right step ten minutes. Space starts or stops Auto. **Live** or Home restores normal lighting. |
| Ambient occlusion | 100% | Drag the slider or use Left and Right in 25% steps. 0% removes ambient contact shading. Try 250% for a stronger effect or 600% to inspect edges. Space or Enter on the slider restores 100%. |

In **gameplay and Object Review**, use **,** and **.** while walking or orbiting to move the sun through 6 AM, 9 AM, noon, 4 PM, 7:30 PM and 10 PM. Indoor previews also stop at 5 and 6 PM. Each change takes 1.15 seconds. Tap again to aim for the next stop, or hold **Shift** for quick ten-minute steps. Wrapping overnight skips the intervening day. Typing notes pauses these shortcuts.

The HUD clock and dial follow the lighting preview. Remastered lighting previews clear the storm tint and hide precipitation so you can compare the same sun angle even on a rainy day. **Live** restores the game clock and local weather in play and clear 9 AM in the review yard. Leaving the yard restores your previous preview. Lighting controls leave save time, schedules, weather and crops alone.

**Farmhouse at sunrise.** Stand inside the main farmhouse by the front door and preview 6 AM in clear weather. Select Sun with **Shift+V**. Compare Off and Strong with **V**. Light comes through the glass beside the front door even though the cutaway hides that wall. Follow the opening across the floor with **,** and **.**. The wall bars, furniture and player should interrupt the light. Late in the day the sun can enter through rear window furniture instead.

**Window study.** In a loaded single-player game or Object Review with 3D and GPU lighting active, press **Shift+F10** or run `pbr_review window`. The temporary reading room starts at 4 PM with three Basic Windows, a red Cottage Rug and the cursor lamp on. Press **K** to park the lamp for a clean sunlight comparison. In orbit, release the drag and move the pointer to aim at the visible surface. The lamp holds still while you rotate or pan. Press **F10** to return to the same place with your prior lighting preview.

While walking, press **N** to cycle through the reading room, fireside lounge, gallery, empty room and two sunrooms. At 5 PM, compare the sunrooms with the cursor parked. The second adds a bookcase in the path of the window light. In the lounge, try 10 PM with the cursor parked. Press **H** for the hearth, **L** for the lamp and **Y** to pick a TV channel. You can also right-click the fixtures. Move the cursor with **K** enabled during a broadcast. The gallery has a larger TV, a different lamp and objects on tables. **B** isolates the effect of the diffuse ceiling return by switching it off or back on. Give the indirect field time to settle between changes.

**Light in the air.** On the GPU, press **V** to cycle Off, Soft, Strong and Air only. This experiment starts off. Air only shows 2.5 times the Strong setting against black. **Shift+V** selects all sources, sun, cursor, or fixtures. You can also run `pbr_air only sun`, `pbr_air soft all`, or `pbr_air off`. The terrain editor keeps its own V key.

Try the edge of a tree canopy or the gap between two roofs at 6 PM. Select **Sun** and **Air only**. A dark patch shows where the mesh blocks the light along your view. Rotate down toward the eaves and watch the gaps move relative to the ground shadow. Switch to **Strong** for the same light over the painted scene, then **Soft** for a lighter touch. The outdoor air is densest near the ground and thins above the trees.

Inside the study, close the shutters with **J**. At night, select **Cursor** and move the lamp behind a chair, then select **Fixtures** and toggle the fire with **H**. These filters isolate the light in the air. The normal lighting on the furniture still comes from all the active sources. Direct, Send and Bounce remain separate. The indirect slider only changes the bounce. See [how the renderer samples light in air](RENDERING.md#light-in-air).

**Indirect light.** While walking in the study, drag the gold slider in the upper left. The same control is in the **3D** tab under **Time of day**. It runs from 0× to 12× in 0.25× steps. The tick at 1× marks normal strength. Use 0× to remove the bounce and 6× to make color transfer easier to see. This preview changes only Combined and Bounce. It does not change the light sources or feed energy back into the probes. Leaving the study restores the previous setting.

1. In lit RGB, press **.** twice, pausing at 5 and 6 PM. Follow the shape of the panes as sunlight moves off the rug. Return to 4 PM with **,**. While walking, use **J** to block or readmit the sun.
2. Press **I** once for **Direct**. Use **G** while walking to cycle red rug, green rug and bare boards. The rug changes color but the wall above it should stay the same.
3. Press **I** again for **Send**. The bright floor cells show the color entering the probes. Each cell covers four by four source pixels.
4. Press **I** for **Bounce**. Wait for the queue to reach zero after each swap. Check the baseboard below the windows for reflected color. Some room fill remains with the sun blocked.
5. Press **I** once more for **Combined**. With the slider at 6× and the cursor parked, alternate the rugs. Watch the baseboard, sofa, table and far end of the floor. Use **B** to compare how far the color travels.
6. Keep a colored rug in place. While walking, press **T** to try fabric, brushed metal and polished metal on the same pixels. At 4 PM the polished finish directs most of the reflection away from the back wall. In orbit, check how the highlight follows the viewing angle. The material change is local to the study.

At 10 PM, walk along a row of torches beside a painted wall. Look for the wall color spreading across the ground, and for a break in that color behind a solid obstacle. The nearest light changes first, then the surrounding light settles. A TV draws its light from the broadcast, and the Joja sign samples the painted panel.

- **Shift+F8** switches between the default 3D GPU probe volume and the previous projected cascades. Wait for each field to settle before comparing. Direct shadows update immediately.
- **Ctrl+F8** isolates reflected light at the selected indirect strength. In cascades mode, try moving the cursor lamp over a painted wall, then look at the color on the nearby floor. Press it again to return to combined lighting.
- The cursor lamp follows the mouse while choosing a TV channel or watching a broadcast. You can also use both lighting comparisons during the broadcast. Other menus keep the last world target.
- These comparisons last for the session. **F8** alone still toggles live lighting. See [GPU fixture lighting](RENDERING.md#gpu-fixture-lighting) for commands, measurements and limits.

Press **C** four times from RGB to see the ambient occlusion map in gameplay, Model Preview or F9 with the GPU compositor. White means fully open. Darker areas receive less ambient light. Press **C** again for RGB. The weight saves immediately. Direct sunlight, the cursor lamp and their cast shadows stay independent of this control. Turning off **3D geometry** disables the time preview, the ambient occlusion slider, **Soft shadows** and **Visible fish** until you restore geometry.

Lens and light sampling are fixed. With both 3D geometry and aperture off, the world stays in its original 2D view.

### Static 3D probe viewer

In a lit remastered world with Cascades enabled, frame the area you want to inspect. Stop the time sweep, hold still and press **Ctrl+Shift+F8**. A capture can pause the game briefly. The SMAPI log gives the exact path to a new HTML file in the profile’s `ProbeAtlases` folder. Open it in a recent browser. It works offline.

- Start on **Grid 0 / Layer 0 / Forward**. Each 8 × 8 tile is the entire north-facing image from one of 32 × 16 probes. Click a tile to inspect all six faces. Change height with **[** and **]**. Grid 3 has eight probes, each with 64 × 64 samples per face.
- Compare **Full ray** to **Merged cascades** at grid 0. Use **Absolute difference** to find missed light or light leaks. **Surface coverage** shows registered sprite paint in teal, reconstructed material in orange and open rays in dark blue. **Down** is useful above a sunlit floor. **Save PNG** exports exactly one tiled slice without the selection or grid lines.
- **Coverage** counts how many probe frusta reach each point before occlusion. Move the section through one layer or isolate a single face. Blue overlap between cameras is expected. Red marks an uncovered point in the selected set of frusta.
- **Clip boundaries** lets you drag to rotate a pair of adjacent probe cameras. Hover over a texel in the enlarged probe to follow the gold ray. Check the near plane against the purple parent plane.
- **Ground truth** compares merged light to an uninterrupted trace starting at this grid’s near clip. Check the visibility mismatch count, then use **Inspect largest error** to see where a different surface color was sampled. This also works on grids 1–3, where a full ray starting at zero can hit a nearer object outside the band.
- The command `pbr_probe_atlas` does the same thing. Use `pbr_probe_atlas 80 108 0` to repeat a capture at a fixed map X, Y and base height in physical source pixels. The detail capture covers a 128 × 64 × 32 pixel box, aligned to four-pixel steps. Its far clip is 32 pixels along each face axis. Choose the live capture to check gameplay distances.

For the exact **in-game grids**, run `pbr_probe_atlas live` in the SMAPI console with 3D cascades on. Start in **Merged cascades**. These are the GPU textures used to light the scene. Grid 0 has eight heights with 4 × 4 samples per face. Grid 3 has one height and 32 × 32 samples per face. The viewer also traces independent full rays at those positions for comparison. Time, exposure, camera and light placement matter. Hold them steady while capturing. See [how the renderer uses the pixels](RENDERING.md#live-3d-radiance-cascades).

### How the aperture works

Sixteen orthographic views form a ring with a 0.35° radius and converge at the focus plane. The cursor sets the target distance and the lens eases toward it in the world and in menus. The ring is rotated slightly so even a straight fence gets sixteen different offsets along each axis. The game draws and lights the world once. The GPU projects that frame through a shared depth mesh into sixteen smaller views and combines them. The full-resolution image stays sharp at the focus plane.

In crowded views, lighting and aperture share the current frame’s depth. The CPU can prepare lens geometry while shading the scene. Adjacent samples on the same side of focus can share a strip when the projected difference is less than a quarter of a game pixel. The limit is tighter near focus.

Each view resolves the closest surface before averaging. A small filter within each view softens repeated outlines on thin rails. When a view reveals a narrow strip behind a tree or roof, the renderer extends the neighbouring background colour into it. Very bright or distant edges can still show faint doubling.

For comparison tests, the renderer also accepts a 4×4 square grid with the same mean squared lens radius. Gameplay uses the ring.

### Terrain editor

Press **H** in the game view or model preview. The editor opens centered on your farmer in the normal game view. **Shift+left-drag** pans independently while the live farmer marker moves across the map. The wheel zooms, **Home** centers on the farmer and resets zoom, and **H** returns to orbit. **V** switches between Height Map and the terrain art with foreground trees, foliage and debris hidden. Your guide lines remain gold for crests, cyan for bases and pink for side and back edges.

**M Sprites** toggles the map sprites over Height Map. Ground is gray, bases are cyan, walls and edges are purple, and crests are yellow. Hover to see the tile ID, sheet, layer and elevation. Turn sprites off for plain elevation shading from black (lowest) to white (highest).

Each area captures a read-only copy of its terrain sprites, including stacks outside the current camera view. The level solver and 3D cliff models read the same tile identities as the overlay. The editor shows the opaque pixels of recognized wall pieces. Unrecognized ground stays gray. **The Standard Farm, Backwoods, Town and Cindersap Forest use the shared sprite assembly.** In those areas, Crest, Base, Edge, stair lines and pins remain editable annotations. They do not change geometry or lighting. Other locations still use saved corrections.

The following controls edit the drawing. Height changes from drawing apply only on maps that still use the earlier solver.

- With **2 Cliff**, use **T** for Crest, **E** for Edge, or **B** for Base. Redraw a section with its tool to replace nearby ink. A redraw across a connected corner carries the adjoining endpoint with it. With Crest selected, right-click to sample the elevation or use **[** and **]** to adjust the height of a new crest. Draw across a gap and onto both sides to join them. End an Edge at a Crest or Base, or bring a Base to the tip of a Crest. A white dot with a dark border marks each connection in both views. Start erasing on an Edge connection dot to detach the Edge and keep the Crest or Base intact. Strokes snap to nearby cliff pixels. Edge strokes use horizontal and vertical pixel steps, including around sloped rock. Hold **Alt** (Option on Mac) when starting to trace manually. Connect both ends of a Base to the same Crest, directly or through Edges, to define a complete wall. Parallel runs keep the shelf level, an Edge sets the descent to the ground, and a shared Crest and Base tip tapers the rise to zero. A Crest and Base with matching left and right endpoints also define a wall before you draw the sides. To frame a doorway, draw an Edge up from the Base, over the opening and down to the Base again under a continuous Crest. The two feet can land on separate Base sections. The floor stays level inside the frame. Other partial outlines and areas with explicit height pins keep the existing height fitting.
- **Height Map** recalculates in the background as you drag. The shading can trail the line briefly. Release to save the stroke and switch to 3D to inspect the resulting surface.
- **3 Erase:** Drag the dotted circle over a guide or pin. The brush removes the guide sections it touches, including fitted joins. **Z** undoes the stroke.
- **4 Stairs** selects landing labels. Press **T** and drag across the top of the steps for a green line. Press **B** and drag across the base for a coral line. Hold **Alt** to disable snapping. Redraw over a label to replace it, start **3 Erase** on a label to remove it without cutting a cliff, or use **Z** to undo. A snapped landing extends or trims each end to meet a crossing cliff line within ten source pixels. On the Backwoods map the timber sprites determine the slope. Both stair labels save with the map for review.

**Backwoods** is directly north of the Standard Farm. Leave the editor with **Esc**, walk north through the exit, and press **H** on the trail. The starting map has five connected cliff faces, the tunnel return, a partial rim at the southern border and labels across both ends of the wooden stairs. The northwest plateau is high, the trail and both stair shoulders share the middle level, and the road and the farm entrance are low. The southern staircase follows the three columns of treads down to the exit. **V** switches between art and heights. Existing drawings take priority.

**Cindersap Forest** is directly south of the Standard Farm. The initial drawing connects 26 rock faces and labels the steps near the Wizard’s Tower and the sewer. It keeps separate cliff outlines above and below the river. The editor fits the entire Forest in one view. Use the mouse wheel to zoom and **V** to switch between terrain art and heights. The Forest has five levels spaced one full Farm cliff apart. The north clearing, southern paths, river islands, bridge decks and southeast clearing share level 3. The two higher terraces rise above this walking surface. The southern bluffs descend to level 1, with the sewer landing and river gap on level 2. Each shoreline keeps its depth relative to the adjoining land. Stair marks and cliff outlines remain available for comparison.

On a fresh **Standard Farm Terrain Review**, six rock faces start with editable gold Crests, cyan Bases and pink Edges. The long returns show the Crest where the foot is hidden. The path between the north cliffs stays at Base height all the way to the map boundary. Draw a Base up to the side of a continuous Crest to join it with one dot. In the northwest, the strip beside the cave stays level with the ground above the cave. The Crest across the back of the next shelf marks a sharp step. On the Standard Farm and Backwoods, matched stone courses set the spacing of the terraces. A full course rises 54 height-map units, putting the lower, middle and upper ground at 0, 54 and 108. Existing drawings, including intentionally cleared drawings, take priority on reload.

Locations with a bundled survey open with editable native Cliff, Base and Edge guides on a fresh map model. Existing map files take precedence. On maps still using the earlier solver, redrawing a surveyed Crest or Base saves a terrain correction. Where a guide matches a registered cliff, the stone model supplies the lip, foot and surface used by lighting and shadows. Unmatched closed faces on those maps can still form new terrain.

On maps with editable heights, the renderer blends the surrounding ground into the existing map. A vertical join inside the edited terrain requires a cliff stroke. The editor saves cliff lines and stair labels to a terrain model file keyed by map asset, along with any existing height pins. The same map layout shares its corrections across saves, while alternate farm layouts and individual building instances have separate files. Every scene rebuild reloads those files. Edits affect the reconstructed geometry, lighting and foot support. Stardew's movement and collision rules still come from its map. Bridges, water and explicit map heights are protected.

When `NotesFile` is an absolute path, the editor uses the `terrain-edits` directory beside it. This includes the Windows **Stardew PBR - Latest** shortcut, which points at the checkout. Commit the map JSON files there to share corrections. Other installations default to `StardewPBR/terrain-edits` under Stardew's application data. Set `TerrainEditsDirectory` in the mod's config to use a different directory. An absolute path uses that directory directly and a relative path resolves under the same StardewPBR application data folder.

On first load, legacy edits for the active save and location are imported if that map has no shared model yet. This also checks earlier builds made by the Windows shortcut. Separate strokes merge with changes saved while the editor was open. If two edits change the same height pin, reopen the editor before retrying.

### World notes

In model preview, point at a surface and press **Z** to add a note. On bare ground, the title starts with the native sprite number. The note stores the tile layer and sheet too. This also works while walking in Object Review. Point at a marker and press **Z** to edit it. Gold markers are open and green markers are fixed. The larger description field wraps automatically and scrolls for longer notes. Enter adds a line, Ctrl+Enter saves, and Escape cancels. Hold **Backspace** to repeat deletion. **Option+Backspace** on Mac and **Ctrl+Backspace** on Windows or Linux delete the previous word. Use **Mark fixed** or **Reopen** to change status, or **Delete** to remove a note. Fixed notes retain their original comment and location for review. **Shift+left-drag** or middle-drag pans the view. Left-drag to rotate.

Notes are stored as JSON with the save ID, map name and world-space X, Y and Z in source pixels. Z is height. The default `world-notes.json` lives in the installed StardewPBR folder. To share notes with a source checkout, set `NotesFile` in the mod's `config.json` to the absolute path of the checkout's `world-notes.json`. Commit that file with the fixes. Commit [`world-note-deletions.json`](world-note-deletions.json) with deletions so older copies of notes stay hidden. Agents record the resolution and source commit on each fixed note. The viewer reloads the file when opening an editor.

### Walkable proxy review yard

Press **F10** from a loaded single-player save to open the sprite review queue. Loose pickups awaiting review come first, starting with stone, wood, coal, sap and fiber. They hover three source pixels above their landing surface and cast shadows from the same moving meshes used during play. Trees, mine nodes and planted crops remain rooted. The rest of the queue shows revised geometry, models ready for a first review, models that need work, and approved models. First reviews start with farm debris, trees, fences, early equipment and crops. After up to three of these pages, pending Forest and Farm banks, hillside steps, and Farm, Backwoods and Forest cliff tours appear together. On a native cliff tour use **J** for another stop or **[** and **]** to change pages. The order refreshes when the queue opens so stations stay in place during a review. Walk along the aisle in front of the models or use **[** and **]** to move between pages. Press **[** on the first page to reach the last page, where approved models appear. Press **]** on the last page to return to the first. Use `pbr_review queue` to refresh from the first page, or `pbr_review 3` to open a fixed reference section. **F10** returns to where you entered. Use the **Stardew PBR - Object Review** shortcut to open the queue directly. **F7** toggles aperture.

Outdoor review pages default to clear 9 a.m. sunlight, so you can compare shadows across visits. Indoor pages keep their room lighting and admit sunlight through supported window furniture. Your save’s clock and weather stay intact.

Loose items such as coal, copper ore, copper bars and harvested parsnips use the same model in Object Review, on the ground and in the farmer’s hands. The game controls drop size, bounce and pose. An ore node or a growing parsnip has its own model until it yields an item. Inventory and toolbar icons stay in 2D.

Press **T** in Object Review or enter `pbr_review town` to walk a copy of Pelican Town. Its 70 stops include houses, shops, vehicles, bridges, benches, playground equipment and smaller street fixtures. Use **J** and **Shift+J** to visit the next and previous stops. **Z** opens a note at the indicated point. Press **Enter** to save it. **P** approves the model under the pointer or removes its approval. Repeated trees and street fixtures share a model approval, while each note stays at the exact place you marked. The route uses the base Town map with seasonal artwork and no working doors or events. **[** and **]** move to adjacent review pages.

Press **Shift+L** while walking in Object Review for the [water review checklist and map tour](tools/water-audit/REVIEW.md). Start at Town’s southwest bend. Use **[** and **]** to change maps, **J** and **Shift+J** to change stops. The first **]** takes you to the Standard Farm east pond. Use `pbr_review water 2` in the SMAPI console to jump to that map directly. **Shift+L** returns to the queue.

To inspect the [underwater terrain](tools/water-audit/README.md), start at the river in front of the review yard. While walking, **Shift+K** jumps to the south pond on a copy of the Standard Farm. Left-drag into model preview and press **U** to cycle through normal, transparent and hidden water. Transparent water retains surface picks and swimming fish. Hidden water exposes the floor for direct inspection and picking. Use **M** for the bare mesh or **H** then **V** for normalized elevation. **Q** still shows the original art. Press **Esc** to leave orbit and **L** to return from the Farm copy to the queue.

Press **K** in the yard to switch between **Shoreline** and the full queue, or enter `pbr_review shoreline` in the SMAPI console. The Forest set puts seasonal grass right against the water. Farm and Mountain each use their own narrow soil edge with grass beyond it. Compare the same bends in both sets, then visit the river mouth to see the dedicated grass-to-soil transitions. Press **Q** once from RGB to check the original sprites in place. Walk around the banks or drag to orbit, then press **Esc** to return before changing pages with **[** and **]**. Hover over a bank to see its frame and review status. **P** approves that frame across all its copies. **Z** leaves a marker on the exact join you chose. Whole assemblies move together in the queue based on the highest priority frame in the set.

Press **L** from Town or another mapped location to open its walkable **Cliffs** copy near your current tile. This also works from Height Map after releasing the stroke and accepting or cancelling any automatic preview. From Object Review, **L** opens the full Cliffs tour. You can also enter `pbr_review cliffs` in the SMAPI console.

Use **[** and **]** to change areas in map order, including from model preview. A page change puts the farmer back in walking view. In Height Map the brackets still change the brush height. **J** and **Shift+J** visit formations on the current page, and **F10** returns to where you entered. Walk the native paths, drag to see the geometry from the side, or press **Q** for **Original** to compare the same arrangement with its painted layout. **Z** adds a note at the join you clicked, and **P** approves that frame across its other uses.

The 135 stops cover 39 original layouts, with two extra views for alternate wave frames and two cutaways. The copies preserve the original tiles, collision and walkways. They load without live enemies, NPCs, pickups or gameplay warps, and tool and action buttons are disabled there. The Forest cutaway hides the foreground above Buildings. The Beach Farm cutaway exposes the second ground layer. See the [cliff and base audit](tools/cliff-audit/README.md) to find a particular frame.

In the native Hill-top stair arrangement, the first board reaches 80% of the rise and the full boards climb at about 45°. Each tread is level across the stair opening. Both grass shoulders stay at full height, with sharp drops beside the stairs and at the back. The shallow dip opens into the meadow to the north. At either end of a demonstration cliff the lower meadow continues under the shelf and the ends stay open.

In the review yard, right-click a Campfire to light it or put it out from across the channel. Press **Z** over it to leave a note. The cookout version keeps its cooking menu in regular gameplay.

Point at a model and press **P** to approve the displayed geometry revision. Press **P** again to remove that approval, even if there is now open feedback. Press **Z** over a model to leave feedback or over a marker to edit it. Both controls work in the yard and in model preview. Use the game’s action key or right-click in the game view to interact with an exhibit. Open feedback moves the model to Needs work. Resolution brings it back for review. Notes keep the model ID, revision, and model-relative X, Y, and Z so they follow the model when its station moves.

[`sprite-inventory.json`](sprite-inventory.json) starts with the installed game's object, craftable, and furniture registries plus the yard's buildings, crops, vegetation, and fences. A record with a `geometryRevision` is ready to review unless it has open feedback. `reviewedRevision` and `reviewedUtc` record an explicit approval. The inventory includes registered items whose stock type cannot be placed in the yard.

Move the pointer across visible water to push out a wake. The crests and troughs tilt the light, refract fish and bend the reflected image as they pass. Reflected sprites stay sharp at the bank and soften over the first tile of water. In still water the farmer’s reflection retains at least 90% of each original pixel even offshore. Fish become clearer as they rise and fade gradually as they dive. Their depth has no effect on reflection strength. In orbit, both RGB and Mesh show the moving water geometry. Banks stay anchored. Original and material views keep the water flat. Fishing retains the game’s own water effects.

### Shared outdoor terrain assembly

The Standard Farm, Backwoods, Town, Cindersap Forest and their walkthroughs read the full tile grid before selecting a camera window. The normalized tilesheet family and frame number select a reusable mesh. Seasonal paints, layer, map position and elevation do not change that mesh. Different sheets can reuse the same numeric ID. Flat ground tiles share a plane. Run `pbr_terrain_inventory` in the SMAPI console in these areas to list placements by sheet, ID, layer and use. Unassigned structural pieces produce a warning.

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

Cliffs entries identify frames by sheet family and tile number. Seasonal paints share one review ID. Outside the Town assembly, the game and yard match the full stack of crest, wall and base tiles before fitting a profile. They reuse the profile within the capture and fit its edges to the local landing heights. The grass stays level up to the painted rim. A narrow line of raised turf follows the blades. On ordinary outdoor courses, one slope of about 80° runs from crest to base. Local contrast shapes rounded stones from the rim to the foot. The base follows connected rock around notches, and loose stones rise separately from the floor. The front continues to the turn, where the narrow side uses extra vertices to keep the rock detail. Adjacent cells share vertices. The same fit follows the painted stair opening in gameplay and review. The yellow rim casts into the shallow upper landing. Shorter native flights meet their own first board, and staggered bases can end on different rows. Maps with measured landing heights keep those heights. Standard Farm and Backwoods use the same stone profiles in play and Terrain Review. The drawn outlines guide the adjoining flats, so changing the fill leaves the fitted rim, stone and rubble together. Incomplete stacks and unfamiliar sheets keep their existing terrain handling.

Shoreline entries identify the tilesheet and stationary frame. The nine `shoreJoin` values describe a map example in reading order. A dash marks land, a dot marks water without a bank sprite, and a frame number uses the same sheet unless prefixed by another sheet name. The mod fits the shoreline to the water neighbours on the current map. The yard keeps multi-tile turns and widening banks together. Where a tile has several alternatives, `shoreWidths` gives the number of dry pixels on the north, east, south and west edges in that order. The yard matches those widths across seams while keeping at least two copies of each variant available for review. This changes the assembly in Original and model preview without modifying the sprites. Where a sheet has no inner corner overlay, open water shows through between the adjoining banks. Beach and Island use seasonal beach sand and island sand respectively, including the walkways around the water. Beach keeps the pier trim on wood. In these two sets and in Marsh and Swamp, the review water is one source pixel below the surface. The other sets retain the eight-pixel drop. Each bank follows the stationary tile’s clear pixels, foam and material colors. Where a front bank has fewer painted rows than the drop, the vertical face starts inland just far enough to keep the water level and the mesh continuous. Seasons and foam animation share the same review ID.

With an absolute `NotesFile`, the mod saves approvals to `sprite-inventory.json` beside the shared notes. Set `SpriteInventoryFile` to override that path. The queue uses the geometry revisions packaged with the running build. Standalone installations keep approval decisions in their installed mod folder. The SMAPI log reports the inventory path and approval counts when the review queue opens. Pressing **P** saves locally. The other machines receive the decision once it reaches shared `main` and they launch the updated build.

To bring decisions from a separate inventory into a current checkout, run the following from its root. Replace the first path with the inventory from the reviewing machine.

```sh
dotnet run --project tests/Tests.csproj -c Release -- --merge-approvals /path/to/saved/sprite-inventory.json sprite-inventory.json
```

The command copies the latest dated decisions for matching IDs and keeps the destination geometry. A previous revision stays in the review queue. Removing an approval records `revokedUtc` so an older approval cannot restore it. Check the inventory diff and commit the decisions with the review handoff. Resolving a comment leaves approval to the reviewer.

Each fixed yard section has a stable map asset and its own terrain-model JSON. Press **H** to author its ground in the elevation editor. The same section reloads those corrections when it is rebuilt or opened from a different save.

The review channel has a shallow basin with continuous banks and a level water surface. The game angle keeps the native bank art. Rotated views wrap the stone and sand across the shared slopes.

Use the front door of an enterable exhibit to open its interior. Inside, left-drag to orbit and press **Z** over a surface to leave a note. Walk through the entrance again or press **F10** to return to the same aisle. Interior notes stay on that building's room when stations move. Press **J** while walking in the yard or inside a building to visit the next interior with open notes. The label gives its exact variant and count. Big Barn and Deluxe Barn have different layouts and keep separate markers.

The first four fixed sections bring common farm fixtures, machines, crops, trees and furniture to the entrance. The rest of the catalog follows by category. The Fish Pond is the first exhibit, and every model has one station. Review map-specific scenery and live characters in their original locations by left-dragging to enter model preview.

### Outdoor inspector controls

These controls apply to the separate **F9** outdoor inspector.

| Input | Action |
| --- | --- |
| Mouse | Move the lantern |
| Left click | Pin or release the light in the game projection |
| Left drag in 9 or 0 | Rotate and tilt around the surface where you started dragging |
| Wheel or + / − | Zoom around the cursor, up to 32× |
| Shift+left-drag or right drag | Pan |
| Home | Fit the captured region |
| Q | Switch between Original and Remastered RGB |
| C | Cycle RGB, Normal, Metal, Roughness and Ambient occlusion |
| 1 / 2 | Lit scene / original artwork |
| 3 / 4 | Normalized grayscale height / detailed lighting normals including the texture relief |
| 5 / 6 | Metalness / roughness |
| 7 / 8 | Shadows / reflected light |
| P | Toggle the 45° proxy comparison and original art at the same zoom |
| 9 / 0 | Color geometry / surface normals including sprite detail |
| Arrow keys in 9 or 0 | Orbit left or right in 15° steps, tilt up or down in 10° steps |
| R | Return from orbit to the game's projection |
| T / N / S / B | Toggle farm torches, normal map detail, shadows or metal reflections |
| Escape or F9 | Return to the game |

### Checking the shapes

Turn the camera to see the ground behind cutouts, angled rock faces, walls and roofs. In a rotated color view, each exposed surface gets light from the sky, sun, lantern and nearby torches at its own position. Shadows fall across newly revealed surfaces. The lantern stays where it was when you began rotating. Normal view shows the directions the lighting uses, including texture detail on building fronts and roofs, indoor walls and floors.

The mod reads the location’s placed objects and map layers before checking which sprite is visible. Stones and standard big craftables retain their own sprite data even behind a tree. Connected posts, rails and gates have depth in both directions, so light can pass between rails. Common single-sprite processors such as kegs, furnaces, preserves jars and cheese presses use the game's placement and current sprite frame. Adding, replacing or removing one updates its tile before the next draw. The underlying ground stays in place. A ready machine has an opaque output bubble with its product on a separate plane just in front. These indicators cast no shadows.

In barns, coops, sheds, farmhouses and the Slime Hutch, the painted rear wall sets the height of the whole perimeter. The rim follows the front and side trim around corners and recessed doors. The dotted guide and its diamond stay within one lamp height of the cursor, even when the pointer passes beyond the room. In Object Review, enter a building and rotate the model to check the wall tops and the barn stall divider.

For player-placed furniture, the game supplies the tile, footprint, facing and active frame. Wall hangings use the wallpaper region at their mounting tile. Their backs meet the wall even when a frame is partly transparent or a sconce projects into the room. Floor furniture uses the base of its placement rectangle for elevation. Rugs stay flat.

Stardew records which item a table holds. The live view and **F9** use that relationship for supported items, including small furniture. The item shares the table’s footing, and its height comes from the tabletop mesh. Try turning a dining table, then removing the display item. Its shadow should clear while the table stays put. The farmhouse in Object Review copies these relationships into a temporary room.

Stardew supplies 2D placements. The mod supplies the physical dimensions. Custom furniture draws, animated layers and scenery painted directly into map tiles may need their own model or a background refresh.

On the standard farm, the outdoor tiles identify the shelf behind the northern rock face and separate adjacent side ledges. Other tilesets can use different conventions. Shapes approximate the depth of 2D art. Building faces outside the original game camera’s view appear as plain gray in orbit.

Press **F9**, then **9**. Hover over a building to read the shape, height and surface normal at the pointer. Use the wheel to zoom in. Left-drag on the roof, then release and drag on a different wall to change the pivot. Right-drag to pan. **Home** fits the captured region at the current angle. For exact steps from the original view, press the right arrow three times for an angled view or six times to see the farm from the side. At 90°, the upright tree silhouettes disappear edge-on while the buildings, chests and machines retain their depth. In orbit the mouse controls inspection only. Press **R** to return to the contact ring.

Press **0** to inspect world-space normals from either view. Red encodes X, green encodes negative Y and blue encodes height direction Z. Horizontal ground is periwinkle and a vertical surface facing down the map is dark purple. The colours stay tied to the world when you rotate.

To check the detail in the object reviewer, start in RGB inside the Cabin. Move the light across the back wall and floorboards. Press **Q** for the unlit artwork, then **C** for **Normal**. In orbit, **0** jumps to Normal and **9** returns to RGB. Compare the seams in the boards with the stonework outside and the red siding on the Big Barn. The mod derives these grooves from nearby pixels in the same sprite. They change how light falls across the surface. The solid mesh still determines cursor contact and cast shadows. Unpainted sides stay smooth.

On the outdoor tilesheet, dirt is the local ground level. Light grass rises two source pixels above it and dark grass rises four. A narrow bevel follows the painted borders, including grass laid over another tile. The same borders stay in place through season and lighting changes. Rotate the preview near a path to check the transitions.

Outside, compare grass, dirt and beach sand in **Normal**. The mod takes the pattern from the terrain sprites and adds fine, world-anchored grain to sparse surfaces. Tall grass follows the highlights on each blade, including mirrored patches. Wood and paving follow their painted joints. Move the light across the ground in RGB or rotate the preview to check the texture. **Original** keeps the game art unchanged.

In orbit, turn the camera down to a low angle and sweep the pointer across the river. In Mesh, watch the crest rise above the water and the trough drop below it. In RGB, follow the reflection as the smaller return wave passes. Holding still produces expanding rings. Dry land breaks the stroke, and the wake fades when you move away.

Trees have a normal map derived from their silhouettes and painted details. The trunk rounds out across its width. The canopy curves around clusters of leaves at several scales. The map changes how the tree catches light, while its shadow and the lantern contact stay on the upright silhouette.

On the Hill-top Farm, look down on the bridge stairs to see the opening widen and narrow with the rock edges. Tilt the camera towards the ground to see where the front of each rock ends and the slope meets it. The incline begins on the first painted tread and ends at the bottom of the last one.

At a bridge, light can pass under the boards and through gaps in the wood. The planks have a one-pixel underside. Sunlight and the mouse lantern cast shadows on the river below. The water continues under the deck when you rotate the view.

For a closer look at cliffs, left-drag the rim to open model preview and press **M** to see the untextured mesh. The renderer samples each source column of recognized outdoor rock stacks before foliage covers it. Only grass connected to the crest can raise the rim. Isolated weeds remain painted on the wall. The rim drops vertically, then short bevels blend the outline into a shared flat face. The two side outlines follow the exposed pixels independently. Horizontal cuts follow the sides of the stair opening. At the Hill-top bridge, inspect the left cliff from above and from the front. The grass edge and the foot of the diagonal follow separate pixel outlines, while its middle stays on the slanted wall. Open ends reveal the path below. The unlit rock pixels supply a normal map for broad highlights and fine cracks, so a painted crack changes the light without displacing a wall or the cursor. Unrecognized stacks and explicit height overrides retain the existing terrain fit.

In Town, move the light across the street to check how the cobbles and curbs rise above the mortar. These surfaces follow the map tiles in both normal play and Object Review. On trees, check the trunk from the side as well as the front. The trunk centers over the root tips where they meet the ground.

Fallen twigs follow the ground and rise along the thicker parts of the branch. Bushes and clumps of weeds have rounded fronts and backs. Their silhouettes preserve openings between stems and leaves. Hidden depth is estimated from the sprite, so a side view is an approximation. The models affect lighting and inspection only.

On the standard farm, the western cliff bends at 45 degrees. Move the lantern from the grass down the angled rock to the dirt. The contact ring follows the face and the light moves outward along its normal. You can inspect the same continuous slope in the rotating geometry view.

## How it works

The mod asks the game to render a map at one pixel per source texel. It records the sprite draws and reads the color buffer, with an in-memory PNG fallback. Alpha coverage and draw order identify the visible sprite at each pixel. A per-surface estimator combines that silhouette, the sprite category and local colour gradients to infer height, normals, metalness and roughness.

The calibrated orthographic art camera looks down at 30°. Physical elevation is scaled by the tangent of 30° to retain the game projection (X, Y − Z) in sprite coordinates. Press **F9**, then **P**. Cyan marks edges and changes of slope. Gold shows visible art missed by the model. Pink shows geometry spilling onto exposed ground. Foreground objects hide occluded areas. Press **P** again for the unchanged art. Use **9** and drag to inspect the volume from another direction.

Building shapes follow roof ridges, porches and wall corners measured in the native sprite view. Flat details such as painted shutters and barn braces stay on the wall. Rotate around the farm to see the open chicken pen, the mill sails attached to the hub and the exposed foundation of the greenhouse before repair. Inside the greenhouse, the native window bays, timber rim and angled front corners define the walls. The entry stays open between the jambs.

Look down the right side of the barn to check the two low stacks. From a side view the well ridge should line up with the center of the stone ring. In the lit view the mill casts from a flat stone base with clipped corners. Completed buildings with a recognized PBR model use the generated caster during live lighting. Turning off live lighting restores the game’s contact shadows.

Placeables include arched chests, tapered drums, inclined solar panels and irregular decorations measured at eight heights. The common scene assembles terrain patches once per captured landscape, shares indexed physical meshes between placements and attaches moving sprites to their posed models. In orbit, **M** shows the untextured physical caster. The native art pass retains the painted silhouettes. Custom artwork can still require a first-use fit.

In outdoor PBR views the sun casts shadows from each model’s triangles. At 6 AM and seasonal dusk, a vertical object on level ground casts a shadow four times its physical height. The morning sun lights building fronts through noon, casting shadows mostly toward the top of the screen. In the afternoon the sun moves behind the buildings and shadows turn toward the camera. Raised grass and sand both receive these shadows. The long evening shadows hold their direction as the direct light fades to dim, cool ambient light. Torches and the cursor lamp stay active. Look at a loose stone with the cursor well away from it at sunrise and again in the afternoon. The shadow changes sides and disappears when the stone is picked up. Cloud cover softens the contrast. Interiors use local lights.

World draws and geometry use private copies of the stock sheets with identified translucent ground marks removed. This covers loose items, craftables, fences, furniture, vegetation and buildings. Original view and menus retain the installed art. Unrecognized textures and opaque painted details are left intact.

The sun uses orthographic depth maps. Terrain, buildings and moving models share a 6×6 weighted shadow filter. The filter accounts for the slope of each receiving surface so low sun stays smooth on open ground. Auto samples the nearest in-game minute when a frame is prepared. Each cursor emitter uses six perspective faces packed in a depth atlas. Soft shadows place the emitters on a regular hexadecagon in the horizontal world plane. Each point supplies 1/16 of the total power. Each point has its own visibility, distance, angle and highlight. Partial coverage produces soft shadow edges.

Gameplay, Model Preview and the lit review cameras submit the same world geometry to the GPU compositor. Static and moving sunlight and cursor shadows cache separately. Camera movement alone preserves the maps. The private OpenGL context shares output textures with MonoGame and orders access with GPU fences. It retains vertex and index buffers and batches repeated placements. The fragment shader samples the depth maps and produces the lighting textures directly. The game still draws the original art. The CPU prepares the scene and visible surface attributes. See the [render pipeline audit](RENDERING.md) for measurements, remaining transfers and fallback behavior.

Run `dotnet run --project tests/Tests.csproj -c Release -- --gpu-check` in a graphics session to check native instancing, cache invalidation, depth and cutout coverage. On Windows or Linux set `PBR_SDL_DIRECTORY` to the folder containing the game's SDL2 library if the standalone check cannot locate SDL2. The check fails on fallback or a recognized software GL renderer. The ordinary tests run the CPU reference without opening a window.

The Release tests cover 69 craftable objects at their measured sprite sizes. Each case checks the selected model, compares its 45° projection with picking, and checks the shadow footprint. These checks run without the game. Use **F9** then **P** in a save with placed items to check the fit against their actual textures.

The cursor sets a hidden lantern target. The lantern eases toward it and slides along reconstructed obstacles as a small sphere. The gold marker shows the position used by the light field. The selector follows the visible surface and bends along the sprite’s outline, including indoors. The moving light produces roughness-dependent specular highlights. The software bounce diagnostic remains available in F9.

Chop a tree and wait for the crown to fall. The lighting refreshes for the stump even when the tree stays in the same map tile. Flying leaves, item drops and temporary animations remain visible in play and stay out of the static shadow and reflection maps.

Trees and decorations keep their sprite outlines. Characters and equipped tools cast shadows from separate moving volumes. The watering can follows the current sprite, with a rounded tank and a narrow spout. When Stardew hides a rear-facing axe, hoe or pickaxe at impact, the mod uses its active tool frame and target to place the head at ground level and the grip in the farmer’s hand. Grass and crops keep their openings in the geometry and cast from shallow volumes. During live lighting the original flat shadows under mature wild trees are suppressed. F8 restores them when lighting is off. Native grass uses the game’s blade positions, sprite frames and flips. Cutting, grazing and adding tufts update just the grass layer. Geometry stays still while the art sways. Custom grass with an unsupported draw method falls back to the map capture. The horizontal axis stays fixed as the light moves. Place the lantern level with the roots for a thin shadow, then move above or below them to see the branches. The stump and crown share a tile anchor.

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

Try the Mountain lake, the Beach pier or the water in front of the first Object Review aisle in the lit view. Move the lamp past a swimming fish. Its shadow moves over the bed, and ripples and reflections pass over the fish. Orbit changes the viewing angle through the water. Original view retains the game artwork.

From RGB, press **C** once to see **Normal**, or press **0** in orbit. The colors on a swimming fish show the surface directions used by the sun and lantern. These follow the body and fins as they bend and turn. Metal and Roughness show the scales, which catch small highlights from the sun and cursor lamp. The cursor stays on the water surface. Switch back to RGB to inspect the shadow on the bed.

PBR reads Stardew’s location and fish data, including fishing areas, local season, conditions, hours and weather. It uses the game’s aquarium art at runtime. Fish swim mostly left and right, keeping their broad side toward the surface. They mirror horizontally at each turn so their fins stay upright. The game camera shows each painted texel at its original scale while the tail flexes. Fish rise over sloping banks and can dive farther into a wide pond. Their fins and bodies cast shadows from the sun and lantern onto the actual bed triangles. The bottom and each fish fade according to their own depth below the local surface.

The schools are decorative. They use supported swimming species with direct item IDs and enough open water to turn. Catch rolls, inventories and saves are unaffected. The review channel uses the Mountain pool and shore reviews use the Beach pool. During a cast, PBR leaves the native line and bobber clear.

Use **3D → Visible fish** to turn the school on or off. Until the first switch is saved, PBR honors the earlier `UnderwaterFish` preference in `config.json`. PBR yields to Visible Fish if SMAPI loads that mod. No separate download is required.

### Water and elevation preview

Walk north from the Hill-top Farm bridge through the stairs. The 3D viewer uses a 30° camera and a square ground grid. It scales vertical heights to about 58% of the old 45° reconstruction while keeping the original sprite positions. Turn the preview sideways to see the physical proportions without the front camera’s vertical stretch. Detected front stairs rise at about 45° across the painted treads. The Hill-top flight spans 71 painted rows, with about 25 units of rise and 28 of horizontal travel. A short upper approach connects it to the terrace and the lower landing stays level. The renderer recognizes native stair art and its adjoining cliff ends. Rear and custom stairs keep their existing profiles. Movement and collision still follow the game map.

Inspect the diagonals on either side of the stairs north of the Hill-top Farm bridge. Their two halves should meet without a step, and the lamp should point outward on each side. At the north end of the bridge, sweep the lamp down from the soil over the lip to the river. Compare the two sides of the bridge and the gaps between planks. **C** cycles to normals and **F9** freezes the scene with its local sky and wave phase. In the inspector, press 9 and drag to view the height difference from the side.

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
* Standard farmer layers, character, animal and critter textures are sampled. Unusual texture names, mixed sheets and custom draw effects can be missed. Actor anchors are estimates. A fast pose change can lead the worker by a frame or more. The F9 snapshot freezes the pose at capture time.
* At a new location the game draws normally while a worker builds the lighting scene. Lighting and focus fade in together over about a fifth of a second once the new view is covered. Capturing a large map can still cause a brief pause. Structural changes such as placing a multi-part machine, attaching a torch to a post or removing a mature tree can still trigger a new capture. The existing lighting stays active until the replacement is ready. Custom pickup art outside the standard 16 × 16 item format may lack a proxy. Toggle F8 twice to refresh other edits, such as changing a tile in place.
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
