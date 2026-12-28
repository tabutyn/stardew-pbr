using System.Numerics;

namespace StardewPBR;

internal static class PublicScenery
{
    internal readonly record struct WoodPart(Design Design,int X,int Y,int Width,int Height,int First)
    {
        internal bool Match(int x,int y,int index)=>
            (uint)x<Width && (uint)y<Height && index==First+x+y*25;
    }

    internal static readonly WoodPart[] Ruins=
    {
        new(Design.MapWoodsShrine,8,5,2,3,1090),
        new(Design.MapWoodsColumn,7,5,1,2,1021),
        new(Design.MapWoodsColumn,13,9,1,2,1021),
        new(Design.MapWoodsColumn,6,12,1,2,1021),
        new(Design.MapWoodsBrokenColumn,5,8,1,3,997),
        new(Design.MapWoodsFallenColumn,11,6,3,1,1071)
    };

    internal static bool IsModel(Design design)=>
        design is Design.MapTownFountain or Design.MapWoodsShrine or Design.MapWoodsColumn or
            Design.MapWoodsBrokenColumn or Design.MapWoodsFallenColumn;

    // The basin's fixed stone edge is contiguous. The middle cells are
    // splash tiles drawn from a separate row of the same seasonal atlas.
    internal static bool FountainTile(int x,int y,int index)
    {
        if((uint)x>=5 || (uint)y>=6)return false;
        if(y==0)return x==2 && index==1071;
        if(y>=4)return index==1136+x+(y-4)*32;
        return (x,y) switch
        {
            (1,1)=>index is >=1037 and <=1039,
            (2,1)=>index is >=1201 and <=1206,
            (3,1)=>index is 1043 or 1070 or 1101 or 1102,
            (1 or 3,2)=>index==1072+x || index is >=1265 and <=1270,
            (2,3)=>index is 1106 or >=1265 and <=1270,
            (2,2)=>index is >=1233 and <=1238,
            _=>index==1040+x+(y-1)*32
        };
    }

    internal const float FountainWater=13.2f;

    internal static bool FountainJet(uint c)=>(c&0xffffff) is 0xeba710 or 0xffd614 or
        0xfffb57 or 0xffec8b or 0xe99808 or 0xeec70c or 0xefed50 or 0xf0df85 or 0xf1f3c2;

    internal static Vector2 FountainPoolPaint(Cutout art,Sprite sprite,Vector2 uv)
    {
        bool Water(int x,int y)
        {
            if((uint)(x-sprite.X)>=sprite.Width || (uint)(y-sprite.Y)>=sprite.Height)return false;
            uint c=art.Pixel(x,y);
            int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
            return c>>24>=128 && !FountainJet(c) && (b>r+40 && g>r+18 ||
                (c&0xffffff) is 0xfffffd or 0xffffc7);
        }
        int x=(int)MathF.Floor(uv.X),y=(int)MathF.Floor(uv.Y);
        if(Water(x,y))return uv;
        // Vertical spray, the plinth color and the stone rim must not
        // be baked into the horizontal surface in a rotated view.
        for(int step=1;step<=18;step++)
        {
            if(Water(x-step,y))return new(x-step+.5f,y+.5f);
            if(Water(x+step,y))return new(x+step+.5f,y+.5f);
            if(Water(x,y+step))return new(x+.5f,y+step+.5f);
            if(Water(x,y-step))return new(x+.5f,y-step+.5f);
        }
        return new(sprite.X+18.5f,sprite.Y+47.5f);
    }

    internal static Vector2 FountainWall(Proxy proxy,Vector3 point,float level)
    {
        var sprite=proxy.Art;
        float z=Math.Clamp((point.Z-level)/(sprite.Height*.25f),0,1);
        float run=MathF.Abs(point.X+point.Y-proxy.Front-level)%24;
        float along=1-MathF.Abs(1-run/12);
        return new(sprite.X+sprite.Width*(.26f+.32f*along),
            sprite.Y+sprite.Height*(.94f-.14f*z));
    }
}

