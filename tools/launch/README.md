# Stardew PBR - Latest

**Stardew PBR - Latest** opens a configured offline Standard Farm or the title screen. Press **X** for graphics controls. Left-drag a surface to orbit around it and press **Esc** to return to play. The shortcut starts outdoors on the configured save. For a single indoor performance check, set `PBR_LAUNCH_FARMHOUSE=1` only in the launching process. Latest leaves the player in the farmhouse if they wake there. From another location, it uses the house's native interior entrance. Normal launches retain the outdoor start.

Use a **copy** of a Standard Farm save for development. Close any running game before starting another. The preparation commands below check paths, fetch shared `main` and build the mod without starting SMAPI or moving shortcuts.

## Upgrade from the two review shortcuts

1. Update the checkout containing your launcher to the latest shared `main`. Preserve any local changes. The running launcher only picks up new script code on its next invocation.
2. Run the preparation and install commands for your platform below. Keep **Stardew PBR - Latest** as the only shortcut. Unpin the retired entries from your Dock, taskbar or favorites. Check custom shortcuts and copies from other checkouts manually.
3. Open **Latest**. If your save starts with a story event, finish the dialogue before inspecting the world. Loading the same save again can replay the event.

Installation and normal startup archive recognized Object Review and Terrain Review shortcuts from the applications menu and desktop. The migration checks the launcher path and generated contents, skips customized or linked entries and keeps recovered shortcuts under the following user folders with a `.disabled` suffix.

| System | Archive |
| --- | --- |
| Mac | `~/Library/Application Support/Stardew PBR/Previous launchers` |
| Linux | `$XDG_STATE_HOME/stardew-pbr-launcher/retired` (defaults to `~/.local/state/stardew-pbr-launcher/retired`) |
| Windows | `%LOCALAPPDATA%\StardewPBRLauncher\RetiredShortcuts` |

Migration preserves saves, notes, approvals, saved terrain and graphics preferences. The retired `terrain` and `objects` commands fail before reading settings.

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
```

```bash
bash tools/launch/launch.sh --prepare
bash tools/launch/launch.sh install
```

The installer creates **Stardew PBR - Latest** under **Applications → Stardew PBR** on Mac or in the Linux applications menu. Use `bash tools/launch/launch.sh` to run directly. Set `latest_save=''` to open the title screen. Only configurations without `latest_save` or `latest_profile` fall back to an existing `terrain_save` and its game and profile.

## Windows

Save local paths in `%LOCALAPPDATA%\StardewPBRLauncher\settings.json`. The profile contains `StardewValley\Saves`.

```json
{
  "Repo": "C:/Repos/stardew-pbr",
  "LatestRuntime": {
    "Game": "D:/StardewOffline/Game",
    "Profile": "D:/StardewOffline/Profile",
    "Save": "MyStandardFarm_123456789"
  }
}
```

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/launch/Launch.ps1 -PrepareOnly
powershell -NoProfile -ExecutionPolicy Bypass -File tools/launch/Launch.ps1 -Install
```

To open the title screen, omit `Save` from `LatestRuntime`. If the entire `LatestRuntime` entry is absent, the launcher can use an existing `TerrainRuntime` with a save. A legacy `Runtime` alone opens the title screen.

## Shared work

Latest caches one build per commit. It advances local `main` only when safe and keeps a committed local `main` that includes newer work. It never pushes. Notes, approvals and graphics defaults stay outside the build cache. Sync changes to `graphics-defaults.json`, `sprite-inventory.json`, `world-notes.json` and `world-note-deletions.json` through Git. Historical terrain drawings stay in the repository. Latest does not read them.
