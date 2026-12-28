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

    internal IEnumerable<GuideStencil> PixelSteps(Func<int,int,bool>? rock)
    {
        int width=Math.Abs(BX-AX),height=Math.Abs(BY-AY);
        if(width==0 || height==0){yield return this;yield break;}
        int sx=Math.Sign(BX-AX),sy=Math.Sign(BY-AY);
        int u=AX,v=AY,x=0,y=0;
        while(x<width || y<height)
        {
            long crossing=(2L*x+1)*height-(2L*y+1)*width;
            bool across=y==height || x<width && (crossing<0 || crossing==0 && HorizontalFirst());
            int nextX=u+(across?sx:0),nextY=v+(across?0:sy);
            yield return new(Edge,Line,u,v,nextX,nextY);
            u=nextX;v=nextY;
            if(across)x++;else y++;
        }

        // Both routes around a pixel corner are equally close to the
        // gesture. Follow an actual rock boundary when one is present.
        bool HorizontalFirst()
        {
            if(rock==null)return sx>0;
            int left=Math.Min(u,u+sx),top=Math.Min(v,v+sy);
            int horizontal=Boundary(left,v-1,left,v)+Boundary(u+sx-1,top,u+sx,top);
            int vertical=Boundary(u-1,top,u,top)+Boundary(left,v+sy-1,left,v+sy);
            return horizontal==vertical?sx>0:horizontal>vertical;

            int Boundary(int ax,int ay,int bx,int by)=>rock(ax,ay)==rock(bx,by)?0:1;
        }
    }

}
