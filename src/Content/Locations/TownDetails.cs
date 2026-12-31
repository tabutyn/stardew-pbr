using System.Numerics;

namespace StardewPBR;

internal static class TownDetails
{
    internal static bool Model(Design d)=>d is >=Design.TownPlanter and <=Design.TownParcelBin or
        >=Design.TownMail and <=Design.TownPicnicPot or >=Design.TownTrough and <=Design.TownFeedBowl or
        Design.TownDogSign or Design.TownYardPot or Design.TownParcelTier or Design.TownWinterDisplay;
    internal static Design ReviewKey(Design d)=>d switch
    {
        Design.TownPanel or Design.TownLeft or Design.TownRight or Design.TownShort or Design.TownEnd=>Design.MapTownFence,
        Design.TownRailStart or Design.TownRailEnd or Design.TownRailFoot or Design.TownPost=>Design.TownRail,
        Design.TownPicnicPot=>Design.TownPicnic,
        Design.TownFlowerCluster=>Design.MapMayorHouse,
        Design.TownHallSteps=>Design.MapCommunityHall,
        Design.TownBridgeRail=>Design.TownBridge,
        Design.TownBrokenFence=>Design.MapTownFence,
        Design.TownClayPot=>Design.TownPot,
        Design.TownFeedBowl=>Design.TownKennel,
        Design.TownParcelTier=>Design.TownPair,
        Design.TownWinterDisplay=>Design.TownPots,
        _=>d
    };
    internal static bool WinterDisplaySheet(string sheet)=>
        sheet.Replace((char)92,'/').Equals("Maps/winter_town",StringComparison.OrdinalIgnoreCase);

    internal static bool WinterDisplayTile(int x,int y,int tile)=>(uint)x<3 && (uint)y<5 &&
        (y!=0 || x!=0) && tile==887+x+32*y;

    internal static bool WinterDisplay(int left,int top,Func<int,int,int,bool> has)
    {
        for(int row=0;row<5;row++)
        for(int column=row==0?1:0;column<3;column++)
            if(!has(left+column,top+row,887+column+32*row))return false;
        return true;
    }

    internal static bool Return(Design d)=>d is Design.TownLeft or Design.TownRight or Design.TownPost;
    internal static int Rise(Design d,int h)=>Math.Min(h-2,d==Design.TownPost?19:26);
    internal static bool BridgeTile(int x,int y,int index)=>(uint)x<8 && (uint)y<2 &&
        index==972+x+(x>=3?2:0)+32*y;
    internal static bool BridgeRailTile(int x,int index)=>(uint)x<8 && index==940+x+(x>=3?2:0);

    // The two mitred end cells mix actual stone, adjacent sand, and
    // seasonal ground snow. Only the masonry connects the bridge rails.
    internal static bool BridgeRailStone(uint color)=>(color&0xffffff) is
        0x6c8eab or 0x444b5c or 0x5e6680 or 0x34454c or 0x72bde1 or 0x5e7ab4 or 0x7169a5 or
        0x6a7fa3 or 0x413b53 or 0x5c5778 or 0x303442 or 0x71afda or 0x5c6bac or 0x6f5a9d or
        0xb9ccdc or 0x595d66 or 0x858997 or 0x434d50 or 0xeaffff or 0xa4b3d3 or 0xa09cbd;

    // The outer arch feet include painted soil and the shadow under
    // the arch. The soil belongs to the abutment, not the raised stones.
    internal static bool ArchStone(int u,int v,uint color)
    {
        if(color>>24<128)return false;
        if(v/16!=31 || u/16 is not (12 or 21))return true;
        return BridgeRailStone(color) || (color&0xffffff) is 0x636a57 or 0x6a9985 or
            0x688a7d or 0x605a4e or 0xb2ccc1 or 0x7f8378;
    }

    internal static bool BridgeCoping(uint color)=>(color&0xffffff) is 0x72bde1 or 0x71afda or 0xeaffff;

    internal static bool BridgeDeckTile(int x,int y,Func<int,int,int> floor,Func<int,int,int> wall,Func<int,int,int> front)
    {
        int paving=floor(x,y);
        // The north/south bridge uses dry Back tiles for both the
        // paving and the parapets. Its cap, sill and two rail ends
        // distinguish it from paths made of the same Town cobbles.
        if(paving is 905 or 970 or 909)
        for(int west=x-4;west<=x;west++)
        {
            int dx=x-west;
            if(floor(west,y)!=905 || floor(west+4,y)!=905)continue;
            for(int north=y-4;north<=y;north++)
            {
                if(paving!=(dx==0 || dx==4?905:y==north?970:909))continue;
                if(front(west,north+4)!=905 || front(west+4,north+4)!=906)continue;
                bool span=true;
                for(int i=1;i<=3;i++)
                    span &= floor(west+i,north)==970 && floor(west+i,north+4)==909 && floor(west+i,north+5)==969;
                if(span && wall(west,north)==905 && wall(west,north+3)==905)return true;
            }
        }
        if(paving is not (909 or 1007 or 1008))return false;
        for(int row=y-2;row<y;row++)
        {
            int rail=wall(x,row);
            int column=rail-(rail>=945?942:940);
            if(!BridgeRailTile(column,rail))continue;
            if(paving!=(column==0?1007:column==7?1008:909))continue;
            if(BridgeTile(column,0,front(x,row+2)) && BridgeTile(column,1,wall(x,row+3)))return true;
        }
        return false;
    }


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
    internal static bool JoinBoard(int u,int v)
    {
        int x=u-7*16,y=v%16;
        if(v/16!=60 || (uint)x>=32)return false;
        // The top board curves back by two pixels at each end. The
        // blue pixels outside that wooden edge belong to the store.
        return y switch
        {
            8=>x is >=5 and <30,
            9=>x is >=4 and <31,
            >=10=>x>=3,
            _=>false
        };
    }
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

    void TownChute()
    {
        // 1132..1264. Deck begins at row 18 and meets the face
        // at 33. The back rail stands on the rear deck edge.
        Box(1,31,3,6,0,44);
        Box(1,32,3,18,42,44);
        foreach(int x in new[]{2,29})Box(x,x+2,16,18,0,44);
        foreach(int x in new[]{1,5,24,29})Box(x,x+2,16,18,44,55);
        Box(1,31,16,18,53,55);
        Turn(14,16,6,1.5f,16,(47,.5f),(54,1),(60,.44f),(62,.08f));
        // Two concentric open half-pipes with the near and far lips
        // on the same incline. The last eight source pixels level off.
        Vector3 Point(int i,int section,float radius)
        {
            float theta=i*MathF.PI/16;
            return P(section==0?30:section==1?72:80,10+radius*MathF.Cos(theta),
                (section==0?49:7)-radius*MathF.Sin(theta));
        }
        for(int j=0;j<2;j++)
        for(int i=0;i<16;i++)
        {
            Vector3 Rim(int k,int end,float r)=>Point(i+k,j+end,r);
            var a=Rim(0,0,6);var b=Rim(1,0,6);var c=Rim(1,1,6);var e=Rim(0,1,6);
            var u=Rim(0,0,7);var v=Rim(1,0,7);var w=Rim(1,1,7);var t=Rim(0,1,7);
            var inward=(a-u)+(b-v);
            Quad(a,b,c,e,inward);Quad(u,v,w,t,-inward);
            if(j==0)Quad(a,b,v,u,-Vector3.UnitX);
            if(j==1)Quad(c,e,t,w,Vector3.UnitX);
            if(i==0)Quad(a,e,t,u,Vector3.UnitZ);
            if(i==15)Quad(b,c,w,v,Vector3.UnitZ);
        }
        foreach(int x in new[]{33,46,60})Box(x,x+3,8,11,0,76-x);
    }

