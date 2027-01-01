using System.Numerics;
using StardewPBR;

internal static class ApertureTests
{
    // Trace one pixel through the same projected triangles as the GPU,
    // including the depth test and the newly revealed sides of a sprite.
    static (float depth,Vector2 uv,uint tint) Hit(ApertureMap map, int camera, Vector2 pixel, Reconstruction calibration=default)
    {
        Vector2 slope=camera<0 ? Vector2.Zero : CameraFocus.Slope(camera,calibration:calibration);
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

    internal static float Front(ApertureMap map,int x,int y)=>Hit(map,-1,new(x+.5f,y+.5f)).depth;

    public static void Run(Action<bool,string> check)
    {
        var lens=new FocusDistance();
        check(lens.Approach(120,0)==120 && lens.Approach(1000,1d/60)>120 &&
            lens.Approach(1000,1d/60)<1000 && lens.Target==1000,
            "the lens approaches a new target from its current distance instead of jumping to it");
        float before=lens.Approach(1000,2d/60);
        check(lens.Approach(300,2d/60)==before && lens.Target==300,
            "a second aperture pass in the same frame can update the target without advancing twice");
        var fast=new FocusDistance();
        var slow=new FocusDistance();
        fast.Approach(0,0);slow.Approach(0,0);
        float fastValue=0,slowValue=0;
        for(int i=1;i<=60;i++)fastValue=fast.Approach(500,i/120d);
        for(int i=1;i<=15;i++)slowValue=slow.Approach(500,i/30d);
        check(Math.Abs(fastValue-slowValue)<.001f && fastValue<500 && fastValue>450,
            "the focus pull follows elapsed time at different frame rates");
        float reversed=fast.Approach(100,.51);
        for(int i=52;i<=250;i++)fast.Approach(100,i/100d);
        check(reversed<fastValue && reversed>100 && fast.Approach(100,2.51)==100,
            "the lens reverses smoothly when the target moves and settles to allow mesh reuse");

        var cameras=Enumerable.Range(0,CameraFocus.Views).ToArray();
        var slopes=cameras.Select(i=>CameraFocus.Slope(i)).ToArray();
        var grid=cameras.Select(i=>CameraFocus.Slope(i,true)).ToArray();
        Vector2 Lens(Vector2 p)=>new(p.X*MathF.Sqrt(2),p.Y);
        float Degrees(float slope)=>MathF.Atan(slope)*180/MathF.PI;
        check(slopes.Length==16 && slopes.Distinct().Count()==16 && !slopes.Contains(Vector2.Zero),
            "sixteen distinct ring projections with no extra centre tap");
        check(slopes.All(p=>Math.Abs(Degrees(Lens(p).Length())-.35f)<.00001f),
            "all views sit on the narrower 0.35 degree circle before the art stretch");
        check(cameras.All(i=>Vector2.Distance(slopes[i],-slopes[(i+8)%16])<.000001f),
            "opposite cameras cancel translation");
        check(cameras.All(i=>{
            var a=Vector2.Normalize(Lens(slopes[i]));
            var b=Vector2.Normalize(Lens(slopes[(i+1)%16]));
            return MathF.Abs(Vector2.Dot(a,b)-MathF.Cos(MathF.Tau/16))<.00001f;
        }),"adjacent directions stay 22.5 degrees apart around the lens");
        check(slopes.Select(p=>MathF.Round(p.X,6)).Distinct().Count()==16 &&
              slopes.Select(p=>MathF.Round(p.Y,6)).Distinct().Count()==16,
              "horizontal and vertical edges each see sixteen independent offsets");
        check(grid.Distinct().Count()==16 && grid.Select(p=>p.X).Distinct().Count()==4 &&
              grid.Select(p=>p.Y).Distinct().Count()==4 &&
              Math.Abs(grid.Average(p=>Lens(p).LengthSquared())-slopes.Average(p=>Lens(p).LengthSquared()))<1e-9,
              "comparison grid has four rows and four columns at the same RMS radius");
        var subject = new Vector3(16,16.5f,0);
        check(CameraFocus.Depth(subject)==CameraFocus.Depth(subject+new Vector3(19,-12,12)),
            "an entire plane through the cursor remains registered regardless of lateral distance");
        check(CameraFocus.Coverage(0)==0 && CameraFocus.Coverage(1)>0 &&
            CameraFocus.Coverage(64)==CameraFocus.Coverage(-64) && CameraFocus.Coverage(300)<uint.MaxValue && CameraFocus.Coverage(328)==uint.MaxValue,
            "subpixel shifts blend continuously and preserve the full resolution centre");

        bool bounded=true;
        float slope=cameras.Max(i=>Math.Max(CameraFocus.Slope(i).Length(),CameraFocus.Slope(i,true).Length()));
        for(int i=-360;i<=360;i++)
        for(int delta=-32;delta<=32;delta++)
        {
            float d=i+delta;
            if(!CameraFocus.SameRun(i,d))continue;
            bounded&=i*d>0 && Math.Abs(delta)*slope<.25f &&
                Math.Abs((int)(CameraFocus.Coverage(i)&255)-(int)(CameraFocus.Coverage(d)&255))<=14;
        }
        check(bounded && CameraFocus.SameRun(330,351) && !CameraFocus.SameRun(3,8),
            "lens run simplification bounds all camera offsets below a quarter pixel and protects focus");
        const int w=32,h=32;
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()));
        var view=new FocusView(0,0,subject);
        var map=new ApertureMap(w*4,h*4);
        var empty=Array.Empty<Cutout>();
        for(int y=9;y<23;y++) for(int x=8;x<16;x++) scene.Height[y*w+x]=48;
        scene.Height[16*w+28]=-8;
        map.Update(scene,empty,view);
        check(Front(map,16,64)==0 && Front(map,44,64)==384 && Front(map,114,64)==-64,
            "floor, raised terrain and lake use signed surface depth on the same row");
        check(Front(map,16,40)<0 && Front(map,16,80)>0,"near and far surfaces shift in opposite directions");
        check(map.Count<4*w*h/2,"the flat stretches share geometry across pixels");
        check(!map.Update(scene,empty,view),"stationary projection geometry stays on the GPU");
        var pulling=view with {Distance=view.Depth(default)+8};
        check(map.Update(scene,empty,pulling) && Front(map,16,64)==-8 &&
            !map.Update(scene,empty,pulling) && map.Update(scene,empty,view),
            "the lens mesh follows the interpolated distance while retaining the current camera position");
        bool Foreground(int i,int x,int y)
        {
            var hit=Hit(map,i,new(x+.5f,y+.5f));
            return hit.uv.X>=.25f && hit.uv.X<.5f && hit.uv.Y>=9f/h && hit.uv.Y<23f/h;
        }
        // At 0.35 degrees the 384-deep edge moves up to 1.66 pixels
        // horizontally. Two of the 16 views cross the 1.5 pixel threshold.
        check(cameras.Count(i=>Foreground(i,65,65))==2 && cameras.Count(i=>Foreground(i,62,65))==14,
            "an out-of-focus silhouette spreads across both sides of an in-focus background edge");
        check(cameras.Count(i=>Foreground(i,48,93))==5 && cameras.Count(i=>Foreground(i,48,90))==11,
            "vertical projections spread the lower edge across the background");
        check(Hit(map,0,new(65.5f,65.5f)).depth>370 && Hit(map,8,new(62.5f,65.5f)).uv.X>.5f,
            "the nearer surface wins overlaps and revealed gaps borrow the far colour");
        check(cameras.All(i=>Foreground(i,46,58) && !Foreground(i,14,62)),
            "the interior of a solid object and distant background do not leak into one another");
        check(cameras.All(i=>new[]{0,31,32,63,64,127}.All(x=>new[]{0,35,36,91,92,127}.All(y=>
            float.IsFinite(Hit(map,i,new(x+.5f,y+.5f)).depth)))),
            "all sixteen displaced views cover screen corners and silhouette joins");

