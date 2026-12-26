using System.Numerics;

namespace StardewPBR;

internal static class PlotChecks
{
    public static void Run(Action<bool,string> check)
    {
        const int width=96,height=96;
        const uint seedBed=0xff714625,plain=0xffb68552;
        var bare=new SoilPaint(width,height);
        var field=bare;
        var soil=Enumerable.Repeat(seedBed,256).ToArray();
        soil[4]=0;
        SoilPaint.Edit(ref field,bare,2,2,soil);
        var first=field;
        SoilPaint.Edit(ref field,bare,3,2,soil);
        check(!ReferenceEquals(field,bare) && ReferenceEquals(first,field) && bare.Sample(32,32,plain)==plain &&
            field.Sample(32,32,plain)==seedBed && field.Sample(63,47,plain)==seedBed,
            "adjacent plots share artwork and copy their tile table once per update");
        check(field.Sample(36,32,plain)==plain && field.Sample(-1,32,plain)==plain &&
            field.Sample(width,32,plain)==plain && field.Sample(45,height,plain)==plain,
            "transparent soil edges and points outside the captured area preserve the ground");
        check(SoilPaint.Over(0x80201000,0xff804020)==0xff603010 &&
            SoilPaint.Over(0x80201000,0)==0x80201000,
            "moisture and fertilizer composite in premultiplied order");
        var next=field;
        SoilPaint.Edit(ref next,field,2,2,soil);
        check(ReferenceEquals(next,field),"unchanged dirt art leaves a running survey valid");
        SoilPaint.Edit(ref next,field,2,2,null);
        check(next.Sample(32,32,plain)==plain && field.Sample(32,32,plain)==seedBed &&
            next.Sample(48,32,plain)==seedBed,"removing one plot restores just its underlying floor on the next survey");

        var scene=new Scene(new Frame(width,height,new byte[width*height*3],new int[width*height],
            new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<Vector2>()));
        var mesh=Survey.Prepare(scene);
        foreach(int yaw in new[]{0,55,134,227})
        {
            var camera=new Orbit(yaw,45);
            var lens=OrbitLens.FromGame(width,height,Vector2.Zero,new Vector3(48,48,0));
            Survey Render(SoilPaint? layer,uint[] pixels,bool normals=false)
            {
                var image=new Survey(width,height,camera,normals,pixels,null,lens,mesh){Soil=layer};
                image.Draw(scene);
                return image;
            }
            var a=new uint[width*height];
            var b=new uint[a.Length];
            var clean=Render(null,a);
            var tilled=Render(field,b);
            bool same=clean.Depth.SequenceEqual(tilled.Depth);
            int n=a.Where((c,i)=>c!=b[i]).Count();
            Render(null,a,true);
            Render(field,b,true);
            check(n>=465 && n<=552 && same && a.SequenceEqual(b),
                $"two soil tiles remain on the floor at yaw {yaw} with unchanged depth and normals");
        }
    }
}
