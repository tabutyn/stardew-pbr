# Sprite Atlas

For the installed app, see [iPad editing, offline rebuilds and Cloudflare sync](ipad/README.md). For desktop development, run in this directory with an installed game and .NET 8. Native captures, generated HTML and extracted artwork stay local.

1. In maps run `dotnet run --project Survey.csproj -c Release -p:GamePath="<game>" -- "<game>/Content"`. An optional second argument is a JSON dictionary of cliff groups by sheet family for the legacy labels.
2. Return to this directory. Run `node pack.cjs`, `node bake-review.cjs` and `node bundle.cjs`. Open farm-sprite-review.html. A current Chromium browser works offline.

## Room lights

Choose an interior in the hosted Atlas or on iPad. Select **Lights** and tap the room to place a panel. Drag its numbered handle or enter X and Y in map pixels. One tile is 16 pixels. The square outline shows its footprint. Size accepts even values from 4 to 96. Select a light by number to move overlapping panels, undo a change or remove the selected panel. **Save lights** publishes the layout. **Cancel** leaves the original in place.

Each interior map has an independent layout of up to 24 panels. A layout applies to all instances of that map. For example, FarmHouse, FarmHouse1 and FarmHouse2 are separate. The map preview uses the installed artwork. Review lighting in the game, where the current occupants and furnishings cast shadows. After saving, the game reloads the layout on its next Atlas check. Shape, tint and power are shared graphics settings. Window light and in-game fixtures still work in an empty room.

The optional `terrain-roles.lights.json` file lives beside the role library. Each map syncs as a separate item under `drawing/lights/`. Update both builders before syncing. An outdated editor must reload if the same map changes elsewhere. Removing the last panel clears that map.

