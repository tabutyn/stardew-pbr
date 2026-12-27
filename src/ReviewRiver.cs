using System.Numerics;

namespace StardewPBR;

// Straight shoreline courses from the Riverland farm's outdoor atlas.
internal static class ReviewRiver
{
    internal const int WaterLevel=-6;
    internal const int Left=3;
    internal const int NorthFace=184;
    internal const int AtlasColumns=25;
    internal const int ArtSize=16;

    // A connected surface around the pool. The two rims have independent XY
    // coordinates. A longer run of rock pushes the toe into the channel
    // while both the sand and the water stay on their respective planes.
    internal sealed class Basin
    {
        internal readonly record struct Panel(Vector3 A,Vector3 B,Vector3 C,Vector3 D)
        {
            internal Vector3 Normal=>Vector3.Normalize(Vector3.Cross(C-A,D-B));
        }
        readonly record struct Section(Vector3 Top,Vector3 Crest,Vector3 Toe,
            Vector3 Water,Vector3 Lip,Vector3 Bottom);

        internal const int Start=Left*ArtSize;
        internal readonly int North,South,End;
        internal readonly List<Panel> Panels=new();
        readonly Dictionary<Vector3,Vector3> normals=new();
        readonly Vector3[] samples;
        readonly sbyte[] bed;
        readonly int stride;

