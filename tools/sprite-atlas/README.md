# Sprite Atlas

Local development only. Run in this directory. Use an installed desktop game and .NET 8. Native captures, generated HTML and extracted artwork stay local.

1. In maps run `dotnet run --project Survey.csproj -c Release -p:GamePath="<game>" -- "<game>/Content"`. An optional second argument is a JSON dictionary of cliff groups by sheet family for the legacy labels.
2. Return to this directory. Run `node pack.cjs`, `node bake-review.cjs` and `node bundle.cjs`. Open farm-sprite-review.html. A current Chromium browser works offline.
3. For a local object review, the packer can also read a private capture folder under native with scene0.json, data, examples, buildings and sprite-inventory. Without one, map browsing and terrain assets work independently.

The app and generator are plain source. Stay within the same scene model for orbit, asset review and lighting. Candidate groups are suggestions only.