internal sealed partial class Builder
{
    // Points on the outer toe and the back rim in the native 76×87
    // fountain. Measured in source-game units, with matching quarters.
    static readonly (float X,float Near,float Far)[] TownFountainOutline=
    {
        (0,16.25f,42.0f),(1.5f,13.25f,44.0f),(3.5f,11,47),
        (5.5f,9,49),(8.5f,7,52),(12.5f,5,54.25f),
        (16.5f,3,56.5f),(20.5f,1.1f,58.0f),(28.5f,.1f,60),
        (38,0,61)
    };

    static (float Near,float Far) FountainEdge(float x)
    {
        float folded=Math.Min(x,76-x);
        var a=TownFountainOutline[0];
        for(int k=1;k<TownFountainOutline.Length;k++)
        {
            var b=TownFountainOutline[k];
            if(folded<=b.X)
            {
                float t=(folded-a.X)/(b.X-a.X);
                return (a.Near+t*(b.Near-a.Near),a.Far+t*(b.Far-a.Far));
            }
            a=b;
        }
        return (0,61);
    }

    internal static Structure FitTownFountain(byte[] paint,Func<int,int,uint> pixel)
    {
        const int w=76,h=87;
        const float lip=17.4f;
        var columns=new (float Near,float Far)[w];
        bool Ink(int x,int y)=>paint[y*w+x]!=0;
        for(int x=0;x<w;x++)
        {
            var (near,far)=FountainEdge(x+.5f);
            for(int y=h-1;y>=60;y--)
                if(Ink(x,y)){near=h-y-1;break;}
            // Across the middle the sculpture and painted spray cover
            // the back rim. Fit the exposed runs on both sides first.
            if(x<34 || x>=43)
            {
                int top=(int)MathF.Round(h-far-lip);
                for(int y=Math.Max(0,top-2);y<=top+3;y++)
                {
                    uint c=pixel(x,y);
                    int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
                    if(Ink(x,y) && r>=b && r>=g-4)
                    {
                        far=h-y-lip;
                        break;
                    }
                }
            }
            columns[x]=(near,far);
        }
        var outline=new Vector2[w+1];
        for(int x=0;x<=w;x++)
        {
            var a=columns[Math.Max(x-1,0)];
            var b=columns[Math.Min(x,w-1)];
            outline[x]=new((a.Near+b.Near)*.5f,(a.Far+b.Far)*.5f);
        }
        Vector2 Sample(int x)=>new(columns[x].Near,columns[x].Far);
        outline[0]=1.5f*Sample(0)-.5f*Sample(1);
        outline[w]=1.5f*Sample(w-1)-.5f*Sample(w-2);
        var courses=new List<(float Z,float Radius)>{(0,1),(3.75f,1)};
        // The side-on groove has its own silhouette between the two
        // stone bands. Infer its trimmed width at each painted row.
        for(int y=65;y>=58;y--)
        {
            int left=0,right=w;
            while(left<w && !Ink(left,y))left++;
            while(right>left && !Ink(right-1,y))right--;
            float radius=Math.Clamp((right-left)/(float)w,.88f,1);
            float front=30.5f+radius*(outline[0].X-30.5f);
            float z=h-y-.5f-front;
            if(z>courses[^1].Z && z<lip)courses.Add((z,radius));
        }
        courses.Add((lip,1));
        var builder=new Builder();
        builder.TownFountain(outline,pixel,courses,Ink);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        int depth=(int)MathF.Ceiling(outline.Max(x=>x.Y));
        return new(faces.ToArray(),w,h,depth,true,separateShadowParts:true){NativeContacts=true};
    }