        internal Basin(int width,int north,int south,Func<int,uint[]> tileInk)
        {
            North=north;
            South=south;
            End=width-Start;
            stride=End-Start;
            samples=new Vector3[stride*(south-north)];
            bed=new sbyte[samples.Length];

            // Measure opaque rock and sand on the stationary frames. Stop
            // at the first transparent pixel so foam never moves the bank.
            var toe=new int[stride];
            var lip=new int[stride];
            var cap=new int[stride];
            for(int x=Start;x<End;x+=ArtSize)
            {
                int face=Art(x/ArtSize,north/ArtSize,width/ArtSize,north/ArtSize,south/ArtSize).Bank;
                var rock=tileInk(face);
                var sand=tileInk(Art(x/ArtSize,south/ArtSize-1,width/ArtSize,north/ArtSize,south/ArtSize).Bank);
                for(int u=0;u<ArtSize;u++)
                {
                    int j=x-Start+u;
                    // Two bright sand pixels extend the lip of 184. On
                    // 211 the lip recedes between the painted end caps.
                    cap[j]=face switch
                    {
                        NorthFace when u is 6 or 7=>4,
                        211 when u>=2 && u<14=>2,
                        _=>CapRows(face,u)
                    };
                    int v=cap[j];
                    while(v<ArtSize && rock[v*ArtSize+u]>>24==255)v++;
                    toe[j]=Math.Max(v,cap[j]-WaterLevel+1);
                    v=ArtSize;
                    while(v>0 && sand[(v-1)*ArtSize+u]>>24==255)v--;
                    lip[j]=Math.Min(v,ArtSize-1);
                }
            }

            // Sample the shoulders of each painted scallop and the joint
            // between courses. Interpolate across the intervening texels.
            // Only the *texture* follows each stair step in the source art.
            // The four-pixel sand strip turns into the six-pixel side
            // bank. Begin the return past the bend to keep positive area
            // in world space even where the sprite narrows to two pixels.
            Section previous=Turn(false,4,6,13.5f,19.5f,4);
            Close(previous,Start,false);
            Append(Turn(false,7,8,10,16.5f,4));
            Append(Turn(false,12,12,5,toe[11],lip[11]));
            for(int x=ArtSize;x<=stride-ArtSize;x+=ArtSize)
            {
                Append(Slice(x,x,Math.Max(cap[x-1],cap[x]),
                    (toe[x-1]+toe[x])*.5f,(lip[x-1]+lip[x])*.5f));
                if(x==stride-ArtSize)break;
                // Offset the two contours along the course as well as
                // across it. The yellow high point on 184 is to the left
                // of the broadest rock, and the 211 caps turn inward.
                Shoulder(6,4);
                Shoulder(12,11);
                void Shoulder(int edge,int foot)
                {
                    float Mean(int[] rows,int i,int radius)
                    {
                        int sum=0;
                        for(int j=i-radius;j<=i+radius;j++)sum+=rows[x+j];
                        return sum/(float)(2*radius+1);
                    }
                    Append(Slice(x+edge+.5f,x+foot+.5f,Mean(cap,edge,1),
                        Mean(toe,foot,4),Mean(lip,foot,2)));
                }
            }
            Append(Turn(true,12,12,5,toe[^12],lip[^12]));
            Append(Turn(true,7,8,10,16.5f,4));
            Append(Turn(true,4,6,13.5f,19.5f,4));
            Close(previous,End,true);

            Section Turn(bool east,float outer,float inner,float crest,float low,float rim)=>
                Slice(east?stride-outer:outer,east?stride-inner:inner,crest,low,rim,side:outer==4);

            // Sprite coordinates are (X,Y-Z). The near slope is edge-on
            // from the game camera but still has six units of depth in XY.
            Section Slice(float outer,float inner,float crest,float low,float rim,bool side=false)
            {
                float x=Start+outer,u=Start+inner,s=side?x:u;
                // A replacement tilesheet can leave a thin or missing
                // face. Keep the toe past the crest even on that course.
                low=Math.Max(low,crest-WaterLevel+1);
                return new(new(x,north,0),new(x,north+crest,0),new(u,north+low+WaterLevel,WaterLevel),
                    new(u,south-ArtSize+rim+WaterLevel,WaterLevel),
                    new(s,south-ArtSize+rim,0),new(s,south,0));
            }

            void Append(Section b)
            {
                var a=previous;
                Add(new(a.Top,b.Top,b.Crest,a.Crest));
                Add(new(a.Crest,b.Crest,b.Toe,a.Toe));
                Add(new(a.Toe,b.Toe,b.Water,a.Water));
                Add(new(a.Water,b.Water,b.Lip,a.Lip));
                Add(new(a.Lip,b.Lip,b.Bottom,a.Bottom));
                previous=b;
            }
            void Close(Section s,int x,bool east)
            {
                void Strip(Vector3 a,Vector3 b,Vector3 c,Vector3 d)=>
                    Add(east?new(b,a,d,c):new(a,b,c,d));
                Strip(s.Crest,s.Toe,s.Water,s.Lip);
                void Path(Vector3 a,Vector3 b)=>Strip(new(x,a.Y,0),a,b,new(x,b.Y,0));
                Path(s.Top,s.Crest);
                Path(s.Crest,s.Lip);
                Path(s.Lip,s.Bottom);
            }
        }

        void Add(Panel p)
        {
            Panels.Add(p);
            if(p.A.Z==0 && p.B.Z==0 && p.C.Z==0 && p.D.Z==0)return;
            var n=p.Normal;
            if(n.Z<.9999f)
            {
                // Blend adjacent faces along the bank only. Keep the two
                // hard breaks where the slope meets either level plane.
                Sum(p.A);Sum(p.B);Sum(p.C);Sum(p.D);
                void Sum(Vector3 v)=>normals[v]=normals.GetValueOrDefault(v)+n;
            }
            Raster(p.A,p.B,p.C);
            Raster(p.A,p.C,p.D);
        }

