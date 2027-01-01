using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    // A leaf bends along its midrib and folds back on either side.
    // Measure across the blade at each turn, from the tip to the stem
    // or vice versa. The stations carry independent depths so a pair of
    // overlapping leaves can part in the side view.
    void Frond(int height,params (int Row,float Left,float Right,float Depth)[] blade)
    {
        Vector3 Point(int i,int j)
        {
            var (row,l,r,d)=blade[i];
            float mid=Math.Min(.8f,(r-l)*.18f);
            float v=row+(i==0?.40f:i==blade.Length-1?.60f:.5f);
            d+=j switch {1=>-mid,3=>.23f,_=>0};
            return P(j==0?l:j==2?r:(l+r)/2,d,height-v-d);
        }
        var camera=new Vector3(0,1,1);
        for(int i=1;i<blade.Length;i++)
        {
            for(int j=0;j<4;j++)
            {
                int k=(j+1)%4;
                Quad(Point(i-1,j),Point(i-1,k),Point(i,k),Point(i,j),j<2?camera:-camera);
            }
        }
        int last=blade.Length-1;
        Quad(Point(0,0),Point(0,1),Point(0,2),Point(0,3),Vector3.UnitZ);
        Quad(Point(last,0),Point(last,1),Point(last,2),Point(last,3),-Vector3.UnitZ);
    }

    // Two drawings use exactly the same woven basket and front leaves.
    // The spreading and upright growth behind them is different.
    void LeafBasket()
    {
        VesselCourse[] pot={
            new(0,8,3.5f,5,5),new(.75f,8,5.25f,5,5,3.125f),new(3.875f,8,6.875f,6,5.625f,2.625f),
            new(6,8,7,5.125f,4.375f),new(7.875f,8,6.75f,5.125f,2.5f,1.875f),
            new(7.875f,8,5.875f,5.125f,2),new(7.5f,8,5.875f,5.125f,2)
        };
        Vase(pot,pot.Length-2,16);
        Frond(32,(14,6,10,6),(16,4,8,4),(19,2,8,2),(22,1,7,1),(23,2,6,1));
        Frond(32,(15,7,10,5),(17,8,11,4),(20,9,14,2),(22,11,15,1),(23,12,14,1));
    }

    void Broadleaf()
    {
        LeafBasket();
        Frond(32,(1,2,5,11),(2,3,7,11),(4,3,9,10),(7,3,9,9),(14,6,10,7),(19,7,10,5));
        Frond(32,(2,15,16,13),(6,11,16,11),(7,9,16,11),(8,9,16,10),(9,9,15,10),(12,8,15,8),
            (14,8,13,7),(17,7,10,5));
        Frond(32,(7,0,4,8),(11,0,8,7),(14,3,9,6),(15,5,9,6),(18,7,10,5));
        Frond(32,(11,7,10,4),(14,6,13,3),(16,6,13,4),(19,7,10,5));
    }

    void Spearleaf()
    {
        LeafBasket();
        Frond(32,(0,1,6,10),(1,2,7,10),(2,2,8,10),(3,2,8,10),(6,5,10,9),
            (7,5,10,8),(8,6,10,8),(15,7,10,6),(19,7,10,5));
        Frond(32,(3,11,15,12),(6,8,12,10),(11,7,11,7),(15,7,9,6));
        Frond(32,(5,14,15,10),(6,11,15,9),(7,9,15,9),(10,9,12,7),(13,7,11,6));
        Frond(32,(7,0,1,7),(10,0,7,6),(11,1,8,5),(12,3,8,5),(15,6,9,5));
        Frond(32,(10,9,12,4),(13,8,15,3),(15,8,13,4),(16,7,11,5),(18,7,10,5));
    }

    void LeafBowl()
    {
        VesselCourse[] pot={
            new(0,9,4.125f,5,4.125f),new(.875f,9,5.875f,5,4.125f,2.125f),
            new(2.5f,9,6,6,5),new(5,9,6,6,3),new(6,9,5.875f,5.5f,2.875f),
            new(6,9,5,5.5f,2.125f),new(5.625f,9,5,5.5f,2.125f)
        };
        Vase(pot,pot.Length-2,16);
    }

    void RubberPlant()
    {
        LeafBowl();
        Box(8,10,5,7,5.5f,21);
        Frond(32,(0,11,16,12),(1,10,15,11),(3,8,15,10),(4,8,14,9),(6,8,11,6));
        Frond(32,(1,4,7,9),(3,2,9,8),(5,4,10,6));
        Frond(32,(5,4,7,6),(6,4,7,5),(7,3,8,4),(8,2,7,3),(9,2,7,3),(10,2,3,3));
        Frond(32,(5,10,16,5),(7,9,14,4),(9,8,11,5));
        Frond(32,(7,9,13,6),(9,12,16,9),(12,14,16,9),(13,15,16,9));
        Frond(32,(7,7,11,6),(10,5,13,3),(12,8,13,2),(13,8,13,2),(14,9,11,2),(16,8,10,4));
        Frond(32,(10,5,9,8),(11,4,9,9),(12,2,7,9),(16,6,10,7),(18,7,10,6));
        Frond(32,(14,9,15,4),(15,10,16,4),(17,8,14,5),(18,8,11,6));
    }

    void BirdNest()
    {
        LeafBowl();
        Frond(32,(7,10,15,10.5f),(9,8,13,10),(10,8,13,9),(11,7,12,9),(12,7,12,9),(18,7,10,6),(21,8,11,5));
        Frond(32,(11,2,6,7),(14,5,9,7),(15,5,10,7),(16,6,10,6),(17,6,10,6),(20,7,11,5));
        Frond(32,(13,11,16,9),(14,10,16,8),(18,8,12,6),(20,7,11,5));
        Frond(32,(17,7,10,6),(19,3,8,4),(22,0,6,2),(23,0,4,1));
        Frond(32,(16,9,12,6),(18,10,13,4),(21,10,15,2),(23,12,16,1),(25,14,16,1));
        Frond(32,(17,7,11,5),(20,6,11,3),(23,7,9,2));
    }

    void ParlorPalm()
    {
        VesselCourse[] pot={
            new(0,26,4,5,4.125f),new(.875f,26,5.875f,4.75f,4),new(2.5f,26,6,6,5),
            new(4.5f,26,6,6,4),new(5,26,5,6,3),new(5.5f,26,5,5.5f,3),
            new(5.5f,26,4,5.5f,2.25f),new(5,26,4,5.5f,2.25f)
        };
        Vase(pot,pot.Length-2,16);
        // Twin stems fork just above the lower band of leaves.
        VesselCourse[] trunk={
            new(5,25.5f,2.5f,6,2),new(9,25.5f,2.5f,6,1.75f),new(16,25.5f,2.5f,6,1.5f)
        };
        Vase(trunk,trunk.Length,10);
        Frond(48,(11,22,24,7),(14,21,25,7),(22,22,25,6),(24,22,25,6),(25,22,26,6),(26,23,26,6),(27,23,27,6));
        Frond(48,(15,30,31.5f,5),(16,30,32,6),(17,29,31,7),(19,28,31,8),(24,26,29,6),(25,25,29,6),(26,25,28,6),(27,24,28,6));
        // Rear fan, then the two tiers of spreading leaves.
        Frond(48,(0,22,26,10),(1,20,25,10),(2,19,25,10),(3,19,24,10),(4,18,24,9),(8,18,24,8),(9,20,23,8),(10,20,23,8),(13,22,24,7));
        Frond(48,(2,29,35,12),(4,27,34,11),(6,25,32,11),(7,25,32,11),(9,25,30,11),(10,25,29,10),(11,24,29,9),(13,22,26,7));
        Frond(48,(3,4,12,14),(5,6,17,12),(7,8,20,10),(8,10,22,9),(10,16,23,8),(13,21,25,7));
        Frond(48,(4,39,45,15),(6,35,44,13),(7,34,43,12),(8,33,43,10),(9,32,42,10),(10,29,41,9),(12,24,35,8),(14,22,27,7));
        Frond(48,(10,10,20,6),(11,8,24,7),(13,6,23,7),(14,6,15,5),(15,6,6.25f,4));
        Frond(48,(10,27,36,6),(11,24,39,7),(13,23,37,7),(14,27,34,6),(15,30,31,5));
        // These two fall in front of the trunk. Keep the slits beside
        // both stems open all the way down to the drooping tips.
        Frond(48,(12,21,25,7),(14,18,24,5),(17,17,23,3),(18,16,23,2),(22,16,22,1),(24,18,21,1),(25,18,20,1),(26,19,20,1));
        Frond(48,(13,22,26,7),(15,23,29,5),(18,23,31,3),(21,24,31,2),(22,26,31,1.5f),(23,28,31,1),(24,30,31,1));
    }
}
