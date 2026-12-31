# Inspecting native terrain captures

The probe samples native surfaces in a disposable game installation with a disposable save. It walks every capture window of each map in the selected catalog and saves numeric geometry and source paint samples locally. Keep those captures outside Git.

Build the probe and the mod against the same local Stardew and SMAPI references.

```sh
dotnet build tools/terrain-survey/TerrainSurveyProbe.csproj -c Release -p:GamePath=/path/to/offline/game
```

Install the probe DLL and its manifest alongside Stardew PBR in the offline copy. Point the probe at the offline game and profile with the following environment variables.

| Variable | Value |
| --- | --- |
| `PBR_MAP_SURVEY` | Existing output folder for local measurements |
| `PBR_SURVEY_OFFLINE_GAME` | Exact game directory expected by the probe |
| `PBR_SURVEY_OFFLINE_SAVES` | Exact Saves directory in the offline profile |
| `PBR_SURVEY_SAVE` | Folder of the copied save to load |
| `PBR_SURVEY_VARIANTS` | Set to 1 to include the other farms and festival maps |
| `PBR_SURVEY_ASSETS` | Optional comma-separated asset keys such as `maps/farm,maps/mountain` |
| `PBR_SURVEY_EXTRA_MAPS` | Optional file with a map asset and native location name separated by a tab |
| `PBR_SURVEY_WINDOWS` | Optional window list with one map asset, source X, Y, width and height per line. Coordinates and dimensions are multiples of 16 source pixels. This is useful for comparing the same wall from overlapping crops. |
| `PBR_SURVEY_CAVE_MOUTHS` | Set to `1` to report fitted cave mouths, floor clearance and overhead blockers in each opening. |
| `PBR_SURVEY_WINDOW_LIMIT` | Maximum windows per launch, from 1 to 32. Defaults to 16. |
| `PBR_SURVEY_SEASON` | Optional Spring, Summer, Fall, or Winter override for the disposable run. Use a separate output directory for each season. |
| `PBR_SURVEY_MINES` | Optional comma-separated mine levels such as `12,55,90,125`. Replaces the default world catalog with native generated floors. |
| `PBR_SURVEY_VOLCANO_LEVELS` | Optional comma-separated Volcano floors such as `0,1,5,7,9`. Captures each native layout separately. |
| `PBR_SURVEY_VERIFY_CAMERA` | Set to 1 to compare terrain depth at the native angle and save a rotated view for the first window of each map. Set to `all` for every window, both rotations and the exact coordinates of depth mismatches. |
| `PBR_SURVEY_GROUND_MESH` | Set to 1 with camera verification set to `all` to export ground panel coordinates in `*.ground-mesh.json`. Use small windows to localize unwanted surfaces. |
| `PBR_SURVEY_CLOSEUPS` | Optional file used with camera verification. Each line gives the map asset, source X, projected Y and stored height, separated by spaces. The probe saves textured and clay views from three directions. |
| `PBR_SURVEY_RESTORED_MAPS` | Set to 1 to apply the native restored stairs in Backwoods, sewer cleanup in the Forest, Mountain bridge and Island trader and resort overlays. Use a separate output folder. |
| `PBR_SURVEY_COMPARE_MAPS` | Set to 1 with the restored-map option to record both versions of the native tile layers and terrain tags in `*.tiles.json`. |

The probe exits when the batch finishes. Start it again with the same output directory to resume. It skips complete windows and writes `finished.txt` with the batch count and remaining work. `catalog.json` records dimensions and map names. Check `errors.txt` if a window repeatedly fails. The probe leaves the save files untouched.

The camera check reports which matte, rock, ground and water samples match the captured terrain depth in `*.camera.json`. The `*.rgba` images contain row-major RGBA bytes at the reported width and height. With `all`, `*.camera-errors.json` records the map coordinates and picked heights of disagreements. Use `python tools/terrain-survey/review.py /path/to/native-samples /path/to/review --season fall` to compare the source art, height and both rotations on one sheet. Pink dots on the height view mark the disagreements. The `all` capture also records the resolved native stair boundaries, shelf and board heights in `*.stairs.json`.
