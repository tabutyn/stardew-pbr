# Side cliff regression check

Run against the installed game content. This optional check reuses the seasonal terrain replay. It needs neither a save nor a running game.

```sh
dotnet build tools/cliff-audit -c Release -p:GamePath="$game"
dotnet tools/cliff-audit/bin/Release/net8.0/CliffAudit.dll "$game/Content" --returns Maps/Railroad
```

Omit the map name to scan all seasonal layouts. The command emits one JSON record per map and season. The existing `--final` behavior is unchanged.

A side stone can carry a high strip of grass down the side of a descending rock face. For each pair of matching side stones on the Buildings layer the check finds the shared upper strip from the two local 3D sprite models. It compares both vertices of each shared column before and after terrain publication. It excludes the bevel and the low floor. A column counts once even if both vertices differ.

- `detached` counts columns with a final height difference above 0.01 source pixels.
- `introduced` counts detached columns where at least one separated vertex matched in the assembled sprite layout.
- `gaps` gives the largest final gap per join, its original socket difference, both final owners and the structural flags used by the dry floor scan. A surveyed override can intentionally replace an entire sprite. Inspect these cases before changing terrain.
- `failed` lists missing or disconnected required pairs. The command exits 1 if any required join fails. Only Railroad has required pairs in this fixture.

## Reproduction on 368cdb6

Railroad has 33 joins and 330 upper columns per season. Both control joins on row 45 pass. The joins from row 46 to 47 at x=0 (369 to 394) and x=69 (366 to 391) fail in all four seasons. On both sides, all ten upper columns jump from 0 to 60. The two placements already disagree before the survey by 108 and 54 respectively. The native summer SMAPI run reproduced the final 0 to 60 jumps. The final labels are SurveyRailroad to Landmark in the west and Landmark to Landmark in the east. The existing dry floor scan excludes structural contacts, so it cannot validate either pair.

To clear this regression, preserve continuous upper shelves at the two affected ends and their row 45 controls. Check the resulting shape and the open track in the native view. A matching height alone cannot establish that the shelf is at the right level or that the rock turns correctly.
