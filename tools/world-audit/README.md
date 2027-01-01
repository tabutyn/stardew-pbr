# Whole-map terrain audit

Run from the repository root with the installed Stardew Valley and SMAPI assemblies in `$game`. Use local game content. The checks do not launch SMAPI or read a save.

```sh
dotnet build tools/world-audit -c Release -p:GamePath="$game"
dotnet tools/world-audit/bin/Release/net8.0/WorldAudit.dll "$game/Content" > layouts.tsv
dotnet run --project tools/cliff-audit -c Release -p:GamePath="$game" -- "$game/Content" --final
```

On macOS, use `"$game/../Resources/Content"` when the assemblies are in `MacOS`. Run the scanner DLL with an x64 .NET runtime when the installed MonoGame assembly targets x64, including on Apple silicon.

Append exact asset names relative to Maps, such as `Railroad Desert Tunnel`, after the Content argument on the second line for a focused run.

Use `--ownership --fingerprint` for a geometry and attribution table on stdout with per-layout diagnostics on stderr. Each position must have a single published owner. The audit fails if the builder omits a position or publishes one twice.

- **owners**, **duplicates** and **missing** count publication callbacks, repeated indices and gaps.
- **overlaps** counts positions with accepted inputs from multiple surface families after datum initialization. These can include useful support below the visible surface. **native** counts how many of these finish with a sprite. Analytic courses are sampled on demand and only published on exposed ground.
- **mounted** counts local banks and beds that follow a landscape elevation offset. The bank retains its profile and ownership.
- **rejected** counts individual proposals declined by the priority and coverage rules. Several proposals can target one position.

Use `--physics` for comparisons across changes in attribution. It omits the source ID from the digest and includes floor and foot support, shore distance and both ground edges alongside heights, bed, surface flags, corners and face normals. Compare the digest column separately from the source list. Use `--overlap` to compare disputed flight positions in full maps and cropped windows.

In the Sprite Atlas, click the orbit surface and hover over the canvas to see the source, candidate, published contributor, bank offset when applicable and floor height. The support and declined lists summarize the whole selected tile. Only an Atlas build collects those tile masks.

## Checking installed interiors

See the [interior review](INTERIOR-REVIEW.md) for the assembly rules, measured coverage and remaining limitations.

Build WorldAudit and the [hosted Sprite Atlas](../sprite-atlas/README.md) from the same checkout. Set `content` to the installed Content directory. Start the Atlas on the same content before the second command.

```sh
dotnet tools/world-audit/bin/Release/net8.0/WorldAudit.dll "$content" --interiors > rooms.tsv
node tools/sprite-atlas/check-interiors.cjs rooms.tsv 47831 --fixtures
```

The scanner identifies rooms from installed sheet families, map properties and shared-sheet inputs. It includes renovation and spouse fragments. The separate terrain scan covers the mine layouts. The room scan checks source coverage in the full embedded library, then replays the first animation frame of each native stamp. For every distinct source and placement role it renders an isolated view and checks ownership. Completely transparent stamps and translucent overlays are counted separately.

**Walls** counts individual upright sprite placements. **Trim** counts perimeter pieces, including cutaways. **WallSeams** compares adjacent wallpaper vertices in world space. **WallFeet** checks the last opaque wallpaper row against a floor tile. **ExposedFloorPixels** counts the visible floor samples below those rows, checking their height, normal, visibility and published triangles. **GameRaised** and **OrbitRaised** count surface samples above two units in the two cameras. The base FarmHouse has 30 wall sprites, 47 wallpaper seams and ten foot contacts with 480 exposed floor pixels. The scanner compares each fitted kitchen model with the complete source mask, including pixels hidden by another layer. It also checks the seat against the wall course.

The interior scan tests each registered fixture against the other placed fixtures and the actual wall and trim columns. A shared contact is legal. Overlaps of at least half a pixel in sampled solid intervals, missing assigned paint and geometry outside the source mask fail the scan. Visible floor paint on a compound stamp is counted separately. These checks cover placed assemblies on the installed layouts. They do not certify unregistered drawings or save-specific furniture.

