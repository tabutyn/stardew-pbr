using System.Numerics;

namespace StardewPBR;

// Maps are immutable on the render thread. Bind each fitted light once
// per scene, keyed by the native unlifted foot, then follow the game state
// even if the fireplace was unlit at capture. Do not hold Furniture here.
internal readonly record struct RoomSocket(HearthLayout? Fire,FixtureLayout? Fixture,Emitter[] Lights)
{
    internal static void Bind(Scene scene,Dictionary<(int X,int Y),RoomSocket> targets)
    {
        targets.Clear();
        var world=scene.Frame.World;
        foreach(var (id,art) in world.Hearths)
            Add(id,art.Layout,null,art.Sources(true));
        foreach(var (id,art) in world.Fixtures)
            if(art.Layout.Kind!=FixtureKind.Window)Add(id,null,art.Layout,art.Sources(true));

        void Add(int id,HearthLayout? fire,FixtureLayout? fixture,IEnumerable<FixtureEmitter> sources)
        {
            var body=scene.Proxies[id];
            if(body.Mesh?.NativeContacts!=true || scene.Frame.Sprites[id].FurnitureFoot is not { } foot)return;
            float support=scene.Support(body)+body.Lift;
            Vector3 origin=new(body.Art.X,body.Front+support,support);
            targets[foot]=new(fire,fixture,sources.Select(s=>
                new Emitter(origin+s.Position,s.Tint,s.Reach,ReplacedLive:true)).ToArray());
        }
    }

    internal void Emit(string id,bool burning,bool on,List<Emitter> output)
    {
        // A housing can be removed or replaced at the same foot while
        // the next capture is being prepared.
        if(Fire is { } hearth ? burning && HearthLayout.Stock(id)==hearth :
            Fixture is { } lamp && (lamp.AlwaysLit || on) && FixtureLayout.Stock(id)==lamp)
            output.AddRange(Lights);
    }
}

internal static class HutchHardware
{
    internal static bool Model(Design d)=>d is Design.MapHutchBowl or Design.MapHutchTap
        or Design.MapHutchLamp or Design.MapHutchBars;
}

internal static class ModelLights
{
    // The camera supplies the visible point and, when available, its
    // painted RGB. At the art angle the shader samples the native frame.
    internal static bool Finish(Scene scene,int owner,Vector3 p,bool glazing,bool torches,
        float night,Vector3? painted,ref Vector3 tint,ref Vector3 glow)
    {
        if((uint)owner>=scene.Proxies.Length)return false;
        var art=scene.Proxies[owner].Art;
        float row=p.Y-p.Z;
        bool sign=art.Design==Design.MapMarket && JojaPanel(p.X-art.X,row-art.Y);
        if(!(sign && torches) && !(glazing && art.Kind==Kind.Furniture))return sign;
        int x=(int)MathF.Floor(p.X),y=(int)MathF.Floor(row);
        Vector3 rgb;
        if(painted is { } ink)rgb=ink;
        else
        {
            uint c=OrbitArt.Rgb(scene.Frame,y*scene.W+x);
            rgb=new(c&255,c>>8&255,c>>16&255);
        }
        if(sign && torches)glow+=SignLight(rgb);
        if(glazing && art.Kind==Kind.Furniture)
        {
            float glass=Glass(scene.Frame,owner,x,y,night,out var emitted);
            glow+=emitted+rgb*(glass*.71f);
            tint*=1-glass;
        }
        return sign;
    }

    // Restrict the sky response to measured panes and the active screen
    // to the area inside the bezel. The housing stays normally lit.
    internal static float Glass(Frame frame,int owner,int x,int y,float night,out Vector3 addition)
    {
        addition=default;
        if((uint)owner>=frame.Sprites.Length)return 0;
        ref readonly var sprite=ref frame.Sprites[owner];
        if(sprite.Kind!=Kind.Furniture)return 0;
        int u=x-sprite.X,v=y-sprite.Y;
        if(sprite.Design==Design.FurnitureTubeTV && frame.World.ActiveScreens.Contains(owner) &&
            u is >=5 and <25 && v is >=14 and <30)
        {
            addition=new(5,9,14);
            return .8f;
        }
        if(!frame.World.Fixtures.TryGetValue(owner,out var fixture) ||
            fixture.Layout.Kind!=FixtureKind.Window || !fixture.Pane(u,v))return 0;
        float day=1-Math.Clamp(night,0,1);
        addition=new Vector3(4,6,8)*day;
        return .24f*day;
    }

