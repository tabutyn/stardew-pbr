# Local proxy review

The review page presents a game reference, an edge view and four proxy views for each catalog entry. Select a view or drag the large preview to inspect the form. The cursor positions a point light above the visible surface. Adjust its height or disable cursor tracking in Light controls. Toggle sprite normal detail, shadows, grid and projected color independently. Comments are saved in the browser and can be exported or imported as JSON.

Build a self-contained page with a locally generated catalog.

```sh
python3 tools/proxy-review/build.py --data /path/to/local-catalog.json --output dist/validation/Proxy-Review-v3.html
```

Open the resulting HTML file in a browser. Export comments before moving the page or clearing browser storage. Object IDs are used to associate imported comments with entries.

The catalog and generated page can contain game imagery. Keep them local and out of source control. The catalog supplies the models, meshes and reference images used by the page. Generic families may use labeled representative references when no single sprite identifies the family.

Normal detail is generated locally from the sprite's luminance gradients, following the mod's tangent-space shading. It affects lighting and the Normals view without changing the mesh or shadow geometry.

To refresh meshes while preserving the local reference images and stable comment IDs, run

```sh
python3 tools/proxy-review/refresh-catalog.py --previous /path/to/local-review.json --catalog /path/to/new-catalog.json --output /path/to/refreshed-review.json
```

Entries missing from the new catalog retain their previous meshes. New entries are reported for reference preparation. Export browser comments before handing them over for model changes.

For native barn sheets, normalize the reference after generating the catalog with 112 × 112 barn meshes. The lower 16 rows contain separate door animation frames.

```sh
python3 tools/proxy-review/normalize-barn-frames.py /path/to/catalog.json /path/to/normalized.json
```