Use `--room-fit` with `--interiors` for one tab-separated `FIT` diagnostic per fixture on stderr. Each line lists the map, model, source cell, size, depth bounds and level, painted, extra and missing pixel counts, occupied and supported column counts, then intersecting owners. Wall-mounted and elevated fittings can have no floor contact. Inspect these from the side. For freestanding models the scanner verifies the physical outline against source alpha after undoing only the placement translation. Each `OUTLINE` row reprojects the installed physical triangles independently of the painted contact mask. After the map, model, cell and size, the last three counts are pixels in common, outside the native silhouette and missing from it. Use those differences to prioritize visual review. Placement against a wall and the inclusion of floor shadows in the source can change these counts.

With `--fixtures`, use a regenerated Sprite Atlas study from the same build. The check opens every registered fixture member through the local renderer and compares the placement key and rendered pixels for the whole assembly. Run without that option for the shorter room comparison.

For timber interiors with wallpaper, the scan compares the occupied area of each published cap against its source band, excluding the black matte. It checks the 3D connections between adjacent bands, the first physical side after a cutaway, the wall position beneath each painted header and the material sampled on the hidden faces. The counts are printed to standard error. Synthetic tests also cover the paired elbows and the three translucent rows below the divider.

The second command renders each reported map through the hosted Atlas and compares its counts and geometry fingerprint. The fingerprint includes source IDs and layers, ground corners, model vertices, shadow participation, placements and pixel owners. It applies a temporary Surface to Wall correction to FarmHouse1 and verifies that clearing it restores the original fingerprint. The check uses request-local choices and leaves saved decisions intact. The checks use installed maps. They cannot certify the visual interpretation of every tile or the state of a renovated player save.

### Rebuilding the interior library

Run the offline extraction after changing source coverage or trim geometry. Use the same runtime as the scanner. Rebuild the mod, WorldAudit and Sprite Atlas afterward so all three embed the new library. Regenerate the Atlas bundle to refresh the room role lists. Keep installed textures and generated HTML local.

```sh
dotnet tools/world-audit/bin/Release/net8.0/WorldAudit.dll "$content" --bake-interiors src/Content/RoomSprites.bin.gz
```

## Reading the results

The first scan loads each nonlocalized map, classifies its layers and tile properties, and checks the published terrain at every source pixel. The columns report the map, input layout, projected pixels, rock face pixels, ramp pixels, water receivers and contributing stages. `Legacy` is the name of the metadata input for maps without a recognized landscape assembly. These include the Desert and Tunnel. They use the same final surface builder. The scan checks finite heights and rock normals, ownership of fractional contacts, and the final surface under Railroad review pin 243c9a25. It also checks the slope through the marked face and the track bed between portals.

