using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal const int PetBowlSize=32,PetBowlDepth=29;
    internal const float PetBowlWoodTop=1.45f,PetBowlHayTop=1.1f;
    internal const float PetBowlWaterZ=6,PetBowlStoneWaterZ=6.35f;

    internal static bool PetBowlModel(Design model)=>model is Design.Bowl or Design.WetBowl or
        Design.StoneBowl or Design.WetStoneBowl or Design.HayBowl or Design.WetHayBowl;
    internal static bool WetBowlModel(Design model)=>model is Design.WetBowl or Design.WetStoneBowl or Design.WetHayBowl;
    static bool StoneBowlModel(Design model)=>model is Design.StoneBowl or Design.WetStoneBowl;
    static bool HayBowlModel(Design model)=>model is Design.HayBowl or Design.WetHayBowl;

    internal static Design FilledBowl(Design model)=>model switch
    {
        Design.Bowl=>Design.WetBowl,Design.StoneBowl=>Design.WetStoneBowl,Design.HayBowl=>Design.WetHayBowl,_=>model
    };

    internal static int PetBowlLayer(string name,float u,float v,float width,float height)
    {
        if(name is not ("buildings/pet bowl" or "buildings/stone pet bowl" or "buildings/hay pet bowl") ||
            MathF.Abs(width-PetBowlSize)>.02f || MathF.Abs(height-PetBowlSize)>.02f)return -1;
        int season=(int)MathF.Round(v/PetBowlSize);
        int layer=(int)MathF.Round(u/PetBowlSize);
        return season is >=0 and <4 && layer is >=0 and <=2 &&
            MathF.Abs(v-season*PetBowlSize)<.02f && MathF.Abs(u-layer*PetBowlSize)<.02f?layer:-1;
    }

    void FarmPetBowl(Design model)
    {
        bool stone=StoneBowlModel(model),hay=HayBowlModel(model);
        float platform=stone?1.5f:hay?PetBowlHayTop:PetBowlWoodTop;
        if(stone)PetBowlStones();
        else if(hay)
            BowlSlab(platform,.012f,new(16,17),new(2.1f,6.7f),new(6,4.1f),new(10,4.15f),new(12,4),
                new(26,3.95f),new(30,5.45f),new(30.1f,23.9f),new(29.2f,24.8f),
                new(30,25.75f),new(30,27.15f),new(28.65f,29.55f),
                new(5.15f,29.65f),new(2.1f,27.75f),new(1.9f,16.85f),new(1.85f,11.4f));
        else
            BowlSlab(platform,0,new(16,17),new(3,4),new(12.9f,4),new(13.15f,5.6f),new(14.1f,3.95f),
                new(30,4),new(30,8.2f),new(30.15f,11.4f),new(31,13.65f),new(31,17.65f),new(30.6f,18.25f),new(29.9f,19.3f),
                new(28.3f,20.85f),new(27.35f,21.45f),new(29.15f,22.65f),new(30,23.75f),new(30,26.25f),
                new(31.1f,27.45f),new(31.03f,29.25f),new(1.15f,29.25f),
                new(1.3f,27.55f),new(3.7f,27.45f),new(3.2f,22.75f),new(.98f,21.8f),new(1.05f,19.35f),
                new(2.9f,16.8f),new(4.1f,14.65f),new(2.15f,14.4f),new(2.05f,11.65f),new(5.65f,11.4f),
                new(6,7.6f),new(3.1f,7.2f));
        PetBowlDish(platform,stone,WetBowlModel(model));
    }

    // Trace the rim of each top in the native camera. The timber front
    // stands nearly vertical, while the small stones taper at the toe.
    void BowlSlab(float height,float bevel,Vector2 center,params Vector2[] edge)
    {
        Vector3 At(Vector2 p,float z)=>P(p.X,PetBowlSize-p.Y-height,z);
        var top=edge.Select(p=>At(p,height)).ToArray();
        var foot=edge.Select(p=>At(Vector2.Lerp(p,center,bevel),0)).ToArray();
        for(int i=0;i<edge.Length;i++)
        {
            int j=(i+1)%edge.Length;
            var delta=top[j]-top[i];
            Quad(top[i],foot[i],foot[j],top[j],new(delta.Y,-delta.X,0));
        }

        // Concave plank ends leave open notches in the level top.
        // Triangulate the shared perimeter for both horizontal faces.
        var loop=Enumerable.Range(0,edge.Length).ToList();
        static float Side(Vector2 a,Vector2 b,Vector2 c)=>(b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X);
        void Cap(int a,int b,int c)
        {
            Tri(top[a],top[b],top[c],Vector3.UnitZ);
            Tri(foot[c],foot[b],foot[a],-Vector3.UnitZ);
        }
        while(loop.Count>3)
        {
            int ear=-1;
            for(int i=0;i<loop.Count;i++)
            {
                int a=loop[(i+loop.Count-1)%loop.Count],b=loop[i],c=loop[(i+1)%loop.Count];
                if(Side(edge[a],edge[b],edge[c])<=.0001f)continue;
                bool occupied=loop.Any(p=>p!=a && p!=b && p!=c &&
                    Side(edge[a],edge[b],edge[p])>.0001f && Side(edge[b],edge[c],edge[p])>.0001f &&
                    Side(edge[c],edge[a],edge[p])>.0001f);
                if(occupied)continue;
                Cap(a,b,c);
                ear=i;
                break;
            }
            if(ear<0)break;
            loop.RemoveAt(ear);
        }
        if(loop.Count==3)Cap(loop[0],loop[1],loop[2]);
    }

    void PetBowlStones()
    {
        const float bevel=.06f;
        // The two rear stones and the low cobble supporting the dish.
        BowlSlab(1.4f,bevel,new(7.7f,6),new(4.15f,5.15f),new(5.2f,4.25f),new(10.2f,4.15f),
            new(11.7f,5.3f),new(10.95f,6.8f),new(4.55f,7.25f));
        BowlSlab(1.5f,bevel,new(6.5f,9.45f),new(4.3f,7.8f),new(9.4f,7.65f),new(10.2f,8.8f),
            new(9.6f,10.55f),new(2.8f,10.65f),new(3.45f,8.9f));
        BowlSlab(1.5f,bevel,new(17.5f,7.6f),new(11.35f,6.25f),new(15.7f,3.3f),new(21.1f,2.8f),
            new(27.6f,4.1f),new(28.5f,6.4f),new(25.4f,8.9f),new(11.65f,8.65f));
        BowlSlab(1.35f,bevel,new(27.2f,12.4f),new(23.45f,10.75f),new(30,10.87f),new(31.1f,12.1f),
            new(30.92f,13.7f),new(24.1f,12.6f));
        BowlSlab(1.4f,bevel,new(28.25f,16),new(25.6f,15.1f),new(29.55f,14.65f),new(31.0f,14.95f),
            new(29.95f,16.27f),new(26.92f,16.55f));

        BowlSlab(1.3f,bevel,new(13,13.8f),new(10.95f,11.92f),new(14.9f,12.25f),new(16.85f,13.2f),
            new(16.58f,15.68f),new(8.35f,15.6f),new(9.12f,13.65f));
        BowlSlab(1.2f,bevel,new(19,13.25f),new(17.85f,11.95f),new(21.1f,12.1f),new(22.2f,12.85f),
            new(20.6f,13.55f),new(17.2f,13.75f));
        BowlSlab(1.45f,bevel,new(7,17.1f),new(5.75f,16.18f),new(8.8f,16.25f),new(9,17.5f),new(5,18.1f));
        BowlSlab(1.6f,bevel,new(21,17.65f),new(16.75f,16.05f),new(22.85f,15.85f),new(24.6f,16.75f),
            new(24.45f,18.45f),new(17.5f,18.45f));
        BowlSlab(1.45f,bevel,new(12,19.5f),new(9.2f,18.1f),new(14.85f,18),new(16.25f,19.65f),
            new(15.55f,20.75f),new(9.45f,20.75f));

        BowlSlab(1.5f,bevel,new(5.5f,22.35f),new(2.6f,20.25f),new(8.3f,20.55f),new(9.4f,22.15f),
            new(8,23.45f),new(2.25f,23.3f),new(2,21.95f));
        BowlSlab(1.3f,bevel,new(5.7f,25.3f),new(3.8f,24.2f),new(7.7f,24.1f),new(7.7f,25.75f),new(3.25f,26.2f));
        BowlSlab(1.55f,bevel,new(12.1f,26),new(9.1f,24.45f),new(14.5f,24.1f),new(16.05f,25.65f),
            new(15.75f,27.8f),new(8.35f,27.6f));
        BowlSlab(1.75f,bevel,new(20.35f,24.4f),new(17.8f,22.15f),new(22.45f,22.15f),new(23.85f,24.1f),
            new(22.65f,25.45f),new(17.25f,25.55f));
        BowlSlab(1.35f,bevel,new(19.25f,27),new(17.55f,26.02f),new(20.5f,25.8f),new(21.6f,27.4f),new(18.05f,28.3f));
        BowlSlab(1.7f,bevel,new(27.6f,22.2f),new(24.95f,20.62f),new(30.8f,20.12f),new(31.9f,21.2f),
            new(31.3f,22.27f),new(25.3f,22.65f));
        BowlSlab(1.55f,bevel,new(27.5f,26.25f),new(24.5f,25.05f),new(27.95f,24.3f),new(31.35f,24.9f),
            new(31.22f,26.25f),new(30.3f,27.38f),new(24.6f,27.22f));
    }

    void PetBowlDish(float baseZ,bool stone,bool watered)
    {
        // The fill patch is independently painted by the game in columns
        // 20–27. Put it on one horizontal section of the same real bowl.
        float wetZ=stone?PetBowlStoneWaterZ:PetBowlWaterZ;
        float lipZ=stone?7.55f:7,bedZ=baseZ+1.15f;
        float centerD=stone?21.1f:21;
        Vector2[] rim={
            new(20.08f,4.1f),new(21.08f,3.1f),new(24,3.03f),new(26.92f,3.1f),
            new(27.92f,4.1f),new(27.92f,5.9f),new(26.92f,6.9f),new(24,6.97f),
            new(21.08f,6.9f),new(20.08f,5.9f)
        };
        if(stone)
            for(int i=0;i<rim.Length;i++)
                if(rim[i].Y<=4.1f)rim[i].Y-=1;
        Vector2[] upper={
            new(18.03f,3.99f),new(21.05f,1.13f),new(24,1.03f),new(26.95f,1.13f),
            new(29.97f,3.99f),new(29.97f,7.12f),new(27.25f,8.1f),new(24,8.2f),
            new(20.75f,8.1f),new(18.03f,7.12f)
        };
        Vector2[] lower={
            new(18.9f,7.15f),new(21.2f,7.08f),new(24,7.02f),new(26.8f,7.08f),
            new(29.1f,7.15f),new(29,10.0f),new(26.9f,12.92f),new(24,13),
            new(21.1f,12.92f),new(19,10.0f)
        };
        var lip=new Vector3[rim.Length];
        var belly=new Vector3[rim.Length];
        var foot=new Vector3[rim.Length];
        var inside=new Vector3[rim.Length];
        var water=new Vector3[rim.Length];
        var bed=new Vector3[rim.Length];
        Vector3 At(Vector2 p,float z)=>P(p.X,PetBowlSize-p.Y-z,z);
        var surfaceCenter=new Vector2(24,stone?4.5f:5);
        for(int i=0;i<rim.Length;i++)
        {
            var p=rim[i];
            var a=upper[i];
            if(stone && i<5)a.Y-=1;
            lip[i]=At(a,lipZ);
            foot[i]=At(lower[i],baseZ);
            var waist=Vector2.Lerp(a,lower[i],.6f) with {X=24+(a.X-24)*.985f};
            belly[i]=At(waist,baseZ+(lipZ-baseZ)*.4f);
            inside[i]=At(surfaceCenter+(p-surfaceCenter)*1.14f,lipZ);
            water[i]=At(p,wetZ);
            bed[i]=Vector3.Lerp(P(24,centerD,wetZ),water[i],.7f) with {Z=bedZ};
        }
        var center=P(24,centerD,baseZ);
        const int segments=3;
        for(int i=0;i<rim.Length*segments;i++)
        {
            int span=i/segments,next=(span+1)%rim.Length;
            float u=i%segments/(float)segments,v=u+1f/segments;
            var l=BowlCurve(lip,span,u);var m=BowlCurve(lip,span,v);
            var side=(l+m)*.5f-center;side.Z=0;
            var a=BowlCurve(foot,span,u);var b=BowlCurve(foot,span,v);
            var c=BowlCurve(belly,span,u);var d=BowlCurve(belly,span,v);
            var p=BowlCurve(inside,span,u);var q=BowlCurve(inside,span,v);
            var f=Vector3.Lerp(water[span],water[next],u);
            var g=Vector3.Lerp(water[span],water[next],v);
            var h=BowlCurve(bed,span,u);var k=BowlCurve(bed,span,v);
            Tri(center,b,a,-Vector3.UnitZ);
            Quad(a,b,d,c,side);
            Quad(c,d,m,l,side);
            Quad(l,m,q,p,Vector3.UnitZ);
            Quad(p,q,g,f,-side+Vector3.UnitZ);
            Quad(f,g,k,h,-side+Vector3.UnitZ);
            Tri(center with {Z=bedZ},h,k,Vector3.UnitZ);
        }
        if(!watered)return;
        transparentFaces??=new();
        for(int i=0;i<rim.Length;i++)
        {
            transparentFaces.Add(faces.Count);
            Tri(center with {Z=wetZ},water[i],water[(i+1)%rim.Length],Vector3.UnitZ);
        }
    }

    // Round the ceramic between the measured rim and footing points.
    // Keep the horizontal water boundary on its separately traced edge.
    static Vector3 BowlCurve(Vector3[] ring,int span,float t)
    {
        var a=ring[(span+ring.Length-1)%ring.Length];
        var b=ring[span];var c=ring[(span+1)%ring.Length];var d=ring[(span+2)%ring.Length];
        var point=b+.5f*t*(c-a+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a)));
        // The stone rim touches the top of the sprite. Keep the curve
        // below that line so the fit never rescales the water level.
        return point with {Y=Math.Max(point.Y,point.Z-PetBowlSize)};
    }
}

