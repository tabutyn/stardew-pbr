using System.Numerics;

namespace StardewPBR;

// Wallpaper coordinates come from the game's authored wall regions. Adjacent
// columns sharing a top and foot belong to one continuous wall.
internal static class IndoorWall
{
    internal readonly record struct Column(string Room,int X,int Top,int Bottom);
    internal readonly record struct Span(int Left,int Top,int Right,int Bottom);
    internal enum Side { Front, Left, Right }
    internal readonly record struct Band(int Left,int Top,int Right,bool PaintedFace=false,int StraightOffset=0,int South=0);
    internal readonly record struct Trim(int Height,bool Rear,bool Cutaway=false,Side Side=Side.Front,int GlassTile=-1,Band? Strip=null)
    {
        internal int PaintShift=>Rear?0:Height-(Strip?.South??GlassRoomArt.Setback(GlassTile));
    }

    internal enum Stamp { Empty, Floor, Block, Opening, Trim, Water }

    // A non-decoratable room may have no wallpaper metadata. Look for
    // the *back* of a walkable area: a continuous blocked band with open
    // floor in front and a second course behind it. Do this on the whole
    // layout before windowing. A single obstacle is never a room boundary.
    internal static IEnumerable<Column> RearCourses(Stamp[,] layout,int muralRows=0)
    {
        int width=layout.GetLength(0),height=layout.GetLength(1);
        var claimed=new bool[width];
        for(int y=1;y+2<height;y++)
        {
            bool Foot(int x)=>!claimed[x] && layout[x,y]==Stamp.Block;
            for(int x=0;x<width;)
            {
                if(!Foot(x)){x++;continue;}
                int left=x;
                while(x<width && Foot(x))x++;
                if(x-left<3)continue;
                int contacts=0,stacked=0;
                for(int u=left;u<x;u++)
                {
                    if(layout[u,y+1] is Stamp.Floor or Stamp.Water &&
                        layout[u,y+2] is Stamp.Floor or Stamp.Water)contacts++;
                    if(layout[u,y-1]==Stamp.Block)stacked++;
                }
                // A continuous Back image also supplies the paint above
                // its collision row, even where Buildings is empty.
                if(y<muralRows && contacts>0)
                {
                    for(int u=left;u<x;u++)
                    {
                        int top=y;
                        while(top>0 && layout[u,top-1] is Stamp.Floor or Stamp.Block)top--;
                        yield return new("mural",u,top,y+1);
                    }
                    yield break;
                }
                if(contacts<2 || stacked<2)continue;
                // A furnishing surrounded by floor has no connection
                // to a room boundary. Keep the passage behind it open.
                bool island=y>=3;
                for(int u=left;island && u<x;u++)
                    island=layout[u,y-3]==Stamp.Floor;
                if(island)continue;
                // Three courses are the usual extent. Stop at a cap,
                // doorway, missing stamp, or an already occupied floor.
                for(int u=left;u<x;u++)
                {
                    int top=y;
                    while(top>0 && top>y-2 && layout[u,top-1]==Stamp.Block)top--;
                    if(top==y)continue;
                    claimed[u]=true;
                    yield return new("rear",u,top,y+1);
                }
            }
        }
    }

    internal static Dictionary<(string Room,int X,int Top),Span> Join(IEnumerable<Column> columns)
    {
        var result=new Dictionary<(string,int,int),Span>();
        foreach(var group in columns.Distinct().GroupBy(c=>(c.Room,c.Top,c.Bottom)))
        {
            var xs=group.Select(c=>c.X).Distinct().OrderBy(x=>x).ToArray();
            for(int i=0;i<xs.Length;)
            {
                int first=i++,end=xs[first]+1;
                while(i<xs.Length && xs[i]==end && end-xs[first]<16){end++;i++;}
                var span=new Span(xs[first]*16,group.Key.Top*16,end*16,group.Key.Bottom*16);
                for(int j=first;j<i;j++)result[(group.Key.Room,xs[j],group.Key.Top)]=span;
            }
        }
        return result;
    }

    internal static bool Model(Design design)=>design is Design.RoomWall or Design.MapShopRear or
        Design.MapClinicRear or Design.MapCenterRear or Design.MapTradeWall or Design.MapGlassRear or Design.MapGlassLeft or
        Design.MapGlassRight or Design.MapScienceWalls or Design.MapSaloonWall or Design.MapMuseumBackWall or
        Design.MapMuseumDivider or Design.MapGuildLeftWall or Design.MapGuildRightWall;

    // Only the front is painted by the game. The narrow cap and the
    // reverse and end faces have no sampled artwork.
    internal static bool Unpainted(Vector3 normal)=>normal.Y<-.5f || MathF.Abs(normal.X)>.5f || normal.Z>.5f;

