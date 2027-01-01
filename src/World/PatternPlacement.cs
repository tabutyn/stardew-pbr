using System.Numerics;

namespace StardewPBR;

internal sealed record PatternStamp(SpritePattern Drawing,SpritePattern.Grid Grid,uint[] Ink);
internal sealed record PatternPlacement(PatternStamp Stamp,int X,int Y)
{
    internal uint Pixel(int x,int y,uint fallback)
    {
        int u=x-X*16,v=y-Y*16;
        if((uint)u>=Stamp.Grid.Width || (uint)v>=Stamp.Grid.Height)return fallback;
        uint ink=Stamp.Ink[v*Stamp.Grid.Width+u];
        return ink==0?fallback:ink;
    }
}

internal sealed partial class WorldAssembly
{
    // The indexed patches below are part of the published terrain mesh.
    // Orbit, the isolated inspector and shadow batches all use these vertices.
    void DrawPatterns(Terrain land,MapWindow area,ref bool[]? replaced)
    {
        if(scene.Frame.World.Patterns.Count==0)return;
        var native=land.Instances.ToLookup(i=>((int)i.Offset.X,(int)MathF.Round(i.Offset.Y-i.Offset.Z)));
        var placements=new List<(PatternPlacement Item,float Level,Terrain.TileInstance? Body)>();
        var borders=new PatternBorders();
        foreach(var item in scene.Frame.World.Patterns)
        {
            var (drawing,grid,ink)=item.Stamp;
            int left=item.X*16-area.X,top=item.Y*16-area.Y;

            int cx=Math.Clamp(left+grid.Width/2,0,w-1),cy=Math.Clamp(top+grid.Height-1,0,h-1);
            float level=land.Height(cy*w+cx);
            Terrain.TileInstance? replacedBody=null;
            if(drawing.Floor)
            {
                if(scene.Frame.World.RoomTiles.TryGetValue((item.X,item.Y,drawing.Members[0].Layer),out var piece) &&
                    (piece.Role!="Floor" || piece.Edge!=null))continue;
                bool Plane()
                {
                    for(int y=Math.Max(0,top);y<Math.Min(h,top+16);y++)
                    for(int x=Math.Max(0,left);x<Math.Min(w,left+16);x++)
                    {
                        int i=y*w+x;
                        if(land.Tile(x,y).Water || land.Height(i)!=level || land.IsFace(i) || land.IsRamp(i) ||
                           land.HasCorners(i) || land.Instanced(x,y) || land.CoastAt(x,y)!=null)return false;
                    }
                    return true;
                }
                // Outdoors a flat tile can already have an instanced body.
                // Only exchange that exact, level source. Slopes, cutouts on
                // cliffs and multi-layer terrain keep their published models.
                var bodies=native[(left,top)];
                if(bodies.Any())
                {
                    if(bodies.Count()!=1)continue;
                    var body=bodies.First();
                    if(body.Asset.Kind!=ReliefKind.Floor || body.Source?.Source is not { } source ||
                        source.Id!=drawing.Members[0].Tile || source.Layer!=drawing.Members[0].Layer ||
                        land.Tile(left,top).Water)continue;
                    bool flat=true;
                    foreach(var panel in body.Part.Panels)
                        if(panel.A.Z!=0 || panel.B.Z!=0 || panel.C.Z!=0 || panel.D.Z!=0){flat=false;break;}
                    if(!flat)continue;
                    replacedBody=body;
                    level=body.Offset.Z;
                }
                else if(!Plane())continue;
            }
            placements.Add((item,level,replacedBody));
            if(drawing.Floor)borders.Include(item,level);
        }
        foreach(var (item,level,replacedBody) in placements)
        {
            var (drawing,grid,ink)=item.Stamp;
            int start=mesh.Ground.Count;
            int left=item.X*16-area.X,top=item.Y*16-area.Y;
            var offset=new Vector3(left,top+level,level);
            // A connected object can own its Back stamp as well as foreground
            // layers. Keep an unselected supporting floor under a raised prop.
            var owned=drawing.Floor?null:drawing.Members.Where(m=>m.Layer=="Back")
                .Select(m=>(m.X-drawing.Left(),m.Y-drawing.Top())).ToHashSet();
            // Combine exactly coplanar runs even when the artwork changes
            // color. Resolve shared heights before testing planarity. Cuts,
            // missing paint, cropping and level changes interrupt a run.
            var covered=new bool[ink.Length];
            bool Visible(int x,int y)=>(uint)(left+x)<w && (uint)(top+y)<h &&
                ink[y*grid.Width+x]!=0 && !(drawing.Floor && land.HasOrbitBackdrop && land.OrbitBackdropAt(left+x,top+y));
            Vector3 At(int a,int b,int k)
            {
                var pt=grid.Point(a,b,k);
                return offset+(drawing.Floor?borders.Resolve(item,level,pt):pt);
            }
            for(int y=0;y<grid.Height;y++)
            for(int x=0;x<grid.Width;x++)
            {
                int u=left+x,v=top+y;
                if(!Visible(x,y))continue;
                int index=y*grid.Width+x;
                uint color=ink[index];
                if(drawing.Floor || owned!.Contains((x/16,y/16)))
                    (replaced??=new bool[w*h])[v*w+u]=true;
                var a=At(x,y,0);var b=At(x,y,1);var c=At(x,y,2);var d=At(x,y,3);
                void Face(Vector3 p,Vector3 q,Vector3 r,Vector3 s)
                {
                    var n=Vector3.Cross(r-p,s-q);
                    if(n.LengthSquared()<1e-10f)return;
                    mesh.Ground.Add(new(p,q,r,s,Vector3.Normalize(n),false,FixtureInk:color,Authored:true));
                }
                if(!covered[index])
                {
                    float dx=b.Z-a.Z,dy=d.Z-a.Z;
                    bool Fits(int i,int j)
                    {
                        if(covered[j*grid.Width+i] || !Visible(i,j))return false;
                        float z=a.Z+dx*(i-x)+dy*(j-y);
                        return At(i,j,0).Z==z && At(i,j,1).Z==z+dx &&
                            At(i,j,2).Z==z+dx+dy && At(i,j,3).Z==z+dy;
                    }
                    int right=x+1,bottom=y+1;
                    if(c.Z==a.Z+dx+dy)
                    {
                        while(right<grid.Width && Fits(right,y))right++;
                        while(bottom<grid.Height)
                        {
                            int i=x;
                            while(i<right && Fits(i,bottom))i++;
                            if(i<right)break;
                            bottom++;
                        }
                    }
                    if(right==x+1 && bottom==y+1)Face(a,b,c,d);
                    else
                    {
                        for(int j=y;j<bottom;j++)
                            Array.Fill(covered,true,j*grid.Width+x,right-x);
                        mesh.PatternPaint.Add(mesh.Ground.Count,item);
                        Face(a,At(right-1,y,1),At(right-1,bottom-1,2),At(x,bottom-1,3));
                    }
                }
                // Close discontinuities once. The edge connectors project
                // exactly onto stencil outlines, including carved grooves.
                void Join(int i,int j,int k,int l,Vector3 p,Vector3 q)
                {
                    bool inside=(uint)i<grid.Width && (uint)j<grid.Height && ink[j*grid.Width+i]!=0;
                    if(inside && (i<x || j<y))return;
                    if(!inside && (!drawing.Floor || borders.Occupied(item,level,i,j)))return;
                    Vector3 Base(Vector3 pt)=>new(pt.X,pt.Y-pt.Z+level,level);
                    var r=inside?At(i,j,k):Base(q);
                    var s=inside?At(i,j,l):Base(p);
                    if(p!=s || q!=r)Face(p,q,r,s);
                }
                Join(x+1,y,3,0,b,c);Join(x,y+1,0,1,c,d);
                if(drawing.Floor){Join(x-1,y,1,2,d,a);Join(x,y-1,2,3,a,b);}
            }
            if(mesh.Ground.Count!=start)
            {
                if(replacedBody.HasValue)mesh.ReplacedFloors.Add(replacedBody.Value);
                mesh.Patterns[item]=(start,mesh.Ground.Count);
            }
        }
    }
}