    void TownPickets(int left=0,int right=16,bool rails=true)
    {
        // Two eight-pixel slats share the rails. Leave the gaps open.
        for(int x=0;x<16;x+=8)
        {
            if(x+4<left || x+4>=right)continue;
            Roof(1,4,0,(x+.65f,25),(x+2.6f,27),(x+5.4f,27),(x+7.35f,25));
        }
        if(rails)
        {
            Box(left,right,0,4,4,7);
            Box(left,right,0,4,19,22);
        }
        if(left>0)Box(5,9,0,4,0,28);
        if(right<16)Box(8,12,0,4,0,28);
    }

    int streetWidth;
    void StreetFurniture(Design d,int h)
    {
        switch(d)
        {
            case Design.TownMail:
                Turn(8,4,2,2,12,(0,1),(19,1));
                Box(2,14,0,8,18,23);Roof(0,8,22,(2,22),(4,24),(12,24),(14,22));break;
            case Design.TownMarker:
                Roof(1,6,0,(2,8),(3,9),(13,9),(14,8));break;
            case Design.TownPots: TownSpringPots();break;
            case Design.TownTrough:
            case Design.TownPlantedBox:
                OpenTray(TrayRing(1.7f,14.3f,4.1f,9.4f,.76f,0),
                    TrayRing(.15f,15.85f,1.65f,9.7f,.82f,6.1f),
                    TrayRing(1.35f,14.65f,2.6f,8.5f,.65f,6.1f),
                    TrayRing(2.1f,13.9f,3.25f,8,1.05f,3.55f),
                    TrayRing(.1f,15.9f,2.75f,9.55f,.82f,2.95f));
                break;
            case Design.TownSeed:
                Turn(6.5f,4.42f,2.55f,1.88f,16,(0,.44f),(1.55f,.91f),(2.65f,1),(3.75f,.74f),(4.2f,.33f));
                break;
            case Design.TownCap:
                // The stem starts at row 13. The broad crown is
                // separate and rises to the small pair at row 1.
                Turn(8,3.73f,2.95f,1.76f,16,(0,.93f),(1.55f,1),(3.25f,.69f),(4.65f,.64f),(6,.66f));
                Turn(8,3.85f,5.13f,2.52f,20,(4.95f,.64f),(5.9f,.97f),(6.8f,1),
                    (7.2f,.95f),(8.25f,.69f),(9.1f,.51f),(10.1f,.34f),(10.65f,.22f));
                break;
            case Design.TownLeaves:
            case Design.TownFlowerCluster:
                int z=d==Design.TownFlowerCluster?7:0;
                // Blades and flowers are cut out from the captured tile below.
                Turn(8,z==7?12:6,1.4f,1,8,(z,1),(z+6,.5f));break;
            case Design.TownHallSteps:
                // 1573/1574. The native top landing and nosing run
                // across two tiles. The lower tread opens at the plaza.
                Box(0,32,.4f,11,0,2.05f);
                Box(0,32,5.1f,11,2.05f,5);
                break;
            case Design.TownParapet:
                Box(0,16,0,72,0,8);break;
            case Design.TownChair: PatioChair();break;
            case Design.TownTable: PatioTable();break;
            case Design.TownPicnic:
                PicnicTable();
                break;
            case Design.TownPicnicPot:
                // The pot and the table use the same world base row.
                // The orange lip surrounds a recessed interior.
                TurnRings(8.3f,11.95f,7.65f,4.38f,24,true,
                    (8.75f,.81f),(9.8f,.85f),(12.4f,.95f),(14.6f,1),
                    (15.07f,.97f),(15.07f,.78f),(12.05f,.68f));
                break;
            case Design.TownCoping:
                // Measured width of the 972/980/981 return without a seasonal stencil.
                Roof(0,8,0,(4,1.5f),(9,3.25f),(39,3.25f),(45,1.5f));
                break;
            case Design.TownSpade:
                TownSpade();
                TownLooseBoard(true);
                break;
            case Design.TownBoard: TownLooseBoard(false);break;
            case Design.TownDesk: VendorDisplay();break;
            case Design.TownBarrel: ForgeBarrel();break;
            case Design.TownChest: SupplyCrate();break;
            case Design.TownCart: ForgeCart();break;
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
            case Design.TownBench: ParkBench(Math.Max(32,streetWidth));break;
            case Design.TownRightBench:
            case Design.TownSideBench:
                SideParkBench(d==Design.TownRightBench);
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
                // The roof occupies the top 12 painted rows. The
                // charcoal rows below belong to an open interior.
                Box(.15f,15.85f,1.4f,12.9f,12.4f,14.5f);
                Box(.15f,2.75f,1,12.9f,0,12.4f);
                Box(13.25f,15.85f,1,12.9f,0,12.4f);
                Box(2.75f,13.25f,11,12.9f,0,12.4f);
                Box(2.6f,13.4f,1.0f,11.5f,0,1.15f);
                Box(.4f,3,.3f,3.8f,0,1.1f);Box(13,15.65f,.3f,3.8f,0,1.1f);
                break;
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
            case Design.TownWinterDisplay: WinterTree();break;
            case Design.TownPot:
                TurnRings(8,4.65f,7.98f,4,24,true,(0,.82f),(1.25f,.83f),
                    (4,.94f),(5.85f,.96f),(6.6f,1),(6.8f,.94f),(6.8f,.76f),(5.55f,.72f));
                break;
            case Design.TownBridge:
                // Bottom rows 1004..1013: the two 36px openings are
                // centered on 32 and 96 with wide, nearly level crowns.
                for(int i=0;i<128;i++)
                {
                    int p=i%64,t=Math.Min(p,63-p),margin=Math.Min(i,127-i);
                    float gap=t switch {<13=>0,13=>3,14=>5,15=>6,16=>7,<20=>8,_=>9};
                    float corner=Math.Clamp(10-margin,0,7);
                    if(margin<4)continue;
                    // Receding chamfer at either end of the masonry.
                    Box(i,i+1,corner*.45f,12,gap,17);
                    Box(i,i+1,corner*.45f,8,17,20-corner*.2f);
                }
                break;
            case Design.TownBridgeRail:
                Box(0,128,0,7.5f,0,8.6f);
                Box(.6f,127.4f,.15f,7.9f,8.6f,9.15f);
                break;
            case Design.TownBrokenFence:
                Box(3.1f,8.85f,4,9,0,25.6f);
                Box(1,23.5f,4,9,17.2f,23);
                TownRod(P(23.5f,6.9f,18.5f),P(42.7f,5.55f,2),2.25f,1.8f);
                break;
            case Design.TownDogSign:
                Box(.65f,15.35f,.3f,1.8f,9.2f,21.1f);
                break;
            case Design.TownYardPot:
                TurnRings(8,4.2f,4.1f,3.7f,20,true,(0,.64f),(2.15f,.77f),
                    (4.9f,1),(5.25f,.8f),(3.15f,.68f));
                break;
            case Design.TownClayPot:
                TurnRings(8,5.55f,7.1f,4.3f,24,true,(0,.62f),(2.2f,.7f),
                    (5.55f,.93f),(6.75f,1),(7.85f,.92f),(7.85f,.74f),(3,.62f));
                break;
            case Design.TownFeedBowl:
                Turn(8,3.8f,6,3.25f,20,(0,.72f),(1.3f,.98f),
                    (2.9f,1),(3.15f,.93f),(3.15f,.74f),(1.65f,.66f));
                break;
            case Design.TownStump:
                CutTownStump(new[]{32,32,32,31,30,30,31,32,32,32,31,30,29,32,32,32});
                break;
            case Design.TownBoiler: TownForge(streetWidth is 80 or 96?streetWidth:96);break;
            case Design.TownParcel: Box(0,16,0,11,0,5);break;
            case Design.TownParcelTier:
                Box(.45f,15.55f,.2f,12,0,5.75f);
                Box(.32f,15.68f,10.8f,27,0,8.5f);
                Box(.55f,15.45f,25.5f,37,0,10.5f);
                break;
            case Design.TownPair:
                Box(0,16,1,21,0,6);
                Box(7,9,1,21,6,6.3f);break;
            case Design.TownParcelBin:
                OpenTray(TrayRing(2.5f,12.5f,1.1f,7.4f,.68f,0),
                    TrayRing(1.15f,13.85f,1.65f,8.95f,1.25f,9.05f),
                    TrayRing(2.4f,12.6f,2.75f,7.8f,.55f,9.05f),
                    TrayRing(3.2f,11.8f,2.95f,7.3f,.45f,2.1f),
                    TrayRing(1.14f,13.86f,.92f,8.75f,.85f,3.2f));
                break;
            case Design.TownJoin:
                Box(2,30,1,4,5,20);
                foreach(int x in new[]{2,28})Box(x,x+2,2,4,0,7);break;
            case Design.TownBillboard:
                Box(0,64,4,7,28,73);
                Box(0,64,3,7,73,73.5f);
                foreach(int x in new[]{7,55})
                {
                    Box(x-6,x+7,0,10,0,3);
                    Box(x-2,x+3,3,8,2,30);
                }
                break;
            case Design.TownPebble:
                // Generic previews have no atlas. Use the spring stone
                // boundaries until the live seasonal stencil is available.
                ShapedTownPebble(new (int,int)[]{(16,0),(16,0),(16,0),(6,8),(5,9),(4,10),
                    (4,11),(3,10),(2,11),(2,12),(3,9),(3,10),(4,9),(5,8),(16,0),(16,0)});
                break;
            case Design.TownBloom:
                TownRod(P(8,4,0),P(8,4,7),.8f,.55f);break;
            case Design.TownTimber: TownTimberEnclosure();break;
            case Design.TownTimberPost: TimberPost(8.5f);break;
            case Design.TownTimberBox: TimberTrough();break;
            case Design.TownRailStart:
            case Design.TownRailEnd:
            case Design.TownRail:
            case Design.TownRailFoot:
                int pole=d switch {Design.TownRailStart=>4,Design.TownRailEnd=>12,_=>7};
                int lo=d==Design.TownRailStart?4:0,hi=d==Design.TownRailEnd?12:16;
                bool half=d==Design.TownRailFoot;
                Turn(pole,3.5f,4,3.5f,20,(0,.91f),(half?12:22,.95f),(half?14:24,1),(half?15:25,.8f));
                Box(lo,hi,2,5,7,10);
                if(!half)Box(lo,hi,2,5,15,18);
                break;
            case Design.TownPost:
                // Each 386 repeat carries a cap at local row 6.
                // Inverse Y-Z gives the actual axial spacing of 16.
                float length=h-TownDetails.Rise(d,h);
                float Depth(float value)=>value*14/length;
                Box(6,10,0,14,4,7);Box(6,10,0,14,12,15);
                for(float center=7;center<length;center+=16)
                {
                    float radius=Depth(Math.Min(3.5f,length-center));
                    Turn(8,Depth(center),4,radius,16,(0,.91f),(18,.93f),(19,1));
                }
                break;
            case Design.TownLeft:
                Box(5,9,0,14,0,TownDetails.Rise(d,h));break;
            case Design.TownRight:
                Box(8,12,0,14,0,TownDetails.Rise(d,h));break;
            case Design.TownEnd: TownPickets(0,12);break;
            case Design.TownPanel: TownPickets(rails:false);break;
            case Design.TownShort: TownPickets(5);break;
        }
    }

