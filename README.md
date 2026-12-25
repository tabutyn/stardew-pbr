# Stardew Physically Based Rendering

Move a lantern over your own farm, watch shadows move behind the buildings and see how light glints off chest hardware. Zoom in to inspect individual pixels or switch between the generated surface maps.

## Try the preview

This experimental SMAPI mod adds live lighting to the outdoor farm in single-player. The mouse aims the light at the ground. Try pointing just to the side of a mature tree so its trunk and leaves cast a shadow across an open patch of ground.

1. Install SMAPI 4.5.2 for Stardew Valley 1.6.15.
2. Build the mod as described below or unpack the test ZIP. Put the StardewPBR folder in Mods. Check that StardewPBR.dll and manifest.json are directly inside that folder.
3. Launch through SMAPI and go outdoors on your farm. Allow a moment for surface maps and torch lighting to build. Move the mouse to aim the lantern while you walk and use tools.
4. Press **F8** to switch live lighting off or back on. Press **F9** to inspect an interactive full-farm snapshot. Close it with Escape or F9 to resume playing.

### Full-farm inspector controls

The following controls apply only inside the inspector. During gameplay all mouse buttons and the scroll wheel retain their usual functions.

| Input | Action |
| --- | --- |
| Mouse | Move the lantern |
| Left click | Set the light position and switch between pinned and following |
| Wheel or + / − | Zoom around the cursor, up to 32× |
| Right drag | Pan |
| Home | Fit the whole farm |
| 1 / 2 | Lit scene / original artwork |
| 3 / 4 | Height / normals |
| 5 / 6 | Metalness / roughness |
| 7 / 8 | Shadows / reflected light |
| T / N / S / B | Toggle farm torches, normals, shadows or metal reflections |
| Escape or F9 | Return to the game |

## How it works

The mod asks the game to render a map at one pixel per source texel. It routes its own PNG into memory and records the corresponding sprite draws. Alpha coverage and draw order identify the visible sprite at each pixel. A per-surface estimator combines that silhouette, the sprite category and local colour gradients to infer height, normals, metalness and roughness.

The CPU renderer caches stationary torch lighting. A moving point light uses a roughness-dependent specular highlight and samples elevation along several paths for soft shadow edges. Shiny pixels can redirect light onto nearby ground in one bounce. The stump and upper tree sprite share a tile anchor. The renderer projects the combined alpha mask away from each light, preserving gaps between branches and a narrow shadow at the roots.

In live mode a worker computes colour multipliers and highlights for a window around the camera. Two blend passes apply them to the current game scene before the HUD. The world keeps animating between light updates. Farm entry, changes to object or terrain lists, and re-enabling the effect rebuild the cached geometry.

### Limits of the alpha

* These are estimates. Hidden geometry, lighting baked into the original artwork, recolours and custom tile sheets can give misleading results. Unknown sprites use a generic shape. The ground and cliff rules are tuned for the standard farm.
* Live mode uses a fixed dusk-style ambient tint, placed torches and the movable lantern. The game's lighting and weather still affect the underlying scene. The farmer and animals receive light but do not cast their own moving shadows.
* Terrain changes can briefly interrupt rendering while the map rebuilds. A change within a sprite, such as a tree becoming a stump, can need a manual refresh. Toggle F8 off and on to recapture the farm. Interiors, other maps, multiplayer and split-screen are outside this version.
* Large custom maps above 4,096,000 source pixels are skipped to limit memory use. Performance depends on map size, torch count and CPU speed.
* Capture relies on specific game and MonoGame internals. If the hooks are incompatible the mod logs an error and leaves the preview disabled.
* The mod keeps the snapshot local in memory. It has no network or save-writing features. Close the game and remove Mods/StardewPBR to uninstall.

## Development

The project targets Stardew Valley 1.6.15 and SMAPI 4.5.2 on Windows, macOS and Linux. Use the .NET 8 SDK with .NET 6 reference packs. Build against your own SMAPI game directory. The build never deploys into the game.

    dotnet run --project tests -c Release
    dotnet build src -c Release -p:GamePath="/path/to/Stardew Valley"

GamePath should contain StardewModdingAPI.dll and smapi-internal. On macOS point it at the directory inside the game bundle containing those files. Copy StardewPBR.dll and manifest.json from src/bin/Release/net6.0 into a folder named StardewPBR. Include LICENSE and README.md when packaging.

Tests use synthetic pixels and run independently of Stardew Valley. They cover material bounds, normals, occlusion, tree silhouettes, reflection onto the ground, moving lights, viewport alignment, cache invalidation and all eight layers.

## License

MIT © BallRoller Games. This repository contains original code only. No game files, save data or farm captures are distributed.
