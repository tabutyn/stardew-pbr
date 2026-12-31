# Whole-map terrain audit

Run from the repository root with the installed Stardew Valley and SMAPI assemblies in `$game`. Use local game content. The checks do not launch SMAPI or read a save.

```sh
dotnet build tools/world-audit -c Release -p:GamePath="$game"
dotnet tools/world-audit/bin/Release/net8.0/WorldAudit.dll "$game/Content" > layouts.tsv
dotnet run --project tools/cliff-audit -c Release -p:GamePath="$game" -- "$game/Content" --final
```

On macOS, use `"$game/../Resources/Content"` when the assemblies are in `MacOS`. Run the scanner DLL with an x64 .NET runtime when the installed MonoGame assembly targets x64, including on Apple silicon.

Append exact asset names relative to Maps, such as `Railroad Desert Tunnel`, after the Content argument on the second line for a focused run.

## Reading the results

The first scan loads each nonlocalized map, classifies its layers and tile properties, and checks the published terrain at every source pixel. The columns report the map, input layout, projected pixels, rock face pixels, ramp pixels, water receivers and contributing stages. `Legacy` is the name of the metadata input for maps without a recognized landscape assembly. These include the Desert and Tunnel. They use the same final surface builder. The scan checks finite heights and rock normals, ownership of fractional contacts, and the final surface under Railroad review pin 243c9a25. It also checks the slope through the marked face and the track bed between portals.

The second scan uses seasonal profiles and seeded guides to check final dry edges. See [the dry terrain scan](../cliff-audit/WORLD-ASSEMBLY.md#final-dry-terrain-scan). Compare a candidate rock conflict with the final placed profiles. An abrupt final change of elevation can be intentional. Inspect the actual join before editing an asset.

Both scans approximate passability from xTile metadata. The whole-map scan uses the first animated frame and synthetic ground and water ownership. It omits per-save edits, live events, dynamic props and viewport-dependent draw ordering. Its totals describe the base layouts on disk.

## Rigid rocks

The default world scan checks each published rock instance against its source vertex array, ordered triangle pairs, panel data and published center heights. A mismatch fails the run. To inspect disagreements between neighboring rock placements, run this after the build above.

```sh
dotnet tools/world-audit/bin/Release/net8.0/WorldAudit.dll "$game/Content" --contacts Farm
```

Omit `Farm` for all layouts. The scan compares both endpoints of each shared edge segment after masking and reports the largest gap per pair to stderr. The TSV stays on stdout. An open contact is a lead for inspection. Check the layer, intentional drops and foreground trim before changing a shared model. A clean dry-ground count alone cannot certify rock joins.

### Railroad and Forest regression checks

Run the following subset with native maps to reproduce the joined-edge checks.

```sh
dotnet tools/world-audit/bin/Release/net8.0/WorldAudit.dll "$game/Content" --fingerprint --overlap --contacts Railroad Forest Forest-IceFestival Forest-IceFestival2
```

At both outer Railroad columns the audit compares both endpoints of every edge segment across nine joins, including rows 46 and 47. It checks that the roof is raised, the track stays walkable, and a ray below the roof is clear. In Forest and both Ice Festival layouts, nine columns of continuous rock must meet both landings exactly two rises apart. This checks 2,592 endpoint comparisons per layout. Each layout is also rebuilt through a cropped window with the location names removed, retaining native tile data. Surface heights, faces and supports must still match the full view. These checks exercise terrain geometry before the game draws sprites or lights.

## Adding a survey

- Identify the location from native layers, then supply landings, changes of direction, openings and measured crest and toe positions. The Railroad uses `Terrain.SurveyWriter` for these inputs.
- Fit a long rock span with `RockSection`. A known wall plane can use `FromFront`. An unpinned face uses a common pitch and spends excess painted rows on short shoulders. Keep the guide axis at subpixel precision. Vary the painted endpoints independently so a noisy silhouette does not bend the interior.
- Send bank, ramp and wall contacts through the shared builder. Replacing a patch must also retire the previous detail. A level change between stacked decks, a passage and the ground below still needs separate physical support.
- Add regression checks for the winning source and physical shape as well as the game projection. Compare the marked angle in at least two overlapping crops.

In a 3D scene open **X → Graphics → Inspection views → Surface source**. Point at a surface in play or orbit to inspect the tile, hit height, owner, terrain shape, input stage, projected terrain height and foot support. Fractional patches also show their contributing method. The terrain under a sprite can have a different height from the hit on the sprite.

## Stair placement

Pass `--fingerprint --overlap` after the Content folder. The scanner compares every disputed flight pixel in the full map with a fresh build in one of four overlapping windows. Add `Farm_Mining` to limit it to Hill-top Farm. Add `--claims` to write each decision to stderr with map, pixel, winner, precedence and rejected source. Stdout remains a comparable TSV.

Native sprite landings and treads outrank a fitted incline, which outranks the initial ramp estimate. These ranks apply only to competing stair placements. Water, portals, turf and other finishing passes have their own semantics. The ordinal of a build stage and the names of methods never decide a winner.
