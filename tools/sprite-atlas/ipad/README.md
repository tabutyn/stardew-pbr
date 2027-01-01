# Sprite Atlas on iPad

The iPad runs the same static map builder and survey renderer as the [desktop reviewer](../README.md). It opens **AbandonedJojaMart** with local maps. The Mac can be asleep and the iPad can be in airplane mode. The preview uses the maps and model catalog bundled at install time. Live save data, actors and current renovations are outside the preview.

Use [Lights](../README.md#room-lights) on an interior to place and resize ceiling panels with touch or Pencil. Rebuild the app with the updated editor bundle and shared builder together. A saved layout works offline and syncs when the connection returns.

## First room

1. Choose Background in **Layer** and tap (2, 2) to select #102. Switch to Buildings and tap the cell to select #17. Pencil taps work on buttons, lists and menus. **Merged** shows the drawing layers together. **Terrain** shows what the builder used.
2. Tap the role beside the ID. **Wall** stands the sprite up, **Floor** removes the inferred wall across that cell and enables modeling, and **Fixture** uses a model or an upright sprite. Check **Lay flat** under Fixture to lay just that sprite down. The menu also offers **Trim**, **Overlay** and **Empty**. See the [room role guide](../README.md#comparing-map-layers) for the effect on a connected model. A change saves locally and rebuilds. It applies to all matching interiors with that sheet, column count, sprite ID and layer. The undo arrow restores automatic placement.
3. Tap **3D** to inspect the room, drag to rotate and use **Fit selection** to center on the tile. **Rebuild** forces a fresh build. On the Mac, **Z** toggles the view and **R** rebuilds.
4. Try **Model floor** on #106 at (6, 10). Draw an outline with **Line** or **Freehand** in as many strokes as you need. Choose **Select face** and tap the enclosed region on the 17 × 17 vertex grid or in the isolated 3D preview. Pick a surface and tap **Apply to face**. For thin floorboard seams, use **Groove**. Use **Pan**, **45°** and the zoom buttons with touch or Pencil. **In place** previews the result. **Save & rebuild** commits the drawing locally.
5. For a multi-layer model, use **Objects → New object**, pick the source tiles across layers, then **Start modeling**. The grid shares vertices across tile boundaries. The list contains your own objects on this map. A **Fixture** is a role in the room builder. For outdoor cliffs, try Farm #296 and tap **Edit** by the textured preview. Paint on the 3D surface. **Rotate** and **Erase / lower** replace the desktop modifier keys. Finish with **Save mesh**.

## Touch controls

- Pinch to zoom the 2D map, room, drawing and 3D previews. Tap with two fingers to undo a step. In the tile picker it undoes a membership change. In the map it undoes your latest role change on that map.
- **Select line** picks a stroke. **Select face** picks an enclosed area or marked pixels. Tap the selection on the drawing or isolated model, then use **Delete** under the drawing. The **Outlines** switch controls both views.
- **Pixels** starts with **Flat top** and a blank height. The selection retains its current elevations. Tap the height or bevel with Pencil or a finger for the number pad. **Clear** and **Done** on a flat height restore **Keep**. Enter 0 to explicitly level it at zero.
- **Apply to** sets the scope of an object. **This location only** keeps it unique. **All matches on this map** repeats the model wherever all chosen layers and sprites match. Floors always apply to matching floor sprites. **Not saved** means the draft still needs **Save & rebuild**.

## Saving and reconnecting

The status strip at the top shows sync state. The app saves roles, meshes, shared boundaries and drawings in Application Support. Save open models before closing the app. Unpublished brush strokes and open stencil drafts are temporary. Removing the app also removes any local work that has yet to sync.

The iPad checks on launch, on return to the foreground, after saves and every 18 seconds while active. Tap the strip to check immediately. While offline, keep working. The next successful check compares local and cloud changes with the last acknowledged version. Independent changes merge automatically. If two devices changed the same item differently, tap the conflict count and choose the local or cloud version for that item. The next conflict appears separately. **Later** leaves the item pending while unrelated changes keep syncing. The app backs up both choices locally. If the item changes again, the old prompt expires. An edit made to a deleted item also requires a decision.

The Mac agent syncs the desktop Atlas files at login. The [desktop reviewer](http://127.0.0.1:47831/#map=AbandonedJojaMart) refreshes automatically when new edits arrive. Save or close any open draft to see them. Use a matching mod build to see the new models in the game. Update both builders when map inputs, the catalog or builder code changes.

## Other development machines

Use a separate Worker secret for each development computer, such as `WINDOWS_TOKEN` or `LINUX_TOKEN`. Store only that computer’s private value in a file named `HOST_TOKEN` in its own `AtlasCloud` directory. Keep this directory readable only by your account. On Windows it lives under `%LOCALAPPDATA%\StardewPBR`, and on Linux under `~/.local/share/StardewPBR`. Keep credentials out of the checkout and browser. Revoke a computer by removing its corresponding Worker secret.

Start the hosted [desktop reviewer](../README.md#shared-edits-and-git) at login for automatic syncing. The host recognizes the paired directory, writes to the same local files the game reads, and serves only on the loopback interface. Use `--serve 47832` if the default port 47831 already has a reviewer. For an alternate deployment, set both `ATLAS_WORKER` to the private HTTPS origin and `ATLAS_SYNC_DIR` to the directory holding its credential. An absolute `PBR_SPRITE_ASSIGNMENTS` path isolates local tests from automatic pairing.

## Private installation

Work from `tools/sprite-atlas` on a Mac. Generate the maps and HTML using the [desktop steps](../README.md) and build the Release survey with .NET 8. Set `GAME` to the installed game directory and `CONTENT` to its Content directory. Keep all packaged game inputs and signed builds local.

For a **new** deployment, create a private directory at `~/Library/Application Support/StardewPBR/AtlasCloud` (mode 700). Store separate random base64url secrets, 32–128 characters each, in `HOST_TOKEN` and `PAD_TOKEN` (mode 600). Reuse the existing files on updates. In a signed-in Wrangler 4 shell, provision the Worker and its private R2 bucket once.

```sh
cloud="$HOME/Library/Application Support/StardewPBR/AtlasCloud"
(
  cd ipad/Cloud
  wrangler r2 bucket create pbr-sprite-atlas
  wrangler deploy
  wrangler secret put HOST_TOKEN < "$cloud/HOST_TOKEN"
  wrangler secret put PAD_TOKEN < "$cloud/PAD_TOKEN"
)
```

Use the deployed HTTPS origin without a path as `ORIGIN`. Only the native clients authenticate. Each changed label, mesh interior, edge, corner or drawing gets its own immutable R2 revision under `v2/files/`. The Worker stages changed references under `v2/batches/` and conditionally updates `v2/index.json` so related edits appear together. Clients cache file revisions locally, fetch changed files and retry concurrent writes against the latest index. The previous `v1/current.json` stays read-only for import. Upgrade older clients before resuming edits. Maps, artwork, game binaries and saves stay on the devices. The app uses its own bundle ID, Keychain item, Worker and bucket.

Install the Mac reviewer with `RUNTIME` pointing to the standalone .NET 8 runtime directory containing the matching `dotnet` executable. Stop any manually started reviewer on port 47831 first.

```sh
python3 ipad/install.py --worker "$ORIGIN" mac --dotnet "$RUNTIME" --content "$CONTENT"
```

The installer copies the build, map inputs and runtime under `AtlasCloud`. It installs the login agent `com.ballrollergames.pbr.spriteatlas`. Check `Atlas.log` and `Errors.log` there. To stop the agent until login, run `launchctl bootout "gui/$(id -u)/com.ballrollergames.pbr.spriteatlas"`.

Use Xcode and the .NET 10 iOS workload for the iPad build. Pair and trust the development device, enable Developer Mode and use a valid profile covering `com.ballrollergames.pbr.spriteatlas`. Adjust the signing identity and profile name for the team. Set `UDID` to the paired device identifier.

```sh
dotnet workload install ios
dotnet build ipad/SpriteAtlas.csproj -c Release -r ios-arm64 \
  -p:GamePath="$GAME" -p:AtlasContent="$CONTENT" \
  -p:CodesignKey="Apple Development" -p:CodesignProvision="iOS Team Provisioning Profile: *"
python3 ipad/install.py --worker "$ORIGIN" ipad --device "$UDID" \
  --app ipad/bin/Release/net10.0-ios/ios-arm64/CliffAudit.app
```

The installer launches the app and checks for a new startup receipt. The app imports the one-time pairing file into its device-only Keychain item and removes the file. Verify **Cloud synced** in the status strip. A startup receipt alone confirms local startup.

## Camera timing in Simulator

During camera motion the native Metal layer draws the published triangles with simplified shading. The exact image, grid and depth selection return on release. The app falls back to the CPU for unsupported scenes, including sheets and signs, or when the upload would exceed three million vertices.

On the simulator, launch with `SIMCTL_CHILD_ATLAS_CHECK=orbit xcrun simctl launch --console <simulator-id> com.ballrollergames.pbr.spriteatlas`. For a paired device, launch the installed app with `xcrun devicectl device process launch --device <device-id> --environment-variables '{"ATLAS_CHECK":"orbit"}' com.ballrollergames.pbr.spriteatlas` from a stopped state. Read the receipt from `Library/Caches/AtlasMotionTest` inside the app container. The test rotates the initial room for 4.8 seconds and reports Metal submissions observed at display ticks, the 95th-percentile interval, and the wait for the full image on release. It also verifies that the app used binary frame delivery. Use the same simulator, build settings and starting room for comparisons. Device performance may differ.

## Offline regression check

Use a disposable Debug simulator install, a local Wrangler instance with isolated R2 storage, and test credentials. Pair it through `Library/Caches/AtlasSetup.json` with fields `Endpoint` (HTTP loopback), `Token` and `RequestId`. Stop the Worker. Launch with `SIMCTL_CHILD_ATLAS_CHECK=save` using `xcrun simctl launch --terminate-running-process --console "$SIM" com.ballrollergames.pbr.spriteatlas`. Repeat with `SIMCTL_CHILD_ATLAS_CHECK=verify` while still offline. Check that both passes print the same rebuilt geometry and triangle count. Restart the local Worker and check that a second test client receives both edits. The harness runs only on a Debug simulator paired to loopback.

## Two-client regression check

Use two terminals in `tools/sprite-atlas`, an empty disposable Wrangler storage directory and the local test token. Keep the installed agents on their normal ports. Build the desktop reviewer and bundle first. Then run the Worker in the first terminal.

```sh
cd ipad/Cloud
wrangler dev --local --ip 127.0.0.1 --port 48119 --var HOST_TOKEN:disposable_atlas_local_testing_0001 --persist-to "$(mktemp -d)"
```

In the second terminal, run `node check-sync.cjs "$CONTENT"`. Set `ATLAS_DOTNET` to the matching runtime executable if needed. The test uses two temporary profiles and checks independent edits during conflicts, per-item decisions, prompt expiry, concurrent deletion and mesh saves.