    // A glowing glass housing emits over its whole area. Its center
    // point must not project its own tiny frame across the ground.
    // Other emitters and the sun still see the complete ironwork.
    internal static bool GlowingPost(Design d)=>d is Design.TimberLantern or Design.IronLantern;
    // One red cycle per second. Keep a little light in the trough
    // instead of switching every nearby shadow completely off.
    internal static float PortalPower(float seconds)=>.65f+.35f*MathF.Cos(seconds*MathF.Tau);
    // The lightbox projects onto the street and its surround. Suppress
    // both diffuse and specular on the emitting panel itself.
    internal static bool JojaPanel(float x,float row)=>x is >=67 and <134 && row is >=70 and <86;
    // The lettering is cyan. Avoid lighting blue trim, steel, the
    // white surround or a replacement closed-shop panel.
    internal static Vector3 SignLight(Vector3 rgb)
    {
        float energy=Math.Clamp((Math.Min(rgb.Y,rgb.Z)-rgb.X-96)/80,0,1);
        return new Vector3(12,154,181)*energy;
    }

    internal static bool Emits(Design d,bool active=false)=>d==Design.MapBlacksmith || active && d==Design.FurnitureTubeTV || d is Design.MapMarket or Design.Hutch or Design.MapHutchLamp or Design.PortalFigure ||
        GlowingPost(d) || PortableArcades.Model(d);

    // Positions are in the fixture's own front-relative coordinates.
    // Screens emit just ahead of the glass, between the hood and shelf.
    // The fitted caps begin below Z23. Place the lamps in the clear
    // glass interval, above both metal bases and below both caps.
    internal static IEnumerable<FixtureEmitter> Lamps(Design d)
    {
        // Cool outward spill under the Joja sign. Both
        // renderers get the same world-space light positions.
        if(d==Design.FurnitureTubeTV)
            yield return new(new(15,3,20.5f),new(.44f,.76f,1.15f),Lighting.TorchReach);
        if(d==Design.MapBlacksmith)
            yield return new(new(23,5,38),new(2.1f,1.23f,.5f),Lighting.TorchReach,NightOnly:true);
        if(d==Design.MapMarket)
        {
            foreach(int x in new[]{82,116})
                yield return new(new(x,8,68),new(.76f,3.15f,4.5f),Lighting.TorchReach);
        }
        // Just outside the rim on the red membrane's front axis.
        if(d==Design.PortalFigure)
            yield return new(new(8,-2.5f,16),new(1,.065f,.035f),Lighting.TorchReach);
        if(PortableArcades.Model(d))
        {
            bool kart=d==Design.JunimoCabinet;
            var color=kart?new Vector3(.31f,.54f,.98f):
                d==Design.CursedCabinet?new Vector3(.68f,.30f,.89f):new Vector3(.95f,.49f,.20f);
            yield return new(new(8.5f,-3.5f,kart?13:16),color,Lighting.TorchReach);
        }
        if(GlowingPost(d))
            yield return new(new(5.5f,-4.5f,21),new(1,.79f,.45f),Lighting.TorchReach);
        var tint=new Vector3(.36f,.81f,1);
        if(d==Design.MapHutchLamp)yield return new(new(8.5f,7.5f,27),tint,Lighting.TorchReach);
        if(d==Design.Hutch)
        {
            yield return new(new(8.5f,1.5f,21),tint,Lighting.TorchReach);
            yield return new(new(103.5f,1.5f,21),tint,Lighting.TorchReach);
        }
    }
}

internal sealed partial class Builder
{
    internal const int BorderRise=3;

