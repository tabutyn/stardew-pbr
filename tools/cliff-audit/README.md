# Cliff and base coverage

Use **X → Scenes → By topic → Cliffs** or **By place** to reach an available formation. Live locations keep their characters, map geometry and interactions. Return to the panel to choose another location.

## Finding a frame

Search [coverage.json](coverage.json) under `nativeReview.springGuide` for a review ID, such as `cliff:outdoorsTileSheet:371`. Each group lists a map and the name of a nearby stop. [CliffVisits.json](../../src/CliffVisits.json) gives the stop order and coordinates. Next review sorts destinations by review priority while the topic list stays in map order. Notes stay attached to the clicked location and approvals use the frame revision in [sprite-inventory.json](../../sprite-inventory.json).

The recorded stops span 39 original layouts. The scanner can also compare two alternate wave frames and two layer cutaways exposing nine covered frames. Those variants are offline measurements. Only the corresponding native layouts are travel destinations. The compact formations in the tests exercise joins with controlled inputs.

## What the scan found

The Stardew Valley 1.6.15 scan read 259 base layouts, including festival variants, and 116 textures under `Content/Maps`. All 919,629 frame references resolved. It skipped 188 localized copies. The scan stores IDs, map names, sample positions and counts. It ships no game artwork.

| Outdoor cliff combinations | Four regression fixtures | Stock layout tour |
| --- | ---: | ---: |
| Distinct combinations from crest to base | 15 | 60 of 60 |
| Different frames in those combinations | 51 | 84 of 84 |

The 60 combinations occur 3,307 times across the scanned maps. Each has at least one complete example in a review copy. The profile test fits each combination in every season. `outdoor.profiles` gives the nearest stop and foot coordinates, in addition to the first occurrence across all maps. The distance is the larger of the two tile offsets.

Ten northern-edge profiles cover 190 placements where the map ends above the upper wall paint. Their contours use only the three visible rows, anchored to the existing wall and lower landing. See `outdoor.northEdges`. The clean sewer forest variant has its own review stop at the northern rim. Spirit’s Eve has a stop where those same diagonal frames appear away from the map edge.

The grass-edged returns appear in nine atlas contexts at 231 stock placements. Turf width is measured independently from the stone. The return and cap profiles are fixed in the terrain library. The western Island rim includes a native return with its foot hidden below the next shelf. The audit lists that case with the other `outdoor.paintedReturns`.

The audit lists eleven paired three-tile cave mouths under `outdoor.caveMouths`. Each has a stop in its original layout. The shared fit follows the painted arch and neighboring landings, with a rounded recess and a light gap below its lintel. The Standard Farm entrance uses its existing authored cave geometry.

The Forest Sewer grate is fitted as a nine-tile inset with recessed gaps between raised metal bars, attached to the existing stone at its perimeter. The native Forest, the sewer cleanup overlay and both Ice Festival maps all carry the same stamp. Each has a review stop. `outdoor.sewerGrates` lists those placements, and `outdoor.gratePaint` records the two depth roles in each seasonal atlas. The neighboring five-row rock return has its own course profile.

On western Ginger Island, two partly submerged courses use the painted rock alpha to join an adjacent dry face. The sea remains level below the rock and between the fragments at its base. `outdoor.wetCliffs` records the native placement and review stop.

Run `--final` to compare all four published corners of each visible timber tread with the stair profile from the shared world builder. The `timber` field counts sampled pixels, `detached` counts failures and `firstTread` locates the first mismatch. A difference greater than 0.01 source pixels fails the run. This checks open-ended flights at the map boundary as well as stairways between two landings.

The Mountain trail has two courses whose upper rock row is covered by a second-sheet tile. `outdoor.coveredCourses` records both placements. The visible stone meets the covered row on the same face, and the foreground tree keeps its own geometry.

The Flower Dance terraces add two short profiles in 16 placements, recorded under `outdoor.shortCourses`. The two game layouts share the same fitted return and cove. The cove fit reads the full painted rock face across the tile joins, retaining the height of the nearby terrace and the original water plane.

The audit records 28 additional vertical sequences at 260 placements. It keeps the cave jamb and sewer variants in this list so their surrounding crest rows can be compared. All have stops in the native layouts. At Four Corners, Riverland Farm and Secret Grove, some wall courses use Buildings for collision trim and Front for the crest. Those exact same-sheet crests now count in the complete profiles. In `outdoor.otherStacks` a −1 means there is no tile on that sheet at that row. The separate `otherLayersOrPartialTapers` includes six incomplete Town and winter festival bends, a Mountain foreground return and three invisible path markers. Only the seven drawn cases belong on the review maps.

