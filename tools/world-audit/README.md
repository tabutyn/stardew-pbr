# Whole-map terrain audit

## Terrain review from febf72b through 438190b

Run the Release world audit against local game Content with `--architecture --identity --surfaces --joins --overlap --fingerprint`. Use `--contacts --crossings` for a closer look at a smaller group of layouts. Keep the JSON lines from stderr and the layout fingerprint table from stdout separately. Compare lost contacts by map and **both** endpoints. The set of measured edges changes as more rock is recognized.

| Measurement | Before | After |
| --- | ---: | ---: |
| Dry steps across 259 layouts | 270 | 145 |
| Dry steps across 272 seasonal runs | 636 | 496 |
| Rock and ground edges meeting during assembly | 20,731 | 22,168 |
| Of those, separated after publication | 590 | 114 |
| Landings with a final discrepancy above 0.01 source pixels | 7 | 1 |

Of the original lost contacts, 525 cleared and 65 recur. Another 49 are newly flagged. A change in eligibility can expose an existing error. The 790 window comparisons matched the full builds at all 156,077,056 compared samples. A consistent result can still have an incorrect shape. The surface checks found 131 crest separations, 643 wall separations and 51 folded ground warnings. These can overlap. They include seams already present at assembly and need inspection from both sides.

A separate crossing check covered 23 layouts. Twelve contained sampled wet deck or adjoining water tiles. All 176,128 isolated samples agreed with their full layouts within 0.000001 source pixels. This verifies crop consistency only. In particular, check foreground water boundaries separately.

### Reproduce the visual comparisons

In Sprite Atlas, compare the native 2D composite with the terrain surface at game pitch, both obliques and a high angle. Use the same map point, season and camera request for each revision. Terrain-only renders omit independent buildings and foliage. Inspect the occluded terrain as well. These coordinates are **test observations** and must stay out of placement rules.

- **Railroad, summer.** Look southwest from the west tunnel at the level yard and follow the rim around the corner near (1,57). Compare the northwest return near (4,13) for daylight at its foot. The eight additional measured landing tiles (3,38), (6,35), (31,8), (32,9), (33,10), (66,38), (67,39) and (68,40) bring the landing count to 116. All seat within tolerance. All 733 measured rock and ground contacts survive publication. Independent checks still flag 25 wall separations, three crest separations and three folds.
- **Forest, spring.** Compare the open stone seats in the ordinary layout with the timber between them in the festival layout near (62,18). Verify the stone course behind the boards and the narrower shelf below. Check the small remaining opening on the cove tip near (44,30) and the upper grate next to the stairs near (95,101). The ordinary layout went from 27 to nine lost contacts. Six newly flagged contacts are near the stepped pools. Inspect the small squares on the rock between the falls.
- **Wet boundaries.** Inspect the rectangular water patches behind foreground art on the beach farm (30,80) and the western island (88,89), the two upright planes in the northern island channel (31–34,55), and the gap upstream of the ranch waterfall (8–9,5). Trace the continuous water surface, its banks and the covering layer independently before changing any socket. The remaining landing error is on the mining farm at (3,22).
- **Location dependencies.** Hiding the downstream location identity changed 10 layouts including Forest, Mountain and Town. The other 249 matched with the existing native inputs. Earlier classification and asset selection still need separate review.

Use `--identity` to isolate location-dependent terrain rules. The second build retains the classified native sprites, map layers, farm capabilities, rise and gorge input. It hides the name and asset path from the terrain reader and disables the Forest bluff hint. The JSON report counts differing heights, support underfoot, face and water classifications, with the first affected source pixel and largest displacement. Any difference fails the three farm layouts formerly controlled by drawn perimeters or hardcoded floor seeds. Other differences are leads for investigation. The comparison does not test upstream sprite classification or prove that a matched model looks right.

For seasonal grass, `cliff-audit --final` reports the number of dry samples changed by the turf pass and their maximum absolute displacement. Compare this with the bare ground, original composite and both oblique views before retiring a terrain rule.

