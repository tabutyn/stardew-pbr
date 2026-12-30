using System.Numerics;

namespace StardewPBR;

internal readonly record struct GorgeSpan(int Left,int Top,int Width,bool West)
{
    internal const int Height=96;
    internal int Right=>Left+Width;
    internal int Bottom=>Top+Height;
    internal int Bank=>West?Left-8:Right+8;
    internal int LaneCenter=>Top+48;
    internal int NativeLanding=>WalkLevels.Rise;
    internal Design Model=>West?Design.MapGorgeWest:Design.MapGorgeEast;

    internal GorgeSpan Local(MapWindow area)=>this with {Left=Left-area.X,Top=Top-area.Y};

    internal bool IncludesFoot(int x,int y)=>
        x>=Left+(West?0:16) && x<Right-(West?16:0) && y>Top+32 && y<=Top+64;
}

internal static class GorgeBridge
{
    // Level where the two facing spans would meet. Blend the landward
    // approach into the low road, keeping a full-height bank around the
    // abutment and continuing the plateau around its southern return.
    internal static float Approach(int x,int y,int rim,int abutment,int turn)
    {
        static float Ease(float t){t=Math.Clamp(t,0,1);return t*t*(3-2*t);}
        float across=Ease((x-rim)/(float)Math.Max(16,abutment-rim-48));
        // Let the approach narrow on the upstream side. The low
        // shoreline stays open while the outer cliff retains its height.
        float upstream=Ease((turn-64-y)/96f);
        float bank=Ease((x-abutment+48)/32f);
        across+=(bank-across)*upstream;
        float south=Ease((y-turn)/64f);
        return WalkLevels.Rise*(across+(1-across)*south);
    }
    internal const int Bed=-8;
    internal const int BedLeft=91*16,BedRight=104*16,BedTop=24*16,BedBottom=30*16;
    internal const int BedPaintX=93*16,BedPaintY=29*16;
    internal const float BoardTop=8;
    internal static readonly GorgeSpan[] Spans={new(89*16,24*16,96,true),new(97*16,24*16,144,false)};

    internal static bool Model(Design design)=>design is Design.MapGorgeWest or Design.MapGorgeEast;

    internal static bool Part(int x,int y,int tile)
    {
        if(x<89 || x>105 || x is 95 or 96 || y<24 || y>29)return false;
        if(y==29 && x is not (91 or 92 or 103 or 104))return false;
        int col=x-89;
        return tile==1725+(y-24)*25+col || y==27 && tile==1875+col;
    }

    // Match the two cut ends and the actual passable boards. The intact
    // bridge is a different map state with a continuous central plank run.
    internal static bool Broken(Func<int,int,int> floor,Func<int,int,int> solid,Func<int,int,int> rail)
    {
        for(int x=89;x<=105;x++)
        {
            int col=x-89;
            if(x is 95 or 96)
            {
                if(!Stone(floor(x,26)) || solid(x,26) is >=1775 and <=1791 ||
                    rail(x,24) is >=1725 and <=1741)return false;
                continue;
            }
            if(rail(x,24)!=1725+col || solid(x,25)!=1750+col || solid(x,28)!=1825+col)return false;
            if(x is 94 or 97)
            {
                if(solid(x,26)!=1775+col || solid(x,27)!=1800+col || rail(x,27)!=1850+col)
                    return false;
            }
            else if(floor(x,26)!=1775+col || floor(x,27)!=1800+col || rail(x,27)!=1875+col)
                return false;
        }
        return true;
    }

    static bool Stone(int tile)=>tile is 1572 or 1573 or 1574 or 1597 or 1598 or 1599 or 1622 or
        1623 or 1624 or 1647 or 1648 or 1649 or 1672;

    // Canyon paint is lower than both mouths. Exclude the actual stone
    // cheeks and grassy banks, including those beneath the end posts.
    internal static bool BedTile(int x,int y,int back,int tall)=>
        x>=BedLeft/16 && x<BedRight/16 && y>=BedTop/16 && y<BedBottom/16 && (Stone(back) || Part(x,y,back)) &&
        (tall<0 || Stone(tall) || Part(x,y,tall));

