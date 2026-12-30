# Stardew PBR - Latest

One shortcut fetches shared `main`, advances a clean checkout when safe, builds the committed revision once and opens your configured offline Standard Farm. Press **X** in play or orbit for **Scenes** and **Graphics**. With no explicit Standard Farm profile, Latest opens the title screen. The launcher rejects the retired `terrain` and `objects` arguments. Old start-view files have no effect.

Keep the existing offline game, saves and drafts. Choose a **copy** of a Standard Farm save for development. Close an existing game before launching another. Use the preparation command to test the paths and build without starting SMAPI.

## Upgrade from the two review shortcuts

1. Update the checkout containing your launcher to the latest shared `main`. Preserve any local changes. The running launcher only picks up new script code on its next invocation.
2. Run the preparation and install commands for your platform below. Keep **Stardew PBR - Latest** as the only shortcut. Unpin the retired entries from your Dock, taskbar or favorites. Check custom shortcuts and copies from other checkouts manually.
3. Open **Latest**. Use **X → Scenes → By place → Developer yard** for exhibits, **X → Scenes → Edit terrain here** for the current map, or **By topic** to find a review route.

The updated installer, successful preparation and normal startup archive recognized Object Review and Terrain Review shortcuts from the applications menu and desktop. The migration checks the launcher path and generated contents, skips customized or linked entries and keeps recovered shortcuts under the following user folders with a `.disabled` suffix.

| System | Archive |
| --- | --- |
| Mac | `~/Library/Application Support/Stardew PBR/Previous launchers` |
| Linux | `$XDG_STATE_HOME/stardew-pbr-launcher/retired` (defaults to `~/.local/state/stardew-pbr-launcher/retired`) |
| Windows | `%LOCALAPPDATA%\StardewPBRLauncher\RetiredShortcuts` |

Existing Standard Farm profile settings still work. The migration leaves saves, notes, approvals, terrain edits and graphics preferences in place.

## macOS and Linux

Save local paths in `~/.config/stardew-pbr-launcher/settings.sh` or under `XDG_CONFIG_HOME`. The profile contains `StardewValley/Saves`. The game folder contains the SMAPI executable.

```bash
repo='/absolute/path/to/stardew-pbr'
game='/absolute/path/to/offline/game'
profile='/absolute/path/to/offline/profile/.config'
latest_profile="$profile"
latest_save='MyStandardFarm_123456789'
dotnet='/absolute/path/to/dotnet'
# Optional when drafts already live outside the checkout
# terrain_edits='/absolute/path/to/existing/terrain-edits'
```

```bash
bash tools/launch/launch.sh --prepare
bash tools/launch/launch.sh install
```

The installer creates **Stardew PBR - Latest** under **Applications → Stardew PBR** on Mac or in the Linux applications menu. Use `bash tools/launch/launch.sh` to run directly. Existing `terrain_profile`, `terrain_game` and `terrain_save` are the fallback when `latest_save` is unset.

## Windows

Save local paths in `%LOCALAPPDATA%\StardewPBRLauncher\settings.json`. The profile contains `StardewValley\Saves`.

```json
{
  "Repo": "C:/Repos/stardew-pbr",
  "LatestRuntime": {
    "Game": "D:/StardewOffline/Game",
    "Profile": "D:/StardewOffline/Profile",
    "Save": "MyStandardFarm_123456789"
  },
  "TerrainEdits": "C:/Repos/stardew-pbr/terrain-edits"
}
```

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/launch/Launch.ps1 -PrepareOnly
powershell -NoProfile -ExecutionPolicy Bypass -File tools/launch/Launch.ps1 -Install
```

The Start menu entry prefers `LatestRuntime`, then an existing `TerrainRuntime` with a save. A legacy `Runtime` alone opens the title screen.

## Shared work

The launcher reads review records, graphics defaults and terrain from your checkout even when it builds in the cache. It never pushes. Commit and sync intentional changes to `graphics-defaults.json`, `sprite-inventory.json`, `world-notes.json`, `world-note-deletions.json` and `terrain-edits/` through Git. If an incoming change overlaps a draft, reconcile the draft before relying on updated review records.
