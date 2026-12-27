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
        check(!gaps[1].Exists && !gaps[2].Exists,
            "open meshes keep conservative shadows and no gap is added between touching parts");
        var two=gaps[3];
        check(two.Count==2 && two.At(0)==new ShadowGap(5,7) && two.At(1)==new ShadowGap(10,24) &&
            two.Contains(6) && two.Contains(11) && !two.Find(6,11).Exists &&
            two.Lift(4).Contains(10) && two.Lift(4).Contains(15),
            "separate window openings keep both clear spans and the solid rail between them");

        const int w=128,h=144;
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],new Sprite[]
        {
            new(Kind.Ground,0,0,w,h),
            new(Kind.Prop,48,42,48,75,Design:Design.Well)
        },Array.Empty<Vector2>()));
        int center=103*w+72,air=center+8,post=103*w+49;
        check(scene.Blocks(air,.5f,-1,false) && !scene.Blocks(air,2,-1,false) && !scene.Blocks(air,29,-1,false) &&
            scene.Blocks(center,29,-1,false) && scene.Blocks(center,49,-1,false) && scene.Blocks(post,29,-1,false),
            "the well blocks light at the floor, rope, roof and posts and passes light beside the rope");

        var well=PropShape.FromArt(new Cutout(24,75,48,75),Design.Well,scene.Proxies[1].Mesh!);
        var ray=new Vector3(.2f,0,0);
        check(!well.Blocks(new(32.2f,-13.5f,29),ray) && well.Blocks(new(32.2f,-13.5f,.5f),ray) &&
            well.Blocks(new(24.2f,-13.5f,29),ray),
            "a live prop resolves the same well rim, gap and rope as the static mesh");

        var faces=new List<Facet>();
        foreach(var (z,direction) in new[]{(0f,-1f),(2f,1f),(6f,-1f),(8f,1f)})
        {
            var a=new Vector3(1,1,z);var b=new Vector3(2,1,z);
            var c=new Vector3(2,2,z);var d=new Vector3(1,2,z);
            faces.Add(new(a,b,c,direction*Vector3.UnitZ));
            faces.Add(new(a,c,d,direction*Vector3.UnitZ));
        }
        var mesh=new Structure(faces.ToArray(),4,12,2,true,3,separateShadowParts:true);
        var shape=PropShape.FromArt(new Cutout(2,12,4,12),Design.None,mesh);
        check(shape.RearDepth==2 && shape.ForwardDepth==3 &&
            shape.Blocks(new(1.1f,1.5f,1),ray) && !shape.Blocks(new(1.1f,1.5f,4),ray) &&
            shape.Blocks(new(1.1f,1.5f,7),ray),
            "live rays use the real forward footprint and keep the space between stacked mesh parts");
        const int tx=40,ty=44;
        var paint=new int[w*h];
        for(int y=ty;y<ty+14;y++)
        for(int x=tx;x<tx+16;x++)paint[y*w+x]=1;
        var samples=new Scene(new Frame(w,h,new byte[w*h*3],paint,new Sprite[]
        {
            new(Kind.Ground,0,0,w,h),
            new(Kind.Prop,tx,ty,16,14,Design:Design.QualitySprinkler)
        },Array.Empty<Vector2>()));
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new Vector3(w/2,h/2,0));
        var painted=new Survey(w,h,new(0,45),false,new uint[w*h],lens:lens);
        var plain=new Survey(w,h,new(0,45),false,new uint[w*h],lens:lens,paint:false);
        painted.Draw(samples);
        plain.Draw(samples);
        var fitted=samples.Proxies[1].Mesh!;
        var solid=new Structure(fitted.WorldFaces,16,14,fitted.RearDepth,forwardDepth:fitted.ForwardDepth);
        bool same=true,stencil=false;
        for(int y=0;y<14;y++)
        for(int x=0;x<16;x++)
        {
            float z=solid.Hit(x,y,out float body,out _)?body:0;
            same&=plain.SurfaceAt(tx+x,ty+y) is { } hit && MathF.Abs(hit.Z-z)<.001f;
            stencil|=painted.SurfaceAt(tx+x,ty+y) is { } art && MathF.Abs(art.Z-z)>.001f;
        }
        check(same && stencil,"unpainted game-angle orbit reveals the actual caster instead of the sprite stencil");
        var mask=new float[w*h];
        shape.Project(mask,w,h,20,30,1,0,0);
        check(mask[33*w+22]>0 && mask[33*w+25]==0 && mask[33*w+28]>0 && mask[30*w+22]==0,
            "projected mesh shadows keep the same forward columns and open gaps");
    }
}
