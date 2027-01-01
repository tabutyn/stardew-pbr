namespace StardewPBR;

// The northern weir joins both Town banks. These are source-pixel
// positions so the upper pool and the rock course also fit on a crop
// that starts halfway down the falling water.
internal static class TownRiverCliff
{
    internal const int Left=1344,Right=1584,Bottom=256;
    internal const int PathLeft=1408,PathRight=1456,WeirBottom=96;
    internal const int FallLeft=1488,FallRight=1552,FallLip=28,FallFoot=82;
    internal const int Shelf=TownTerraces.Terrace,UpperWater=Shelf+Terrain.DefaultWater;

    internal static bool Native(Func<int,int,int> wall,Func<int,int,int> mixed,Func<int,int,bool> flow)=>
        (wall(87,1),wall(87,4),wall(91,3),wall(91,4),wall(92,1),wall(92,3),
         wall(97,1),wall(97,3),wall(98,4))==(469,544,516,541,467,517,446,517,543) &&
        (mixed(93,1),mixed(93,2),mixed(94,2),mixed(95,3),mixed(96,3),mixed(96,1))==
        (448,464,465,482,483,451) && flow(93,1) && flow(95,3);

    internal static bool UpperBank(int x,int y)=>x is >=FallLeft-16 and <FallRight+16 && y<FallLip;
    internal static bool Falling(int x,int y,bool separate=false)=>
        x is >=FallLeft and <FallRight && y>=FallLip && y<(separate?RiverFall.Pool:FallFoot);

    static float Unit(float t)=>Math.Clamp(t,0,1);
    static float Smooth(float t)
    {
        t=Unit(t);
        return t*t*(3-2*t);
    }

    // The rock line west of the fence bends back into the older Town
    // shelf. Fit across the painted side so the raised turf, stone
    // and sand share vertices instead of extruding a vertical strip.
    static readonly (int Row,int Crest,int Toe)[] WestEdge=
    {
        (0,1389,1404),(24,1388,1405),(48,1386,1409),(64,1386,1407),
        (80,1385,1395),(96,1384,1395),(110,1380,1395),(125,1375,1391),
        (149,1371,1389),(169,1372,1386),(184,1372,1380),(212,1371,1378),
        (232,1368,1378),(248,1363,1372),(256,1361,1364)
    };

    static float WestSide(float x,float row)
    {
        for(int i=1;i<WestEdge.Length;i++)
        {
            var a=WestEdge[i-1];
            var b=WestEdge[i];
            if(row>b.Row && i+1<WestEdge.Length)continue;
            float t=Unit((row-a.Row)/(b.Row-a.Row));
            float crest=a.Crest+(b.Crest-a.Crest)*t,toe=a.Toe+(b.Toe-a.Toe)*t;
            return Shelf*(1-Smooth((x-crest)/(toe-crest)));
        }
        return 0;
    }

    internal static float Height(float x,float row)
    {
        const int axis=FallLip+UpperWater;
        float stone=new CliffPlane(axis,0,Shelf).Height(row);
        float water=new CliffPlane(axis,Terrain.DefaultWater,UpperWater).Height(row);
        float stream=Smooth((x-FallLeft)/5)*Smooth((FallRight-x)/5);
        float weir=stone+(water-stone)*stream;
        // The two vertical rock ends frame a low passage through
        // the weir. The fence above the path is not a stair landing.
        if(x<PathLeft)
        {
            float west=new CliffPlane(76+3*Smooth((x-1392)/16),0,Shelf).Height(row);
            return Math.Max(west,WestSide(x,row))*Smooth((PathLeft-x)/3);
        }
        if(x<=PathRight)return 0;
        if(x<PathRight+3)return stone*Smooth((x-PathRight)/3);
        // The right end joins the upstream face of the east shelf.
        float east=Smooth((x-1568)/(Right-1568));
        // Only the first edge of the east bank reaches the weir's footprint.
        float edge=1576+8*Unit((row-20)/54);
        float bank=new CliffPlane(140,0,Shelf).Height(row)*Unit((x-edge)/7);
        return weir+(bank-weir)*east;
    }
}