Pass `--crossings` to compare each native timber deck tile and each adjacent wet tile in isolation with the full map. The report includes the tile count, sample count and maximum absolute error. A change to plank coverage, water occupancy or shore presence fails the run, as does a height or bank vertex change above 0.001 source pixels.

The optional `--surfaces` pass emits JSON on stderr for each full layout. It checks the selected native pieces for missing returns, lost turns, mismatched rim and diagonal sockets, wall classifications on boulder art, and grass hidden under a lower layer. For rejected elevation relationships the pass compares both endpoints of each exposed landing texel after grading. A landing edge differs at both endpoints of at least one texel. A landing corner differs at isolated endpoints. A flagged dry step, landing or explicit height reservation needs inspection, since none alone establishes a hole. Compare with `--overlap` to check that partial captures retain the same contacts.

`Folded ground` measures dry ground at the final indexed corners. For a one-pixel move down the original map, the physical distance along the ground plane is `1 + zSouth - zNorth`. A zero run is vertical. A negative run turns the surface back underneath the preceding row. The reported size is the greatest reversal in source pixels on that tile. Water, bridges, structural stone and stairs have their own contracts. A diagonal pair with offset sockets passes only if all sixteen edges meet the same way or both endpoints of each edge have physical side support.

### Exposed crest and landing audit

`Crest separation` measures the largest vertical mismatch in source pixels where the top of a rigid face meets dry ground. It compares both ends of each exposed segment in the published mesh. This includes contacts that were already open before publication. A flag can also mark two separate ledges at a shared screen coordinate. Check the native layers, overhead plan and oblique views before changing the asset or its seat.

The `Wall separation` diagnostic examines the shared edge between consecutive rows of rock within a course. A repeated middle sprite can be seated one row too low even though the regional levels agree. Both ends of a visible segment must separate to trigger the diagnostic. It skips the transparent part of a doorway where the path is visible. A returned side can cover a gap, so inspect the flagged seam in both oblique views before changing its structural height.

For a short return, trace its north socket and the matching side edges all the way to the turn. Keep each stone rigid. A nearby low field may constrain the slope approaching the turn without pulling down the joint between two crest pieces. Inspect Island Farm (49–50, 5) overhead for an opening in the grass, Hill-top (21–26, 17–22) at a low angle from the water, and the Four Corners stepped edge (44–45, 48–56) from both sides. Check the continued path beyond each turn separately. A correct top edge alone cannot establish that the bottom of the next course is seated.

### Cutaway shore and landing checks after `623fa5e`

A field at a rock corner meets the upper edge of its baked return even if the last visible texel is on the lower side. At a wet landing compare the exposed bank with the actual pool. An overlaid front wall can reveal a different rim through its cutout. Check the visible layer, its real lower socket, and the continuation of its floor and backing in orbit. The lower rim must match the native source, the adjoining painted port and the front wall's seat.

Useful views in the local Atlas include the short Forest diagonals at (1,44) and (4,50), the pool at (39,29) on Island_Secret and the diagonal wet corners at (4,78) and (3,81) on Island_N. Compare the native image, the game projection and the reverse oblique view. The hidden bed must stay behind the ledge, with no daylight through it. A missed contact in `--joins` measures a surface changed after assembly. An edge that was already open at assembly needs a separate geometric check.

### Connected rims and landings after `5402cad`

The western side and the south return meet the same unbroken field. Previously the last six frames dropped from 104 to 56 in eight-unit increments to meet an ordinary corner. The complete rim now keeps 104 in the native Railroad case. Its dirt floor stays at zero. Mirrored synthetic layouts test three different rises without tracks.

A rock and its neighboring stone can end at distinct heights at the same projected corner. The soil keeps the two incident edge values. `--overlap` reports `rawSteps` before checking the retaining stones. A split counts as supported only when the union of the published faces covers the entire contact. There are seven such differences on Railroad and five on Forest. Neither has any unsupported dry step. All 108 Railroad and four Forest landing pairs agree at assembly and after publication. These checks are independent of the other neighboring rock tests, which include intentional drops.

