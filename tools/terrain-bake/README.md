# Baking terrain models

Run from the repository root after changing the registered profiles, relief or boundary shapes. Build the mod and scanners again after regenerating the library.

```sh
dotnet run --project tools/terrain-bake -c Release -- src/Content/TerrainModels.bin.gz
```

[TerrainCatalog](../../src/World/TerrainCatalog.cs) enumerates the outdoor sheet families and Town. [TileAuthor](Program.cs) bakes 4,895 sprite variants and one ground stencil grid. [Compound sections](Sections.cs) supply 259 additional shared shapes for tunnel masonry and desert faces. Version 6 pools vertex and index buffers and includes a separate indexed side or rear section for profiles that need one. The archive contains geometry, indices and placement keys only. The game supplies the paint.

Side and rear rims have level models for the standard, double and measured span rises. The catalog also contains rigid end blocks in power-of-two sizes and open bore sections. A block attaches to a pair of rock sockets, a split landing or a measured arch. Neither the observer nor the crop creates geometry. The same return faces enter the world mesh for the camera and shadow pass.

Side and rear rims can turn without a change in rise. A diagonal exiting at a corner and a diagonal feeding a straight side have separate sockets. The hidden risers connect to the end of each bent rim. The second outdoor sheet includes two-row courses with 24 units of rise, mirrored tapers, and longer transitions into the 56-unit stones. Upper grass selects its profile using the adjacent foot. Mid-wall stone, vine and fossil frames can continue a course without adding another landing. Dual-use inlays need a crest and a foot in the same run unless an explicit assignment supplies the geometry.

The diagonal starting at #296 has a level north and west boundary. The fold follows the 45° line through its other two upper corners. The same edge samples continue into #321. The two turn variants for #346 and #396 are selected only when both incoming profiles agree at every mounted vertex. There is no location lookup or runtime deformation.

An ordinary four-stamp wall has a vertical structural rise of 56 source units followed by eight flat foot rows. At a straight middle stamp the projected row increases by one as Z decreases by one. World Y therefore stays constant across the two sockets. Sculpted stone within the tile can protrude. For a free end the sheet, original frame, orientation and distance to the foot select the baked asset.

[DoubleCourse](../../src/World/DoubleCourse.cs) recognizes an uninterrupted wall by its crest, upper stone, four middle pieces, lower stone and paired foot. Four middle pieces contribute another 64 vertical rows without introducing a second flat foot. The sculpted interior stays inside the baked profile. If a second crest and foot are present, keep both ordinary courses and their landing. A capture with only the known tall stamp can reuse the upper stone for the missing infill. It must respect both landing heights, openings and crossings.

[TrackBeds](../../src/World/TrackBeds.cs) measures paired sleeper rows across the source map before cropping. A complete return selects a rigid profile by its native cap, upright, foot, side and position relative to the run. Under a covered return the track surface stays at track level. The indexed roof and the track have separate support and clearance tests.

[CliffSpan](../../src/World/CliffSpan.cs) groups adjoining columns with a shared crest and foot, five through twelve stamps tall. A repeated middle can carry a through-stone, a turn can rise or descend, and a free edge beside a track can return to the bed. These profiles are baked in both orientations. They use the sprite paint and fixed edge heights. [SpanLandings](../../src/World/SpanLandings.cs) pins shared ground vertices to those contacts and grades adjacent soil. A role correction takes precedence over automatic grouping. The catalog is independent of location, season and camera.

Each of the 16 × 16 source cells has six indices. A cutout keeps the same vertex array and a subset of the triangles. A sculpted bevel can retain one triangle in a cell. Uninterrupted level and straight sloped ground can use simple two-triangle models. Fix structural contact profiles here, update the affected inventory revisions and rerun the [instance and contact checks](../world-audit/README.md#rigid-rocks). Inspect both ends of a course as well as its interior for folds.

On the spring Standard Farm at tile (42, 0), Buildings 416 paints both grass and rock over Back 537. Of its 256 pixels, 237 are opaque and 19 have alpha 89. The 128 threshold exposes the dirt underneath those 19. This is a paint stencil. A physical floor behind a solid, an underside or an overhang needs its own support and geometry. Do not extrude the stencil border.

The game projects a vertex to (X, Y − Z). A ramp between two surfaces 54 units apart can look like a two-pixel strip from the game camera and a long diagonal sheet in orbit. Stop the shelf at a whole source column. Give the outside texel its own two endpoints on the neighboring surface. At the cut there are two vertices with the same projected coordinates and different heights. Never connect those vertices with extra triangles. Sculpting applies the same displacement to both and retains the original indices. Where a rim has an exposed side, its baked return occupies world space between the two sockets. The catalog also supplies a recessed underside for rear rims. The camera never creates faces at a silhouette.

A chain of diagonal caps can span an opening. Use the cap direction, course rows and painted landing to select the rigid pieces. A seated straight course fixes the shared edge when the chain joins it. Preserve explicit edits and the opening under the arch. An uninterrupted side and its turn keep the measured course rise along the whole rim. A stair, an independent anchor or a conflicting neighbour stops propagation. The tunnel pier does not imply a grade across the field. A pair of turns separated by one additional course can instead take a paired profile. It brings the outer and inner landings together over enough whole tiles to keep both grades at or below eight units per row.

Rear corners share that cut at the junction. The outer turns #438 and #439 carry it out to the south. Inside turns #412 and #415 accept it from the north. The diagonal crests #389 and #437 reach a side or continue across a shared tile corner. #317 is a transparent or snowy backing and takes its elevation from that ground. #390 meets a level lip. Only matching endpoints connect. Every sprite retains its own indexed body, and an alpha cut selects triangle pairs without reshaping them.

## Farm building models

After changing a supported building design, run the following from the repository root and rebuild the mod.

```sh
dotnet run --project tools/terrain-bake -c Release -- --buildings src/Content/BuildingModels.bin.gz
```

The library stores reusable geometry, face normals and shadow flags. Placement, painted textures and visibility come from the active game. Run the Release tests to compare the baked variants with their authoring definitions.