| Sheet family | Selectable frames |
| --- | ---: |
| Seasonal outdoor | 183 |
| Second outdoor, including the Summit | 157 |
| Mines | 151 |
| Island cavern | 88 |
| Desert | 59 |
| Compact caves | 22 |
| Volcano | 8 |
| Caldera carved rim | 32 |
| Bug lair | 6 |
| **Total** | **706** |

The Riverland shrine now includes both raised turf cap frames, 413 and 414, above the water. Secret Grove includes all nine placements of vine frames 697 and 729. The rock behind the vines meets the adjacent courses and uses the existing landings. Five added stops put both visible frames from each placement in reach during all four seasons.

The Skull Cavern entry and Witch’s Cave now have stops inside their original rooms. Skull Cavern adds 23 door and shrine frames. Both rooms use the original floor and stone across the whole map to anchor the fitted walls, including where the camera clips the foot of a course. Detached paint remains visible at the original angle.

Caldera’s carved north wall has a stop on the dry ground beside its original lava basin. The 32 crown, carved face and return frames form one rock surface. The existing cooling bank and lava plane keep their elevations.

The audit rebuilds all 43 map pages in four seasons. It checks the alpha of each overlapping layer and requires every listed frame to have a selectable pixel within ten tiles horizontally and seven vertically of a stop in each season with visible paint. The scan lists completely clear slots under `transparent`. Outdoor #317 is a winter snow overlay. It stays outside the cliff inventory, along with the second sheet’s soil and boulder frames. Outdoor #747 is a turf crest. A missing sheet, an out-of-range frame, a frame with no paint in any season, or an unreachable painted frame fails the check. A small viewport may require panning. Each ID counts once across seasonal colors and mine palettes. The count describes review coverage. It does not imply approval or a new individual mesh for each tile.

The desert road tile 65 and mine backdrop tiles 77, 78, 79 and 95 have no cliff relief. Slots 567, 644 and 645 on the second outdoor sheet are transparent. The `groups` entries distinguish referenced frames, unplaced art and palette differences. The 97 unplaced volcano candidates and the single unplaced candidates on each of the mine and compact cave sheets have no static layout example. The **palette only** lists are color matches that can include props, soil, water and vegetation. Live procedural combinations, map edits and mods need separate checks.

## Reproduce

Use the .NET 8 SDK and the installed game. Set `game` to the folder containing `MonoGame.Framework.dll` and `xTile.dll`, and `content` to the folder containing `Maps`. Run from the repository root with a runtime matching the game assemblies. On an Apple silicon Mac with Intel game assemblies, use the x64 .NET 8 host under Rosetta for the second command.

```sh
dotnet build tools/cliff-audit/CliffAudit.csproj -c Release -p:GamePath="$game"
dotnet tools/cliff-audit/bin/Release/net8.0/CliffAudit.dll "$content" > /tmp/cliff-coverage.json
diff -u tools/cliff-audit/coverage.json /tmp/cliff-coverage.json
```

The tool fails on missing or stale review IDs, unresolved sheets, invalid jumps, unsafe properties, missing paint, inaccessible frames, incomplete coverage of the matched and contextual courses, or a profile without a fitted column. After changing the route or frame rules, pass `src/CliffIndex.json` as a second argument to regenerate the compact page index, update the inventory, rebuild and repeat the audit.

## Expand a pin into related map locations

After building the audit, run this from the repository root. Keep the generated file outside Git.

```sh
dotnet tools/cliff-audit/bin/Release/net8.0/CliffAudit.dll "$content" --pins world-notes.json > /tmp/pbr-pin-survey.json
```

The report converts open pins to map tiles using the art camera projection. Each pin lists the complete native tile stack. Look up a sheet and frame in `frames` to find every occurrence grouped by stack, including hidden layers. Compare a failing combination with an intact one, then check each affected stack in the shared renderer. Repetition alone cannot prove a defect. The scan uses base maps and their atlas IDs. Runtime edits, asset replacements and moving entities require live checks. Unmapped pins stay in `unknown`. For alternate farm layouts use the matching yard map because a plain Farm pin has no layout identifier.

## Replaying resolved notes

Use the resolution commit prefixes after the note file. This selects that batch even after the queue has moved on. Omit the prefixes to scan current open notes.

```sh
dotnet tools/cliff-audit/bin/Release/net8.0/CliffAudit.dll "$content" --pins world-notes.json 70d913d 6353f44 aca015f > /tmp/map-replay.json
```

Check `unknown` for missing maps. The `frames` table includes every matched placement, grouped by its original layer stack. The `geometry` array replays the supported terrain layouts for each season. It checks finite cell heights and the waterfall joins. The `assemblies` array reports bridge approaches, bed frames, street fixtures and tree coverage. The fixture and tree checks compare the reconstructed silhouettes with native atlas masks. These tests cannot identify an unrecorded moving object from a path tile alone.
