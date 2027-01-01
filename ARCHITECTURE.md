# One world for play and inspection

Start [Stardew PBR - Latest](tools/launch/README.md). Press **X** to select a native location or inspect the scene already on screen. Orbit changes the camera. **Q** compares with the game's original art. **C** cycles the selected diagnostic views. All remastered views use the current scene and live poses.

## Follow a surface through the engine

| Step | Owner | What to change here |
| --- | --- | --- |
| 1. Read native data | [Game](src/Game/Capture.cs) and [map adapter](src/Game/Maps/MapTerrain.cs) | Collect layers, map dimensions, sprite frames and changes to live objects. Convert game types at the boundary. |
| 2. Identify an asset | [Content](src/Content) | Add a reusable shape, paint fit and material. Keep the stable ID when revising geometry. [CliffAtlas](src/Content/CliffAtlas.cs) classifies native cliff art. [RoomCatalog](src/Content/RoomCatalog.cs) registers the Saloon and Manor families and rejects duplicate designs. |
| 3. Resolve placement | [WorldBuilder](src/World/WorldBuilder.cs) and [SpriteLandscape](src/World/SpriteLandscape.cs) | Rank terrain proposals by their role and publish one surface per position. [Location adapters](src/Content/Locations) still supply inputs for some mixed surfaces and landmarks. |
| 4. Assemble the scene | [WorldAssembly](src/World/WorldAssembly.cs) and [WorldModels](src/World/WorldModels.cs) | Emit joined terrain, indexed model instances and transforms. The scene owns cached ground and caster geometry. Reuse it across camera changes. |
| 5. Shade a view | [Rendering](src/Rendering) | Gameplay resolves native sprite coverage. Orbit rasterizes the scene from the selected angle. Both encode visible surfaces through [Receiver](src/Rendering/GpuFrame.cs) and use the [GPU compositor](src/Rendering/GpuComposite.cs). [PoseSnapshot](src/Rendering/ActorCoverage.cs) detects changed cutouts even if the caller reuses an array. |
| 6. Inspect the result | [Developer](src/Developer) and [X panel](src/Game/Developer/DeveloperPanel.cs) | Request a location, view or setting. Pick the displayed surface for feedback. Keep the saved decisions separate from the [packaged catalog](src/Content/SpriteCatalog.cs). |

For a new instance of an existing sprite, start with its native match and transform. If a patch or shadow is missing, trace the owner and its support through publication. Compare depth, normals, material and caster membership before changing lighting. A new camera or diagnostic must not create another placement rule. See [rendering details](RENDERING.md) for GPU requirements and the CPU fallback. A fallback result cannot validate a hardware run.

## How terrain ownership is resolved

A landing can read a cliff height, and a pool can translate an entire bank. Neither operation gives a support two visible faces. `SurfaceRule` ranks independent proposals. Each rule may refine its own input. A complete patch supplies its level, form, corners and contributor together. A relative adjustment inherits a snapshot of the selected support and so must follow that support. Competing stair proposals also rank their evidence.

For mixed terrain, first plan which tiles have complete native coverage. Keep the boundary around unresolved tiles for neighboring slopes and water. Estimate plain rock spans as vertical intervals. Only exposed spans enter the published field. A submerged bank keeps its local corners and receives its landscape offset once. The builder releases temporary layers and locks the field before floor support, picking and rendering use it.

Run the [ownership audit](tools/world-audit/README.md) to count overlapping inputs separately from duplicate publication. Check the physics fingerprint when a contributor changes. Equal geometry does not establish that the old art was correct.

## How the Standard Farm gets its heights

1. The native sheet family and tile ID identify a [baked body](tools/terrain-bake/README.md). The map, tile position and layer identify a placement. Two terrain layers can contribute different parts of one cell.
2. [SpriteLandscape](src/World/SpriteLandscape.cs) finds connected ground across the full layout before selecting the camera window. On the stock Standard Farm this produces nine regions. The number and boundaries come from the tiles. All saved drawings are archived and excluded from the build. Standard Farm and Backwoods use the same outdoor detection as other maps.
3. Compatible rock stacks connect the regions. A complete course rises 54 world units, so matching courses on a common lower level reach the same height. A side return, crest and toe have distinct contact profiles. Count complete courses, not individual atlas rows. Seat the stack from its base and report incompatible endpoints. Only the intervening ground may grade between supports.
4. [TerrainLayers](src/World/TerrainLayers.cs) selects exposed paint. A partial rock placement references the same vertices and selects original pairs of triangles. [WorldAssembly](src/World/WorldAssembly.cs) publishes terrain for play, orbit, picking and shadows. A camera cut supplies no evidence for a physical wall. Add real sides and undersides to the asset when needed.

