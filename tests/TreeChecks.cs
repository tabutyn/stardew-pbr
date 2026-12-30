namespace StardewPBR;
internal static class TreeChecks
{
    public static void Run(Action<bool,string> check)
    {
        TreeState At(bool stump,bool falling,int tile=3)
        {
            var state=new TreeState();
            state.Add(tile,11,stump,falling);
            state.Add(9,10,true,false);
            return state;
        }
        var standing=At(false,false);
        var falling=At(true,true);
        var settled=At(true,false);
        check(standing!=settled && !settled.Falling,"a tree becoming a stump in place invalidates its old canopy");
        check(falling.Falling && falling!=settled,"falling branches cannot become a permanent lighting snapshot");
        check(At(true,false,4)!=settled,"stumps at different positions produce distinct updates");
        var reversed=new TreeState();
        reversed.Add(9,10,true,false);
        reversed.Add(3,11,true,false);
        check(reversed==settled,"reordering terrain without changing the tree does not trigger a new capture");
        MovingTrees(check);
    }

    static void MovingTrees(Action<bool,string> check)
    {
        // Asymmetric leaves, open branches and a separate stump. Test
        // the game camera and the shadow instances with a fixed viewport.
        var paint=new uint[48*96];
        for(int y=10;y<85;y++)
        for(int x=2;x<46;x++)
            if(x>=21 && x<26 || (x-21)*(x-21)+(y-35)*(y-35)<380 && !(x<20 && y==34))
                paint[y*48+x]=0xff338844;
        var bark=new uint[16*32];
        for(int y=20;y<32;y++)for(int x=3;x<=12;x++)bark[y*16+x]=0xff374770;

        const int w=224,h=144,cx=112,foot=110;
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<System.Numerics.Vector2>()));
        var renderer=new Lighting(scene);
        var window=new LightWindow(w,h){View=new(0,0,w,h,112,44)};
        var tree=new TreeMotion(new(WildTreeForm.Maple,true),paint,bark);
        var root=tree.Stump.Place(cx-8,foot-32);
        var still=tree.Pose(cx,foot,0);
        var frame=renderer.Receivers(window,new[]{still,root},null,null);
        var planted=frame.Moving[1];
        var crown=frame.Moving[0];
        check(ReferenceEquals(still,tree.Pose(cx,foot,0,still)) && frame.Moving.Length==2 &&
            ReferenceEquals(crown.Model,scene.World.Panel(tree.Pose(cx+16,foot,0)).Model),
            "standing trees reuse the crown mesh and keep the stump independent");
        int vacated=0,painted=0;
        bool clean=true,registered=true,casters=true;
        var last=still;
        foreach(float angle in new[]{.016f,-.016f,.68f,-.68f,1.49f,-1.49f})
        {
            var now=tree.Pose(cx,foot,angle,last);
            frame=renderer.Receivers(window,new[]{now,root},null,null);
            casters&=frame.Moving.Length==2 && frame.Moving[1]==planted &&
                frame.Moving[0]!=crown && now.SupportAnchor==(cx,foot);
            var mesh=now.Prop!.At(now).Mesh!;
            float c=MathF.Cos(angle),s=MathF.Sin(angle);
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                float dx=x-cx+.5f,dy=y-foot+.5f;
                int u=(int)MathF.Floor(24+c*dx+s*dy),v=(int)MathF.Floor(96-s*dx+c*dy);
                bool ink=(uint)u<48 && (uint)v<96 && paint[v*48+47-u]!=0;
                registered&=ink==now.Covers(x,y);
                var point=frame.Data[y*w+x].Position;
                if(ink)
                {
                    painted++;
                    registered&=point.W>=3 && mesh.Hit(x-now.Left,y-now.Y+now.Height,out _,out _);
                }
                else if(last.Covers(x,y) && !root.Covers(x,y))
                {
                    vacated++;
                    clean&=point.W==1 && point.Z==scene.Height[y*w+x];
                }
            }
            last=now;
        }
        check(registered && painted>5000 && casters,
            "both directions of shake and fall rotate mirrored foliage and its shadow around the native pivot");
        check(clean && vacated>3000,
            "vacated tree pixels return to static ground receivers in the same GPU frame");
        frame=renderer.Receivers(window,new[]{root},null,null);
        check(frame.Moving.Length==1 && frame.Moving[0]==planted &&
            frame.Data[(foot-5)*w+cx].Position.W==3,
            "a felled crown leaves only the planted stump in the shadow and lighting passes");
        frame=renderer.Receivers(window,Array.Empty<Cutout>(),null,null);
        check(frame.Moving.Length==0 && frame.Data.Take(w*h).All(r=>r.Position.W==1),
            "the final axe hit exposes the whole clearing without replacing the landscape");
    }
}
