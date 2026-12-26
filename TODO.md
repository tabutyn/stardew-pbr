# Stardew PBR task list

Use this list for work that needs coordination across Windows, macOS and Linux.

- Pull the latest `main` before choosing a task. Claim a row by adding your name or platform, branch and starting commit. If another task touches the same code, note the dependency in both rows before editing.
- Use **Open**, **In progress**, **Ready for review**, or **Blocked**. Add a short note when the status changes. When handing off, link a branch, commit or pull request and record the checks you ran. Mention any merge order or remaining checks.
- If you lack write access to `main`, put your claim or handoff in an issue or pull request here. The person integrating the change can update the row.
- Pull again before pushing a list update and preserve other contributors' entries. After merging a task, record its commit under **Recently merged** and remove its active row.

## Open and active work

| Task | Status | Owner | Branch or PR | Notes |
| --- | --- | --- | --- | --- |
| Shared per-map terrain model | In progress | Windows | `main` from `a3b1f59` | Move authored terrain to durable map files and preserve old elevation edits. Scope is terrain storage, rebuild inputs and editor saves. |
| Stabilize freehand cliff strokes in the terrain editor | In progress | macOS | mac/cliff-stroke, a3b1f59 | Keep the guide on its starting projection and preserve the terrain solver and existing edits. |
| Reduce pauses on first entry to a large map | Open | — | — | The Windows 1080p transition run had a 191.8 ms frame on first farm entry. Measure game-thread capture separately from background scene preparation. |
| Improve frame pacing during dense edits and scene refreshes | Open | — | — | The mixed-object replay averaged about 60 FPS while reusing the scene. A separate run that forced a scene refresh had a 94 ms frame. Compare the same workload with and without a refresh, and record the 95th and 99th percentile frame times. |

## Recently merged

