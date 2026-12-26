using System.Numerics;

namespace StardewPBR;

// Wallpaper coordinates come from the game's authored wall regions. Adjacent
// columns sharing a top and foot belong to one continuous wall.
internal static class IndoorWall
{
    internal readonly record struct Column(string Room,int X,int Top,int Bottom);
    internal readonly record struct Span(int Left,int Top,int Right,int Bottom);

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
        Design.MapClinicRear or Design.MapCenterRear or Design.MapAnimalRear or Design.MapAnimalLeft or
        Design.MapAnimalRight or Design.MapTradeWall or Design.MapGlassRear or Design.MapGlassLeft or
        Design.MapGlassRight or Design.MapScienceWalls or Design.MapSaloonWall or Design.MapMuseumBackWall or
        Design.MapMuseumDivider or Design.MapGuildLeftWall or Design.MapGuildRightWall;

    // Only the front is painted by the game. The narrow cap and the
    // reverse and end faces have no sampled artwork.
    internal static bool Unpainted(Vector3 normal)=>normal.Y<-.5f || MathF.Abs(normal.X)>.5f || normal.Z>.5f;

    internal static Structure Build(int width,int height)
    {
        var faces=new List<Facet>();
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n)
        {faces.Add(new(a,b,c,n));faces.Add(new(c,d,a,n));}
        var a=new Vector3(0,0,0);var b=new Vector3(width,0,0);
        var c=new Vector3(width,0,height);var d=new Vector3(0,0,height);
        var e=a-Vector3.UnitY;var f=b-Vector3.UnitY;
        // The cap folds back along the camera ray, keeping the entire
        // solid within the painted top edge.
        var g=c-Vector3.UnitY-Vector3.UnitZ;var h=d-Vector3.UnitY-Vector3.UnitZ;
        Quad(a,b,c,d,Vector3.UnitY);
        Quad(e,f,g,h,-Vector3.UnitY);
        Quad(d,c,g,h,Vector3.Normalize(new Vector3(0,-1,1)));
        Quad(a,d,h,e,-Vector3.UnitX);
        Quad(b,c,g,f,Vector3.UnitX);
        return new(faces.ToArray(),width,height,1);
    }
}