    // A board that ends against soil has a painted front edge. Spending
    // the last three rows on that face keeps its shadow out of the soil
    // cells beneath it. A continuing side rail still needs all 16 rows.
    internal static Structure BedEnd(byte[] mask)
    {
        var builder=new Builder();
        builder.Box(0,16,0,16-BorderRise,0,BorderRise);
        return builder.SkinMeasuredFurniture(16,16,16,mask);
    }

    void RoomHardware(Design shape)
    {
        switch(shape)
        {
            case Design.MapGlassEdging:
                // Project the full board over its native tile. Offset the
                // footprint by the rise so adjacent tops have no step.
                Box(0,16,-BorderRise,16-BorderRise,0,BorderRise);break;
            case Design.MapGlassPot: ClayPot(8);break;
            case Design.MapGlassPalm:
                Turn(8,7,6.3f,5.7f,20,(0,.45f),(3,1),(7,.88f),(8,.68f));
                DisplayRod(P(8,7,7),P(8,7,34),1.65f,1.15f);
                break;
            case Design.MapGlassSprout:
                Turn(8,5,5,4,18,(0,.58f),(3,1),(4,1));break;
            case Design.MapGlassFlower:
                Turn(8,7,6,4,18,(0,.53f),(2,1),(4,1),(5,.66f));break;
            case Design.MapHutchBowl:
                Box(1,15,1,13,0,1);
                Box(1,15,1,2,1,3);Box(1,15,12,13,1,3);
                Box(1,2,2,12,1,3);Box(14,15,2,12,1,3);
                break;
            case Design.MapHutchTap:
                Turn(5,5,5,4,16,(0,.8f),(1,1),(2,.86f));
                DisplayRod(P(5,5,2),P(5,6,8),2.3f,2);
                DisplayRod(P(5,6,8),P(15,6,8),1.8f,1.45f);
                DisplayRod(P(13,6,8),P(13,6,5),1.55f,1.35f);
                break;
            case Design.MapHutchBars:
                for(int x=2;x<=14;x+=5)
                    DisplayRod(P(x,0,16),P(x,0,32),1.1f,1.1f,12);
                break;
            case Design.MapHutchLamp:
                Box(5,11,0,1,21,29);
                DisplayRod(P(8,0,26),P(8,-3,26),1.5f,1.55f);
                Turn(8,-3,3,2.6f,16,(23,.56f),(25,1),(28,.63f));
                break;
            case Design.FurnitureTubeTV:
                // Budget TV, 30x44 opaque bounds. The cabinet front is
                // ten rows, screen occupies rows 14..29 and vents 6..9.
                Box(0,30,0,12,0,10);
                Box(3,27,1,12,10,31);
                Box(5,25,.5f,1,13,28);
                // The shallow vent sits above the flat screen housing.
                Box(9,21,3,7,31,33);
                break;
        }
    }

    void ClayPot(float x)=>TurnRings(x,6,7.5f,5.9f,24,true,
        (0,.58f),(7,.91f),(7,1),(9,1),(9,.77f),(2,.44f));

    // Each contiguous run of painted leaves is extruded around the stem.
    // A unit of depth trades one unit of height, keeping the exact native
    // silhouette, including holes and single-pixel branch tips, in projection.
    void LeafRuns(byte[] mask,int width,int height,int rows,float depth,float thickness,int firstRow=0)
    {
        for(int y=firstRow;y<rows;y++)
        for(int x=0;x<width;)
        {
            if(mask[y*width+x]==0){x++;continue;}
            int end=x+1;
            while(end<width && mask[y*width+end]!=0)end++;
            // Even the thinnest stem must cross an overhead sample center.
            float half=Math.Clamp((end-x)*.38f,.625f,thickness);
            float near=Math.Max(0,depth-half),far=Math.Min(height-y-1,depth+half);
            if(y==height-1 && firstRow>0)Box(x,end,0,1,0,.9f);
            else if(far>near)
            {
                Vector3 Corner(float u,float d,float row)=>P(u,d,height-row-d);
                var a=Corner(x,near,y);var b=Corner(end,near,y);
                var c=Corner(end,near,y+1);var d=Corner(x,near,y+1);
                var e=Corner(x,far,y);var f=Corner(end,far,y);
                var g=Corner(end,far,y+1);var h=Corner(x,far,y+1);
                Quad(a,b,c,d,Vector3.UnitY);Quad(e,f,g,h,-Vector3.UnitY);
                Quad(a,e,f,b,Vector3.UnitZ);Quad(d,c,g,h,-Vector3.UnitZ);
                Quad(a,d,h,e,-Vector3.UnitX);Quad(b,c,g,f,Vector3.UnitX);
            }
            x=end;
        }
    }