internal sealed class PetBowlPaint
{
    const int Size=Builder.PetBowlSize;
    readonly uint[] plate=new uint[Size*Size];
    readonly uint[] dish=new uint[Size*Size];
    readonly uint[] water=new uint[Size*Size];

    internal PetBowlPaint(Func<int,int,uint> source)
    {
        for(int y=0;y<Size;y++)
        {
            for(int x=0;x<Size;x++)
            {
                int i=y*Size+x;
                uint pad=source(x,y);
                dish[i]=source(x+Size,y);
                water[i]=source(x+2*Size,y);
                if(pad>>24==255 && dish[i]==0)plate[i]=pad;
            }
            // Under the dish, continue the native material in its own
            // course. The wood, hay, and paving keep their own colors.
            int nearest=-1;
            for(int x=0;x<Size;x++)
            {
                int i=y*Size+x;
                if(plate[i]!=0){nearest=x;continue;}
                int next=x+1;
                while(next<Size && plate[y*Size+next]==0)next++;
                if(next<Size && (nearest<0 || next-x<x-nearest))plate[i]=plate[y*Size+next];
                else if(nearest>=0)plate[i]=plate[y*Size+nearest];
            }
        }
        for(int y=0;y<Size;y++)
        {
            if(plate[y*Size]!=0)continue;
            int row=y;
            for(int gap=1;gap<Size;gap++)
            {
                if(y-gap>=0 && plate[(y-gap)*Size]!=0){row=y-gap;break;}
                if(y+gap<Size && plate[(y+gap)*Size]!=0){row=y+gap;break;}
            }
            Array.Copy(plate,row*Size,plate,y*Size,Size);
        }
    }

