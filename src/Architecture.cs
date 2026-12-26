namespace StardewPBR;

// Sections through the building, in source pixels. From the 45° art
// camera a ridge at height Z and setback D appears Z+D rows above the
// foundation. The distance between the two painted peaks is roof depth.
// Leave flush doors, windows, masonry, planks and braces to the texture.
internal sealed partial class Builder
{
    // A tile footprint bounds placement. Several roofs only run partway
    // through that footprint. Keep the front anchored at the drawn base.
    internal static (int Width,int Depth) Shell(Design shape)=>shape switch
    {
        Design.House or Design.Cottage=>(144,72),
        Design.Manor=>(145,54),
        Design.Cabin or Design.Lodge=>(80,40),
        Design.Trailer=>(80,48),
        Design.Barn=>(112,52),
        Design.LargeBarn or Design.DeluxeBarn=>(112,48),
        Design.Coop or Design.BigCoop or Design.DeluxeCoop=>(96,48),
        Design.Shed or Design.BigShed=>(112,48),
        Design.Greenhouse or Design.RuinedGreenhouse=>(112,96),
        Design.Stable or Design.Mill=>(64,32),
        Design.Hutch=>(112,64),
        Design.Silo=>(48,38),
        Design.Well=>(48,34),
        Design.Sign=>(16,4),
        Design.TextSign=>(14,4),
        Design.Torch=>(3,1),
        Design.TripodBrazier=>(16,10),
        Design.FarmComputer=>(16,10),
        Design.Keg=>(16,12),
        _=>default
    };

    // The mill's separate 32px sail quad turns about a hub 17 rows
    // below the crown. Place its plane one unit ahead of the cap.
    const int MillCapFront=7;
    internal static int MillPlane(float hubY)=>(int)System.MathF.Round(hubY)+128-17-MillCapFront+1;

    void MillFooting()
    {
        var ring=new[]{P(8,1,0),P(38,1,0),P(47,10,0),P(47,24,0),
            P(39,32,0),P(8,32,0),P(0,24,0),P(0,9,0)};
        var up=System.Numerics.Vector3.UnitZ;
        var rise=up*4;
        var center=P(23.5f,16,0);
        for(int i=0;i<ring.Length;i++)
        {
            var a=ring[i];var b=ring[(i+1)%ring.Length];
            Quad(a,b,b+rise,a+rise,(a+b)*.5f-center);
            Tri(center+rise,a+rise,b+rise,up);
            Tri(center,a,b,-up);
        }
    }

