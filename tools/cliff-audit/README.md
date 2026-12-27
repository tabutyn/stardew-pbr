# Cliff and base coverage

[coverage.json](coverage.json) compares the installed map layouts and tilesheets with the shared cliff profiles and the four Cliffs assemblies in Object Review. The scan stores tile numbers, map names, sample positions and fit counts. No game art is included.

## What the scan found

The Stardew Valley 1.6.15 scan read 259 base layouts, including festival variants, and 116 textures under `Content/Maps`. All tile references resolved. The scan skipped 188 localized copies. Dynamic map changes, mods and procedural arrangements require separate live checks.

| Outdoor library on the Buildings layer | Found | Shown in Cliffs |
| --- | ---: | ---: |
| Distinct vertical combinations from crest to base, including optional caps | 46 | 15 |
| Distinct tiles in those combinations | 83 | 51 |
| Placements of those combinations before live map edits | 3,261 | 2,971 |

The Cliffs queue has 70 IDs in total, including stairs and other pieces outside those wall combinations. All 70 have paint in all four seasons. Each of the 46 combinations generated a profile in spring, summer, fall and winter. Each profile fitted 11 to 16 columns out of 16. The profile test checks for a usable shape. It cannot verify joins, visibility, regional coverage or human approval.

## Finding gaps

- In `outdoor.profiles`, filter on `inAssembly == false`. Each `stack` runs from top to base. `first` gives the map and zero-based tile coordinates of the foot. `locations` lists every matching map. `fittedColumns` follows the listed season order. Start with Four Corners at (40, 28) and (38, 28) for two common variants, then Farm at (47, 5) and (46, 6) for diagonal joins.
- `outdoor.missingReviewFrames` lists the 32 individual tile IDs absent from the queue. A new combination may reuse pieces already on display. Review status and approval stay in [sprite-inventory.json](../../sprite-inventory.json).
- `outdoor.otherStacks` lists 54 additional sequences detected by the terrain rules that lack a full library match. These include side returns, missing caps and entrances. A value of -1 means the same sheet had no tile at that position. `otherLayersOrPartialTapers` separates other layers and incomplete bends. Inspect the surroundings before promoting these to wall geometry.
- `groups` indexes 16-pixel frames by sheet family and recognition rule, including regional cave, mine, island, desert, summit and volcano candidates. `referenced` maps each ID to its first use across all layers and animation frames. `noPlacement` lists painted frames with no static reference. `variantGaps` lists variants without that frame's paint. Some maps deliberately change the sheet at runtime.
- The **palette only** group flags unclassified tiles with at least 48 matching pixels covering two thirds or more of their opaque area. It samples seasonal rock colors and removes shared grass colors. This can include unrelated scenery and miss cliffs with different palettes. The list is a starting point for visual inspection.

## Reproduce

Use the .NET 8 SDK and the installed game. Set `game` to the folder containing `MonoGame.Framework.dll` and `xTile.dll`, and `content` to the folder containing `Maps`. Run from the repository root with a runtime matching the game assemblies. On an Apple silicon Mac with Intel game assemblies, use the x64 .NET 8 host under Rosetta for the second command.

```sh
dotnet build tools/cliff-audit/CliffAudit.csproj -c Release -p:GamePath="$game"
dotnet tools/cliff-audit/bin/Release/net8.0/CliffAudit.dll "$content" > /tmp/cliff-coverage.json
diff -u tools/cliff-audit/coverage.json /tmp/cliff-coverage.json
```

The tool exits with an error for unresolved sheet references, missing seasonal paint on a review tile, or a matched profile with no fitted columns. Review gaps stay visible in the report even when those checks pass.
