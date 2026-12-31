using System.Numerics;

namespace StardewPBR;

static class LakeBedChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const int w=144,h=128,n=w*h;
        Scene Pool(int level=-8,int east=8,bool deck=false,bool sea=false,int left=1,int ox=0,
            bool sewer=false,bool molten=false,bool detail=false)
        {
            var tiles=new TileInfo[n/256];
            var coast=new ShoreTile?[tiles.Length];
            var water=new ShoreTile(level,Enumerable.Repeat((float)level,324).ToArray());
            var owners=new int[n];
            var rgb=new byte[3*n];
            for(int i=0;i<n;i++)
            {
                int x=i%w/16,y=i/w/16,k=y*(w/16)+x;
                bool wet=x>=left && x<east && y>=1 && y<7 && (x!=east-1 || y>=3);
                bool board=deck && x==4 && wet;
                tiles[k]=new(wet,board,board?1:null,WaterZ:wet?level:null,
                    SewerChannel:sewer && wet,Molten:molten && wet);
                if(wet && !board)coast[k]=water;
                owners[i]=board?2:wet?1:0;
                rgb[3*i]=wet?(byte)45:(byte)72;rgb[3*i+1]=145;rgb[3*i+2]=wet?(byte)189:(byte)51;
            }
            uint[] Swatch(uint ink)=>Enumerable.Repeat(ink,256).ToArray();
            var world=new WorldGeometry{Coast=coast,BeachTide=sea,
                BottomArt=new(Swatch(0xff5f8abe),Swatch(0xff394f71),Swatch(0xff000000),sea)};
            if(detail)
            {
                // Place a pad over the seam between two pieces of timber.
                world.BedArt.Add(LakeDecor.Cut(48,48,1212,i=>i%16>=12?0xff114477:0xffca9838));
                world.BedArt.Add(LakeDecor.Cut(64,48,1213,i=>i%16<4?0xff114477:0xffca9838));
                world.PadArt.Add((64,48,Swatch(0xff22aa33)));
                world.BedArt.Add(LakeDecor.Cut(80,48,1322,i=>i%16==5?0xff117722:0xff51477a));
            }
            return new Scene(new Frame(w,h,rgb,owners,new[]{new Sprite(Kind.Ground,0,0,w,h),
                new Sprite(Kind.Water,0,0,w,h),new Sprite(Kind.Wood,0,0,w,h)},Array.Empty<Vector2>(),
                Tiles:tiles,Area:new(ox,0,w,h)){World=world,Reconstruction=Reconstruction.Game});
        }
        check(Enumerable.Range(0,5).Select(i=>LakeBed.Drop(8*i,false)).SequenceEqual(new float[]{0,3,8,13,16}) &&
            Enumerable.Range(0,5).Select(i=>LakeBed.Drop(8*i,true)).SequenceEqual(new float[]{0,4,11,17,20}) &&
            Enumerable.Range(1,159).All(i=>LakeBed.Drop(i*.25f,false)>=LakeBed.Drop((i-1)*.25f,false)),
            "submerged half-tile grades reach the flat inland and sea floors two tiles from shore");
        var scene=Pool();
        var bed=scene.Water!.Bed;
        var detailed=Pool(detail:true).Water!;
        var log=detailed.Bed.Details.Where(d=>d.Ink==0xff114477).ToArray();
        var plant=detailed.Bed.Details.Where(d=>d.Ink==0xff117722).ToArray();
        check(log.Length==128 && log.All(d=>d.A.Z<-8 && d.B.Z<-8) &&
            log.Where(d=>d.B.X==64).All(d=>log.Any(t=>t.A==d.B && t.D==d.C)) &&
            detailed.PadAt(52*w+64) && detailed.Pads.Single().Points.All(p=>p.Z==-8),
            "timber retains a continuous submerged mesh across the stamp under floating lily pads");
        check(plant.Length==16 && detailed.Bed.Details.Count==144 &&
            plant.All(d=>d.A.Y==d.D.Y && d.A.Z>d.D.Z && d.A.Z<-8) &&
            plant[^1].D.Z==detailed.Bed.Height(63*w+85),
            "the blade stencil stands upright on the lake bed without a box of gravel or water");
        var stone=new RiverStone(w,h);
        const uint ochre=0xff115790,blue=0xff967e3b;
        stone.Stamp(48,16,_=>ochre);
        stone.Stamp(64,16,i=>i/16+i%16<=18?ochre:blue);
        check(stone.At(63,24)==1 && stone.At(64,24)==1 && stone.At(65,25)==1 &&
            stone.At(75,23) is >0 and <1 && stone.At(78,30)==0 &&
            stone.At(55,31)>stone.At(55,32) && stone.At(55,32)>0 && stone.At(55,34)==0,
            "native underwater rock joins across two stamps and feathers out at the diagonal toe");
        var bare=new Scene(scene.Frame with {World=new(){Coast=scene.Frame.World.Coast,BedStone=stone}});
        var leaf=Enumerable.Repeat(0xff108844u,256).ToArray();
        var covered=new Scene(scene.Frame with {World=new(){Coast=scene.Frame.World.Coast,BedStone=stone,
            PadArt={(48,16,leaf)}}});
        check(covered.Water!.Pads.Length==1 && bare.Water!.Pads.Length==0 &&
            covered.Water.Bed.Patches.SequenceEqual(bare.Water.Bed.Patches) &&
            covered.Water.Bed.Height(24*w+56)<bed.Height(24*w+56)-1 &&
            covered.Water.Bed.Height(64*w+56)==bed.Height(64*w+56) &&
            covered.Height[24*w+56]==-8 && bare.Water.Receiver(24*w+56) && !covered.Water.Receiver(24*w+56),
            "floating pads mask only their reflections and preserve the submerged rock relief and flat deep bed");
        float Z(int x,int y)=>bed.Height(y*w+x);
        check(float.IsNaN(Z(13,30)) && float.IsNaN(Z(121,32)) && Z(64,64)==-24 &&
            Z(17,64)>Z(24,64) && Z(24,64)>Z(32,64) && Z(32,64)>Z(40,64) && Z(42,64)>Z(52,64),
            "pond soil follows the water footprint and levels out below a flat water plane");
        check(Z(104,56)<Z(111,56) && Z(104,56)<Z(104,48) && Z(104,56)>Z(88,72),
            "the floor grades radially around a projecting corner");
        var start=new Vector3(47,56,-12);
        check(bed.Trace(start,new(2,0,1),-8,out var bank) && bank.Z is >-24 and <-12 &&
            Math.Abs(start.X-bank.X-2*(start.Z-bank.Z))<.0001f &&
            bed.Trace(new(bank.X,bank.Y,-8),Vector3.UnitZ,-8,out var above) &&
            Vector3.Distance(bank,above)<.0001f && bed.Trace(start,new(-2,0,1),-8,out var flat) && flat.Z==-24,
            "a slanting shadow meets the first sloped triangle or the level floor according to light direction");
        check(!bed.Trace(new(10,30,-8),-Vector3.UnitX+Vector3.UnitZ,-8,out _) &&
            !bed.Trace(start,Vector3.UnitX,-8,out _) && !bed.Trace(start,Vector3.UnitZ,-6,out _),
            "bed rays cannot start on dry ground, run horizontally or jump between surface levels");
        var projected=Survey.NativeBottom(scene,bed);
        int rays=0,missed=0;
        for(int i=0;i<n;i++)
        {
            if(!scene.Water.Receiver(i))continue;
            rays++;
            if(!bed.Trace(new(i%w+.5f,i/w+.5f-8,-8),new(0,1,1),-8,out var point) ||
                Math.Abs((projected[i]>>24)-255*Survey.BedVisibility(-8-point.Z))>.51f)missed++;
        }
        check(rays>8000 && missed==0 && Survey.BedVisibility(1)>.8f &&
            Survey.BedVisibility(5)>Survey.BedVisibility(10) && Survey.BedVisibility(10)>Survey.BedVisibility(16) &&
            Survey.BedVisibility(16)>.30f && Survey.BedVisibility(20)<Survey.BedVisibility(16),
            $"water transmits textured shallows and fades to depth on the same triangles as all {rays} viewing rays ({missed} misses)");
        var narrow=Pool(east:3);
        check(narrow.Water!.Bed.Height(64*w+31) is >-17 and <-14 &&
            narrow.Water.Bed.Height(64*w+32) is >-17 and <-14,"opposing banks meet before a narrow channel reaches lake depth");
        var bridge=Pool(deck:true);
        check(bridge.Terrain!.Plank(64*w+72) && bridge.Water!.Bed.Height(64*w+72)==Z(72,64) &&
            !bridge.Water.Receiver(64*w+72),"the deck hides the pond without turning the water under it into an island");
        var salt=Pool(-2,sea:true);
        check(salt.Water!.Bed.Height(64*w+64)==-22 && Pool(-1,sea:true).Water!.Bed.Height(64*w+64)==-21 &&
            Pool(-6).Water!.Bed.Height(64*w+64)==-22,"tidal, sandy review and river planes each retain their own datum");
        check(Pool(sewer:true).Water?.Bed.Patches.Count is null or 0 &&
            Pool(molten:true).Water?.Bed.Patches.Count is null or 0,"sewer and molten surfaces do not inherit pond sediment");
        var cropped=Pool(east:7,left:0,ox:16).Water!.Bed;
        check(Enumerable.Range(38,69).All(x=>Math.Abs(Z(x+16,63)-cropped.Height(63*w+x))<.001f),
            "world-space grades and gravel stay fixed across overlapping camera captures");
        var shared=new Dictionary<Vector2,float>();
        bool joined=true;
        foreach(var q in bed.Patches)
        foreach(var p in new[]{q.A,q.B,q.C,q.D})
        {
            var key=new Vector2(p.X,p.Y);
            if(shared.TryGetValue(key,out float z))joined&=Math.Abs(p.Z-z)<.0001f;
            shared[key]=p.Z;
        }
        check(joined && shared.Count>300 && bed.Patches.Count<n/4,
            "the reusable basin joins adjacent tiles at identical vertices with a sparse interior");
        var shadows=scene.World.Landscape.Value.SelectMany(m=>m.Model.Vertices.Select(v=>v+m.Offset)).ToHashSet();
        check(bed.Patches.All(p=>shadows.Contains(p.A) && shadows.Contains(p.C)) &&
            !shadows.Contains(new(64,56,-8)),"light geometry includes the bed triangles without a solid lid at water level");
        var gray=new uint[n];
        var range=TerrainOverlay.DrawHeight(scene,gray,visibleSurfaces:false);
        check(Math.Abs(range.Min+24*Reconstruction.Game.ZScale)<.01f &&
            gray[64*w+64]<gray[64*w+17] && gray[64*w+17]<gray[64*w+2],
            "the normalized height map shows depth from shore to bottom");
        var lens=new OrbitLens(w,h,new(w/2,h/2,0),new(w/2,h/2));
        (Survey camera,uint[] rgb) Shot(WaterView mode,DisplayMode channel=DisplayMode.Lit,int yaw=0)
        {
            var pixels=new uint[n];
            var camera=new Survey(w,h,new(yaw,yaw==0?30:55),channel==DisplayMode.SurfaceNormals,pixels,
                lens:lens,mesh:Survey.Prepare(scene),paint:channel!=DisplayMode.Mesh,
                calibration:Reconstruction.Game,channel:channel){WaterMode=mode};
            camera.Draw(scene);
            return (camera,pixels);
        }
        var (normal,wet)=Shot(WaterView.Normal);
        var (clear,thin)=Shot(WaterView.Transparent);
        var (dry,soil)=Shot(WaterView.Hidden);
        int at=80*w+64;
        check(Math.Abs(dry.SurfaceAt(64,80)!.Value.Z+24)<.001f &&
            Math.Abs(normal.SurfaceAt(64,80)!.Value.Z+8)<.001f && normal.Depth.SequenceEqual(clear.Depth) &&
            wet[at]!=thin[at] && thin[at]!=soil[at] && wet[4]==soil[4] && (soil[at]&255)<240,
            "transparent orbit preserves the receiver and hidden orbit picks shaded sediment without altering dry ground");
        check(Shot(WaterView.Normal,DisplayMode.Original).rgb.SequenceEqual(Shot(WaterView.Hidden,DisplayMode.Original).rgb),
            "the original comparison ignores underwater inspection modes");
        foreach(var mode in new[]{DisplayMode.Mesh,DisplayMode.SurfaceNormals,DisplayMode.Lit})
        {
            var a=Shot(WaterView.Normal,mode,44);
            var b=Shot(WaterView.Hidden,mode,44);
            check(a.rgb.Zip(b.rgb).Count(p=>p.First!=p.Second)>700 &&
                a.camera.Depth.Zip(b.camera.Depth).Count(p=>p.First-p.Second>1)>700 &&
                a.camera.Depth.Zip(b.camera.Depth).All(p=>float.IsFinite(p.First)==float.IsFinite(p.Second)),
                $"rotated {mode} exposes the same sloped floor with no cracks or new shoreline silhouette");
        }
    }
}