Coverage is still incomplete for physical surfaces hidden by opaque foregrounds. The current masks can represent visible portions from several layers without preserving a complete independent floor under every solid. Turf detail, some landings, water and regional terrain still have runtime construction paths. Some mixed locations still use coded contact and support rules. The launcher, runtime and scanners no longer read a drawing to set terrain heights. Use [the contact scan](tools/world-audit/README.md#rigid-rocks) to separate a changed asset from a disagreement between rigid placements.

## How interiors use the shared scene

[RoomBake](tools/world-audit/RoomBake.cs) extracts one [RoomSprite](src/Content/RoomSprite.cs) per sheet, sheet stride and tile index. Two IDs can have identical shapes and still have independent assets. The library contains triangles, alignment and material data. The installed game supplies the art. Repeated placements reference the same asset. Source alpha below 128 contributes no solid area. An overlay can tint the surface beneath it, and a completely empty stamp has no triangles.

[InteriorBuilder](src/Game/Maps/InteriorBuilder.cs) reads the ordered layers and wallpaper groups before clipping a view. Connected courses supply a common position for the tiles and anchors for furniture. An upright tile uses a rigid quarter turn of its own source mesh. At a wallpaper foot the last solid row fixes the contact with the floor. Trim uses its own paint and a baked join for the physical return. An unsupported custom join retains the painted cap. The stock audit fails on a missing physical return unless the trim is a cutaway.

For wallpapered timber rooms, the painted trim defines the plan. The offline bake follows each source band around the corners and omits the black matte. [RoomPerimeter](src/World/RoomPerimeter.cs) joins the caps before placing wall panels. A rear header, the sides of a partition and its end share a height. Where a return reaches the near sill, the first visible rail meets the rear corner after the cutaway. The inside edge seats the upright panels. Baseboard shadows remain on the floor.

[RoomBorder](src/World/RoomBorder.cs) reads other painted trim families, including stone and ivory. Where one straight stamp serves both the rear and front of a room, the joints at its ends resolve its placement. The first side segment begins at the measured wall seat even partway through a tile. Walls and trim sit on the room floor or its raised landing. Waterfront boards extend down to the waterline without lowering the top. A freestanding divider continues native floor paint on the far side. [RoomLanding](src/World/RoomLanding.cs) recognizes a complete double stair and its upper landing before cropping. The same landing fixes the walking surface, the elevated wall course and the joints between the two levels. Coincident wall stamps use native paint order even without any rim, so the renderer can draw either triangle first.

When the cap, wall and floor share one drawing, [RoomFold](src/Content/RoomFold.cs) uses two lines measured in the artwork. The upper line sets the rim and the lower line locates the floor contact. Both continue across source boundaries. The distance between them sets wall height. Every source keeps its own mesh, with a textured back, and the side rails meet the ends of the rim. The full pattern must match before any of its sprites can stand up. Traced panels clip each band to the baked solid rectangles before adding their backs and sides. A completely clear tile in a window still belongs to the source pattern. At an offset between two seats, a narrow painted rail turns into the connecting side. A complete floor frame can also reserve its perimeter against wall inference while leaving the center open for native water.

For a continuous mural, the room bake stores the first painted row of each column and the outline of the floor. A ground plan supplies the distances along the floor and the thickness of the cap. The builder follows the painted edge from tile to tile and closes narrow dark frame lines. A raised platform adds a second fold at the lip and a vertical apron. The wall, apron and horizontal section all use the same platform height. The scanner compares the baked contour to the original sheets before checking the placed triangles.

Some solid stamps include an object in the same pixels as a wall or a floor. A [motif](src/Content/RoomMotif.cs) identifies the object's painted outline and any repeated foreground paint in source coordinates. The object keeps one selectable mesh. The underlying panel continues behind it with clean material from that sheet. The scanner checks both the silhouette of the rigid object and the coverage of the hidden panel.

[RoomFinishes](src/World/RoomFinishes.cs) binds hidden faces to nearby painted wall columns. It samples unlit color in wall coordinates so the trim keeps its own triangles, surface normals and ownership. A fragment without usable wall paint falls back to its trim. Coplanar wall layers use native paint order. The hosted Atlas and game read optional Surface to Wall corrections from the shared role snapshot, keyed by sheet, sheet width, source ID and layer.

[MapBuildings](src/Game/Maps/MapBuildings.cs) supplies room registrations and connected furnishings. [Shared fixtures](src/Game/Maps/InteriorObjects.cs) match all the sprite stamps in a [catalog entry](src/Content/RoomCatalog.cs) across native layers. For a connected drawing embedded in a single sheet, [RoomDrawing](src/Content/RoomDrawing.cs) registers a complete pattern wherever it occurs, including repeated layers, holes and separately painted attachments. A mount can occlude the surface beneath it without cutting away the wall. Wall fittings require a bearing along their entire width. Objects on shelves inherit the elevation of the shelf. [RoomClearance](src/World/RoomClearance.cs) checks the complete layout before clipping, including neighboring pieces in packed rows. A fixture such as a counter keeps its object body. Each source tile retains its paint identity and selecting any member isolates the same assembled object. [InteriorFrame](tools/InteriorFrame.cs) replays installed stamps through the same placement and scene code used by the mod. The hosted Atlas isolates the selected source mesh and renders the assembled room with the survey camera. See the [interior scan](tools/world-audit/README.md#checking-installed-interiors) for verification.

## Terrain roles

[SpriteTile](src/World/SpriteTile.cs) assigns Ground, Base, Wall or Crest to each registered terrain sprite. Ground fills fields, Base closes a cliff course, Wall spans the face, and Crest carries the upper rim. A crest can face any direction. Its boundary samples and contact heights describe how it turns and where it meets the next course. The last piece of a descending crest can close a course while remaining Crest.

[Sprite Atlas](tools/sprite-atlas/README.md) edits a role by sheet family and ID. Neither a map coordinate nor a replacement sprite ID is a valid role. Distinct sprite IDs own independent indexed models even when their vertex coordinates coincide. Repeated placements of the same sprite reuse its buffers. The camera and season never select the role.

## What builds where

The [mod](src/StardewPBR.csproj) ships as one .NET 6 DLL. The [offline core](core/StardewPBR.Core.csproj) compiles the same Content, World and Rendering sources on .NET 8 without game hooks, developer controls or the test executable. Reintroducing a dependency on them breaks the core build. [DepthComparison](core/DepthComparison.cs) is an offline measurement helper. The [tests](tests/Tests.csproj) reference the core and compile the developer controls. [Map scanners](tools/MapAudit.targets) reference the core and share the xTile adapter sources. All use the same [embedded data](src/WorldResources.targets).

The engine still contains location-specific measurements. Keep those at the asset or placement boundary. The catalog migration began with the Saloon and Manor. Migrate other families when their art changes and keep the existing model and note IDs.

## Check a change

Start with a focused group. Each group reports its assertion count and elapsed time. The full run remains available. GPU measurements and installed-map scans are separate.

```sh
dotnet run --project tests -c Release -- --list
dotnet run --project tests -c Release -- --suite ArchitectureChecks
dotnet run --project tests -c Release -- --suite RampChecks
dotnet run --project tests -c Release
dotnet run --project tests -c Release -- --gpu-check
```

Use `--verbose` to show individual assertions. For [terrain comparisons](tools/world-audit/README.md), set `game` to the SMAPI assembly folder and `content` to your installed Content folder. Run the same commands before and after a change with the same assets. Keep reports outside the repository.

```sh
dotnet build src -c Release -p:GamePath="$game"
dotnet build tools/world-audit -c Release -p:GamePath="$game"
dotnet tools/world-audit/bin/Release/net8.0/WorldAudit.dll "$content" --fingerprint --overlap > layouts.tsv
dotnet tools/world-audit/bin/Release/net8.0/WorldAudit.dll "$content" --ownership --physics > physics.tsv 2> owners.txt
dotnet tools/world-audit/bin/Release/net8.0/WorldAudit.dll "$content" Farm_Mining --claims > farm.tsv 2> decisions.txt
dotnet run --project tools/cliff-audit -c Release -p:GamePath="$game" -- "$content" --final
```

Use the runtime architecture compatible with the game libraries. On Apple silicon the installed x64 game libraries may require an x64 .NET runtime for the map tools. See the [cliff](tools/cliff-audit/README.md) and [water](tools/water-audit/README.md) scans for broader coverage.

A matching fingerprint shows that the sampled geometry stayed stable. It cannot tell you whether a gap already existed. Record defects separately in [TODO.md](TODO.md) with the layout, coordinates and first failing stage. For changes to moving objects, also check a pose change and removal, then compare the uncovered surface with a clean scene. Verify X, orbit and a saved pin in a private copy of a save.