    void PicnicTable()
    {
        // End tiles and middle 1052 stamp. Rear seat is on 14–16,
        // the top follows boards 16–36, and the near one is on 39–43.
        Eaves(4.5f,23.25f,3.3f,(0,8),(1,8.75f),(47,8.75f),(48,8));
        Eaves(.35f,4.15f,1.6f,(0,4.8f),(1,5.5f),(47,5.5f),(48,4.8f));
        Eaves(26f,28.25f,1.35f,(2,5),(4,5.5f),(44,5.5f),(46,5));
        foreach(int x in new[]{3,42})
        {
            // Recessed crosspieces carry the seats. Both ends still let
            // light through under the table in the rotated view.
            Box(x,x+3,1.25f,28,2.5f,3.85f);
            Box(x,x+3,1,3.5f,.8f,4);
            Box(x,x+3,24,26.75f,0,3.85f);
            LeaningSupport(x,x+3,4.2f,8.1f,6.3f,2.3f);
            LeaningSupport(x,x+3,24,20.2f,6.3f,2.3f);
        }
    }

    void ParkBench(int width)
    {
        Box(3,width-3,1.25f,7.2f,5.2f,6.75f);
        Box(3,width-3,1.25f,2.5f,4.5f,5.4f);
        Box(2,width-2,8,10.5f,10.6f,11.5f);
        Box(2,width-2,7,8.6f,4.55f,5.6f);
        foreach(var (x,end) in new[]{(1,8),(width-8,width-1)})
        {
            Box(x,end,8,10,5.55f,10.6f);
            int leg=x==1?3:width-7;
            Box(leg,leg+3,1,2.75f,.6f,5.5f);
            Box(leg,leg+3,8,10.25f,0,5.6f);
            Box(x,x+3,1.25f,3.25f,4.8f,7.65f);
            Box(x,x+2,7.75f,10,7,10.6f);
            LeaningRail(x,x+4,1.5f,8,7.65f,8.25f,1.25f);
        }
        for(int x=8;x<width-8;x+=4)Box(x,x+2,8.2f,10,5.55f,10.6f);
    }

    void FitTownBench(int width,Func<int,int,bool> ink)
    {
        const int h=32;
        // The snow and caps change the upper edge by one texel. Each open
        // slat in the two end stamps and repeated spans stays open to rays.
        AppendPaintedVolume(width,h,(x,y)=>y<19 && ink(x,y),(x,y,_)=>
            (Math.Max(4.75f,h-y-8.6f),Math.Max(4.1f,h-y-10.8f)),compact:true);
        AppendPaintedVolume(width,h,(x,y)=>y is >=19 and <24 && ink(x,y),(x,y,_)=>
            (y==21?6.45f:6.75f,5.2f),compact:true);
        AppendPaintedVolume(width,h,(x,y)=>y is >=24 and <=26 && (y<26 || !ink(x,28)) && ink(x,y),(x,y,_)=>
            (5.2f,4.1f),compact:true);
        AppendPaintedVolume(width,h,(x,y)=>y>=26 && (y>26 || ink(x,28)) && ink(x,y),(x,y,_)=>
            (Math.Max(.4f,h-y-1.25f),Math.Max(0,h-y-2.7f)),compact:true);
        // The three outer columns turn forward at each end. Fold the
        // painted arm over the seat, then drop the front post onto it.
        // Clip each part to the end stamp so wider benches keep two arms.
        for(int end=0;end<2;end++)
        {
            int left=end==0?1:width-4;
            bool End(int x,int y)=>x>=left && x<left+3 && ink(x,y);
            AppendPaintedVolume(width,h,(x,y)=>y is >=12 and <22 && End(x,y),(x,y,_)=>
                (Math.Clamp(h-y-2,10,12),Math.Clamp(h-y-8,10,12)),compact:true);
            AppendPaintedVolume(width,h,(x,y)=>y is >=18 and <24 && End(x,y),(x,y,_)=>
                (Math.Clamp(h-y-2,6,11),Math.Clamp(h-y-3.8f,6,11)),compact:true);
        }
        // Feet beneath the rear of the seat align to the same source
        // columns as the front legs, while the ground in between is open.
        for(int x=0;x<width;x++)
            if(ink(x,28) && ink(x,22) && ink(x,23))Box(x,x+1,8.1f,9.25f,0,5.3f);
    }

