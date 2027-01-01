using System.Numerics;

namespace StardewPBR;

// The wallpaper, structural trim and furniture have separate draw calls.
// Remove every layer behind transmitting glass. Keep native art contacts
// for the game camera. All other views and shadow passes use WorldFaces.
internal static class WindowWalls
{
    internal static bool Fit(Frame frame,Proxy[] proxies,WindowLight openings,bool front)
    {
        if(openings.Count==0)return false;
        var holes=new Dictionary<int,HashSet<(int X,int Z)>>();
        for(int row=0;row<openings.Atlas.Length;row+=WindowLight.Stride)
        {
            var origin=openings.Atlas[row];
            int plane=(int)origin.Y;
            if(!holes.TryGetValue(plane,out var cut))holes[plane]=cut=new();
            for(int v=0;v<32;v++)
            for(int u=0;u<16;u++)
                if(openings.Atlas[row+1+u+16*v].X>.5f)cut.Add(((int)origin.X+u,(int)origin.Z-1-v));
        }
        var covered=new HashSet<(int X,int Y,int Z)>();
        var world=frame.World;
        for(int id=0;id<proxies.Length;id++)
        {
            var p=proxies[id];
            if(p.Mesh is not { } mesh)continue;
            int y=(int)p.Front,level=p.Art.Level+p.Lift;
            int left=p.Art.X,right=left+p.Art.Width,bottom=0,top=p.Art.Height;
            bool sash=false,trim=false;
            if(world.RoomTrim.TryGetValue(id,out var cap))
            {
                if(cap.Cutaway || cap.Rear==front || cap.Side!=IndoorWall.Side.Front || cap.GlassTile>=0)continue;
                trim=true;
                top=cap.Height;
                if(cap.Strip is { } band){right=left+band.Right;left+=band.Left;}
                y+=front?(cap.Strip?.Top??0)-p.Art.Height+(cap.Strip?.South??0):top;
            }
            else if(!front && world.Fixtures.TryGetValue(id,out var art) &&
                    art.Layout.Kind==FixtureKind.Window && world.WallMounts.TryGetValue(id,out var mount))
            {
                y=mount.Bottom-frame.Area.Y;
                top=y-p.Art.Y;
                bottom=top-p.Art.Height;
                sash=true;
            }
            else if(front || p.Art.Design!=Design.RoomWall)continue;
            else if(world.RoomParts.TryGetValue(id,out var row) && row.Standing)
            {
                // Each source course has its own lifted origin. Its glass
                // intersects the common wall plane in world coordinates.
                bottom=level-row.Asset.Inset;
                top=bottom+p.Art.Height;
                y+=bottom;
            }
            if(!holes.TryGetValue(y,out var cut))continue;
            if(!trim && !sash && !cut.Any(c=>c.X>=left && c.X<right && c.Z>=bottom && c.Z<top))continue;

            // Where both wall owners exist, the panel alone supplies the
            // plane. Otherwise the structural trim supplies the missing wall.
            HashSet<(int,int)>? occupied=null;
            if(trim && !front)
            for(int k=0;k<proxies.Length;k++)
            {
                var other=proxies[k];
                if(other.Art.Design!=Design.RoomWall || right<=other.Art.X || left>=other.Art.X+other.Art.Width)continue;
                int foot=other.Art.Level+other.Lift-(world.RoomParts.TryGetValue(k,out var row)?row.Asset.Inset:0);
                if(other.Front+foot!=y)continue;
                occupied??=new();
                for(int z=foot;z<foot+other.Art.Height;z++)
                for(int x=Math.Max(left,other.Art.X);x<Math.Min(right,other.Art.X+other.Art.Width);x++)
                    occupied.Add((x,z));
            }
            int KindAt(int x,int z)
            {
                if(occupied?.Contains((x,z))==true)return 0;
                if(sash)
                {
                    if(!world.Fixtures[id].Painted(x-left,top-z-1))return 0;
                    return cut.Contains((x,z))?2:1;
                }
                if(!cut.Contains((x,z)))return 1;
                covered.Add((x,y,z));
                return front?2:0;
            }

            var faces=new List<Facet>();
            // Cut only the vertical course. Even where a wallpaper panel
            // owns the face below, the trim still owns the horizontal cap.
            if(trim)
                foreach(var face in mesh.WorldFaces)
                    if(face.Normal.Z>.99f)faces.Add(face);
            float depth=y-p.Front-level+(sash?.02f:0);
            var normal=front?-Vector3.UnitY:Vector3.UnitY;
            void Strip(int x0,int x1,int z0,int z1,bool opaque)
            {
                var a=new Vector3(x0-p.Art.X,depth,z0-level);
                var b=new Vector3(x1-p.Art.X,depth,z0-level);
                var up=new Vector3(0,0,z1-z0);
                // Glass is a camera sample only, absent from the index
                // buffer shared by sun, lamps and probe visibility.
                faces.Add(new(a,a+up,b+up,normal,opaque));
                faces.Add(new(b+up,b,a,normal,opaque));
            }
            if(occupied==null && !sash && !cut.Any(c=>c.X>=left && c.X<right))
                Strip(left,right,bottom,top,true);
            else
            {
                for(int z=bottom;z<top;z++)
                for(int x=left;x<right;)
                {
                    int first=x,kind=KindAt(x++,z);
                    while(x<right && KindAt(x,z)==kind)x++;
                    if(kind!=0)Strip(first,x,z,z+1,kind==1);
                }
            }
            var panel=new Structure(mesh.Faces,mesh.Width,mesh.Height,mesh.RearDepth,
                forwardDepth:mesh.ForwardDepth,physicalFaces:faces.ToArray()){NativeContacts=mesh.NativeContacts};
            proxies[id]=p with {Mesh=panel};
        }
        return covered.Count>0 && covered.Count==holes.Values.Sum(c=>c.Count);
    }
}
