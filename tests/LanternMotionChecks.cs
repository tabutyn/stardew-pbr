using System.Numerics;

namespace StardewPBR;

internal static class LanternMotionChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(Enumerable.Range(26,12).All(d=>LanternMotion.GuideDots(d)>=7) &&
            LanternMotion.GuideDots(31)==9,"guide survives the usual floor separation and crosses the former cutoff");
        check(LanternMotion.GuideDots(8.9f)==0 && LanternMotion.GuideDots(9)==1 &&
            LanternMotion.GuideDots(float.NaN)==0,"overlapping cursor stamps stay clear");
        check(new[]{1f,2.5f,4f,6f}.All(scale=>
        {
            var offset=new Vector2(96,-72)*scale;
            float d=offset.Length()/scale;
            int dots=LanternMotion.GuideDots(d);
            float gap=d-(6+(dots-1)*LanternMotion.DotPitch);
            return dots==45 && gap>=3 && gap<3+LanternMotion.DotPitch;
        }),"long displaced HUD guide reaches the lamp at every zoom");
        var far=new Vector2(96,-72);
        var cap=LanternMotion.DisplayOffset(far,Reconstruction.Game,true);
        check(MathF.Abs(cap.Length()-Contact.StandOff/Reconstruction.Game.ZScale)<.001f &&
            Vector2.Dot(Vector2.Normalize(cap),Vector2.Normalize(far))>.999f &&
            LanternMotion.GuideDots(cap.Length())==9 &&
            LanternMotion.DisplayOffset(far,Reconstruction.Game,false)==far &&
            LanternMotion.DisplayOffset(new(0,-12),Reconstruction.Game,true)==new Vector2(0,-12),
            "the indoor perimeter guide ends at its diamond within one lift, preserving short and outdoor guides");
        check(!LanternMotion.Equipped(null) && !LanternMotion.Equipped("(O)93") &&
            !LanternMotion.Equipped("(BC)BallRoller.StardewPBR_HandLantern") &&
            LanternMotion.Equipped("(O)BallRoller.StardewPBR_HandLantern"),
            "only the selected Hand Lantern enables the full cursor emitter");
        check(LanternMotion.Gain(false,false)==.5f && LanternMotion.Gain(true,false)==1 &&
            LanternMotion.Gain(false,true)==0 && LanternMotion.Gain(true,true)==0,
            "the surface ring keeps half power, the item restores full power and the study can mute both");
        check(LanternMotion.Gain(false,false,true)==.8f && LanternMotion.Gain(true,false,true)==1 &&
            LanternMotion.Gain(false,true,true)==0 && LanternMotion.Gain(true,true,true)==0,
            "mine cursor raises the empty-hand light to 80 percent, respecting the held lantern and mute");
        const int width=128,height=96;
        var frame=new Frame(width,height,new byte[3*width*height],new int[width*height],
            new[]{new Sprite(Kind.Ground,0,0,width,height),new Sprite(Kind.Box,48,26,24,38)},
            Array.Empty<Vector2>());
        var scene=new Scene(frame);
        var motion=new LanternMotion();
        var start=new Vector3(20,55,8);
        var behind=new Vector3(100,55,8);
        motion.Advance(scene,start,0);
        var first=motion.Advance(scene,behind,1/60d);
        check(first.X>start.X && first.X<behind.X-30,
            "the emitter eases toward a new cursor target instead of jumping there");
        Vector3 point=first;
        bool untouched=true,approached=false;
        float highest=point.Z;
        for(int i=2;i<=150;i++)
        {
            point=motion.Advance(scene,behind,i/60d);
            untouched &= scene.LanternFits(point,LanternMotion.Radius);
            approached |= point.X is >43 and <48 && point.Y is >48 and <61;
            highest=Math.Max(highest,point.Z);
        }
        check(untouched && approached && Vector3.Distance(point,behind)<.06f && highest<12 &&
            !scene.LanternFits(new Vector3(47,55,8),LanternMotion.Radius,out var wallNormal) && wallNormal.X<-.999f,
            $"a swept lantern sphere goes around the building at ground level without crossing its walls ({point}; peak {highest})");
        var clear=new Vector3(100,76,8);
        for(int i=151;i<=300;i++)point=motion.Advance(scene,clear,i/60d);
        check(Vector3.Distance(point,clear)<.06f,"the lantern slides along the building and catches up through open air");
        check(Contact.StandOff==18 && Lighting.LanternEnergy(18*18,1-18*18/17689f)<1.7f &&
            Lighting.LanternEnergy(80*80,1-80*80/17689f)>.30f,
            "the lantern stands 50 percent farther away with a softer center and more reach");
        var skinny=new Cutout(24,52,9,19);
        for(int y=34;y<52;y++)
        for(int x=23;x<=25;x++)skinny.Paint(x,y);
        var marks=new byte[Scene.CursorStampSize*Scene.CursorStampSize];
        var pose=new[]{skinny};
        scene.CursorStamp(scene.Pick(24,40,pose),pose,marks);
        check(marks.Count(v=>v==2)>=10 && Enumerable.Range(0,marks.Length).All(k=>marks[k]!=2 ||
            Math.Abs(k%Scene.CursorStampSize-Scene.CursorStampSize/2)<=1),
            "the moving sprite's bright ring hugs a narrow silhouette instead of crossing the floor");
        var shifted=new Scene(frame with {Area=new MapWindow(16,0,width,height)});
        point=motion.Advance(shifted,clear-Vector3.UnitX*16,300/60d);
        check(Vector3.Distance(point,clear-Vector3.UnitX*16)<.06f,
            "changing capture origin preserves the lantern in world space");
        var window=new LightWindow(width,height)
            {View=new(0,0,width,height,15,12),RequestedLantern=point};
        var lighting=new Lighting(shifted);
        lighting.PrepareLive(window);
        check(window.Source==point && window.Next(shifted,window.View,0,false,Array.Empty<Cutout>(),point)==LightUpdate.None,
            "the worker lights from the solved emitter and keeps a stationary field cached");
        var yellow=FruitLight.Tint(FruitLight.Chroma(0xff18dafe)+FruitLight.Chroma(0xffffffff));
        var blueberry=FruitLight.Tint(FruitLight.Chroma(0xffcf501e)+FruitLight.Chroma(0x004433ff));
        check(yellow.X==1 && yellow.Y>.55f && yellow.Z<.05f && blueberry.Z==1 && blueberry.X<.1f &&
            FruitLight.Tint(FruitLight.Chroma(0xff777777))==Vector3.Zero,
            "ripe fruit supplies its own hue without transparent texels or white shine");
        var idle=Array.Empty<Cutout>();
        lighting.ComposeLive(window,idle);
        var stock=window.Emit.ToArray();
        int center=42*width+23;
        lighting.ComposeLive(window,idle,fruit:new(new(23.5f,42.5f,12),blueberry));
        check((window.Emit[center]>>16&255)>(stock[center]>>16&255)+6 && window.Emit[center+80]==stock[center+80],
            "a visible blueberry casts blue light nearby and leaves distant ground unchanged");
        lighting.ComposeLive(window,idle,fruit:new(new(23.5f,42.5f,12),yellow));
        check((window.Emit[center]&255)>(stock[center]&255)+6 && (window.Emit[center]>>8&255)>(stock[center]>>8&255)+4,
            "a starfruit lights the same ground yellow while the rest of the scene is stationary");
        lighting.ComposeLive(window,idle);
        check(window.Emit.SequenceEqual(stock),"the last fruit highlight clears as soon as the item sprite leaves");
        var fullPool=window.Lamp.ToArray();
        var fullShine=window.LampSpecular.ToArray();
        window.View=window.View with {CursorGain=LanternMotion.PointerGain};
        lighting.PrepareSoftware(window);
        lighting.ComposeLive(window,idle);
        check(fullPool.Any(p=>p>0) && fullShine.Any(p=>p>0) &&
            window.Lamp.SequenceEqual(fullPool.Select(p=>p*.5f)) &&
            window.LampSpecular.SequenceEqual(fullShine.Select(p=>p*.5f)),
            "stowing at the same position halves the cached software pool and glints");
        var unlit=window.View with {CursorGain=0};
        check(window.Next(shifted,unlit,0,false,idle)==LightUpdate.Full,
            "muting the cursor invalidates the field without pointer motion");
        window.View=unlit;
        lighting.PrepareSoftware(window);
        lighting.ComposeLive(window,idle);
        check(window.Lantern==null && window.Fixed.Lantern==null && window.Lamp.All(v=>v==0) &&
            window.LampSpecular.All(v=>v==0) && !stock.SequenceEqual(window.Emit),
            "muting clears the cached diffuse, specular and shadow fields even with the old target present");
        check(window.Next(shifted,unlit with {LampX=5,LampY=9},0,false,idle)==LightUpdate.None,
            "a muted pointer moves on the surface without invalidating software illumination");
        window.View=unlit with {CursorGain=1};
        lighting.PrepareSoftware(window);
        lighting.ComposeLive(window,idle);
        check(window.Emit.SequenceEqual(stock) && window.Lamp.Any(v=>v>0),
            "selecting the lantern again at the same spot restores the original light");
        var orbit=new Survey(25,25,new Orbit(90,60),false,new uint[25*25],calibration:Reconstruction.Game);
        const int size=Scene.CursorStampSize,mid=size*size/2;
        var contour=new byte[size*size];
        check(orbit.CursorStamp(12,12,contour) && contour[mid+3]==2 && contour[mid+3*size]==2,
            "the orbit cursor follows a facing surface at the projected pointer");
        for(int y=0;y<25;y++)for(int x=0;x<25;x++)
            orbit.Depth[25*y+x]=((y-12)+(x>12?24:0))/orbit.Scale;
        check(orbit.CursorStamp(12,12,contour) && contour[mid+3]==0 && contour[mid-3]==2 &&
              contour[mid+3*size]!=2 && contour[mid+2*size]==2,
            "orbit ring wraps a slope and clips behind an intervening edge");
        orbit.Depth[25*12+12]=float.NegativeInfinity;
        check(!orbit.CursorStamp(12,12,contour) && !orbit.CursorStamp(-1,0,contour),
            "orbit leaves the native pointer in empty space");
        var darkOptions=Options.Default with {CursorGain=0};
        var surveyDark=new OrbitLight(scene,Sky.Interior,start,idle,darkOptions);
        var surveyLit=new OrbitLight(scene,Sky.Interior,start,idle,Options.Default);
        var site=new Vector3(start.X,start.Y,0);
        check(surveyDark.Exposure(site,Vector3.UnitZ,0).X<surveyLit.Exposure(site,Vector3.UnitZ,0).X &&
            surveyDark.HandleGlint(site,Vector3.UnitZ,Vector3.UnitZ,0)==Vector3.Zero,
            "muting in orbit removes the mouse pool and glint");
        var surveyDim=new OrbitLight(scene,Sky.Interior,start,idle,Options.Default with {CursorGain=LanternMotion.PointerGain});
        Vector3 FloorLight(OrbitLight l)=>l.Exposure(site,Vector3.UnitZ,0);
        check(Vector3.Distance(FloorLight(surveyDim),Vector3.Lerp(FloorLight(surveyDark),FloorLight(surveyLit),.5f))<.00001f,
            "orbit keeps the same ambient floor under the half-power cursor");
        var canopy=new Cutout(88,35,16,24);
        for(int y=13;y<=20;y++)
        for(int x=81;x<95;x++)
            canopy.Paint(x,y);
        for(int y=21;y<35;y++)canopy.Paint(88,y);
        var grove=new Scene(frame with {Trees=new[]{canopy}});
        check(!grove.LanternFits(new Vector3(84.5f,36,18),LanternMotion.Radius) &&
            grove.LanternFits(new Vector3(84.5f,36,6),LanternMotion.Radius),
            "the sphere touches the tree canopy and can pass below the branches");

        var room=new Scene(frame with {Trees=new[]{canopy},Indoors=true});
        motion.Reset();
        var under=new Vector3(84.5f,36,6);
        var above=new Vector3(84.5f,36,30);
        point=motion.Advance(room,under,0);
        bool clearRoute=point==under;
        bool leftShaft=false;
        for(int i=1;i<=180;i++)
        {
            point=motion.Advance(room,above,i/60d);
            clearRoute &= room.LanternFits(point,LanternMotion.Radius);
            leftShaft |= Vector2.Distance(new(point.X,point.Y),new(under.X,under.Y))>LanternMotion.Radius;
        }
        check(clearRoute && leftShaft && Vector3.Distance(point,above)<.06f,
            $"the indoor lantern takes a clear path around an overhang and reaches its target ({point})");
        motion.Reset();
        motion.Advance(room,above,0);
        bool descendedClear=true;
        for(int i=1;i<=150;i++)
        {
            var moving=under+Vector3.UnitX*MathF.Sin(i*.23f)*Math.Max(0,3-i/15f);
            point=motion.Advance(room,moving,i/60d);
            descendedClear &= room.LanternFits(point,LanternMotion.Radius);
        }
        check(descendedClear && Vector3.Distance(point,under)<.06f,
            $"the lantern descends from above an overhang while the cursor keeps moving ({point})");

        var outdoor=new Scene(frame with {Reconstruction=Reconstruction.Game,
            Tiles=Enumerable.Range(0,width/16*(height/16)).Select(i=>
                new TileInfo(false,SurfaceZ:i/8<3?36:0)).ToArray()});
        motion.Reset();
        var summit=new Vector3(30,36,54);
        var baseOfShelf=new Vector3(30,90,12);
        point=motion.Advance(outdoor,summit,0);
        bool terraceClear=true;
        float largestStep=0;
        for(int i=1;i<=120;i++)
        {
            var last=point;
            point=motion.Advance(outdoor,baseOfShelf,i/60d);
            terraceClear &= outdoor.LanternFits(point,LanternMotion.Radius);
            largestStep=Math.Max(largestStep,Reconstruction.Game.Physical(point-last).Length());
        }
        check(terraceClear && largestStep<6.68f && Vector3.Distance(point,baseOfShelf)<.06f,
            $"the calibrated lantern slides off the upper shelf and follows lower terrain without a jump ({point})");

        // The pond's face and basin share an owner yet have different
        // world depths. Sample the marked rear water edge and open water.
        const int left=24,top=8;
        var pond=new Sprite(Kind.Prop,left,top,80,80,top+80,71,Design.Pond);
        var owner=new int[width*height];
        var mesh=Proxy.Build(new[]{pond})[0].Mesh!;
        for(int y=0;y<80;y++)
        for(int x=0;x<80;x++)
            if(mesh.Hit(x,y,out _,out _))owner[(top+y)*width+left+x]=1;
        var pool=new Scene(frame with {Owner=owner,Sprites=new[]{frame.Sprites[0],pond}});
        const int half=size/2;
        var stamp=new byte[size*size];
        var edge=pool.Pick(left+48,top+12);
        pool.CursorStamp(edge,null,stamp);
        bool At(int x,int y,byte ink)=>stamp[(y+half)*size+x+half]==ink;
        int marked=0;
        bool hugs=true;
        for(int y=-half;y<=half;y++)
        for(int x=-half;x<=half;x++)
            if(At(x,y,2))
            {
                var p=pool.Pick(left+48+x,top+12+y);
                hugs &= p.Owner==edge.Owner && Vector3.DistanceSquared(p.Point,edge.Point)<=12.25f;
                marked++;
            }
        check(hugs && marked>=6 && !At(0,0,2),
            "the selector bends along the visible basin instead of painting through the pond rim");
        var clearWater=pool.Pick(left+40,top+44);
        pool.CursorStamp(clearWater,null,stamp);
        check(At(-3,-1,2) && At(4,-1,1) && pool.LanternFits(
            LanternMotion.FindSpace(pool,pool.LanternTarget(edge)),LanternMotion.Radius),
            "the open surface keeps its projected ring and the rim lantern still finds clear space");

        CrossingChecks(check);

        var closeToEdge=new Vector3(46.5f,55,8);
        var nearest=LanternMotion.FindSpace(room,closeToEdge);
        check(nearest.Z==closeToEdge.Z && nearest.X<closeToEdge.X &&
            room.LanternFits(nearest,LanternMotion.Radius),
            "an indoor target overlapping a wall snaps into nearby air at the same height");
    }

    static void CrossingChecks(Action<bool,string> check)
    {
        const int w=384,h=192;
        var camera=Reconstruction.Game;
        var room=new Scene(new Frame(w,h,new byte[3*w*h],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>())
            {Reconstruction=camera,Indoors=true});
        var lamp=new LanternMotion();
        bool Sweep(Vector3 start,Vector3 end,int fps,float seconds,bool reverse=false)
        {
            lamp.Reset();
            var last=lamp.Advance(room,start,0);
            for(int i=1;i<=fps*seconds;i++)
            {
                if(reverse && i==fps/4)end=start;
                var point=lamp.Advance(room,end,(double)i/fps);
                if(!room.LanternFits(point,LanternMotion.Radius) ||
                    camera.Physical(point-last).Length()*fps>400.05f)return false;
                for(int j=1;j<12;j++)
                    if(!room.LanternFits(Vector3.Lerp(last,point,j/12f),.5f))return false;
                last=point;
            }
            return camera.Physical(last-end).Length()<1;
        }

        // Match a low oblique cursor move from the reading room. Stepping
        // around the end of the case used to stop at every route corner.
        for(int y=110;y<126;y++)Array.Fill(room.Blockers,(byte)48,y*w+86,42);
        check(new[]{30,60,120}.All(hz=>Sweep(new(106.3f,142,18.38f),new(119.7f,75.15f,31.18f),hz,.65f)),
            "the lamp clears a bookcase and relights the selected floor at low and high frame rates");

        check(Sweep(new(263.5f,56.5f,8),new(8.5f,161.5f,31),24,1.5f),
            "a dropped frame still shows a clear turn around the corner of a shelf");

        // The rising path sits exactly one radius from a wall. Weighted
        // interpolation of a constant X can put one sample inside it.
        Array.Clear(room.Blockers);
        for(int y=0;y<h;y++)
        {
            Array.Fill(room.Blockers,(byte)58,y*w+246,3);
            Array.Fill(room.Blockers,(byte)58,y*w+298,3);
        }
        check(Sweep(new(201.5f,126.5f,31),new(310.5f,54.5f,8),20,1.2f),
            "an exactly tangent climb clears parallel walls even at 20 frames per second");

        // This wall spans the full width. Neither end is reachable by
        // sliding and the local search cannot see the far side.
        Array.Clear(room.Blockers);
        Array.Fill(room.Blockers,(byte)96,80*w,20*w);
        Vector3 near=new(70,124,18),far=new(70,38,18);
        check(Sweep(near,far,60,.85f) && Sweep(far,near,60,.85f),
            "the lantern takes a clear overhead route in both directions across a wide obstacle");
        check(Sweep(near,far,60,.8f,true),
            "reversing the pointer cancels a climb instead of visiting the stale target");

        // Two broad projecting eaves either side of the same wall. The
        // emitter has to back out before climbing and return under the
        // other eave to light the chosen spot.
        for(int y=8;y<181;y++)
        for(int x=28;x<116;x++)
        {
            if(y is >=80 and <100)continue;
            int i=x+y*w;
            room.Blockers[i]=68;
            room.BlockerOwner[i]=Terrain.ShadowOwner;
            room.OpenTerrainBelow(i,42);
        }
        check(room.LanternColumn(near,32,LanternMotion.Radius) && room.LanternFits(near with {Z=85},LanternMotion.Radius) &&
            !room.LanternColumn(near,85,LanternMotion.Radius) &&
            !room.LanternColumn(near with {Z=85},near.Z,LanternMotion.Radius),
            "clear endpoints on opposite sides of a raised roof cannot bypass the vertical sweep");
        check(room.LanternFits(near,LanternMotion.Radius) && !room.LanternFits(near with {Z=45},LanternMotion.Radius) &&
            Sweep(near,far,60,1.5f) && Sweep(far,near,30,1.5f),
            "two covered targets stay reachable when neither one has room for a vertical climb");
    }
}