    void TownFountain(Vector2[]? outline=null,Func<int,int,uint>? ink=null,
        IReadOnlyList<(float Z,float Radius)>? courses=null,Func<int,int,bool>? covered=null)
    {
        const int width=76;
        var rim=new List<Vector2>(2*(width+1));
        for(int x=0;x<=width;x++)rim.Add(new(x,outline?[x].X??FountainEdge(x).Near));
        for(int x=width;x>=0;x--)rim.Add(new(x,outline?[x].Y??FountainEdge(x).Far));
        // Every horizontal course uses this same outline. Skip points
        // that lie along an existing straight stretch of the stone.
        for(int i=rim.Count-1;i>=0;i--)
        {
            Vector2 a=rim[i]-rim[(i+rim.Count-1)%rim.Count];
            Vector2 b=rim[(i+1)%rim.Count]-rim[i];
            if(MathF.Abs(a.X*b.Y-a.Y*b.X)<.00005f && Vector2.Dot(a,b)>0)rim.RemoveAt(i);
        }
        int count=rim.Count;
        Vector3 Ring(int i,float radius,float z)
        {
            Vector2 edge=rim[i%count];
            return P(38+radius*(edge.X-38),30.5f+radius*(edge.Y-30.5f),z);
        }
        const float coping=17.4f,water=PublicScenery.FountainWater;
        var up=Vector3.UnitZ;
        courses??=new (float Z,float Radius)[]{(0,1),(3.75f,1),(coping,1)};
        for(int i=0;i<count;i++)
        {
            var a=Ring(i,1,0);var b=Ring(i+1,1,0);
            var e=Ring(i+1,1,coping);var f=Ring(i,1,coping);
            var g=Ring(i+1,.89f,coping);var h=Ring(i,.89f,coping);
            var j=Ring(i+1,.89f,water);var k=Ring(i,.89f,water);
            var radial=(a+b)*.5f-P(38,30.5f,0);
            for(int course=1;course<courses.Count;course++)
            {
                var low=courses[course-1];var high=courses[course];
                Quad(Ring(i,low.Radius,low.Z),Ring(i+1,low.Radius,low.Z),
                    Ring(i+1,high.Radius,high.Z),Ring(i,high.Radius,high.Z),radial);
            }
            Quad(f,e,g,h,up);Quad(h,g,j,k,-radial);
            int pool=faces.Count;
            Tri(P(38,30.5f,water),k,j,up);
            if(faces.Count>pool)(transparentFaces??=new()).Add(pool);
            Tri(P(38,30.5f,0),b,a,-up);
        }
        var pedestal=new (float Z,float Scale)[]{(water,1),(17,1),(20,.74f),(24,.55f),(27,.84f),
            (29,.72f),(34,.42f),(39,.6f),(42,.45f),(45,.77f),(49,.62f),(52,.37f)};
        // The captured urn replaces the top two generic rings. Keeping
        // both would put a second lip across some of its empty texels.
        Turn(38,30,7.5f,7,24,ink==null?
            pedestal.Concat(new[]{(54f,.42f),(55.7f,.18f)}).ToArray():pedestal[..^2]);
        if(ink!=null)
        {
            // The top urn has an uneven rim in the native atlas. The
            // bronze glyphs remain part of the stone, not the spray.
            bool Cap(int x,int y)
            {
                if(x is <32 or >45 || y>12 || covered?.Invoke(x,y)==false)return false;
                uint c=ink(x,y);
                return c>>24>=128 && (c&255)>=(c>>16&255) && !PublicScenery.FountainJet(c);
            }
            AppendPaintedVolume(width,87,Cap,(x,y,_)=>
            {
                float near=29.6f+.17f*MathF.Abs(x-39.5f)+Math.Max(0,4-y)*.44f;
                return (87-y-near,87-y-33.8f);
            },compact:true);
        }
        for(int axis=0;axis<4;axis++)
        {
            float dx=MathF.Cos(axis*MathF.PI/2),dy=MathF.Sin(axis*MathF.PI/2);
            var source=P(38+dx*4,30+dy*4,45);
            if(ink==null || axis!=1)TownRod(source,source+new Vector3(dx*3,-dy*3,0),1.9f,1.2f);
            if(ink!=null)continue;
            Vector3 Jet(float t)=>source+new Vector3(13*dx*t,-13*dy*t,21*t*(1-t)-(45-water)*t*t);
            int firstJet=faces.Count;
            for(int i=0;i<12;i++)TownRod(Jet(i/12f),Jet((i+1)/12f),.48f,.48f);
            // Water jets are visible in orbit, while the stone pillar
            // and metal nozzles provide the opaque casting surfaces.
            transparentFaces??=new();
            for(int i=firstJet;i<faces.Count;i++)transparentFaces.Add(i);
        }
        if(ink!=null && covered!=null)
        {
            FountainSpray(ink,covered,17,36,27);
            FountainSpray(ink,covered,36,40,43);
            FountainSpray(ink,covered,40,59,27);
        }
    }