        // Sample the same triangles as Survey. Picking uses projected
        // coordinates, shadow rays use horizontal coordinates. Neither
        // lookup grid becomes geometry when the camera turns.
        void Raster(Vector3 a,Vector3 b,Vector3 c)
        {
            Fill(true);
            Fill(false);
            void Fill(bool projected)
            {
                float Row(Vector3 p)=>projected?p.Y-p.Z:p.Y;
                float v=Row(a),bx=b.X-a.X,by=Row(b)-v,cx=c.X-a.X,cy=Row(c)-v;
                float det=bx*cy-by*cx;
                if(det<=.0001f)return;
                float dx=((b.Z-a.Z)*cy-(c.Z-a.Z)*by)/det;
                float dy=((c.Z-a.Z)*bx-(b.Z-a.Z)*cx)/det;
                int left=(int)MathF.Min(a.X,MathF.Min(b.X,c.X));
                int top=(int)MathF.Min(v,MathF.Min(Row(b),Row(c)));
                float right=MathF.Max(a.X,MathF.Max(b.X,c.X)),bottom=MathF.Max(v,MathF.Max(Row(b),Row(c)));
                for(int y=top;y<bottom;y++)
                for(int x=left;x<right;x++)
                {
                    float u=x+.5f-a.X,t=y+.5f-v;
                    float r=u*cy-t*cx,s=t*bx-u*by;
                    if(r<-.0001f || s<-.0001f || r+s>det+.0001f)continue;
                    int i=(y-North)*stride+x-Start;
                    float z=a.Z+dx*u+dy*t;
                    if(z<WaterLevel+.0001f)z=WaterLevel;
                    if(z>-.0001f)z=0;
                    if(projected)samples[i]=new(dx,dy,z);
                    else bed[i]=(sbyte)MathF.Floor(z);
                }
            }
        }

        internal Vector3 VertexNormal(Vector3 p,Vector3 fallback)=>
            normals.TryGetValue(p,out var n)?Vector3.Normalize(n):fallback;

        int Index(int x,int y)=>(y-North)*stride+x-Start;
        internal float Height(int x,int y)=>samples[Index(x,y)].Z;
        internal short Floor(int x,int y)=>bed[Index(x,y)];
        internal Terrain.BankCell Sample(int x,int y)
        {
            var p=samples[Index(x,y)];
            float z=p.Z;
            if(z is 0 or WaterLevel)return new(z,z,z,z);
            // Tangent plane at the texel center for the lighting pass.
            float a=(p.X+p.Y)*.5f,b=(p.X-p.Y)*.5f;
            return new(z-a,z+b,z+a,z-b);
        }
    }

    internal readonly record struct Tile(int Back,int Bank,int Wave=-1);

    internal static bool Wet(int x,int y,int width,int top,int bottom)=>
        x>=Left && x<width-Left && y>=top && y<bottom;

    internal static Tile Art(int x,int y,int width,int top,int bottom)
    {
        bool west=x==Left,east=x==width-Left-1;
        if(!Wet(x,y,width,top,bottom))
        {
            // Riverland's dry dirt carries the sand color up to the lip.
            bool approach=x>=Left-1 && x<=width-Left &&
                (y==top-1 || y==bottom);
            return new(approach?587:175,-1);
        }
        if(y==top)
        {
            if(west)return new(1243,183,1182);
            if(east)return new(1245,185,1184);
            return x%4<2?new(1244,NorthFace,1183):new(1244,211,1210);
        }
        // These two turns start with the six-pixel edge of the side
        // tiles. The isolated 212/213 caps leave a notch at this seam.
        if(y==bottom-1)return new(1246,west?258:east?260:259);
        if(west)return new(1246,233,1232);
        if(east)return new(1246,235,1290);
        return new(1246,-1);
    }

    // Count the horizontal sand rows from the top of the authored tile.
    // The alternate frames change the water foam underneath this edge.
    static readonly byte[] westCap={16,16,15,14,12,11,10,9,8,7,6,5,4,4,3,3};
    internal static bool NorthBank(int tile)=>tile is 183 or NorthFace or 185 or 211;
    internal static int CapRows(int tile,int column)=>tile switch
    {
        183=>westCap[column],
        185=>westCap[ArtSize-1-column],
        NorthFace or 211=>3,
        _=>0
    };
    internal static bool NorthCap(int tile,int x,int y)=>y%ArtSize<CapRows(tile,x%ArtSize);
}
