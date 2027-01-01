using System.Numerics;
using StardewPBR;

// Replay a furnished room independently of the camera. Check illumination
// and the angular moment on both sides, including hidden receivers.
internal static class PanelChecks
{
    internal static void Run(ShadowDevice gpu,uint target,Action<bool,string> check)
    {
        const int w=320,h=180;
        var previous=RenderSettings.Current;
        try
        {
            var room=new WorldGeometry {CeilingRooms=new[]{new CeilingRoom(new(160,90),new(w,h))}};
            room.RoomTrim[1]=new(48,false,Strip:new(0,8,16,South:8));
            room.RoomParts[1]=new(RoomSprite.Get(new("towninterior",32,163)),9,7,"Front",Trim:room.RoomTrim[1]);
            var scene=new Scene(new Frame(w,h,Enumerable.Repeat((byte)128,w*h*3).ToArray(),new int[w*h],
                new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Prop,152,112,16,16)},Array.Empty<Vector2>())
                {Indoors=true,World=room,Reconstruction=Reconstruction.Game});
            RenderSettings.Current=new(){IsolateCeiling=true,Ceiling=new(){Grid=2,Size=42,Power=300}};
            var packet=new GpuFrame();
            gpu.RequestGrid(ProbeQuality.Adaptive);
            gpu.Watch(LightImage.Sites);
            gpu.SelectSheet(SiteLayer.Floor,SiteValue.Direct,0);
            var pixels=new uint[32*32];
            for(int y=2;y<32;y++)for(int x=1;x<31;x++)
                if(y<16 || x is >=4 and <8 or >=24 and <28)pixels[y*32+x]=0xff405179;
            var table=FurnitureShape.Make(Design.FurnitureTable,18,0,32,32,false,pixels)!;
            var left=table.Place(72,82);
            var right=table.Place(207,82);
            Cutout Farmer(int at)
            {
                var body=new Cutout(at,90,18,27){IsFarmer=true};
                for(int y=63;y<90;y++)for(int x=at-9;x<at+9;x++)body.Paint(x,y,0xff0066cc);
                return body;
            }
            var walker=Farmer(145);
            Vector4[] Sample(string name,params Cutout[] bodies)
            {
                packet.Begin(scene,bodies,w,h,default,Sky.At(720,1140,1200,0,0).Inside(),default,Vector3.UnitZ,true);
                for(int i=0;i<w*h;i++)packet.Data[i]=new(new(i%w+.5f,i/w+.5f,0,1),
                    new(Vector3.UnitZ,0),new(Vector3.UnitZ,.9f),new(100,100,100,-1),default,default);
                int count=0,errors=0;
                Vector4[]? cached=null,axes=null;
                gpu.AuditPanelSides=(map,flux,direction)=>{
                    if(cached==null){cached=flux;axes=direction;return;}
                    for(int i=0;i<map.Count*2;i++)
                    {
                        if(map.PaintData[4*(i/2)].W==0)continue;
                        count++;
                        if(cached[i]!=flux[i] || axes![i]!=direction[i])errors++;
                    }
                };
                for(int tick=0;tick<32 && count==0;tick++)gpu.Composite(packet,new(target));
                if(count==0)throw new Exception($"Missing panel draw, {gpu.PanelBakes} bakes, {packet.Fixtures.Count} lamps, {packet.Landscape.Length} models, {gpu.Lattice!=null} volume, {gpu.PendingLights} pending");
                gpu.AuditPanelSides=null;
                check(count>0 && errors==0,$"{name} agrees with full tracing on both sides ({errors} differences over {count})");
                return cached!.Take(2*w*h).ToArray();
            }
            void VerifyFloor(string name)
            {
                gpu.SelectSheet(SiteLayer.Floor,SiteValue.Direct,0);
                gpu.Composite(packet,new(target));
                var actual=gpu.Picture!.Pixels;
                gpu.AuditFullPanels=true;
                try
                {
                    packet.Shadows=false;
                    gpu.Composite(packet,new(target));
                    packet.Shadows=true;
                    gpu.SelectSheet(SiteLayer.Floor,SiteValue.Direct,0);
                    gpu.Composite(packet,new(target));
                    check(actual.Any(c=>c.X>0) && actual.SequenceEqual(gpu.Picture!.Pixels),
                        $"{name} matches a new direct lighting pass at every visible floor sample");
                }
                finally{gpu.AuditFullPanels=false;}
            }
            var empty=Sample("empty floor",walker);
            var a=Sample("place table",walker,left);
            int bakes=gpu.PanelBakes;
            int repairs=gpu.PanelRepairs;
            var b=Sample("move table",walker,right);
            check(gpu.PanelRepairs>repairs,"furniture moves repair affected shadow cones within the existing room");
            check(gpu.PanelBakes>bakes && !a.SequenceEqual(b),"moving the table refreshes stationary shadows");
            bakes=gpu.PanelBakes;
            Sample("walk past table",Farmer(151),right);
            check(gpu.PanelBakes==bakes,"walking reuses furniture and room lighting");
            VerifyFloor("walk past furniture");
            var c=Sample("remove table",walker);
            check(c.SequenceEqual(empty) && !c.SequenceEqual(a),"removing furniture restores the original floor");
            RenderSettings.Current=RenderSettings.Current with {Ceiling=new(){Grid=1,Power=300,Size=45}};
            Sample("single panel with furniture",walker,left);
            bakes=gpu.PanelBakes;
            RenderSettings.Current=RenderSettings.Current with {Ceiling=new(){Grid=1,Power=200,Size=45}};
            Sample("dimmer",walker,left);
            check(gpu.PanelBakes==bakes,"changing brightness leaves geometric contributions resident");
            VerifyFloor("dimmer");
            var baseFloor=gpu.Picture!.Pixels;
            packet.Fixtures.Add(new Emitter(new(48,124,12),new(1,.5f,.2f),72){Hearth=true});
            VerifyFloor("mixed panel and hearth");
            var mixed=gpu.Picture!.Pixels;
            int lit=0,unlit=0;
            for(int y=103;y<143;y++)for(int x=30;x<65;x++)
            {
                int i=y*w+x;
                if(mixed[i].X>baseFloor[i].X)lit++;
                else unlit++;
            }
            check(lit>unlit,"the front-facing run receives hearth light across adjacent floor texels");
            int tested=0,missed=0;
            gpu.AuditSurfaceReuse=(pass,row,prior,full)=>
            {
                if(pass!="direct")return;
                for(int k=0;k<prior.Length;k++)
                {
                    tested++;
                    if(prior[k]!=full[k])missed++;
                }
            };
            var fire=packet.Fixtures.Last();
            foreach(var placement in new[]{right,left,right})
            {
                packet.Begin(scene,new[]{Farmer(141),placement},w,h,default,Sky.At(720,1140,1200,0,0).Inside(),default,Vector3.UnitZ,true);
                packet.Fixtures.Add(fire);
                gpu.Composite(packet,new(target));
            }
            check(tested>0 && missed==0,$"disjoint furniture and actor updates match full direct lighting on {tested} sides ({missed} differences)");
        }
        finally{gpu.AuditSurfaceReuse=null;gpu.AuditPanelSides=null;RenderSettings.Current=previous;}
    }
}
