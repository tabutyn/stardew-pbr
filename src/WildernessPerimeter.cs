using System.Numerics;
using BankCell=StardewPBR.Terrain.BankCell;

namespace StardewPBR;

internal static class WildernessPerimeter
{
    internal const int Left=672,Top=256,Right=1280,Bottom=1040;
    internal const float Lower=-54;
    const int Width=Right-Left+1,Height=Bottom-Top+1;
    static readonly Vector2[] Crest={
        new(1280,304),new(1264,304),new(1248,304),new(1232,310),new(1216,318),
        new(1192,326),new(1194,370),new(1194,456),new(1190,550),new(1194,624),
        new(1196,648),new(1184,651),new(1168,658),new(1152,667),new(1139,673),
        new(1128,678),new(1128,724),new(1126,752),new(1127,819),new(1125,868),
        new(1118,878),new(1096,881),new(1072,880),new(1048,884),new(1032,891),
        new(1016,899),new(992,909),new(976,911),new(960,912),new(944,915),
        new(928,925),new(912,930),new(896,928),new(880,920),new(864,918),
        new(848,917),new(833,919),new(829,925),new(829,968),new(826,984),
        new(816,994),new(784,994),new(756,994),new(720,994),new(704,991),
        new(690,995),new(680,997),new(678,1022),new(678,1040)
    };
    static readonly Vector2[] Toe={
        new(1280,367),new(1264,365),new(1248,362),new(1232,370),new(1216,373),
        new(1195,379),new(1200,456),new(1196,550),new(1199,624),new(1200,690),
        new(1201,716),new(1188,718),new(1175,721),new(1154,730),new(1134,738),
        new(1134,752),new(1133,819),new(1132,864),new(1137,919),new(1135,941),
        new(1118,945),new(1096,941),new(1072,941),new(1048,943),new(1032,946),
        new(1016,953),new(992,971),new(976,978),new(960,978),new(944,981),
        new(928,993),new(912,996),new(896,994),new(880,985),new(864,980),
        new(848,980),new(833,981),new(834,1008),new(831,1034),new(816,1047),
        new(784,1047),new(756,1047),new(720,1047),new(704,1047),new(690,1047),
        new(684,1047),new(683,1040)
    };

    internal static bool Native(Func<int,int,int> rock)=>
        (rock(74,40),rock(74,44),rock(70,54),rock(70,58),rock(72,42),rock(66,58))==
        (444,544,444,544,367,542);

    internal static bool CoversTile(int x,int y)=>x*16 is >=Left and <Right && y*16 is >=Top and <Bottom;

    internal static ElevationEdits Guides(ElevationEdits survey)
    {
        var lines=new TerrainLineBuilder(survey);
        Wall(Crest[..6],Toe[..6]);
        Wall(Crest[10..16],Toe[10..15]);
        Wall(Crest[19..38],Toe[19..37]);
        lines.Rim(WithContact(Crest[5..11],Toe[5]));
        lines.Rim(WithContact(Crest[15..20],Toe[14]));
        lines.Rim(WithContact(Crest[37..],Toe[36]));
        lines.Edge(Point(Crest[10]),(1199,672),(1201,696),Point(Toe[10]));
        lines.Edge(Point(Crest[19]),(1129,895),(1134,919),Point(Toe[19]));

        var replace=survey.Stencils.Where(piece=>
            TryRead((piece.AX+piece.BX)/2,(piece.AY+piece.BY)/2,out _))
            .Select(piece=>piece.Edge).ToHashSet();
        var native=survey.NativeGuides.ToHashSet();
        return survey.Keep(survey.Pins,Enumerable.Range(0,survey.Edges.Length)
            .Where(i=>!native.Contains(survey.Edges[i]) || !replace.Contains(survey.Edges[i])).ToArray())
            .AddSurvey(lines.Finish(survey:true),matchPaint:false);

        void Wall(Vector2[] crest,Vector2[] toe)=>
            lines.SurveyWall(crest.Reverse().Select(Point).ToArray(),toe.Reverse().Select(Point).ToArray());

        static (int X,int Y)[] WithContact(Vector2[] line,Vector2 contact)
        {
            int next=Array.FindIndex(line,p=>p.Y>contact.Y);
            if(next<0)next=line.Length;
            return line.Take(next).Append(contact).Concat(line.Skip(next)).Select(Point).ToArray();
        }

        static (int X,int Y) Point(Vector2 p)=>((int)p.X,(int)p.Y);
    }

    sealed class Field
    {
        readonly float[] height;
        readonly bool[] affected;

        internal Field(float[] height,bool[] affected)=>(this.height,this.affected)=(height,affected);

