# World builder review

Baseline `0ba8176`. Changes in `e06f813` and `b9c3986`, integrated with `158cbb9`.

## Why reviewed scenes could break again

A fitted building, the support under it, and the final visible pixels were decided at different times. Later stages could silently replace an earlier decision. The game view can still look right when the camera sees the original sprite exactly. Rotating, aiming a light, picking a surface or moving the capture window exposes the displaced geometry.

| Reproduction | Failure | Change |
| --- | --- | --- |
| Town cart, Front tiles 933 and 958 at column 105 | The fitted cart won in `31198c8`. In `70d913d` a generic atlas match reached the same pixels first. Both versions covered the same 394 painted pixels, but 312 differed in height by over a source pixel. | `PlacementRules.Prefer` gives a specific assembly priority over a generic cart, meter or trail box. Local component masks still apply. |
| Beach, substitute Back tile 88 for 89 at (25,37) | A distant water stamp disabled pier recognition. Matched layer placements dropped from 929 to 133. A neighboring control change had no effect. | Check the fixtures by local stamp and atlas. Authenticate pier floor runs independently. Both mutations retained 929 matches. |
| Inject an explicit map height of +12 on dry native layouts | Later sprite terrain erased all 67 controlled heights on Town, Forest, Farm and Backwoods. | Reserve explicit supports before fitting, painting, continuing and filling the terrain. All 67 retained +12. |
| Edit an outdoor mixed scene with a site surface, then rebuild | The preview reused a scene at zero while rebuilding placed the same point at 8.488. | Check the annotation policy explicitly. Mixed terrain now rebuilds the edited support in both paths. The control read 8.488 in each. The four dedicated sprite layouts still use guides as annotations. |
| Check for steps after fitting | An early count included connections that later passes had already fixed. A separate scan excluded entire hand-fitted areas. | Report initial joins separately. Scan finished dry edges including authored flat tiles, while excluding structural faces, ramps, water and decks. |

The offline spring audit found 6,418 matched layer placements, including ten with competing claims in Town and Forest. A competing claim alone does not prove a bad selection. The cart regression was verified separately against the previous revisions. These are sample results, not estimates of world coverage.

## Railroad as a test of the shared rules

The original two rows of track crossed inferred terraces. Both the picker and the renderer could agree on a physically impossible railway. The station therefore needs an independent constraint. The paired sleepers define a level rail bed. Measure that connected feature on the full map before cutting the visible window. Fit the adjacent wall to it, preserve the high ground above the crest, and keep the southern exit low between two raised grass shoulders. Station, brickwork and removable seal have separate local evidence. The seal sits on the existing wall. It cannot excavate the wall.

- Sample source X 48–1071 and Y 688–719 on the 70 × 62 native map. The old result put 31,838 of 32,768 samples above the datum, reaching 154.76. The rebuilt range is zero to zero.
- Repeat with windows (0,416,656,576) and (544,352,576,640). All 746,496 heights matched the full map within 0.001. Neither station window reported a dry step. The larger map still reports 11 step candidates near the north edge and upper stair approaches. Classify those separately before changing them.
- Use the four seasonal outdoor sheets. Each arch mesh covered all 3,543 painted samples and the seal covered all 352 in each season. The fitted masks had zero spill. The arch tests also check overhead thickness and a clear low passage along the track.
- Compare the normal game projection with two rotated views. Across four spring crops, all 527,104 rendered game-angle depth samples agreed with scene picks within 0.01. This checks consistency. The level rail bed, open passage and marked high and low supports check physical correctness independently.

Evidence came from local XNB maps and atlases, isolated map adapters, and the shared scene and survey code. The adapter approximates passability from map layers. It omits live actors, train motion, event swaps and unrelated props. No artwork or screenshots ship with this report. The portable regression cases are in `SpriteWorldChecks`, `BeachPierChecks`, `RailBluffChecks` and `RailStationChecks`.

## Remaining risk and next checks

1. Move other multi-tile fixtures away from distant all-or-nothing switches. Keep authored map knowledge for measurements that a generic atlas cannot supply. The station still uses its native rows, sprite signatures and surveyed wall courses.
2. Record the winning support, material, competing owners and rule at a clicked point. Two equally specific candidates can still depend on registration order. Add order-reversal tests for each observed conflict.
3. Add a repeatable native-map integration run alongside the synthetic tests. Vary capture origin, replace one irrelevant tile, remove one actual fixture, and check a known open passage with a low ray. Keep the game assets private.
4. In live SMAPI, revisit the station during a passing train and with the seal removed. Walk up the north stairs and across the viewport boundary. Confirm actors, the cursor, and their shadows remain on the same support.
