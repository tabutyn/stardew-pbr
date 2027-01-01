using System.Numerics;
using StardewPBR;

internal static class ActorCoverageChecks
{
    public static void Run(Action<bool,string> check)
    {
        BuildingFade(check);
        var options=Options.Default with {Metal=.7f,Roughness=.15f};
        var paint=new Material(.02f,.4f);
        var actorReceiver=Receiver.Moving(default,Vector3.UnitY,Vector3.UnitZ,paint,options,default,default,0);
        var patch=Receiver.Moving(default,Vector3.UnitY,Vector3.UnitZ,paint,options,default,default,0,true);
        check(ReceiverTag.Moving(actorReceiver.Position.W) && ReceiverTag.Moving(patch.Position.W) &&
            !ReceiverTag.Roof(patch.Position.W) && ReceiverTag.SendsLight(actorReceiver.Position.W) &&
            !ReceiverTag.SendsLight(ReceiverTag.Water) && !ReceiverTag.SendsLight(ReceiverTag.Window),
            "actor, window and water receivers agree on which surfaces contribute light");
        check(paint.Adjust(options)==new Material(actorReceiver.Normal.W,actorReceiver.Face.W) &&
            actorReceiver.Face.W==.55f,"software and GPU roughness controls also agree on nonmetal paint");
        const int w=128,h=96;
        var tiles=Enumerable.Range(0,w*h/256).Select(i=>new TileInfo(false,SurfaceZ:i%8*4-12)).ToArray();
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles));
        var random=new Random(32405);
        var all=new Cutout[180];
        for(int j=0;j<all.Length;j++)
        {
            var a=new Cutout(random.Next(-8,w+8),random.Next(-8,h+16),random.Next(3,29),random.Next(3,35));
            a.AnchorX+=random.Next(-5,6);
            a.AnchorY+=random.Next(-3,8);
            for(int y=a.Y-a.Height;y<a.Y;y++)
            for(int x=a.X-a.Width/2;x<a.X-a.Width/2+a.Width;x++)
                if(random.Next(5)!=0)a.Paint(x,y,0xff285300u+(uint)j);
            all[j]=a;
        }
        var coverage=new ActorCoverage(scene);
        bool Matches(View view,Cutout[] pose)
        {
            coverage.Build(view,pose);
            int k=0;
            for(int y=view.Y;y<view.Y+view.Height;y++)
            for(int x=view.X;x<view.X+view.Width;x++,k++)
            {
                var hit=scene.Pick(x,y,pose);
                if(coverage.Owners[k]!=Math.Min(0,hit.Owner))return false;
                if(hit.Owner<0 && coverage.Heights[k]!=hit.Point.Z)return false;
            }
            return true;
        }
        var area=new View(0,0,w,h,10,20);
        var crop=new View(13,9,56,48,15,15);
        check(Matches(crop,all) && Matches(crop with {X=54,Y=32},all) && Matches(area,all),
            "dense cropped and scrolled coverage agrees with individual depth picks");
        check(Matches(area,all.Reverse().ToArray()) && Matches(area,all[..4]) &&
            Matches(crop,Array.Empty<Cutout>()) && Matches(area,all),
            "reordering, despawning and respawning retain no previous coverage");
        var art=Enumerable.Range(0,300).Select(i=>i%3==0?0u:0xff013f20u).ToArray();
        var blade=PropShape.Make(Kind.Grass,art,true)!;
        var pasture=Enumerable.Range(0,120).Select(i=>blade.Place((i%12)*11-7,i/12*9-5)).ToArray();
        check(blade.DepthStamp!=null && Matches(crop,pasture) && Matches(area,pasture.Reverse().ToArray()),
            "instanced grass depth follows exact picks through foliage holes on elevated tiles");
        var fruit=PropShape.Resource(Kind.GiantCrop,48,64,Enumerable.Range(0,48*64)
            .Select(i=>i%11==0?0u:0xff125632u).ToArray())!;
        var clumps=Enumerable.Range(0,38).Select(i=>fruit.Place(i*11%133-18,i*9%90-26,rise:i%5==0?5:0)).ToArray();
        check(Matches(crop,clumps) && Matches(area,clumps.Reverse().ToArray()),
            "shared depth for overlapping resources respects clipped art, elevation and raised anchors");
        var first=new Cutout(54,52);
        first.Paint(54,48);
        var second=new Cutout(54,52);
        second.Paint(54,48);
        var pair=new[]{first,second};
        coverage.Build(area,pair);
        int pixel=48*w+54;
        check(coverage.Owners[pixel]==-1,"equal sheets keep the first visible actor");
        scene.Height[pixel]=scene.ActorHeight(first,54,48);
        coverage.Build(area,new[]{first,second});
        check(coverage.Owners[pixel]==0,"a static surface wins equal actor depth");

        bool SameLens(Cutout[] pose,int x,int y)
        {
            var view=FocusView.AtCursor(scene,pose,x,y,54,37);
            var shared=new ApertureMap(177,129);
            var exact=new ApertureMap(177,129);
            shared.Update(scene,pose,view,coverage);
            exact.Update(scene,pose,view);
            return shared.Range==exact.Range && shared.Count==exact.Count &&
                shared.Vertices.AsSpan(0,shared.Count).SequenceEqual(exact.Vertices.AsSpan(0,exact.Count));
        }
        coverage.Build(area,all);
        check(coverage.AlignedRow(scene,all,5,4,49).Length==44 && SameLens(all,21,17),
            "reused lighting depth produces identical lens vertices across a crowded viewport");
        var shifted=new Cutout(27,20,8,10,dx:-1,dy:2);
        shifted.Paint(27,18);
        var moving=all.Append(shifted).ToArray();
        coverage.Build(area,moving);
        check(coverage.AlignedRow(scene,moving,5,20,49).IsEmpty &&
            coverage.AlignedRow(scene,moving,5,21,49).Length==44 && SameLens(moving,20,13),
            "a walking sprite keeps exact subpixel lens coverage through the last affected row");
        coverage.Build(crop,all);
        check(coverage.AlignedRow(scene,moving,14,10,49).IsEmpty &&
            coverage.AlignedRow(scene,all,12,10,49).IsEmpty && SameLens(all,21,17) && SameLens(moving,-5,13),
            "a stale pose or cropped depth field falls back to exact lens projection");

        bool Rays(Cutout[] pose)
        {
            var index=new ActorRays(scene,pose);
            for(int n=0;n<4096;n++)
            {
                float Coord(int size)=>random.Next(-32,size+32)+random.NextSingle();
                var p=new Vector3(Coord(w),Coord(h),Coord(24));
                var d=new Vector3(Coord(w),Coord(h),Coord(24))-p;
                if(n%7==0)d.Y=16*(n%8)-p.Y;
                if(n%19==0)d.Y=.001f;
                bool expected=false;
                if(MathF.Abs(d.Y)>.001f)
                foreach(var a in pose)
                {
                    float y=a.AnchorY+scene.Terrain!.Support(a.AnchorX,a.AnchorY);
                    float t=(y-p.Y)/d.Y;
                    if(t>0 && t<1 && a.Covers((int)MathF.Floor(p.X+t*d.X),(int)MathF.Floor(y-p.Z-t*d.Z)))
                    {expected=true;break;}
                }
                if(expected!=index.Blocked(p,d))return false;
            }
            return true;
        }
        check(Rays(all) && Rays(all[..12]),"dense shadow bands agree with complete forward and reverse ray scans");
        check(Rays(all[..11]) && Rays(Array.Empty<Cutout>()),"sparse shadow paths preserve empty and grazing rays");
        var far=all[..14];
        far[2]=new Cutout(65,1_000_000);
        check(Rays(far),"isolated remote sprites bound shadow index storage");
    }

    static void BuildingFade(Action<bool,string> check)
    {
        const int w=64,h=48,x=32,y=18,i=y*w+x;
        var owners=new int[w*h];
        var frame=new Frame(w,h,new byte[3*w*h],owners,new[]{new Sprite(Kind.Ground,0,0,w,h),
            new Sprite(Kind.House,20,10,24,30),new Sprite(Kind.House,44,10,18,30)},Array.Empty<Vector2>(),
            Area:new MapWindow(128,64,w,h));
        frame.World.BuildingRoots[1]=(9,5);
        frame.World.BuildingRoots[2]=(11,5);
        var scene=new Scene(frame);
        owners[i]=owners[i+1]=1;owners[i+2]=2;
        scene.Height[i]=scene.Height[i+1]=scene.Height[i+2]=36;
        var actor=new Cutout(x,y+10,10,20);
        actor.Paint(x,y);
        var poses=new[]{actor};
        var engine=new Lighting(scene);
        var coverage=engine.Coverage;
        var window=new LightWindow(w-8,h){View=new(0,0,w-8,h,x,y),Sky=Sky.Interior};
        const int j=y*(w-8)+x;
        var fade=new Dictionary<(int,int),float>{[(9,5)]=.4f};
        var lens=new ApertureMap(w*4,h*4);
        var focus=new FocusView(0,0,Vector3.Zero);
        var packet=engine.Receivers(window,poses,null,null);
        var original=packet.Data[j+1];
        check(original.ThroughRoof(0,0)==original && original.ThroughRoof(.5f,0).Position.W==2.25f &&
            ReceiverTag.Roof(original.ThroughRoof(1,0).Position.W) && !ReceiverTag.Roof(ReceiverTag.Cliff) &&
            !ReceiverTag.Moving(ReceiverTag.ClearRoof),"opaque, half and clear roof tags stay separate from rock and actor contacts");
        check(coverage.Owners[j]==0 && lens.Update(scene,poses,focus,coverage) &&
            FocusView.AtCursor(scene,poses,0,0,x*4,y*4,coverage).Subject.Z==36,"an opaque building hides a lower actor");
        check(coverage.SetBuildings(fade) && !coverage.SetBuildings(fade),"live opacity changes invalidate once per step");
        packet=engine.Receivers(window,poses,null,null);
        check(coverage.Owners[j]==-1 && packet.Data[j].Position.W==3 &&
            lens.Update(scene,poses,focus,coverage) && FocusView.AtCursor(scene,poses,0,0,x*4,y*4,coverage).Subject.Z==actor.LocalHeight(x,y),
            "lighting and aperture see the actor through a native fade with a stationary camera");
        check(packet.Data[j+1].Position.W==2.3f && packet.Data[j+2].Position.W==1 && scene.Height[i]==36 &&
            scene.Pick(x,y,poses).Owner==1,"only the matched placement transmits light and its physical roof stays intact");
        var crowded=poses.Concat(Enumerable.Range(1,32).Select(_=>new Cutout(-5,-5))).ToArray();
        coverage.Build(window.View,crowded);
        check(coverage.Owners[j]==-1 && coverage.Heights[j+1]==0 && coverage.Heights[j+2]==36,
            "crowded and sparse cameras agree on the transparent building");
        window.View=window.View with {X=4};
        packet=engine.Receivers(window,poses,null,null);
        check(packet.Data[packet.Address(j-3)].Position.W==2.3f && packet.HeadX!=0,
            "the transmitting receiver follows the scrolled GPU texture");
        check(engine.CachedActors>0 && packet.Data[packet.Address(j-4)].Position.W==3,
            "scroll retains the unchanged actor contact across a roof, without confusing its screen address");
        fade.Clear();
        coverage.SetBuildings(fade);
        packet=engine.Receivers(window,poses,null,null);
        check(coverage.Owners[j-4]==0 && packet.Data[packet.Address(j-3)]==original && lens.Update(scene,poses,focus,coverage),
            "the opaque roof returns without a pose change, recapture or scroll");
    }
}
