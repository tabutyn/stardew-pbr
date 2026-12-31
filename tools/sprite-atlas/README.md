# Sprite Atlas

Local development only. Run in this directory. Use an installed desktop game and .NET 8. Native captures, generated HTML and extracted artwork stay local.

1. In maps run `dotnet run --project Survey.csproj -c Release -p:GamePath="<game>" -- "<game>/Content"`. An optional second argument is a JSON dictionary of cliff groups by sheet family for the legacy labels.
2. Return to this directory. Run `node pack.cjs`, `node bake-review.cjs` and `node bundle.cjs`. Open farm-sprite-review.html. A current Chromium browser works offline.
3. For a local object review, the packer can also read a private capture folder under native with scene0.json, data, examples, buildings and sprite-inventory. Without one, map browsing and terrain assets work independently.

The app and generator are plain source. Stay within the same scene model for orbit, asset review and lighting. Candidate groups are suggestions only.

## Reviewing complete Farm objects

In a private inspection build, include [AtlasObjects.cs](AtlasObjects.cs) and call `AtlasObjects.Export(folder, scene, "Maps/Farm", season)` on the published Farm scene. Use a new local directory. The exporter saves the object artwork, visible pixels, part membership and indexed meshes together. No capture is needed in the shipped mod.

Run `node pack.cjs <folder>` for a single export, then run the bake and bundle steps above. To retain a private multi-map gallery and live actors, use `node pack.cjs <gallery> <visit>`. The visit contains the full Farm scene with owner IDs and its matching export under `atlas/`. Pair only data from the same scene. Owner IDs are local to that capture.

- Open the standalone file to start at the farmhouse. The fragments `#tree`, `#fence` and `#terrain` jump to other examples in the Standard Farm review.
- **Complete** shows the object's paint before another draw covers it. **Visible** isolates its surviving pixels in the captured view. Building frames use the recorded season. **Layers** lists individual placements for map objects. Selecting a member opens its map tile.
- Drag the wireframe to rotate, scroll to zoom and double-click to reset. **Show joins** adds adjacent log sections at their published offsets. Where a shape has noncasting faces, **Shadow mesh** shows the caster alone.
- Static trees use their original template and root across native map layers. Unsupported or unrooted pieces remain available through the other source filters. A proposed group never changes the geometry used by the game.

## Orbit and terrain review

After the scan and bundle steps, run this from `tools/sprite-atlas` with the same game path. The local server uses the installed map content and the mod's terrain builder and survey camera.

```sh
dotnet run --project maps/Survey.csproj -c Release -p:GamePath="<game>" -- "<game>/Content" --serve
```

Open [the local atlas](http://127.0.0.1:47831/). The standalone file still supports offline browsing. With the server running, pressing **Z** in the file transfers the current map and selection to the local viewer. Browser storage for local files and HTTP is separate.

- In Terrain, select a tile and press **Z** to orbit in the center pane. Drag to rotate, right-drag to pan, scroll to zoom, or click a visible surface to move the pivot. Repeat a click to cycle layers. **M** toggles untextured geometry. **Z** returns to the flat map.
- Select a registered cliff sprite. The dropdown next to its ID edits its role directly. **Ground** removes the rock constraint and uses flat ground. **Base** closes the course, **Wall** continues it and **Crest** marks the upper rim in any direction. The original contact profile still distinguishes a corner, a vertical run and a rear lip. Stairs, water and nonterrain layers have separate display filters.
- In orbit the upper left shows the selected sprite and layer, the model actually drawn, the count of exposed cells and its centerline drop in source pixels. Hover to see both endpoint heights. A clipped piece can use fewer than 256 cells. The wireframe shows the reusable body before masking. A covered layer, a reserved surface or an absent draw has its own status.
- Each sprite has its own model. The connected assembly may select a baked corner, end or infill variant. Check **Z** for changes to placement and adjoining ground. Some valid contacts produce the same placement under more than one role. The circular arrow rebuilds the current pose. The undo arrow next to the dropdown restores the native role.
- The hosted viewer saves each edit immediately by sheet family and sprite ID across maps and seasons on this machine. Matching game builds check at scene capture and once per second during play. Menus may delay live rebuilds. Browser group annotations stay local. Standalone HTML is read-only for terrain.
- Legacy body choices are ignored. The viewer leaves existing files and browser data intact. Reload the page after updating the viewer and restart any older game build before testing live sync.

The role file is `~/.local/share/StardewPBR/terrain-roles.json` on Linux, `~/Library/Application Support/StardewPBR/terrain-roles.json` on macOS and `%LOCALAPPDATA%\StardewPBR\terrain-roles.json` on Windows. For a disposable test, give both processes the same absolute `PBR_SPRITE_ASSIGNMENTS` filename. The server validates and atomically replaces role snapshots. A stale tab cannot overwrite a newer choice for the same sprite. The game keeps its last valid snapshot on read errors.

The scene uses static map layers, first animation frames and the selected season. Save-specific actors and placed objects are outside this terrain view. Run `node check-orbit.cjs` against a running server to check depth picking, mesh reuse, a geometry-only change, rebuild and restoration. For a different port, pass its number after `--serve` and to the check script, then open that port directly.
