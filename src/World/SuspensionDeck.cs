using System.Numerics;

namespace StardewPBR;

// The native collision rectangle locates the walkable boards. The upper
// draw pass also paints the two rope rails and the ends of their posts.
internal readonly record struct SuspensionSpan(int Left,int Top,int Width,int Depth)
{
    internal const int RailRows=32;
    internal int Right=>Left+Width;
    internal int Bottom=>Top+Depth;
    internal int ArtTop=>Top-RailRows;
    internal int ArtHeight=>Depth+RailRows;

    internal bool ContainsFoot(int x,int y)=>x>=Left && x<Right && y>Top && y<=Bottom;

    internal bool Matches(string asset,float x,float y,float width,float height,float u,float v)
    {
        if(asset!="loosesprites/suspensionbridge" || x<Left-.5f || x+width>Right+.5f)return false;
        return Math.Abs(x-Left)<.5f && Math.Abs(y-ArtTop)<1 && width==Width && height==RailRows && u==0 && v==0 ||
            Math.Abs(y-Top)<5 && width==16 && height==Depth && v==RailRows && Math.Abs(x-Left-u)<.5f;
    }
}

internal readonly record struct SuspensionGrade(SuspensionSpan Span,float West,float East)
{
    internal const float BoardTop=3;
    internal float Foundation=>Math.Min(West,East)-BoardTop;
    internal float Deck(float x)
    {
        float u=Math.Clamp((x-Span.Left)/Span.Width,0,1);
        return West+(East-West)*u;
    }

    // A projected point stays in place when its world Y and Z move by
    // the same amount. Apply the same grade to the poles and the boards.
    internal Structure Fit(Structure geometry)
    {
        if(West==East)return geometry;
        float offset=West-Math.Min(West,East),slope=(East-West)/Span.Width;
        Vector3 Lift(Vector3 p)
        {
            float delta=offset+slope*p.X;
            return new(p.X,p.Y+delta,p.Z+delta);
        }
        var triangles=Array.ConvertAll(geometry.Faces,f=>{
            var n=Vector3.Normalize(new Vector3(f.Normal.X-slope*(f.Normal.Y+f.Normal.Z),f.Normal.Y,f.Normal.Z));
            return new Facet(Lift(f.A),Lift(f.B),Lift(f.C),n,f.CastsShadow);
        });
        return new Structure(triangles,geometry.Width,geometry.Height,geometry.RearDepth,true,
            geometry.ForwardDepth+(int)MathF.Ceiling(Math.Abs(East-West)));
    }
}

internal sealed partial class Builder
{
    int SuspensionBridge()
    {
        Box(0,14,0,16,.7f,3);Box(82,96,0,16,.7f,3);
        for(int x=13;x<83;x+=8)Box(x,x+6,0,16,1,3);
        Box(10,86,1,3,.7f,2);Box(10,86,13,15,.7f,2);
        foreach(int depth in new[]{2,15})
        {
            float End(float x)
            {
                float u=(x-48)/48;
                return (depth>8?25:18)+6*u*u;
            }
            foreach(int x in new[]{2,9,87,94})
                Box(x-1.5f,x+1.5f,depth-1,depth+1,1,End(x)+1);
            for(int x=2;x<94;x+=4)
            {
                float r=Math.Min(x+4,94);
                var a=P(x,depth-1,End(x));var b=P(r,depth-1,End(r));
                var c=P(r,depth+1,End(r));var d=P(x,depth+1,End(x));
                var lower=Vector3.UnitZ*1.7f;
                Quad(a,b,c,d,Vector3.UnitZ);
                Quad(a-lower,b-lower,c-lower,d-lower,-Vector3.UnitZ);
                Quad(a,b,b-lower,a-lower,Vector3.UnitY);
                Quad(c,d,d-lower,c-lower,-Vector3.UnitY);
            }
            for(int x=22;x<=75;x+=13)
                Box(x,x+1.4f,depth-.7f,depth+.7f,3,End(x));
        }
        return 16;
    }
}
