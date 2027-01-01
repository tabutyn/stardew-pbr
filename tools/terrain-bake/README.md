# Baking terrain models

Run from the repository root after changing the registered profiles, relief or boundary shapes. Build the mod and scanners again after regenerating the library.

```sh
dotnet run --project tools/terrain-bake -c Release -- src/Content/TerrainModels.bin.gz
```

[TerrainCatalog](../../src/World/TerrainCatalog.cs) enumerates the two outdoor sheet families and Town. [TileAuthor](Program.cs) builds 873 indexed sprite profiles, 18 upright stone sides and one grid for stenciled ground. The compressed resource contains positions and indices only, with keys, counts, rise and format version. It ships inside the mod DLL. The game supplies the paint. No game art or map capture is required to bake it.

The main wall profile drops one unit per source row, leaving world Y constant on the vertical face. A 54-unit course uses three full rows of tiles and six pixels of the foot. The diagonal starting at #296 has a level north and west boundary. The fold follows the 45° line through its other two upper corners. The same edge samples continue into #321. The two turn variants for #346 and #396 are selected only when both incoming profiles agree at every mounted vertex. There is no location lookup or runtime deformation.

[DoubleCourse](../../src/World/DoubleCourse.cs) recognizes an uninterrupted wall by its crest, upper stone, four middle pieces, lower stone and paired foot. The four middle pieces contribute exactly one additional rise. The sculpted interior stays inside the baked profile. If a second crest and foot are present, keep both ordinary courses and their landing. A capture with only the known tall stamp can reuse the upper stone for the missing infill. It must respect both landing heights, openings and crossings.

[TrackBeds](../../src/World/TrackBeds.cs) measures paired sleeper rows across the source map before cropping. A complete return selects a rigid profile by its native cap, upright, foot, side and position relative to the run. Under a covered return the track surface stays at track level. The indexed roof and the track have separate support and clearance tests.

[CliffSpan](../../src/World/CliffSpan.cs) groups adjoining columns with a shared crest and foot, five through twelve stamps tall. A repeated middle can carry a through-stone, a turn can rise or descend, and a free edge beside a track can return to the bed. These profiles are baked in both orientations. They use the sprite paint and fixed edge heights. [SpanLandings](../../src/World/SpanLandings.cs) pins shared ground vertices to those contacts and grades adjacent soil. A role correction takes precedence over automatic grouping. The catalog is independent of location, season and camera.

Repeated stone and vine rows stack from a known foot. Over an opening, the two pillars must agree along the full height of the overhead stamps. No stone is inserted into an empty cell. A stagger of one or two rows can select a rigid turn only when its edges match the adjoining course. Where two long fronts meet on different rows, both runs must match the cap and foot of the turn before either one changes.

Each of the 16 × 16 source cells has six indices. A cutout keeps the same vertex array and a subset of whole triangle pairs. Uninterrupted level and straight sloped ground can use simple two-triangle models. Fix structural contact profiles here, update the affected inventory revisions and rerun the [instance and contact checks](../world-audit/README.md#rigid-rocks). Inspect both ends of a course as well as its interior for folds.

On the spring Standard Farm at tile (42, 0), Buildings 416 paints both grass and rock over Back 537. Of its 256 pixels, 237 are opaque and 19 have alpha 89. The 128 threshold exposes the dirt underneath those 19. This is a paint stencil. A physical floor behind a solid, an underside or an overhang needs its own support and geometry. Do not extrude the stencil border.

The game projects a vertex to (X, Y − Z). A ramp between two surfaces 54 units apart can look like a two-pixel strip from the game camera and a long diagonal sheet in orbit. Stop the shelf at a whole source column. Give the outside texel its own two endpoints on the neighboring surface. At the cut there are two vertices with the same projected coordinates and different heights. Never connect those vertices with extra triangles. Sculpting applies the same displacement to both and retains the original indices. The straight shelf sprites and their extended versions include a separate upright stone side. Each side runs 16 units in world Y under its lip, has a constant X and drops exactly the rise of the registered course. It shares an indexed model between orbit and shadow casting and has zero width in the game camera. A changed or replaced shelf body does not inherit that side.

Rear corners share that cut at the junction. The outer turns #438 and #439 carry it out to the south. Inside turns #412 and #415 accept it from the north. The diagonal crests #317, #389 and #437 reach a side at the end of their diagonal. #390 meets a level lip. Only matching endpoints connect. Every sprite retains its own indexed body, and an alpha cut selects triangle pairs without reshaping them.

## Farm building models

After changing a supported building design, run the following from the repository root and rebuild the mod.

```sh
dotnet run --project tools/terrain-bake -c Release -- --buildings src/Content/BuildingModels.bin.gz
```

The library stores reusable geometry, face normals and shadow flags. Placement, painted textures and visibility come from the active game. Run the Release tests to compare the baked variants with their authoring definitions.
