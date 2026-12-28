using System.Numerics;

namespace StardewPBR;

internal static class TownDetails
{
    internal static bool Model(Design d)=>d is >=Design.TownPlanter and <=Design.TownParcelBin or >=Design.TownMail and <=Design.TownPicnicPot;
    internal static Design ReviewKey(Design d)=>d switch
    {
        Design.TownPanel or Design.TownLeft or Design.TownRight or Design.TownShort or Design.TownEnd=>Design.MapTownFence,
        Design.TownPost=>Design.TownRail,
        Design.TownPicnicPot=>Design.TownPicnic,
        _=>d
    };
    internal static bool Return(Design d)=>d is Design.TownLeft or Design.TownRight or Design.TownPost;
    internal static int Rise(Design d,int h)=>Math.Min(h-2,d==Design.TownPost?19:26);
    internal static bool BridgeTile(int x,int y,int index)=>(uint)x<8 && (uint)y<2 &&
        index==972+x+(x>=3?2:0)+32*y;
    // Spring outdoor tile 304 has solid turf between the blades.
    internal static bool Blade(int x,int y)=>y>=2 && y<=13 && x>=2 && x<=13 &&
        (Math.Abs(x-8)<=1 && y>=7 || y>=5 && Math.Abs(x-8)<=8-y/3 && Math.Abs(x-8) >= (11-y)/2);
    // Trace green ink in the two Community Center flower boxes over
    // the recessed masonry. One skin for picking, orbit and shadow rays.
    internal static Structure HallLeaves(Structure hall,Func<int,int,uint> pixel)
    {
        var faces=new List<Facet>(hall.WorldFaces);
        foreach(int l in new[]{12,129})
        for(int y=133;y<151;y++)
        for(int x=l;x<l+51;x++)
        {
            uint c=pixel(x,y);
            int g=(int)(c>>8&255);
            if((c>>24)<128 || g<=(c&255)+10 || g<=(c>>16&255)+3)continue;
            Vector3 P(int u,int v,float d)=>new(u,-d,160-v-d);
            var a=P(x,y,2);var b=P(x+1,y,2);var e=P(x+1,y+1,2);var f=P(x,y+1,2);
            SpriteProfiles.Quad(faces,a,b,e,f);
            var offset=new Vector3(0,-2,-2);
            SpriteProfiles.Quad(faces,f+offset,e+offset,b+offset,a+offset);
            SpriteProfiles.Quad(faces,a,a+offset,b+offset,b);
            SpriteProfiles.Quad(faces,e,e+offset,f+offset,f);
            SpriteProfiles.Quad(faces,b,b+offset,e+offset,e);
            SpriteProfiles.Quad(faces,f,f+offset,a+offset,a);
        }
        return new Structure(faces.ToArray(),hall.Width,hall.Height,hall.RearDepth,true,separateShadowParts:true);
    }
    internal static bool MarketInk(int u,int v)
    {
        // Concrete flanks outside the two round columns stay at grade.
        int x=u%512,row=v-57*16;
        return row<7 || x>=16 && x<176 || row>=68 ||
            x<16 && x>=3 && x<13 || x>=179 && x<189;
    }
    internal static bool JoinBoard(int u,int v)=>v/16==60 && u/16 is 7 or 8 && v%16>=8;
}

internal sealed partial class Builder
{
    void TownRod(Vector3 a,Vector3 b,float r,float tip)
    {
        var axis=Vector3.Normalize(b-a);
        var across=Vector3.Normalize(Vector3.Cross(axis,Math.Abs(axis.Z)>.9f?Vector3.UnitY:Vector3.UnitZ));
        var up=Vector3.Cross(axis,across);
        Vector3 Rim(int i)=>across*MathF.Cos(i*MathF.PI/6)+up*MathF.Sin(i*MathF.PI/6);
        for(int i=0;i<12;i++)
        {
            var c=Rim(i);var d=Rim(i+1);
            Quad(a+c*r,a+d*r,b+d*tip,b+c*tip,c+d);
            Tri(a,a+c*r,a+d*r,-axis);Tri(b,b+c*tip,b+d*tip,axis);
        }
    }