internal sealed partial class Terrain
{
    void PrepareTownPool(MapWindow area)
    {
        // The first two rows form one upper pool. Keep their
        // existing shore profiles, translated by the height of the weir.
        // Where a tile straddles the curtain, use its per-pixel banks
        // alongside the fitted face rather than drawing the tile twice.
        bool copied=false;
        for(int j=0;j<tiles.Length;j++)
        {
            int x=j%columns*16+area.X,y=j/columns*16+area.Y;
            if(x<TownRiverCliff.Left || x>=TownRiverCliff.Right || y>=TownRiverCliff.Bottom)continue;
            var tile=tiles[j];
            if(TownRiverCliff.UpperBank(x,y) && tile.Water && !tile.Deck && tile.WaterZ==null &&
                tile.SurfaceZ==null && tile.Material==null)
            {
                shoreLevels??=new short[tiles.Length];
                shoreLevels[j]=TownRiverCliff.Shelf;
            }
            if(y==0 || y>=TownRiverCliff.FallFoot || x<TownRiverCliff.PathRight || coast?[j]==null)continue;
            if(!copied){coast=(ShoreTile?[])coast.Clone();copied=true;}
            coast[j]=null;
        }
    }

    bool LiftPool(int x,int y,int col,int row)
    {
        int i=y*w+x;
        if(ShoreLevel(x,y)!=TownRiverCliff.Shelf || !TownRiverCliff.UpperBank(col,row) ||
            distance[i]==0 && !Bank(i) && CoastAt(x,y)==null)return false;
        elevation[i]+=(short)TownRiverCliff.Shelf;
        return true;
    }

    void FitTownRiverCliff(Frame frame)
    {
        if(frame.Profiles?.TownRiverInk==null)return;
        var area=frame.Area;
        int left=Math.Max(0,TownRiverCliff.Left-area.X),right=Math.Min(w,TownRiverCliff.Right-area.X);
        int bottom=Math.Min(h,TownRiverCliff.Bottom-area.Y);
        if(left>=right || bottom<=0)return;

        PrepareTownPool(area);
        for(int y=0;y<bottom;y++)
        for(int x=left;x<right;x++)
        {
            int i=y*w+x,col=x+area.X,row=y+area.Y;
            var tile=Tile(x,y);
            if(tile.Deck || tile.SurfaceZ.HasValue || tile.WaterZ.HasValue || tile.Material.HasValue || IsRamp(i))continue;
            if(LiftPool(x,y,col,row))continue;
            if(col>=TownRiverCliff.PathLeft && row>=TownRiverCliff.WeirBottom)continue;
            bool falling=TownRiverCliff.Falling(col,row);
            if(!falling && (Bank(i) || Visible(i) || CoastAt(x,y)!=null))continue;
            if(!falling && row>=TownRiverCliff.FallFoot && col>=TownRiverCliff.PathRight)continue;
            float Vertex(int u,int v)=>TownRiverCliff.Height(col+u,row+v);
            var cell=new BankCell(Vertex(0,0),Vertex(1,0),Vertex(1,1),Vertex(0,1));
            bool path=col is >=TownRiverCliff.PathLeft and <TownRiverCliff.PathRight;
            bool wall=falling || !path && (cell.Top-cell.Bottom>.85f ||
                MathF.Max(MathF.Abs(cell.A-cell.B),MathF.Abs(cell.D-cell.C))>1.5f);
            SurveyCell(x,y,cell,wall);
            if(falling)distance[i]=0;
        }
        WaterPixels.RemoveAll(i=>TownRiverCliff.Falling(i%w+area.X,i/w+area.Y) && distance[i]==0);
    }
}