    internal static bool TrimTile(int id)=>id is 9 or 10 or 11 or 64 or 68 or 96 or 130 or >=160 and <=167;
    internal static string AtlasKey(string name)
    {
        string key=name.Replace('\\','/').ToLowerInvariant();
        if(key.StartsWith("maps/",StringComparison.Ordinal))key=key[5..];
        return key.EndsWith(".xnb") || key.EndsWith(".png")?key[..^4]:key;
    }

    internal static bool TrimSheet(string sheet)=>AtlasKey(sheet)=="towninterior";

    internal static Trim ForTile(int id,int top,Span? wall)
    {
        bool rear=wall is { } span && top+16==span.Top && id is 9 or 10 or 11;
        var side=id==64?Side.Left:id==68?Side.Right:Side.Front;
        return new(wall is { } body?body.Bottom-body.Top:48,rear,Side:side);
    }

    internal static Structure Cap(int width,int depth,Trim trim)
    {
        var visible=new List<Facet>();
        var physical=new List<Facet>();
        float height=trim.Height;
        int end=trim.Rear?trim.Height:trim.Strip?.South??0;
        void Quad(List<Facet> faces,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal)
        {
            faces.Add(new(a,b,c,normal));
            faces.Add(new(c,d,a,normal));
        }
        void Top(List<Facet> faces,float left,float right,float back,float front)
        {
            var a=new Vector3(left,back,height);
            var b=new Vector3(right,back,height);
            Quad(faces,a,b,new(right,front,height),new(left,front,height),Vector3.UnitZ);
        }
        Top(visible,0,width,height-depth,height);
        Structure Finish()
        {
            var mesh=new Structure(visible.ToArray(),width,depth,depth,forwardDepth:end,
                physicalFaces:physical.ToArray());
            // The native cap can be painted over a log pile or end halfway
            // through a transparent doorway tile. Only use its own pixels.
            if(trim.Strip!=null)mesh.UsePaintedContacts();
            return mesh;
        }
        if(trim.Cutaway)return Finish();
        if(trim.GlassTile>=0)
            return GlassRoomArt.Wall(visible.ToArray(),trim.GlassTile);
        const float thickness=4;
        float left=trim.Side==Side.Right?Math.Max(0,width-thickness):0;
        float right=trim.Side==Side.Left?Math.Min(width,thickness):width;
        float back=end-(trim.Side==Side.Front?Math.Min(thickness,depth):depth);
        if(trim.Strip is { } strip)
        {
            left=strip.Left;right=strip.Right;
            // The horizontal board moves as a unit. The two corner
            // returns extend to it without opening their northern joint.
            back=end-depth+strip.Top-(trim.Side==Side.Front?0:strip.South);
        }
        Top(physical,left,right,back,end);
        var a=new Vector3(left,back,0);
        var b=new Vector3(right,back,0);
        var c=new Vector3(right,end,0);
        var d=new Vector3(left,end,0);
        var up=Vector3.UnitZ*height;
        Quad(physical,a,b,b+up,a+up,-Vector3.UnitY);
        Quad(physical,b,c,c+up,b+up,Vector3.UnitX);
        // The adjacent vertical panel supplies the room-facing material.
        // A second gray face here would fight it at grazing angles.
        if(trim.Strip?.PaintedFace!=true)Quad(physical,c,d,d+up,c+up,Vector3.UnitY);
        Quad(physical,d,a,a+up,d+up,-Vector3.UnitX);
        return Finish();
    }

    // Seat the final physical back against the room plane. Moving Y
    // and Z together preserves every native Y-Z projection, including
    // frames whose transparent bottom rows were cropped.
    internal static int MountLift(Span wall,int artBottom,int originY,int rearDepth)=>
        wall.Bottom-originY+rearDepth-artBottom;

    internal static Structure Build(int width,int height)
    {
        var faces=new List<Facet>();
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n)
        {faces.Add(new(a,b,c,n));faces.Add(new(c,d,a,n));}
        var a=new Vector3(0,0,0);var b=new Vector3(width,0,0);
        var c=new Vector3(width,0,height);var d=new Vector3(0,0,height);
        var e=a-Vector3.UnitY;var f=b-Vector3.UnitY;
        Facet[] Panels(float fold)
        {
            faces.Clear();
            var g=c-Vector3.UnitY-fold*Vector3.UnitZ;
            var h=d-Vector3.UnitY-fold*Vector3.UnitZ;
            Quad(a,b,c,d,Vector3.UnitY);
            Quad(e,f,g,h,-Vector3.UnitY);
            Quad(d,c,g,h,Vector3.Normalize(new Vector3(0,-fold,1)));
            Quad(a,d,h,e,-Vector3.UnitX);
            Quad(b,c,g,f,Vector3.UnitX);
            return faces.ToArray();
        }
        // The native cutaway stops at the first wallpaper row. Fold the
        // comparison edge into that ray and keep the physical top level.
        var mesh=new Structure(Panels(1),width,height,1,physicalFaces:Panels(0));
        mesh.UsePaintedContacts();
        return mesh;
    }
}
