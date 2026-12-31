# Baking terrain models

Run from the repository root after changing the registered profiles, relief or boundary shapes. Build the mod and scanners again after regenerating the library.

```sh
dotnet run --project tools/terrain-bake -c Release -- src/Content/TerrainModels.bin.gz
```

[TerrainCatalog](../../src/World/TerrainCatalog.cs) enumerates the two outdoor sheet families and Town. [TileAuthor](Program.cs) builds 225 indexed sprites and one grid for stenciled ground. The compressed resource contains positions and indices only, with keys, counts, rise and format version. It ships inside the mod DLL. The game supplies the paint. No game art or map capture is required to bake it.

Each of the 16 × 16 source cells has six indices. A cutout keeps the same vertex array and a subset of whole triangle pairs. Uninterrupted level and straight sloped ground can use simple two-triangle models. Fix structural contact profiles here, update the affected inventory revisions and rerun the [instance and contact checks](../world-audit/README.md#rigid-rocks). Inspect both ends of a course as well as its interior for folds.

On the spring Standard Farm at tile (42, 0), Buildings 416 paints both grass and rock over Back 537. Of its 256 pixels, 237 are opaque and 19 have alpha 89. The 128 threshold exposes the dirt underneath those 19. This is a paint stencil. A physical floor behind a solid, an underside or an overhang needs its own support and geometry. Do not extrude the stencil border.