        internal bool TryRead(int x,int y,out BankCell cell)
        {
            int index=(y-Top)*Width+x-Left;
            cell=default;
            if(!affected[index])return false;
            cell=new(height[index],height[index+1],height[index+Width+1],height[index+Width]);
            return true;
        }
    }

    static readonly Lazy<Field> NativeField=new(Build);

    internal static bool TryRead(int x,int y,out BankCell cell)
    {
        cell=default;
        return x is >=Left and <Right && y is >=Top and <Bottom && NativeField.Value.TryRead(x,y,out cell);
    }

    static Field Build()
    {
        var crest=new Outline(Crest);
        var toe=new Outline(Toe);
        var z=new float[Width*Height];
        var mask=new bool[z.Length];
        Span<float> upperCrossings=stackalloc float[Crest.Length+4];
        Span<float> lowerCrossings=stackalloc float[Toe.Length+4];
        for(int row=0;row<Height;row++)
        {
            float y=Top+row;
            var upper=crest.Scan(y,upperCrossings);
            var lower=toe.Scan(y,lowerCrossings);
            int a=0,b=0;
            for(int col=0;col<Width;col++)
            {
                float x=Math.Min(Left+col,Right-.001f);
                while(a<upper.Length && upper[a]<=x)a++;
                while(b<lower.Length && lower[b]<=x)b++;
                bool inside=(a&1)!=0,withinToe=(b&1)!=0;
                int i=row*Width+col;
                var point=new Vector2(x,y);
                float value=0;
                if(!inside)
                {
                    if(!withinToe)value=Lower;
                    else
                    {
                        float toCrest=crest.Distance(point),toToe=toe.Distance(point);
                        value=Lower*toCrest/Math.Max(.001f,toCrest+toToe);
                    }
                    mask[i]=true;
                }
                else
                    mask[i]=crest.Distance(point,20)<=20;
                // Keep each world row in front of the one behind it.
                // A short painted toe can overhang by several source texels.
                z[i]=row==0?value:Math.Max(value,z[i-Width]-.975f);
            }
        }
        return new(z,mask);
    }

    sealed class Outline
    {
        readonly record struct Segment(Vector2 A,Vector2 Change,float InverseLength)
        {
            internal Segment(Vector2 a,Vector2 b):this(a,b-a,1/Vector2.DistanceSquared(a,b)){}
        }

        readonly Vector2[] ring;
        readonly Segment[] segments;

        internal Outline(Vector2[] path)
        {
            ring=path.Concat(new Vector2[]{new(Left-80,Bottom+8),new(Left-80,Top-80),new(Right,Top-80),path[0]}).ToArray();
            segments=path.Zip(path.Skip(1),(a,b)=>new Segment(a,b)).ToArray();
        }

        internal ReadOnlySpan<float> Scan(float y,Span<float> crossings)
        {
            int n=0;
            for(int i=1;i<ring.Length;i++)
            {
                var a=ring[i-1];
                var b=ring[i];
                if(y<Math.Min(a.Y,b.Y) || y>=Math.Max(a.Y,b.Y))continue;
                crossings[n++]=a.X+(b.X-a.X)*(y-a.Y)/(b.Y-a.Y);
            }
            var row=crossings[..n];
            row.Sort();
            return row;
        }

        internal float Distance(Vector2 point,float cutoff=float.PositiveInfinity)
        {
            float best=cutoff*cutoff+1;
            foreach(var span in segments)
            {
                var delta=point-span.A;
                float along=Math.Clamp(Vector2.Dot(delta,span.Change)*span.InverseLength,0,1);
                best=Math.Min(best,(delta-span.Change*along).LengthSquared());
            }
            return MathF.Sqrt(best);
        }
    }
}

internal sealed partial class Terrain
{
    void FitWildernessPerimeter(MapWindow area)
    {
        if(!tiles.Any(tile=>tile.WildernessPerimeter))return;
        int first=Math.Max(0,WildernessPerimeter.Left-area.X),end=Math.Min(w,WildernessPerimeter.Right-area.X);
        int top=Math.Max(0,WildernessPerimeter.Top-area.Y),bottom=Math.Min(h,WildernessPerimeter.Bottom-area.Y);
        for(int y=top;y<bottom;y++)
        for(int x=first;x<end;x++)
        {
            var tile=Tile(x,y);
            int i=y*w+x;
            if(!tile.WildernessPerimeter || !HilltopDry(tile) || IsRamp(i) || Bank(i) || CoastAt(x,y)!=null ||
                !WildernessPerimeter.TryRead(x+area.X,y+area.Y,out var cell))continue;
            returnDetail.Remove(i);
            SetHilltopCell(x,y,cell,true);
            if(Math.Abs(cell.B-cell.A)>1 || Math.Abs(cell.C-cell.D)>1)
                returnTiles.Add(y/16*columns+x/16);
        }
    }
}