// Independent, repeating floor drawings can meet in different arrangements.
// Resolve the common edge once per actual world junction, including diagonal
// neighbors. Keep disjoint storeys and transparent areas independent.
internal sealed class PatternBorders
{
    readonly Dictionary<(int X,int Y,float Level),float> points=new();
    readonly HashSet<(int X,int Y,float Level)> pixels=new();
    internal void Include(PatternPlacement item,float level)
    {
        var grid=item.Stamp.Grid;
        for(int y=0;y<16;y++)
        for(int x=0;x<16;x++)
        {
            if(x!=0 && x!=15 && y!=0 && y!=15 || item.Stamp.Ink[16*y+x]==0)continue;
            pixels.Add((item.X*16+x,item.Y*16+y,level));
            for(int i=0;i<4;i++)
            {
                int u=x+i%2,v=y+i/2;
                if(u%16!=0 && v%16!=0)continue;
                var key=(item.X*16+u,item.Y*16+v,level);
                float z=grid.HeightAt(u,v),prior=points.GetValueOrDefault(key);
                // A flat neighbor follows an edited edge. In a tie use the
                // higher relief, independent of drawing order or selection.
                if(Math.Abs(z)>Math.Abs(prior) || Math.Abs(z)==Math.Abs(prior) && z>prior)points[key]=z;
            }
        }
    }
    internal bool Occupied(PatternPlacement item,float level,int x,int y)=>
        pixels.Contains((item.X*16+x,item.Y*16+y,level));
    internal Vector3 Resolve(PatternPlacement item,float level,Vector3 pt)
    {
        int u=(int)pt.X,v=(int)MathF.Round(pt.Y-pt.Z);
        if((u%16==0 || v%16==0) && points.TryGetValue((item.X*16+u,item.Y*16+v,level),out float z))
            return new(u,v+z,z);
        return pt;
    }
}