    internal uint Sample(Design model,Vector3 point,Vector3 normal)
    {
        bool stone=model is Design.StoneBowl or Design.WetStoneBowl;
        float wetZ=stone?Builder.PetBowlStoneWaterZ:Builder.PetBowlWaterZ;
        float lipZ=stone?7.55f:7;
        float platform=stone?1.75f:model is Design.HayBowl or Design.WetHayBowl?
            Builder.PetBowlHayTop:Builder.PetBowlWoodTop;
        int x=Math.Clamp((int)MathF.Floor(point.X),0,Size-1);
        int y=Math.Clamp((int)MathF.Floor(Size+point.Y-point.Z),0,Size-1);
        int i=y*Size+x;
        if(normal.Z>.99f && MathF.Abs(point.Z-wetZ)<.01f && Builder.WetBowlModel(model))
            return water[i]!=0?water[i]:water[4*Size+24];
        if(point.Z<=platform+.015f)return plate[i];

        // A rotated view can see the exterior below the lip or the part
        // of the inside wall hidden behind it. Neither uses water ink.
        float d=stone?21.1f:21;
        var radial=new Vector2(point.X-24,point.Y+d);
        bool inside=Vector2.Dot(radial,new Vector2(normal.X,normal.Y))<-.15f;
        if(point.Z<lipZ-.02f && (inside || normal.Z>.99f))return dish[4*Size+24];
        if(normal.Y>.12f && dish[i]!=0)return dish[i];
        if(point.Z>=lipZ-.02f && normal.Z>.9f)return dish[7*Size+24];
        int v=Math.Clamp((int)(14-point.Z),8,12);
        return dish[v*Size+(x<24?22:25)];
    }
}