        var actor=new Cutout(21,26,6,24,dx:2,dy:-1){IsFarmer=true};
        actor.Paint(20,13);
        var actors=new[]{actor};
        var onActor=FocusView.AtCursor(scene,actors,0,0,83,52);
        map.Update(scene,actors,view);
        check(Front(map,82,52)>0 && Front(map,16,64)==0,
            "the farmer can go out of focus while the cursor rests on the ground");
        var blocker=new Cutout(21,29,6,24);
        blocker.Paint(20,13);
        var shot=FocusView.AtFarmer(scene,new[]{blocker,actor},-3,5,21,26);
        check(shot.Subject.Y==onActor.Subject.Y && shot.Subject.Z==onActor.Subject.Z && shot.X==-3 && shot.Y==5 &&
            shot.Depth(default)==onActor.Depth(default),"scripted camera targets the farmer through a foreground occluder and pan");
        var hidden=FocusView.AtFarmer(scene,Array.Empty<Cutout>(),100,150,21.5f,26);
        check(hidden.Subject==new Vector3(21.5f,26,14),"off-camera farmer focus stays at the player's map position");
        var walk=new Cutout(18,21,6,24){IsFarmer=true};
        walk.Paint(18,11);
        var moving=FocusView.AtFarmer(scene,new[]{actor,walk},0,0,18,21);
        check(moving.Subject.X==18.5f && moving.Subject.Z==scene.ActorHeight(walk,18,11) &&
            moving.Depth(default)!=shot.Depth(default),"scripted walking follows the current player's moving body");
        map.Update(scene,actors,onActor);
        check(Front(map,81,52)!=0 && Front(map,82,51)==0 && Front(map,85,54)==0 &&
            Front(map,86,52)!=0 && Front(map,83,55)!=0,
            "a cursor hit follows an offset actor without a sharpened border");
        check(cameras.All(i=>Hit(map,i,new(83.5f,52.5f)).tint==0),
            "all sixteen views agree inside the current farmer silhouette");
        var near=FocusView.AtCursor(scene,actors,0,0,44,64);
        var water=FocusView.AtCursor(scene,actors,0,0,114,64);
        map.Update(scene,actors,near);
        check(Front(map,44,64)==0 && Front(map,114,64)<0 && near.Subject==scene.Pick(11,16).Point,
            "a cliff at the cursor wins over the ground on the same row");
        check(!map.Update(scene,actors,FocusView.AtCursor(scene,actors,0,0,48,64)),
            "moving the cursor across one focal plane reuses the lens mesh");
        map.Update(scene,actors,water);
        check(Front(map,114,64)==0 && Front(map,44,64)>0 && water.Subject.Z==-8,
            "moving the cursor to water refocuses without moving the player");
        var crop=FocusView.AtCursor(scene,actors,-3,5,86,47);
        check(crop.Subject==onActor.Subject && FocusView.AtCursor(scene,actors,0,0,81,52).Subject.Z==0,
            "cropped views and a one-pixel miss respect the visible actor edge");
        map.Update(scene,empty,view);
        check(Front(map,82,51)<0,"moving away leaves no old focus patch");
        var animal=new Cutout(20,25,24,24);
        animal.Paint(20,13);animal.Paint(14,13);
        check(FocusView.AtCursor(scene,new[]{animal},0,0,57,52).Subject.Z==48 &&
              FocusView.AtCursor(scene,new[]{animal},0,0,81,52).Subject.Z>0,
            "a hidden animal cannot drag focus through rock");
        map.Update(scene,new[]{animal},view);
        check(Front(map,81,52)>0 && Front(map,82,52)==Front(map,81,52) &&
            Front(map,57,52)==372,"animals contribute their current depth only above visible terrain");
        // Compare each accelerated span with independent single-pixel
        // queries, including partial rows and equal-height overlaps.
        var forest=Enumerable.Range(0,17).Select(i=>{
            int x=(i*11)%w,y=5+(i*7)%h;
            var shape=new Cutout(x,y,12,13,dx:(i%4)-1,dy:(i/4%4)-1);
            for(int k=0;k<13;k++)
            for(int j=-6;j<6;j++)
                if((i+j+k)%3!=0)shape.Paint(x+j,y-k-1);
            return shape;
        }).ToArray();
        var line=new ApertureMap.SpriteRow(125);
        bool Matches(Cutout[] pose,int ox,int oy)
        {
            for(int y=oy;y<119+oy;)
            {
                int step=line.Build(scene,pose,ox,y,4-(y&3));
                if(step<=0)return false;
                for(int left=0;left<125;)
                {
                    int x=ox+left;
                    int right=Math.Min(125,left+4-(x&3));
                    if((uint)x<4*w && (uint)y<4*h)
                    {
                        var found=line.Surface(scene,x>>2,y>>2,ox,left,ref right);
                        if(right<=left)return false;
                        for(int b=y;b<y+step;b++)
                        for(int a=x;a<ox+right;a++)
                        {
                            int span=4;
                            if(found!=FocusView.Sample(scene,pose,a,b,ref span))return false;
                        }
                    }
                    left=right;
                }
                y+=step;
            }
            return true;
        }
        check(Matches(forest,-3,5) && Matches(forest.Reverse().ToArray(),7,-4),
            "overlapping subpixel silhouettes match exact cursor depth and draw order in both directions");
        check(Matches(empty,0,1) && Matches(actors,5,-1),
            "clearing crowded aperture rows leaves no depth behind a single visible texel");
        var fringe=new Cutout(30,18,2,4,dx:-1,dy:1);
        fringe.Paint(30,16);
        check(Matches(new[]{fringe},-11,-2) && Matches(new[]{fringe},17,18) &&
              Matches(empty,93,123) && Matches(empty,-87,2),
            "flat aperture runs stop at one-texel water, offset silhouettes and both map boundaries");
        var odd=new ApertureMap(125,119);
        odd.Update(scene,empty,view with {X=-3,Y=5});
        check(Front(odd,0,59)==0 && Front(odd,35,59)==384 && Front(odd,34,59)==0,
            "odd crops and a negative viewport keep texture and depth aligned");
        check(map.Range>=384 && CameraFocus.Depth(view.Subject+new Vector3(0,0,1))>CameraFocus.Depth(view.Subject),
            "the depth buffer spans the entire visible scene around the cursor");
    }
}
