using System.Numerics;

namespace StardewPBR;

internal sealed partial class Terrain
{
    internal readonly SpriteLandscape? Landscape;
    internal readonly record struct TileInstance(SpriteTile Asset,SpriteTile.Piece Part,Vector3 Offset)
    {
        internal SpriteLayer? Source {get;init;}=null;
    }

    int layerX,layerY,portalRear;
    bool PortalSurface(int x,int y)=>portalRear!=0 && x+layerX is >=BackwoodsPortal.West and <BackwoodsPortal.East &&
        y+layerY>=portalRear && y+layerY<BackwoodsPortal.Foot;
    internal bool SplitAt(int x,int y)=>Landscape?.Layers((x+layerX)/16,(y+layerY)/16)!=null;
    internal bool LayerAt(int x,int y,out SpriteLayer layer)
    {
        layer=default;
        if(Landscape==null || (uint)x>=w || (uint)y>=h)return false;
        int tx=(x+layerX)/16,ty=(y+layerY)/16,i=y*w+x;
        if(distance[i]!=0 || Plank(i) || Bank(i) || CoastAt(x,y)!=null || PortalSurface(x,y))return false;
        if(Landscape.Layers(tx,ty) is { } split)layer=split.At(LayerPixel(x,y)).Layer;
        else
        {
            if(Landscape.Source(tx,ty) is not { } source || !source.Tile.Barrier && !source.Tile.StoneFoot && !IsRamp(i))return false;
            layer=source;
        }
        return layer.Ink!=null;
    }
    internal bool LayerMaterial(int x,int y,out Material material)
    {
        material=default;
        if(!LayerAt(x,y,out var layer))return false;
        material=Scene.ReviewMaterial(layer.MaterialKind(IsRamp(y*w+x)),layer.Color(LayerPixel(x,y)));
        return true;
    }
    internal int LayerPixel(int x,int y)=>((y+layerY)&15)*16+((x+layerX)&15);

    // The side wall and the rear wall meet at a plumb line. Keep its
    // world Y and the height of the hidden floor for affected side strips.
    readonly Dictionary<int,Vector2> rearCorners=new();
    internal bool RearCorner(int i,out Vector2 foot)=>rearCorners.TryGetValue(i,out foot);

    internal readonly List<TileInstance> Instances=new();
    bool[]? instanced;
    internal bool Instanced(int x,int y)=>instanced?[y/16*columns+x/16]==true;

