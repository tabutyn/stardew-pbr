using System.Diagnostics;
using System.Numerics;
using StardewPBR;

internal static class ProbeChecks
{
    static void MineProfiles(Action<bool,string> check)
    {
        Vector4 Read(MineSource kind,int offset)=>MineEmission.Atlas[MineEmission.Start(kind)+offset];
        var lamp=MineSource.Wall;
        var spread=Read(MineSource.Torch,67);
        var slit=Read(MineSource.Shaft,67);
        check(spread.Z>spread.X && slit.X>slit.Z*10 && Read(MineSource.Fire,67).X>spread.X &&
            Read(lamp,65).X<.01f && Read(lamp,1).X>.99f && Read(lamp,33).X>.99f,
            "mine volume textures resolve the hood, open ring, narrow torch, broad fire and shallow shaft");
        var parts=new List<Emitter>();
        foreach(var kind in Enum.GetValues<MineSource>().Where(k=>k!=MineSource.Automatic))
        {
            var single=new Emitter(new(12,20,14),new(3,1,.2f),96){Profile=kind};
            parts.Clear();MineEmission.Expand(single,parts);
            var ext=Read(kind,0);
            check(parts.Count==4 && parts.Select(e=>e.Point).Distinct().Count()==4 &&
                parts.All(e=>{
                    var d=Vector3.Abs(e.Point-single.Point);
                    return d.X<ext.X && d.Y<ext.Y && d.Z<ext.Z;
                }) &&
                Vector3.Distance(single.Color,parts.Aggregate(Vector3.Zero,(value,e)=>value+e.Color))<.0001f,
                $"mine {kind} shadow origins stay inside the volume and conserve RGB power");
        }
        var tiles=new FixtureTiles();
        void Pack(bool mine)=>tiles.Pack(new(),Array.Empty<int>(),Array.Empty<int>(),Array.Empty<float>(),underground:mine);
        Pack(true);
        int first=(tiles.Rows-MineEmission.Rows)*FixtureTiles.Stride;
        check(first>0 && tiles.Pixels.AsSpan(first,MineEmission.Atlas.Length).SequenceEqual(MineEmission.Atlas),
            "a cursor-only mine has all texture slices even without a single wall light");
        Pack(false);
        check(tiles.Rows==1,"leaving the mines returns to the ordinary light table");
    }