Across 259 layouts, landing mismatches decreased from 44 to seven. One remains on Farm_Mining and three on each Flower Festival layout. No new unmatched pair appeared. The 790 overlapping windows agreed across 156,077,056 samples. Across 272 seasonal replays there were 636 dry steps in both builds. Rock steps fell from 15,608 to 15,472, with a one-step increase per season on each Flower Festival layout. No turf or cap join failed.

Run `node tools/sprite-atlas/check-orbit.cjs PORT` on the local native reviewer. The regression compares fixed rectangles inside the cliff and tunnel silhouettes, excluding the open map border. The two Railroad crops went from 12,452 and 362 background pixels to two and zero. The Forest crops went from 4,098 and 1,583 to four and one. The additional opposite view at the east tunnel had zero. The test rejects continuous openings and reports the remaining isolated misses. These are rendered samples, distinct from the contact measurements.

### Terrain and material verification at `9314b48`

The native run checked 259 layouts. Across 790 overlapping windows, all 156,077,056 compared samples agreed on terrain height, support, ownership, instance, form and water. The diagnostics returned 270 dry steps, 48 landing corners and 16 rims on explicit heights. No landing edges, open return predicates, lost turns, missing turf or boulder-as-wall findings remained. This verifies those specific conditions. Views toward a portal and between neighboring columns can still reveal gaps even with a complete set of return pieces.

Comparing with `ac4a7b4`, the 272 seasonal replays had 636 dry steps (previously 644) and 15,608 rock steps (previously 17,976). Neither count rose on any replay. Unmatched neighboring rock pairs in the contact log went from 538 to 383 on Railroad and 615 to 553 on Forest. These counts include intentional drops. The separate final landing audit went from 38 to 44 mismatches. Railroad now exposes 108 local landing comparisons, up from 55, with eight disagreements at isolated endpoints, up from two. It retained all 674 already-aligned contacts from assembly through publication. Check the end vertices of connected rigid parts before changing any more floor grades.

### Reproduction

Run from the repository root with the installed Stardew Valley and SMAPI assemblies in `$game`. Use local game content. The checks do not launch SMAPI or read a save.

```sh
dotnet build tools/world-audit -c Release -p:GamePath="$game"
dotnet tools/world-audit/bin/Release/net8.0/WorldAudit.dll "$game/Content" --surfaces --overlap --joins > layouts.tsv
dotnet run --project tools/cliff-audit -c Release -p:GamePath="$game" -- "$game/Content" --final
```

On macOS, use `"$game/../Resources/Content"` when the assemblies are in `MacOS`. Run the scanner DLL with an x64 .NET runtime when the installed MonoGame assembly targets x64, including on Apple silicon.

Append exact asset names relative to Maps, such as `Railroad Desert Tunnel`, after the Content argument on the second line for a focused run.

Use [the architecture audit](ARCHITECTURE-AUDIT.md) to compare full maps, overlapping game capture windows, supported surfaces and indexed terrain coverage. Pass `--architecture` for diagnostic JSON records on stderr. An optional `--role=outdoorsTileSheet#518=Wall` exercises a role input in memory without loading or changing saved choices.

Add `--joins` to inspect all four sides of each structural tile adjacent to ground, including accepted level relationships. For every initially flush border the scanner compares both ends of all 16 texel edges with the final `GroundEdge` vertices. The JSON on stderr lists the two tiles, maximum vertical gap and writers at the worst sample in `lost`. Use `--architecture` alongside it for a separate comparison of the upper and lower landings of disputed links. Inspect wet edges and stair transitions before interpreting a difference as a gap in the mesh.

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

On Railroad all 202 instances of #518 rise. 201 retain the original body and one uses an end profile. The HTML check exercises an oblique pick at (1, 42), changes #518 to Ground, checks that all 202 placements clear and restores the exact frame. The 272 seasonal passes recorded zero dry steps on Railroad and Farm. Forest had seven each in spring, summer and fall, zero in winter. The separate Railroad rock scan still flags 585 neighboring pairs, including intentional offsets and potential seams. The four borders at the selected stamp match.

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
