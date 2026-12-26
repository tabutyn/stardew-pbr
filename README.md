# Stardew Physically Based Rendering

Move a lantern over your own farm, watch shadows move behind the buildings and see how light glints off chest hardware. Zoom in to inspect individual pixels or switch between the generated surface maps.

## Try the preview

This experimental SMAPI mod adds live lighting to the outdoor farm in single-player. A small pixel ring follows the surface under the mouse. Try moving up a tree from its roots into its leaves, then through a gap in the branches. The lantern sits 12 source pixels above the ground, out in front of an upright sprite, or along the slope of a roof.

1. Install SMAPI 4.5.2 for Stardew Valley 1.6.15.
2. Build the mod as described below or unpack the test ZIP. Put the StardewPBR folder in Mods. Check that StardewPBR.dll and manifest.json are directly inside that folder.
3. Launch through SMAPI and go outdoors on your farm. Allow a moment for surface maps and torch lighting to build. Move the mouse to aim the lantern while you walk and use tools.
4. Press **F6** to cycle between the lit game, a geometry-only view and the surface normals. In all three views a dotted line connects the contact ring to a gold cross at the light. The two marks can overlap if the light points directly toward the camera.
5. In either **F6** inspection view, hold the left mouse button on a surface and drag to open the rotating inspector directly at that spot. Drag sideways to turn, up or down to tilt. Release to keep the angle. Escape returns to the live view.
6. Press **F8** to switch live lighting off or back on. Press **F9** to inspect an interactive full-farm snapshot. Close it with Escape or F9 to resume playing.

### Full-farm inspector controls

The following controls apply only inside the inspector. Normal lit gameplay keeps the usual mouse controls. In the two live F6 diagnostic views the left button is reserved for entering the inspector.

| Input | Action |
| --- | --- |
| Mouse | Move the lantern |
| Left click | Pin or release the light in the game projection |
| Left drag in 9 or 0 | Rotate and tilt around the surface where you started dragging |
| Wheel or + / − | Zoom around the cursor, up to 32× |
| Right drag | Pan |
| Home | Fit the whole farm |
| 1 / 2 | Lit scene / original artwork |
| 3 / 4 | Height / detailed lighting normals including the texture relief |
| 5 / 6 | Metalness / roughness |
| 7 / 8 | Shadows / reflected light |
| 9 / 0 | Proxy geometry / surface normals including tree relief |
| Arrow keys in 9 or 0 | Orbit left or right in 15° steps, tilt up or down in 10° steps |
| R | Return from orbit to the game's projection |
| T / N / S / B | Toggle farm torches, normal map detail, shadows or metal reflections |
| Escape or F9 | Return to the game |

### Checking the shapes

Press **F9**, then **9**. Hover over a building to read the shape, height and surface normal at the pointer. Use the wheel to zoom in. Left-drag on the roof, then release and drag on a different wall to change the pivot. Right-drag to pan. **Home** fits the whole farm at the current angle. For exact steps from the original view, press the right arrow three times for an angled view or six times to see the farm from the side. At 90°, the upright tree silhouettes disappear edge-on while the buildings, chests and machines retain their depth. In orbit the mouse controls inspection only. Press **R** to return to the contact ring.

Press **0** to inspect world-space normals from either view. Red encodes X, green encodes negative Y and blue encodes height direction Z. Horizontal ground is periwinkle and a vertical surface facing down the map is dark purple. The colours stay tied to the world when you rotate.

Trees have a normal map derived from their silhouettes and painted details. The trunk rounds out across its width. The canopy curves around clusters of leaves at several scales. The map changes how the tree catches light, while its shadow and the lantern contact stay on the upright silhouette.

On the standard farm, the western cliff bends at 45 degrees. Move the lantern from the grass down the angled rock to the dirt. The contact ring follows the face and the light moves outward along its normal. You can inspect the same continuous slope in the rotating geometry view.

## How it works

The mod asks the game to render a map at one pixel per source texel. It routes its own PNG into memory and records the corresponding sprite draws. Alpha coverage and draw order identify the visible sprite at each pixel. A per-surface estimator combines that silhouette, the sprite category and local colour gradients to infer height, normals, metalness and roughness.

The camera projects world coordinates to (X, Y − Z). At each visible pixel the mod finds the front surface of the matching shape. Buildings use their farm footprints and pitched roofs. Chests have arched lids, drums and silos have rounded sides, and fences use shallow blocks. The shadow pass samples the height across each footprint. The orbit view draws the same solids and upright cutouts with a depth buffer, without using the scene colours.

