# Farm, Backwoods, Mountain and Town field audit

The 31 pins from the Mac session on 30 December 2026 intersect 42 distinct atlas frames across the original map layers. The table records the state of this pass. See [world notes](../../world-notes.json) for current status and exact 3D points. The yard slide shares the Town assembly.

## Follow-up across the map

The 28 outstanding rows below, 25 new Mac notes, one reopened van note and nine Forest notes are now ready for review. [Replay these 63 points](README.md#replaying-resolved-notes) to check the same source layers again. The run found 85 atlas frames and 69,593 placements across 259 original map layouts. The shared terrain builder checked 10,173,952 cell samples across 23 applicable layouts and four seasons. A matching atlas number is a candidate for inspection. Moving objects and the final lighting still need a visual check in play.

Start with the Mountain carpenter shop, the Bus Stop cart and upper grass, Town fences and evening shop lights, then the Forest planks and waterfall sides. At the Bus Stop path marker `ad414`, the note recorded no live model ID. Check the silhouette again with the original object present.

## What to fix once

1. **Resolve terrain by connected formation.** Frame 294 appears 97 times across 17 base maps and 34 layer combinations. At Backwoods (15,6) it sits over grass on Buildings. Both Mountain examples use it on Back. Three Town grass pins intersect frame 317 on AlwaysFront. A rule based only on the uppermost pixel or one layer will miss other uses. Collect all candidate layers and the adjoining courses before clipping a camera window. Let the assembled rock mesh set the vertical step, use the terrain guides for ground infill, and share edge vertices. Preserve intentional vertical faces at blocked transitions.
2. **Separate support from visible paint.** A tree or fence needs one support surface at its planted footprint. Fit the lower edge of the roots to that same surface, constrained to its side of the cliff. A canopy, overlapping ridge or painted shadow can win the visible pixel while the root needs the ground below. Check the reconstructed contact against the selected ground, including off-screen roots.
3. **Validate whole assemblies.** Four notes on the carpenter shop hit different layers of one structure. Recover the footprint, porch, façade and roof together. Keep authored shadow ink separate. Check that the porch is walkable, roof edges meet walls and the fence has volume.
4. **Use one pin as a regression seed.** Run the [pin survey](README.md#expand-a-pin-into-related-map-locations), then test every affected stack and its neighbours for missed paint, unsupported contacts and unexpected height differences across camera boundaries and seasons. The survey identifies candidates. Only a geometry check or visual review can establish failure.

## Reading the tables

Coordinates are original map tiles. Atlas numbers follow the native layer order. Unqualified numbers use the outdoor sheet. The test projects a pin to the source map with (X, Y − Z) and divides by 16. These are the native layers under a pin, which may differ from the object that received the click. The survey reads base maps and cannot infer a modded map or a hidden runtime entity.

### Terrain runs and surface ownership

| Pin | Map tile | Native layers | Comment | Result |
| --- | --- | --- | --- | --- |
| 10d6f | Farm (42, 3) | Back 537, Buildings 441 | cliff pixels missed | Ready to review |
| 039ba | Farm (39, 3) | Back 176, Buildings 444 | cliff pixels missed | Ready to review |
| 60827 | Backwoods (15, 6) | Back 175, Buildings 294 | cliff pixels missed | Ready to review |
| a2369 | Mountain (3, 4) | Back 380, Buildings 369 | this whoe cliff edge is weird, should be up with the other cliff below | Ready to review |
| 31350 | Mountain (9, 3) | Back 405, Back2 shadow-9 | when this is blocked it should be a face straight up | Ready to review |
| 4c8cb | Mountain (20, 0) | Back 175, Buildings 468 | this boulders should be vertical and the cliff above adapt | Ready to review |
| d5910 | Mountain (36, 8) | Back 175, Buildings 344 | all the cliff down here should be up on the level with the cliff below | Ready to review |
| a3cdf | Mountain (40, 4) | Back 344, Buildings 344 | all this cliff should be with the cliff below | Ready to review |
| 0efa6 | Mountain (21, 35) | Back 294 | grass and cliff here messed up | Ready to review |
| 84a3f | Mountain (18, 37) | Back 294 | messed up here too | Ready to review |
| 891bc | Mountain (2, 37) | Back 326, Buildings 519, Paths 519 | rock on ground | Ready to review |
| 7f0d5 | Town (41, 5) | Back 175, Buildings 470 | cliff missed | Ready to review |
| d858b | Town (28, 5) | Back 175, Buildings 440 | cliff missed | Ready to review |
| 4e914 | Town (22, 4) | Back 175, Buildings 440 | cliff missed | Ready to review |
| cf12a | Town (4, 27) | Back 256, Buildings 412, Front 175, AlwaysFront 317 | broken grass here | Ready to review |
| 69a95 | Town (6, 30) | Back 150, Buildings 175, AlwaysFront 317 | broken grass here | Ready to review |
| b4b80 | Town (8, 32) | Back 150, Buildings 317, Front 317, AlwaysFront 317 | broken here | Ready to review |

### Roots and tree support

| Pin | Map tile | Native layers | Comment | Result |
| --- | --- | --- | --- | --- |
| 467b7 | Backwoods (24, 9) | Back 351 | model has wierd piece here | Ready to review |
| 0bc94 | Backwoods (24, 8) | Back 405 | this trunk is on the top part of the geometry making it lit weird | Ready to review |
| f486f | Mountain (17, 6) | Back 278, Buildings outdoors2-196 | these root tips, all of them, should be projected onto the ground behind | Ready to review |
| eb97e | Mountain (41, 0) | Back 405, Buildings 144 | project these root tips to the ground | Ready to review |
| 079b9 | Mountain (37, 0) | Back 175, Buildings 158 | project root tips on to ground | Ready to review |

### Carpenter shop and fence

| Pin | Map tile | Native layers | Comment | Result |
| --- | --- | --- | --- | --- |
| 0e02d | Mountain (6, 21) | Back 630, Back2 shadow-1, Buildings 811 | all this fence is on the ground | Ready to review |
| 7c974 | Mountain (7, 17) | Back 175, Buildings 492, Front 712 | front on roof | Ready to review |
| 2a2d3 | Mountain (11, 22) | Back 681, Front 841 | front detail not like front of house at all | Ready to review |
| 434ba | Mountain (10, 25) | Back 681, Buildings 915, Buildings2 shadow-27, Buildings3 shadow-149 | no porch | Ready to review |
| 59c27 | Mountain (14, 24) | Back 681, Back2 shadow-95, Buildings 894 | you need to just actually look at this house before you try to model it | Ready to review |

### Playground

| Pin | Map tile | Native layers | Comment | Result |
| --- | --- | --- | --- | --- |
| c77b5 | Town (21, 11) | Back town-1064, AlwaysFront town-1198 | model slide as half cylinder | Ready to review |
| d28fe | Town (21, 10) | Back town-1032, AlwaysFront town-1166 | this cylinder slide needs more work to match top and bottom | Ready to review |
| 22f9c | Town (21, 11) | Back town-1064, AlwaysFront town-1198 | should just be straight up | Ready to review |
| d9a8f | Town (15, 13) | Back town-1064, Buildings town-1256 | remove bakes shadows under swings | Ready to review |
