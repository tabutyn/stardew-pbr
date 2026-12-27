# Where the fixed ground shadows come from

Checked the Mac installation of Stardew Valley 1.6.15 (GameData 1.6.15.24356) against the mod on 16b6178. This is a read-only diagnostic. It changes neither installed content nor runtime lighting.

Some ground shadows are extra draws. Others are partially transparent pixels in the sprite itself. They can coexist on one building. The mod's directional sun and local lamp shadows are an additional layer.

## Native drawing paths

These findings come from tracing the local game's draw methods. The scanner below checks the texture evidence separately.

| Subject | What the game draws | What can be suppressed |
| --- | --- | --- |
| Ordinary buildings | `Building.draw` tests `ShouldDrawShadow` and calls `drawShadow`. The left, middle and right contact pieces come from the cursor atlas. 23 of 25 building records enable `DrawShadow`. | Skip the separate draw when the replacement caster is present. The building's own image may still contain dark pixels. |
| Special buildings | `JunimoHut.draw` calls the shadow method directly. The greenhouse has `DrawShadow=false`, but `GreenhouseBuilding.drawBackground` calls its own override, which draws a separate region of the greenhouse sheet. | A flag change alone misses this path. Handle the greenhouse override separately from the main glass frame. |
| Placed machines | The big-craftable branch of `Object.draw(SpriteBatch,int,int,float)` draws the craftable frame. The shared oval in the small-object path is skipped. | Filter the relevant pixels on the world frame. Check special subclasses and working animations separately. |
| Ordinary planted crops | `Crop.draw` draws its growth frame and sometimes a tint layer. The standing plant does not request a separate oval from `HoeDirt`. | Filter the base frame before blending. Retain tint and distinguish soil, watering, forage and special draws. |
| Shared oval | `LooseSprites/shadow` is a 12 by 7 texture with 68 nonzero pixels. Various items and actors draw it separately. | Suppress at the specific call site. Disabling the whole texture would affect unrelated actors and leave the baked marks intact. |

## What is in the pixels

The checks use stored, premultiplied RGBA. A match is a **candidate**. Some may be intentional edge shading. Opaque shadows, color variants and unexamined animation frames can be missed.

| Scope | Observed in the installed sheets |
| --- | --- |
| Building source rectangles, or whole sheet when unspecified | 22 of 25 records contain the dark color (18, 0, 11, 89). Barn has 50 matches, Big Barn 65 and Deluxe Barn 73. The Barn matches include 22 pixels along the last row and some along the sides. |
| Base frames for big craftables in Data/Machines | 34 of 39 frames have lower-half matches, 844 pixels in total. Keg has 23, Furnace 13, Preserves Jar 27 and Bee House 37, all (0, 9, 24, 105) in those four examples. |
| Crop strips | All 50 seed records have at least one matching slot. 280 of 400 scanned slots match, counting shared rows once per seed record. These are eight possible atlas slots per record, including unused slots. Mature parsnip (seed 472, slot 5) has 13 matches at (0, 0, 13, 85). |
| Controls | The greenhouse frame has 3,559 partially transparent pixels and the Oil Maker has 41. Neither matches the candidate filter. The Tapper and Heavy Tapper have other translucent colors. The Incubator and Ostrich Incubator have no partial pixels in their base frames. |

For example, a Keg shadow pixel transmits about 59% of the underlying ground color before the sprite contribution is added. The parsnip mark transmits about 67%. Building a perfectly clean mesh does not restore the original ground color once that blend has happened.

## Implications for this mod

- [Capture.cs](../../src/Capture.cs) already intercepts the base building shadow for completed, modeled buildings during private capture and the active live pass. Construction and normal map screenshots retain the native path. The base method hook does not cover the greenhouse override. Tree, bush and farmer shadows have their own hooks.
- Ignoring the shared oval during classification keeps it out of geometry. [LiveCrops](../../src/LiveCrops.cs) and [PlacedShape](../../src/FurnitureShape.cs) also filter alpha when forming silhouettes. These checks cannot undo the original world draw. 189 machine candidate pixels even meet the generic alpha cutoff of 128, before model-specific exceptions.
- [LiveLighting](../../src/LiveLighting.cs) applies lighting after the native draw. For comparisons, switch the mod off with F8 in gameplay. Q Original skips the final composite after the live draw hooks may already have run.
- To remove the fixed marks, keep the original assets intact. In PBR world draws and private capture, substitute a cached copy of each reviewed frame with just the confirmed shadow texels set to transparent black. Use the same mask for geometry, color and orbit. Invalidate copies on asset reload. Leave inventory icons, menus, native comparison mode and ordinary screenshots unchanged. Guard edge trim, glass, crop tints and working frames with before/after tests. Keep the dynamic PBR shadows.

## Repeat the scan

Build with the .NET SDK used for the mod. Set `GamePath` to the directory containing MonoGame.Framework.dll and StardewValley.GameData.dll. Pass the actual Content folder separately. On macOS these are typically the app's Contents/MacOS and Contents/Resources/Content directories.

```sh
dotnet build tools/shadow-audit -c Release -p:GamePath="$GamePath"
dotnet --roll-forward Major tools/shadow-audit/bin/Release/net6.0/ShadowAudit.dll "$Content" > shadow-audit.tsv
```

Use a runtime matching the game DLL architecture. The Intel Mac game requires an x64 runtime under Rosetta even if the SDK used to build is arm64. The tool targets .NET 6 to also run with the game's runtime. The .NET 8 SDK reports the .NET 6 support warning when building this standalone executable.

The tab-separated output lists source rectangles, all partial pixels, candidate counts, how many pass the generic alpha cutoff and inclusive candidate bounds relative to the frame. Raw pixels stay in memory. The scanner reads stock XNB files and uses the installed MonoGame decompressors. It excludes live content packs, recolors, save state and runtime drawing decisions. Recheck the draw methods when the game version changes.