    static void SurfaceSites(Action<bool,string> check)
    {
        const int w=32,h=32;
        var f=new Frame(w,h,Enumerable.Repeat((byte)110,w*h*3).ToArray(),new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()){Indoors=true,Reconstruction=Reconstruction.Game};
        var scene=new Scene(f);
        var mesh=new MeshBuilder();
        void Face(int z)=>mesh.Quad(new(0,0,z),new(16,0,z),new(16,16,z),new(0,16,z));
        Face(0);Face(8);
        mesh.Quad(new(16,0,0),new(16,16,0),new(16,16,16),new(16,0,16));
        var instances=new[]{new ModelInstance(mesh.Finish(),default)};
        var grid=ProbeLattice.Create(scene,instances);
        var sites=new ProbeSolids(grid,instances,scene,new(0,0,w,h));
        check(sites.Ceiling==3*256 && sites.FixedCount==3*256+w*h,
            "a 16 by 16 floor, its hidden underside and the wall each occupy 256 native sites before the ceiling");
        check(Enumerable.Range(0,sites.Ceiling).Count(i=>sites.PaintData[4*i].W==4)==256,
            "every floor sample under a separate overhang survives occlusion");
        // The spindle is narrow in the sprite. The real drum cap extends
        // behind that silhouette, exposed when the camera tilts down.
        var icon=new Cutout(7,29,14,29);
        const uint wood=0xff3456a2;
        for(int y=0;y<29;y++)
        for(int x=0;x<14;x++)
            if(y>=10 || x is 6 or 7)icon.Paint(x,y,wood);
        var press=new PropShape(icon,new Proxy(new Sprite(Kind.Machine,0,0,14,29,Design:Design.CheesePress),
            Form.Box,29,10,Builder.Make(Design.CheesePress,14,29,10)),ownPaint:true);
        var prop=press.Place(4,1);
        var movingPacket=new GpuFrame();
        movingPacket.Begin(scene,new[]{prop},w,h,default,Sky.Interior,default,Vector3.UnitZ,true);
        sites.Update(movingPacket);
        var behind=Enumerable.Range(sites.FixedCount,sites.Count-sites.FixedCount).Where(i=>{
            var p=sites.PaintData[i*4];
            return p.W==1 && p.X<9 && p.Z>17 && p.Y-p.Z<10;
        }).ToArray();
        check(behind.Length>2 && behind.All(i=>sites.PaintData[i*4+1].X==162/255f),
            "solid surfaces beyond the sprite silhouette keep the press paint in the volume and orbit");
        var bevel=new MeshBuilder();
        bevel.Quad(new(3.8f,-5.44f,11),new(4.2f,-4.56f,11),new(4.2f,-4.56f,18),new(3.8f,-5.44f,18));
        movingPacket.Moving=new[]{new ModelInstance(bevel.Finish(),new(4,30,0))};
        sites.Update(movingPacket);
        var narrow=Enumerable.Range(sites.FixedCount,sites.Count-sites.FixedCount).Select(i=>sites.PaintData[4*i])
            .Where(p=>p.W==1 && Math.Abs(p.X-8)<.001f && Math.Abs(p.Y-25)<.001f).ToArray();
        check(narrow.Length==7 && narrow.Select(p=>p.Z).Order().SequenceEqual(Enumerable.Range(11,7).Select(z=>z+.5f)),
            "a long narrow facet between sample columns keeps one physical surface site per row");
        // Material flags are per painted texel. A farmer's shirt must not
        // inherit the metal response of a handle held in front of it.
        var actor=new Cutout(8,22,12,18){IsFarmer=true};
        for(int y=5;y<22;y++)for(int x=3;x<=12;x++)actor.Paint(x,y,0xff203dda);
        actor.Volume=ActorVolume.FromSprite(actor,.25f,ActorProfile.Default);
        var packet=new GpuFrame();
        packet.Begin(scene,new[]{actor},w,h,default,Sky.Interior,default,Vector3.UnitZ,true);
        sites.Update(packet);
        var cloth=Enumerable.Range(sites.FixedCount,sites.Count-sites.FixedCount).Where(i=>sites.PaintData[i*4].W==2).ToArray();
        var finish=actor.MaterialAt(8,11);
        check(cloth.Length>=100 && finish.Metal<.1f && cloth.All(id=>
            sites.PaintData[id*4+1].W==finish.Metal && Math.Abs(SurfaceRadiometry.Roughness(sites.PaintData[id*4+2].W)-finish.Rough)<.002f),
            "the probe sheet and both cameras use the actual cloth finish on the farmer");
        var handle=actor.SurfaceFinish(actor.Pixel(8,11),true);
        check(handle.Metal>.8f && SurfaceRadiometry.Reflectance(.75f,finish.Metal)>
            5*SurfaceRadiometry.Reflectance(.75f,handle.Metal),
            "diffuse transport distinguishes cloth from a polished metal handle");
        check(Enumerable.Range(0,256).All(i=>{
            float v=i/255f,r=SurfaceRadiometry.Reflectance(v,0);
            return r>=0 && r<=.96f && r<=v && MathF.Pow(r,8)<1 &&
                (v>.88f || MathF.Abs(SurfaceRadiometry.Display(SurfaceRadiometry.Linear(v))-v)<.00001f);
        }),"linear diffuse bounces dissipate energy and the display round trips sRGB below its shoulder");
        check(Enumerable.Range(0,256).All(i=>{
            float r=i/255f;
            var plane=Vector3.UnitX;
            var detail=Vector3.Normalize(new Vector3(1,.4f,(i-128)/100f));
            float word=SurfaceRadiometry.Finish(plane,detail,r);
            return word<0 && MathF.Abs(SurfaceRadiometry.Roughness(word)-r)<.00001f &&
                   SurfaceRadiometry.Finish(plane,-detail,r)==word &&
                   SurfaceRadiometry.Finish(plane,plane,r)==r && SurfaceRadiometry.Finish(plane,Vector3.UnitZ,r)==r;
        }),"detail normals preserve every roughness byte, face the triangle side and never turn a floor into a wall");
        var overlay=actor.Snapshot();
        packet.Begin(scene,new[]{actor,overlay},w,h,default,Sky.Interior,default,Vector3.UnitZ,true);
        sites.Update(packet);
        check(sites.Farmers==2*cloth.Length,"overlapping instances retain separate records even with identical geometry");
        packet.Begin(scene,new[]{overlay},w,h,default,Sky.Interior,default,Vector3.UnitZ,true);
        sites.Update(packet);
        var remaining=sites.Cells.Where(v=>v>sites.FixedCount).Select(v=>(int)v-1).ToArray();
        check(sites.Farmers==cloth.Length && remaining.Length>0 &&
            remaining.All(i=>sites.PaintData[4*i].W==2 && !cloth.Contains(i)) &&
            cloth.All(i=>sites.PaintData[4*i].W==0),"retiring an occluded actor unlinks only its own samples");
        packet.Begin(scene,Array.Empty<Cutout>(),w,h,default,Sky.Interior,default,Vector3.UnitZ,true);
        sites.Update(packet);
        check(sites.Farmers==0 && sites.Count==sites.FixedCount && sites.Cells.All(v=>v<=sites.FixedCount),
            "the final actor leaves the original surface chains and count intact");
        // Scroll across one half tile, close and reopen the page. This
        // exercises the actual slot/brick allocator as well as the grid math.
        var sparse=new ProbeLattice(32,32,0,1024,1,false);
        var live=new ProbeSolids(sparse,instances,scene,new(0,0,16,16));
        var original=Enumerable.Range(0,live.Ceiling).Where(i=>live.PaintData[i*4].X>=8)
            .ToDictionary(i=>i,i=>live.PaintData[i*4]);
        live.Move(instances,new(8,0,24,16));
        check(live.Sparse && live.Retained==original.Count && original.All(q=>live.PaintData[q.Key*4]==q.Value)
            && live.ActiveCount==2*128+256+256,"walking reuses overlapping native slots and admits the new wall once");
        live.Move(instances,new(0,0,8,16));
        check(live.ActiveCount==3*128 && live.Retained==0,"retired bricks cannot leave phantom surfaces after zoom");
        live.Move(instances,new(0,0,16,16));
        check(live.ActiveCount==3*256 && live.Retained==2*128,"zooming back out restores exactly one record per native pixel");
        // A moving outdoor region may add static slots after a retained
        // actor. Both must survive a draw, scroll and removal in any order.
        var outdoors=new Scene(f with {Indoors=false});
        var pages=new ProbeSolids(sparse,instances,outdoors,new(0,0,16,32));
        packet.Begin(outdoors,new[]{actor},w,h,default,Sky.Review,default,Vector3.UnitZ,true);
        pages.Update(packet);
        var firstPose=Enumerable.Range(0,pages.Count).Where(i=>pages.PaintData[i*4].W==2).ToArray();
        var poseData=firstPose.Select(i=>pages.PaintData[i*4]).ToArray();
        int beforeMove=pages.ActiveCount;
        var cold=new ProbeSolids(sparse,instances,outdoors,new(0,0,16,32));
        cold.Update(packet);
        cold.Move(instances,new(0,0,32,32));cold.Update(packet);
        pages.Prefetch(instances,Vector2.UnitX)!.GetAwaiter().GetResult();
        pages.Move(instances,new(0,0,32,32));pages.Update(packet);
        check(pages.ImportedStrips==1 && pages.Count==cold.Count &&
            pages.PaintData.AsSpan(0,4*pages.Count).SequenceEqual(cold.PaintData.AsSpan(0,4*cold.Count)) &&
            pages.Cells.SequenceEqual(cold.Cells),"a prefetched strip matches cold geometry, voxel chains and retained pose addresses");
        check(firstPose.Length>0 && pages.ActiveCount==beforeMove+256 &&
            firstPose.Select(i=>pages.PaintData[i*4]).SequenceEqual(poseData),
            "an arriving wall keeps existing outdoor actors at their original addresses");
        var warmer=new ProbeSolids(sparse,instances,outdoors,new(16,0,32,32));
        warmer.Prefetch(instances,default)!.GetAwaiter().GetResult();
        warmer.Move(instances,new(0,0,32,32));
        check(warmer.ImportedStrips==1 && warmer.ActiveCount==sites.Ceiling,
            "map-edge warm-up prepares the exposed direction before the first step");
        var reversed=new ProbeSolids(sparse,instances,outdoors,new(0,0,16,32));
        reversed.Prefetch(instances,Vector2.UnitX)!.GetAwaiter().GetResult();
        var different=new ProbeRegion(8,0,24,24);
        reversed.Move(instances,different);
        var synchronous=new ProbeSolids(sparse,instances,outdoors,new(0,0,16,32));
        synchronous.Move(instances,different);
        check(reversed.ImportedStrips==0 && reversed.Cells.SequenceEqual(synchronous.Cells) &&
            reversed.PaintData.AsSpan(0,4*reversed.Count).SequenceEqual(synchronous.PaintData.AsSpan(0,4*synchronous.Count)),
            "a changed zoom bypasses a completed strip of the wrong extent");
        pages.FinishReturns();
        var pSite=poseData.First();
        var pointAtPose=new Vector3(pSite.X,pSite.Y,pSite.Z);
        check(pages.LocalRows(pointAtPose,null,Vector3.Zero)[firstPose.First()/ProbeSolids.Row] &&
            pages.LocalRows(new(512),pointAtPose,Vector3.Zero)[firstPose.First()/ProbeSolids.Row] &&
            !pages.LocalRows(new(512),null,Vector3.Zero).Take(pages.Rows).Any(v=>v),
            "live and retired light blocks select retained pose contacts but skip distant rows");
        bool Queued(int i,bool dirty)=>
            (pages.ReturnMask(i/ProbeSolids.Row,i%ProbeSolids.Row/64,dirty)&(1UL<<(i&63)))!=0;
        check(Queued(firstPose.First(),false) && firstPose.Any(i=>!Queued(i,false)),
            "local returns select individual contacts of a retained pose");
        pages.FinishReturns();
        check(firstPose.All(i=>!Queued(i,false) && Queued(i,true)),
            "an exchange clears pending sites but keeps surviving poses eligible on changed rows");
        for(int j=0;j<4;j++)
        {
            pages.Move(instances,new(16,0,32,32));pages.Update(packet);
            if(pages.ActiveCount!=256 || pages.Farmers!=0)throw new Exception("Outdoor ghost contact");
            pages.Move(instances,new(0,0,32,32));pages.Update(packet);
        }
        check(pages.ActiveCount==beforeMove+256 && pages.Farmers==firstPose.Length &&
            pages.Count==pages.ActiveCount,"returning to an outdoor page does not accumulate stale contacts or duplicate samples");
        packet.Begin(outdoors,Array.Empty<Cutout>(),w,h,default,Sky.Review,default,Vector3.UnitZ,true);
        pages.Update(packet);
        check(pages.Farmers==0 && pages.ActiveCount==3*256,
            "removing a retained actor preserves the newly resident outdoor site range");
        // The caster is deliberately one pixel narrower than the painted
        // sprite. Its missing ink still has an address at the correct depth.
        var ids=new int[w*h];
        ids[20*w+5]=1;ids[20*w+6]=2;
        var extra=new Scene(f with {Indoors=false,Owner=ids,World=new(),
            Sprites=new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Decor,5,20,1,1),new Sprite(Kind.Torch,6,20,1,1)}});
        extra.Frame.World.TorchFlames.Add(2);
        extra.Height[20*w+5]=extra.Height[20*w+6]=3;
        extra.SurfaceNormal[20*w+5]=extra.SurfaceNormal[20*w+6]=Vector3.UnitY;
        var patches=new ProbeSolids(grid,Array.Empty<ModelInstance>(),extra,new(0,0,w,h));
        check(patches.Count==2 && patches.PaintData[0]==new Vector4(5.5f,23.5f,3,5) &&
            patches.PaintData[4]==new Vector4(6.5f,23.5f,3,8),
            "omitted art texels have native solid and transparent flame contacts in world space");
        extra.Frame.World.RoomTrim[1]=new(12,false);
        check(ProbeSolids.PaintedPoint(extra,1,5,20,12).Y==20.5f &&
            ProbeSolids.PaintedPoint(extra,2,6,20,12).Y==32.5f,
            "a displaced front cap shades on its real wall instead of beyond the room");
        var a=new ProbeLattice(1536,1280,-256,512,.57735f,false).At(0,0);
        var b=new ProbeLattice(1536,1280,-256,512,.57735f,false).At(112,176);
        bool stable=true;
        for(int l=0;l<7;l++)
        {
            var layer=a.Layers[l];
            var addresses=Enumerable.Range(0,layer.X).SelectMany(x=>Enumerable.Range(0,layer.Y)
                .Select(y=>a.Address(l,x,y,0))).ToHashSet();
            int overlap=0;
            for(int j=0;j<layer.Y;j++)for(int i=0;i<layer.X;i++)
            {
                var p=b.Address(l,i,j,0);
                if(p.X>=1536 || p.Y>=1280)continue;
                stable&=addresses.Contains(p);overlap++;
            }
            stable&=overlap>0;
        }
        check(stable,"a non-aligned capture shift retains map-space node addresses at all seven resolutions");
        var before=ProbeRegion.For(a,new(256,240,320,200,0,0));
        var after=ProbeRegion.For(a,new(448,240,320,200,0,0));
        var wide=ProbeRegion.For(a,new(320,140,576,400,0,0));
        check(before.Contains(128,320) && !after.Contains(128,320) && !before.Contains(880,320) &&
            after.Contains(880,320) && after.Contains(456,320) && before.Contains(456,320) &&
            wide.Left<after.Left && wide.Right>after.Right && wide.Top<after.Top && wide.Bottom>after.Bottom,
            "walking retires western pages and activates eastern pages, zoom changes coverage only");
        var normal=new View(387,252,546,336,566,360);
        var zoomedOut=new View(307,207,706,426,566,360);
        var zoomedIn=new View(435,279,450,282,566,360);
        check(ProbeRegion.Widest(normal,1280,1040,1920,1080,1)==zoomedOut &&
            ProbeRegion.Widest(zoomedOut,1280,1040,2560,1440,.75f)==zoomedOut &&
            ProbeRegion.Widest(zoomedIn,1280,1040,1536,864,1.25f)==zoomedOut,
            "75, 100 and 125 percent zoom keep the same worst-case probe footprint and aim");
        var corner=ProbeRegion.Widest(normal with {X=734,Y=704},1280,1040,1920,1080,1);
        var tiny=new View(0,0,192,192,96,96);
        check(corner.X+corner.Width==1280 && corner.Y+corner.Height==1040 &&
            ProbeRegion.Widest(tiny,192,192,1920,1080,1)==tiny,
            "widest zoom lighting stays on the map at corners and keeps the starter room compact");
        var atlas=new ProbeLattice(2800,1800,0,148,1,false);
        var view=new View(1000,720,480,270,0,0);
        var east=ProbeRegion.Ahead(atlas,view,Vector2.UnitX,576);
        var north=ProbeRegion.Ahead(atlas,view,-Vector2.UnitY,288);
        var still=ProbeRegion.Ahead(atlas,view,Vector2.Zero,576);
        check(east.Contains(2000,800) && !east.Contains(760,800) &&
            north.Contains(1070,440) && !north.Contains(1070,326) &&
            still.Contains(720,800) && still.Contains(1700,800) &&
            east.Contains(900,665) && north.Contains(1540,1080),
            "reserve two returns on the leading side of a walk, retaining the halo at every edge");
        var lean=ProbeRegion.Ahead(atlas,view,Vector2.UnitX,288);
        check(lean.Left-east.Left==64 && east.Top==lean.Top && east.Bottom==lean.Bottom &&
              east.Left>=0 && east.Right<=atlas.Span.X,
            "a turn reserves a single trailing page when the device has space for it");
    }

    static void ClipBands(Action<bool,string> check)
    {
        // The direction at a face corner has the smallest axial advance.
        // Test actual world origins after moving the capture, including the
        // near-aligned negative shift where the old symmetric cull lost rays.
        int tested=0;
        foreach(int width in new[]{32,64,128,256})
        foreach(int face in new[]{1,2,4,8,16})
        foreach(var size in new[]{(160,160,72),(1536,1280,768),(101,309,64)})
        {
            int n=System.Numerics.BitOperations.Log2((uint)width);
            var q=new ProbeQuality(face,width,n);
            var g=new ProbeLattice(size.Item1,size.Item2,0,size.Item3,Reconstruction.Game.ZScale,false,q).At(113,176);
            for(int k=0;k<n;k++)
            {
                var l=g.Layers[k];
                float edge=1-1f/l.Size;
                float advance=l.Near/MathF.Sqrt(1+2*edge*edge);
                for(int side=0;side<6;side++)
                for(int i=0;i<(side<4?l.X:l.Z);i++)
                {
                    if(l.Keeps(i,i,i,side))continue;
                    float origin=ProbeLattice.Component(g.Center(k,i,i,i)-g.Low,side/2);
                    float max=ProbeLattice.Component(g.Span,side/2);
                    float end=origin+(side%2==0?advance:-advance)/(side>=4?g.Scale:1);
                    if(end>0 && end<max)throw new Exception($"near clip discarded a valid direction at {q} L{k} side {side}");
                    tested++;
                }
            }
            if(!float.IsPositiveInfinity(g.Layers[^1].Far) || g.Layers[0].Near!=0 ||
                g.Layers.Any(l=>l.FaceCount<0 || l.FaceCount>6*l.Count))throw new Exception("clipped extent");
        }
        check(tested>0,$"all six spherical near boundaries preserve valid corner rays across shifted grids ({tested} skipped rows)");
        var a=new ProbeLattice(1536,1280,-256,512,Reconstruction.Game.ZScale,false);
        var b=new ProbeLattice(1536,1280,-256,512,Reconstruction.Game.ZScale,false,new(4,128,4));
        check(a.Layers[0].Far is >34 and <36 && a.Layers[^1].Near<.61f*a.Span.X &&
            a.Layers.All(l=>l.Near<l.Far && l.FaceCount>0) &&
            a.Layers.Take(4).Select(l=>l.Near).SequenceEqual(b.Layers.Select(l=>l.Near)),
            "changing layer count extends the physical far field without moving close intervals");
    }

    internal static void Controls(Action<bool,string> check)
    {
        SurfaceSites(check);
        ClipBands(check);
        foreach(int page in new[]{32,128,512,4096})
        {
            int start=0;
            for(int i=0;i<=page && start<page;i++)
            {
                int n=ShadowDevice.TraceRows(page,start,i%3==0?0:i%3==1?10:.015);
                if(n<=0 || start+n>page)throw new InvalidOperationException("Invalid probe strip");
                start+=n;
            }
            check(start==page && ShadowDevice.TraceRows(page,0,1)==5,
                $"adaptive tracing covers every row of a {page}px page exactly once");
        }
        // Real records are expensive to move. Retained data must never
        // wrap into the subpixel actor patch below the viewport.
        var camera=new GpuFrame{Width=7,Height=5,Rows=6,Data=new Receiver[42]};
        camera.Edit(true);
        for(int i=0;i<42;i++)camera.Store(i,Receiver.Background(new(i,0,0)));
        var initial=camera.Data.ToArray();
        int shiftX=0,shiftY=0;
        foreach(var (x,y) in new[]{(2,1),(-3,-2),(2,2),(-1,-1)})
        {
            camera.Edit(false);camera.Scroll(x,y);shiftX+=x;shiftY+=y;
            for(int i=0;i<42;i++)
            {
                int index=i<35?(i%7+shiftX+7)%7+7*((i/7+shiftY+5)%5):i;
                if(camera.Data[camera.Address(i)]!=initial[index])throw new InvalidOperationException("Scrolled camera address");
            }
        }
        check(camera.HeadX==0 && camera.HeadY==0 && camera.Data.SequenceEqual(initial),
            "camera ring scrolls both axes and preserves actor patch addresses without copying receiver records");
        var aGrid=new ProbeLattice(192,192,0,72,1,true,ProbeQuality.Adaptive);
        var bGrid=new ProbeLattice(192,192,0,72,1,true,ProbeQuality.Adaptive).At(43,21);
        check(ShadowDevice.ReachesChange(new(10,10,90),-14,new(22,10,0),new(28,12,1)) &&
            !ShadowDevice.ReachesChange(new(10,10,0),14,new(26,26,0),new(30,30,1)),
            "swept casters invalidate nearby point and pickup lights but retain distant lights");
        var footprints=new LightFootprints();
        var disks=Enumerable.Range(0,67).Select(i=>
            new Vector3(5*i-9,4*(i%11)-2,1.5f+i%13)).ToArray();
        footprints.Build(317,87,disks);
        int missed=0,clear=0;
        for(int v=0;v<87*2;v++)
        for(int u=0;u<317*2;u++)
        {
            float x=u*.5f,y=v*.5f;
            if(footprints.Pixels[(int)x/8+(int)y/8*footprints.Width]!=0)continue;
            clear++;
            if(disks.Any(d=>(d.X-x)*(d.X-x)+(d.Y-y)*(d.Y-y)<=d.Z*d.Z))missed++;
        }
        check(missed==0 && clear>10000,"67 overlapping and clipped lamps cover every changed half-pixel with clean ground left over");
        footprints.Build(317,87,ReadOnlySpan<Vector3>.Empty);
        check(footprints.Pixels.All(v=>v==0),"retired light footprints clear before the next draw");
        var noon=Vector3.Normalize(new Vector3(1,0,1));
        footprints.Shadow(new(32,16,0),new(38,24,12),noon,0,1,true);
        footprints.Shadow(new(260,16,0),new(270,24,14),noon,0,1,true);
        bool Marked(int x)=>footprints.Pixels[x/8+2*footprints.Width]>0;
        check(Marked(18) && Marked(32) && Marked(244) && Marked(268) && !Marked(140),
            "separated casters cover both solar projections without relighting the gap");
        var overhead=new Emitter(new(48,36,66),Vector3.One,144){Ceiling=true};
        var secondPanel=overhead with {Point=new(140,36,66)};
        var hearth=new Emitter(new(23,87,12),Vector3.One,96){Hearth=true};
        var sources=new List<Emitter>{overhead,hearth,secondPanel};
        check(ShadowDevice.SamePanels(sources,new(){hearth with {Color=Vector3.UnitX},overhead,secondPanel}) &&
              ShadowDevice.SamePanels(sources,new(){overhead,secondPanel}),
            "flicker and removal of a hearth keep local ceiling shadows eligible for reuse");
        check(!ShadowDevice.SamePanels(sources,new(){overhead}) &&
              !ShadowDevice.SamePanels(new(){overhead},sources) &&
              !ShadowDevice.SamePanels(sources,new(){overhead,secondPanel with {Color=Vector3.UnitX}}) &&
              !ShadowDevice.SamePanels(sources,new(){overhead,overhead}),
            "adding, removing, tinting or moving a ceiling panel invalidates its cached light");
        check(ShadowDevice.ReturnStage(false,false)==0 && ShadowDevice.ReturnStage(false,true)==12 &&
            ShadowDevice.ReturnStage(true,false)==13 && ShadowDevice.ReturnStage(true,true)==14,
            "local, edited and overlapping surface rows use one schedule");
        var dependencies=new SurfaceLinks(aGrid,192,192);
        dependencies.Touch(new(80,80,2),new(81,81,6),1027);
        check(dependencies.Changes[4*12+4]==new Vector4(3,1,0,0) && dependencies.Changes[0]==default,
            "a moved occluder invalidates adjacent links without touching the opposite corner");
        dependencies.Move(new(0,0,160,192),new(0,0,192,192),1028);
        check(dependencies.Changes[11].X==4 && dependencies.Changes[4*12+4].X==3,
            "streamed bands invalidate geometry links only within connector reach");
        var blocks=new LocalProbes(aGrid);
        var shifted=new LocalProbes(bGrid);
        Vector3 at=new(86,126,15);
        var key=blocks.Address(at);
        check(shifted.Address(at-new Vector3(43,21,0))==key &&
            shifted.Corner(key)+new Vector3(43,21,0)==blocks.Corner(key),
            "adaptive probes stay locked to the same world address across cropped views");
        blocks.Want(at,10);blocks.Want(at+Vector3.UnitX*17,100);
        var firstJob=blocks.Pick()!.Value;
        check(firstJob.Key!=key && blocks.Count==0,"local selection prioritizes the stronger change without publishing");
        blocks.Complete(firstJob);
        blocks.Begin();
        var wrapped=firstJob.Key with {X=firstJob.Key.X+32};
        blocks.Want(blocks.Corner(wrapped),150);
        var replacement=blocks.Pick()!.Value;
        blocks.Complete(replacement);
        check(replacement.Removed==firstJob.Key && blocks.Find(firstJob.Key)<0 && blocks.Find(wrapped)==firstJob.Slot,
            "hash collisions retire the old block without aliasing another world position");
        blocks.Begin();
        blocks.Want(at,100);
        for(int i=0;i<=LocalProbes.Slots;i++)blocks.Complete(blocks.Pick()!.Value);
        check(blocks.Find(wrapped)==-1 && blocks.Find(key)>=0 && blocks.Count==1,
            "unused local lighting expires without waiting for memory pressure");
        var uniformGrid=ProbeQuality.Adaptive with {Refine=false};
        check(ProbeQuality.Adaptive.Components==9 && ProbeQuality.Adaptive.PeakBytes==
            uniformGrid.PeakBytes+LocalProbes.Bytes+uniformGrid.HistoryBytes/2 &&
            ProbeQuality.Adaptive.Warning(16384,ProbeQuality.Adaptive.PeakBytes-1)!=null,
            "memory gate includes all nine diffuse terms, refinement halo, ray scratch and directory");
        double flatError=0;
        for(int n=1;n<=256;n*=2)
        {
            double total=0;
            for(int y=0;y<n;y++)
            for(int x=0;x<n;x++)
            {
                double u=(2*x+1)/(double)n-1,v=(2*y+1)/(double)n-1;
                total+=Math.Pow(1+u*u+v*v,-1.5);
            }
            flatError=Math.Max(flatError,Math.Abs(total*CubePicture.SliceGain(n)/(n*n)-1));
        }
        check(flatError<1e-6,"a uniform radiance field stays equally bright on every integrated cube slice");
        int combinations=0;
        foreach(int face in new[]{1,2,4,8,16})foreach(int width in new[]{32,64,128,256})
        for(int levels=3;levels<=8;levels++)
        {
            var q=new ProbeQuality(face,width,levels);
            if(width<(1<<levels))
            {
                if(q.Valid || q.Warning(16384,long.MaxValue)==null)throw new Exception("invalid parent density");
                continue;
            }
            var grid=new ProbeLattice(192,192,0,72,1,true,q);
            if(grid.Planes.Length!=grid.Layers.Sum(l=>l.Z) || grid.Planes.Length!=q.Steps ||
               grid.Planes.Distinct().Count()!=q.Steps || grid.Planes.Any(p=>p.Z>=grid.Layers[p.Level].Z) ||
               grid.Layers.Any(l=>l.X*l.Size!=q.Page || l.Z<2) ||
               grid.Layers.Zip(grid.Layers.Skip(1)).Any(pair=>pair.First.Far!=pair.Second.Near ||
                   pair.First.X!=2*pair.Second.X || pair.First.Z-1!=2*(pair.Second.Z-1) || 2*pair.First.Size!=pair.Second.Size))
                throw new Exception($"bad grid {q}");
            combinations++;
        }
        check(combinations==90,"all 120 choices either halve spatial intervals while doubling face width or report incompatible depth");
        var expensive=new ProbeQuality(16,256,8);
        check(expensive.Warning(16384,long.MaxValue)!=null && expensive.Warning(32768,2L<<30)!=null &&
            ProbeQuality.Standard.PageBytes+ProbeQuality.Standard.HistoryBytes==265814016,
            "texture dimension and memory guards use 64-bit peak sizes including both histories");

        check(ShadowDevice.Debt(0,8,4,.5)==2 && ShadowDevice.Debt(2,8,12,.5)==0 &&
            ShadowDevice.Debt(0,8,1,1)==4 && ShadowDevice.Debt(0,1,1,1)==0,
            "scheduled probe work is repaid by row cost and never counts the tail twice");
        check(ShadowDevice.SharedBudget(4,2,2)==4 && ShadowDevice.SharedBudget(4,2,60)>1 &&
            ShadowDevice.SharedBudget(4,2,60)<2 && ShadowDevice.SharedBudget(4,2,0)>4,
            "heavy local returns leave progress for global rows and quiet frames repay the work");
        double budget=4;
        for(int i=0;i<20;i++)budget=ShadowDevice.NextBudget(budget,28);
        check(budget==4 && ShadowDevice.NextBudget(budget,450)==budget &&
            ShadowDevice.TraceRows(256,0,1,budget)==4 && ShadowDevice.ReturnRows(16,.5,budget)==16,
            "late frames bound distant work without starving the next bounce or timing idle gaps");
        for(int i=0;i<40;i++)budget=ShadowDevice.NextBudget(budget,15);
        check(budget==5 && ShadowDevice.ReturnRows(16,.01,budget)==32 &&
            ShadowDevice.ReturnRows(16,0,budget)==16 && ShadowDevice.TraceRows(256,255,1,budget)==1,
            "recovered cadence raises the row budget and still completes the exact last row");
        check(ShadowDevice.PatchBudget(16.7)==3 && ShadowDevice.PatchBudget(21)==2 &&
            ShadowDevice.PatchBudget(33)==1,"late presentations defer distant patches but keep one update");
        var lattice=new ProbeLattice(160,160,0,48,.57735f,false);
        check(lattice.Layers.Select(l=>l.Size).SequenceEqual(new[]{4,8,16,32,64,128,256}) &&
            lattice.Layers.All(l=>l.Z==l.X/2+1 && l.X==l.Y && l.X*l.Size==512 && l.FaceCount<=6*l.Count) &&
            lattice.Layers[0].Count>lattice.Layers[^1].Count,
            "spatial cascades trade node density for directional resolution");
        // With physical rays the entire far vertical interval is outside
        // this shallow room. In a taller volume only the outward face is lost.
        var shallow=lattice.Layers[^1];
        check(!shallow.Keeps(0,0,0,4) && !shallow.Keeps(1,1,1,5),
            "a shallow room finishes vertical transport before the far interval");
        var far=new ProbeLattice(160,160,0,128,.57735f,false).Layers[^1];
        check(far.Keeps(0,0,0,4) && !far.Keeps(0,0,0,5) && !far.Keeps(1,1,1,4) && far.Keeps(1,1,1,5) &&
            far.Keeps(0,0,0,0) && !far.Keeps(0,0,0,1) && far.Keeps(0,0,0,2) && !far.Keeps(0,0,0,3),
            "the far grid skips the full face when its interval lies outside the volume");
        check(new ProbeLattice(2,2,0,1,.57735f,false).Layers.All(l=>l.Z>=2),
            "even the shallowest capture has a lower and an upper slice at every resolution");
        var huge=new ProbeLattice(4200,3600,-110,300,.57735f,true);
        check(huge.Layers[0].Count==1_064_960 && huge.Layers.Sum(l=>l.Count)==1_220_216 &&
            huge.Layers.Select(l=>l.Z).SequenceEqual(new[]{65,33,17,9,5,3,2}),
            "every capture spans the full resolution grid from floor to ceiling");
        check(huge.Layers.All(l=>l.Center(0,0,0).Z==0 && l.Center(0,0,l.Z-1).Z==1 &&
            Enumerable.Range(0,l.Z).All(z=>l.Slice(l.Center(0,0,z).Z)==z)),
            "all 134 slices include both physical boundaries and are individually selectable");
        foreach(bool reverse in new[]{false,true})
        {
            var rows=new int[7,2];
            var seen=new HashSet<ProbeLattice.Plane>();
            bool valid=true;
            foreach(var p in ProbeLattice.Schedule)
            {
                int k=p.Level,z=reverse?huge.Layers[k].Z-1-p.Z:p.Z;
                var plane=new ProbeLattice.Plane(k,z);
                valid&=seen.Add(plane);
                if(k<6)for(int q=z/2;q<=(z+1)/2;q++)
                    valid&=rows[k+1,q&1]==q+1 && huge.Layers[k+1].Center(0,0,q).Z==huge.Layers[k].Center(0,0,2*q).Z;
                rows[k,plane.Row]=z+1;
            }
            check(valid && seen.Count==134,$"both bracketing parents survive each rolling slice, reversed={reverse}");
        }
        NativeRooms(check);
        MineProfiles(check);
        int last=0;
        for(int l=0;l<RadianceCascades.Levels;l++)
        {
            check(RadianceCascades.Start(l)==last+1 && RadianceCascades.End(l)>last &&
                RadianceCascades.Rays(l)==(8<<l) && RadianceCascades.Side(l)*RadianceCascades.Rays(l)<=RadianceCascades.Width &&
                RadianceCascades.Pitch(l)*(RadianceCascades.Side(l)-1)==RadianceCascades.Block-(l==0?1:0),
                $"cascade {l} covers contiguous samples and fits its angular atlas including the interpolation border");
            last=RadianceCascades.End(l);
        }
        check(last+RadianceCascades.FaceSamples<RadianceCascades.Block && last*4>64,
            "the full angular hierarchy fits one patch halo and propagates beyond four tiles");
        // A projected receiver can sit almost three tiles above its
        // floor. Test every clipped chart edge and both exterior guards.
        bool fits=true,shared=true;
        foreach(int height in new[]{0,RoomTransport.Height})
        for(int cells=1;cells<=512;cells++)
        {
            int pitch=RoomTransport.Pitch,count=RoomTransport.Count(cells);
            int max=height==0?RoomTransport.Width:RoomTransport.Rows;
            int span=Math.Min(count+4,max);
            for(int c=0;c<cells;c+=RadianceCascades.Block)
            {
                int left=RoomTransport.Origin(c,cells,span),right=left+span*pitch;
                fits&=left%pitch==0 && left<=Math.Max(c*4-RoomTransport.Halo,0) &&
                    right>=Math.Min((c+RadianceCascades.Block)*4+RoomTransport.Halo+height,count*pitch);
                if(count+4<=max)shared&=left==-2*pitch && right==(count+2)*pitch;
            }
        }
        check(fits,"clipped ceiling covers all filter taps and raised contacts through odd and partial patches");
        check(shared,"compact rooms reuse one aligned ceiling with two empty texels at either end");
        var to=new Vector3(.15f,.3f,.9f);
        var a=Emitter.Smooth(Vector3.One,to,.05);
        check(Vector3.Distance(Emitter.Smooth(a,to,.05),Emitter.Smooth(Vector3.One,to,.1))<.00001f &&
            a.X>to.X && a.X<a.Z && Emitter.Sample(0x00ffffff)==default && Emitter.Sample(0xff101010)==default &&
            Emitter.Sample(0xff0000ff)==Vector3.UnitX,"screen tint follows elapsed time and excludes dark trim and transparent pixels");
        check(Emitter.Smooth(to,to+new Vector3(.0000005f),.1)==to,
            "sub-channel roundoff in an unchanged panel does not requeue the light field");
        var warm=new Vector3(1,.62f,.25f);
        var full=Emitter.FlameTint(new(62,30,10),warm);
        var low=Emitter.FlameTint(new(21,11,6),warm);
        check(Emitter.FlameTint(default,warm)==warm && full.X>low.X && low.X>.7f &&
              full.Y<full.X && full.Z<full.Y && Emitter.FlameTint(new(90,190,265),warm).Z>.8f,
              "the measured two-flame tint respects palette, caps exposure and falls back for empty frames");
        var local=new Emitter(new(0,0,0),Vector3.One,96,ReplacedLive:true);
        check(local.Reaches(new(0,0,10,10,0,0),default) &&
            !local.Reaches(new(110,0,10,10,0,0),default),"camera culling respects the full physical light radius");
        var frame=new GpuFrame {Window=new(110,0,10,10,0,0)};
        frame.CaptureFixture(local);
        frame.ResolveLights();
        frame.ResolveLights();
        check(frame.Fixtures.Count==1,"outer radiance sees an offscreen light exactly once across repeated draws");
        var bins=new FixtureTiles();
        var lights=Enumerable.Range(0,128).Select(i=>local with {Point=new(i,0,8)}).ToList();
        var ids=new int[128];
        bins.Pack(lights,ids,ids,new float[128]);
        var entry=bins.Pixels[-bins.Top*bins.Width+2-bins.Left];
        check(entry.Y==128 && bins.Pixels[(int)entry.X+127*3].X==127 && FixtureTiles.Cell(-1)==-1,
            "a tile crossing the uniform limit retains all 128 entries and negative world coordinates");
    }

    static void NativeRooms(Action<bool,string> check)
    {
        const string saloon="Saloon",key="Saloon_MapLight__5_9";
        var role=InteriorLight.Identify(saloon,saloon,key,true,false);
        check(role==InteriorLightKind.Map && InteriorLight.Identify(saloon,null,"Saloon_Fireplace_22_17_1",false,false)==InteriorLightKind.Fireplace &&
              InteriorLight.Identify("WizardHouse",null,"WizardHouse_3",false,false)==InteriorLightKind.Cauldron,
              "built-in sconces, fireplaces and cauldron fires come from the current room");
        check(InteriorLight.Identify("SeedShop",null,key,true,false)==null &&
              InteriorLight.Identify(saloon,"FarmHouse",key,true,false)==null && InteriorLight.Identify(saloon,saloon,key,true,true)==null &&
              InteriorLight.Identify(saloon,"",key,false,false)==null && InteriorLight.Identify(saloon,"","Furniture_Saloon_1_1",false,false)==null &&
              InteriorLight.Identify(saloon,"","Saloon_WindowLight__1_1",false,false)==null,
              "exclude other rooms, the player, placed furniture and window masks from the map light list");
        const int w=96,h=96;
        byte[] rgb=new byte[w*h*3];int[] ids=new int[w*h];
        var ground=new Sprite(Kind.Ground,0,0,w,h);
        var wall=new Sprite(Kind.Prop,8,8,48,32);
        var background=new Frame(w,h,rgb,ids,new[]{ground,wall},Array.Empty<Vector2>()){Indoors=true};
        var room=new Scene(background);
        for(int y=21;y<26;y++)for(int x=22;x<27;x++)
        {
            int p=y*w+x;
            ids[p]=1;
            room.Height[p]=47.5f-y;
            rgb[p*3]=255;rgb[p*3+1]=244;rgb[p*3+2]=192;
        }
        var pin=new InteriorLight(InteriorLightKind.Map,new(24,40));
        var face=LampFace.Locate("Maps/townInterior",32,1344,16,16);
        var socket=pin.Fit(room,face);
        var sconce=pin.CaveLamp(room,face);
        check(sconce is { FittedBulb:true, Reach:208 } lamp && lamp.Color.X>=7 && lamp.Color.Y>=5 &&
            ArtCamera.Project(lamp.Point)==new Vector2(24.5f,23.5f) &&
            pin.CaveLamp(new Scene(background with {Rgb=new byte[rgb.Length]}),face)==null,
            "only painted lit sconces gain the stronger chamber pool and retain bulb registration");
        check(socket is {ReplacedLive:true} bulb && bulb.Color.X>bulb.Color.Y && bulb.Color.Y>bulb.Color.Z &&
              bulb.Point.Z>room.Height[w*24+24] && ArtCamera.Project(bulb.Point)==new Vector2(24.5f,23.5f),
              "a map marker on the floor below a painted sconce emits from the visible bulb at game pitch");
        check(pin.Fit(room) is { } pool && pool.Point==new Vector3(24,40,42) &&
              LampFace.Locate("Maps/townInterior",32,1450,16,16)==null &&
              LampFace.Locate("Maps/townInterior",32,1073,16,16)==null &&
              LampFace.Locate("Maps/townInterior",32,1067,16,16)==null &&
              LampFace.Locate("Maps/Mod",32,1344,16,16)==null && LampFace.Locate("Maps/townInterior",16,1344,16,16)==null,
              "unmarked pools light from above without turning bright beds, exhibits, billiards or modded atlas tiles into lamps");
        check(LampFace.Locate("Maps/townInterior",32,1297,0,16) is { } left &&
              LampFace.Locate("townInterior.png",32,1298,16,16)==left &&
              LampFace.Locate("Maps/Mines/mine",16,81,16,0) is { } west &&
              LampFace.Locate(@"Maps\Mines\mine.xnb",16,82,32,0)==west &&
              LampFace.Locate("Maps/Mines/mine_frost",16,81,16,0)==west &&
              LampFace.Locate("Maps/Mines/mine_lava",16,81,16,0)==west &&
              LampFace.Locate("Maps/Mines/mine_slime",16,81,16,0)==west &&
              LampFace.Locate("Maps/townInterior",32,1866,0,16) is {Surface:LampSurface.Forge} forge &&
              Enumerable.Range(1864,6).All(tile=>
                  LampFace.Locate("Maps/townInterior",32,tile,(tile&1)*16,16)==forge),
              "two markers flanking one table lamp, mine bulb or forge share one physical source");
        check(face?.Sample(new Scene(background with {Rgb=new byte[rgb.Length]}))==null &&
              face?.Sample(new Scene(background with {Sprites=new[]{ground,new Sprite(Kind.Furniture,8,8,48,32)}}))==null,
              "an unlit or covered socket cannot illuminate the room from a hidden light bulb");
        var furnace=new Scene(background with {Rgb=new byte[rgb.Length]});
        var aperture=LampFace.Locate("Maps/townInterior",32,1864,32,32)!.Value;
        for(int y=35;y<=48;y++)for(int x=41;x<=55;x++)
        {
            int p=y*w+x;
            bool ember=y is >=36 and <=40;
            furnace.Height[p]=47.5f-y;
            furnace.Frame.Rgb[3*p]=255;
            furnace.Frame.Rgb[3*p+1]=(byte)(ember?5:190);
            furnace.Frame.Rgb[3*p+2]=(byte)(ember?5:96);
        }
        check(aperture.Sample(furnace) is { } heat && ArtCamera.Project(heat.Point)==new Vector2(48.5f,38.5f) &&
              heat.Point.Z>16 && heat.Color.X>heat.Color.Y && heat.Color.Y>heat.Color.Z && heat.Color.Z>.04f,
              "forge color includes the orange hearth but the source clears the sill at the red flame");
        var below=(pin with {Pixel=new(24,72)}).Fit(room,face);
        check(below==socket && LampFace.Locate("Maps/townInterior",32,936,16,16)==null &&
              LampFace.Locate("Maps/townInterior",32,1382,16,16) is {Surface:LampSurface.Sign},
              "a distant marker stays on the same sconce and bare forge masonry alone is not a bulb");
        var fire=new InteriorLight(InteriorLightKind.Fireplace,new(72,44)).Fit(room);
        var red=InteriorLight.Modulate(fire,new(0,.25f,.5f),1,2);
        check(fire is { } original && red is {ReplacedLive:true} hearth &&
              hearth.Color==original.Color*new Vector3(1,.75f,.5f) &&
              hearth.Color.X>hearth.Color.Y && hearth.Color.Y>hearth.Color.Z && ArtCamera.Project(hearth.Point)==new Vector2(72,44) &&
              InteriorLight.Modulate(fire,Vector3.One,1,2)==null && InteriorLight.Modulate(fire,default,0,2)==null &&
              InteriorLight.Modulate(fire,default,1,float.NaN)==null,
              "native hearth masks preserve the flame point and quench at transparent or unlit entries");
        check(pin.Fit(new Scene(background with {Indoors=false}))==null &&
              (pin with {Pixel=new(-1,8)}).Fit(room)==null && (pin with {Pixel=new(w,12)}).Fit(room)==null &&
              (pin with {Pixel=new(20,float.NaN)}).Fit(room)==null,
              "interior light markers cannot project beyond a capture or into an outdoor map");
    }

    internal static unsafe void Hardware(ShadowDevice gpu,Targets outputs,Func<uint,uint[]> read,
        Action<bool,string> check,bool benchmark,ShadowContext host,bool timings=false)
    {
        uint target=outputs.Color;
        const int w=320,h=180;
        Scene Room(byte green,bool indoor=false)
        {
            var rgb=Enumerable.Repeat((byte)128,w*h*3).ToArray();
            var room=new Scene(new Frame(w,h,rgb,new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()){Indoors=indoor});
            for(int y=48;y<80;y++)for(int x=0;x<w;x++)
            {
                int i=y*w+x;
                room.Height[i]=80-y-.5f;
                room.SurfaceNormal[i]=Vector3.UnitY;
                rgb[i*3]=235;rgb[i*3+1]=rgb[i*3+2]=green;
            }
            return room;
        }
        // The same unbroken field, with and without its own ground triangles
        // in the depth map. A low torch must never see the floor as a blocker.
        var field=new Scene(new Frame(w,h,Enumerable.Repeat((byte)160,w*h*3).ToArray(),new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()){Reconstruction=Reconstruction.Game});
        var light=new GpuFrame();
        light.Begin(field,Array.Empty<Cutout>(),w,h,new(-500,0,0),Sky.Interior,default,Vector3.UnitZ,true);
        light.Settings=new(){AmbientOcclusionPercent=0};
        light.Fixtures.Add(Emitter.Fire(field,new(160,90),false));
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            light.Data[y*w+x]=new(new(x+.5f,y+.5f,0,1),new(Vector3.UnitZ,0),new(Vector3.UnitZ,.9f),
                new(200,200,200,-1),default,default);
        var land=new MeshBuilder();
        land.Quad(new(0,0,0),new(w,0,0),new(w,h,0),new(0,h,0));
        light.Landscape=new[]{new ModelInstance(land.Finish(),default)};
        // For focused iteration on moving mine lights the smaller field uses
        // the same code path. Full hardware gates and all grid checks keep
        // their production resolution.
        bool quick=Environment.GetEnvironmentVariable("PBR_TEST_SMALL_FIELD")=="1";
        if(quick)gpu.RequestGrid(new(2,32,4));
        uint[] FieldImage(bool shadows)
        {
            light.Shadows=shadows;
            int draws=0;
            // Comparisons must use the same settled return on both sides.
            // The old 80-frame cap ended halfway through the first field.
            do{gpu.Composite(light,new(target));}
            while(gpu.PendingLights && ++draws<12*ProbeLattice.Schedule.Length);
            return read(target);
        }
        var clean=FieldImage(false);
        var cast=FieldImage(true);
        check(clean.SequenceEqual(cast),"low torches leave a smooth unbroken pool of light on level ground");
        // The ray from a distant wall socket crosses the same receiver
        // for the entire pose sequence. Let the probe chart settle first.
        var source=light.Fixtures[0];
        light.Fixtures[0]=new(new(112,90,15),new(2.2f),136);
        var plate=new MeshBuilder();
        plate.Quad(new(160,80,0),new(160,100,0),new(160,100,18),new(160,80,18));
        var jelly=new ModelInstance(plate.Finish(),default);
        const int sample=90*w+178;
        var full=FieldImage(true)[sample];
        int Channel(uint c,int k)=>(int)((c>>(8*k))&255);
        uint Through(Vector3 pass)
        {
            light.Moving=new[]{jelly with {Transmission=pass}};
            return FieldImage(true)[sample];
        }
        var opaque=Through(default);
        bool tinted=true;
        for(int channel=0;channel<3;channel++)
        {
            var pixel=Through(SlimeLight.Transmission((byte)(channel==0?240:10),
                (byte)(channel==1?240:10),(byte)(channel==2?240:10)));
            int dominant=Channel(pixel,channel);
            tinted&=dominant>3*Channel(pixel,(channel+1)%3) && dominant>3*Channel(pixel,(channel+2)%3) &&
                dominant<Channel(full,channel);
        }
        check(tinted && Channel(opaque,0)==0 && Channel(full,0)>12,
            "red, green and blue slime poses transmit only tinted lamp light after the distant probes settle");
        light.Moving=new[]{jelly with {Transmission=new(.7f,.1f,.1f)},jelly with {Offset=new(5,0,0)}};
        check(Channel(FieldImage(true)[sample],0)==0,"an opaque caster behind a slime still blocks its transmitted light");
        var stone=PropShape.Make(Kind.Rock,PropChecks.Pixels(),false)!.Place(152,80);
        light.Moving=field.World.Instances(new[]{stone});
        var blocked=FieldImage(true);
        light.Moving=Array.Empty<ModelInstance>();
        var uncovered=FieldImage(true);
        check(Enumerable.Range(0,w*h).Count(i=>i%w>=168 && Channel(blocked[i],0)+10<Channel(uncovered[i],0))>12 &&
            uncovered[sample]==full,"a breakable rock shadows the far floor and mining it clears that shadow");
        // Compare identical low-power sockets on the same white floor. The
        // cave has a lower peak but a greater fraction reaches the outer floor.
        gpu.Inspect=LightInspection.Direct;
        light.Fixtures.Clear();
        light.Fixtures.Add(new(new(160.5f,90.5f,20),new(.45f),192));
        var ordinary=FieldImage(true);
        light.Sky=Sky.Cave(null);
        var cave=FieldImage(true);
        int Near(uint[] a)=>Channel(a[90*w+160],0);
        int Outer(uint[] a)=>Channel(a[90*w+230],0);
        // Compare energy ratios before the sRGB display transform.
        float Power(int b)=>SurfaceRadiometry.Linear(b/255f);
        check(Near(cave)>40 && Power(Near(cave))*3<Power(Near(ordinary))*2 &&
            Power(Outer(cave))*Power(Near(ordinary))>Power(Outer(ordinary))*Power(Near(cave))*2,
            $"cave sockets spread a dimmer peak over a wider pool ({Near(cave)}/{Outer(cave)} vs {Near(ordinary)}/{Outer(ordinary)})");
        // Isolate the moving contribution from static room bounce and
        // from the colored shadow behind the slime. Use a side receiver.
        gpu.Inspect=LightInspection.Bounce;
        const int nearGel=101*w+160,farGel=146*w+160;
        var bare=FieldImage(true);
        var green=jelly with {Transmission=SlimeLight.Transmission(12,235,30)};
        light.Moving=new[]{green};
        int oldPasses=gpu.ProbePasses;
        var litGel=FieldImage(true);
        int Added(uint[] image,int c)=>Channel(image[nearGel],c)-Channel(bare[nearGel],c);
        float Returned(uint[] image,int c)=>Power(Channel(image[nearGel],c))-Power(Channel(bare[nearGel],c));
        // A shadowing body also subtracts energy from surfaces which
        // return light through the room. Require no extra tint, rather
        // than keeping a false, unshadowed bounce in the history.
        bool NoGain(uint after,uint before)=>Enumerable.Range(0,3).All(k=>Channel(after,k)<=Channel(before,k));
        bool SameByte(uint after,uint before)=>Enumerable.Range(0,3).All(k=>Math.Abs(Channel(after,k)-Channel(before,k))<=1);
        check(Returned(litGel,1)>.003f && Returned(litGel,1)>4*Returned(litGel,0) &&
            NoGain(litGel[farGel],bare[farGel]) && gpu.ProbePasses==oldPasses,
            $"green slime scatters the local probe color to nearby floor without rebaking the room (+{Added(litGel,1)} green, +{Added(litGel,0)} red, far {litGel[farGel]:x8}/{bare[farGel]:x8}, {gpu.ProbePasses-oldPasses} chart passes)");
        // A wall top below the gel centre can face it without being part
        // of the supporting floor. Orbit uses the same untagged position.
        var floorReceiver=light.Data[nearGel];
        light.Data[nearGel]=floorReceiver with {Position=new(160.5f,101.5f,4,1)};
        var high=FieldImage(true);
        light.Moving=Array.Empty<ModelInstance>();
        uint bareCap=FieldImage(true)[nearGel];
        // The body still masks the lamp and can subtract one rounding
        // step of reflected light from the cap. No channel may gain.
        check(NoGain(high[nearGel],bareCap) && SameByte(high[nearGel],bareCap),$"slime scatter cannot climb onto a raised wall cap ({high[nearGel]:x8}/{bareCap:x8})");
        light.Data[nearGel]=floorReceiver;
        // This thin partition is absent from the coarse terrain field.
        // The ceiling depth must block it with or without a moving map.
        var gelDivider=new MeshBuilder();
        gelDivider.Quad(new(150,97,0),new(170,97,0),new(170,97,18),new(150,97,18));
        var gelBarrier=new ModelInstance(gelDivider.Finish(),default);
        var openFloor=light.Landscape;
        light.Landscape=new[]{openFloor[0],gelBarrier};
        var gelScreened=FieldImage(true);
        light.Moving=new[]{green};
        check(FieldImage(true)[nearGel]==gelScreened[nearGel],
            "a narrow static divider stops the green floor return across a corridor");
        light.Landscape=openFloor;
        light.Moving=new[]{green,gelBarrier};
        var gelBlock=FieldImage(true);
        check(NoGain(gelBlock[nearGel],bare[nearGel]),
            $"a movable rock blocks gel bounce independently of the static wall depth ({gelBlock[nearGel]:x8} vs {bare[nearGel]:x8})");
        light.Moving=new[]{jelly with {Transmission=SlimeLight.Transmission(5,14,250)}};
        var blueGel=FieldImage(true);
        check(Returned(blueGel,2)>.003f && Returned(blueGel,2)>4*Returned(blueGel,1),
            $"a different color on the same pose changes the returned spectrum ({Returned(blueGel,2):G3} blue vs {Returned(blueGel,1):G3} green)");
        light.Moving=new[]{green with {Offset=new(64,0,0)}};
        var movedGel=FieldImage(true);
        light.Moving=Array.Empty<ModelInstance>();
        var clearedGel=FieldImage(true);
        check(NoGain(movedGel[nearGel],bare[nearGel]) && Enumerable.Range(0,w*h).All(i=>SameByte(clearedGel[i],bare[i])),
            $"moving and removing the slime leave no stain in the cascade history ({movedGel[nearGel]:x8} vs {bare[nearGel]:x8}, {Enumerable.Range(0,w*h).Count(i=>clearedGel[i]!=bare[i])} different)");
        light.Fixtures.Clear();
        light.Moving=new[]{green};
        var darkGel=FieldImage(true);
        check((darkGel[nearGel]&0xffffff)==0,"a slime cannot return energy when the chamber and the cursor are dark");
        gpu.Inspect=LightInspection.Direct;
        // Ceiling transport borrows the pose texture units. A translucent
        // creature must leave exactly the same cursor on compute and idle draws.
        var previousSource=light.Source;
        light.Source=new(130,90,18);
        light.Moving=new[]{jelly with {Transmission=new(.08f,.62f,.12f)}};
        int priorSolves=gpu.CeilingSolves;
        gpu.Composite(light,new(target));
        var updating=read(target);
        var steady=FieldImage(true);
        check(gpu.CeilingSolves>priorSolves && Channel(steady[90*w+144],0)>20 && updating.SequenceEqual(steady),
            "a stationary cursor stays pixel stable in a slime room during and after a ceiling solve");
        light.Moving=Array.Empty<ModelInstance>();
        light.Source=previousSource;
        gpu.Inspect=LightInspection.Combined;
        // Count distinct cast directions in one draw with all four lamps.
        foreach(var point in new Vector3[]{new(96,90,16),new(224,90,16),new(160,26,16),new(160,154,16)})
            light.Fixtures.Add(new(point,new(1.1f),192));
        var emptyRoom=FieldImage(true);
        // Use the low-profile stone from mine floor 5 rather than the taller generic boulder.
        var ridge=PropShape.Make(Kind.Rock,Enumerable.Repeat(0xff8ab755u,256).ToArray(),false,
            boulder:Boulder.OreRidge)!.Place(152,80);
        light.Moving=field.World.Instances(new[]{ridge});
        var roomWithStone=FieldImage(true);
        // A fixed sRGB difference grows or shrinks with exposure, other
        // lamps and the ceiling return. Measure each lamp's blocked linear
        // energy and check superposition in the four-lamp field.
        var lamps=light.Fixtures.ToArray();
        var posed=light.Moving;
        var originalSettings=light.Settings;
        light.Settings=originalSettings with {IndirectPercent=0};
        Vector4[] LampField(bool withStone)
        {
            light.Moving=withStone?posed:Array.Empty<ModelInstance>();
            gpu.AuditCamera=true;
            gpu.Composite(light,new(target));
            if(gpu.AuditCamera || gpu.CameraHits!=w*h)throw new Exception("Unmapped mine floor");
            return gpu.CameraAudit!;
        }
        var allOpen=LampField(false);
        var allBlocked=LampField(true);
        var totalLoss=allOpen.Select((p,i)=>p.X-allBlocked[i].X).ToArray();
        var sumLoss=new float[w*h];
        var prints=new List<int>();
        foreach(var lamp in lamps)
        {
            light.Fixtures.Clear();light.Fixtures.Add(lamp);
            var single=LampField(false);
            var occluded=LampField(true);
            for(int i=0;i<w*h;i++)sumLoss[i]+=single[i].X-occluded[i].X;
            int dx=Math.Sign(160-lamp.Point.X),dy=Math.Sign(90-lamp.Point.Y),hits=0;
            for(int along=9;along<=26;along++)
            for(int across=-7;across<=7;across++)
            {
                int i=(90+dy*along+dx*across)*w+160+dx*along-dy*across;
                if(single[i].X>.0001f && occluded[i].X<single[i].X*.45f && totalLoss[i]>.5f*single[i].X &&
                    Channel(roomWithStone[i],0)<Channel(emptyRoom[i],0))hits++;
            }
            prints.Add(hits);
        }
        light.Fixtures.Clear();light.Fixtures.AddRange(lamps);
        light.Settings=originalSettings;
        var difference=totalLoss.Select((loss,i)=>MathF.Abs(loss-sumLoss[i])).Max();
        check(prints.All(p=>p>8) && difference<.0006f,
            $"one rock blocks each of four wall lamps and their linear losses sum ({string.Join(", ",prints)}, max {difference:G3})");
        for(int j=0;j<12;j++)light.Fixtures.Add(new(new(98+9*j,32,24),new(.05f),192));
        light.Fixtures.Add(light.Fixtures[0]);
        FieldImage(true);
        check(gpu.MovingLights==16 && gpu.MovingSamples==64,"sixteen mine sockets keep their own moving shadows while coincident sources share depth");
        light.Moving=Array.Empty<ModelInstance>();
        light.Fixtures.Clear();
        // Isolate the faint tail of a mine lamp beyond the old depth cut.
        // Amplify just this fixture for the 8-bit comparison.
        var roomSettings=light.Settings;
        light.Settings=roomSettings with {IndirectPercent=0};
        light.Fixtures.Add(new(new(10,90,24),new(24),208));
        var distantClear=FieldImage(true);
        light.Moving=field.World.Instances(new[]{stone});
        var distantShadow=FieldImage(true);
        int distantPixels=Enumerable.Range(0,w*h).Count(i=>i%w is >=169 and <=188 &&
            Channel(distantShadow[i],0)+5<Channel(distantClear[i],0));
        check(distantPixels>8,$"a distant sconce shadows the floor past 144 units ({distantPixels} pixels)");
        light.Moving=Array.Empty<ModelInstance>();
        light.Settings=roomSettings;
        light.Fixtures.Clear();
        light.Fixtures.Add(new(new(100,90,24),new(3,1,.3f),64));
        gpu.Inspect=LightInspection.Bounce;
        var litRoom=FieldImage(true);
        var far=90*w+180;
        var openField=light.Landscape;
        var rockWall=new MeshBuilder();
        rockWall.Quad(new(152,0,0),new(152,h,0),new(152,h,MineLobbyArt.WallTop),new(152,0,MineLobbyArt.WallTop));
        light.Landscape=new[]{openField[0],new ModelInstance(rockWall.Finish(),default)};
        var screenedCave=FieldImage(true);
        check((screenedCave[far]&0xffffff)==0 && Channel(screenedCave[90*w+132],0)>2,
            $"the full-height mine wall stops ceiling bounce but leaves the lit chamber bright ({screenedCave[far]:x8}, {screenedCave[90*w+132]:x8})");
        light.Landscape=openField;
        light.Fixtures.Clear();
        var darkRoom=FieldImage(true);
        check(Channel(litRoom[far],0)>Channel(litRoom[far],2) && Channel(litRoom[far],0)>2 &&
              (darkRoom[far]&0xffffff)==0,
              $"underground reflected light colors the floor beyond lamp range and clears when extinguished ({litRoom[far]:x8})");
        gpu.Inspect=LightInspection.Combined;
        // Keep point and color identical while changing only the source
        // volume. Probe cache identity must follow the profile, not the cube.
        light.Settings=roomSettings;
        var flame=source with {Color=new(2.5f,.8f,.24f),Reach=100};
        light.Fixtures.Add(flame);
        gpu.Inspect=LightInspection.Send;
        var fireSend=FieldImage(true);
        int beforeProfileChange=gpu.ProbePasses;
        light.Fixtures[0]=flame with {Profile=MineSource.Shaft};
        var apertureSend=FieldImage(true);
        check(!fireSend.SequenceEqual(apertureSend) && gpu.ProbePasses>beforeProfileChange && gpu.FixtureUpdates==0,
            "changing a flame to a shaft changes the cascade senders and reuses stationary shadow depth");
        light.Fixtures[0]=flame;
        light.Moving=field.World.Instances(new[]{stone});
        FieldImage(true);
        check(gpu.MovingLights==1 && gpu.MovingSamples==4 && light.Fixtures.Count==1 && light.Fixtures[0]==flame,
            "the flame casts from four texture clusters while the game keeps one lamp");
        // Cursor quadrature must never select the fixture's sample count.
        light.Source=new(150,90,20);
        gpu.Inspect=LightInspection.Direct;
        var liveMine=FieldImage(true);
        check(gpu.CursorFaces==12 && gpu.MovingSamples==4,
            "one cursor cube per caster layer preserves all four mine light regions");
        light.Source+=new Vector3(12,0,0);
        FieldImage(true);
        light.Source-=new Vector3(12,0,0);
        check(FieldImage(true).SequenceEqual(liveMine) && gpu.CursorFaces==12,
            "returning to the centered hand light restores the exact cave image");
        light.Source=previousSource;
        light.Moving=Array.Empty<ModelInstance>();
        gpu.Inspect=LightInspection.Bounce;
        var indirectFire=FieldImage(true);
        light.Fixtures[0]=flame with {Profile=MineSource.Wall};
        var indirectWall=FieldImage(true);
        check(Channel(indirectFire[far],0)>Channel(indirectFire[far],2) && Channel(indirectWall[far],0)>0 &&
              !indirectFire.SequenceEqual(indirectWall),"textured fire and shaded glass cast different colored indirect fields");
        light.Fixtures.Clear();
        light.Source=new(160,90,16);
        var cursorOnly=FieldImage(true);
        light.Source=previousSource;
        var noCursor=FieldImage(true);
        check(Channel(cursorOnly[far],0)>Channel(noCursor[far],0) && (noCursor[far]&0xffffff)==0,
            "the hand light alone drives the cave cascades and clears its old footprint");
        if(benchmark || timings)
        {
            var sync=(delegate* unmanaged<void>)host.Get("Finish");
            gpu.Inspect=LightInspection.Combined;
            for(int i=0;i<10;i++)
                light.Fixtures.Add(new(new(32+64*(i%5),44+92*(i/5),23),new(.65f,.51f,.28f),208,
                    FittedBulb:true){Profile=MineSource.Wall});
            light.Moving=field.World.Instances(new[]{ridge});
            {
                FieldImage(true);
                double[] elapsed=new double[90];
                for(int i=-20;i<elapsed.Length;i++)
                {
                    light.Source=new(156+98*MathF.Sin(i*.05f),90,18);
                    sync();
                    long start=Stopwatch.GetTimestamp();
                    gpu.Composite(light,new(target));
                    sync();
                    if(i>=0)elapsed[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                }
                Array.Sort(elapsed);
                Console.WriteLine($"Mine {w}x{h} ten lamps, moving hand and stone, median {elapsed[45]:F2} p95 {elapsed[85]:F2} ms, {gpu.FixtureBytes>>20} MiB fixture atlas");
            }
            light.Source=previousSource;
            light.Moving=Array.Empty<ModelInstance>();
            light.Fixtures.Clear();
        }
        light.Settings=roomSettings;
        light.Sky=Sky.Interior;
        gpu.Inspect=LightInspection.Combined;
        light.Fixtures.Add(source);
        FieldImage(true);
        land.Quad(new(177,80,0),new(177,100,0),new(177,100,12),new(177,80,12));
        light.Landscape=new[]{new ModelInstance(land.Finish(),default)};
        var fence=FieldImage(true);
        check((fence[w*90+189]&255)==0 && (fence[w*90+131]&255)>0,
            "a real fence still blocks the low torch on just one side");
        if(quick)
        {
            gpu.RequestGrid(ProbeQuality.Standard);
            gpu.Composite(light,new(target));
            gpu.SelectCube(ProbeQuality.Standard.Levels-1,new(.25f,.75f,.75f));
        }
        AirChecks.Hardware(gpu,target,read,check,benchmark,host,light);
        var red=Room(12);
        var placement=new GpuFrame();
        var prior=RenderSettings.Current;
        var cursorAt=new Vector3(74,85,30);
        try
        {
            var roomSky=Sky.Interior with {Room=true};
            RenderSettings.Current=new();
            placement.Begin(Room(12,true),Array.Empty<Cutout>(),1,1,cursorAt,roomSky,default,Vector3.UnitY,true);
            bool started=placement.CursorLight && placement.Source==cursorAt;
            RenderSettings.Current=prior with {IsolateCeiling=true};
            placement.Begin(Room(12,true),Array.Empty<Cutout>(),1,1,cursorAt,roomSky,default,Vector3.UnitY,true);
            bool parkedStudy=!placement.CursorLight && placement.Source==cursorAt;
            RenderSettings.Current=prior;
            placement.Begin(Room(12,true),Array.Empty<Cutout>(),1,1,cursorAt,Sky.Interior,default,Vector3.UnitY,true);
            check(started && parkedStudy && placement.CursorLight && placement.Source==cursorAt,
                "study isolation can mute an equipped lamp without displacing focus or affecting ordinary rooms");
        }
        finally{RenderSettings.Current=prior;}
        var gray=Room(235);
        var wall=new MeshBuilder();
        wall.Quad(new(0,80,0),new(w,80,0),new(w,80,32),new(0,80,32));
        var mesh=wall.Finish();
        var packet=new GpuFrame();
        var sky=Sky.At(1320,1140,1200,0,0);
        packet.Begin(red,Array.Empty<Cutout>(),w,h,new(-500,0,0),sky,Vector3.Zero,Vector3.UnitZ,true);
        packet.Landscape=new[]{new ModelInstance(mesh,Vector3.Zero)};
        packet.Settings=new(){AmbientOcclusionPercent=0};
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            var face=red.SurfaceNormal[i];
            float z=red.Height[i];
            packet.Data[i]=new(new(x+.5f,y+.5f+z,z,1),new(face,0),new(face,.9f),new(100,100,100,-1),default,default);
        }
        // An opaque wall and a projected two-pane opening. Swap only the
        // albedo under the direct beam. At the wall, direct must be identical
        // while the settled indirect changes hue outside the lit pixels.
        var paneData=new Vector4[WindowLight.Stride];
        paneData[0]=new(152,80,32,3);
        for(int row=8;row<24;row++)
        for(int u=2;u<14;u++)
            if(row is <15 or >17)paneData[1+16*row+u]=Vector4.One;
        packet.Windows=new(paneData);
        packet.Sky=sky with {Beam=Vector3.One,Direction=Vector3.Normalize(new(0,-1,1))};
        uint[] Study(byte r,byte g,LightInspection inspection,Material? finish=null,bool indoor=false)
        {
            var scene=Room(128,indoor);
            for(int v=88;v<105;v++)for(int u=152;u<168;u++)
            {
                int p=3*(v*w+u);
                if(finish.HasValue)scene.Materials[v*w+u]=finish.Value;
                scene.Frame.Rgb[p]=r;scene.Frame.Rgb[p+1]=g;scene.Frame.Rgb[p+2]=8;
            }
            packet.World=scene;
            gpu.Inspect=inspection;
            Settle();
            return read(target);
        }
        var rear=(packet.Windows,packet.Sky,packet.Landscape);
        var cutaway=(Vector4[])paneData.Clone();
        cutaway[0].Y=112;
        packet.Windows=new(cutaway);
        packet.Sky=packet.Sky with {Direction=Vector3.Normalize(new(0,1,1))};
        packet.Landscape=new[]{new ModelInstance(mesh,new(0,32,0))};
        var dawn=Study(255,8,LightInspection.Direct);
        var morningSend=Study(255,8,LightInspection.Send);
        var beamEdge=new List<int>();
        for(int i=0;i<=4;i++)
        {
            var shifted=(Vector4[])cutaway.Clone();
            shifted[0].X+=i*.25f;
            packet.Windows=new(shifted);
            var shiftedBeam=Study(255,8,LightInspection.Direct);
            beamEdge.Add((int)(shiftedBeam[90*w+154]&255));
        }
        check(beamEdge.Zip(beamEdge.Skip(1)).All(pair=>pair.First>pair.Second) && beamEdge[^1]==0,
            $"a moving window casts a continuous fractional edge ({string.Join(", ",beamEdge)})");
        check((dawn[90*w+162]&255)>0 && (dawn[96*w+162]&255)==0 && (dawn[112*w+162]&255)==0 &&
            (dawn[102*w+162]&255)>0 && (morningSend[90*w+162]&255)>0,
            "morning sun enters the cutaway, preserves the mullion and reaches the probe sender");
        (packet.Windows,packet.Sky,packet.Landscape)=rear;
        // Compare the actual sunlit pixels with intersections through the
        // opening in physical space. A linear screen animation would fail.
        gpu.Inspect=LightInspection.Direct;
        var originalScale=packet.Scale;
        packet.Scale=Reconstruction.Game;
        int lastReach=0;
        foreach(int minute in new[]{930,975,1020})
        {
            var roomSun=Sky.At(minute,1140,1200,0,0).Inside(false);
            packet.Sky=roomSun with {Beam=roomSun.WindowBeam};
            var ray=packet.Scale.Stored(roomSun.Direction);
            Draw();
            var patch=read(target);
            int expected=0,matched=0,spill=0,reach=0;
            for(int v=84;v<h;v++)for(int u=0;u<w;u++)
            {
                // Pane transmission is bilinear at the edges. Check the
                // physical ray against the same fractional glass aperture
                // as moving receivers, including the half-texel fringe.
                float transmission=packet.Windows.Coverage(new(u+.5f,v+.5f,0),ray);
                bool paneOpen=transmission>=.5f;
                bool lit=(patch[v*w+u]&255)>15;
                if(paneOpen)expected++;
                if(lit && transmission==0)spill++;
                if(lit && paneOpen){matched++;reach=Math.Max(reach,v);}
            }
            check(expected>0 && matched>.98f*expected && spill==0 && reach>lastReach,
                $"solar minute {minute} projects both panes onto the floor ({matched}/{expected}, {spill} stray, end row {reach})");
            lastReach=reach;
        }
        packet.Scale=originalScale;
        packet.Sky=rear.Sky;
        var sunlight=Study(255,8,LightInspection.Direct);
        check((sunlight[90*w+160]&255)>0 && (sunlight[96*w+160]&255)==0 && (sunlight[90*w+145]&255)==0 &&
            (sunlight[70*w+160]&255)==0 && Study(8,255,LightInspection.Direct).SequenceEqual(sunlight),
            "window projects the real crossbar and a rug albedo swap cannot color direct light on another surface");
        gpu.SetAir(AirMode.Only);
        Settle();
        var windowAir=read(target);
        // The front edge of this wall is at y=83. Pixel centers
        // 82.5 and 83.5 fall directly before and after the boundary.
        check((windowAir[82*w+160]&255)==0 && (windowAir[83*w+160]&255)>0 &&
              (windowAir[87*w+141]&255)==0 && (windowAir[114*w+160]&255)==0,
            "air is illuminated only inside the projected window cone, ahead of the wall");
        AirChecks.Panes(gpu,target,read,check,packet);
        gpu.SetAir(AirMode.Off);
        // The receiving floor lies outside the wall-only shadow volume.
        // A clear texel behind the opening must transmit even at Z > 1.
        var emitted=Study(255,8,LightInspection.Send);
        check((emitted[90*w+160]&255)>100 && (emitted[90*w+160]>>8&255)<15,
            "source inspection sees the colored lit rug before probe integration");
        var warm=Study(255,8,LightInspection.Bounce);
        var cool=Study(8,255,LightInspection.Bounce);
        int wallRed=0,wallGreen=0;
        for(int v=56;v<79;v++)for(int u=150;u<170;u++)
        {
            int p=v*w+u;
            wallRed+=(int)(warm[p]&255)-(int)(cool[p]&255);
            wallGreen+=(int)(cool[p]>>8&255)-(int)(warm[p]>>8&255);
        }
        check(wallRed>400 && wallGreen>400,$"window-lit floor returns actual rug pigment to the unlit wall ({wallRed}, {wallGreen})");
        uint[] Look(LightInspection view,int gain)
        {
            gpu.Inspect=view;
            packet.Settings=packet.Settings with {IndirectPercent=gain};
            Draw();
            return read(target);
        }
        int GreenWall(uint[] image)=>Enumerable.Range(56,23).Sum(v=>Enumerable.Range(150,20)
            .Sum(u=>(int)(image[v*w+u]>>8&255)));
        int traceCount=gpu.RadiancePasses;
        var sending=Look(LightInspection.Send,100);
        var off=Look(LightInspection.Combined,0);
        var boosted=Look(LightInspection.Bounce,400);
        check(off.SequenceEqual(sunlight) && Look(LightInspection.Direct,1200).SequenceEqual(sunlight) &&
            Look(LightInspection.Send,1200).SequenceEqual(sending) && Look(LightInspection.Bounce,0).All(p=>(p&0xffffff)==0),
            "0x gives direct only and 12x leaves direct and sending passes unchanged");
        check(GreenWall(boosted)>3*GreenWall(cool) && Look(LightInspection.Bounce,100).SequenceEqual(cool) &&
            traceCount==gpu.RadiancePasses,"indirect slider changes settled wall color without retracing or feeding itself");
        gpu.Inspect=LightInspection.Grid0;
        Settle();
        int held=gpu.RadiancePasses;
        long bytes=0;
        for(int level=0;level<RadianceCascades.Levels;level++)
        {
            int pitch=4*RadianceCascades.Pitch(level);
            int probes=((w+pitch-1)/pitch)*((h+pitch-1)/pitch);
            bytes+=probes*8;
            var image=Look(LightInspection.Grid0+level,100);
            int markers=0,wrong=0;
            for(int i=0;i<w*h;i++)
            {
                bool mark=(image[i]&0xffff00)==0xffff00;
                if(mark)markers++;
                if(mark!=(i%w%pitch==2 && i/w%pitch==2))wrong++;
            }
            check(wrong==0 && markers==probes,
                $"live grid {level} places {markers}/{probes} markers on the world chart including partial patches");
        }
        gpu.GridMarkers=false;
        var radiance=Look(LightInspection.Grid0,100);
        gpu.GridBlocked=true;
        var blockage=Look(LightInspection.Grid0,100);
        check(gpu.GridBytes==bytes && held==gpu.RadiancePasses && GreenWall(radiance)>0 &&
            blockage.Any(c=>(c&255)>0) && blockage.All(c=>(c&255)==(c>>8&255) && (c&255)==(c>>16&255)) &&
            !blockage.SequenceEqual(radiance),
            "the grid reads retained incoming light and blocked fractions without tracing again on a view toggle");
        packet.Preview=false;
        gpu.Composite(packet,outputs);
        check(read(outputs.Emit).SequenceEqual(blockage) && read(target).All(c=>c==0xff000000),
            "the gameplay blend replaces native artwork with the same grid shown in the orbit preview");
        packet.Preview=true;
        gpu.GridBlocked=false;
        gpu.GridMarkers=true;
        check(Look(LightInspection.Bounce,100).SequenceEqual(cool) && gpu.GridBytes==0,
            "leaving the grid releases diagnostics and restores the same settled bounce");
        int brushed=GreenWall(Study(8,255,LightInspection.Bounce,new(1,.72f)));
        int mirror=GreenWall(Study(8,255,LightInspection.Bounce,new(1,.08f)));
        int cloth=GreenWall(Study(8,255,LightInspection.Bounce,new(0,.92f)));
        check(cloth>brushed && brushed>mirror && mirror<cloth/4,
            $"grazing window reflection moves away from wall as the floor becomes polished ({cloth}, {brushed}, {mirror})");
        // Only the viewing direction changes. The incoming light hits the wall
        // from the floor, so its mirror axis points upward into the room.
        var original=packet.Data.ToArray();
        int Receiver(float metal,float rough,Vector3 eye)
        {
            for(int v=56;v<79;v++)for(int u=150;u<170;u++)
            {
                int i=v*w+u;
                packet.Data[i]=original[i] with {Normal=new(Vector3.UnitY,metal),Face=new(Vector3.UnitY,rough)};
            }
            packet.Edit(true);
            packet.Eye=Vector3.Normalize(eye);
            return GreenWall(Look(LightInspection.Bounce,100));
        }
        traceCount=gpu.RadiancePasses;
        int bright=Receiver(1,.12f,new(0,1,1)),dim=Receiver(1,.12f,new(0,1,-1));
        int broad=Receiver(1,.9f,new(0,1,-1)),matte=Receiver(0,.9f,new(0,1,-1));
        check(bright>2*dim && broad>dim && matte>dim && traceCount==gpu.RadiancePasses,
            $"metal receiver follows the camera without a new trace, rough response spreads ({bright}, {dim}, {broad}, {matte})");
        packet.Data=original;packet.Eye=Vector3.UnitZ;packet.Edit(true);
        // The upward-facing floor cannot see another floor pixel directly.
        // A second, diffuse reflection should bring the lit pigment back
        // beyond the beam. Test across a patch seam as well as a partition.
        packet.Settings=packet.Settings with {IndirectPercent=100};
        var sunRoom=Ceiling(255,8);
        var openSky=packet.Sky;
        packet.Sky=packet.Sky with {Beam=default};
        var nightRoom=Ceiling(255,8);
        int flood=Tint(sunRoom,159,140);
        check(flood>12 && Math.Abs(Tint(nightRoom,159,140))<=1,
            $"at normal gain, window sunlight returns the rug color onto distant shaded floor only by day ({flood})");
        packet.Sky=openSky;
        packet.Settings=packet.Settings with {IndirectPercent=600};
        uint[] Ceiling(byte r,byte g)=>Study(r,g,LightInspection.Bounce,indoor:true);
        var redRoom=Ceiling(255,8);
        var greenRoom=Ceiling(8,255);
        int Tint(uint[] img,int x,int y)=>(int)(img[y*w+x]&255)-(int)(img[y*w+x]>>8&255);
        int farR=Tint(redRoom,159,140),farG=Tint(greenRoom,159,140);
        check(farR>1 && farG< -1 && Tint(redRoom,158,117)>farR &&
              Math.Abs(Tint(redRoom,159,127)-Tint(redRoom,159,128))<4,
            $"ceiling returns diffuse floor pigment beyond the pool across a patch seam ({farR}, {farG})");
        int connections=gpu.RoutePasses,solves=gpu.CeilingSolves;
        packet.Source=new(148,126,24);
        Settle();
        var lampRoom=read(target);
        packet.Source=new(-500,0,0);
        Settle();
        check(connections>0 && gpu.RoutePasses==connections && !lampRoom.SequenceEqual(greenRoom) &&
            greenRoom.SequenceEqual(read(target)),
            "a moving cursor changes indoor bounce and clears exactly without retracing static ceiling paths");
        check(gpu.CeilingSolves==solves+2,
            "each cursor change shares one fresh indoor lighting solution across all six floor patches");
        var divider=new MeshBuilder();
        divider.Quad(new(0,119,0),new(w,119,0),new(w,119,56),new(0,119,56));
        var outside=packet.Landscape;
        packet.Landscape=new[]{outside[0],new ModelInstance(divider.Finish(),default)};
        var screened=Ceiling(255,8);
        int leaked=Tint(screened,159,140);
        check(leaked==0 && Tint(screened,159,109)>0,
            $"a full-height partition blocks the ceiling return but keeps the lit side ({leaked})");
        int closedPaths=gpu.RoutePasses;
        packet.Landscape=outside;
        Settle();
        check(closedPaths>connections && gpu.RoutePasses>closedPaths && redRoom.SequenceEqual(read(target)),
            "removing an interior partition restores the original return and rebuilds its paths");
        if(benchmark)
        {
            // Warm measurements include the GPU work, without a readback
            // or a screenshot in the timed part of the lamp sweep.
            var sync=(delegate* unmanaged<void>)host.Get("Finish");
            {
                gpu.Inspect=LightInspection.Combined;
                Settle();
                double[] ms=new double[144];
                int before=gpu.RadiancePasses;
                for(int i=-24;i<ms.Length;i++)
                {
                    packet.Source=new(160+110*MathF.Sin(i*.05f),110,25);
                    sync();
                    long begin=Stopwatch.GetTimestamp();
                    Draw();
                    sync();
                    if(i>=0)ms[i]=Stopwatch.GetElapsedTime(begin).TotalMilliseconds;
                }
                Array.Sort(ms);
                int roomPasses=gpu.RadiancePasses-before;
                int settle=Settle();
                Console.WriteLine($"Room ceiling moving cursor median {ms[72]:F2} p95 {ms[136]:F2} max {ms[143]:F2} ms, {roomPasses} traces incl warmup, settles in {settle} draws");
            }
            packet.Source=new(-500,0,0);
        }
        packet.Settings=packet.Settings with {IndirectPercent=100};
        // A pane on the opposite side from the solar beam can still
        // receive diffuse sky. With no sky energy the same paths go dark.
        var kitchen=Room(128,true);
        var frontGlass=(Vector4[])paneData.Clone();
        frontGlass[0]=new(152,155,32,0);
        kitchen.Frame.World.FrontGlass=new(frontGlass);
        OutsideGround Terrain(Vector4 pigment)=>new(1,1,new(0,0,.0001f,.0001f),new[]{pigment});
        kitchen.Frame.World.OutsideGround=Terrain(new(.36f,.50f,.31f,1));
        packet.Yard=kitchen.Frame.World.OutsideGround.Illuminate(packet.Sky,packet.Scale,true);
        packet.World=kitchen;
        packet.Windows=WindowLight.Empty;
        packet.Sky=Sky.Interior with {WindowSky=new(.2f,.23f,.28f)};
        gpu.Inspect=LightInspection.Bounce;
        Settle();
        var overcast=read(target);
        int cached=gpu.RoutePasses;
        packet.Sky=Sky.Interior;
        Settle();
        var shuttered=read(target);
        int belowPane=140*w+160;
        check(Channel(overcast[belowPane],0)>3 && Channel(shuttered[belowPane],0)==0 && gpu.RoutePasses==cached,
            $"diffuse light follows measured glass and fades to black without retracing the room ({Channel(overcast[belowPane],0)})");
        packet.Sky=Sky.Interior with {WindowGround=new(.24f,.23f,.21f)};
        Settle();
        var midday=read(target);
        check(Channel(midday[belowPane],0)>5 && gpu.RoutePasses==cached,
            $"outdoor ground sends light up to the ceiling without a beam ({Channel(midday[belowPane],0)})");
        packet.Sky=packet.Sky with {WindowSky=new(.2f,.23f,.28f)};
        packet.Landscape=new[]{outside[0],new ModelInstance(divider.Finish(),default)};
        Settle();
        var partition=read(target);
        check(Channel(partition[belowPane],0)>3 && Channel(partition[98*w+160],0)==0,
            "a partition stops diffuse window light before it reaches the next room");
        // A real panel remains the only source at night. Test the same
        // room emitters used by both the orbit and walking camera.
        kitchen.Frame.World.CeilingRooms=new[]{new CeilingRoom(new(160,140),new(320,160))};
        packet.Sky=Sky.Interior;
        var ceilingRig=new OrbitLight(kitchen,packet.Sky,packet.Source);
        ceilingRig.Emitters(packet,1);
        gpu.Inspect=LightInspection.Combined;
        Settle();
        var panelNight=read(target);
        int centerLight=Channel(panelNight[belowPane],0);
        check(centerLight>10 && Channel(panelNight[98*w+160],0)==0 &&
            Channel(panelNight[140*w+80],0)<centerLight,
            $"a centered ceiling square lights its room, falls off and stops at the partition ({centerLight})");
        packet.Fixtures.Clear();
        var noonOutside=Sky.At(720,1140,1200,0,0).Inside();
        packet.Sky=Sky.Interior with {WindowGround=noonOutside.WindowGround};
        Settle();
        var grass=read(target);
        int greenCeiling=Channel(grass[belowPane],1);
        check(greenCeiling>Channel(panelNight[belowPane],1) && greenCeiling>Channel(grass[belowPane],0) &&
            Channel(grass[98*w+160],1)==0,
            $"noon grass alone beats the daytime panel through the ceiling and respects a partition ({greenCeiling} vs {Channel(panelNight[belowPane],1)})");
        kitchen.Frame.World.OutsideGround=Terrain(new(.88f,.42f,.15f,1));
        packet.Yard=kitchen.Frame.World.OutsideGround.Illuminate(packet.Sky,packet.Scale,true);
        Settle();
        var autumn=read(target);
        check(Channel(autumn[belowPane],0)>Channel(autumn[belowPane],1) &&
              Channel(autumn[belowPane],0)>Channel(grass[belowPane],0) && Channel(autumn[98*w+160],0)==0,
            "a seasonal change replaces the reflected map pigment without crossing a partition");
        packet.Sky=Sky.At(1320,1140,1200,0,0).Inside();
        ceilingRig.Emitters(packet,1);
        Settle();
        var lateRoom=read(target);
        check(Channel(lateRoom[belowPane],0)>centerLight*1.6f && Channel(lateRoom[98*w+160],0)==0,
            $"dusk brightens the same panel without washing light through the wall ({centerLight} to {Channel(lateRoom[belowPane],0)})");
        packet.Fixtures.Clear();
        Settle();
        check(Channel(read(target)[belowPane],0)==0,
            "an unlit interior returns to zero after the ceiling light goes out");
        // Keep the same opening, floor, light and silhouette. Only the
        // texel colors change. Inspect an unlit patch away from the actor.
        var savedPacket=packet;
        packet=new GpuFrame();
        try
        {
            var roomData=new WorldGeometry {CeilingRooms=new[]{new CeilingRoom(new(160,93),new(320,160))}};
            roomData.RoomTrim[1]=new(48,false,Strip:new(0,8,16,South:8));
            roomData.RoomParts[1]=new(RoomSprite.Get(new("towninterior",32,163)),9,7,"Front",Trim:roomData.RoomTrim[1]);
            var pane=(Vector4[])paneData.Clone();
            pane[0]=new(152,128,48,0);
            roomData.FrontGlass=new(pane);
            var testRoom=new Scene(new Frame(w,h,Enumerable.Repeat((byte)128,w*h*3).ToArray(),new int[w*h],
                new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Prop,152,112,16,16)},Array.Empty<Vector2>())
                {Indoors=true,World=roomData});
            void IsolatedCeiling(int power,int grid=1)
            {
                RenderSettings.Current=new(){IsolateCeiling=true,Fixtures=false,Ceiling=new(){Power=power,Grid=grid}};
                packet.Begin(testRoom,Array.Empty<Cutout>(),w,h,new(160,92,22),noonOutside,
                    Vector3.One,Vector3.UnitZ,true);
                Array.Copy(original,packet.Data,w*h);
                gpu.Inspect=LightInspection.Combined;
                Settle();
            }
            gpu.Watch(LightImage.Wall);
            IsolatedCeiling(100);
            check(packet.Isolated && !packet.CursorLight && packet.Fixtures.Count==1 && packet.Fixtures.All(e=>e.Ceiling) &&
                  packet.Ambient==default && packet.Sky.Beam==default && packet.Sky.WindowGround==default,
                  "isolation submits only the ceiling even with fixtures disabled and a daylight preview");
            check(gpu.Picture is {Height:12} inner && inner.Pixels.Any(p=>p.X>0 && p.W==128) &&
                  inner.Pixels.Any(p=>p.W==0),"hidden south wall receives light on its solid inner face");
            var lit=read(target);
            check(Channel(lit[w*93+160],0)>200 && Channel(lit[w*93+146],0)<190,
                "the isolated ceiling shows the actual square above its center with a finite footprint");
            // Room() uses y=48..79 for a projecting wall. Keep the whole
            // layout over floor where the test's vertical camera has receivers.
            var originalRooms=roomData.CeilingRooms;
            roomData.CeilingRooms=new[]{new CeilingRoom(new(160,128),new(320,96))};
            foreach(int grid in new[]{2,3})
            {
                IsolatedCeiling(100,grid);
                var layout=read(target);
                var panels=roomData.Panels(packet.Settings.Ceiling).ToArray();
                check(packet.Fixtures.Count==grid*grid && panels.Length==grid*grid &&
                      panels.All(p=>Channel(layout[(int)p.Center.Y*w+(int)p.Center.X],0)>90) &&
                      Channel(layout[128*w+160],0)<Channel(lit[93*w+160],0) &&
                      Math.Abs(packet.Fixtures.Sum(e=>e.Color.X)-.16f)<.001f,
                    $"{grid} by {grid} panels all appear and share the original fixture budget");
            }
            roomData.CeilingRooms=originalRooms;
            IsolatedCeiling(100);
            foreach(var mode in new[]{LightImage.Sending,LightImage.Received,LightImage.Ceiling})
            {
                gpu.Watch(mode,40,24);
                Settle();
                check(gpu.Picture is { } image && image.Mode==mode && image.Pixels.Any(p=>p.X>0) &&
                    (!mode.Surface() || image.Width==w/4 && image.Height==h/4 &&
                    image.Directions!=null && image.Directions.Select(a=>a.Length).SequenceEqual(new[]{8,16,32,64})),
                    $"live {mode} image and selected intervals come from the production passes");
            }
            gpu.Watch(LightImage.Off);
            Settle();
            check(gpu.Picture==null && read(target).SequenceEqual(lit),"closing inspection leaves the settled lighting unchanged");
            // Suppress only chart registration. Reuse the identical published
            // triangles for the shadow, projection and ceiling visibility tests.
            gpu.Watch(LightImage.Received,40,30);
            Settle();
            var withWall=gpu.Picture!.Pixels[30*(w/4)+40].X;
            var wallTrim=roomData.RoomTrim[1];
            roomData.RoomTrim.Remove(1);
            packet.Landscape=packet.Landscape.ToArray();
            Settle();
            var withoutWall=gpu.Picture!.Pixels[30*(w/4)+40].X;
            check(withWall>withoutWall && withoutWall>=0,
                $"cutaway wall returns real light to the floor with the same shadows ({withoutWall:F5} to {withWall:F5})");
            roomData.RoomTrim[1]=wallTrim;
            gpu.Watch(LightImage.Off);
            IsolatedCeiling(0);
            check(packet.Fixtures.Count==0 && Channel(read(target)[w*93+160],0)==0,
                "zero ceiling power returns the isolated room to black");
            testRoom=new Scene(testRoom.Frame with {Reconstruction=Reconstruction.Game});
            gpu.Watch(LightImage.Grid);
            IsolatedCeiling(100);
            for(int i=0;i<4*ProbeLattice.Schedule.Length && gpu.VolumeIterations<3;i++)Draw();
            check(gpu.CubeView is {Level:6,Size:256} cube && cube.Faces[4]==null &&
                cube.Faces[5] is {Length:65536} down && down.Any(p=>p.X>0) &&
                gpu.VolumeIterations>2 && gpu.VolumeBytes is >250_000_000 and <300_000_000,
                $"the down face sees the lit floor after {gpu.VolumeIterations} returns in {gpu.VolumeBytes/1048576f:F1} MiB");
            gpu.Watch(LightImage.Sites);
            gpu.SelectSheet(SiteLayer.Ceiling,SiteValue.Incoming,0);
            Draw();
            check(gpu.Picture is {Sites:{ } lidSites} ceilingView && lidSites.Types.All(k=>k==6) &&
                ceilingView.Pixels.Length==w*h && ceilingView.Pixels.Any(p=>p.X>0),
                "every hidden ceiling pixel has an address and the real panel lights the ceiling by reflection");
            gpu.SelectSheet(SiteLayer.Floor,SiteValue.Outgoing,0);
            Draw();
            var total=gpu.Picture!.Pixels;
            gpu.SelectSheet(SiteLayer.Floor,SiteValue.Direct,0);
            Draw();
            var firstBounce=gpu.Picture!.Pixels;
            check(total.Zip(firstBounce).Any(pair=>pair.First.X>pair.Second.X+.00001f),
                "surface outgoing radiance includes the previous complete volume solution");
            gpu.Watch(LightImage.Grid);
            gpu.SelectCube(6,new(.5f,.5f,.1f));
            for(int i=0;i<=ProbeLattice.Schedule.Length*2 && gpu.CubeView==null;i++)Draw();
            check(gpu.CubeView is {} low && low.Faces[4] is {} up &&
                up.Where((_,i)=>(low.Targets[4]![i]&15)==3).Any(p=>p.X>0),
                "the lower grid sees the hidden ceiling return light from the illuminated room");
            bool good=true;
            for(int layer=0;layer<7;layer++)
            {
                gpu.SelectCube(layer,new(.5f,.5f,0));
                for(int i=0;i<=ProbeLattice.Schedule.Length*2 && gpu.CubeView==null;i++)Draw();
                good&=gpu.CubeView is { } view && view.Level==layer && view.Z==0 && view.Size==(4<<layer) &&
                    view.Slice.Length==view.Width*view.Height && view.Slice.All(p=>float.IsFinite(p.X) && p.X>=0) &&
                    view.Faces.Where(f=>f!=null).All(f=>f!.Length==view.Size*view.Size);
            }
            check(good,"all seven slice and face readbacks track the selected grid and Z");
            // Read back the exact 4x4 face tiles from the last merge.
            // Independently integrate all 96 samples to verify the address
            // and weighting of the inspector's selected cell.
            gpu.ShowMergedRays(true);
            gpu.SelectCube(0,new(.5f,.5f,.1f));
            for(int i=0;i<=ProbeLattice.Schedule.Length*2 && gpu.CubeView==null;i++)Draw();
            var localView=gpu.CubeView!;
            float integral=0,weightSum=0;
            foreach(var face in localView.Faces)
            for(int k=0;k<16;k++)
            {
                float u=(k%4-1.5f)*.5f,v=(k/4-1.5f)*.5f;
                float weight=MathF.Pow(1+u*u+v*v,-1.5f);
                integral+=face![k].X*weight;
                weightSum+=weight;
            }
            integral/=weightSum;
            var cellMean=localView.Slice[localView.X+localView.Width*localView.Y].X;
            check(localView.Merged && integral>0 && MathF.Abs(integral-cellMean)<.003f*integral,
                $"the merged probe matches the selected Z slice integral ({integral:G5} vs {cellMean:G5})");
            gpu.ShowMergedRays(false);
            // Change only the paint on the same published pose. Read the
            // actual merged field above the floor beside the farmer. A
            // camera-only recolor cannot change any of these samples.
            Vector3 Coat(uint ink)
            {
                var player=new Cutout(160,78,18,27){IsFarmer=true};
                for(int y=51;y<78;y++)for(int x=151;x<169;x++)player.Paint(x,y,ink);
                packet.Begin(testRoom,new[]{player},w,h,default,noonOutside,default,Vector3.UnitZ,true);
                Array.Copy(original,packet.Data,w*h);
                gpu.ShowMergedRays(true);
                gpu.SelectCube(0,new(.5f,87f/h,.03f));
                int stop=gpu.VolumeIterations+3;
                for(int i=0;i<4*ProbeLattice.Schedule.Length && gpu.VolumeIterations<stop;i++)Draw();
                var view=gpu.CubeView!;
                var acc=Vector3.Zero;
                for(int y=view.Y-2;y<=view.Y+2;y++)
                for(int x=view.X-2;x<=view.X+2;x++)
                {
                    var rgb=view.Slice[x+y*view.Width];
                    acc+=new Vector3(rgb.X,rgb.Y,rgb.Z);
                }
                return acc/25;
            }
            var redReturn=Coat(0xff0000ff);
            var blueReturn=Coat(0xffff0000);
            check(redReturn.X>blueReturn.X+.0001f && blueReturn.Z>redReturn.Z+.0001f,
                $"changing just the farmer dye shifts the merged light beside him ({redReturn} vs {blueReturn})");
            gpu.ShowMergedRays(false);
            gpu.SelectCube(5,new(.375f,.625f,.5f));
            for(int i=0;i<=2*ProbeLattice.Schedule.Length && gpu.CubeView==null;i++)Draw();
            int Hits(int type)=>gpu.CubeView!.Targets.Sum(face=>face?.Count(v=>(v&15)==type)??0);
            check(Hits(8)>0 && Hits(9)>0 && Hits(4)==0,"the active probe sees the body and isolated panel in world space");
            var firstHit=gpu.CubeView!;
            float lampRed=Enumerable.Range(0,6).Where(i=>firstHit.Faces[i]!=null)
                .SelectMany(i=>firstHit.Faces[i]!.Where((_,j)=>(firstHit.Targets[i]![j]&15)==9)).Max(p=>p.X);
            check(lampRed is >.928f and <.932f,$"the 24 px 100% panel reads calibrated red in first hit ({lampRed:F4})");
            // Moving a body must invalidate its old penumbra as well as
            // the new footprint, including the second side of each site.
            gpu.Watch(LightImage.Sites);
            Vector4[] PanelFloor()
            {
                gpu.SelectSheet(SiteLayer.Floor,SiteValue.Direct,0);
                Draw();
                return gpu.Picture!.Pixels;
            }
            var beforeMove=PanelFloor();
            int bakedRoom=gpu.PanelBakes;
            check(bakedRoom>0,"the room built static ceiling visibility before moving the farmer");
            var movedFarmer=new Cutout(119,87,18,27){IsFarmer=true};
            for(int y=60;y<87;y++)for(int x=110;x<128;x++)movedFarmer.Paint(x,y,0xffff0000);
            packet.Begin(testRoom,new[]{movedFarmer},w,h,default,noonOutside,default,Vector3.UnitZ,true);
            Array.Copy(original,packet.Data,w*h);
            // Inspect hidden and back-facing surfaces too. A coverage
            // buffer must never turn a visible reverse side into zero.
            Vector4[]? cachedFlux=null,cachedDirection=null;
            int comparedPanels=0,differences=0;
            gpu.AuditPanelSides=(map,flux,direction)=>
            {
                if(cachedFlux==null){cachedFlux=flux;cachedDirection=direction;return;}
                for(int i=0;i<map.Count*2;i++)
                {
                    if(map.PaintData[4*(i/2)].W==0)continue;
                    comparedPanels++;
                    if(cachedFlux[i]!=flux[i] || cachedDirection![i]!=direction[i])differences++;
                }
            };
            var retainedPanel=PanelFloor();
            gpu.AuditPanelSides=null;
            check(gpu.PanelBakes==bakedRoom,"a new pose reuses fixed panel visibility");
            Vector4[] TracePanelFloor()
            {
                gpu.AuditFullPanels=true;
                try
                {
                    packet.Shadows=false;
                    Draw();
                    packet.Shadows=true;
                    return PanelFloor();
                }
                finally{gpu.AuditFullPanels=false;}
            }
            var rebuiltPanel=TracePanelFloor();
            check(comparedPanels>0 && differences==0,
                $"full and incremental illumination and direction differ on {differences} of {comparedPanels} room surface sides");
            check(!beforeMove.SequenceEqual(retainedPanel) && retainedPanel.SequenceEqual(rebuiltPanel),
                "the moved ceiling shadow matches a full visibility rebuild at every floor pixel");
            // The hearth changes at the same time as a small diagonal step.
            // The ceiling pass may skip only rays outside the swept body.
            var sideStep=new Cutout(123,90,18,27){IsFarmer=true};
            for(int y=63;y<90;y++)for(int x=114;x<132;x++)sideStep.Paint(x,y,0xffff0000);
            packet.Begin(testRoom,new[]{sideStep},w,h,default,noonOutside,default,Vector3.UnitZ,true);
            Array.Copy(original,packet.Data,w*h);
            packet.Fixtures.Add(new Emitter(new(48,124,12),new(1,.5f,.2f),72){Hearth=true});
            var mixedLight=PanelFloor();
            check(!rebuiltPanel.SequenceEqual(mixedLight) && mixedLight.SequenceEqual(TracePanelFloor()),
                "a diagonal step with a changing hearth matches full direct lighting at every floor pixel");
            packet.Begin(testRoom,new[]{movedFarmer},w,h,default,noonOutside,default,Vector3.UnitZ,true);
            Array.Copy(original,packet.Data,w*h);
            // Half-texel poses used to pick a neighbouring shirt or face
            // sample. Exercise the actual shader's material receipt.
            bool exactPaint=true;
            for(int yPhase=-1;yPhase<=2;yPhase++)
            for(int xPhase=-1;xPhase<=2;xPhase++)
            {
                var coat=new Cutout(119,87,18,27,dx:xPhase,dy:yPhase){IsFarmer=true};
                for(int y=60;y<87;y++)for(int x=110;x<128;x++)
                    coat.Paint(x,y,(x+y)%2==0?0xff65006bu:0xff656be0u);
                coat.Volume=ActorVolume.FromSprite(coat,.25f,ActorProfile.Default);
                packet.Begin(testRoom,new[]{coat},w,h,default,noonOutside,default,Vector3.UnitZ,true);
                for(int y=65;y<82;y++)for(int x=113;x<125;x++)
                {
                    var face=testRoom.Frame.Reconstruction.Normal(coat.LocalNormal(x,y));
                    float z=coat.LocalHeight(x,y)+testRoom.ActorSupport(coat);
                    var point=new Vector3(x+.5f,y+.5f+z,z)+coat.BodyOffset;
                    packet.Data[x+w*y]=StardewPBR.Receiver.Moving(point,face,face,coat.MaterialAt(x,y),
                        packet.Settings.Lighting,Vector3.One,default,testRoom.ActorSupport(coat),false,coat.PoseKey,coat.SourceTexel(x,y));
                }
                packet.Edit(true);
                gpu.AuditCamera=true;
                Draw();
                for(int y=65;y<82;y++)for(int x=113;x<125;x++)
                    exactPaint&=gpu.ProjectedAudit![x+w*y].W==1+(coat.Pixel(x,y)&0xffffff);
            }
            check(exactPaint,"all 16 pose offsets preserve exact alternating face and body paint on the GPU");
            packet.Begin(testRoom,new[]{movedFarmer},w,h,default,noonOutside,default,Vector3.UnitZ,true);
            Array.Copy(original,packet.Data,w*h);
            // A changed surface must light nearby floor sites before even one
            // whole-volume return finishes. Force a read of the actual atlas.
            gpu.RequestGrid(ProbeQuality.Adaptive);
            gpu.Watch(LightImage.Sites);
            Vector4[] LocalFloor()
            {
                for(int i=0;i<6;i++)Draw();
                gpu.SelectSheet(SiteLayer.Floor,SiteValue.Incoming,0);
                Draw();
                return gpu.Picture!.Pixels;
            }
            float shError=0,signal=0;
            gpu.AuditBlock=(size,rays,terms)=>
            {
                // Reconstruct a slanted diffuse receiver directly from the
                // GPU rays and independently from the nine stored responses.
                const int n=LocalProbes.Side;
                var normal=Vector3.Normalize(new(2f,-3,5));
                for(int cell=0;cell<n*n*n;cell+=5)
                {
                    int u=cell%n,v=cell/n;
                    float expected=0,area=0;
                    for(int side=0;side<6;side++)
                    for(int y=0;y<size;y++)
                    for(int x=0;x<size;x++)
                    {
                        float s=(2*x+1f)/size-1,t=(2*y+1f)/size-1;
                        Vector3 ray=side switch {
                            0=>new(1,s,-t),1=>new(-1,-s,-t),2=>new(-s,1,-t),
                            3=>new(s,-1,-t),4=>new(s,-t,1),_=>new(s,t,-1)};
                        float weight=MathF.Pow(ray.LengthSquared(),-1.5f);
                        float d=Vector3.Dot(normal,Vector3.Normalize(ray));
                        float light=rays[((v*size+y)*6*n+side*n+u)*size+x].X;
                        expected+=light*weight*(.375f+2*d+1.875f*d*d);
                        area+=weight;
                    }
                    float Term(int i)=>terms[(9*v+i)*n+u].X;
                    float Axis(int i,float a)=>.5f*a*((a+1)*Term(i)+(a-1)*Term(i+1));
                    float actual=Axis(0,normal.X)+Axis(2,normal.Y)+Axis(4,normal.Z)
                        +normal.X*normal.Y*Term(6)+normal.Y*normal.Z*Term(7)+normal.Z*normal.X*Term(8);
                    shError=Math.Max(shError,Math.Abs(expected/area-actual));
                    signal=Math.Max(signal,Math.Abs(actual));
                }
            };
            var localFloor=LocalFloor();
            check(signal>.0001f && shError<signal*.004f,
                $"local SH9 diagonal response matches the GPU rays (peak {signal:G4}, max error {shError:G4})");
            check(gpu.LocalUpdates>=5 && gpu.VolumeIterations==0 &&
                localFloor.Any(p=>p.X>0 && p.W>0) && localFloor.All(p=>float.IsFinite(p.X+p.Y+p.Z)),
                $"SH9 lights local floor contacts in {gpu.LocalUpdates} updates before a coarse sweep ({gpu.VolumeIterations})");
            var redFarmer=new Cutout(119,87,18,27){IsFarmer=true};
            for(int y=60;y<87;y++)for(int x=110;x<128;x++)redFarmer.Paint(x,y,0xff0000ff);
            packet.Begin(testRoom,new[]{redFarmer},w,h,default,noonOutside,default,Vector3.UnitZ,true);
            Array.Copy(original,packet.Data,w*h);
            var recolored=LocalFloor();
            var hueChange=Enumerable.Range(0,localFloor.Length).Where(j=>localFloor[j].W>0 && recolored[j].W>0)
                .Select(j=>(recolored[j].X-recolored[j].Z)-(localFloor[j].X-localFloor[j].Z)).DefaultIfEmpty().Max();
            check(hueChange>.0001f && gpu.VolumeIterations==0,
                $"changing a farmer's coat reaches the existing local floor before the global merge ({hueChange:G4})");
            gpu.SelectSheet(SiteLayer.Ceiling,SiteValue.Incoming,0);
            long submitted=gpu.ReturnSubmitted,candidates=gpu.ReturnCandidates;
            int sidesChecked=0;
            gpu.AuditReturns=(sparse,rows)=>
            {
                if(!sparse.AsSpan().SequenceEqual(rows))throw new Exception("Sparse surface returns differ from complete rows");
                sidesChecked+=sparse.Length;
                if(sidesChecked>=8192)gpu.AuditReturns=null;
            };
            int compared=0;
            gpu.AuditLinks=(masks,cached,reference)=>
            {
                for(int j=0;j<masks.Length;j++)
                {
                    if(masks[j].X>0 && cached[j].W>0)compared++;
                    if(cached[j]!=reference[j])throw new Exception($"Link error at {j}: {cached[j]} vs {reference[j]}");
                }
            };
            for(int i=0;i<3*ProbeQuality.Adaptive.Steps && compared==0;i++)Draw();
            gpu.AuditReturns=null;
            check(sidesChecked>0 && gpu.ReturnSubmitted>submitted && gpu.ReturnSubmitted-submitted<gpu.ReturnCandidates-candidates,
                $"sparse returns match the full draw on {sidesChecked} surface sides");
            check(compared>0,$"cached and retraced linear light agree on {compared} linked surface sides");
            check(gpu.LinkPublications>0,"adaptive lighting publishes static link masks with full surface returns");
            check(gpu.VolumeIterations>0 && gpu.LocalCount>0 && gpu.VolumeBytes>LocalProbes.Bytes &&
                gpu.Picture!.Pixels.Any(p=>p.X>0 && float.IsFinite(p.X)),
                "the coarse SH9 sweep continues to light the hidden ceiling during local updates");
            gpu.RequestGrid(ProbeQuality.Standard);
            gpu.Watch(LightImage.Grid);
            IsolatedCeiling(0);
            for(int i=0;i<=2*ProbeLattice.Schedule.Length && gpu.CubeView==null;i++)Draw();
            check(Hits(8)==0 && Hits(9)==0 && gpu.CubeView!.Faces.All(f=>f==null || f.All(p=>p.X+p.Y+p.Z==0)) &&
                gpu.CubeView.Slice.All(p=>p.X+p.Y+p.Z==0),"removing the pose and turning off the panel clears both probe images");
            IsolatedCeiling(100);
            for(int i=0;i<3*ProbeLattice.Schedule.Length;i++)Draw();
            // Repeat with a one-voxel wall between coarse centers, off the
            // boundaries of both the L0 grid and the four-pixel chart.
            gpu.SelectCube(0,new(.25f,.5f,.1f));
            Settle();
            for(int i=0;i<=ProbeLattice.Schedule.Length*2 && gpu.CubeView==null;i++)Draw();
            float LitSide(int x)
            {
                var view=gpu.CubeView!;
                return view.Slice[x*view.Width/w+view.Width*(view.Height/2)].X;
            }
            float openSide=LitSide(96);
            var thinPartition=new MeshBuilder();
            thinPartition.Quad(new(125,0,0),new(125,h,0),new(125,h,80),new(125,0,80));
            packet.Landscape=packet.Landscape.Append(new ModelInstance(thinPartition.Finish(),default)).ToArray();
            Settle();
            for(int i=0;i<4*ProbeLattice.Schedule.Length && gpu.VolumeIterations<3;i++)Draw();
            gpu.SelectCube(0,new(.25f,.5f,.1f));
            for(int i=0;i<=ProbeLattice.Schedule.Length*2 && gpu.CubeView==null;i++)Draw();
            float closed=LitSide(96),litSide=LitSide(160);
            check(openSide>0 && litSide>0 && closed<.01f*openSide,
                $"merged L0 respects a one-voxel divider between parent centers ({openSide:G4} to {closed:G4}, lamp side {litSide:G4})");
            gpu.RequestGrid(new(16,256,8));
            check(gpu.GridMessage!=null && !gpu.Resizing && gpu.Quality==ProbeQuality.Standard,
                "an excessive live change keeps the existing grid intact");
            foreach(int resolution in new[]{1,2,4,8,16})
            {
                var q=new ProbeQuality(resolution,32,resolution==2?5:3);
                gpu.PaceVolume=resolution==4;
                gpu.RequestGrid(q);
                Draw();
                gpu.SelectCube(0,new(.55f,.5f,.1f));
                int limit=gpu.PaceVolume?q.Steps*(q.Page+1):2*q.Steps;
                for(int i=0;i<=limit && gpu.CubeView==null;i++)Draw();
                gpu.PaceVolume=false;
                check(gpu.Quality==q && gpu.CubeView is {} resized && resized.Size==resolution &&
                    resized.Slice.Length==32*32 && resized.Slice.All(p=>float.IsFinite(p.X)) && resized.Slice.Any(p=>p.X>0),
                    $"live {resolution}x{resolution} faces use the selected atlas and return lit receivers");
            }
            gpu.RequestGrid(ProbeQuality.Standard);
            Draw();
            check(gpu.GridSteps==134 && gpu.Quality==ProbeQuality.Standard,"the original grid can be restored during play");
            gpu.Watch(LightImage.Off);
            IsolatedCeiling(0);
            check(Channel(read(target)[w*93+160],0)==0,"no stored energy survives an isolated blackout");
        }
        finally{RenderSettings.Current=prior;gpu.Watch(LightImage.Off);}
        packet=new GpuFrame();
        var dawnRoom=Room(128,true);
        dawnRoom.Frame.World.FrontGlass=new(cutaway);
        var day=Sky.Interior with { Direction=Vector3.Normalize(new(0,1,1)),FrontBeam=Vector3.One };
        uint[] Shirt(uint dye,LightInspection mode)
        {
            var body=new Cutout(160,105,12,19){IsFarmer=true};
            for(int j=86;j<105;j++)for(int i=154;i<166;i++)body.Paint(i,j,dye);
            packet.Begin(dawnRoom,dye==0?Array.Empty<Cutout>():new[]{body},w,h,new(-500,0,0),day,
                default,Vector3.UnitZ,true);
            packet.Settings=new(){AmbientOcclusionPercent=0};
            Array.Copy(original,packet.Data,w*h);
            gpu.Inspect=mode;
            Settle();
            return read(target);
        }
        var bareBeam=Shirt(0,LightInspection.Send);
        int fixedPaths=gpu.RoutePasses;
        var shaded=Shirt(0xff0000ff,LightInspection.Send);
        var pink=Shirt(0xff0000ff,LightInspection.Bounce);
        var blueCoat=Shirt(0xffff0000,LightInspection.Bounce);
        int diffR=Channel(pink[120*w+160],0)-Channel(blueCoat[120*w+160],0);
        int diffB=Channel(blueCoat[120*w+160],2)-Channel(pink[120*w+160],2);
        check(Channel(bareBeam[w*90+162],0)>Channel(shaded[w*90+162],0) && Shirt(0,LightInspection.Send).SequenceEqual(bareBeam),
            "a moving body blocks the floor sender in a window beam and leaving restores it");
        check(diffR>1 && diffB>1 && fixedPaths==gpu.RoutePasses,
            $"red and blue clothing tint the indirect field away from the body with the same static routes ({diffR}, {diffB})");
        packet=savedPacket;
        packet.CapturedCount=packet.ReplaceableCount=0;
        packet.Landscape=outside;
        packet.Sky=sky;packet.World=red;packet.Windows=WindowLight.Empty;packet.Yard=null;
        gpu.Inspect=LightInspection.Combined;
        var bulb=new Emitter(new(160,96,13),Vector3.One,96,ReplacedLive:true);
        packet.LiveSources=true;
        red.LiveEmitters=new[]{bulb};
        void Draw()=>gpu.Composite(packet,new(target));
        int Settle()
        {
            int steps=0;
            do{Draw();steps++;}while(gpu.PendingLights && steps<80);
            return steps;
        }
        const int foot=w*86+160,back=w*44+160;
        packet.Window=new(0,0,w,h,0,0);
        var distant=bulb with { Point=new(1400,500,10) };
        red.LiveEmitters=new[]{bulb,distant};
        Draw();
        check(gpu.CapturedLights==2 && gpu.SubmittedLights==1,
            "late-bound counts distinguish offscreen lights from the visible set");
        var first=read(target);
        red.LiveEmitters=new[]{bulb};
        check((first[foot]&255)>50 && (first[back]&255)==0 && gpu.SubmittedLights==1,
            "a newly placed torch lights the first frame without crossing a full triangle wall");
        Settle();
        var combined=read(target);
        check(gpu.CapturedLights==1 && gpu.SubmittedLights==1,
            "dropping an out-of-view emitter keeps one local light and no stale count");
        gpu.Inspect=LightInspection.Bounce;
        Draw();var reflected=read(target);
        gpu.Inspect=LightInspection.Direct;
        Draw();var direct=read(target);
        check((reflected[foot]&255)>(reflected[foot]>>8&255)+2 && (reflected[back]&255)==0 &&
            (combined[foot]&255)>(direct[foot]&255),$"one painted red bounce reaches the floor, sealed side stays dark ({reflected[foot]:x8})");
        gpu.Inspect=LightInspection.Bounce;
        check(gpu.RadiancePasses>0 && gpu.RadiancePasses%RadianceCascades.Levels==0,
            "the projected comparison path runs complete directional cascades");
        int traced=gpu.RadiancePasses;
        // A raised actor overlaps wall art at projected row 66. Its ground
        // support is at row 86, on the lit side of the wall.
        var saved=packet.Data[foot];
        packet.Data[foot]=saved with {Position=new(160.5f,86.5f,20,3)};
        packet.Edit(true);Draw();
        var actorLit=read(target)[foot];
        packet.Data[foot]=saved with {Position=new(160.5f,44.5f,20,3)};
        packet.Edit(true);Draw();
        var actorDark=read(target)[foot];
        check((actorLit&255)>(actorLit>>8&255)+1 && (actorDark&0xffffff)==0 && gpu.RadiancePasses==traced,
            $"moving receiver follows the supported side of a wall without baking the actor ({actorLit:x8}, {actorDark:x8})");
        packet.Data[foot]=saved;packet.Edit(true);
        Draw();
        check(gpu.RadiancePasses==traced,"a steady frame reuses merged intervals without a new trace");
        int Band(uint[] pixels,int y,int x=160)=>Enumerable.Range(-16,33).Sum(i=>(int)(pixels[y*w+x+i]&255));
        var again=read(target);
        check(again.SequenceEqual(reflected),"restoring the original receiver reproduces the merged image pixel for pixel");
        check(Band(again,122)>0,"a wall beyond 28 art pixels returns colored radiance");
        check(Band(again,142)>0,"the outer interval reaches the receiver through all three merges");
        check(Band(again,18)==0 && Band(again,38)==0,"a dark back face occludes the far field");
        check(Band(again,82)>Band(again,142) && Band(again,82)>0,"indirect light falls off away from a painted wall");
        // The blocker only exists in triangle geometry, not in the 4px
        // surface grid. A gap must still pass light from the far interval.
        var barrier=new MeshBuilder();
        void Panel(int a,int b)=>barrier.Quad(new(a,111,0),new(b,111,0),new(b,111,9),new(a,111,9));
        Panel(0,110);Panel(210,w);
        var open=barrier.Finish();
        packet.Landscape=new[]{new ModelInstance(mesh,default),new ModelInstance(open,default)};
        Settle();var gap=read(target);
        Panel(110,210);
        packet.Landscape=new[]{new ModelInstance(mesh,default),new ModelInstance(barrier.Finish(),default)};
        Settle();var shut=read(target);
        Console.WriteLine($"Red wall transmission through gap/closed screen {Band(gap,122)}/{Band(shut,122)}");
        check(Band(gap,122)>0 && Band(shut,122)==0,"a dark mesh blocks interval transmission, with no shadow proxy in the surface grid");
        packet.Landscape=new[]{new ModelInstance(mesh,Vector3.Zero)};
        packet.World=gray;gray.LiveEmitters=new[]{bulb};
        Settle();var neutral=read(target);
        check((neutral[foot]&255)==(neutral[foot]>>8&255) && (neutral[foot]&255)>0,
            "an identical gray wall has no residual red after a scene switch");
        Draw();check(neutral.SequenceEqual(read(target)),"repeated indirect draws never feed energy back into the probes");
        gpu.Inspect=LightInspection.Combined;
        int passes=gpu.DepthPasses;
        gray.LiveEmitters=new[]{bulb with {Color=Vector3.UnitZ}};
        Draw();var blue=read(target);
        check(gpu.DepthPasses==passes && (blue[foot]>>16&255)>(blue[foot]&255)+40,
            "animated color changes shade an idle camera immediately and reuse shadow depth");
        Settle();
        int baked=gpu.ProbePasses;
        for(int i=1;i<=3;i++)
        {
            gray.LiveEmitters=new[]{bulb with {Color=Vector3.UnitZ+new Vector3(.003f*i,0,0)}};
            Draw();
        }
        check(gpu.ProbePasses==baked && !gpu.PendingLights,
            "minor flame flicker lets the indirect field settle");
        gray.LiveEmitters=new[]{bulb with {Color=Vector3.UnitZ+new Vector3(.015f,0,0)}};
        Draw();
        check(gpu.ProbePasses>baked && gpu.DepthPasses==passes,
            "a gradual tint change accumulates against the last traced color and reuses its shadow map");
        gray.LiveEmitters=Array.Empty<Emitter>();
        Draw();
        check((read(target)[foot]&0xffffff)==0 && !gpu.PendingLights && gpu.SubmittedLights==0,
            "removing a light cancels its pending cache update on the same draw");
        // A rectangular fire uses the registered socket, keeps its
        // original power and does not rebake visibility for flame tint.
        var hearth=bulb with {Hearth=true};
        gpu.Inspect=LightInspection.Direct;
        gray.LiveEmitters=new[]{hearth};
        Settle();var warmFire=read(target);
        int fireDraws=gpu.FireSolves;
        check(gpu.FireFields==1 && fireDraws>0 && (warmFire[foot]&255)>35 && (warmFire[back]&255)==0,
            "the real hearth socket supplies an extended light behind the same opaque wall");
        gray.LiveEmitters=new[]{hearth with {Color=Vector3.UnitZ}};
        Settle();var coolFire=read(target);
        check(gpu.FireSolves==fireDraws && (coolFire[foot]&255)==0 && (coolFire[foot]>>16&255)>30,
            "live flame color changes reuse the four fire levels");
        packet.Source=new(145,107,18);
        gray.LiveEmitters=new[]{hearth,hearth with {Point=new(110,96,13)}};
        Settle();var twoFires=read(target);
        check(gpu.FireFields==2 && gpu.CursorFaces==6 && (twoFires[foot]&255)>(warmFire[foot]&255) &&
              (twoFires[back]&255)==0,"two fireplaces and the cursor can share a film without sampling another light");
        gray.LiveEmitters=Array.Empty<Emitter>();packet.Source=new(-500,0,0);
        Settle();check(gpu.FireFields==0 && (read(target)[foot]&255)==0,"extinguishing the fires clears direct and stored emission");
        // A room without a registered fixture can still have a lamp,
        // ambient illumination and a sunlit exterior.
        gpu.Inspect=LightInspection.Bounce;
        packet.Source=new(160,96,13);
        Settle();var cursor=read(target);
        check(gpu.SubmittedLights==0 && Band(cursor,86)>0 && Band(cursor,38)==0,
            "cursor alone returns light from the painted side of the wall");
        int sends=gpu.CursorSends,cursorFrames=gpu.CursorSolves;
        var occluder=new MeshBuilder();
        occluder.Quad(new(110,90,0),new(210,90,0),new(210,90,50),new(110,90,50));
        packet.Moving=new[]{new ModelInstance(occluder.Finish(),default)};
        Settle();
        var screenedCursor=read(target);
        check(gpu.CursorSends>sends && gpu.CursorSolves>cursorFrames && Band(screenedCursor,86)<Band(cursor,86)/3,
            $"a moving mesh interrupts cursor exitance before the bounce ({Band(cursor,86)} to {Band(screenedCursor,86)})");
        packet.Moving=Array.Empty<ModelInstance>();
        Settle();
        check(read(target).SequenceEqual(cursor),"removing a moving blocker restores the settled cascade without a light trail");
        gpu.Inspect=LightInspection.BounceDirection;
        Draw();
        var direction=read(target);
        check((direction[foot]&0xffffff)!=0 && (direction[back]&0xffffff)==0,
            "the incoming bounce direction view respects the sealed wall");
        var savedAir=gpu.Air;var savedScope=gpu.AirScope;
        gpu.SetAir(AirMode.Only);gpu.AirScope=AirSource.Indirect;
        Draw();
        var mist=read(target);
        packet.Settings=packet.Settings with {IndirectPercent=0};
        Draw();
        check(Band(mist,86)>0 && Band(mist,38)==0 && Band(read(target),86)==0,
            "scattered indirect light follows the illuminated side and clears with indirect gain at zero");
        packet.Settings=packet.Settings with {IndirectPercent=100};
        gpu.SetAir(savedAir);gpu.AirScope=savedScope;gpu.Inspect=LightInspection.Bounce;
        packet.CursorGain=LanternMotion.PointerGain;
        Settle();
        int dimBounce=Band(read(target),86);
        check(dimBounce>0 && dimBounce<Band(cursor,86),
            $"stowing at a stationary cursor dims the wall bounce ({Band(cursor,86)} to {dimBounce})");
        packet.CursorGain=0;
        Settle();
        check(Band(read(target),86)==0,"muting the cursor removes its bounce from the painted wall");
        packet.CursorGain=1;
        Settle();
        check(read(target).SequenceEqual(cursor),"reequipping relights the same probes at rest");
        packet.Source=new(162,96,13);
        Draw();
        packet.Source=new(164,96,13);
        int smallMotion=Settle();
        var stopped=read(target);
        var beforeWorld=packet.World;
        packet.World=null;
        Draw();
        packet.World=beforeWorld;
        Settle();
        check(smallMotion<80 && !stopped.SequenceEqual(cursor) && stopped.SequenceEqual(read(target)),
            "a burst of small cursor movements settles to the exact cold-start image at the final point");
        packet.Source=new(30,96,13);
        Settle();var moved=read(target);
        check(Band(moved,86,30)>Band(cursor,86,30) && Band(moved,86)<Band(cursor,86),
            "moving the cursor refreshes the old and new bounce footprints");
        packet.Source=new(-500,0,0);
        // Hold this test illuminant constant to exercise the bright glass
        // shoulder and pigment exchange independently of the dark room.
        packet.Sky=Sky.Interior with { Ambient=new(.84f) };
        packet.Ambient=packet.Sky.Ambient;
        Settle();var interior=read(target);
        check(Band(interior,86)>0 && Band(interior,38)==0,
            "room fill returns from nearby painted walls even with every fixture off");
        // The same receiver appears once in an ordinary room and once in
        // the light of a cutaway window. Check the final GPU output.
        gpu.Inspect=LightInspection.Combined;
        var panePixel=packet.Data[foot];
        packet.Data[foot]=panePixel with {Tint=new(230,200,140,-1),Glow=new(95,80,60,0)};
        packet.Edit(true);
        Draw();
        var panePeak=read(target)[foot]&255;
        gray.Frame.World.FrontGlass=new(paneData);
        Draw();
        var metered=read(target)[foot]&255;
        gray.Frame.World.FrontGlass=WindowLight.Empty;
        packet.Data[foot]=panePixel;
        packet.Edit(true);
        check(panePeak>=250 && metered is >202 and <239,
            $"bright window receivers retain highlight headroom on the GPU ({panePeak} to {metered})");
        gpu.Inspect=LightInspection.Bounce;
        var grain=Room(235);
        for(int i=w*80;i<w*h;i++)grain.Normal[i]=Vector3.Normalize(new(i%2==0?.28f:-.28f,0,1));
        packet.World=grain;
        Settle();var textured=read(target);
        check(Band(textured,158)>Band(interior,158)+80,
            "adjacent relief normals exchange nearby color over an otherwise level floor");
        packet.World=gray;
        packet.Ambient=Vector3.Zero;
        packet.Sky=sky with { Beam=Vector3.One, Direction=Vector3.UnitY };
        Settle();var sunlit=read(target);
        packet.Sky=packet.Sky with {OutdoorExposure=1};
        Settle();
        check(Band(read(target),86)==Band(sunlit,86),
            "daylight adaptation on artificial lights never dims the solar bounce");
        packet.Sky=packet.Sky with {Direction=-Vector3.UnitY};
        Settle();var unlit=read(target);
        check(Band(sunlit,86)>0 && Band(unlit,86)==0,
            "only solar illumination on the front face reflects from the wall");
        packet.Sky=sky;
        Settle();
        check(Band(read(target),86)==0 && !gpu.PendingLights,
            "a fully dark scene retains no indirect floor or wall energy");
        gpu.Inspect=LightInspection.Combined;
        packet.LiveSources=false;
        // Two receivers at the same artwork coordinate. Only the lower one
        // lies beneath the bridge. Never copy light across the depth change.
        var deck=new MeshBuilder();
        deck.Quad(new(126,70,24),new(194,70,24),new(194,130,24),new(126,130,24));
        var ground=packet.Data[foot];
        var flat=packet.Landscape;
        packet.Landscape=new[]{flat[0],new ModelInstance(deck.Finish(),Vector3.Zero)};
        packet.Fixtures.Add(bulb with {Point=new(160,100,37)});
        gpu.Inspect=LightInspection.Direct;
        Settle();
        var under=read(target)[foot]&255;
        packet.Data[foot]=ground with {Position=ground.Position+new Vector4(0,24,24,0)};
        Draw();
        check(under==0 && (read(target)[foot]&255)>30,
            "receivers above and beneath a bridge at one art coordinate keep separate visibility");
        packet.Data[foot]=ground;
        // Aim the original lamp through its thin lower ring and a
        // second source through the solid shade at the same receiver.
        var mount=new CaveLantern(new(160,98,4),new(160.5f,98.5f,20),0);
        packet.Landscape=new[]{flat[0],new ModelInstance(CaveLantern.Metal,mount.Center,mount.Owner)};
        packet.Fixtures[0]=bulb with {Point=mount.Center,Exclude=mount.Owner,FittedBulb=true};
        Settle();var fromGlass=read(target)[foot]&255;
        packet.Fixtures[0]=bulb with {Point=mount.Center};
        Settle();var fromPoint=read(target)[foot]&255;
        packet.Fixtures[0]=bulb with {Point=mount.Center+Vector3.UnitZ*4.5f};
        Settle();var fromAbove=read(target)[foot]&255;
        check(fromGlass>30 && fromPoint<5 && fromAbove<5,
            $"the emitting glass lights through the rim while other lights see the ring and shade ({fromGlass}, {fromPoint}, {fromAbove})");
        packet.Landscape=flat;
        packet.Fixtures[0]=bulb with { Color=new Vector3(.45f) };
        Settle();var one=read(target);
        packet.Fixtures.Clear();
        for(int j=0;j<128;j++)packet.Fixtures.Add(bulb with {Color=new Vector3(.45f/128)});
        Settle();var split=read(target);
        check(Math.Abs((int)(one[foot]&255)-(int)(split[foot]&255))<=1 &&
            (one[foot]&255)>30 && gpu.SubmittedLights==128,
            "128 co-located shares add up to one lamp without a uniform cutoff or duplicate energy");
        gpu.Inspect=LightInspection.Combined;
        var finish=(delegate* unmanaged<void>)host.Get("Finish");
        packet.Fixtures.Clear();
        for(int i=0;i<12;i++)packet.Fixtures.Add(bulb with {
            Point=new(40+i*19,82,19),Color=new Vector3(.07f),FittedBulb=true});
        Draw();
        int firstDraw=gpu.FixtureUpdates;
        Draw();
        check(firstDraw==12 && gpu.FixtureUpdates==0 && gpu.SubmittedLights==12,
            "all twelve mine sockets have shadows on their first draw and reuse them on the next");
        foreach(int count in new[]{63,64,65,128})
        {
            packet.Fixtures.Clear();
            for(int i=0;i<count;i++)packet.Fixtures.Add(new(new(15+i%16*19,85+i/16*12,10),new Vector3(.055f),96));
            int frames=Settle();
            var crowded=read(target);
            check(frames<80 && gpu.SubmittedLights==count && (crowded[foot]&255)>0 && (crowded[back]&255)==0 &&
                gpu.FixtureUpdates==0,$"{count} light GPU path keeps triangle occlusion and settles in {frames} draws");
        }
        var hidden=packet.Fixtures.GetRange(60,68);
        packet.Fixtures.RemoveRange(60,68);
        Draw();
        check(gpu.SubmittedLights==60 && gpu.FixtureUpdates==0,
            "lights beyond the panned view stop shading without redrawing stationary depth");
        packet.Fixtures.AddRange(hidden);
        Draw();
        check(gpu.SubmittedLights==128 && gpu.FixtureUpdates==0,
            "panning back reuses all 68 returning shadow maps before the probe queue settles");
        Settle();
        var body=new MeshBuilder();
        body.Quad(new(-4,0,0),new(4,0,0),new(4,0,24),new(-4,0,24));
        var moving=body.Finish();
        packet.Moving=new[]{new ModelInstance(moving,new(150,104,0))};
        Draw();
        check(gpu.MovingLights is >0 and <=3 && gpu.FixtureUpdates==0,
            "one moving cell selects at most three casters without rebuilding stationary cubes");
        if(!benchmark)return;
        for(int round=0;round<4;round++)
        {
            for(int j=0;j<packet.Fixtures.Count;j++)
                packet.Fixtures[j]=packet.Fixtures[j] with {Color=new Vector3(.055f)};
            int cold=Settle();
            // Retint the identical set of lamps. Include queued GPU work
            // when comparing refresh cost at the same per-draw budget.
            for(int j=0;j<packet.Fixtures.Count;j++)
                packet.Fixtures[j]=packet.Fixtures[j] with {Color=new Vector3(.055f,.035f,.025f)};
            finish();
            long refreshStart=Stopwatch.GetTimestamp();
            int refresh=Settle();
            finish();
            double update=Stopwatch.GetElapsedTime(refreshStart).TotalMilliseconds;
            Console.WriteLine($"128 lights Cascades synchronized color refresh {refresh} draws in {update:F2} ms");
            double[] times=new double[100];
            long age=0;
            int collections=GC.CollectionCount(0);
            for(int i=-10;i<times.Length;i++)
            {
                packet.Moving=new[]{new ModelInstance(moving,new(155+15*MathF.Sin(i*.07f),104,0))};
                var start=Stopwatch.GetTimestamp();
                Draw();finish();
                if(i>=0)times[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                age=Math.Max(age,gpu.OldestProbe);
            }
            Array.Sort(times);
            Console.WriteLine($"128 lights Cascades settle {cold} draws, {gpu.MovingLights} moving, age {age}, median {times[49]:F2} p95 {times[94]:F2} p99 {times[98]:F2} ms, atlas {gpu.FixtureBytes} probes {gpu.ProbeBytes} bytes, {GC.CollectionCount(0)-collections} collections");
        }
    }
}
