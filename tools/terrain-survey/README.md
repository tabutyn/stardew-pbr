# Rebuilding the terrain surveys

The probe samples native surfaces in a disposable game installation with a disposable save. It walks every capture window of each map in the selected catalog and saves numeric geometry and source paint samples locally. Keep those captures outside Git. The mod ships only the contour coordinates in [TerrainSeeds](../../src/TerrainSeeds/README.md).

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
| `PBR_SURVEY_APPLY_GUIDES` | Set to 1 to capture heights from the bundled seasonal guide set. Use separate output folders to compare with the default native terrain capture. |
| `PBR_SURVEY_VERIFY_FALLBACK` | Set to 1 to check the F6 unsurveyed-map preview on the first window of each selected layout. |
| `PBR_SURVEY_VERIFY_CAMERA` | Set to 1 to compare terrain depth at the native angle and save a rotated view for the first window of each map. Set to `all` for every window, both rotations and the exact coordinates of depth mismatches. |
| `PBR_SURVEY_GROUND_MESH` | Set to 1 with camera verification set to `all` to export ground panel coordinates in `*.ground-mesh.json`. Use small windows to localize unwanted surfaces. |
| `PBR_SURVEY_CLOSEUPS` | Optional file used with camera verification. Each line gives the map asset, source X, projected Y and stored height, separated by spaces. The probe saves textured and clay views from three directions. |
| `PBR_SURVEY_RESTORED_MAPS` | Set to 1 to apply the native restored stairs in Backwoods, sewer cleanup in the Forest, Mountain bridge and Island trader and resort overlays. Use a separate output folder. |
| `PBR_SURVEY_COMPARE_MAPS` | Set to 1 with the restored-map option to record both versions of the native tile layers and terrain tags in `*.tiles.json`. |

The probe exits when the batch finishes. Start it again with the same output directory to resume. It skips complete windows and writes `finished.txt` with the batch count and remaining work. `catalog.json` records dimensions and map names. Check `errors.txt` if a window repeatedly fails. The probe leaves the save files untouched.

To test a small crest adjustment against native geometry, use a fresh output directory and set `PBR_SURVEY_VERIFY_SURFACE=1` for a selection of bundled maps with paired crest and base guides, such as `maps/farm,maps/island_secret`. The probe checks the first window of each map. The untouched overlay must leave the reconstructed height field identical. A raised crest must still project onto the painted crest. The preview and the terrain rebuilt from the saved JSON must agree. Results are in `*.surface.json` beside the capture.

The surface check also accepts `PBR_SURVEY_MINES` and `PBR_SURVEY_VOLCANO_LEVELS`. It saves the generated guides to a disposable draft, checks that importing them leaves native heights intact, and verifies that the edited crest rebuilds from the layout’s own file.

The camera check reports which matte, rock, ground and water samples match the captured terrain depth in `*.camera.json`. The `*.rgba` images contain row-major RGBA bytes at the reported width and height. With `all`, `*.camera-errors.json` records the map coordinates and picked heights of disagreements. Use `python tools/terrain-survey/review.py /path/to/native-samples /path/to/review --season fall` to compare the source art, editable lines, height and both rotations on one sheet. Pink dots on the height view mark the disagreements. The `all` capture also records the resolved native stair boundaries, shelf and board heights in `*.stairs.json`.

The fallback check uses the same terrain scan as **Shift+I** in the editor. It requires a fresh output directory, checks that rereading the capture adds no duplicate guides, and reports native crest, base and side counts in `*.fallback.json`. Use it on generated mine layouts or other maps without a bundled starter.

Run the contour fit with Python, NumPy, and Pillow. The optional base directory supplies existing map corrections. Use the shared baseline when preparing bundled surveys. Point at a local draft only when making a private review copy.

```sh
python tools/terrain-survey/fit.py /path/to/native-samples /path/to/local-output --base terrain-edits
```

Use `--cave maps/farmcave` for an authored cave with a native stone and floor mask. Repeat `--cave` for other cave layouts. It follows visible stone caps and floor seams around the chamber.

Compare `previews` against the game art and check `survey-summary.json` for coverage. Run `audit_art.py` with the native sample directory, candidate model directory, and a report path to measure pixel contacts and find outliers. Package the coordinate-only map JSON with `pack.py` using the candidate model directory and `src/TerrainSeeds` as arguments. Run the editor audit to find overlaps and strokes that its contour solver hides.

```sh
dotnet run --project tests/Tests.csproj -c Release -- --survey-audit
```

If the audit reports a `hidden` row for a side piece already represented by a front connection, save the audit output and rerun `pack.py` with `--layout-audit` and that file. Inspect any hidden crest, hidden base, or repeated visible span before replacing the bundled drafts. After packaging, rerun the audit to confirm that all stencils remain visible.


Check an existing draft against the currently bundled guide set without saving a change.

```sh
dotnet run --project tests/Tests.csproj -c Release -- --survey-draft /path/to/terrain-edits maps/farm
```
