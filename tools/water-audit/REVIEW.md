# Water review checklist

Start **Stardew PBR – Object Review**. Once you can walk in the yard, press **Shift+L**. The first stop is the southwest bend in Town. Press **]** once for the small pond on the right side of the Standard Farm, then **J** for the south pond.

The route uses [100 stops](../../src/WaterVisits.json) on 47 copies of game layouts. It keeps map coordinates, tile layers and water marks. You can inspect a festival layout without starting the event. Live actors, scripted effects and changes made to your own farm need a separate check in **Latest**.

| While walking | What happens |
| --- | --- |
| **[** or **]** | Previous or next map. The order below stays fixed as model approvals change. |
| **J** or **Shift+J** | Next or previous stop on this map. The counter wraps. |
| **Shift+L** | Switch between the water tour and the model queue. |
| **Shift+K** | Jump to the Standard Farm south pond. |
| **K** | Open the separate Shoreline sprite assemblies for comparison. |
| **F10** | Leave Object Review. |

To resume, enter `pbr_review water 15` in the SMAPI console, replacing 15 with any map number below. The checklist is manual. **P** approves an individual model and does not check off a map.

## At each stop

1. **Find the join.** Walk along the edge. Press **Q** to compare Original and PBR from the same position. Watch for a notch, an isolated square of dry ground or a reflection ending on a straight tile boundary.
2. **Look below the surface.** Return to PBR. Left-drag to orbit. Press **U** once for transparent water and again to hide the surface. The bed should descend from the lip and level out about two tiles offshore where there is room. Narrow channels can stay shallow. Look along the bank from both directions. If the far end disappears, walk closer and check it again near the center of the view.
3. **Check motion.** Press **U** to restore water and **Esc** to leave orbit. Move the cursor across a bend and stop. Ripples should reach the bank, distort the reflection and settle. Watch a fish turn over the shallows. Check its shadow, fins and depth fade. A floating leaf should cast a shadow while the bed continues underneath.
4. **Report a fault.** Point at the exact spot, press **Z**, describe the failure and press **Enter**. Include the map number, stop and view, for example “01 SW bend, hidden water, gap under the second diagonal.” Report positions even when the spot has no model name. Check off a row after visiting all its stops.

The tour uses sample fish from the Mountain pool where the water fits a safe path. Fish in a review copy do not predict catches. In a live save, check location, season, weather and time. For example, the [Standard Farm ponds](https://stardewvalleywiki.com/Farm_Pond) normally yield trash.

## First pass

- [ ] **01 Town** — Southwest bend at (22, 99), lower bridge, east bank and north falls. Follow the submerged rocks through the diagonal turns. Check for the dark band in the original report.
- [ ] **02 Standard Farm** — Small east pond at (72, 27), then south pond at (39, 48). Watch the short swim lane and look under the lily at (44, 52).
- [ ] **03 Forest** — Lake, river fork and south bank. Compare wide water with the narrowest channel.
- [ ] **04 Mountain** — Lake, islands and east bank. Look for seams between high ground, stone and water.
- [ ] **05 Beach** — West pools, Fish Shop pier and east shore. Look for a low sand lip and visible water between posts.
- [ ] **06 Secret Woods** — Follow the little pond around its tight corners.
- [ ] **07 Desert** — Compare the north and south pools. Both should read as water even where the original art uses different map layers.

## Other farms

- [ ] **08 Riverland** — Upper channel, islands and lower bank. Look across bridge approaches.
- [ ] **09 Forest Farm** — West, east, southeast and south ponds. Compare the same small shapes under different grass edges.
- [ ] **10 Hill-top** — Upper bend, lower bend and southwest pond. Check the change from a high wall to a low bank.
- [ ] **11 Wilderness** — Large lake and east pond. Look for abrupt changes in the deep floor.
- [ ] **12 Four Corners** — Southwest pond and three smaller pools. Tiny pools may have no safe swim path.
- [ ] **13 Beach Farm** — North, west, pond, east and south. Compare the pond grade with the sea.
- [ ] **14 Meadowlands** — Creek crossing, central pond, southeast and southwest ponds. Check the water under the boards.

## Island and special locations

- [ ] **15 Island South** — Landing and shallow sand.
- [ ] **16 Island West** — River, pond and coast. Compare inland water with the ocean.
- [ ] **17 Island North** — Outlet and west bank. Watch the water meet the rock.
- [ ] **18 Island Southeast** — Cove and tide line.
- [ ] **19 Island Secret** — Two sides of the shoreline. Check the inner corners.
- [ ] **20 Pirate Cove** — Inlet and upper pools.
- [ ] **21 Pirate Cove alternate** — Compare the second layout with 20.
- [ ] **22 Island Farm Cave** — Tiny pools on either side of the path.
- [ ] **23 Sewer** — Channel and side pool. Check masonry and grates. This channel has a dedicated surface and no lake-bed pass.
- [ ] **24 Witch’s Swamp** — Walkway and tree contacts.
- [ ] **25 Mutant Bug Lair** — Outside edge and inner pool.
- [ ] **26 Mine level 20** — Underground lake and dark edges. Check a generated floor separately in the live game.
- [ ] **27 Boat tunnel** — Narrow slip. Check the ship and animations during a live voyage.

## Market, festivals and minigame layouts

Both numbered variants are separate layouts. Compare the banks with the base map first, then look for changes in the event decorations.

- [ ] **28 Night Market** — West pools, pier and east shore. Look for water under the hulls.
- [ ] **29 Submarine** — Opening in the deck. Check the moving hatch in the live event.
- [ ] **30 Luau 1** — Pier edge and sand.
- [ ] **31 Luau 2** — Repeat the pier check.
- [ ] **32 Moonlight Jellies 1** — Check floating objects near the pier.
- [ ] **33 Moonlight Jellies 2** — Compare their water contact.
- [ ] **34 Flower Dance 1** — River and stream.
- [ ] **35 Flower Dance 2** — Recheck both crossings.
- [ ] **36 Festival of Ice 1** — Fishing holes and lake.
- [ ] **37 Festival of Ice 2** — Compare the ice rim and open water.
- [ ] **38 Desert Festival** — North pool, south pool and southeast shore.
- [ ] **39 Egg Festival 1** — Town bend and bridge.
- [ ] **40 Egg Festival 2** — Repeat both Town stops.
- [ ] **41 Fair 1** — Town bend and bridge.
- [ ] **42 Fair 2** — Repeat both Town stops.
- [ ] **43 Spirit’s Eve 1** — Town bend and bridge.
- [ ] **44 Spirit’s Eve 2** — Repeat both Town stops.
- [ ] **45 Winter Star 1** — Town bend and bridge.
- [ ] **46 Winter Star 2** — Repeat both Town stops.
- [ ] **47 Fishing game** — Check the fixed pool edge. Playing the minigame uses its own camera.

## Four additional layouts in the scan

These complete the [51 layouts in the water inventory](README.md). Inspect them in context in **Latest** when available. A scripted camera may suspend PBR. Record that separately from defects in the shore.

- [ ] **Forest-SewerClean** — Check the Forest sewer outlet with the cleanup change applied.
- [ ] **Mountain_Shortcuts** — Check the changed shore after unlocking the shortcuts.
- [ ] **Mines/Volcano_Well** — Check the well inside its assembled volcanic floor.
- [ ] **ElliottSea** — This event uses open sea with no dry landing. Check it during the boat scene.

The inventory covers the installed base layouts. Generated floors, runtime changes and content packs can add more water.
