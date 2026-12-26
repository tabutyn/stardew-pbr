# Stardew PBR task list

Use this list for work that needs coordination across Windows, macOS and Linux.

- Pull the latest `main` before choosing a task. Claim a row by adding your name or platform, branch and starting commit. If another task touches the same code, note the dependency in both rows before editing.
- Use **Open**, **In progress**, **Ready for review**, or **Blocked**. Add a short note when the status changes. When handing off, link a branch, commit or pull request and record the checks you ran. Mention any merge order or remaining checks.
- If you lack write access to `main`, put your claim or handoff in an issue or pull request here. The person integrating the change can update the row.
- Pull again before pushing a list update and preserve other contributors' entries. After merging a task, record its commit under **Recently merged** and remove its active row.

## Open and active work

| Task | Status | Owner | Branch or PR | Notes |
| --- | --- | --- | --- | --- |
| Reduce pauses on first entry to a large map | Open | — | — | The Windows 1080p transition run had a 191.8 ms frame on first farm entry. Measure game-thread capture separately from background scene preparation. |
| Improve frame pacing during dense edits and scene refreshes | Open | — | — | The mixed-object replay averaged about 60 FPS while reusing the scene. A separate run that forced a scene refresh had a 94 ms frame. Compare the same workload with and without a refresh, and record the 95th and 99th percentile frame times. |

| Correct indoor wall reconstruction and tabletop object seating | In progress | macOS | main at 070c718 | Treat painted wall tops as continuous edges, keep back-wall upper art out of ground, use grey for unseen faces, and preserve tabletop height for shadows. Coordinate with any Capture, Scene, Structure or indoor model changes. |

## Recently merged

| Work | Commit | Verification |
| --- | --- | --- |
| Native terrain feature updates for crops, grass and young trees, alongside the Island North terrain and canopy fixes | [f6eb5ba](https://github.com/tabutyn/stardew-pbr/commit/f6eb5ba221110dcb8e6d9265b65423ff1d2053f5) | Windows, macOS and Linux passed 1,245 Release checks and produced the same DLL. The Windows mixed replay completed 190,080 edits with zero scene rebuilds or ownership errors. |
| Shared cross-platform task list | [4f970c9](https://github.com/tabutyn/stardew-pbr/commit/4f970c90226da49ad546d9b1b18b8b1d999f7f83) | macOS fast-forwarded, passed 1,245 Release checks, and rebuilt the same DLL as the shared cutoff. |
