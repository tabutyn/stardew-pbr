using System.Numerics;
using StardewPBR;

internal static class ApertureTests
{
    // Trace one pixel through the same projected triangles as the GPU,
    // including the depth test and the newly revealed sides of a sprite.
    static (float depth,Vector2 uv,uint tint) Hit(ApertureMap map, int camera, Vector2 pixel)
    {
        Vector2 slope=CameraFocus.Slope(camera);
        Vector2 Project(Vector3 p)=>new Vector2(p.X,p.Y)+slope*p.Z;
        static float Cross(Vector2 a,Vector2 b)=>a.X*b.Y-a.Y*b.X;
        (float depth,Vector2 uv,uint tint) result=(float.NegativeInfinity,default,0);
        void Triangle(LensVertex a,LensVertex b,LensVertex c)
        {
            var p=Project(a.Position);
            var ab=Project(b.Position)-p;
            var ac=Project(c.Position)-p;
            float area=Cross(ab,ac);
            if(Math.Abs(area)<.00001f)return;
            float u=Cross(pixel-p,ac)/area,v=Cross(ab,pixel-p)/area;
            if(u<-.00001f || v<-.00001f || u+v>1.00001f)return;
            float depth=a.Position.Z+(b.Position.Z-a.Position.Z)*u+(c.Position.Z-a.Position.Z)*v;
            if(depth>result.depth)result=(depth,a.UV+(b.UV-a.UV)*u+(c.UV-a.UV)*v,a.Tint);
        }
        var data=map.Vertices;
        for(int i=0;i<map.Count;i+=4)
        {
            Triangle(data[i],data[i+1],data[i+2]);
            Triangle(data[i+2],data[i+1],data[i+3]);
        }
        return result;
    }

    internal static float Front(ApertureMap map,int x,int y)=>Hit(map,4,new(x+.5f,y+.5f)).depth;

    public static void Run(Action<bool,string> check)
    {
        var cameras=Enumerable.Range(0,CameraFocus.Views).ToArray();
        var slopes=cameras.Select(CameraFocus.Slope).ToArray();
        check(slopes.Length==9 && slopes.Distinct().Count()==9 && slopes[4]==Vector2.Zero,
            "one central view and eight different orthographic projections");
        check(cameras.All(i=>slopes[i]==-slopes[8-i]),"opposite cameras cancel translation");
        float Degrees(float slope)=>MathF.Atan(slope)*180/MathF.PI;
        check(cameras.All(i=>Math.Abs(Degrees(slopes[i].X*MathF.Sqrt(2))-(i%3-1))<.00001f &&
            Math.Abs(Degrees(slopes[i].Y)-(i/3-1))<.00001f),
            "one degree between neighbours along both lens axes after correcting the 45 degree art scale");
        var subject = new Vector3(16,16.5f,0);
        check(CameraFocus.Depth(subject)==CameraFocus.Depth(subject+new Vector3(19,-12,12)),
            "an entire plane through the farmer remains registered regardless of lateral distance");
        check(CameraFocus.Coverage(0)==0 && CameraFocus.Coverage(1)>0 &&
            CameraFocus.Coverage(64)==CameraFocus.Coverage(-64) && CameraFocus.Coverage(160)==uint.MaxValue,
            "subpixel shifts blend continuously and preserve the full resolution centre");

        const int w=32,h=32;
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()));
        var view=new FocusView(0,0,subject);
        var map=new ApertureMap(w*4,h*4);
        var empty=Array.Empty<Cutout>();
        for(int y=9;y<23;y++) for(int x=8;x<16;x++) scene.Height[y*w+x]=32;
        scene.Height[16*w+28]=-8;
        map.Update(scene,empty,view);
        check(Front(map,16,64)==0 && Front(map,44,64)==256 && Front(map,114,64)==-64,
            "floor, raised terrain and lake use signed surface depth on the same row");
        check(Front(map,16,40)<0 && Front(map,16,80)>0,"near and far surfaces shift in opposite directions");
        check(map.Count<4*w*h/2,"the flat stretches share geometry across pixels");
        check(!map.Update(scene,empty,view),"stationary projection geometry stays on the GPU");
        bool Foreground(int i,int x,int y)
        {
            var hit=Hit(map,i,new(x+.5f,y+.5f));
            return hit.uv.X>=.25f && hit.uv.X<.5f && hit.uv.Y>=9f/h && hit.uv.Y<23f/h;
        }
        check(cameras.Count(i=>Foreground(i,65,65))==3 && cameras.Count(i=>Foreground(i,62,65))==6,
            "an out-of-focus silhouette spreads across both sides of an in-focus background edge");
        check(cameras.Count(i=>Foreground(i,48,93))==3 && cameras.Count(i=>Foreground(i,48,90))==6,
            "vertical projections spread the lower edge across the background");
        check(Hit(map,5,new(65.5f,65.5f)).depth>240 && Hit(map,3,new(62.5f,65.5f)).uv.X>.5f,
            "the nearer surface wins overlaps and revealed gaps borrow the far colour");
        check(cameras.All(i=>Foreground(i,46,58) && !Foreground(i,14,62)),
            "the interior of a solid object and distant background do not leak into one another");
        check(cameras.All(i=>new[]{0,31,32,63,64,127}.All(x=>new[]{0,35,36,91,92,127}.All(y=>
            float.IsFinite(Hit(map,i,new(x+.5f,y+.5f)).depth)))),
            "the eight displaced views cover screen corners and silhouette joins");

        var actor=new Cutout(21,26,6,24,dx:2,dy:-1){IsFarmer=true};
        actor.Paint(20,13);
        var actors=new[]{actor};
        map.Update(scene,actors,view with {Farmer=actor});
        check(Front(map,81,52)!=0 && Front(map,82,51)==0 && Front(map,85,54)==0 &&
            Front(map,86,52)!=0 && Front(map,83,55)!=0,
            "the farmer convergence plane follows subpixel animation without a sharpened border");
        check(cameras.All(i=>Hit(map,i,new(83.5f,52.5f)).tint==0),
            "all nine views agree inside the current farmer silhouette");
        map.Update(scene,empty,view);
        check(Front(map,82,51)<0,"moving away leaves no old focus patch");
        var animal=new Cutout(20,25,24,24);
        animal.Paint(20,13);animal.Paint(14,13);
        map.Update(scene,new[]{animal},view);
        check(Front(map,81,52)>0 && Front(map,82,52)==Front(map,81,52) &&
            Front(map,57,52)==244,"animals contribute their current depth only above visible terrain");
        var odd=new ApertureMap(125,119);
        odd.Update(scene,empty,view with {X=-3,Y=5});
        check(Front(odd,0,59)==0 && Front(odd,35,59)==256 && Front(odd,34,59)==0,
            "odd crops and a negative viewport keep texture and depth aligned");
        check(map.Range>=256 && CameraFocus.Depth(view.Subject+new Vector3(0,0,1))>CameraFocus.Depth(view.Subject),
            "the depth buffer spans the entire visible scene around the farmer");
    }
}
