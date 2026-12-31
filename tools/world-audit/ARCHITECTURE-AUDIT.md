# Where terrain still changes after placement

Audit of `55a4222` using the installed map and sheet data. Only the offline diagnostic changed. The game, catalog, saved edits and review state remain untouched.

## What to fix first

1. **Resolve rock, land and shore ownership before cropping.** Publish a map-wide description of the layers, then select visible pieces from that description. A camera move must leave support and contact geometry invariant. Rebuild a connected region when its actual inputs change.
2. **Use effective roles as the sole input to terrain placement.** A stored role equal to the native role must yield the same instance IDs, poses, occupied panels and sockets as clearing the edit. Reclassifying one stone must not bypass connection checks for an entire column.
3. **Solve height constraints together.** Give hard constraints such as paired track supports, landings and a continuous wall's sockets priority over inferred connections. Record rejected links with the source and reason. Grade walkable ground between fixed contacts. Keep physical relief in the reusable asset.
4. **Keep source identity through publication.** Select visible triangles from each source body. Preserve its sculpt on turns and ends. Track a terminal outcome for every proposed structural layer, including occlusion, rejected candidates and delegation to another named surface.
5. **Migrate procedural wall generation by asset family.** Start with the tunnel and desert face families. Keep art recognition in the input adapter. Retire site-specific height writers only after comparing original-angle coverage, rotated surfaces, underside openings, pick depth, support and shadow hits.
6. **Compare the reviewer with the game at the final triangle level.** Use the same input normalization. Report the visible part's geometry and ownership. Keep native drawing order as a material or coverage decision, without changing physical contacts when the camera rotates.

## 1. A camera boundary changes the world

The standard `--overlap` test checks disputed staircase pixels. The new `--architecture` scan compares height, foot support, face, ramp and open-water state at every tested point with a tolerance of 0.001 source units. It also tracks indexed tile participation separately. The five camera centers use [MapWindow.Around](../../src/World/MapWindow.cs), deduplicate equal windows and exclude a 128-pixel margin along each cropped edge. Coordinates below are zero-based world source pixels.

Of 259 layouts, 35 exceeded a capture dimension. The 141 distinct cropped views produced 194,945,024 comparisons with full maps, including 34,878 differences. Comparing each subsequent observation directly with its first cropped view gave **15,714 differences in 108,248,576 comparisons**. Multiple views can count the same position.

| Layout | Direct disagreements | Example | Window origins | Height in first and second view |
| --- | ---: | --- | --- | --- |
| Island_N | 366 | (112, 1136) | (0, 0) and (0, 160) | −5.815 and 112.313 |
| Forest-IceFestival | 7,674 | (1263, 960) | (0, 0) and (384, 640) | −8 and 0 |
| Forest-IceFestival2 | 7,674 | (1263, 960) | (0, 0) and (384, 640) | −8 and 0 |