| Work | Commit | Verification |
| --- | --- | --- |
| Game-angle elevation tint on native sprites and compact editor tools | [7e15f64](https://github.com/tabutyn/stardew-pbr/commit/7e15f64) | macOS Release passed 1,321 checks with zero build warnings or errors. River Test matched all 1,331,200 source map texels, verified independently toggled tools and tint, and drew and undid a cliff at the game angle. |
| Player-following F6 terrain editor with height pins and authored cliff cuts | [6629329](https://github.com/tabutyn/stardew-pbr/commit/6629329) | macOS merged Release passed 1,319 checks with zero build warnings or errors. River Test verified live farmer tracking, a height edit, a painted cliff stroke and undo without leaving the location. |
| North Farm cliff crest, orchard fruit, mailbox indicator and Backspace | [a426ec0](https://github.com/tabutyn/stardew-pbr/commit/a426ec07c0542e7db6a0120870736f2d6264401d), [2f892d5](https://github.com/tabutyn/stardew-pbr/commit/2f892d543c1810ed075bd38e0e8b74d94e58dbd1) | Windows Release build and 1,310 checks passed. Offline Standard Farm replay confirmed the vertical face at the pin, three attached orchard fruit sprites and both mail panels at the mailbox. |
| 30° reconstruction, 60° front stairs, and top-down elevation review | [e4e4bee](https://github.com/tabutyn/stardew-pbr/commit/e4e4beefe0851931b9684b95d2d7c21208741f8d) | macOS Release passed 1,307 checks with zero build warnings or errors. All five native Hill-top flights measured 59.53° and met both landings exactly. The same native sample rendered five height bands. Press H in F6 to review the elevation map. |
| F6 note status, multiline editor, flat playable ground and vertical farm banks | [dc3e2c7](https://github.com/tabutyn/stardew-pbr/commit/dc3e2c795eafc450e1ff247bfef3e6bed553e978), [d1c1c98](https://github.com/tabutyn/stardew-pbr/commit/d1c1c982d5ec44970a25205fef6870263a07299d) | Windows Release build passed with zero warnings and errors and 1,302 checks. Fixed notes remain visible in green with their resolution and source commit. In-game visual confirmation remains available in the viewer. |
| Connected painted Hill-top cliff rim and stair-side slope | [474660c](https://github.com/tabutyn/stardew-pbr/commit/474660c9e54e98a60338b28d5d5fe53d4fd0f574) | macOS passed 1,291 Release checks. Native front rim is continuous over 160 columns, 4,524 wall joins matched, the new shoulder rises east and all five stair runs match. The two notes are retained for playtest. |
| Hill-top cliff and elevation follow-ups plus the Standard Farm cave | [56c8b34](https://github.com/tabutyn/stardew-pbr/commit/56c8b34079d4c6d1d956ba1eae2d71e59454d5e0) | macOS passed 1,287 Release checks. Native captures verified the five Hill-top notes and all five stair runs, including the earlier stair and wall fixes. Standard Farm static samples outside the cave matched baseline. The native two-tile lintel retained its outline and left the passage open. Viewer notes retained for playtest. |
| Vertical painted cliff at the eastern Hill-top stair | [8daac70](https://github.com/tabutyn/stardew-pbr/commit/8daac70fe735d20305695aea2f217a9c2b749427) | macOS passed 1,284 Release checks. River Test verified the marked column is vertical across all 64 painted rock pixels, the ground beneath is flat, and the stairs are still 45.81 degrees. |
| Standard Farm vertical cliff faces, stenciled edges and cave lintel from six F6 notes | [abad9d3](https://github.com/tabutyn/stardew-pbr/commit/abad9d34e3d4bbeaf304d29b9f16303446cafd9a) | Windows Release build and 1,281 checks passed, including vertical faces and open cave clearance. Notes retained for playtest. |
| Hill-top stair incline from the F6 note | [7edfeeb](https://github.com/tabutyn/stardew-pbr/commit/7edfeeb) | macOS passed 1,279 Release checks. The native marked flight measured 45.81 degrees with connected upper and lower landings. |
| Standard Farm interior cliff shelf at the F6 note | [8d27bef](https://github.com/tabutyn/stardew-pbr/commit/8d27befa7b02e8de009e21eea4206e116270929f) | Windows Release build and 1,276 checks passed. The native Farm map now places X 630, Y 50 on the 32-pixel shelf; the adjacent valley stays at zero. Original note retained for playtest. |
| Damped lantern motion and scenery collision | [40f35a4](https://github.com/tabutyn/stardew-pbr/commit/40f35a41452a51e99c93bde587ff6dfad2376886) | macOS passed 1,274 Release checks. The River Test lamp stayed clear on 12 farmhouse and 12 tree collision paths. |
| Room walls, wall-mounted and tabletop furniture, porch footing and orbit item use | [edb9031](https://github.com/tabutyn/stardew-pbr/commit/edb9031e183018199b2ce57b0e0c324bb21246bf) | macOS passed 1,268 Release checks. River Test verified the native wall and tabletop mounts, porch elevation, and registration of the tool-targeting hook. |
| Cliff lip, wall and toe shadows | [7be69a8](https://github.com/tabutyn/stardew-pbr/commit/7be69a8db667020a38d09a98f1a4d0ada446541b) | macOS passed 1,263 Release checks. In the native Hill-top Farm check, 13,328 of 13,846 sampled front rays reached the lamp and all reverse rays were blocked. |
| F6 note text input via the game window | Ready for review | Windows | this commit | Use native text-input events while editing. Release build and 1,268 checks passed. Interactive typing needs playtest verification. |
| Persistent F6 world notes | [560b8f9](https://github.com/tabutyn/stardew-pbr/commit/560b8f942c4f7e8346d71ade022b078838d84b60) | Release build and JSON persistence checks. Windows rebuilt the latest shared revision with 1,263 passing checks and launched the offline viewer with the repo notes file configured. |

| Work | Commit | Verification |
| --- | --- | --- |
| Continuous indoor walls, neutral grey unseen faces and tabletop item contact heights | [2a0803c](https://github.com/tabutyn/stardew-pbr/commit/2a0803c885c5575c7e843b5cac8897c18c22207a) | macOS passed 1,251 Release checks and rebuilt with zero warnings or errors. Native gameplay verification remains open. |
| Native terrain feature updates for crops, grass and young trees, alongside the Island North terrain and canopy fixes | [f6eb5ba](https://github.com/tabutyn/stardew-pbr/commit/f6eb5ba221110dcb8e6d9265b65423ff1d2053f5) | Windows, macOS and Linux passed 1,245 Release checks and produced the same DLL. The Windows mixed replay completed 190,080 edits with zero scene rebuilds or ownership errors. |
| Shared cross-platform task list | [4f970c9](https://github.com/tabutyn/stardew-pbr/commit/4f970c90226da49ad546d9b1b18b8b1d999f7f83) | macOS fast-forwarded, passed 1,245 Release checks, and rebuilt the same DLL as the shared cutoff. |
