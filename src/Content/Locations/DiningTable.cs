namespace StardewPBR;

internal sealed partial class Builder
{
    // The first painted row of the far lip is 11. Ten pixels of
    // elevation carry it onto the floor behind the place settings.
    // The recessed rail and the narrower feet stay below that top.
    void DiningTable(int depth)
    {
        Extrude(0,depth,8,0,new[]{(2f,10f),(3,10),(47,10),(48,10)},
            backAt:x=>x is 2 or 48?depth-1.5f:depth);
        Box(3,47,0,2,7,8);
        foreach(float x in new[]{3f,43})
        {
            Box(x,x+4,1,4,0,8);
            Box(x+1,x+3,0,1,0,2);
            Box(x,x+4,depth-5,depth-2,0,8);
            Box(x,x+4,4,depth-5,7,8);
        }
    }
    // The two pairs of mats differ in width, cup placement and the
    // side of the meal occupied by the small roll.
    void PlaceSetting(bool rose,bool roll)
    {
        float center=rose?7.5f:8.5f,half=roll?4.5f:5.5f;
        float l=center-half,r=center+half;
        float Inset(float x)=>x==l || x==r?1.25f:0;
        Extrude(1,14.75f,0,0,new[]{(l,.25f),(l+1,.25f),(r-1,.25f),(r,.25f)},
            frontAt:x=>1+Inset(x),backAt:x=>14.75f-Inset(x));
        float cup=roll?11.75f:2.5f;
        Box(center-2,center+2,cup-1,cup+1,.25f,1.125f);
        float plate=roll?8:8.5f;
        Turn(center,plate,roll?2.75f:3.75f,3,12,(.25f,.6f),(.75f,1),(1,1),(1,.78f),(.75f,.6f));
        if(!roll)return;
        float side=rose?13:3;
        Vase(new VesselCourse[]{new(0,side,2,3,2,4),new(.75f,side,2,3,2.125f),
            new(1.875f,side,1.875f,3,2),new(2.5f,side,1.25f,3,1.25f)},3,12);
    }

    void ServingBowl()
    {
        // Glazed rim surrounding a recessed centre. The two thin
        // utensils rest separately beside the bowl.
        Vase(new VesselCourse[]{
            new(0,6.5f,3.5f,8.35f,2.25f,2.5f),new(.75f,6.5f,4.25f,8.25f,2.75f),
            new(2.75f,6.5f,4.625f,8.5f,4),new(3.5f,6.5f,4.625f,8.5f,4),
            new(3.5f,6.5f,3.875f,8.5f,3.5f),new(2.5f,6.5f,3.5f,8.5f,3),
            new(2,6.5f,3,8.5f,2.5f)},4,16);
        foreach(int x in new[]{10,12})Box(x,x+1,3,5.625f,0,.375f);
    }
}
