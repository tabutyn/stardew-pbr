# Local proxy review

The review page presents a game reference, an edge view and four proxy views for each catalog entry. Select a view or drag the large preview to inspect the form. The light controls move the point light and toggle shadows, grid and projected sprite color. Comments are saved in the browser and can be exported or imported as JSON.

Build a self-contained page with a locally generated catalog.

```sh
python3 tools/proxy-review/build.py --data /path/to/local-catalog.json --output dist/validation/Proxy-Review-v3.html
```

Open the resulting HTML file in a browser. Export comments before moving the page or clearing browser storage. Object IDs are used to associate imported comments with entries.

The catalog and generated page can contain game imagery. Keep them local and out of source control. The catalog supplies the models, meshes and reference images used by the page. Generic families may use labeled representative references when no single sprite identifies the family.
