using static System.MathF;

namespace StardewPBR;

internal enum Kind
{
    Ground, Paving, Water, Grass, Rock, Machine, Prop, Chest, Torch, Tree, Bush, Barn,
    Glasshouse, Silo, House, Stable, Windmill, Farmer, Animal, Fence, Ridge, Seedling,
    Decor, Shed, Leaf, Mailbox, Plant, Canopy, Box, Drum, Post, Ledge, DiagonalRidge, Wood, Twig, Brush, Railing, DescendingRidge, Trellis, FruitTree, Furniture, Stump, FallenLog, GiantCrop, Transport
}

internal readonly record struct Sprite(Kind Kind, int X, int Y, int Width, int Height,
    int BaseY=0,int Depth=0,Design Design=Design.None,Sections Sections=default,int Level=0,bool OpenShelfEnds=false,int Turn=0,
    bool CliffLintel=false,int CliffRise=0,bool PlumbCourse=false,(int X,int Y)? FurnitureFoot=null,bool Craftable=false);
internal readonly record struct Material(float Metal, float Rough)
{
    internal static readonly Material Handle=new(.86f,.24f),Glass=new(.46f,.18f);
    internal Material Adjust(in Options o)=>new(Metal*o.Metal,Rough+o.Roughness);
}

internal static class Surface
{
    public static float Sat(float v) => Math.Clamp(v, 0, 1);

    // Material hints come from the draw category. Grey paving should never be
    // classified as polished steel just because the two share a palette.
    public static Material Estimate(Kind kind, byte red, byte green, byte blue, float detail)
    {
        float hi = Max(red, Max(green, blue)), lo = Min(red, Min(green, blue));
        float chroma = (hi - lo) / Max(hi, 1);
        float light = (red * .213f + green * .715f + blue * .072f) / 255;
        float steel = Sat((.37f - chroma) * 6) * Sat((blue - red + 14) / 14f) * Sat((light - .055f) * 9);
        float metal = kind switch {
            Kind.Chest => .96f * steel,
            Kind.Transport => .62f * steel,
            Kind.Machine or Kind.Drum or Kind.Post => Max(.87f * steel, .64f * Sat((red-green)/52f) * Sat((green-blue-18)/52f)),
            Kind.Mailbox or Kind.Silo or Kind.Windmill => .72f * steel,
            Kind.Barn or Kind.Shed or Kind.House or Kind.Stable => .35f * steel,
            Kind.Prop or Kind.Fence or Kind.Torch => .5f * steel,
            _ => 0
        };
        float rough = kind switch {
            Kind.Wood or Kind.Stump or Kind.FallenLog => .68f,
            Kind.Water => .12f + .16f * detail,
            Kind.Glasshouse when blue > red => .17f,
            Kind.Paving or Kind.Rock => .76f + .14f * detail,
            Kind.Ground or Kind.Grass => .93f,
            _ => .88f + .09f * detail - .055f * light
        };
        return new(metal, Sat(rough * (1-metal) + (.34f - .21f * light) * metal));
    }
}
