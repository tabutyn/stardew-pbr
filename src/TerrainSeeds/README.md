# Native terrain surveys

These models ship with the mod and are keyed by the full map asset name. They contain source-pixel strokes and plan coordinates derived from the installed native map. The game art and farm save stay local.

A gold crest and blue base share a measured front. Green guides follow separate side and back transitions. Each entry starts as a native guide. A new installation keeps the existing terrain heights until a user edits them. Existing terrain drafts are read first. In the terrain editor, **Shift+I** previews additions for the current map and **Enter** saves the preview. Undo also restores the previous draft.

The first capture pass covered 100 distinct map assets in 149 windows. The 35 models in this folder include all eight farm layouts, the main exterior paths, the Summit rim, and alternate town and forest festival layouts. The refined set has 14,504 front sections and 8,925 side or rear sections. The separate Island Secret layout comes from the installed map and atlas, including the rock concealed by its vine tiles. Its front guides carry the measured artwork rows and leave absolute height unset. Rounded rock caps follow the painted change in material, including the diagonal crest on the Standard Farm. A front that reaches a map boundary can have only a crest or only a base. Where a map yielded no supported curve, the pass left it without a starter file. Shore slopes, stairs, bridges and water remain part of the native terrain reconstruction.

Run `dotnet run --project tests/Tests.csproj -c Release -- --survey-audit` to verify that the editor shows every saved stencil without repeated spans. Subsequent passes are checking complex regions, additional map states and natural walls that the first front and side tests missed.
