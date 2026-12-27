using System.Numerics;

namespace StardewPBR;

internal static class HutchHardware
{
    internal static bool Model(Design d)=>d is Design.MapHutchBowl or Design.MapHutchTap
        or Design.MapHutchLamp or Design.MapHutchBars;

    // Positions are in the fixture's own front-relative coordinates.
    internal static IEnumerable<FixtureEmitter> Lamps(Design d)
    {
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
                Box(9,21,6,10,31,33);
                break;
        }
    }

    void ClayPot(float x)=>TurnRings(x,6,7.5f,5.9f,24,true,
        (0,.58f),(7,.91f),(7,1),(9,1),(9,.77f),(2,.44f));

    // Each contiguous run of painted leaves is extruded around the stem.
    // A unit of depth trades one unit of height, keeping the exact native
    // silhouette, including holes and single-pixel branch tips, in projection.
    void LeafRuns(byte[] mask,int width,int height,int rows,float depth,float thickness)
    {
        for(int y=0;y<rows;y++)
        for(int x=0;x<width;)
        {
            if(mask[y*width+x]==0){x++;continue;}
            int end=x+1;
            while(end<width && mask[y*width+end]!=0)end++;
            // Even the thinnest stem must cross an overhead sample center.
            float half=Math.Clamp((end-x)*.38f,.625f,thickness);
            float near=depth-half,far=Math.Min(height-y-1,depth+half);
            if(far>near)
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

    internal static Structure? FitLeafRuns(Sprite s,byte[] mask)
    {
        if(s.Width!=16)return null;
        var b=new Builder();
        switch(s.Design,s.Height)
        {
            case (Design.PottedFlowerSprigs,32):
                b.RoundPot(4.2f,4.1f,3.95f,7.15f);
                b.LeafRuns(mask,16,32,22,4.2f,2.8f);break;
            case (Design.PottedRosette,32):
                b.RoundPot(5,6.4f,4.85f,4.65f);
                b.LeafRuns(mask,16,32,24,5,3.6f);break;
            case (Design.MapGlassPalm,48):
                b.RoomHardware(s.Design);b.LeafRuns(mask,16,48,20,7,4);break;
            case (Design.MapGlassFlower,32):
                b.RoomHardware(s.Design);b.LeafRuns(mask,16,32,22,7,3);break;
            case (Design.MapGlassSprout,16):
                b.RoomHardware(s.Design);b.LeafRuns(mask,16,16,9,4,2.5f);break;
            default:return null;
        }
        return b.SkinMeasuredFurniture(s.Width,s.Height,Shell(s.Design).Depth,mask);
    }
}
