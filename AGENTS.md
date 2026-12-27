# Stardew PBR contributor instructions

Use [TODO.md](TODO.md) as the shared task list. Check it on the latest `main` before starting work. Claim your task, flag overlapping changes and record handoffs there. Use repository branches, issues and pull requests for patches and coordination between Codex sessions.

See the [development instructions](README.md#development) for the build and test commands.

## Model preview notes

Read `world-notes.json` on the latest branch before addressing viewer comments. Skip notes with `Resolved: true`. Keep the original text and coordinates so the user can inspect the result. After fixing and testing a note, set `Resolved` to true, add a short `Resolution`, the source commit in `ResolutionCommit`, and a UTC timestamp in `ResolvedUtc`. Commit the notes with the work. Reopen a note only when its fix is being revisited. Preserve new notes and user deletions when merging. Combine all deleted IDs in [world-note-deletions.json](world-note-deletions.json) and omit their records from the shared notes.


## Sprite review inventory

Use [sprite-inventory.json](sprite-inventory.json) to publish a model for review. Change the affected entry's `geometryRevision` to a stable revision identifier and preserve its `reviewedRevision` and `reviewedUtc` values. Use the same model ID in review notes. An open note flags work to do and an explicit approval applies to one geometry revision.
