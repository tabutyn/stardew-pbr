namespace StardewPBR;

internal sealed partial class Builder
{
    // The two side views have flared front feet and a turned post
    // with a narrow neck. The front sketch has square feet, two
    // finials and a recessed panel between the posts.
    void DiningChair(Design id)
    {
        bool stool=id==Design.RoomCushionStool,front=id==Design.RoomChairFront;
        bool side=!stool && !front,mirror=id==Design.RoomChairRight;
        float low=stool?3:4,seat=stool?6.875f:8.25f;
        float near=stool?1.25f:1,far=stool?7.5f:10;
        void Part(float l,float r,float f,float b,float bottom,float top)=>
            Box(mirror?16-r:l,mirror?16-l:r,f,b,bottom,top);
        foreach(float x in new[]{1f,12})
        {
            float inboard=side?x==1?1:-1:0;
            Box(x,x+3,1,side?1.9f:3,0,side?1.25f:low+.5f);
            if(side)Box(x+inboard,x+inboard+3,1.75f,3.75f,1.25f,low+.5f);
            Box(x+inboard,x+inboard+3,far-2,far,0,low+.5f);
        }
        float margin=side?2:1;
        Box(margin,16-margin,near,far,low,seat-1.5f);

        // Both seams roll down into the rails. The cushion is a
        // little narrower beside the post and rises in the middle.
        float lip=stool?1.5f:side?.375f:1,back=stool?9:10.625f;
        float left=side && !mirror?5:1,right=side && mirror?11:15;
        Extrude(lip,back,stool?4:6,0,
            new[]{(left,seat-1),(left+1,seat-.5f),(left+2,seat),(right-2,seat),(right-1,seat-.5f),(right,seat-1)},
            backAt:x=>back-Math.Max(0,2-Math.Min(x-left,right-x))*.5f+
                (side && (mirror?x>=right-2:x<=left+2)?.25f:0));
        if(stool)return;
        if(front)
        {
            foreach(float x in new[]{1f,11})
            {
                Box(x,x+4,8.5f,11,5,17);
                Box(x+1,x+3,9,11,17,18);
            }
            Box(5,11,9,10.75f,8,16.25f);
            Box(5,11,8.5f,9,14,15.25f);
            Box(5,11,8.5f,9,9,10);
            return;
        }
        Part(1,5,1,3.5f,6,18.25f);
        Part(2,4,1.5f,3.5f,18.25f,19);
        Part(1,5,3.5f,9,12,17);
        Part(1,5,8.5f,11,6,15);
        Part(2,4,9,11,15,18);
        Part(1,5,9,11,18,18.25f);
        Part(2,4,9,11,18.25f,19);
        Part(1.625f,4.375f,3.5f,9,9,12);
    }

    void WoodStool()
    {
        foreach(float x in new[]{3f,10})
        foreach(float d in new[]{1f,6})
        {
            Box(x+1,x+3,d,d+2,0,1);
            Box(x,x+4,d+.25f,d+2.5f,1,5.25f);
        }
        Box(3,14,1,8,4,6);
        Extrude(1.75f,9,5.25f,0,new[]{(2f,6.25f),(3,6.75f),(4.75f,6.75f),(5,7f),
            (12,7f),(12.25f,6.75f),(14,6.75f),(15,6.25f)},
            backAt:x=>x is <3 or >14?7.5f:x is <5 or >12?8.25f:9);
    }
}