    // The brace tiles also contain the baked cliff, grass and shadow
    // behind the wood. Keep those texels on their terrain backdrop.
    internal static bool Timber(uint rgba)=> (rgba&0xffffff) is
        0x1f3f7e or 0x326bd1 or 0x122054 or 0x4498fe or 0x2250a5 or
        0x275dc1 or 0x3883f0 or 0x43c3ff or 0x0f2e6b or 0x8490a8 or 0x0b1333 or 0x297ab6;
}

internal sealed partial class Terrain
{
    void FitGorgeFloor(MapWindow area)
    {
        if(gorgeDecks.Length==0)return;
        int left=Math.Max(0,GorgeBridge.BedLeft-area.X),right=Math.Min(w,GorgeBridge.BedRight-area.X);
        int top=Math.Max(0,GorgeBridge.BedTop-area.Y),bottom=Math.Min(h,GorgeBridge.BedBottom-area.Y);
        if(left>=right || top>=bottom)return;
        bool Floor(int x,int y)=>(uint)x<w && (uint)y<h && Tile(x,y).GorgeBed;
        const int reach=16;
        var corners=new float[(right-left+1)*(bottom-top+1)];
        int stride=right-left+1;
        // Measure from the edges of the actual floor tiles. Easing each
        // vertex into the adjoining rock keeps Y+Z ordered in projection.
        for(int y=top;y<=bottom;y++)
        for(int x=left;x<=right;x++)
        {
            int d=reach;
            for(int v=y/16-1;v<=y/16+1;v++)
            for(int u=x/16-1;u<=x/16+1;u++)
            {
                if(Floor(u*16,v*16))continue;
                int dx=Math.Max(0,Math.Max(u*16-x,x-(u+1)*16));
                int dy=Math.Max(0,Math.Max(v*16-y,y-(v+1)*16));
                d=Math.Min(d,Math.Max(dx,dy));
            }
            float t=d/(float)reach;
            corners[(y-top)*stride+x-left]=GorgeBridge.Bed*t*t*(3-2*t);
        }
        for(int y=top;y<bottom;y++)
        for(int x=left;x<right;x++)
        {
            int pixel=y*w+x;
            if(!Floor(x,y) || face[pixel]!=0)continue;
            int i=(y-top)*stride+x-left;
            var cell=new BankCell(corners[i],corners[i+1],corners[i+stride+1],corners[i+stride]);
            elevation[pixel]=(short)MathF.Floor(cell.Center);
            if(cell.A==cell.B && cell.A==cell.C && cell.A==cell.D)continue;
            crossGrades.Add(pixel,cell);
            face[pixel]=15;
        }
    }
}

internal sealed partial class Builder
{
    internal static Structure GorgeDeck(int width,int height,bool west)
    {
        var b=new Builder();
        int span=west?96:144;
        b.Box(0,span,20,69,4,GorgeBridge.BoardTop);
        foreach(int depth in new[]{22,66})
        {
            b.Box(0,span,depth-2,depth+2,17,22);
            for(int x=5;x<span;x+=9)
                b.Box(x-1.25f,MathF.Min(x+1.25f,span),depth-1.5f,depth+1.5f,7,18);
        }
        // Painted diagonal braces are separate from the upper boards.
        float root=west?32:span-29,tip=west?55:span-49;
        b.Beam(P(root,13,3),P(tip,26,6),2.3f,2.3f);
        var scale=new Vector3(width/(float)span,height/96f,height/96f);
        var faces=new List<Facet>(b.faces.Count);
        foreach(var (a,c,d,outside) in b.faces)
        {
            var cross=Vector3.Cross((c-a)*scale,(d-a)*scale);
            if(cross.LengthSquared()<1e-10f)continue;
            var normal=Vector3.Normalize(cross);
            if(Vector3.Dot(normal,outside)<0)normal=-normal;
            faces.Add(new(a*scale,c*scale,d*scale,normal));
        }
        return new(faces.ToArray(),width,height,(int)MathF.Ceiling(72*scale.Y),true);
    }
}
