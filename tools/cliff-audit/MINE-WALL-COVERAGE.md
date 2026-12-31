# Mine wall coverage

## Which sprites were using fallback geometry?

On revision `c97b220`, 137 mine sprite IDs missed the stack matcher at least once. The table counts nonblank placements on Back, Buildings, Front and AlwaysFront across 61 numbered layouts, the lobby and five fixed caves. It includes obscured and repeated placements. A sprite could be fitted in one stack and missed elsewhere. The scan uses the sheet assigned to each installed layout.

| Wall family | Sprite IDs with at least one missed placement | Placements |
| --- | --- | ---: |
| Mossy wall rows | 7, 8, 23, 24, 39, 40, 55, 56 | 1642 |
| Foliage above rock | 9, 10, 11, 12, 13, 14, 15, 25, 26, 27, 28, 29, 30, 31, 41, 42, 43, 44, 45, 46, 47, 57, 58, 59, 60, 61, 62, 63 | 11281 |
| Lamp sockets and roots | 65, 66, 81, 82, 97, 98, 114 | 113 |
| Side runs and turns | 68, 84, 100, 111, 116, 127, 132, 143, 148, 159, 164, 175, 180, 191, 207, 223, 232, 236 | 2814 |
| Rear lips and ceiling trim | 79, 95, 196, 197, 205, 206, 213, 214, 215, 216, 220, 221, 230, 231 | 7857 |
| Skull entrance | 270, 286, 299, 300, 301, 302, 303, 315, 316, 317, 318, 319, 331, 332, 333, 334, 335, 347, 348, 349, 350, 351 | 22 |
| Straight and diagonal courses | 69, 70, 71, 72, 73, 74, 75, 76, 85, 87, 88, 89, 90, 92, 93, 94, 101, 103, 104, 105, 106, 107, 108, 109, 110, 117, 118, 119, 120, 121, 122, 123, 124, 125, 126, 133, 141, 142, 157, 158 | 1242 |

The 24,971 missed wall placements exclude an additional 578 placements of 140 and 188. These are floor dirt. Sprite 113 at the marked lamp already had a mesh. The mirrored lamp sockets used the wrong wick position and the opaque tray blocked the downward light.

The previous stack matcher also skipped the separate volcano atlas entirely. Its wall IDs use their own numbering. The basalt recipes cover 64–75, 91–93, 96, 107–109, 112, 123, 128, 139, 144–155, 160–171, 176–187, 192–203, 208–211, 224, 226–228, 240–244, 265–267, 269–271, 281–284, 287 and 297–303, 313–319.

## How the new assembly works

Each sheet and sprite supplies its own silhouette, relief and normals on a 16 × 16 quad grid. A complete stack selects the joint heights. A partial row gets its native socket, with a correction only where touching rows disagree. The surface under a second layer supplies the shared vertices at that placement. The visible layer supplies the rock detail. The lamp, bell and supporting timber have separate physical parts.

Long side runs stay at ceiling height with shallow relief until the front course descends. A cap over a second stack cannot start a second descent. The existing perimeter fit remains available for unsupported sheets and surfaces with no native sprite.

## Wall lanterns and ladder openings

Mine sprites 65, 66, 81 and 82 can each identify the same fixture across tile and layer seams. The diagonal mounts use 97 and 113. The wall builder groups these placements by the painted wick and anchors the lamp to the supporting rock after joining the rows. Root sprites 98 and 114 have no lamp. The housing, material and light persist when the game's glow markers disappear.

The metal shade, bracket and lower rim cast triangle shadows from other sources. For the bulb inside the housing, the renderer estimates the visible fraction of the glowing glass through the shade and lower rim. This avoids projecting a sharp black circle onto the floor. The surrounding rock and other objects still cast ordinary shadows. The estimate covers the circular shade and ring, without a separate self-shadow for the narrow bracket.

On 68 installed maps the audit grouped 1,072 lantern pieces into 496 mounts. It also checked the alpha mask of ladder sprite 173 across all 20 mine sheets. The native camera preserves signed depths below the lip. Orbit and lighting use the open cylinder and ladder mesh.

## Recheck after a game update

Run from the repository root with the game's Content directory.

```text
dotnet run --project tools/cliff-audit/CliffAudit.csproj -c Release "-p:GamePath=<game>" -- "<game>/Content" --mine-walls
```

The installed content check covered 68 maps including the volcano template, 43,717 nonblank placements and 2,796 mesh variants across 20 mine sheets and the basalt sheet. All placements bound to a mesh and no tested joins reversed the projected rows.

The audit checks placed sprite ownership, touching rows and every nonblank wall mesh in the installed mine and volcano palettes. It also includes fixture backings. Each palette and ID counts once in the mesh total, even where several layouts use it. This checks installed layouts and the sprite catalog. It cannot enumerate every arrangement generated during play.