    // Height view, foot support and the two renderers all read this
    // translated slice of the same map. Partial cells at a capture edge
    // use the ordinary patch emitter with the asset's original corners.
    void ProjectLandscape(Frame frame,SpriteLandscape world)
    {
        var area=frame.Area;
        layerX=area.X;layerY=area.Y;
        if(frame.World.PortalStone!=null)portalRear=BackwoodsPortal.Rear(frame.Reconstruction.CliffRise);
        if(frame.Profiles!=null || frame.World.Coast!=null)BuildBanks(frame);
        if(frame.Profiles?.TownRiverInk!=null)PrepareTownPool(area);
        instanced=new bool[tiles.Length];
        for(int ty=Math.Max(0,area.Y/16);ty<world.Height && ty*16<area.Y+h;ty++)
        for(int tx=Math.Max(0,area.X/16);tx<world.Width && tx*16<area.X+w;tx++)
        {
            var placement=world.At(tx,ty);
            var asset=placement.Asset;
            var split=world.Layers(tx,ty);
            var source=world.Source(tx,ty);
            int z=placement.Z;
            bool grade=world.Grade(tx,ty,out var landing);
            var surface=world.Surface(tx,ty);
            int left=tx*16-area.X,top=ty*16-area.Y;
            bool whole=left>=0 && top>=0 && left+16<=w && top+16<=h && (left&15)==0 && (top&15)==0;
            var apron=world.Approach(tx,ty);
            bool approach=apron!=null;
            SpriteLandscape.Stair? tread=null;
            if(asset==null && whole)
            {
                foreach(var flight in world.Flights)
                {
                    if(tx*16<flight.X || tx*16>=flight.X+flight.Width || ty*16>=flight.Bottom ||
                        ty*16+16<=flight.Top)continue;
                    approach=true;
                    if(ty*16>=flight.Top && surface?.Kind==ReliefKind.Flight &&
                        ty*16+surface.TreadEnd==Math.Min(flight.Bottom,ty*16+16))
                        tread=flight;
                    break;
                }
            }
            for(int y=Math.Max(0,top);y<Math.Min(h,top+16);y++)
            for(int x=Math.Max(0,left);x<Math.Min(w,left+16);x++)
            {
                int i=y*w+x;
                // The tunnel spans three layers. Its arch owns this strip,
                // so leave room for the tunnel model and omit the tile body.
                if(PortalSurface(x,y)){whole=false;continue;}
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
                    int index=(y-top)*16+x-left;
                    if(apron!=null && index<apron.Length)
                        SetHilltopCell(x,y,apron[index],false);
                    else if(grade)
                    {
                        int u=x-left,row=y+area.Y;
                        SetHilltopCell(x,y,new(landing.Z(u,row),landing.Z(u+1,row),
                            landing.Z(u+1,row+1),landing.Z(u,row+1)),false);
                    }
                    else elevation[i]=(short)z;
                    continue;
                }
                if(falls)distance[i]=0;
                if(split!=null)
                {
                    ref readonly var part=ref split.At((y-top)*16+x-left);
                    var a=part.Mesh.Cell(x-left,y-top);
                    int level=part.Z;
                    if(part.Stair && a.A==a.B && a.C==a.D && a.A>a.D)SetIncline(i,level+a.A,level+a.D);
                    else SetHilltopCell(x,y,new(a.A+level,a.B+level,a.C+level,a.D+level),part.Layer.Tile.Barrier);
                    continue;
                }
                var c=placement.Cell(x-left,y-top);
                SetHilltopCell(x,y,new(c.A+z,c.B+z,c.C+z,c.D+z),asset!=null);
            }
            if(asset?.Boundary is { Rear:true } edge)
            {
                // Keep the concealed lower floor and the vertical back
                // keyed to the same native break as the visible shelf.
                for(int u=0;u<16;u++)
                {
                    int v=edge.FirstUpper(u),x=left+u,y=top+v;
                    if(v>=16 || (uint)x>=w || y<=0 || y>=h)continue;
                    int i=y*w+x;
                    if(Bank(i) || Bank(i-w) || Plank(i) || Plank(i-w) || distance[i]!=0 || distance[i-w]!=0)continue;
                    int shelf=z+SpriteTile.Rise;
                    if(Height(i)!=shelf || Height(i-w)>=shelf)continue;
                    stairShoulderBacks[i]=shelf;
                    if(!edge.Turn)continue;
                    int corner=left+edge.South;
                    if((uint)corner>=w || corner==0 || x!=(edge.South==CliffBoundary.Right?corner-1:corner))continue;
                    float side=x<corner?.5f:-.5f;
                    float foot=GroundEdge(i-w,corner,y-1,side).Bottom.Z;
                    for(int row=y;row<h && row+foot<y+shelf;row++)
                        rearCorners[row*w+corner]=new(y+shelf,foot);
                }
            }
            if(!whole || grade)continue;
            if(split!=null)
            {
                instanced[top/16*columns+left/16]=true;
                foreach(var part in split.Parts)
                    Instances.Add(new(part.Layer.Tile,part.Mesh,new(left,top+part.Z,part.Z)){Source=part.Layer});
                continue;
            }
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
                Instances.Add(new(asset,placement.Transition??asset.Body,origin){Source=source});
                if(asset.Turn)
                {
                    Instances.Add(new(asset,placement.West??asset.West!,origin){Source=source});
                    Instances.Add(new(asset,placement.East??asset.East!,origin){Source=source});
                }
            }
        }
        WaterPixels.RemoveAll(i=>distance[i]==0);
        foreach(var stairs in world.Flights)
        {
            int left=stairs.X-area.X,top=stairs.Top-area.Y,bottom=stairs.Bottom-area.Y;
            if(left>=w || left+stairs.Width<=0 || top>=h || bottom<=0)continue;
            Ramps.Add(new(left,left+stairs.Width,top,bottom,stairs.Low+SpriteTile.Rise,stairs.Low,bottom,bottom)
                {High=stairs.Low+stairs.Rise});
            for(int y=Math.Max(0,top);y<Math.Min(h,bottom);y++)
            {
                float a=stairs.Profile(y+area.Y),b=stairs.Profile(y+area.Y+1);
                for(int x=Math.Max(0,left);x<Math.Min(w,left+stairs.Width);x++)
                {
                    int i=y*w+x;
                    if(world.At((area.X+x)/16,(area.Y+y)/16).Asset!=null || distance[i]!=0 || Bank(i) || Plank(i))continue;
                    SetIncline(i,a,b);
                }
            }
        }
    }
}