    void SideParkBench(bool mirror)
    {
        int first=faces.Count;
        Box(4,14,1.75f,22,5.5f,7.5f);
        Box(2,5,1.75f,23.5f,14,15.5f);
        Box(2,5,1.75f,23.5f,8.75f,10.25f);
        for(float d=3;d<21;d+=4)Box(2.4f,4.5f,d,d+2,10.1f,14.1f);
        foreach(float d in new[]{.75f,20.25f})
        {
            Box(3,6,d,d+2.75f,.7f,6.4f);
            Box(12,15,d,d+2.75f,.7f,6.4f);
            Box(1.3f,4.65f,d,d+2.75f,6,15.5f);
            Box(12.4f,14.75f,d,d+2.75f,6,10.75f);
            Box(2,15,d,d+2,9.75f,11.15f);
        }
        if(!mirror)return;
        for(int i=first;i<faces.Count;i++)
        {
            var f=faces[i];
            static Vector3 Flip(Vector3 p)=>p with {X=16-p.X};
            faces[i]=f with {A=Flip(f.A),B=Flip(f.B),C=Flip(f.C),Out=f.Out with {X=-f.Out.X}};
        }
    }

    void FitTownSideBench(bool mirror,Func<int,int,bool> ink)
    {
        const int w=16,h=48;
        int X(int x)=>mirror?w-x-1:x;
        bool Back(int x,int y)=>x<5;
        // Both painted back slats extend along the seat. Their separate
        // heights let light pass between them from a rotated view.
        Slat(14,15.5f,1.1f,24,8,33,Back);
        Slat(8.75f,10.25f,1.05f,24,15,39,Back);
        // The darker course along the middle is the joint between
        // the seat boards. The gaps at the high end follow the sprite.
        AppendPaintedVolume(w,h,(x,y)=>X(x)>=5 && y is >=17 and <40 && ink(x,y),(x,y,_)=>
        {
            float z=7.5f-(X(x)==10?.35f:0);
            return (z,5.55f);
        },compact:true);
        Slat(5.4f,13.15f,19.55f,22.4f,15,22,(x,y)=>x>=5);
        // The near arm crosses the seat in projection only. Rows
        // 33..37 form its rim. Keep the gap between the rail and seat.
        Slat(10,12.25f,1,3,33,38,(x,y)=>x>=4);
        Slat(6,11,1,3,34,41,(x,y)=>x is >=12 and <=14);
        // The low front rail meets the two visible legs. The other
        // pair sits beneath the far end of the same seat.
        AppendPaintedVolume(w,h,(x,y)=>y>=39 && (y>=40 || X(x)<5) && ink(x,y),(x,y,_)=>
            (Math.Max(0,h-y-.85f),Math.Max(0,h-y-2.75f)),compact:true);
        Brace(3,5.1f,20.35f,22.6f,0,7.25f);
        Brace(11.85f,13.85f,20.35f,22.6f,0,7.25f);
        Brace(1.4f,4.5f,20.35f,22.6f,6,15.5f);
        Brace(1.4f,4.5f,.95f,2.85f,6,15.5f);

        void Slat(float low,float high,float near,float far,int top,int end,Func<int,int,bool> part)=>
            AppendPaintedVolume(w,h,(x,y)=>y>=top && y<end && part(X(x),y) && ink(x,y),(x,y,_)=>
                (Math.Clamp(h-y-near,low,high),Math.Clamp(h-y-far,low,high)),compact:true);
        void Brace(float left,float right,float near,float far,float bottom,float top)=>
            Box(mirror?w-right:left,mirror?w-left:right,near,far,bottom,top);
    }

    // A seat support leans from the foot toward the underside of the top.
    void LeaningSupport(float left,float right,float foot,float head,float height,float thickness)
    {
        var a=P(left,foot,0);var b=P(right,foot,0);
        var c=P(right,head,height);var d=P(left,head,height);
        var delta=new Vector3(0,-thickness,0);
        Quad(a,b,c,d,Vector3.UnitY);
        Quad(a+delta,d+delta,c+delta,b+delta,-Vector3.UnitY);
        Quad(a,d,d+delta,a+delta,-Vector3.UnitX);
        Quad(b,b+delta,c+delta,c,Vector3.UnitX);
        Quad(d,c,c+delta,d+delta,Vector3.UnitZ);
        Quad(a,a+delta,b+delta,b,-Vector3.UnitZ);
    }

    void LeaningRail(float left,float right,float near,float far,float low,float high,float thickness)
    {
        var a=P(left,near,low);var b=P(right,near,low);
        var c=P(right,far,high);var d=P(left,far,high);
        var below=-Vector3.UnitZ*thickness;
        Quad(a,b,c,d,Vector3.UnitZ);
        Quad(a+below,d+below,c+below,b+below,-Vector3.UnitZ);
        Quad(a,a+below,b+below,b,Vector3.UnitY);
        Quad(c,c+below,d+below,d,-Vector3.UnitY);
        Quad(d,d+below,a+below,a,-Vector3.UnitX);
        Quad(b,b+below,c+below,c,Vector3.UnitX);
    }

    internal void BluePotSnow(bool wideShoulder=false)
    {
        // The planted stamp carries snow to the outer pixels one row
        // earlier than the shorter empty trough.
        float edge=wideShoulder?.4f:.8f;
        Roof(2.3f,9.58f,5.3f,(edge,6.7f),(2.35f,8.55f),(13.65f,8.55f),(16-edge,6.7f));
    }

    internal void PicnicSnow()
    {
        var profile=new (float Z,float Radius)[]{(14,.82f),(14.8f,.98f),(15.2f,1),
            (15.7f,.96f),(16.2f,.82f),(16.2f,.62f)};
        const int sides=32;
        float Rounded(float t)=>MathF.CopySign(MathF.Sqrt(MathF.Abs(t)),t);
        Vector3 At(int i,int row)
        {
            var (z,r)=profile[row];
            float angle=i*MathF.Tau/sides;
            return P(8+8*r*Rounded(MathF.Cos(angle)),12+4.35f*r*Rounded(MathF.Sin(angle)),z);
        }
        int last=profile.Length-1;
        for(int i=0;i<sides;i++)
        {
            for(int row=0;row<last;row++)
            {
                var a=At(i,row);var b=At(i+1,row);
                var normal=a.Z==profile[row+1].Z?Vector3.UnitZ:(a+b)*.5f-P(8,12,a.Z);
                Quad(a,b,At(i+1,row+1),At(i,row+1),normal);
            }
            Tri(P(8,12,profile[0].Z),At(i,0),At(i+1,0),-Vector3.UnitZ);
            Tri(P(8,12,profile[last].Z),At(i,last),At(i+1,last),Vector3.UnitZ);
        }
    }

    void TownTimberEnclosure()
    {
        // Native edges: rear cap row 7, rear toe row 23, front
        // coping row 46, and the bottom plank course at row 63.
        Box(.55f,63.9f,39.9f,43.1f,0,13.75f);
        Box(.1f,7.9f,3.1f,41.8f,0,14.1f);
        Box(56.15f,63.9f,3.1f,41.8f,0,14.1f);
        Box(.1f,63.9f,.75f,4.4f,0,13.3f);
        Box(.1f,63.9f,.2f,4.6f,10.7f,12.2f);
        Box(.1f,63.9f,0,3.25f,0,2.2f);
        for(float x=1.15f;x<63;x+=7.1f)
            Box(x,MathF.Min(x+6.55f,63.75f),.12f,1.5f,2.2f,10.65f);
    }

    internal void TimberPost(float center)
    {
        // The native foot narrows to nine painted columns in row 12,
        // before the five dark wood pixels at the very bottom.
        Turn(center,4.75f,6.49f,2.8f,20,(0,.88f),(1.65f,1),(6.9f,1),
            (8.5f,.9f),(8.85f,.73f));
    }

