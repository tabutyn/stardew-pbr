using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// Infer a relief in front of each tree panel. Distance to transparent
// pixels describes broad volumes. Filtered paint supplies smaller lobes,
// branches and bark without borrowing colours from the ground.
internal static class TreeRelief
{
    internal enum OrchardPiece { Other, Crown, Trunk, Litter }

    internal static OrchardPiece Orchard(int x,int y,int width,int height)
    {
        if(width!=48 || y<0)return OrchardPiece.Other;
        int row=y%80;
        bool mature=x is >=192 and <=336 && (x-192)%48==0;
        return (mature,row,height) switch {
            (true,0,64)=>OrchardPiece.Crown,
            (true,64,16)=>OrchardPiece.Litter,
            _ when x==384 && row==48 && height==32=>OrchardPiece.Trunk,
            _=>OrchardPiece.Other
        };
    }

    public static bool IsTree(Kind k)=>k is Kind.Tree or Kind.Canopy or Kind.Seedling or Kind.FruitTree;

    public static void Apply(Scene scene,float[] luma)
    {
        var f=scene.Frame;
        for(int id=0;id<f.Sprites.Length;id++)
        {
            var s=f.Sprites[id];
            if(!IsTree(s.Kind)||s.Width<2||s.Height<2)continue;
            int stride=s.Width+2,n=stride*(s.Height+2);
            int left=Math.Max(1,1-s.X),right=Math.Min(s.Width,f.Width-s.X);
            int top=Math.Max(1,1-s.Y),bottom=Math.Min(s.Height,f.Height-s.Y);
            var distance=new float[n];
            var paint=new float[n];
            int Index(int x,int y)=>(s.Y+y-1)*f.Width+s.X+x-1;
            for(int y=top;y<=bottom;y++)
            for(int x=left;x<=right;x++)
            {
                int i=Index(x,y),j=y*stride+x;
                if(f.Owner[i]!=id)continue;
                distance[j]=1000;
                paint[j]=luma[i];
            }
            for(int pass=0;pass<2;pass++)
            {
                int d=pass==0?-1:1;
                for(int k=stride+1;k<n-stride-1;k++)
                {
                    int j=pass==0?k:n-1-k;
                    if(distance[j]==0)continue;
                    int row=j+d*stride;
                    distance[j]=Min(distance[j],Min(1+Min(distance[j+d],distance[row]),
                        1.4142f+Min(distance[row-1],distance[row+1])));
                }
            }
            var volume=new float[n];
            var smooth=new float[n];
            float radius=Math.Clamp(s.Width*.35f,2,26);
            for(int j=0;j<n;j++)
            {
                float depth=Min(radius,distance[j]);
                volume[j]=Sqrt(depth*(2*radius-depth));
            }
            // A masked binomial filter keeps the painted edges crisp. The
            // broader second scale gives neighbouring leaves a shared slope.
            void Blur(float[] src,float[] dest,int step)
            {
                for(int y=1;y<=s.Height;y++)
                for(int x=1;x<=s.Width;x++)
                {
                    int j=y*stride+x;
                    if(distance[j]==0)continue;
                    float sum=0,total=0;
                    for(int v=-step;v<=step;v+=step)
                    for(int u=-step;u<=step;u+=step)
                    {
                        if(x+u<1||y+v<1||x+u>s.Width||y+v>s.Height)continue;
                        int q=j+u+v*stride;
                        if(distance[q]==0)continue;
                        float weight=(u==0?2:1)*(v==0?2:1);
                        sum+=src[q]*weight;total+=weight;
                    }
                    dest[j]=sum/total;
                }
            }
            var coarse=new float[n];
            Blur(paint,smooth,1);
            Blur(smooth,coarse,2);
            for(int j=0;j<n;j++)
                if(distance[j]>0)paint[j]=1.5f*paint[j]+5.5f*smooth[j]+7*coarse[j];
            Blur(volume,smooth,1);
            for(int y=top;y<=bottom;y++)
            for(int x=left;x<=right;x++)
            {
                int j=y*stride+x;
                if(distance[j]==0)continue;
                float Relief(int k)=>distance[k]==0?paint[j]:paint[k]+smooth[k]*.72f;
                float dx=(Relief(j-1)-Relief(j+1))*.5f;
                float dz=(Relief(j+stride)-Relief(j-stride))*.5f;
                int pixel=Index(x,y);
                if(scene.Proxies[id].Mesh==null)
                {
                    scene.Normal[pixel]=Vector3.Normalize(new(dx,1,dz));
                    continue;
                }

                float trunk=s.Kind is Kind.Tree or Kind.FruitTree
                    ?Math.Clamp((y-s.Height+34)/12f,0,1):0;
                var normal=scene.SurfaceNormal[pixel];
                if(trunk>0)
                {
                    var blended=normal*2;
                    for(int u=-2;u<=2;u++)
                    {
                        if(u==0 || x+u<left || x+u>right || distance[j+u]==0)continue;
                        blended+=scene.SurfaceNormal[pixel+u]*(3-Math.Abs(u))*.5f;
                    }
                    if(blended.LengthSquared()>.01f)
                        normal=Vector3.Lerp(normal,Vector3.Normalize(blended),trunk*.7f);
                }
                float relief=.55f-.32f*trunk;
                scene.Normal[pixel]=Vector3.Normalize(normal+new Vector3(dx*relief,0,dz*relief));
            }
        }
    }
}