    void TownPickets(int left=0,int right=16,bool rails=true)
    {
        // Two eight-pixel slats share the rails. Leave the gaps open.
        for(int x=0;x<16;x+=8)
        {
            if(x+4<left || x+4>=right)continue;
            Roof(1,3,0,(x+1,26),(x+3,28),(x+5,28),(x+7,26));
        }
        if(rails)
        {
            Box(left,right,0,4,4,7);
            Box(left,right,0,4,18,21);
        }
        if(left>0)Box(5,9,0,4,0,28);
        if(right<16)Box(8,12,0,4,0,28);
    }

    void StreetFurniture(Design d,int h)
    {
        switch(d)
        {
            case Design.TownMail:
                Turn(8,4,2,2,12,(0,1),(19,1));
                Box(2,14,0,8,18,23);Roof(0,8,22,(2,22),(4,24),(12,24),(14,22));break;
            case Design.TownMarker:
                Roof(1,6,0,(2,8),(3,9),(13,9),(14,8));break;
            case Design.TownPots:
                foreach(var (x,r,y) in new[]{(13,11,9),(36,8,6)})
                {
                    Turn(x,y,r,r*.63f,14,(0,.65f),(12,1),(16,1));
                    for(int j=-1;j<=1;j++)
                    {
                        float top=(j==0?34:27)-(x==36?4:0);
                        TownRod(P(x,y,15),P(x+j*r*.7f,y,top),1.6f,1);
                        Turn(x+j*r*.7f,y,5,4,8,(top-4,.44f),(top,1),(top+3,.4f));
                    }
                }
                break;
            case Design.TownChair:
                Box(1,15,1,9,7,9);
                foreach(int x in new[]{1,12})foreach(int a in new[]{1,7})Box(x,x+2,a,a+2,0,8);
                Roof(8,10,9,(1,16),(4,20),(8,21),(12,20),(15,16));break;
            case Design.TownTable:
                Box(1,15,0,13,10,12);
                foreach(int x in new[]{1,13})foreach(int a in new[]{1,11})Box(x,x+2,a,a+2,0,10);
                Turn(8,6,4,3,12,(12,.8f),(16,1),(17,1));
                Turn(8,6,5,4,8,(17,.3f),(20,1),(22,.55f));break;
            case Design.TownPicnic:
                Box(0,32,6,21,10,12);
                foreach(int a in new[]{2,26})Box(0,32,a,a+7,5,7);
                foreach(int x in new[]{3,26})
                {
                    Box(x,x+3,2,34,3,5);
                    foreach(int a in new[]{4,28})Box(x,x+3,a,a+3,0,5);
                    foreach(int a in new[]{8,18})Box(x,x+3,a,a+3,4,10);
                }
                break;
            case Design.TownPicnicPot:
                Turn(8,7,7,5,16,(12,.66f),(18,1),(20,1));break;
            case Design.TownCoping:
                // Single course of dressed blocks, front right corner turns inward.
                Box(0,41,0,12,0,4);Box(41,45,4,12,0,4);Box(45,48,8,12,0,4);break;
            case Design.TownSpade:
                Roof(0,4,0,(2,5),(4,9),(12,9),(14,5));
                Turn(8,2.5f,1.2f,1.2f,12,(6,1),(37,1),(39,2),(41,1));break;
            case Design.TownBoard: Box(0,16,0,6,0,2);break;
            case Design.TownDesk:
                Box(0,23,2,22,0,11);Box(22,35,5,20,0,11);
                Box(2,26,13,24,11,23);Box(2,28,23,28,0,30);
                Box(36,52,2,22,0,11);Box(51,63,2,22,0,12);Box(52,62,17,23,12,24);
                Turn(56,12,6,5,10,(12,.7f),(19,1));
                Turn(56,12,6,5,8,(19,.3f),(24,1),(28,.5f));break;
            case Design.TownBarrel:
                Turn(8,6,8,6,16,(0,.82f),(9,1),(18,.85f),(20,.94f),(22,.9f));break;
            case Design.TownChest:
                Box(0,16,0,11,0,11);Box(0,16,0,11,11,14);Box(6,10,0,2,9,13);break;
            case Design.TownCart:
                Box(2,14,2,16,3,6);Box(0,16,1,3,5,13);Box(0,16,14,16,5,13);
                foreach(int x in new[]{0,14})
                {
                    Box(x,x+2,2,15,5,13);
                    foreach(int a in new[]{4,12})
                        TownRod(P(x,a,3),P(x+2,a,3),3,3);
                }
                break;
            case Design.TownTuft:
                foreach(int x in new[]{3,5,8,11,13})
                    TownRod(P(8,4,1),P(x,4,10-Math.Abs(x-8)),1,.35f);
                break;
            case Design.TownBird:
                // Painted rocker and spring, clear of the end of the slide.
                Turn(13,4,2,2,10,(0,1),(9,1));
                Turn(11,4,10,4,12,(8,.55f),(12,1),(15,.62f));
                Turn(6,4,4,3,10,(13,.4f),(19,.9f),(22,.65f));
                foreach(int x in new[]{17,22,27})
                    TownRod(P(12,4,13),P(x,4,19-(x-17)*.4f),2,1);
                break;
            case Design.TownRound:
                TownRod(P(4,10,2.5f),P(12,3,2.5f),2.5f,2.5f);
                Turn(5,9,4,3,8,(0,.8f),(3,1),(4,.7f));break;
            case Design.TownPlanter:
                // The east end steps back one tile. Depth + height = 48.
                Box(0,48,4,35,0,11);
                Box(48,64,20,35,0,11);
                Box(0,48,3,5,0,13);Box(48,64,19,21,0,13);
                Box(0,64,33,35,0,13);
                Box(0,2,4,35,0,13);Box(46,48,4,20,0,13);Box(62,64,20,35,0,13);
                break;
            case Design.TownBench:
                Box(1,31,3,12,7,10);
                Box(1,31,12,14,11,12);
                Box(1,31,12,14,17,18);
                for(int x=2;x<31;x+=3)Box(x,x+1,12,14,12,17);
                foreach(int x in new[]{1,28})
                {
                    Box(x,x+3,3,14,0,10);
                    Box(x,x+2,11,14,10,18);
                    Box(x,x+2,3,5,10,14);
                    Box(x,x+2,3,13,14,15);
                }
                break;
            case Design.TownRightBench:
            case Design.TownSideBench:
                int edge=d==Design.TownRightBench?11:3;
                int hand=d==Design.TownRightBench?2:12;
                Box(2,14,2,29,9,12);Box(edge,edge+2,2,29,9,18);
                foreach(int a in new[]{2,25})
                {
                    Box(2,14,a,a+3,0,11);
                    Box(hand,hand+2,a,a+2,12,17);
                    Box(2,14,a,a+2,16,18);
                }
                break;
            case Design.TownSewer:
                Box(1,31,0,31,0,1);break;
            case Design.TownGrave:
                Roof(1,6,0,(2,21),(2.5f,23),(4,24.5f),(6,25),(10,25),(12,24.5f),(13.5f,23),(14,21));break;
            case Design.TownGraveSide:
                int start=faces.Count;
                Across(6,10,0,(0,17),(1,20),(3,22),(7,22),(9,20),(10,17));
                // The long axis recedes slightly rightwards.
                for(int j=start;j<faces.Count;j++)
                {
                    var f=faces[j];
                    Vector3 Lean(Vector3 q)=>q with {X=q.X-(q.Y+5)*.27f};
                    var a=Lean(f.A);var b=Lean(f.B);var c=Lean(f.C);
                    faces[j]=f with {A=a,B=b,C=c,Out=f.Out with {Y=f.Out.Y+.27f*f.Out.X}};
                }
                break;
            case Design.TownKennel:
                Box(2,14,0,14,0,2);Box(2,14,11,14,2,10);
                Box(2,4,0,11,2,10);Box(12,14,0,11,2,10);
                Box(1,15,0,14,10,12);break;
            case Design.TownTire:
                // A horizontal tire has an actual hole, including in shadow.
                for(int i=0;i<20;i++)
                {
                    Vector3 Rim(int j,float radius,float z)=>P(8+radius*MathF.Cos(j*MathF.PI/10),
                        6+.75f*radius*MathF.Sin(j*MathF.PI/10),z);
                    Vector3 a=Rim(i,8,0),b=Rim(i+1,8,0),c=Rim(i+1,3,0),e=Rim(i,3,0);
                    var up=Vector3.UnitZ*4;
                    Quad(a,b,b+up,a+up,a-e);Quad(c,e,e+up,c+up,e-a);
                    Quad(a+up,b+up,c+up,e+up,up);Quad(a,b,c,e,-up);
                }
                break;
            case Design.TownPickup: TownTruck(false);break;
            case Design.TownPot:
                Turn(8,6,7,5,12,(0,.65f),(8,1),(10,1));
                Turn(8,6,4,3,8,(10,.25f),(16,.8f),(21,.5f),(23,.9f));
                Turn(8,6,4,3,8,(21,.7f),(24,1),(26,.4f));break;
            case Design.TownBridge:
                // Two spans with separate feet. The middle of each arch
                // stays open below the fascia instead of sealing the river.
                Box(0,128,0,13,15,19);
                foreach(int x in new[]{0,64})
                {
                    // Native arch has a narrow spring at the pier and a long flat crown.
                    for(int u=0;u<64;u++)
                    {
                        int t=Math.Min(u,63-u);
                        float bottom=t<4?0:12.5f*MathF.Sqrt(1-MathF.Pow(Math.Max(0,19-t)/16f,2));
                        float cut=x+u<8?8-u:x+u>=120?u-55:0;
                        Box(x+u,x+u+1,cut,13,bottom,15);
                    }
                }
                break;
            case Design.TownStump:
                Turn(8,6,4.6f,4,12,(0,1),(4,.72f),(12,.72f),(14,.65f));
                foreach(int x in new[]{1,4,12,15})
                    TownRod(P(8,6,4),P(x,x is 1 or 15?5:1,1),2.1f,.92f);
                break;
            case Design.TownBoiler:
                Turn(80,11,15,10,20,(0,.8f),(5,1),(29,1),(32,.92f),(34,.7f));
                Turn(80,11,15.5f,10,20,(24,1),(26,1));
                // Horizontal round flue from the shop to the boiler.
                for(int i=0;i<16;i++)
                {
                    Vector3 Tube(int j,float radius)=>P(0,8+radius*MathF.Cos(j*MathF.PI/8),
                        31+radius*MathF.Sin(j*MathF.PI/8));
                    var normal=Tube(i,1)-Tube(i,0);
                    var a=Tube(i,5);var b=Tube(i+1,5);
                    var end=Vector3.UnitX*70;
                    Quad(a,b,b+end,a+end,normal);
                    foreach(int x in new[]{0,16,32,48,64})
                    {
                        var offset=Vector3.UnitX*x;
                        var c=Tube(i,6)+offset;var e=Tube(i+1,6)+offset;
                        Quad(c,e,e+Vector3.UnitX*2,c+Vector3.UnitX*2,normal);
                        Quad(c,e,b+offset,a+offset,-Vector3.UnitX);
                        offset+=Vector3.UnitX*2;
                        Quad(c+Vector3.UnitX*2,e+Vector3.UnitX*2,b+offset,a+offset,Vector3.UnitX);
                    }
                }
                Turn(69,9,5,4,14,(23,1),(31,1),(35,.85f));
                break;
            case Design.TownParcel: Box(0,16,0,10,0,6);break;
            case Design.TownPair:
                Box(0,16,0,12,0,10);Box(0,16,0,12,10,20);break;
            case Design.TownParcelBin: Box(1,15,0,10,0,14);break;
            case Design.TownJoin:
                Box(2,30,1,4,5,20);
                foreach(int x in new[]{2,28})Box(x,x+2,2,4,0,7);break;
            case Design.TownBillboard:
                Box(0,48,1,5,15,59);Box(38,42,1,5,0,17);break;
            case Design.TownPebble:
                Turn(8,5,6,4.8f,9,(0,1),(1,.83f),(2,.4f));break;
            case Design.TownBloom:
                foreach(int x in new[]{4,9,12})
                    Turn(x,4,3,3,6,(0,.25f),(4,.45f),(7,1),(9,.3f));break;
            case Design.TownTimber:
                // Open timber walls around native sand, no central fill.
                Box(0,64,0,3,0,10);Box(0,64,51,54,0,10);
                Box(0,5,3,51,0,10);Box(59,64,3,51,0,10);break;
            case Design.TownTimberPost: Turn(8,6,7,5,12,(0,1),(7,1),(8,.9f));break;
            case Design.TownTimberBox:
                Box(2,46,0,18,0,10);Box(6,42,1,17,10,15);break;
            case Design.TownRail:
                Turn(7,3.5f,4,3.5f,14,(0,1),(21,1),(22,.8f));
                Box(0,16,1,3,7,11);Box(0,16,1,3,16,20);break;
            case Design.TownPost:
                // The atlas shows the rails edge-on. Both rails continue
                // past each repeated post, with light between them.
                int rise=TownDetails.Rise(d,h);
                float length=h-rise;
                Box(6,10,0,14,4,7);Box(6,10,0,14,12,15);
                int count=Math.Max(1,(int)MathF.Round(length/16));
                for(int j=0;j<=count;j++)
                {
                    float half=Math.Min(6,4*14/length),center=half+(14-2*half)*j/count;
                    Turn(8,center,4,half,14,(0,1),(rise-1,1),(rise,.8f));
                }
                break;
            case Design.TownLeft:
                Box(5,9,0,14,0,TownDetails.Rise(d,h));
                Box(3,11,0,3,0,TownDetails.Rise(d,h));break;
            case Design.TownRight:
                Box(8,12,0,14,0,TownDetails.Rise(d,h));
                Box(4,12,Math.Max(0,14-14f*8/Math.Max(1,h-26)),14,0,TownDetails.Rise(d,h));break;
            case Design.TownEnd: TownPickets(0,12);break;
            case Design.TownPanel: TownPickets(rails:false);break;
            case Design.TownShort: TownPickets(5);break;
        }
    }

    // The mirror tips, cab, windscreen, flat hood, bed and four wheels
    // are measured separately in the 64-pixel-wide vehicle stamps.
    void TownTruck(bool delivery)
    {
        int rear=delivery?89:84;
        Box(8,56,5,rear,6,14);
        Box(7,57,6,23,12,20);
        Box(16,48,4,25,18,21);
        Across(9,55,14,(21,21),(29,30),(38,30),(44,24));
        Box(4,60,25,38,12,20);
        foreach(int x in new[]{1,54})
        {
            Box(x,x+9,21,25,20,25);
            Box(x+3,x+6,25,32,18,21);
        }
        if(delivery)
        {
            Box(7,57,32,89,15,39);
            Box(6,58,32,34,37,39);
        }
        else
        {
            Box(9,55,45,83,14,18);
            Box(8,11,45,84,15,28);Box(53,56,45,84,15,28);
            Box(10,54,81,84,15,28);
        }
        Box(10,54,1,6,5,10);
        foreach(float x in new[]{7f,57f})
        foreach(float y in new[]{21f,71f})
            Turn(x,y,5,6,12,(0,.54f),(2,.89f),(6,1),(10,.84f),(12,.47f));
    }
}
