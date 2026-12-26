using System.Numerics;
using StardewPBR;

internal static class GateChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const int w=144,h=112;
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()));
        var cell=new FenceCell(-1,48,56,Links.North|Links.South,true,false,0xffb8c8aau);
        Cutout Build(FenceCell f,bool first=false,bool second=false)=>new GateBody(f,first,second).Silhouette(f);
        var closed=Build(cell);
        var opened=Build(cell with {Open=true});
        Vector3 p=new(30,55,9),ray=new(36,0,0);
        var a=new ActorRays(scene,new[]{closed});
        var b=new ActorRays(scene,new[]{opened});
        check(a.Blocked(p,ray) && !b.Blocked(p,ray) && a.Blocked(p,ray) &&
            !a.Blocked(p-4*Vector3.UnitZ,ray) && !a.Blocked(p,ray,ActorRays.Owner(0)),
            "old and new gate snapshots are independent and preserve air below the arm");
        check(b.Blocked(new(61,35,9),new(0,18,0)) && !a.Blocked(new(61,35,9),new(0,18,0)),
            "a turned gate intercepts light beside the path");
        var east=cell with {Links=Links.East|Links.West};
        var motion=new[]{Build(east,second:true),Build(east with {X=64},first:true)};
        check(Enumerable.Range(34,44).All(x=>motion.Any(s=>s.Gate!.Blocks(new(x+.5f,52,9),new(0,8,0)))),
            "two moving leaves meet between outer hinges without filling the space below");
        // Force both broad phase indices. A long leaf projects as far as
        // two rows beyond its anchor, well outside its source tile.
        var two=Build(east with {Open=true});
        check(new[]{34,62}.All(x=>two.Gate!.Blocks(new(x,48,20),new(0,0,-20))) &&
            !two.Gate!.Blocks(new(48,48,20),new(0,0,-20)) &&
            !two.Gate.Blocks(new(34,65,20),new(0,0,-20)) &&
            opened.Gate!.Blocks(new(56,70,20),new(0,0,-20)),
            "both leaves fold north on a horizontal run and east on a vertical run");
        var side=Build(east with {Open=true},second:true);
        var extra=Enumerable.Range(0,20).Select(i=>new Cutout(127,10+4*i,3,3)).ToArray();
        var group=extra.Append(side).ToArray();
        Vector3 cross=new(20,35,10),segment=new(26,0,0);
        var indexed=new ActorRays(scene,group,segment,cross+segment);
        check(indexed.Blocked(cross,segment) && indexed.Blocked(cross,segment,sunlight:true) &&
            indexed.Blocked(cross,segment,lantern:true) &&
            !indexed.Blocked(cross,segment,ActorRays.Owner(extra.Length)),
            "sun, point and general ray indices include the remote tip of an open gate");

        var elevated=new Scene(scene.Frame with {Tiles=Enumerable.Repeat(
            new TileInfo(false,SurfaceZ:24),w*h/256).ToArray()});
        var highRays=new ActorRays(elevated,new[]{closed});
        check(highRays.Blocked(p+new Vector3(0,24,24),ray) && !highRays.Blocked(p,ray) &&
            elevated.Pick(48,45,new[]{closed}).Point.Z==24+closed.LocalHeight(48,45),
            "a gate and its shadow rise by the same terrace height as the post");
        // Collect all rays through the far tip, including the ends of
        // angular bins, and compare to a direct test of the actual solid.
        bool agrees=true;
        for(int i=0;i<64;i++)
        {
            float angle=MathF.Tau*i/64;
            Vector3 beam=new(50*MathF.Cos(angle),50*MathF.Sin(angle),10);
            var source=new Vector3(34,35,10)+beam*.5f;
            var rays=new ActorRays(scene,group,beam,source);
            for(int dx=-4;dx<=4;dx++)
            {
                var from=source-beam+new Vector3(dx,0,0);
                agrees&=rays.Blocked(from,beam,sunlight:true)==side.Gate!.Blocks(from,beam);
                agrees&=rays.Blocked(from,source-from,lantern:true)==side.Gate.Blocks(from,source-from);
            }
        }
        check(agrees,"both light indices agree with direct gate intersections through a full turn");

        var shadow=new float[w*h];
        closed.Project(shadow,w,h,48,56,40,133,0);
        bool offFloor=shadow[55*w+48]>0 && shadow[42*w+61]==0;
        Array.Clear(shadow);
        opened.Project(shadow,w,h,48,56,40,133,0);
        check(offFloor && shadow[55*w+48]==0 && shadow[42*w+61]>0,
            "live projected gate shadow leaves the path as the rail swings to the side");
        var pose=new[]{closed};
        var picked=scene.Pick(48,45,pose);
        int span=4;
        var (z,_)=FocusView.Sample(scene,pose,48*4,45*4,ref span);
        check(picked is {Form:Form.Fence,Owner:-1} && z==picked.Point.Z &&
            scene.Pick(48,45,new[]{opened}).Owner==0,
            "cursor and lens see the current gate at arm height, then the floor");
        var pixels=new uint[w*h];
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(60,54,0));
        var survey=new Survey(w,h,new(0,45),false,pixels,lens:lens,mesh:Survey.Prepare(scene));
        survey.Draw(scene,pose);
        float? height=survey.SurfaceAt(48,45)?.Z;
        survey.Draw(scene,new[]{opened});
        check(height!=null && Math.Abs(height.Value-z)<.001f &&
            survey.SurfaceAt(48,45) is { } ground && Math.Abs(ground.Z)<.001f,
            "a prepared orbit mesh follows opening and closing without rebuilding terrain");
    }
}