    internal static Structure? FitLeafRuns(Sprite s,byte[] mask,Cutout? art=null)
    {
        if(s.Width!=16)return null;
        var b=new Builder();
        // Near the rim the sprite includes both overhanging leaves and
        // terracotta. Keep the complete contact mask, but do not extend
        // the pot's paint into a second curtain in front of the pot.
        byte[] Hanging(int first,int end)
        {
            if(art==null)return mask;
            var foliage=(byte[])mask.Clone();
            bool green=false;
            for(int y=first;y<end;y++)
            for(int x=0;x<16;x++)
            {
                if(mask[y*16+x]==0)continue;
                uint ink=art.Pixel(s.X+x,s.Y+y);
                if((byte)(ink>>8)>(byte)ink)green=true;
                else foliage[y*16+x]=0;
            }
            return green?foliage:mask;
        }
        switch(s.Design,s.Height)
        {
            case (Design.PottedBroadleaf,32):
                // Keep the exact front stencil over the same individual
                // blades as the physical model, including the low overhang.
                b.Planter(s.Design);break;
            case (Design.PottedSapling,32):
                // Preserve the cut leaf edges in both placed and moving
                // versions, with a short stem bridging the soil to row 21.
                float soil=b.SaplingPot(4.59f);
                b.Turn(7.5f,4.5f,1,1.15f,12,(soil,1),(6.8f,1));
                b.LeafRuns(mask,16,32,22,4.5f,3.2f);break;
            case (Design.PottedFlowerSprigs,32):
                b.RoundPot(4.2f,4.1f,3.95f,7.15f);
                b.LeafRuns(mask,16,32,22,4.2f,2.8f);break;
            case (Design.PottedRosette,32):
                b.RoundPot(5,6.4f,4.85f,4.65f);
                b.LeafRuns(mask,16,32,24,5,3.6f);break;
            case (Design.PottedVine,32):
                b.RoundPot(4,4.8f,3.8f,5.7f);
                b.LeafRuns(mask,16,32,23,5,3.2f);
                // The two strings of hanging leaves reach the floor
                // in front of the pot. Keep their clear gap.
                b.LeafRuns(Hanging(23,32),16,32,32,1.7f,1.68f,23);break;
            case (Design.SeasonBasket,32):
                b.RoundPot(4.65f,5.35f,4.52f,5.65f,.91f);
                b.LeafRuns(mask,16,32,23,5.4f,3.4f);
                b.LeafRuns(Hanging(23,27),16,32,27,2.15f,1.4f,23);break;
            case (Design.SeasonFern,32):
                b.RoundPot(4.65f,6.6f,4.52f,6.3f,.91f);
                b.LeafRuns(mask,16,32,22,5.1f,3.6f);
                b.LeafRuns(Hanging(22,27),16,32,27,2.15f,1.5f,22);break;
            case (Design.MapGlassPalm,48):
                b.RoomHardware(s.Design);b.LeafRuns(mask,16,48,20,7,4);break;
            case (Design.MapGlassFlower,32):
                b.RoomHardware(s.Design);b.LeafRuns(mask,16,32,22,7,3);break;
            case (Design.MapGlassSprout,16):
                b.RoomHardware(s.Design);b.LeafRuns(mask,16,16,9,4,2.5f);break;
            default:return null;
        }
        return b.SkinMeasuredFurniture(s.Width,s.Height,Shell(s.Design).Depth,mask,stencil:s.Design==Design.PottedBroadleaf && art!=null);
    }
}