**Objects** lists the models you have drawn on the current map. It starts empty. Use the [modeling workflow](#drawing-floors-and-connected-objects) in the hosted Atlas to make one. The standalone HTML has no private drawings or saved roles.

## Comparing map layers

Select a tile and switch layers. The inspector keeps the source sprite, original layer and exact map coordinate. Click a tile on the visible layer to change the selection. In Merged, tap the same cell again to cycle through its visible sprites. **Fit selection** beside **Fit map** centers the current occurrence, including at a map edge. It also frames connected objects and recenters the terrain camera in orbit.

Try the base **FarmHouse** at (5, 3) using zero-based coordinates. Background shows floor #352. Buildings shows the wall base #32 in that same cell. At (5, 1) Background holds wallpaper #0 and Front holds moulding #1426. Merged combines the drawing layers. Terrain shows the static builder’s ownership. A layer is a drawing pass and can contain parts of many physical objects. A saved room can include renovations, wallpaper, furniture and fixtures beyond this map preview.

In the hosted Atlas, choose **FarmHouse**, click **Fit map**, and press **Z**. Rotate to look along the rear wall. The label should show 30 wall sprites and 44 trim pieces. Hover over it for the physical triangle count, ground patch count and geometry fingerprint. Try **FarmHouse1** and **FarmHouse2** to compare the same kitchen parts in two arrangements. Rotate past the back wall to see the wall finish continue along the hidden sides. The preview reads the installed map, so live decorations and renovations only appear in the game.

Select floor **#352** at **(1, 5)**. Its 3D model should be a single horizontal square with two triangles. At **(8, 3)** select **Buildings #32** to see the upright wall foot. Its last three rows shade the floor. Select **Background #353** there to inspect the separate floor tile. The preview isolates the selected sprite. The room view shows all the pieces in place, including connected fixtures. Overlay and empty stamps have no independent solid. The local server supplies the room meshes.

In **FarmHouse1**, pick the wallpaper at (10, 1) in **Merged**. The inspector identifies **walls_and_floors #0** on Background. The shadow on Front remains selectable on its own layer. The occurrence selector identifies the layer, and hovering over the tile list entry shows its sheet. Look at (18, 8) and (19, 8) to see wall feet #204 and #206. Their three translucent rows leave the floor visible. Inspect the U-shaped trim at (18, 5) and (19, 5) from above and from the side.

To correct an interior sprite, open the dropdown beside its ID. It accepts **Wall**, **Floor**, **Trim**, **Fixture**, **Overlay** and **Empty**. Wall stands the sprite upright. Floor places it horizontally, removes wall support inferred at the same cell across drawing layers and allows floor modeling. Explicit wall choices, fixtures and separate trim keep their own geometry. **Fixture → Lay flat** flattens only the selected stamp. It keeps the existing Surface assignment on disk. Choose a drawing layer and tap the cell to select its source. The hosted Atlas saves the change on this machine and rebuilds the room. The correction applies to that sheet, column count, ID and drawing layer across interiors. Use the undo arrow to restore automatic placement. The sprite retains its own mesh. **Z** switches between the drawing and the 3D view. **R** forces a fresh build. Hover over the rebuild arrow for the latest measured assembly time.

**Trim** keeps an existing fitted cap or uses the low 4-pixel trim for a new assignment. **Fixture** retains a registered model or uses the independent upright sprite. Reclassifying a member of a registered fixture releases that complete model at matching occurrences, since its shared mesh cannot omit just one member. The remaining sprites keep their own geometry. Undo the correction to restore a complete match. **Overlay** supplies paint without its own solid, and **Empty** suppresses the stamp in the rebuild. No role creates triangles for a transparent source. The source drawing layers remain available to let you select and undo an assignment.

**Fixture** is a room placement role. **Objects** is your authoring library. A kitchen can appear in the room from a built-in fixture without adding anything to your library. To replace it, select the source sprites across layers in a new object.

For a shorter kitchen, choose **IslandFarmHouse**. Inspect the sink and the refrigerator from above. The double rail next to the refrigerator meets the lower sill. The [interior review](../world-audit/INTERIOR-REVIEW.md) lists more examples, including cabinetry, bookcases and mixed floor and wall drawings.

Use the [interior audit](../world-audit/README.md#checking-installed-interiors) to compare every installed room with the hosted 3D view.

## Orbit and terrain review

After the scan and bundle steps, run this from `tools/sprite-atlas` with the same game path. The local server uses the installed map content and the mod's terrain builder and survey camera.

```sh
dotnet run --project maps/Survey.csproj -c Release -p:GamePath="<game>" -- "<game>/Content" --serve
```

Open [the local atlas](http://127.0.0.1:47831/). The standalone file still supports offline browsing. With the server running, pressing **Z** in the file transfers the current map and selection to the local viewer. Browser storage for local files and HTTP is separate.

- Drag the map to pan even at **Fit**. Click **Fit** to center it again. In Terrain, select a tile and press **Z** to orbit in the center pane. Drag to rotate about the surface at screen center. Right-drag to pan and scroll to zoom. Click to select a visible surface while keeping the pivot centered. **M** toggles untextured geometry. **Z** returns to the flat map.
- Select a cliff or a static terrain sprite marked **Other layer**. The dropdown next to its ID edits its role directly. A newly assigned sprite starts with a straight course profile cut to its own artwork. Use **Edit** to refine that model. The undo arrow restores its original classification. **Ground** removes the rock constraint and uses flat ground. **Base** closes the course, **Wall** continues it and **Crest** marks the upper rim in any direction. The original contact profile still distinguishes a corner, a vertical run and a rear lip. Stairs, water and nonterrain layers have separate display filters.
- In orbit the upper left shows the selected sprite and layer, the model actually drawn, the count of exposed cells and its centerline drop in source pixels. Hover to see both endpoint heights. A clipped piece can use fewer than 256 cells. In the hosted Terrain layer, the wireframe clips to the selected source and its visible coverage. A covered layer, a reserved surface or an absent draw has its own status.
- Each sprite has its own model. The connected assembly may select a baked corner, end or infill variant. Check **Z** for changes to placement and adjoining ground. Some valid contacts produce the same placement under more than one role. The circular arrow rebuilds the current pose. The undo arrow next to the dropdown restores the native role.
- The hosted viewer saves each role change immediately by sheet family and sprite ID across maps and seasons on this machine. Matching game builds check at scene capture and once per second during play. Menus may delay live rebuilds. Browser group annotations stay local. Standalone HTML is read-only for terrain.
- Legacy body choices are ignored. The viewer leaves existing files and browser data intact. Reload the page after updating the viewer and restart any older game build before testing live sync.

The role file is `~/.local/share/StardewPBR/terrain-roles.json` on Linux, `~/Library/Application Support/StardewPBR/terrain-roles.json` on macOS and `%LOCALAPPDATA%\StardewPBR\terrain-roles.json` on Windows. For a disposable test, give both processes the same absolute `PBR_SPRITE_ASSIGNMENTS` filename. The server validates and atomically replaces role snapshots. A stale tab cannot overwrite a newer choice for the same sprite. The game keeps its last valid snapshot on read errors.

The scene uses static map layers, first animation frames and the selected season. Save-specific actors and placed objects are outside this terrain view. Run `node check-orbit.cjs` against a running server to check depth picking, mesh reuse, a geometry-only change, rebuild and restoration. For a different port, pass its number after `--serve` and to the check script, then open that port directly.

### Camera performance

On iPad, native Metal draws the published world triangles during camera motion. Detailed materials, overlays and exact depth picks return on release. Large or unsupported scenes use the CPU renderer. On the desktop, dragging and zooming adapt the sample density to the last frame time. Release the pointer to restore the full image. Painting uses the source pixel picked from the displayed frame. The inspector reads the already assembled map and keeps its depth buffer separate from the main camera.

Run `node bench-orbit.cjs 47831` on an idle local host. It reads the current assignments and replays fixed camera paths on AbandonedJojaMart, FarmHouse1 and Farm. The table reports median and 95th-percentile round trips in milliseconds, including local transport. Compare the pixel and pivot digests on the same platform with identical inputs. Run `node check-orbit.cjs 47831` for selection and brush checks. These tests replace the current inspection camera without saving edits.

## Shared edits and Git

The iPad and paired desktop reviewers synchronize saved labels, drawing instructions and sculpt edits through a shared private Cloudflare index. Each label, mesh interior, shared edge, corner, floor drawing and connected drawing has its own revision. They rebuild locally from the installed game inputs. Pairing and local setup are covered in the [iPad guide](ipad/README.md). A desktop reviewer checks for remote edits at startup, after saves and every 18 seconds. Open browser tabs follow changes automatically. The browser status button checks immediately or offers a choice if the same item changed on two devices. Finish an open draft before reviewing incoming edits.

Keep the reviewer host running for live game updates. A matching game build reads the local working files at scene capture and checks them once a second during play. After a code or catalog update, restart with **Stardew PBR - Latest**. Saved labels can then change during play without another restart.

Only approved label overrides go into [atlas-roles.json](../../atlas-roles.json). From a paired machine, wait for **Cloud synced** and run the following at the repository root.

```sh
dotnet run --project tools/sprite-atlas/maps/Survey.csproj -c Release -p:GamePath="<game>" -- --export-roles
git diff -- atlas-roles.json
```

On Apple Silicon with the installed agent, use its matching runtime from the checkout root.

```sh
cloud="$HOME/Library/Application Support/StardewPBR/AtlasCloud"
"$cloud/runtime/dotnet" "$cloud/desktop/CliffAudit.dll" --export-roles
git diff -- atlas-roles.json
```

The export checks the current cloud revision against both the last acknowledgment and the local working copy. It writes a sorted dictionary of validated role strings. Review and commit that one file when publishing labels. Editing and rebuilding never touch Git. Textures, generated models, drawings, sculpt edits, revision archives and credentials stay outside this export. Unpaired builds use the embedded labels only when there is no local role file. Paired devices honor the synchronized library, including deliberate removals.

## Drawing floors and connected objects

Open [AbandonedJojaMart](http://127.0.0.1:47831/#map=AbandonedJojaMart) on the hosted Atlas. At (2, 2), set Background #102 to **Floor**. Buildings #17 should now read **Fixture** with **Lay flat** checked. Choose **Wall** explicitly on #17 to stand it up independently. Use the undo arrow to restore automatic placement.

* For flooring, select **Floor #106** at (6, 10) and press **Model floor**. The drawing follows every matching level floor with that sheet, column count, ID and layer. Water, slopes, wall feet and split terrain keep their structural meshes.
* For furniture or a map feature, open **Objects → New object**. Each map starts empty. Choose a layer and click static tiles. Change layers to add more, even at the same coordinate. Click a selected tile again or use its member button to remove it. Press **Start modeling** and name the object. Include the entire object when replacing an existing assembly. A drawing can contain up to 256 sprites in a 32 × 32 tile area.
* An object repeats wherever every chosen sprite and layer matches on this map. An existing drawing anchored at a particular match takes priority there. **Change sprites** adjusts membership and preserves the position of existing strokes.

Draw directly on the textured sprite in its room at the Stardew camera angle. Use the arrow to pick or drag to pan. Pinch, scroll or use **−** and **+** to zoom. **Fit** recenters the drawing. Hold the camera in the lower left to inspect the sprite from the side. Drag the camera to look around it, then release to return to your drawing.

Drag either sun to move a directional light. Move it toward the center for overhead light or toward an edge to cast longer shadows. These lights help you inspect the shape and stay separate from the room lighting you publish.

1. Tap **+** and choose **Line**, **Freehand**, **Rectangle** or **Polygon**. Lift and continue a boundary in several strokes. New outlines snap to pixel edges. Crossings, T junctions and the perimeter also divide faces. On desktop, Shift constrains lines and grooves to 45° increments.
2. Tap the arrow and pick a face. **Horizontal** levels it and **Vertical** stands it up. For another operation, choose the surface and press **Apply to face**. Outlines alone leave the shape unchanged. To remove a boundary, select the stroke and use **Delete**. The **Faces and lines** list lets you select overlapping work.
3. Drag the height or bevel icon on the left up or down, or tap the icon and drag on the drawing. The lower left shows a side view while adjusting. Raising a horizontal face changes its height. On a vertical face the same gesture changes depth. A drag is one undo step.
4. **Update face** replaces the selected operation. **+ Detail** adds another operation on the same outline, for example a bulge on a raised panel. **Extrude**, **Inset** and **Bulge** change the relief. **Inward bevel** tapers the change inside the outline. **Groove** at width 1 cuts a thin floorboard seam. With **Join at first point**, zero offset touches the existing surface at the first vertex. The remaining vertices follow the chosen plane.
5. **Pixels** with a blank flat height keeps each pixel at its current elevation. Enter zero to level it at the base. For grass or snow, choose level 1 or 2 and set its height. Pick **Extrude** with **Same color** or **Lighter pixels** to lift blades.
6. **Save & rebuild** publishes the instructions to `terrain-roles.patterns.json` beside the role file. The game and Atlas share the compiler. **Remove model** restores native placement. The local library rejects stale writes. No user drawings are packaged with the HTML.

An unmodified opaque floor can remain a single textured quad. The compiler adds detail for relief, cutouts and joins. Adjacent sprites in a drawing share their edges. Separately drawn floors at the same elevation also share border heights. The greatest absolute displacement wins, with ties going to the higher surface. Transparent pixels contribute no constraint. Layers composite in draw order with one visible surface per source pixel. Hidden solids and overhangs require additional geometry.

Use `node check-faces.cjs` for outline and region calculations and `node check-gestures.cjs` for touch and Pencil handling. Both run without a server.

## Editing a terrain sprite

1. Open [Farm sprite #296](http://127.0.0.1:47831/#296) and choose **Edit** beside the textured model at the bottom right. To find another sprite use **Terrain** in the Layer menu. It combines the ground and exposed structural layers using the local world build. At Farm (2,22), for example, Back, Buildings and Front own different parts of one square. Click a pixel to select its source.
2. Leave the crest role in place. In **Material**, paint directly on the outlined 3D surface with **Ground**, **Grass 1**, **Grass 2** or either snow tier. Set offsets in **Material elevations**. Flat regions use the highest native vertex as their reference. A vertex between two labeled materials uses their average. Hold Shift to erase a label.
3. Paint **Cliff** down from the shelf. Consecutive wall rows hold their horizontal position as their height drops. Use **Bulge** for relief, Shift with Bulge to carve, and **Smooth** to ease the changes. A locked boundary keeps the existing seam. Undo and redo include the boundary edits.
4. Right-drag or Alt-drag to rotate and scroll to zoom. **Game angle** checks the silhouette. **Wire** shows the triangles. Switch **Landscape** off to isolate the sprite. Use the **Occurrence** arrows or dropdown to take the same draft to another real location. Each view uses the terrain, heights, layers and neighboring sprites published by the world builder. A placement using an alternate course model is read-only.
5. Choose **Save mesh**, close the panel, and press **Z**. Other instances of this sprite use the same saved model. **Native** restores the interior and any unlocked contacts in the draft. Save again to publish the reset. Existing game sessions running an older mod need a restart on the current build.

The 16×16 paint grid has 17×17 vertices. Moving a vertex changes Y and Z together, so it stays on its source camera ray. Two triangles cover a square pixel. Edited silhouettes can use one triangle at a convex staircase tip. Alpha below 128 contributes no wall cell. Exposed lower layers retain their own coverage. A transparent hole alone creates no rock.

The interior contains 15×15 adjustable vertices. The four sides each own 15 intermediate samples. A compatible contact must occur on a map, share visible paint along its seam, and match all 17 mounted heights. Ground contacts and unmatched edges remain fixed. **Edge locks** controls the editable contacts. Matching sides share displacements, with a separate junction for each linked set of endpoints. A single common height for every north and west edge would tie together unrelated elevations. Check the reach of a junction by unlocking both incident sides. **Lock corners** remains on until explicitly cleared. Even one corner can connect hundreds of endpoints through repeated neighbors.

The local mesh book is `terrain-roles.meshes.json` alongside the role file. Save checks each edited item against the version you opened and retains unrelated incoming changes. The cliff brush editor covers registered outdoor rock sprites with their native bodies. Special course variants and mine wall pieces can be inspected. Mine shapes come from the cave course data used in the shared scene. They have a separate source layout and are outside the brush editor.
