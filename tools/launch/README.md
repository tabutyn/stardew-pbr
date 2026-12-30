# Stardew PBR launchers

The three shortcuts build the current shared `main` and reuse that build until it changes. Each machine uses its own offline SMAPI copy and an existing local save. Terrain Review requires a Standard Farm. Object Review can use any configured single-player save. The shortcuts keep the save folders and terrain drafts in place.

## Farm lighting comparison

For the offline Standard Farm auto-load (`play`), set `PBR_LAUNCH_NIGHT=1` for one launch to preview 10 PM outside the farmhouse. On Unix, use `PBR_LAUNCH_NIGHT=1 bash tools/launch/launch.sh game` with `latest_save` and `latest_profile` set to your offline copy. The game clock continues. Choose **Time of day → Live** to follow it. This flag has no effect in the title menu or either review mode.

## Terrain Review start view

To pick a starting view for one offline profile, put a file named `start-view.txt` in the folder configured for terrain edits. Put one word on its first line. Use `forest` to open the full Cindersap Forest over the saved season’s art, `forest-height` to open Height Map, or `forest-orbit` for a lit orbit beside the ranch. The matching choices for the north trail are `backwoods` and `backwoods-height`. Removing this preference restores the Standard Farm north cliff. Use `farm-path-orbit` to open lit orbit at the Farm’s north path. Use `town-east-orbit` to inspect the east Town cliff in lit orbit or `town-west-orbit` for the west entrance. Use `town-stairs-orbit` to center the camera on the west stairs or `town-landing-orbit` for a close view of the right cliff turning south at the upper landing. Use `town-approach-orbit` to look down on the slope behind the landing. Use `town-west-height` to inspect the entrance in Height Map. Use `town-river-height` for the north river bends or `town-river-orbit` for the same area in lit orbit. Use `town-bend-orbit` for the exposed side of rock 324 at tile (59, 49). Height Map shows the map sprites by default. Press M to compare with plain grayscale. Hover for the tile ID, sheet, layer and solved height. A one-run `PBR_TERRAIN_VIEW` setting takes priority. The preference never changes the save, the map drawings, normal play or Object Review.

To verify a refresh, check the SMAPI log for `Loaded Stardew PBR build` followed by the first 12 characters of the commit. When Terrain Review opens on the Standard Farm, `Terrain Review fitted` reports the count of rock columns used for the current drawing.

## Stair review

In **Terrain Review**, press **Page Down** to open lit orbit above the central stone steps in Town. You can also use the `stair-review` start view to open directly at this first stop. Press it again to visit the west stone steps, north and east timber steps, Forest west and sewer steps, and the Backwoods south steps. **Page Up** goes in reverse and starts at Backwoods. The route wraps around. Wait for the camera to settle before moving again.

The camera targets the middle of the top step on each assembled flight. The shortcuts move the farmer on this offline visit and leave the saved start view and terrain lines alone. Finish a stroke or close the note editor before changing locations.

## Windows

Create `%LOCALAPPDATA%\StardewPBRLauncher\settings.json` with your local paths. The `Game` folder contains `StardewModdingAPI.exe`. The `Profile` folder contains `StardewValley\Saves`. Set `Save` to the name of a folder in `Saves`. If you have a separate terrain review profile, use the optional `TerrainRuntime` and point `TerrainEdits` at its existing draft directory. `GitHubAccount` is optional when the default account has access to the repo.

```json
{
  "Repo": "C:/Repos/stardew-pbr",
  "Runtime": {
    "Game": "D:/StardewOffline/Game",
    "Profile": "D:/StardewOffline/Profile",
    "Save": "MyFarm_123456789"
  },
  "TerrainEdits": "C:/Repos/stardew-pbr/terrain-edits"
}
```

Run once from the checkout to install or refresh the three Start menu entries.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/launch/Launch.ps1 -Install
```

Use `-Mode game`, `-Mode terrain` or `-Mode objects` to launch directly. Add `-PrepareOnly` to verify the build and offline save without opening the game.

## macOS and Linux

Save the machine's paths in `~/.config/stardew-pbr-launcher/settings.sh` or under your configured `XDG_CONFIG_HOME`. Use the isolated profile directory containing `StardewValley/Saves`. On macOS, the game directory is usually the offline bundle's `Game/MacOS` directory. On Linux, use the offline directory with the executable `StardewModdingAPI`. Set `dotnet` to the SDK's full path when it is outside the desktop session's search path.

```bash
repo='/absolute/path/to/stardew-pbr'
game='/absolute/path/to/offline/game'
profile='/absolute/path/to/offline/profile/.config'
save='MyFarm_123456789'
dotnet='/absolute/path/to/dotnet'
# Optional overrides for an existing separate terrain review profile.
# terrain_game='/absolute/path/to/terrain/game'
# terrain_profile='/absolute/path/to/terrain/profile/.config'
# terrain_save='MyTerrainFarm_987654321'
# terrain_edits='/absolute/path/to/existing/terrain-edits'
# Optional Standard Farm save to open directly from Latest.
# latest_profile="$terrain_profile"
# latest_save="$terrain_save"
```

With `latest_save` set, Latest opens that Standard Farm for ordinary play and reads the same terrain drafts as Terrain Review. The Mac and Linux shortcuts fetch shared `main` on each launch. When local `main` already includes the fetched commit, they build the local tip so committed review fixes are available before publication. Otherwise they fast-forward when safe. If that would disturb local edits or the branches have diverged, they build the fetched archive and leave the checkout, notes and terrain drawings in place.

```bash
bash tools/launch/launch.sh install
```

On macOS, the three `.command` files appear in **Applications → Stardew PBR** in your home folder. On Linux, the three entries appear in the application menu. The scripts use SMAPI's documented environment settings to select the built mod directory. [SMAPI launcher settings](https://github.com/Pathoschild/SMAPI/blob/develop/docs/technical/smapi.md#environment-variables)

Run `bash tools/launch/launch.sh terrain --prepare` for a build and save check. Use `game` or `objects` in place of `terrain` to check the other modes. Omit `--prepare` to open the game.
