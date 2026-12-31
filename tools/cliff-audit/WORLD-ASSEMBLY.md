# World assembly audit

The review began with 73 open or reopened comments on this machine and the shared branch. The merge brought in fixes for 37. This pass addresses another 22, including the reopened Manor chimney. Fourteen remain open. A response means the code has been checked. Only a player can approve an object.

## Why scenery broke

- **A whole tile was getting one height.** A cliff piece can own the stone while the floor behind it owns every gap. Even after the layer picker chose the right floor, fitting a continuous end wall lifted that floor onto its face. Now the fitted end controls the rock and the exposed floor keeps its own support. Stair openings and adjoining walls retain their own rules.
- **A route around the end of a wall could erase the height difference.** The solver checks the adjacent stone rows and the continuation beneath the end before it promotes a side run. Both ends constrain the grade. This also handles a crest cropped by the map boundary. The grade cannot take a stair or bridge seat.
- **A later pass could undo an earlier fit.** A waterfall pier replaced its wall but left the old side connections behind. Replacing the face now clears those connections. The new landscape path also discarded the grass height field. It now uses the same shared mesh and corner heights for surface picking, foot placement and shadows. Bare ground, light grass and dark grass settle at 0, 2 and 4 source pixels. Protected contacts ease back to grade.
- **A rectangle of animation was acting like solid water.** The permanent rock edge now follows the outside of the combined animation frames. A temporary hole inside the flow does not move the bank. Spray below half opacity adds color without claiming depth or normals. The curved lip uses one strip per source row. The native camera, orbit and light receiver use the same strips.
- **Sprite assembly lost the direction of repeated pieces.** Matching picket corners and end stamps now form a run along the ground. Crossboards leave post shoulders exposed. For the bench and buildings, the source outlines determine the arm, sill, flue and roof intersections. Neither the silhouette alone nor a generic box specifies which plane each feature occupies.

## How to check

Use **Stardew PBR - Latest**. In Town, compare the original game angle with a side view in orbit. Look down the pickets at (51,67), (55,74) and (67,74). Check that the boards run into the distance. On the Manor check for a vertical brick shaft down to the diagonal and sloped roof immediately below. In the northeast, check the floor visible through the wall ends and pan across the ledges at columns 104 and 107. At the waterfall, switch between RGB and normals during a full animation. The faint spray should not turn the pool into a vertical wall.

## Evidence and limits

The [recorded comments](../../world-notes.json) keep the original text, location and model revision. The [earlier field report](FIELD-NOTES.md) covers the shared work. Positions below are projected source tiles rounded down. A tall structure's marked point can lie several tiles above its footprint.