The second scan uses native tiles and seasonal profiles to check final dry edges. See [the dry terrain scan](../cliff-audit/WORLD-ASSEMBLY.md#final-dry-terrain-scan). Compare a candidate rock conflict with the final placed profiles. An abrupt final change of elevation can be intentional. Inspect the actual join before editing an asset.

Both scans approximate passability from xTile metadata. The whole-map scan uses the first animated frame and synthetic ground and water ownership. It omits per-save edits, live events, dynamic props and viewport-dependent draw ordering. Its totals describe the base layouts on disk.

## Rigid rocks

The default world scan checks each published rock instance against its source vertex array, ordered triangle pairs, panel data and published center heights. A mismatch fails the run. To inspect disagreements between neighboring rock placements, run this after the build above.

```sh
dotnet tools/world-audit/bin/Release/net8.0/WorldAudit.dll "$game/Content" --contacts Farm
```

Use `--seams` to include contacts and log each mismatched segment with its pixel coordinates, direction (E or S), signed height differences at both endpoints and the two contributing instances. The counts include deliberate elevation changes. Inspect the published surfaces in orbit before classifying a mismatch as a hole.

Omit `Farm` for all layouts. The scan compares both endpoints of each shared edge segment after masking and reports the largest gap per pair to stderr. The TSV stays on stdout. An open contact is a lead for inspection. Check the layer, intentional drops and foreground trim before changing a shared model. A clean dry-ground count alone cannot certify rock joins.

[SourceAudit](SourceAudit.cs) starts with the classified stamps on each original layer. It checks the top structural owner, resolves overlapping alpha masks and compares each exposed source pixel with the published panels, including merged floor quads. The `stamps` line counts fully covered sprites as `masked`. Explicit height and shore reservations appear separately as `excluded` with their reasons. Missing, duplicated or substituted exposed pixels fail the scan.

For matching crest profiles the scan checks both endpoints across the full rigid edge before clipping. It checks the final ground again wherever both sides publish the original structural pixels. A broken rigid edge or a gap on a mutually exposed segment fails the scan. The `port` lines show differences where a cut reveals a second layer, stair, floor or opening. Inspect these separately from the broader `contact` list, which also includes intentional drops and unrelated adjacent rocks.

#### Crest migration on stock 1.6.15

The 259-layout run found 29,245 structural stamps in 36 layouts with indexed cliffs. Of these, 27,407 were exposed, 783 masked and 1,055 reserved (1,010 shore and 45 explicit height). All 3,699 matching crest connections passed. Of those, 3,477 had instances on both sides. All 46,397 mutually exposed segments agreed. In 109 pairs another surface or opening showed a different height elsewhere on the edge.

On the Standard Farm the scan follows Front #438 at (1, 6) through the adjacent layers. It checks 141 painted pixels over 115 Back #175 pixels. All 147 crest connections passed. The overlapping layers at (1, 22) and (2, 22) still expose different levels. Review those layers in orbit.

Relative to 143963cd, the broad rock contact list fell from 5,873 to 5,671 pairs (275 removed and 73 newly reported, including 41 with previously discarded sprites). The Farm went from 21 to 11. On Railroad the contact from (68, 28) to (68, 29) widened from 48 to 60 units as the upper run connected. Check the #416 to #441 transition separately. Use these counts to prioritize visual inspection.

### Railroad and Forest regression checks

Run the following subset with native maps to reproduce the joined-edge checks.

```sh
dotnet tools/world-audit/bin/Release/net8.0/WorldAudit.dll "$game/Content" --fingerprint --overlap --contacts Railroad Forest Forest-IceFestival Forest-IceFestival2
```

The Railroad fixture checks all exposed outdoor #518 faces for physical rise and validates the original 256-cell indexed body at (1, 42) on AlwaysFront. It compares both ends of every segment along all four borders, then rebuilds the isolated stamp from a crop. Across the two outer columns the audit checks rows 32–48 on the west and 40–48 on the east. It checks that the roof is raised, the track stays walkable, and a ray below the roof is clear. In Forest and both Ice Festival layouts, nine columns of continuous rock must meet both landings exactly two rises apart. This checks 2,592 endpoint comparisons per layout. Each layout is also rebuilt through a cropped window with the location names removed, retaining native tile data. Surface heights, faces and supports must still match the full view. These checks exercise terrain geometry before the game draws sprites or lights.

### Published placement checks

The scanner compares the solved layer list with actual draws in both directions. A missing rock needs an explicit reason. A substituted draw must come from the allowed terrain profiles. The `walls` line counts the front-facing Wall sources, including separate visible parts on overlapping layers. `structural` also includes crests, bases and returns. The categories follow the current roles and differ from older primary-layer counts.

The combined Linux run at `5270ab4` checked 259 installed layouts. 36 supplied indexed structural layers. The remaining layouts still have the general layout and surface checks. Across the 36, the renderer published 26,737 of 27,708 structural parts. Shore reservations accounted for 941 exclusions and explicit elevations for 30. These reasons explain precedence. Inspect the masked shoreline separately to establish whether each reservation is correct.

| Native layout | Wall parts drawn / proposed | Original | Baked variants |
| --- | ---: | ---: | ---: |
| Railroad | 715 / 715 | 534 | 181 |
| Mountain | 596 / 604 | 564 | 32 |
| Forest | 934 / 948 | 788 | 146 |
| Farm | 118 / 118 | 118 | 0 |

On Railroad at `5270ab4`, all 202 instances of #518 rose. 201 retained the original body and one used an end profile. The HTML check exercises an oblique pick at (1, 42), changes #518 to Ground, checks that all 202 placements clear and restores the exact frame. The 272 seasonal passes recorded zero dry steps on Railroad and Farm. Forest had seven each in spring, summer and fall, zero in winter. The separate Railroad rock scan still flags 585 neighboring pairs, including intentional offsets and potential seams. The four borders at the selected stamp match.

### Rigid turns and exposed shelf sides

The Linux run at `b2a4846d` compared the same 259 native layouts with `b2d7ff20`. Of the 36 with exposed rock, 29 had fewer edge segments with differing endpoint heights and seven had the same count. The total went from 71,345 to 57,357. These measurements include intended drops and comparisons against newly recognized stone. They count projected edges, so inspect a rotated view as well. An upright side perpendicular to the screen occupies no front-view pixels.

| Layout | Mismatched edge segments before | After | Pairs before | After |
| --- | ---: | ---: | ---: | ---: |
| Mountain | 3,895 | 1,845 | 291 | 154 |
| Railroad | 7,658 | 5,312 | 499 | 354 |
| Forest | 8,924 | 7,308 | 674 | 573 |

Railroad published all 202 instances of #518, with 192 original bodies and ten variants. Check the upper quarry, the two rows above the mine, the long rail wall and the west return in the Atlas. A dark mouth may be the native tunnel art. Check for exposed background beyond the art, displaced walls and ground showing through the overhead stones separately.

## Investigating a contact

Compare both source layers and the resulting world heights in a full map and an anonymous crop. Check whether terrain is visible through the mask and whether the underlying floor supports the object. Fix a recurring shape conflict in the [offline model library](../terrain-bake/README.md). A map name, painted guide or camera boundary cannot establish a missing rock.

The Standard Farm check compares both north entrance returns, the central path and the exposed grass at pixel (678,7). It also verifies that the covered Back 587 at (73,63) retains its own ground and compares all nine surrounding tiles against an anonymous crop.

In a 3D scene open **X → Graphics → Inspection views → Surface source**. Point at a surface in play or orbit to inspect the tile, hit height, owner, terrain shape, input stage, projected terrain height and foot support. Fractional patches also show their contributing method. The terrain under a sprite can have a different height from the hit on the sprite.

## Stair placement

Pass `--fingerprint --overlap` after the Content folder. The scanner compares every disputed flight pixel in the full map with a fresh build in one of four overlapping windows. Add `Farm_Mining` to limit it to Hill-top Farm. Add `--claims` to write each decision to stderr with map, pixel, winner, precedence and rejected source. Stdout remains a comparable TSV.

Native sprite landings and treads outrank a fitted incline, which outranks the initial ramp estimate. These ranks apply only to competing stair placements. Water, portals, turf and other finishing passes have their own semantics. The ordinal of a build stage and the names of methods never decide a winner.

## Terrain migration results

The Mac integration branch used `8f233ae` as the starting point and incorporated the Linux connected-support changes at `673f2c1`. The removal of saved drawing inputs alone left all 259 layout fingerprints and 272 seasonal reports identical to the integrated checkpoint `fe8084d`. The old drawings remain available for comparison.

- Standard Farm now uses outdoor course detection. Its nine connected fields come from native tiles. Removing the synthetic rock reduced the published layer count from 415 to 414 and the open rock pairs from 48 to 47. The full Farm replay matched 1,331,200 projected samples, 92,416 overlapping samples and 896 landing edges. Each season had zero dry steps. The raw jump count including rock edges rose from 3,495 to 3,519. Inspect the remaining contacts in orbit before resolving pins.
- Beach and Riverland Farm expose the same Front cap over water at different positions. The scan compares all 256 pixels to the atlas on both maps. It excludes 219 solid pixels on each. Removing the Four Corners height override changed the stage attribution. Repeating the comparison without the stage ID matched every sampled height, bed, flag, corner and normal.
- Railroad matched 576 endpoints across the two outer returns. Forest rock pairs with disagreements fell from 946 to 757. Ice Festival dry steps fell from 46 to 6 and 44 to 7. Compared with `fe8084d`, including rock drops raised the two festival edge counts from 15,441 to 15,510 and 15,296 to 15,459. The Flower Festival variants and SewerClean also need a visual pass. Seasonal checks found no new grass breaks.
- The scanner recorded the Landmark stage on 13 layouts. That count covers published contributions in this scan. It excludes other code paths such as capture, water and object placement. Railway station geometry, sewer approaches, Town water and island structures still have region-specific inputs. Convert these with paired native and translated fixtures, preserving deck clearance, support and shore coverage.
- Four optional local captures failed on both `8f233ae` and this branch. The Backwoods south steps, Forest west steps and Town central steps reported 5,066, 1,547 and 5,444 gaps respectively across six angles. Mountain failed its repeated middle-stone socket test at column 8. Keep the checks active. Repair the underlying assets or their classification without adding camera-dependent walls.