    void TownForge(int width)
    {
        int joint=width-32;
        var sections=new List<(Vector3 Center,float Radius)>();
        void Tube(float x,float radius)=>sections.Add((P(x,8.75f,30.25f),radius));
        const float collar=4.95f,pipe=4.24f;
        Tube(0,collar);
        // Atlas 158 repeats three raised columns and a recessed seam.
        for(int x=0;x<joint;x+=4)
        {
            Tube(x+2.82f,collar);
            Tube(x+3.16f,pipe);
            Tube(x+3.84f,pipe);
            Tube(x+4,collar);
        }
        sections.Add((P(joint+1.9f,8.7f,29.91f),4.8f));
        sections.Add((P(joint+3.2f,8.45f,28.75f),4.64f));
        sections.Add((P(joint+4.7f,8.15f,27.95f),4.45f));
        const int sides=20;
        var rings=new Vector3[sections.Count][];
        for(int j=0;j<sections.Count;j++)
        {
            var (center,radius)=sections[j];
            var axis=Vector3.Normalize(sections[Math.Min(j+1,sections.Count-1)].Center-
                sections[Math.Max(j-1,0)].Center);
            var belt=Vector3.Normalize(Vector3.Cross(Vector3.UnitZ,axis));
            var up=Vector3.Cross(axis,belt);
            rings[j]=new Vector3[sides];
            for(int i=0;i<sides;i++)
            {
                float angle=i*MathF.Tau/sides;
                rings[j][i]=center+radius*(belt*MathF.Cos(angle)+up*MathF.Sin(angle));
            }
        }
        int end=sections.Count-1;
        for(int i=0;i<sides;i++)
        {
            int next=(i+1)%sides;
            for(int j=1;j<sections.Count;j++)
            {
                var a=rings[j-1][i];var b=rings[j-1][next];
                Quad(a,b,rings[j][next],rings[j][i],(a+b)*.5f-sections[j-1].Center);
            }
            Tri(sections[0].Center,rings[0][i],rings[0][next],-Vector3.UnitX);
            Tri(sections[end].Center,rings[end][i],rings[end][next],Vector3.UnitX);
        }

        // The casing is a rounded rectangular shell with its own base,
        // stepped shoulders, and a short turn over the painted top.
        var shell=new[]{
            TrayRing(joint+4.2f,joint+28.05f,2.55f,14.55f,4.4f,.9f),
            TrayRing(joint+4.1f,joint+28.55f,3.2f,14.8f,1.8f,3.6f),
            TrayRing(joint+3.1f,joint+29.4f,3.9f,16.2f,2.05f,7.15f),
            TrayRing(joint+2.1f,joint+30.95f,4.15f,17.25f,2.55f,11.35f),
            TrayRing(joint+2.1f,joint+30.95f,4.15f,17.25f,2.55f,26.5f),
            TrayRing(joint+3.55f,joint+30.1f,4.9f,17.5f,2.6f,28.8f),
            TrayRing(joint+6.85f,joint+25.45f,5.75f,17.5f,2.65f,29.55f)
        };
        Vector3 centerLine=P(joint+16.25f,10.1f,0);
        for(int i=0;i<8;i++)
        {
            int next=(i+1)%8;
            for(int j=1;j<shell.Length;j++)
            {
                var a=shell[j-1][i];var b=shell[j-1][next];
                var outward=(a+b)*.5f-centerLine;outward.Z=0;
                Quad(a,b,shell[j][next],shell[j][i],outward);
            }
            Tri(centerLine with {Z=.9f},shell[0][i],shell[0][next],-Vector3.UnitZ);
            Tri(centerLine with {Z=29.55f},shell[^1][i],shell[^1][next],Vector3.UnitZ);
        }

        // The two flared rear feet stop above the central toe in the
        // original view. The gap between them stays open to light.
        foreach(int side in new[]{-1,1})
        {
            float toe=joint+16.25f+side*13.72f;
            Box(toe-1.6f,toe+1.6f,2.15f,5.55f,0,1.2f);
            TownRod(P(toe,3.85f,1.1f),P(toe-side*2.3f,5.6f,7.6f),1.15f,1.4f);
        }
        Roof(3.9f,5.35f,5.4f,(joint+1.15f,6.05f),(joint+4.1f,7.15f));
        Roof(3.85f,5.4f,5.35f,(joint+28.25f,7.15f),(joint+31.65f,6.0f));
        Box(joint+15.1f,joint+17.9f,.12f,3.85f,0,1.35f);
        TownRod(P(joint+16.5f,2.05f,1.2f),P(joint+16.35f,4.5f,6.35f),1.2f,1.45f);

        // The rectangular door has a lip and five horizontal vents.
        // Light can reach the back of the slots without passing through the tank.
        float l=joint+7.55f,r=joint+23f;
        Box(l,r,2.65f,4.3f,7.15f,8.55f);
        Box(l,r,2.65f,4.3f,21.2f,22.35f);
        Box(l,l+1.28f,2.65f,4.3f,8.55f,21.2f);
        Box(r-1.28f,r,2.65f,4.3f,8.55f,21.2f);
        Box(l+1.28f,joint+10.5f,3.05f,4.3f,8.55f,21.2f);
        Box(joint+18.5f,r-1.28f,3.05f,4.3f,8.55f,21.2f);
        for(float z=8.55f;z<21.2f;z+=2)
            Box(joint+10.5f,joint+18.5f,3.05f,4.3f,z,Math.Min(z+1.05f,21.2f));
        TownRod(P(joint+11.9f,4.55f,28.65f),P(joint+11.9f,3.52f,28.65f),1.85f,1.65f);
        TownRod(P(joint+19.5f,4.55f,27.2f),P(joint+19.5f,3.54f,27.2f),1.48f,1.3f);
        var u=P(joint+14.1f,10.2f,29.86f);var v=P(joint+26.5f,7.75f,29.86f);
        var w=P(joint+26.5f,11.15f,29.86f);var y=P(joint+14.1f,13.65f,29.86f);
        Quad(u,v,w,y,Vector3.UnitZ);
        foreach(var (a,b) in new[]{(u,v),(v,w),(w,y),(y,u)})
            Quad(a,b,b-Vector3.UnitZ*.45f,a-Vector3.UnitZ*.45f,(a+b)*.5f-(u+w)*.5f);
    }

    void TownTrashCan()
    {
        // The front flutes reach the tapered heel. The lid keeps
        // the same horizontal ellipse across its full native stamp.
        var courses=new (float Height,float Radius)[]{(0,.985f),(1.15f,1),(4,1),(11.5f,1),(12.1f,.96f)};
        const int sides=64;
        Vector3 Rib(int i,int row)
        {
            var (height,radius)=courses[row];
            float angle=i*MathF.Tau/sides;
            if(i%4 is 1 or 2)radius*=.963f;
            return P(7.28f+7.26f*radius*MathF.Cos(angle),4.56f+4.53f*radius*MathF.Sin(angle),height);
        }
        for(int i=0;i<sides;i++)
        {
            int last=courses.Length-1;
            for(int row=0;row<last;row++)
            {
                var a=Rib(i,row);var b=Rib(i+1,row);
                var normal=(a+b)*.5f-P(7.28f,4.56f,a.Z);
                Quad(a,b,Rib(i+1,row+1),Rib(i,row+1),normal);
            }
            Tri(P(7.28f,4.56f,0),Rib(i,0),Rib(i+1,0),-Vector3.UnitZ);
            Tri(P(7.28f,4.56f,courses[last].Height),Rib(i,last),Rib(i+1,last),Vector3.UnitZ);
        }
        Turn(8,5,8,4.36f,32,(10.05f,1),(11,1),(12,1),(12.5f,.97f));
    }

    void ForgeBarrel()
    {
        // The ellipse on rows 3–11 is the fitted lid. Two thin iron
        // courses follow the change in radius at rows 12 and 24.
        TurnRings(8,5.35f,7.99f,5.25f,24,true,
            (0,.87f),(1.4f,.96f),(5.3f,.968f),(5.3f,.997f),(6.6f,1),
            (6.6f,.975f),(16.4f,.983f),(16.4f,1),(17.65f,1),
            (17.65f,.974f),(18.65f,.942f),(18.65f,.75f),(18.05f,.72f));
    }

    void SupplyCrate()
    {
        // Four front slats below a narrow rim. The dark native
        // inset between them and the rear rim is the open crate.
        Box(.15f,15.85f,.1f,10.8f,0,1.75f);
        Box(.15f,15.85f,0,1.3f,1.75f,10);
        Box(.15f,15.85f,9.3f,10.8f,1.75f,10);
        Box(.15f,1.5f,1.3f,9.3f,1.75f,10);
        Box(14.5f,15.85f,1.3f,9.3f,1.75f,10);
        for(float x=.4f;x<15;x+=3.9f)Box(x,MathF.Min(x+3.25f,15.85f),0,.45f,1.75f,8.75f);
    }

