# Interior review

The comparison uses the installed first animation frames. The baseline is `9d8c750f` and the last geometry change is `095733c0`. Keep the comparison pictures on the review machine. The [interior scanner](README.md#checking-installed-interiors) and [Sprite Atlas](../sprite-atlas/README.md) can reproduce the measurements from an installation.

## Building an interior

1. Read the entire native drawing stack before cropping. A room sprite keeps its source sheet, column count and tile ID. The placement also records the layer and coordinates. A black #0 on another sheet cannot stand in for wallpaper #0.
2. Read the trim as a plan. `RoomPerimeter` and `RoomBorder` identify connected runs from turns, ends, neighboring rails and the artwork below them. A panel, its cap and its two returns meet at the same depth. At a partition, measure the offset from each end and clip any rows behind the upper wall. Keep backing art behind an angled corner out of the solid geometry. The bake and runtime share the joint lookup. Compatible joints still use each source's own alpha mask.
3. Give each painted surface the right orientation. `RoomFold` handles mixed surfaces on one sprite. The wall stops at the baseboard. Floor visible through partial alpha stays horizontal and the shadow stays on the floor. `InteriorLining` and `RoomFinishes` use the wall finish on hidden returns, continue courses behind mounted items and keep the material attached to the physical faces.
4. Match a connected drawing by its required members and layers. `RoomCatalog`, `RoomDrawing`, `RoomMotif` and `InteriorObjects` separate a fixture, its support and any unclaimed paint. Variants with matching footprints can have different silhouettes. Keep the stamps individually selectable and let them point to their placed assembly. A partial drawing needs independent evidence before claiming a fixture.
5. `RoomClearance` checks the occupied columns of the real geometry. Translate a rigid fixture as a unit, carrying its supported items and paint registration with it. Never shrink the silhouette to clear a wall. `Capture` and `InteriorFrame` use the same placement logic and published mesh data. The Atlas requests the placed assembly for each member.

## Review route

- **FarmHouse** at (8, 3) shows Buildings #32 over the floor. Inspect the last three translucent rows from the side. At (1, 5) isolate floor #352 and check that no wall comes with it.
- **FarmHouse1** at (10, 1) has wallpaper #0. Follow the U from (18, 5) to the #204 and #206 feet at (18, 8) and (19, 8). The two ends share their seat with the trim. Inspect the reverse finish as well as the normal view.
- **FarmHouse1** and **FarmHouse2** share kitchen parts in different arrangements. Select #173 inside Kitchen Back and compare the inset sink, range, refrigerator, counter lip, cupboard fronts and separate dish rack. **IslandFarmHouse** uses a shorter nine-stamp drawing. View its double rail from above. The T meets both the recessed elbow and the adjoining sill.
- **Trailer**, **Trailer_big**, **ManorHouse**, **JoshHouse** and **SamHouse** exercise split tips, branch rails and alternate sheets. **FishShop** has square collision art behind an angled corner. **Greenhouse** has header art in the glazing frame. Check for detached rails behind the room.
- Review the open bins in **JojaMart**, the broken stock in **AbandonedJojaMart**, the shelves and desks in **ArchaeologyHouse**, the hearth and furniture in the homes, the animal fittings, the locker bays, and the projection equipment. The **Sunroom** fountain shares source cells with floor decoration. Look underneath the canopy for leaf clearance and at the basin for the remaining flat artwork.

## Verification

The installed scan considered 259 layouts and studied 29,785 frames with zero unknown grids. The 93 interior inputs break down into 69 layouts, 23 fragments and one fixture-only input. There were 6,160 distinct source sprites with 7,041 isolated views. All 93 published geometry fingerprints matched the hosted Atlas. The isolated server also passed a role edit and restore and checked 4,810 member selections against 1,167 registered placements.

The scanner checked 5,819 joints, 332 wallpaper seats, 737,615 layered wall pixels, 878,150 cap pixels and 73,062 textured return triangles. It checked 123 partition floor tiles and 39 exposed floor strips. The base FarmHouse has 480 visible floor pixels beneath its ten wall feet.

All 1,167 registered placements passed the sampled clearance checks against walls and each other. The strict silhouette check covered 788 rigid placements, including 52 translated for clearance. The scan also checked 542,834 painted contacts on 821 connected fixtures and 52,261 source colors on 28 layered fixtures. These groups overlap.

The separate projection report found 1,003 exact physical outlines and 164 differences across 40 inputs. No FarmHouse or IslandFarmHouse drawing appeared in the difference list. The largest extra areas were the tank in CommunityCenter_Refurbished and the canvas in Island_FieldOffice. Compare their visible edges with their hidden supports and transparent panes before changing the models.
The Release suite passed 3,560 checks in 101 suites. The Apple M4 GPU run passed 239 checks.

## Remaining review

- Coverage applies to registered art. The fit test checks occupied intervals at the sampled columns with a half-pixel overlap threshold. Other physical outlines still have diagnostic differences. Use `--room-fit` and inspect the `OUTLINE` rows before expanding strict coverage.
- **Island_FieldOffice** currently contributes fixtures only. The **Sewer**, **QiNutRoom**, stage layouts and several curved or waterfront backdrops have partial outlines. Trace the remaining support and end drawings before declaring these areas enclosed. Preserve intentionally open edges and renovation cutouts.
- Some details remain painted, including the watering can beside the Sunroom basin, some lobby foliage and figures in Club. Check the rear pool lip and the water edge in BoatTunnel from a low angle.
- Some older site registrations in the location classes still use fixed layouts. Migrate those to complete drawings as matching source evidence becomes available. Do not use map coordinates as a new correction mechanism.
- A clean static scan cannot certify every live renovation, actor, or player-placed object. The comparison did not load a save or change review approvals.