- The native layer audit matched 70 pins to static maps. Three yard pins need the placed review objects. The replay sampled 11,993,600 terrain cells across 20 layouts in four seasons. It checks finite heights and registered joins. A passing sample does not certify that a model looks right.
- The five full map surveys passed with 24 Forest, 112 Town, 7 Farm, 29 Mountain and 12 Backwoods checks. Each of three Town end tiles had 61 exposed floor pixels and 195 raised rock pixels. The two northeast returns agree within 0.000004 source pixels at their vertical joins. The Mountain check now measures the 15-pixel crown and both shared edges separately.
- A local replay used the native Town waterfall frames and a controlled wet footprint. The marked dry lip picked rock at 53.5 and the adjacent pool stayed at 46. The spray pixel alternated between alpha 44 and 224. Across four Forest falls per season, 11,244 surface samples and 756 faint samples picked the expected layer. Of those faint samples, 88 previously took the depth of the falling sheet.
- The [combined build](https://github.com/tabutyn/stardew-pbr/commit/60b614b8ec6963abed95b14609a6385cbb9893cb) passed 3,498 Release checks and 177 hardware checks on each of Intel Iris Xe and Mesa NV177. This pass used native assets, test scenes and offline replays. A fresh interactive walk and visual approval are still needed.

## Comment register

### Still open (14)

| Note | Map and tile | Comment | Finding or next check |
|---|---|---|---|
| 777d98 | Farm (39, 62) | Theres a weid cliff projection here. I think maybe we don't need invisible cliff edge projectsion anywhere | Compare the farm extension with its off-map collision edge. |
| cda9a7 | FarmHouse (3, 7) | model this as a box | Identify the placed farmhouse fixture and box footprint. |
| 0680f6 | FarmHouse (5, 4) | this needs to be modeled as a cylinder with open top like a cup | Identify the exact cup and rim in the furnished room. |
| 2aba43 | FarmHouse (8, 2) | chimney goes strigh up from here | Check the indoor chimney against the active house upgrade. |
| 0d6878 | Forest (74, 1) | these cliff pixels are lowered | Recheck the north edge near the clipped slope. |
| 64bf0a | Forest (85, 16) | model these sunflowers with box base and stencil plant. | Measure the box and flowering stalks separately. |
| b8507f | Forest (91, 16) | these hay bails need models that already have sprites I think | Match the hay art to a placed bale model. |
| e71554 | Yard / farm (25, 6) | back few pixels are missing geometry | Check the coop silhouette from the rear in the yard. |
| 8416f8 | Yard / furniture (31, 10) | glow on window is bad | Check the window emitter against the placed frame. |
| 4732c8 | Yard / furniture (69, 10) | outgoing light on tv screen is black | Check the active TV screen and outgoing-light pass. |
| 61c496 | Town (10, 50) | still weird cliffs | Inspect the west stone return in orbit. |
| 172d18 | Town (85, 9) | cliff missed | Check the side contour against the visible rock on frame 344. |
| 8fd75b | Town (101, 20) | remove some of these pixels are cliff side | The marked pixel is opaque on the end stamp. The cutout fix only covers the exposed margin. |
| 9cfe26 | Town (106, 24) | model not big enough for bush | The static tile is ground. Identify the live bush pose before resizing it. |

### Updated here (22)

| Note | Map and tile | Comment | Finding or next check |
|---|---|---|---|
| 450e75 | Yard / cliffs-map-Town-streets (62, 77) | this is base of chimney you have roof on chimney reopen: below this is still roof above is chimney | Matched the chimney base to the diagonal outline across all 16 columns. The next pixel down follows the sloping shingles. |
| 93b327 | Town (16, 58) | arm not modeled. fix everywhere | Added the near arm and brace to the native bench silhouette in both orientations, with an opening above the seat. |
| a52a29 | Town (45, 67) | roof on front | Separated the brickwork above the doorway from the sloped Saloon eave. |
| 7174bf | Town (45, 70) | bottom of door | Reseated the three sill steps beneath the painted Saloon doorway. |
| 921cc1 | Town (45, 69) | top of door | Extended the vertical door plane up to the lintel without the old deep recess. |
| b65842 | Town (51, 67) | all this fence here and on the right is suppose to be straight up and down making full enclosure | Joined matching fence end stamps to the continuous side rail. The corner pickets turn across the rail at their own ends. |
| 8de322 | Town (53, 87) | again here and else where the hoizontal part is on teh cylinder | The narrow boards meet each cylindrical post at its center and leave the post shoulders clear. |
| 256d79 | Town (54, 57) | bottom of chimney here | Stopped the masonry where the sloping roof crosses the flue on George and Evelyn’s house. |
| d26a35 | Town (55, 74) | fence goes straight down | The left end of the picket enclosure now runs along ground depth and retains its crosswise corner. |
| 6e973e | Town (56, 77) | a few pixels here belong to roof behind | Trimmed the left dormer corner so the rear shingle plane is visible below it. |
| 691922 | Town (57, 83) | blue pixels here on front farther back | Set the blue facade boards behind the edge of the porch roof. |
| f97c4d | Town (57, 86) | plain cylinder up from here | Replaced the tapered porch shaft with a constant radius cylinder between the base and capital. |
| 9c5fc8 | Town (58, 82) | thiw repeating pattern is the roof front | Fitted a separate front band along the painted pediment, preserving the recessed doorway. |
| 1b7e6b | Town (67, 74) | fence goes straight down here | The right end of the picket enclosure now runs along ground depth instead of being stacked vertically. |
| 0d0cb0 | Town (74, 65) | better cylinder detail here | Fitted a cylindrical vent and distinct level cap at the native trailer flue. |
| ed3a7c | Town (83, 29) | ground has beed attached to cliff side | The exposed Back layer stays at the lower landing. Checked all 61 visible floor samples beneath this rock mask. |
| 15bac3 | Town (86, 7) | pixels on cliff edge | Kept the exposed lower floor separate from the raised wall where the stone silhouette ends. Checked all 256 samples on this tile. |
| f0de28 | Town (93, 5) | lighting issues around non water pixels that should be transparent | Faint spray blends color without replacing the underlying normal or depth. The marked pixel alternates between a water sample and mist in the native animation. |
| 486cde | Town (94, 2) | its probably fine to curve this but you need to subdive more and smooth shading | Subdivided the bend into one strip per source row and interpolated its normals. Picks now use the same planes as the mesh. |
| 5ac504 | Town (96, 1) | this cliff edge running left to right was important you cant remove it | Preserved the visible stone lip beyond the animated spill. The original corner now picks rock at 53.5 while the pool stays at 46. |
| 70057c | Town (104, 0) | this should be same elevation as cliff to south, too spuradic up here in the north east | Connected the cropped return at the north boundary to its raised neighbor and checked the two vertical joins. |
| eed2da | Town (107, 9) | this cliff is supposed to be same elevation as below | Matched the return to the raised course through the last stone, checking both adjoining edges at the marked run. |

### Updated upstream (37)

| Note | Map and tile | Comment | Finding or next check |
|---|---|---|---|
| 608273 | Backwoods (15, 6) | cliff pixels missed | Continued the high shelf through the matched return stack and restricted the rock turn to its exposed rim. |
| 0bc945 | Backwoods (24, 8) | this trunk is on the top part of the geometry making it lit weird | Fitted tree root tips to the planted foot and kept the trunk on its own side of the cliff. |
| 467b74 | Backwoods (24, 9) | model has wierd piece here | Fitted tree root tips to the planted foot and kept the trunk on its own side of the cliff. |
| 039ba6 | Farm (39, 3) | cliff pixels missed | Fitted the outer cliff caps to the narrow painted stone edge and kept the turf level at the join. |
| 10d6f1 | Farm (42, 3) | cliff pixels missed | Fitted the outer cliff caps to the narrow painted stone edge and kept the turf level at the join. |
| eccc8b | Forest (13, 59) | this gemeotry is weird, bolders on front and make dedicated grall like gemetry for this plant thing to cast shadows | Modeled a projecting fan, three hanging blades and the two exposed boulders on 447. |
| 47c6bc | Forest (33, 86) | theres something weird here its hard to understand. and on all sprites of this type | Preserved the submerged floor on uncovered bed frames and kept the water above it level even at concave banks. |
| 5b2a5a | Forest (38, 83) | still broken around plank | Seated the dry approaches at the first and last boards, including the angled shoulder beyond the last plank. |
| 73feab | Forest (41, 78) | still broken around plank | Seated the dry approaches at the first and last boards, including the angled shoulder beyond the last plank. |
| df8a77 | Forest (52, 99) | cliff column on left and right side of water fall should be vertically stacked | Aligned the wet-backed rock columns as vertical waterfall supports with a shared base socket. |
| cd0159 | Forest (62, 69) | still broken | Fitted the bank against the painted width of the timber end. All four seasons measure level ground at the land side and open water at the other side. |
| 0ffe33 | Forest (74, 59) | werid on sprites like this | Preserved the submerged floor on uncovered bed frames and kept the water above it level even at concave banks. |
| 9018db | Forest (79, 59) | weird on sprites like this | Preserved the submerged floor on uncovered bed frames and kept the water above it level even at concave banks. |
| dd7fa9 | Forest (103, 69) | should be cliff pixel | Reduced the turf lip on the 468 crest so the exposed rock begins higher and the boulder drops more steeply. |
| 891bc3 | Mountain (2, 37) | rock on ground | Retained the exposed stone at the bottom of the return and its contact with the path. |
| a23692 | Mountain (3, 4) | this whoe cliff edge is weird, should be up with the other cliff below | Continued the high shelf through the matched return stack and restricted the rock turn to its exposed rim. |
| 0e02de | Mountain (6, 21) | all this fence is on the ground | Refit the whole carpenter shop, including the annex roof, upright frontage, low porch step and side rails. |
| 7c9748 | Mountain (7, 17) | front on roof | Refit the whole carpenter shop, including the annex roof, upright frontage, low porch step and side rails. |
| 31350d | Mountain (9, 3) | when this is blocked it should be a face straight up | The drawn Mountain passage blocker now has an upright boulder stencil separate from the stair flight. |
| 434ba3 | Mountain (10, 25) | no porch | Refit the whole carpenter shop, including the annex roof, upright frontage, low porch step and side rails. |
| 2a2d32 | Mountain (11, 22) | front detail not like front of house at all | Refit the whole carpenter shop, including the annex roof, upright frontage, low porch step and side rails. |
| 59c27d | Mountain (14, 24) | you need to just actually look at this house before you try to model it | Refit the whole carpenter shop, including the annex roof, upright frontage, low porch step and side rails. |
| f486ff | Mountain (17, 6) | these root tips, all of them, should be projected onto the ground behind | Fitted tree root tips to the planted foot and kept the trunk on its own side of the cliff. |
| 84a3fb | Mountain (18, 37) | messed up here too | Continued the high shelf through the matched return stack and restricted the rock turn to its exposed rim. |
| 4c8cba | Mountain (20, 0) | this boulders should be vertical and the cliff above adapt | Reduced the turf lip on the 468 crest so the exposed rock begins higher and the boulder drops more steeply. |
| 0efa63 | Mountain (21, 35) | grass and cliff here messed up | Continued the high shelf through the matched return stack and restricted the rock turn to its exposed rim. |
| d5910b | Mountain (36, 8) | all the cliff down here should be up on the level with the cliff below | Continued the high shelf through the matched return stack and restricted the rock turn to its exposed rim. |
| 079b9b | Mountain (37, 0) | project root tips on to ground | Fitted tree root tips to the planted foot and kept the trunk on its own side of the cliff. |
| a3cdf3 | Mountain (40, 4) | all this cliff should be with the cliff below | Continued the high shelf through the matched return stack and restricted the rock turn to its exposed rim. |
| eb97ed | Mountain (41, 0) | project these root tips to the ground | Fitted tree root tips to the planted foot and kept the trunk on its own side of the cliff. |
| cf12aa | Town (4, 27) | broken grass here | Treated a transparent marker in the turf run as continuous upper grass. |
| 69a952 | Town (6, 30) | broken grass here | Treated a transparent marker in the turf run as continuous upper grass. |
| b4b80d | Town (8, 32) | broken here | Treated a transparent marker in the turf run as continuous upper grass. |
| 22f9c3 | Town (21, 11) | should just be straight up | Straightened the slide fascia and refit its supports inside the native silhouette. |
| 4e914b | Town (22, 4) | cliff missed | Matched the tapered lip to the adjoining stone and extended the illustrated cliff edge into the turn. |
| d858bf | Town (28, 5) | cliff missed | Matched the tapered lip to the adjoining stone and extended the illustrated cliff edge into the turn. |
| 7f0d51 | Town (41, 5) | cliff missed | Matched the tapered lip to the adjoining stone and extended the illustrated cliff edge into the turn. |

## Final dry terrain scan

Run the following from the repository root with the game binaries directory in `game` and the Content directory in `content`. Use the architecture that matches the installed xTile libraries.

```sh
dotnet run --project tools/cliff-audit -c Release -p:GamePath="$game" -- "$content" --final
```

Append one or more exact map asset names such as `Maps/BusStop` for a focused run. Each output line measures a map and season. The scan includes installed base maps with Back and Buildings layers and known outdoor cliff courses or outdoor and island sheets. It uses the shared terrain assembly, seeded guides, seasonal rock profiles and ground survey. Dynamic props, private terrain drafts, runtime map patches and water surfaces are outside this check.

For each pair of adjacent dry pixels the scan compares both ends of the common edge after projection. It repeats the comparison without grass relief to isolate gaps introduced by the grass pass. A gap over 0.01 on a previously joined edge fails the scan unless the renderer closes a real rock lip within two grass tiers. The scanner counts these closures in `capJoints`. The Bus Stop also requires the expected west bench heights, continuous edges through the marked return and explicit support for every remaining dry step. Nonfinite heights fail everywhere.

At `ed886bf` the Mac run measured 301,329,408 dry samples and 601,839,168 edge pairs in 272 assemblies (68 maps × four seasons). It found zero new turf breaks, 2,308 closed lip joints and zero west return breaks. The eight remaining Bus Stop steps per season follow the back and side of the raised pasture. Across the full run, `drySteps` recorded 8,478 tile transitions including real changes of level. Use `dryEdges` and `largest` to locate candidates for inspection. The scan does not certify every existing drop or every rendered triangle.