    void ForgeCart()
    {
        // The body narrows through rows 23–28. Both axle ends
        // visible on rows 29–30 are wheels, leaving the center open.
        OpenTray(TrayRing(2,14,.65f,16.5f,1.35f,2.8f),
            TrayRing(.1f,15.9f,1.3f,17.9f,1.65f,9.9f),
            TrayRing(1.9f,14.1f,2.95f,16.45f,.8f,9.9f),
            TrayRing(2.9f,13.1f,3.65f,15.4f,.65f,5.2f),
            TrayRing(.15f,15.85f,.85f,17.6f,1.25f,6.35f));
        foreach(float axle in new[]{2.05f,13.85f})
        {
            TownRod(P(2.35f,axle,1.65f),P(5.65f,axle,1.65f),1.65f,1.65f);
            TownRod(P(10.35f,axle,1.65f),P(13.65f,axle,1.65f),1.65f,1.65f);
            TownRod(P(5.7f,axle,1.9f),P(10.3f,axle,1.9f),.36f,.36f);
        }
    }

    void TimberTrough()
    {
        // Tile 221 has one shallow hollow with a broad, beveled
        // wooden surround. The dark interior belongs below the rim.
        OpenTray(TrayRing(.05f,47.95f,0,17.25f,1.15f,0),
            TrayRing(.15f,47.85f,.8f,18.3f,1.65f,9.55f),
            TrayRing(6.35f,41.65f,2.85f,15.7f,3.15f,9.55f),
            TrayRing(8.5f,39.5f,4.45f,14.05f,3.05f,4));
    }

    static Vector3[] TrayRing(float left,float right,float front,float back,float corner,float z)=>
        new[]{P(left+corner,front,z),P(right-corner,front,z),P(right,front+corner,z),P(right,back-corner,z),
            P(right-corner,back,z),P(left+corner,back,z),P(left,back-corner,z),P(left,front+corner,z)};

    void OpenTray(Vector3[] bottom,Vector3[] outer,Vector3[] inner,Vector3[] floor,Vector3[]? shoulder=null)
    {
        var underside=(bottom[0]+bottom[4])*.5f;
        var well=(floor[0]+floor[4])*.5f;
        for(int i=0;i<outer.Length;i++)
        {
            int next=(i+1)%outer.Length;
            var normal=(outer[i]+outer[next])*.5f-underside;
            normal.Z=0;
            Tri(underside,bottom[i],bottom[next],-Vector3.UnitZ);
            if(shoulder!=null)
            {
                Quad(bottom[i],bottom[next],shoulder[next],shoulder[i],normal);
                Quad(shoulder[i],shoulder[next],outer[next],outer[i],normal);
            }
            else Quad(bottom[i],bottom[next],outer[next],outer[i],normal);
            Quad(outer[i],outer[next],inner[next],inner[i],Vector3.UnitZ);
            Quad(inner[i],inner[next],floor[next],floor[i],-normal);
            Tri(well,floor[i],floor[next],Vector3.UnitZ);
        }
    }

    void VendorDisplay()
    {
        // The back edges at row 16 are flat tabletops, 36 pixels deep.
        // The opening between them contains four cored masonry blocks.
        Box(4,31.1f,2,38,0,9.5f);
        Box(31.1f,32,2,18.25f,0,9.5f);
        Box(48,60.8f,2,38,0,9.5f);
        foreach(float x in new[]{32.1f,40.15f})
        {
            DisplayBlock(x,2.1f,11.4f);
            DisplayBlock(x,11.5f,18.85f);
        }
        // Open slatted crate and two small packages on the left board.
        Box(6,22.25f,4,17.25f,9.5f,10.7f);
        Box(6,22.25f,4,5.6f,10.7f,13.5f);
        Box(6,22.25f,15.8f,17.25f,10.7f,14.7f);
        Box(6,7.6f,5.6f,15.8f,10.7f,13.7f);
        Box(20.7f,22.25f,5.6f,15.8f,10.7f,13.7f);
        for(float d=6;d<15;d+=2.5f)Box(7.6f,20.7f,d,d+1,10.7f,11.65f);
        Box(23.4f,28.8f,14,19.6f,9.5f,15.25f);
        Box(23.4f,29.25f,4.9f,9.3f,9.5f,11.2f);
    }

    internal void DisplayPlant()
    {
        Turn(54.5f,14.4f,4.8f,3.75f,20,(9.5f,.66f),(11.75f,.85f),(14.75f,1),(15.5f,.92f));
        TownRod(P(54.5f,14.45f,14.75f),P(53.9f,14.15f,21),1f,.7f);
    }

    void DisplayBlock(float left,float front,float back)
    {
        float right=left+7.8f;
        const float wall=1.35f,h=4.5f;
        // The cores are recessed below the rim. The small floor belongs
        // to the paving block and is visible from the game's raised view.
        Box(left,right,front,back,0,.75f);
        Box(left,right,front,front+wall,0,h);
        Box(left,right,back-wall,back,0,h);
        Box(left,left+1.4f,front+wall,back-wall,0,h);
        Box(right-1.4f,right,front+wall,back-wall,0,h);
    }

    // Authored shaft and blade through 1046, 1078 and the top of 1110.
    // The gray tip seats at the ground. The grip leans toward the fence.
    void TownSpade()
    {
        Vector3 Blade(float x,float row)
        {
            float depth=8.8f-(row-32)*.2f;
            return P(x,depth,MathF.Max(0,48-row-depth));
        }
        var rim=new[]{Blade(4,32),Blade(13,32),Blade(13,36),Blade(11,39),
            Blade(9,41),Blade(7,40.5f),Blade(4,37)};
        var center=Blade(8.5f,35.5f);
        var offset=new Vector3(0,-.7f,0);
        for(int i=0;i<rim.Length;i++)
        {
            var a=rim[i];var b=rim[(i+1)%rim.Length];
            Tri(center,a,b,Vector3.UnitY);
            Tri(center+offset,b+offset,a+offset,-Vector3.UnitY);
            Quad(a,b,b+offset,a+offset,(a+b)*.5f-center);
        }
        TownRod(Blade(8.5f,33),P(8.5f,10.5f,22.5f),1.15f,1.2f);
        Box(5,12,9.5f,11.75f,21.5f,24);
        Box(6,11,9.75f,11.5f,24,24.5f);
    }

    // The orange board continues across 1109 and the bottom of 1110.
    // Both ends sit on the ground, with the grain slanting by three rows.
    internal static Structure FitTownBoard(byte[] mask,Func<int,int,uint> pixel)
    {
        const int w=16,h=16;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        builder.AppendPaintedVolume(w,h,Ink,(x,y,n)=>
        {
            uint c=pixel(Math.Min(x,w-1),Math.Min(y,h-1));
            int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
            bool snow=b>=185 && g>=140 && b>=r && (g>r+20 || r>=200);
            float z=(snow?1.92f:1.38f)+(n>=3?.18f:0);
            // The edge stair-steps are the ends of the same diagonal
            // strip. Dark notches on the long sides sit below its face.
            if(n<=2)z-=.3f;
            if(!snow && r<=101 && g<=63 && b<=72)z-=.2f;
            return(Math.Min(z,h-y),0);
        },compact:true);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new Structure(faces.ToArray(),w,h,13,true,separateShadowParts:true){NativeContacts=true};
    }

    void TownLooseBoard(bool continuation)
    {
        float Near(float x)=>continuation?1.95f-x*.106f:3.2f-x*.078f;
        Extrude(0,11,0,0,new (float X,float Z)[]{(0,1.6f),(16,1.6f)},Near,x=>Near(x)+3.95f);
    }

