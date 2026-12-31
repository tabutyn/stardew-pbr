namespace StardewPBR;

// A compound model has a local tile grid. Repeated sections alias the
// same immutable mesh even across different models and map locations.
internal static class Section
{
    internal const string Body="courseSection",Tall="tallBrick",Low="lowBrick",Straight="stone",
        Approach="sandApproach",Ridge="highRim",Lagoon="lowRim",Butte="butte";
    internal static SpriteKey At(string model,int u,int v)=>new(model,(v<<16)|u);
    internal static SpriteKey? Resolve(int x,int y,byte side=0,int toe=0,bool grade=false,
        bool north=false,bool south=false,bool mesa=false)=>
        side==TunnelArt.North?At(Tall,0,y):side==TunnelArt.South?At(Low,0,y-TunnelArt.SouthTop/16):
        mesa?At(Butte,x-30,y-32):south?At(Lagoon,x-4,y-45):north?At(Ridge,x,y):
        grade?At(Approach,0,y-DesertCliff.ApproachStart/16):
        toe!=0?At(Straight,0,y-(toe-DesertCliff.FossilRise)/16):null;
}

internal sealed partial class Terrain
{
    void PlaceSections(MapWindow area)
    {
        for(int i=0;i<tiles.Length;i++)
        {
            if(tiles[i].Section is not { } key || TerrainCatalog.SectionAsset(key) is not { } tile)continue;
            int x=i%columns*16,y=i/columns*16;
            if(Landscape?.At((area.X+x)/16,(area.Y+y)/16).Asset is {Barrier:true})continue;
            for(int v=0;v<16 && y+v<h;v++)
            for(int u=0;u<16 && x+u<w;u++)
            {
                var c=tile.Cell(u,v);
                if(c.Center>0)SurveyCell(x+u,y+v,c,c.Top>c.Bottom);
            }
        }
    }

    // Publish only surviving triangles. Shore, openings and custom placements
    // may have claimed some cells since the native body supplied its supports.
    void PublishSections()
    {
        for(int i=0;i<tiles.Length;i++)
        {
            if(tiles[i].Section is not { } key || TerrainCatalog.SectionAsset(key) is not { } tile)continue;
            int x=i%columns*16,y=i/columns*16;
            bool Keep(int k)
            {
                int a=x+k%16,b=y+k/16,j=b*w+a;
                if(a>=w || b>=h || Instanced(a,b) || distance[j]!=0 || Plank(j) || Bank(j) ||
                    CoastAt(a,b)!=null || SourceAt(j)!=SurfaceInput.Landmark)return false;
                var c=tile.Cell(k%16,k/16);
                return c.Center>0 && (HasCorners(j)?Corners(j)==c:
                    c.A==c.B && c.A==c.C && c.A==c.D && Height(j)==c.A);
            }
            PublishCut(tile,tile.Body,null,x,y,0,Keep);
        }
    }
}
