# Sprite Atlas on iPad

The iPad runs the same static map builder and survey renderer as the [desktop reviewer](../README.md). It opens **AbandonedJojaMart** with local maps. The Mac can be asleep and the iPad can be in airplane mode. The preview uses the maps and model catalog bundled at install time. Live save data, actors and current renovations are outside the preview.

## First room

1. Select (2, 2). **Also here** lets you choose Background #102 or Buildings #17. Each has its own role. **Merged** shows the drawing layers together. **Terrain** shows what the builder used.
2. Tap the role beside the ID. **Wall** stands the sprite up, **Floor** places it flat and enables modeling, and **Surface** clears the structural assignment. A change saves locally and rebuilds. It applies to all matching interiors with that sheet, column count, sprite ID and layer. The undo arrow restores automatic placement.
3. Tap **3D** to inspect the room, drag to rotate and use **Fit selection** to center on the tile. **Rebuild** forces a fresh build. On the Mac, **Z** toggles the view and **R** rebuilds.
4. Try **Model floor** on #106 at (6, 10). Choose **Line** and **Inset** for a seam, or draw a closed outline for relief. Use **Pan**, **45°** and the zoom buttons with touch or Pencil. **In place** previews the result. **Save & rebuild** commits the drawing locally.
5. For a multi-layer model, use **Connected objects → My objects → New object**, pick the source tiles across layers, then **Start modeling**. For outdoor cliffs, try Farm #296 and tap **Edit** by the textured preview. Paint on the 3D surface. **Rotate** and **Erase / lower** replace the desktop modifier keys. Finish with **Save mesh**.

## Saving and reconnecting

The status strip at the top shows sync state. The app saves roles, meshes, shared boundaries and drawings in Application Support. Save open models before closing the app. Unpublished brush strokes and open stencil drafts are temporary. Removing the app also removes any local work that has yet to sync.

The iPad checks on launch, on return to the foreground, after saves and every 18 seconds while active. Tap the strip to check immediately. While offline, keep working. The next successful check compares local and cloud changes with the last acknowledged version. Independent changes merge automatically. If both devices changed the same item differently, tap **Conflicting edits** to choose which side to keep for the conflicting items. **Later** leaves them pending. A local backup is made before resolution. Stale uploads are rejected and retried against the new version.

The Mac agent syncs the desktop Atlas files at login. Refresh an already open [desktop reviewer](http://127.0.0.1:47831/#map=AbandonedJojaMart) after receiving edits. Use a matching mod build to see the new models in the game. Update both builders when map inputs, the catalog or builder code changes.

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

Use the deployed HTTPS origin without a path as `ORIGIN`. Only the native clients authenticate to `/state`. R2 holds the current saved edit library at `v1/current.json` and prior revisions under `v1/history/`. Maps, artwork, game binaries and saves stay on the devices. The app uses its own bundle ID, Keychain item, Worker and bucket.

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

## Offline regression check

Use a disposable Debug simulator install, a local Wrangler instance with isolated R2 storage, and test credentials. Pair it through `Library/Caches/AtlasSetup.json` with fields `Endpoint` (HTTP loopback), `Token` and `RequestId`. Stop the Worker. Launch with `SIMCTL_CHILD_ATLAS_CHECK=save` using `xcrun simctl launch --terminate-running-process --console "$SIM" com.ballrollergames.pbr.spriteatlas`. Repeat with `SIMCTL_CHILD_ATLAS_CHECK=verify` while still offline. Check that both passes print the same rebuilt geometry and triangle count. Restart the local Worker and check that a second test client receives both edits. The harness runs only on a Debug simulator paired to loopback.
