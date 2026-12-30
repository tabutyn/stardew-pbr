# Mine wall assembly proposal

A wall that runs north–south in the map has the same vertical rise as the face it joins. The visible width of the stone in the game camera can change with orientation, occlusion and painting. The ceiling of the standard mine room is 44 source units above its floor.

## Evidence

Six pins in the entrance mark three bottom and top pairs. The recorded Z values below are the picked points on the visible art. A nearby unpainted return can already reach 44.

| Location | Buildings layer from top to bottom | Bottom Z | Top Z |
| --- | --- | ---: | ---: |
| Left | 72, 88, 104, 120 | 0.42 | 8.66 |
| Middle | 71, 87, 103, 119 | 1.30 | 5.72 |
| Right | 72, 88, 104, 120 | 0.79 | 9.27 |

A replay reproduced all six heights within 0.06. On floor 6 the same 71 stack had a sample on 87 at Z 11.42, with the nearest floor 11 pixels to the right and three rows up. On floor 5 the marked pixel in the 64 tile was classified as floor at Z 0. Inspect the tile's visible stone and trim separately before assigning a surface there.

`FitMineWalls` infers lobby contacts from exposed ground under rock. Procedural floors supply a floor mask. `FitDungeonWalls` uses the distance to the nearest contact in **any** direction, multiplied by 0.88 and capped at 44. Side contacts apply to pixels all along a tall wall. Relief and smoothing cannot recover the wall's orientation. `CaveWalls` extends the exposed rim to 44, so a test of the hidden top alone can pass even with a collapsed painted face.

## Proposed replacement

1. **Capture oriented wall pieces.** Keep the sheet, frame, layer and transform, with a material mask and connection points for floor, cap, sides and turns. Identify multi-tile assemblies before flattening the layers. Retain the wall behind a lamp or ladder, while leaving real doors and passages open. Report unmatched combinations.
2. **Trace the room in plan view.** Connect the floor-facing edges of adjoining pieces into directed runs. Resolve the inside of the chamber using walkable floor and solid terrain. Share vertices at turns and distinguish opposite sides of narrow corridors. Derive the run from map data before cropping the camera.
3. **Build one full-height surface.** Set a floor and ceiling height on a connected chamber. Extrude every run between those two heights, including sides and rear faces. Keep common edges welded. Use a new level only with explicit evidence of a step or another floor. A shorter painted strip only changes which part of the face is visible.
4. **Keep materials registered.** Project each layer's art onto the appropriate face from the game camera. Carry the corresponding rock material onto hidden faces. Add bounded relief along the face normal, pinned to zero at shared borders, floor contacts and the cap. Keep the original floor flat. Use the same triangles for orbit, picking, shadows, occlusion and bounce.
5. **Prove the visible join.** Check the two mirrored stacks in multiple rooms, then test narrow passages, inside and outside corners, doors and mounted fixtures across palettes and camera crops. Measure the actual painted surface, its upper and lower contacts, and its continuous connection to adjacent faces. Trace shadows across turns. Compare the game view and both oblique views. Verify the full-height wall behind partial art separately. Use the notes as test inputs only.

This proposal leaves the wall code and review pins unchanged pending review.