    // Native 1141. The 16-by-32 stamp has a rounded crown on rows 5–10,
    // a slotted back below it, two side arms and open space under the seat.
    void PatioChair()
    {
        Eaves(8.5f,10.5f,2.5f,(3,13),(4,15.5f),(5.5f,16.5f),(9.5f,16.5f),(11,15.5f),(12.5f,13));
        Box(2.5f,5,8.5f,10,6,14);
        Box(10.5f,13,8.5f,10,6,14);
        Box(6,7,9,10.25f,6,15);
        Box(8,9,9,10.25f,6,15);
        Box(2,14.5f,1,9,5,6.5f);
        Box(2.5f,13.5f,1,2.5f,3.25f,5);
        foreach(var (x,width) in new[]{(1f,2.75f),(12f,2.75f)})
        {
            Box(x,x+width,.75f,3,0.5f,10.5f);
            Box(x,x+width,8,10.5f,0,9.5f);
            Box(x-.75f,x+width,2,9,9,11);
        }
    }

    // Native 1142. The separate amber top is at rows 15–24 and
    // the bottle runs up to row 8. Its green shoulders taper to a narrow
    // neck under a brown cap. Keep the native painted ground shade flat.
    internal static Structure FitTownDogSign(byte[] mask)
    {
        const int w=16,h=32;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        // Both native stamps form a single rounded plaque. The back of
        // the sign meets the original wooden picket faces.
        builder.AppendPaintedVolume(w,h,Ink,(_,y,n)=>
            (Math.Max(0,h-y-.035f-(4-n)*.025f),Math.Max(0,h-y-1.7f)),compact:true);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new Structure(faces.ToArray(),w,h,3,true,separateShadowParts:true){NativeContacts=true};
    }

    internal static Structure FitTownYardPot(byte[] mask,Func<int,int,uint> pixel)
    {
        const int w=16,h=16;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        bool Ceramic(int x,int y)
        {
            if(!Ink(x,y) || y<6)return false;
            uint c=pixel(x,y);
            int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
            return r>g+14 && r>b+20;
        }
        bool Snow(int x,int y)
        {
            if(!Ink(x,y) || y>10)return false;
            uint c=pixel(x,y);
            int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
            return b>=g && b>r+25 || r>=200 && g>=204 && b>=204;
        }
        // Native brown vessel, firmly based under the two tapering
        // sprays of leaves. The cold sprite replaces both with snow.
        builder.AppendPaintedVolume(w,h,Ceramic,(x,y,_)=>
        {
            float radial=MathF.Sqrt(Math.Max(0,1-MathF.Pow((x-8)/5.1f,2)));
            float z=Math.Clamp(h-y-2.85f+2.05f*radial,.07f,h-y+.08f);
            return(z,Math.Max(0,z-2.6f));
        },compact:true);
        builder.AppendPaintedVolume(w,h,Snow,(x,y,n)=>
        {
            float loft=1.05f*MathF.Sqrt(Math.Max(0,1-MathF.Pow((x-8)/6.15f,2)));
            float z=Math.Min(h-y,4.67f+loft+n*.13f);
            return(z,Math.Max(0,z-1.25f));
        },compact:true);
        bool Leaf(int x,int y)=>Ink(x,y) && !Ceramic(x,y) && !Snow(x,y);
        builder.AppendGrowth(w,h,(x,y)=>x<8 && Leaf(x,y),7.65f,12,3.4f);
        builder.AppendGrowth(w,h,(x,y)=>x>=8 && Leaf(x,y),8.45f,12,3.4f);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new Structure(faces.ToArray(),w,h,12,true,separateShadowParts:true){NativeContacts=true};
    }

