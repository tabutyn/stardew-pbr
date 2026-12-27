using System.Numerics;

namespace StardewPBR;

internal readonly record struct GuideStencil(CliffEdge Edge,CliffLine Line,int AX,int AY,int BX,int BY)
{
    internal TerrainGuidePart Part=>new(Edge,Line);
    internal Vector2 A=>new(AX,AY);
    internal Vector2 B=>new(BX,BY);
    internal GuideStencil Move(int x,int y)=>new(Edge,Line,AX+x,AY+y,BX+x,BY+y);

    internal static GuideStencil At(TerrainGuidePart part,Vector2 a,Vector2 b)=>
        new(part.Edge,part.Line,(int)MathF.Round(a.X),(int)MathF.Round(a.Y),
            (int)MathF.Round(b.X),(int)MathF.Round(b.Y));
}
