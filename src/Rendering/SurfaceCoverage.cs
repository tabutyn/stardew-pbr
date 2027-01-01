using System.Numerics;

namespace StardewPBR;

// A triangle covers space, but very small triangles, painted frame edges and
// transparent trim need not cover the centre of a voxel on its dominant axis.
// Account for the native source texels as well. These are world-space sample
// points of the authored surface. Never use screen coordinates, a nearest
// object, or a layer behind a pane to manufacture the missing paint.
internal sealed partial class ProbeSolids
{
    internal static Vector3 PaintedPoint(Scene scene,int owner,int x,int y,float height)
    {
        var p=new Vector3(x+.5f,y+.5f+height,height);
        if(scene.Frame.World.RoomTrim.TryGetValue(owner,out var cap) && !cap.Cutaway)
            p.Y-=cap.PaintShift;
        return p;
    }

    bool Unrepresented(Vector3 p,Vector3 n,int owner,out int index,out int xy,out int z,int texel=0)
    {
        int x=(int)MathF.Floor(p.X),y=(int)MathF.Floor(p.Y);
        z=(int)MathF.Floor(p.Z-lattice.Low.Z);
        if(x==X && p.X==X)x--;
        if(y==Y && p.Y==Y)y--;
        if(z==Z && p.Z-lattice.Low.Z==Z)z--;
        xy=x+X*y;index=0;
        if((uint)z>=Z || !Region.Contains(x,y) || !addingLive && retained.Contains(x,y))return false;
        index=Cell(x,y,z);
        for(int id=(int)Cells[index];id>0;)
        {
            int i=(id-1)*4;
            var meta=PaintData[i+3];id=(int)meta.X;
            if(addingLive ? PaintData[i].W>2 || meta.W!=drawing.Id || meta.Y!=owner || meta.Z!=texel : PaintData[i].W<=3)continue;
            var f=PaintData[i+2];
            if(MathF.Abs(f.X*n.X+f.Y*n.Y+f.Z*n.Z)<.46f)continue;
            var point=PaintData[i];
            var d=new Vector3(p.X-point.X,p.Y-point.Y,(p.Z-point.Z)*lattice.Scale);
            // A nearby triangle can supply the right pigment but a different
            // normal as the actor crosses a voxel. Keep the painted actor
            // point itself unless the existing sample is equivalent.
            if(addingLive && PaintData[i].W==2)
            {
                if(d.LengthSquared()<.00001f && MathF.Abs(f.X*n.X+f.Y*n.Y+f.Z*n.Z)>.999f)return false;
                continue;
            }
            if(d.LengthSquared()<.7f && (addingLive || meta.Y==owner || d.LengthSquared()<.01f))
                return false;
        }
        return true;
    }

    // The same identifiers are read by the shader when a site is lit.
    // 8 is a separate, transparent flame, 9 a TV and 10 a luminous sign.
    int Finish(int owner,int x,int y,int ordinary)
    {
        if((uint)owner>=scene.Frame.Sprites.Length)return ordinary;
        var frame=scene.Frame;
        var art=frame.Sprites[owner];
        if(art.Kind==Kind.Torch && frame.World.TorchFlames.Contains(owner))return 8;
        if(art.Kind==Kind.Furniture && ModelLights.Screen(frame,owner,x,y,out _)>0)return 9;
        if(art.Design==Design.MapMarket && ModelLights.JojaPanel(x-art.X,y-art.Y))return 10;
        return ordinary;
    }

    List<int>?[]? sourcePages;
    // Index by physical page once. Moving a viewport must not scan all
    // source rows, including completely unrelated floors under an overhang.
    List<int>?[] IndexArt()
    {
        var result=new List<int>?[fixedPages.Length];
        var frame=scene.Frame;
        for(int i=0;i<frame.Owner.Length;i++)
        {
            int id=frame.Owner[i];
            if((uint)id>=scene.Proxies.Length)continue;
            ref readonly var proxy=ref scene.Proxies[id];
            if(proxy.Form is Form.Plane or Form.Water or Form.Bank or Form.Cliff or Form.Plateau)
            {
                // A dry painted bank may still belong to a water tile. Only
                // the actual animated water film has its own optical path.
                // Likewise a steep sliver can miss the dominant-axis raster.
                bool edge=frame.Sprites[id].Kind==Kind.Water && scene.Water?.ReceivesLight(i)!=true;
                if(!edge && (frame.Sprites[id].Kind!=Kind.Ground ||
                    MathF.Abs(scene.SurfaceNormal[i].Z)>.65f))continue;
            }
            // Cutaway trim has its own physical return, never fill gaps in it.
            if(frame.World.RoomTrim.ContainsKey(id))continue;
            if(proxy.Mesh?.WorldFaces is {Length:0} && !frame.World.TorchFlames.Contains(id))continue;
            int x=i%frame.Width,y=i/frame.Width+(int)MathF.Floor(scene.Height[i]+.5f);
            if((uint)x>=X || (uint)y>=Y)continue;
            (result[PageAt(x,y)]??=new()).Add(i);
        }
        return result;
    }

    void CompleteArt()
    {
        var frame=scene.Frame;
        var pages=sourcePages??=IndexArt();
        for(int y=Region.Top/Block*Block;y<Region.Bottom;y+=Block)
        for(int x=Region.Left/Block*Block;x<Region.Right;x+=Block)
        {
            if(retained.Contains(x,y) && retained.Contains(x+Block-1,y+Block-1))continue;
            if(pages[PageAt(x,y)] is not {} page)continue;
            foreach(int i in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(page))
            {
                int u=i%frame.Width,v=i/frame.Width,id=frame.Owner[i];
                var p=new Vector3(u+.5f,v+.5f+scene.Height[i],scene.Height[i]);
                var n=frame.Reconstruction.Normal(scene.SurfaceNormal[i]);
                if(n.LengthSquared()<.25f || !Unrepresented(p,n,id,out int ix,out int xy,out int z))continue;
                var art=frame.Sprites[id];
                if(frame.World.Fixtures.TryGetValue(id,out var fixture) && fixture.Layout.Kind==FixtureKind.Window &&
                    fixture.Pane(u-art.X,v-art.Y))continue;
                if(scene.Windows.At(p,out _) || frame.World.FrontGlass.At(p,out _))continue;
                var ink=frame.Rgb;
                var dye=new Vector3(ink[i*3],ink[i*3+1],ink[i*3+2])/255;
                var m=scene.Materials[i];
                var rough=SurfaceRadiometry.Finish(n,frame.Reconstruction.Normal(scene.Normal[i]),m.Rough);
                Add(ix,new(p,Finish(id,u,v,5)),new(dye,m.Metal),new(n,rough),id,xy,z);
            }
        }
    }

    void CompleteArt(Cutout art,float support)
    {
        var phase=art.BodyOffset;
        for(int y=art.Y-art.Top;y<art.Y;y++)
        for(int x=art.Left;x<art.Left+art.Width;x++)
        {
            if(!art.Covers(x,y))continue;
            float h=art.LocalHeight(x,y)+support;
            var p=new Vector3(x+.5f,y+.5f+h,h)+phase;
            var n=scene.Frame.Reconstruction.Normal(art.LocalNormal(x,y));
            if(n.LengthSquared()>.25f && Unrepresented(p,n,art.PoseKey,out int ix,out _,out _,art.SourceTexel(x,y)))Paint(ix,art,p,n);
        }
    }
}
