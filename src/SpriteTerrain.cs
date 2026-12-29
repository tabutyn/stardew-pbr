using System.Numerics;

namespace StardewPBR;

internal sealed partial class Terrain
{
    internal readonly SpriteLandscape? Landscape;
    internal readonly record struct TileInstance(SpriteTile Asset,SpriteTile.Piece Part,Vector3 Offset);
    internal readonly List<TileInstance> Instances=new();
    bool[]? instanced;
    internal bool Instanced(int x,int y)=>instanced?[y/16*columns+x/16]==true;

    // Height view, foot support and the two renderers all read this
    // translated slice of the same map. Partial cells at a capture edge
    // use the ordinary patch emitter with the asset's original corners.
    void ProjectLandscape(Frame frame,SpriteLandscape world)
    {
        var area=frame.Area;
        if(frame.Profiles!=null || frame.World.Coast!=null)BuildBanks(frame);
        if(frame.Profiles?.TownRiverInk!=null)PrepareTownPool(area);
        instanced=new bool[tiles.Length];
        for(int ty=Math.Max(0,area.Y/16);ty<world.Height && ty*16<area.Y+h;ty++)
        for(int tx=Math.Max(0,area.X/16);tx<world.Width && tx*16<area.X+w;tx++)
        {
            var placement=world.At(tx,ty);
            var asset=placement.Asset;
            int z=placement.Z;
            bool grade=world.Grade(tx,ty,out var landing);
            var surface=world.Surface(tx,ty);
            int left=tx*16-area.X,top=ty*16-area.Y;
            bool whole=left>=0 && top>=0 && left+16<=w && top+16<=h && (left&15)==0 && (top&15)==0;
            bool approach=false;
            SpriteLandscape.Stair? tread=null;
            if(asset==null && whole)
            {
                foreach(var flight in world.Flights)
                {
                    if(tx*16<flight.X || tx*16>=flight.X+32 || ty*16>=flight.Bottom ||
                        ty*16+16<=flight.Top-SpriteLandscape.Stair.Landing)continue;
                    approach=true;
                    if(ty*16>=flight.Top && ty*16+16<=flight.Bottom && surface?.Kind==ReliefKind.Flight)
                        tread=flight;
                    break;
                }
            }
            for(int y=Math.Max(0,top);y<Math.Min(h,top+16);y++)
            for(int x=Math.Max(0,left);x<Math.Min(w,left+16);x++)
            {
                int i=y*w+x;
                bool falls=asset!=null && frame.Profiles?.TownRiverInk!=null && TownRiverCliff.Falling(x+area.X,y+area.Y);
                if(LiftPool(x,y,x+area.X,y+area.Y) || Plank(i) || CoastAt(x,y)!=null || !falls && (Bank(i) || distance[i]!=0))
                {
                    if(placement.Level<0 && !Plank(i) && Tile(x,y).WaterZ==null)
                    {
                        shoreLevels??=new short[tiles.Length];
                        // A shore follows its field. A stone's local
                        // seating adjustment cannot tilt the water.
                        short level=(short)(placement.Level*SpriteTile.Rise);
                        shoreLevels[y/16*columns+x/16]=level;
                        elevation[i]+=level;
                    }
                    whole=false;
                    continue;
                }
                if(asset==null && placement.Transition==null)
                {
                    if(grade)
                    {
                        int u=x-left,row=y+area.Y;
                        SetHilltopCell(x,y,new(landing.Z(u,row),landing.Z(u+1,row),
                            landing.Z(u+1,row+1),landing.Z(u,row+1)),false);
                    }
                    else elevation[i]=(short)z;
                    continue;
                }
                if(falls)distance[i]=0;
                var c=placement.Cell(x-left,y-top);
                SetHilltopCell(x,y,new(c.A+z,c.B+z,c.C+z,c.D+z),asset!=null);
            }
            if(!whole || grade)continue;
            float offset=z;
            if(tread.HasValue)
            {
                asset=surface;
                offset=tread.Value.Profile(ty*16+16);
            }
            else if(!approach && surface?.Kind==ReliefKind.Floor)asset??=surface;
            if(asset!=null)
            {
                instanced[top/16*columns+left/16]=true;
                var origin=new Vector3(left,top+offset,offset);
                Instances.Add(new(asset,placement.Transition??asset.Body,origin));
                if(asset.Turn)
                {
                    Instances.Add(new(asset,placement.West??asset.West!,origin));
                    Instances.Add(new(asset,placement.East??asset.East!,origin));
                }
            }
        }
        WaterPixels.RemoveAll(i=>distance[i]==0);
        foreach(var stairs in world.Flights)
        {
            int left=stairs.X-area.X,top=stairs.Top-area.Y,bottom=stairs.Bottom-area.Y;
            if(left>=w || left+32<=0 || top-SpriteLandscape.Stair.Landing>=h || bottom<=0)continue;
            Ramps.Add(new(left,left+32,top,bottom,stairs.Low+SpriteTile.Rise,stairs.Low,bottom,bottom)
                {High=stairs.Low+stairs.Rise});
            for(int y=Math.Max(0,top-SpriteLandscape.Stair.Landing);y<Math.Min(h,bottom);y++)
            {
                float a=stairs.Profile(y+area.Y),b=stairs.Profile(y+area.Y+1);
                for(int x=Math.Max(0,left);x<Math.Min(w,left+32);x++)
                {
                    int i=y*w+x;
                    if(world.At((area.X+x)/16,(area.Y+y)/16).Asset!=null || distance[i]!=0 || Bank(i) || Plank(i))continue;
                    if(y<top)SetHilltopCell(x,y,new(a,a,b,b),false);
                    else SetIncline(i,a,b);
                }
            }
        }
    }
}