The CPU renderer caches stationary torch lighting. A moving point light uses a roughness-dependent specular highlight and samples elevation along several paths for soft shadow edges. Shiny pixels can redirect light onto nearby ground in one bounce.

Trees, tall decorations and characters cast shadows as upright cutouts. The horizontal axis stays fixed as the light moves. Place the lantern level with the roots for a thin shadow, then move above or below them to see the branches. The stump and crown share a tile anchor.

Along the southern edge of the standard farm, the mod joins the painted tree tiles into upright silhouettes. The cliff uses a continuous rock face with a rounded lip. The raised grass sits two tiles above the path. A lantern on the lower ground cannot cast the farmer's shadow onto that upper surface. Drag in the geometry view to see where the trunks meet the ledge.

On the west and east edges, move the lantern across a raised grass bank to see its shadow lengthen as the light moves back from the lip. The side profile comes from the visible edge of the outdoor tiles. Fences and paths keep their own geometry.

The geometry view shows ponds in blue. The water plane sits eight source pixels below the surrounding dirt. Rotate around a pond to see the bank on the far side and how it meets the water. This drop is an estimate for lighting and picking. Water tiles and the captured shoreline supply the outline.

During gameplay the mod reads the animated sprite layers drawn for the farmer and animals. Clothing and hats contribute to the farmer silhouette. Their shadows move under both the lantern and nearby torches, even with a stationary mouse. Live lighting replaces the farmer's usual oval shadow. Switching it off restores the oval.

In live mode the mod captures the landscape without the farmer, farm animals or equipped tools. A background worker computes stationary lighting for the visible area. The game then applies the current frame's silhouettes, shadows and highlights before drawing the HUD. Farm entry, changes to object or terrain lists, and re-enabling the effect rebuild the cached geometry. A rebuild waits for a tool swing to end.

When the farmer moves between the four screen pixels of a lighting texel, the mod resolves the area around the farmer at screen resolution. The underlying dirt stays in place, and additive highlights stay off the character outline.

### Limits of the alpha

* These are estimates. Hidden geometry, lighting baked into the original artwork, recolours and custom tile sheets can give misleading results. The proxies approximate the overall shape. Flat details such as doors share the building surface. Unknown sprites use a cutout. The ground and cliff rules are tuned for the standard farm.
* Live mode uses a fixed dusk-style ambient tint, placed torches and the movable lantern. The game's lighting and weather still affect the underlying scene. Upright shadows project onto ground surfaces and have a length limit for low lights. The lantern can lag a fast mouse move while the worker calculates the next light field. The mod updates actor silhouettes independently. Weapons keep their in-game animation and don't cast separate moving shadows.
* The animated mask uses the standard farmer layers and animal texture paths. Additional tools, custom texture paths and sprites drawn by other mods can fall outside those masks. The full-farm inspector freezes the pose at capture time.
* Terrain changes can briefly interrupt rendering while the map rebuilds. A change within a sprite, such as a tree becoming a stump, can need a manual refresh. Toggle F8 off and on to recapture the farm. Interiors, other maps, multiplayer and split-screen are outside this version.
* Large custom maps above 4,096,000 source pixels are skipped to limit memory use. Performance depends on map size, torch count and CPU speed.
* Capture relies on specific game and MonoGame internals. If the hooks are incompatible the mod logs an error and leaves the preview disabled.
* The mod keeps the snapshot local in memory. It has no network or save-writing features. Close the game and remove Mods/StardewPBR to uninstall.

## Development

The project targets Stardew Valley 1.6.15 and SMAPI 4.5.2 on Windows, macOS and Linux. Use the .NET 8 SDK with .NET 6 reference packs. Build against your own SMAPI game directory. The build never deploys into the game.

    dotnet run --project tests -c Release
    dotnet build src -c Release -p:GamePath="/path/to/Stardew Valley"

GamePath should contain StardewModdingAPI.dll and smapi-internal. On macOS point it at the directory inside the game bundle containing those files. Copy StardewPBR.dll and manifest.json from src/bin/Release/net6.0 into a folder named StardewPBR. Include LICENSE and README.md when packaging.

Tests use synthetic pixels and run independently of Stardew Valley. They cover materials, tree normals, cliff shadows, pond elevation, occlusion, moving lights, actor alignment, cache invalidation, surface picking, camera rotation and all ten layers.

## License

MIT © BallRoller Games. This repository contains original code only. No game files, save data or farm captures are distributed.