In a separate diagnostic copy I traced those first two positions before [BuildBanks](../../src/World/Water/Banks.cs#L261). One view saw temporary height 0 at a dry walkable cell. The other saw 60 from a course on Island North or a landing in the festival. The bank fallback requires a zero elevation and no existing face. When it claimed the dry pixel, [ProjectLandscape](../../src/World/SpriteTerrain.cs#L309) skipped the planned surface. At the Island North point the two foot support values were −3.815 and 112.313. On the festival layout, disabling the local walk solver in a diagnostic copy made both results sink. That experiment isolates one dependency and would be a poor fix.

[Terrain](../../src/World/Terrain.cs#L578) chooses an assembly path using the tiles in the current crop. The mixed path can also run [WalkLevels](../../src/World/WalkLevels.cs#L82) and local course inference. The mixed-mode flag changed in 24 windows. Those 24 had zero sampled height or form disagreements. This flag alone does not explain the failing cases.

A separate stress test divides each layout into quarters with eight tiles of padding. It compared 156,077,056 points across 790 smaller windows and found 204,095 differences across nine layouts, including 179,824 on Island North. The other layouts were Farm_Combat, Farm_FourCorners, Farm_Mining, both Forest flower and ice festival variants and Island_S. Railroad and ordinary Forest stayed stable here. Railroad fits in one game-sized capture, so only the smaller stress windows exercise cropping there.

## 2. A redundant role can break a wall

On stock Railroad all 202 sources for outdoor #518 had published rising bodies. The test at AlwaysFront tile (1, 42) passed. Supplying the same Wall role explicitly at the input boundary triggered the existing disconnected-edge assertion at source pixel (16, 672). In an isolated trace, the placement's Z offset changed from 46.50 to 46.25.

[SpriteTile.Get](../../src/World/SpriteTile.cs#L20) returns the original asset for an identical role. [TerrainSpriteMap.Assigned](../../src/World/TerrainSpriteMap.cs#L77) checks whether a key exists. [ConnectSpans](../../src/World/CliffSpan.cs#L55) skips a whole candidate column if one owner is assigned. The same distinction affects isolated toes and corner fillets in [SpriteLandscape](../../src/World/SpriteLandscape.cs#L165). The browser [clears an edit when restoring the default](../sprite-atlas/orbit.js#L273), and the local role file had no #518 override. The explicit-input failure demonstrates a defect in the accepted data contract. It does not establish the cause of an earlier screenshot.

## 3. The wall test measures rise but omits the structural angle

The current test checks positive rise, expected model identity and border agreement. In the [30° physical frame](../../src/World/Reconstruction.cs#L11), stored elevation is multiplied by 1/√3. The #518 center section drops 15.5 stored units over 16 source rows. Its horizontal run is 0.5 and physical drop is about 8.95. Its endpoint chord is **86.8° from horizontal**. Individual sculpted facets may have different angles. A vertical structural frame would have zero horizontal run. Check that invariant on the structural attachment plane independently of individual stone relief.

The [region solver](../../src/World/SpriteLandscape.cs#L995) assigns a field when just one endpoint of a relation is known. It skips a relation once both endpoints have levels. [Track supports](../../src/World/SpriteLandscape.cs#L265) then reset selected fields to zero. I counted unique proposed (high, low, courses) relationships where `levels[high] - levels[low] != courses` in a temporary instrumented build. Among 382 relationships across 36 layouts, 129 differed before track anchoring and 162 afterward. Railroad accounted for the full increase, from 49 to 82 of 106. These are competing hypotheses before final seating. They are neither counts of physical holes nor proof that the rails should move.

The [span pass](../../src/World/CliffSpan.cs#L82) runs after grading and landing joins. It chooses a median or track seat. Ordinary double courses use two 54-unit rises. The long-span formula gives 116.25 units for eight rows. They apply to different candidates. A shared solver should explain where each measured rise is allowed, and revalidate every affected edge after placement.

## 4. Source identity is lost at more than one stage

* Across the 259 layouts 27,901 tile positions had a candidate barrier. 27,111 had a resolved barrier in the landscape. The remaining 790 include possible intentional trim and hidden material. [PublishedRocks](../../src/World/PublishedTerrain.cs#L18) enumerates resolved barriers. It cannot explain why a source was dropped earlier. These counts describe positions. On Railroad the three filtered positions are AlwaysFront #317 at (31, 9), (32, 10) and (33, 11). The [clear-marker rule](../../src/World/SpriteLandscape.cs#L324) permits this collision stamp to constrain connected ground without an exposed riser. Do not assume every missing stamp is a hole.
* Of the proposed rock pieces without indexed draws, 941 were labeled shore and 30 explicit height. [Exclusion](../../src/World/PublishedTerrain.cs#L44) can classify a whole tile from one wet pixel. In [SpriteTerrain](../../src/World/SpriteTerrain.cs#L282) a reserved pixel clears the whole-tile eligibility flag. Surviving pieces can still become ground patches. Comparing all four Y and Z corners of each proposed panel with [GroundEdge](../../src/World/GroundEdge.cs) found 40 pieces with all matching panels, 439 partly matching and 492 with none. An opening or deliberately covering surface can explain a mismatch. Require a named owner and mask for each displaced panel before treating a mismatch as a defect.
* The Railroad #518 at (2, 44) gets `rightEnd/116`. The [baker](../terrain-bake/Program.cs#L94) keys these end bodies by side, length and row. It calls generic relief with frame −1. The original sculpt identity is lost even though the source label survives. This differs from a rigid connector that preserves the source body.

## 5. Legacy geometry still ships

[LayoutFor](../../src/Game/Maps/MapTerrain.cs#L670) selected 34 Outdoor, one Town, one Forest and 223 Legacy layouts. Most Legacy layouts had no tagged faces. Tunnel and Desert accounted for 203,450 face pixels, entirely outside the indexed terrain path. The writers were FitTunnelWalls (102,400), DesertRockCourse (83,048), MesaCourse (9,362) and StoneRow (8,640). Other large contributors include FitMeadowlandCliffs (46,752) and FitBusStopBluffs (16,271).

Across the full set 329,163 of 5,098,946 face pixels fell outside tiles marked instanced. [Instanced](../../src/World/SpriteTerrain.cs#L218) is tile-level. This count does not prove every pixel on a marked tile belongs to a rock triangle. [WorldModels](../../src/World/WorldModels.cs#L184) uses both indexed terrain and the non-liquid patch geometry. The evidence points to competing inputs before publication. It provides no evidence of a separate replacement shadow mesh here.

## 6. Review and verification gaps

The [live capture adapter](../../src/Game/Maps/TerrainSpriteCapture.cs#L14) reads actual location and festival state. The [atlas scanner](../sprite-atlas/maps/Program.cs#L12) infers layout from files, and [Preview](../sprite-atlas/maps/Preview.cs) builds a synthetic frame. [AtlasServer](../sprite-atlas/maps/AtlasServer.cs#L56) takes its panel count from the drawn piece, but reports top and bottom from the complete asset's center column. A clipped piece can have different bounds. [Orbit](../../src/Rendering/Orbit.cs#L1097) still contains special view-dependent visibility rules for bridges, crowns, shrubs, maze and warehouse content. Test these at the native angle and a small rotation before retiring those rules.

### Reproduce locally

Use installed game content. The diagnostic preserves the existing TSV on stdout. On stderr, lines beginning with `{` are JSON. A record with `area` gives the game-sized view, `pair` gives the largest direct camera difference and `at` gives the largest difference from the full map. Other records summarize the padded stress windows, missing draws and skipped candidates. Mismatches are measurements. Existing assertions still control process status.

```sh
dotnet build tools/world-audit -c Release -p:GamePath="$game"
audit=tools/world-audit/bin/Release/net8.0/WorldAudit.dll
dotnet "$audit" "$game/Content" --architecture --overlap --fingerprint > layouts.tsv 2> architecture.log
dotnet "$audit" "$game/Content" Railroad --contacts
# Expected to fail on the audited revision. The input lives only in this process.
dotnet "$audit" "$game/Content" Railroad --contacts '--role=outdoorsTileSheet#518=Wall'
```

The panel, source and capture comparisons run in the new diagnostic. The intermediate graph and pre-bank traces used a separate instrumented copy. All 259 baseline geometry fingerprints matched the uninstrumented run. The scan reads native XNB files, uses synthetic ground and water owners and approximates passability. An actual SMAPI replay remains necessary before resolving a player note. No save, launch or in-game visual approval was involved.
