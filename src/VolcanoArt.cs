namespace StardewPBR;

internal static class VolcanoArt
{
    internal const int Columns=16;

    internal static bool Sheet(string asset)=>asset.Replace('\\','/')
        .Equals("Maps/Mines/volcano_dungeon",StringComparison.OrdinalIgnoreCase);

    // Solid basalt courses and their fronts, rear rims and returns.
    // The separate lava banks, freestanding rocks and ruins keep their own paint.
    internal static bool Wall(int tile)=>tile is
        >=64 and <=75 or 91 or 92 or 93 or 96 or 107 or 108 or 109 or 112 or 123 or 128 or 139 or
        >=144 and <=155 or >=160 and <=171 or >=176 and <=187 or >=192 and <=203 or
        >=208 and <=211 or 224 or >=226 and <=228 or >=240 and <=244 or
        >=265 and <=267 or >=269 and <=271 or
        281 or 282 or 283 or 284 or 287 or 297 or 298 or 299 or 300 or 301 or 302 or 303 or
        313 or 314 or 315 or 316 or 317 or 318 or 319;

    // The game uses its water-tile flag for lava as well as the blue
    // refill pool. Only the latter belongs to the water renderer here.
    internal static bool LavaFloor(string asset,int tile)=>tile==4 && Sheet(asset);

    internal static string TerrainInstance(string save,string name,int level,int seed)=>
        level is 0 or 5?save+"/"+name:
            FormattableString.Invariant($"{save}/{name}/{seed}");

    internal static bool Matte(int tile,int red,int green,int blue)=>tile==76 || (red|green|blue)==0;
}
