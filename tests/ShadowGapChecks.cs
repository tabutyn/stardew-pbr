using System.Numerics;

namespace StardewPBR;

internal static class ShadowGapChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var parts=new ShadowGaps(4);
        void Span(int column,float low,float high)
        {
            parts.Add(column,low,false);
            parts.Add(column,high,true);
        }

        Span(0,0,8);Span(0,5,12);Span(0,22,30);Span(0,29,36);
        Span(1,0,8);parts.Add(1,25,true);
        Span(2,0,10);Span(2,10,20);
        Span(3,0,5);Span(3,7,10);Span(3,24,31);
        var gaps=parts.Finish();
        check(gaps[0]==new ShadowGap(12,22) && !gaps[0].Contains(12) && gaps[0].Contains(17) &&
            !gaps[0].Contains(22),"layered shadows keep the air between overlapping closed parts");
        check(!gaps[1].Exists && !gaps[2].Exists && gaps[3]==new ShadowGap(10,24),
            "open meshes keep conservative shadows and no gap is added between touching parts");

        const int w=128,h=144;
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],new Sprite[]
        {
            new(Kind.Ground,0,0,w,h),
            new(Kind.Prop,48,42,48,75,Design:Design.Well)
        },Array.Empty<Vector2>()));
        int center=100*w+72,air=center+8,post=100*w+49;
        check(scene.Blocks(air,2,-1,false) && !scene.Blocks(air,29,-1,false) &&
            scene.Blocks(center,29,-1,false) && scene.Blocks(center,49,-1,false) && scene.Blocks(post,29,-1,false),
            "the well blocks light at the floor, rope, roof and posts and passes light beside the rope");
    }
}