    void Architecture(Design shape)
    {
        switch(shape)
        {
            case Design.House: case Design.Cottage: case Design.Manor:
            {
                // The starter house has a log stack under a low lean-to.
                // Upgrades extend the main gable over that space.
                bool wide=shape==Design.Manor;
                int left=wide?10:shape==Design.Cottage?26:46;
                int a=wide?51:shape==Design.Cottage?64:86;
                int b=wide?104:shape==Design.Cottage?93:90;
                int right=wide?145:130;
                int front=wide?1:2;
                // The front eave and rear ridge are 32 rows apart.
                // The porch is exposed between the wall and the steps.
                Box(wide?1:0,wide?144:128,front,52,0,10);
                Box(1,wide?144:128,7,52,10,12);
                Box(63,112,0,20,0,12);
                if(!wide)
                {
                    Box(0,left+3,21,48,10,46);
                    Box(0,left+4,21,48,46,52);
                    // Leave the slot between the cabin and the right rail open.
                    Box(128,134,front,31,0,10);
                    Box(128,134,17,31,10,17);
                    Box(130,134,70,71,0,24);
                    Box(134,144,1,71,0,24);
                }
                else
                {
                    Box(2,10,22,26,12,47);
                    Box(0,14,21,48,47,52);
                }
                Gable(24,52,8,2,22,54,5,(left,49),(a,90),(b,90),(right,49));
                // The painted brickwork sits directly on the right slope.
                int flue=wide?119:103;
                Box(flue,flue+14,34,48,49,92);
                break;
            }
            case Design.Cabin: case Design.Lodge:
                Box(0,80,0,32,0,10);
                Gable(11,38,5,2,10,40,5,(0,32),(40,71),(80,32));
                int stack=shape==Design.Lodge?64:55;
                Box(stack,stack+14,24,39,33,66);
                break;
            case Design.Trailer:
                Box(0,80,0,42,0,11);
                Roof(5,44,9,(0,39),(8,47),(72,47),(80,39));
                break;
            case Design.Barn:
                Gable(0,50,0,1,0,52,6,(0,26),(16,42),(44,54),
                    (47,55),(50,55),(80,42),(96,26));
                // Two low stacks run along the right wall. Their tops span
                // the depth of the barn. The X is paint on the rear stack.
                Box(96,112,1,24,0,10);
                Box(96,112,25,52,0,12);
                break;
            case Design.LargeBarn: case Design.DeluxeBarn:
                // The apron and X bracing are painted on the wall. Only
                // the deluxe roof carries a vent pipe.
                bool deluxe=shape==Design.DeluxeBarn;
                int peak=deluxe?64:56;
                Gable(0,46,0,1,0,48,6,(0,peak-26),(16,peak-10),
                    (44,peak),(72,peak),(96,peak-10),(112,peak-26));
                if(deluxe)Box(88,94,29,35,46,70);
                break;
            case Design.Coop: case Design.BigCoop: case Design.DeluxeCoop:
            {
                int end=shape==Design.Coop?64:shape==Design.BigCoop?80:96;
                Gable(0,46,0,2,0,48,5,(0,31),(30,61),(end-30,61),(end,31));
                if(end<96)
                {
                    // The pen is uncovered. Its fence is low enough to
                    // see the straw from above, even beside the large coop.
                    Box(end,96,1,48,0,8);
                    Box(end,96,1,3,8,16);
                    Box(end,96,45,48,8,16);
                    Box(93,96,3,45,8,16);
                }
                if(shape!=Design.Coop)
                {
                    // The rooster on the far eave is a thin weather vane.
                    Box(9,10,47,48,39,58);
                    Box(1,17,47,48,51,52);
                    Roof(47,48,55,(4,60),(6,63),(10,57),(15,61));
                }
                break;
            }
            case Design.Shed: case Design.BigShed:
                // Set the outer tips back where the shingled corners turn up.
                Gable(1,46,0,1,0,48,6,(2,33),(38,69),(55,77),(57,77),(74,69),(110,33));
                int corner=shape==Design.BigShed?30:20;
                Eaves(corner,48,6,(0,31),(2,33));
                Eaves(corner,48,6,(110,33),(112,31));
                if(shape==Design.BigShed)
                    Box(79,94,30,46,39,81);
                break;
            case Design.Greenhouse:
                Gable(0,94,0,2,0,96,3,(0,31),(33,64),(79,64),(112,31));
                // The rear has no doorway. Carry the glazing and its
                // frame all the way to the last row of the footprint.
                Roof(94,95,0,(2,30),(33,61),(79,61),(110,30));
                Box(2,110,94,96,0,3);
                foreach(int x in new[]{2,17,33,48,63,78,94,108})
                {
                    int height=System.Math.Min(61,28+System.Math.Min(x,110-x));
                    Box(x,x+2,94,96,3,height);
                }
                Box(2,110,94,96,26,29);
                break;
            case Design.RuinedGreenhouse:
                // No glazing yet. Keep the open slab, foundation and
                // remaining posts independent so light crosses the ruin.
                Box(2,110,0,88,0,4);
                Box(2,110,84,87,4,8);
                foreach(int x in new[]{0,109})
                {
                    Box(x,x+3,33,87,0,7);
                    Box(x,x+3,84,87,7,x==0?39:23);
                    Box(x,x+3,33,36,7,32);
                }
                Eaves(84,87,3,(94,33),(109,18));
                Eaves(34,36,3,(3,29),(32,58));
                Box(2,36,0,4,0,9);Box(76,110,0,4,0,9);
                Box(2,5,0,4,9,28);Box(107,110,0,4,9,28);
                Box(36,39,0,4,0,19);Box(73,76,0,4,0,19);
                break;
            case Design.Stable:
                // A single pitch across the full width above the stall.
                Box(0,64,0,32,0,11);
                Roof(28,32,11,(1,44),(63,60));
                foreach(int x in new[]{2,57})Box(x,x+5,0,30,11,45+x/4f);
                Box(7,57,15,28,11,23);
                Eaves(0,32,4,(0,48),(64,64));
                break;
            case Design.Mill:
                // The painted stone footing has a broad, flat front and
                // clipped corners, even where the timber tower curves away.
                MillFooting();
                Turn(24,16,23,15,20,(0,.96f),(4,1),(46,1),(51,.95f),(90,.4f),(96,.34f));
                Box(16,32,MillCapFront,20,88,108);
                Box(46,64,0,16,0,14);
                break;
            case Design.Hutch:
                Box(0,112,0,64,0,37);
                Box(0,112,0,8,37,38);
                foreach(int x in new[]{16,32,72,88})Box(x,x+9,57,64,37,43);
                Box(1,7,57,64,37,41);Box(105,111,57,64,37,41);
                Roof(57,64,37,(45,44),(52,48),(60,48),(67,44));
                break;
            case Design.Silo:
                Turn(24,19,24,19,28,(0,.97f),(4,1),(80,1),(87,.91f),(91,.68f),(93,.4f));
                break;
            case Design.Well:
                // The ridge, posts and basin share one center line. Raise the
                // ridge to keep the crown at row zero in the art camera.
                const int center=17;
                Turn(24,center,24,17,24,(0,.97f),(4,1),(17,1));
                foreach(int x in new[]{0,45})Box(x,x+3,center-2,center+2,4,46);
                Across(0,48,43,(center-13,45),(center,58),(center+13,45));
                break;
            default:
                CraftableGeometry(shape);
                break;
        }
    }
}