    internal static Structure FitPatioBottle(byte[] mask,Func<int,int,uint> pixel)
    {
        const int w=16,h=32;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        bool Bottle(int x,int y)
        {
            if(!Ink(x,y) || y is <8 or >21 || x is <4 or >11)return false;
            if(y<=12)return true;
            uint c=pixel(x,y)&0xffffff;
            return c is 0x164c0d or 0x45d831 or 0x51ff65 or 0x2d9e1c or 0x4c0d4c or
                0xd831d3 or 0xff51d1 or 0x9e1c9c or 0xffffff;
        }
        bool Snow(int x,int y)
        {
            if(!Ink(x,y) || y is <14 or >23)return false;
            uint c=pixel(x,y);
            int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
            return b>=225 && g>=136 && b>=r && (g>r+30 || r>=233 && g>=238);
        }
        // The inner bottle contour is green below the tiny amber collar.
        // The tabletop and the winter snow cap keep separate elevations.
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && y is >=14 and <=24 && !Bottle(x,y),
            (x,y,_)=>(Math.Min(Snow(x,y)?8.65f:7.5f,31.65f-y),
                Math.Max(0,Math.Min(5.9f,30.05f-y))),compact:true);
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && y>=25,
            (_,y,_)=>(Math.Max(.23f,30.7f-y),Math.Max(0,29.05f-y)),compact:true);
        foreach(int x in new[]{2,11})builder.Box(x,x+2.8f,7.3f,9.05f,0,6.2f);
        builder.AppendPaintedVolume(w,h,Bottle,(x,y,_)=>
        {
            float lateral=(x-7.5f)/(y<=12?1.62f:3.65f);
            float round=.9f*MathF.Sqrt(Math.Max(0,1-lateral*lateral));
            float front=Math.Clamp(h-y-4.65f+round,7.65f,h-y);
            return(front,Math.Max(7.3f,front-(y<=12?1.3f:2.75f)));
        },compact:true);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        var table=new Structure(faces.ToArray(),w,h,13,true,separateShadowParts:true);
        table.UsePaintedContacts();
        return table;
    }

    internal static Structure FitTownKennel(byte[] mask,Func<int,int,uint> pixel)
    {
        const int w=16,h=32;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        bool Inside(int x,int y)=>x is >=3 and <=12 && y is >=17 and <=28 &&
            (pixel(x,y)&0xffffff) is 0x161c34 or 0x17243c or 0x1b3148;
        // The colored roof has three painted bands before the eave.
        // Set the dark doorway at the rear and allow real space below
        // all three roof bands between the jambs.
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && y<=16,(x,y,_)=>
        {
            float z=y<=9?14.5f:Math.Max(11.8f,14.5f-(y-9)*.35f);
            if(x is 0 or 15)z-=.35f;
            return(z,Math.Max(0,z-1.45f));
        },compact:true);
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && y>16 && !Inside(x,y),(x,y,_)=>
        {
            float z=Math.Max(.2f,h-y-(y>=29?.65f:2.95f));
            return(z,Math.Max(0,z-1.8f));
        },compact:true);
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && Inside(x,y),(_,y,_)=>
        {
            float z=Math.Max(.18f,h-y-8.5f);
            return(z,Math.Max(0,z-1.05f));
        },compact:true);
        builder.Box(2.6f,13.3f,3.1f,11.9f,0,.78f);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        var kennel=new Structure(faces.ToArray(),w,h,16,true,separateShadowParts:true);
        kennel.UsePaintedContacts();
        return kennel;
    }

    void PatioTable()
    {
        Box(1,15,1,9.5f,6,7.5f);
        foreach(int x in new[]{2,11})
        foreach(float depth in new[]{.75f,7.5f})
            Box(x,x+3,depth,depth+1.75f,.5f,6);
        Turn(7.5f,4.7f,3.75f,1.8f,16,
            (7.5f,.65f),(9,1),(12.75f,1),(14,.76f),(15.5f,.34f),(17,.28f));
        Turn(7.5f,4.7f,1.4f,.95f,12,(16.5f,1),(17.75f,.8f),(18.4f,.55f));
    }

    // The mirror tips, cab, windscreen, folded hood, bed and four wheels
    // are measured separately in the 64-pixel-wide vehicle stamps.
    void TownTruck(bool delivery)
    {
        // The van windshield starts at row 73 and the pickup at 57.
        // Both mirrors sit 48 source rows above the base.
        Box(8,56,7,delivery?82:75,5,14);
        if(delivery)
        {
            Box(8,56,6,23,11,16);
            Across(12,52,16,(18,20),(23,20),(33,31),(46,31));
            Across(11,53,20,(27,30),(30,34),(48,34),(50,28));
        }
        else
        {
            // The first cab row is 42. Its roof must end at D+Z=70,
            // before any of the bed boards, even on the centerline.
            Across(12,52,14,(21,18),(29,29),(36,29));
            Across(11,53,20,(27,30),(30,34),(36,34));
        }
        Box(1.85f,10.5f,24,26.4f,21.3f,24);
        Box(54.2f,64,24,26.4f,21.3f,24);
        Box(1.05f,1.85f,24.45f,25.45f,21.8f,23.65f);
        Box(6,8,25,33,18,22);
        Box(56.5f,58.85f,25,33,18,22);
        // Two pressed ridges run lengthwise from the grille to the
        // windshield. Keep their separation through the hood's depth.
        float[] nose=delivery?new float[]{7,17,19,21,43,45,47,57}:new float[]{7,22,43,57};
        float[] glass=delivery?new float[]{7,16,18,20,44,46,48,57}:new float[]{7,15,49,57};
        float[] top=delivery?new float[]{16,21,22,21,21,22,21,16}:new float[]{14,18,18,14};
        for(int k=0;k<top.Length-1;k++)
        {
            // The pickup grille meets the green hood at row 96.
            // Both shoulders spread outward toward the windshield.
            float front=delivery?6:2,back=delivery?19:21;
            var a=P(nose[k],front,top[k]);var b=P(nose[k+1],front,top[k+1]);
            var c=P(glass[k+1],back,top[k+1]);var e=P(glass[k],back,top[k]);
            Quad(a,b,c,e,Vector3.UnitZ);
            Quad(a,b,b with{Z=12},a with{Z=12},Vector3.UnitY);
            Quad(c,e,e with{Z=12},c with{Z=12},-Vector3.UnitY);
            if(k==0)Quad(a,e,e with{Z=12},a with{Z=12},-Vector3.UnitX);
            if(k==top.Length-2)Quad(b,c,c with{Z=12},b with{Z=12},Vector3.UnitX);
        }
        foreach(int x in new[]{8,44})Box(x,x+12,6,13,9,16);
        TownFender(true);
        TownFender(false);
        if(delivery)
        {
            Box(6.2f,58.85f,47,92.8f,12,33);
            Extrude(37,94,0,1,new (float X,float Z)[]{
                (6.15f,34),(7.55f,34),(8.1f,34),(56.6f,34),(58.9f,34)},
                backAt:x=>x<7?92.7f:x<8?93.3f:x>58?92.7f:94);
            Box(6.2f,58.85f,37,48,19,33);
        }
        else
        {
            Box(9,55,36,81,12,15);
            var bed=new (float Depth,float Left,float Right,float Top,float Sill)[]{
                (46,6.1f,58.85f,21.1f,14),(55,6.35f,58.65f,21,14),
                (58,7.1f,57.85f,21,14),(67,7.35f,57.65f,21,14),
                (70,8.05f,56.9f,21,14),(78.9f,8.85f,55.95f,21,14),
                (81,11,53.85f,21,14)
            };
            TownVehicleSide(true,bed,2.7f);
            TownVehicleSide(false,bed,2.7f);
            Extrude(78,81,15,0,new (float X,float Z)[]{
                (10.5f,19.55f),(13.0f,21.28f),(28,21.1f),(32.8f,21.1f),(51.8f,21.25f),(54.5f,19.55f)});
            Box(13,28,80.3f,81,21,22.1f);
            Box(33,52,80.3f,81,21,22.1f);
        }
        var pillars=new (float Depth,float Left,float Right,float Top,float Sill)[]{
            (32.15f,6.2f,58.75f,23.75f,21),(40,6.2f,58.75f,25,21),
            (45,6.35f,58.65f,26.5f,20.5f)
        };
        TownVehicleSide(true,pillars,3.2f);
        TownVehicleSide(false,pillars,3.2f);

        // Trace the bright bumper's separate bends around the two
        // lamps and the lower number plate.
        Extrude(4.85f,8.2f,0,0,new (float X,float Z)[]{
            (8.2f,6.9f),(12.8f,8.5f),(13.25f,8.6f),(20.85f,9.65f),
            (44.85f,9.65f),(51.75f,8.6f),(52.2f,8.5f),(55.6f,6.9f)},
            underside:new (float X,float Z)[]{
                (8.2f,2.2f),(12.8f,1.73f),(13.25f,1.16f),(20.85f,.65f),
                (44.85f,.65f),(51.75f,1.16f),(52.2f,1.73f),(55.6f,2.2f)});
        TownWheel(8,18);
        TownWheel(57,18);
        TownWheel(delivery?9.8f:10.35f,69);
        TownWheel(delivery?55.05f:54.15f,69);
    }

    void TownFender(bool driver)
    {
        // Both native cabs widen at the lamps and taper back to
        // their mirrors. The near wheel is visible under the arch.
        var profile=new (float Depth,float Left,float Right,float Top,float Sill)[]{
            (6.15f,8.5f,56.5f,15.8f,3.5f),
            (7.15f,6.15f,58.75f,16.4f,3.25f),
            (10.0f,5.4f,59.55f,17.6f,5.8f),
            (14.6f,4.1f,60.65f,18.45f,10.35f),
            (19.25f,5.3f,59.45f,18.65f,11.9f),
            (24.35f,6.75f,58.5f,20.8f,6.65f),
            (27.1f,7.75f,56.55f,22.35f,10.2f)
        };
        TownVehicleSide(driver,profile,3.8f);
    }

    void TownVehicleSide(bool driver,(float Depth,float Left,float Right,float Top,float Sill)[] profile,float width)
    {
        Vector3 Edge(int i,bool upper,bool inner)
        {
            var (d,l,r,z,bottom)=profile[i];
            float x=driver?l+(inner?width:0):r-(inner?width:0);
            return P(x,d,upper?z:bottom);
        }
        Vector3 outward=Vector3.UnitX*(driver?-1:1);
        for(int i=1;i<profile.Length;i++)
        {
            var a=Edge(i-1,true,false);var b=Edge(i,true,false);
            var c=Edge(i-1,false,false);var d=Edge(i,false,false);
            var e=Edge(i-1,true,true);var f=Edge(i,true,true);
            var g=Edge(i-1,false,true);var h=Edge(i,false,true);
            Quad(a,b,f,e,Vector3.UnitZ);
            Quad(c,g,h,d,-Vector3.UnitZ);
            Quad(c,d,b,a,outward);
            Quad(g,e,f,h,-outward);
            if(i==1)Quad(c,a,e,g,Vector3.UnitY);
            if(i+1==profile.Length)Quad(d,h,f,b,-Vector3.UnitY);
        }
    }

    void TownWheel(float x,float depth)
    {
        // Turn the tire about its lateral axle. The outer shoulders
        // round into the sidewalls and the tread reaches the ground.
        const float radius=6.2f;
        const int sides=24;
        var rings=new (float Side,float Radius)[]{
            (-3.65f,.8f),(-3.05f,.97f),(-2.45f,1),(2.45f,1),(3.05f,.97f),(3.65f,.8f)
        };
        Vector3 At(int i,int k)
        {
            var (side,scale)=rings[k];
            float a=i*MathF.Tau/sides;
            return P(x+side,depth+radius*scale*MathF.Cos(a),radius*(1+scale*MathF.Sin(a)));
        }
        for(int i=0;i<sides;i++)
        {
            var a=At(i,0);var b=At(i+1,0);
            Tri(P(a.X,depth,radius),a,b,-Vector3.UnitX);
            for(int k=1;k<rings.Length;k++)
            {
                var c=At(i,k);var d=At(i+1,k);
                var midpoint=(a+b)*.5f;
                Quad(a,c,d,b,midpoint-P(midpoint.X,depth,radius));
                a=c;b=d;
            }
            Tri(P(a.X,depth,radius),a,b,Vector3.UnitX);
        }
    }
}