    void FountainSpray(Func<int,int,uint> ink,Func<int,int,bool> covered,int left,int right,int end)
    {
        const int w=76,h=87;
        var spray=new bool[w*(end+1)];
        var rows=new (int First,int Last)[end+1];
        int start=-1,last=-1,runs=0;
        float previous=0;
        for(int y=7;y<=end;y++)
        {
            int firstX=right,lastX=left;
            float sum=0;
            int count=0;
            for(int x=left;x<right;x++)
            {
                if(!covered(x,y))continue;
                uint color=ink(x,y);
                // The short white-cyan highlight belongs only to the crown
                // of a falling stream. The same color can glint on the pool.
                if(!PublicScenery.FountainJet(color) && !(y<=12 && (color&0xffffff)==0xffffc7))continue;
                if(runs>0 && y>12 && MathF.Abs(x+.5f-previous)>3.5f)continue;
                spray[y*w+x]=true;
                firstX=Math.Min(firstX,x);
                lastX=x+1;
                sum+=x+.5f;
                count++;
            }
            if(count==0)continue;
            rows[y]=(firstX,lastX);
            if(start<0)start=y;
            last=y;
            previous=sum/count;
            runs++;
        }
        // Winter ice and detached highlights in the pool do not form a
        // falling run. A short painted gap within a stream stays open.
        if(runs<8 || start>13)return;
        bool Paint(int x,int y)=>(uint)x<w && y>=start && y<=last && spray[y*w+x];
        int firstFace=faces.Count;
        AppendPaintedVolume(w,h,Paint,(x,y,n)=>
        {
            var (a,b)=rows[Math.Min(y,last)];
            if(a==b && y>start)(a,b)=rows[y-1];
            float u=a==b?0:Math.Clamp((2f*x-a-b)/(b-a),-1,1);
            float t=Math.Clamp((y-start)/(float)(last-start+1),0,1);
            float height=46.5f-(46.5f-PublicScenery.FountainWater)*t*t;
            float thickness=.22f+(.29f+.035f*n)*MathF.Sqrt(Math.Max(0,1-u*u));
            return(Math.Min(h-y,height+thickness),Math.Max(0,height-thickness));
        },compact:true);
        // The same optically visible surfaces carry their transparency
        // through orbit without throwing stone-shaped shadows.
        (transparentFaces??=new()).UnionWith(Enumerable.Range(firstFace,faces.Count-firstFace));
    }

    void WoodsRuins(Design design)
    {
        if(design==Design.MapWoodsShrine)
        {
            Box(2,30,1,17,0,5);
            Box(5,27,3,16,5,12);
            Turn(16,10,10,7,16,(9,1),(15,.95f),(21,.8f),(28,.58f),(31,.33f));
            Turn(16,10,6,5,14,(27,.56f),(31,1),(36,.9f),(39,.50f));
            Box(11,21,2,7,16,23);
            return;
        }
        if(design==Design.MapWoodsFallenColumn)
        {
            const int sides=16;
            Vector3 End(int i,bool right)
            {
                float angle=i*MathF.Tau/sides;
                float x=right?47-(i%3)*.7f:1+(i%3)*.5f;
                return P(x,7+6*MathF.Cos(angle),5.5f+5.4f*MathF.Sin(angle));
            }
            for(int i=0;i<sides;i++)
            {
                var a=End(i,false);var b=End(i+1,false);
                var c=End(i+1,true);var d=End(i,true);
                Quad(a,b,c,d,(a+b)*.5f-P(0,7,5.5f));
                Tri(P(1,7,5.5f),a,b,-Vector3.UnitX);
                Tri(P(47,7,5.5f),d,c,Vector3.UnitX);
            }
            return;
        }
        bool broken=design==Design.MapWoodsBrokenColumn;
        Turn(8,6,7.5f,5.5f,12,(0,.76f),(2,1),(5,1),(7,.68f));
        Turn(8,6,5.5f,4.4f,12,(5,.81f),(8,1),(broken?31:21,.83f),
            (broken?34:23,1),(broken?36:25,.8f));
    }
}
