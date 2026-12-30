# Stardew PBR contributor instructions

Use [TODO.md](TODO.md) as the shared task list. Check it on the latest `main` before starting work. Claim your task, flag overlapping changes and record handoffs there. Use repository branches, issues and pull requests for patches and coordination between Codex sessions.

See the [development instructions](README.md#development) for the build and test commands.

## Shared world geometry and rendering

Gameplay, orbit, the developer yard and terrain editing must use the same world geometry and renderer. Add review destinations to the shared X scene catalog and graphics experiments to X → Graphics. Use only Stardew PBR - Latest on every platform. The separate Object Review and Terrain Review launchers are retired. Never create, invoke or pin them. Use X → Scenes for the developer yard and terrain editor. See [launcher migration](tools/launch/README.md) when upgrading an existing machine. Preserve the user’s starting location and avoid forcing a review stop at startup. Make improvements in the common mod path. Tools may select a scene, camera, lighting or diagnostic channel. Do not develop separate tool meshes, shadow proxies or preview-only renderers.

- Assemble the static world from reusable ground, wall, cliff, stair and other sprite models, using native tile layers and saved terrain guides for placement and joins. Reuse unchanged geometry across frames.
- Couple each dynamic sprite to its corresponding 3D model, pose and transform. Share repeated mesh data and update the affected instances when the game changes.
- Use the actual world triangles for lighting and shadow casting, including cutouts, gaps and overhangs. Keep the native 2D art registered to the same surfaces. Compare gameplay and tools on the same assets and record any fallback or remaining mismatch in TODO.md.

## Model preview notes

For new pins inspect `ModelId`, `Evidence.Surface` and the marked local PNG in `world-note-images/<note ID>.png` when available. Use the map layer stack as context for the picked part. Keep screenshots local to the machine that captured them. Preserve the JSON evidence when syncing or resolving notes.

Read `world-notes.json` on the latest branch before addressing viewer comments. Skip notes with `Resolved: true`. Keep the original text and coordinates so the user can inspect the result. After fixing and testing a note, set `Resolved` to true, add a short `Resolution`, the source commit in `ResolutionCommit`, and a UTC timestamp in `ResolvedUtc`. Commit the notes with the work. Reopen a note only when its fix is being revisited. Preserve new notes and user deletions when merging. Combine all deleted IDs in [world-note-deletions.json](world-note-deletions.json) and omit their records from the shared notes.


## Sprite review inventory

Use [sprite-inventory.json](sprite-inventory.json) to publish a model for review. Change the affected entry's `geometryRevision` to a stable revision identifier and preserve its `reviewedRevision` and `reviewedUtc` values. Use the same model ID in review notes. An open note flags work to do and an explicit approval applies to one geometry revision.

When syncing the developer yard, check the launcher's inventory for local decisions before updating the checkout. Carry those decisions into the shared inventory with their original timestamps, including `revokedUtc` for removals. The [approval merge command](README.md#developer-yard) preserves the receiving checkout's geometry revisions. Never infer approvals from resolved comments.
