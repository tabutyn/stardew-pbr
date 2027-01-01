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

    // The chair facing away shows the centre of the carved back
    // between the two pegs and a narrow strip of seat behind it.
    void NorthChair()
    {
        foreach(int x in new[]{1,12})
        {
            Box(x,x+3,1,3,0,19);
            Box(x,x+3,9,11,0,6);
            int peg=x==1?2:12;
            Box(peg,peg+2,1.25f,3,19,20);
        }
        Box(4,12,1,3,6,19);
        Box(5,11,.75f,1,10,16);
        Box(6,10,1,3,19,20);
        Box(1,15,1,11,5,7);
        Across(1,15,7,(3,7.75f),(5,8.25f),(9,8.25f),(11,7.5f));
    }

    // Both drawings look across the seat, with the arm rolls at
    // different depths. The outer back sweeps up behind the piping.
    // A repeat adds a seat between the same two rounded ends.
    // The buttons and stitching stay in the original seat panels.
    void TuftedSofa(int width)
    {
        int span=width+1;
        foreach(int x in new[]{9,span-12})
        {
            Box(x,x+3,2,5,0,4);
            Box(x,x+3,11,14,0,4);
        }
        Box(8,span-8,1,14,3,6);
        Roof(10,14,5,(8,11),(9,12.75f),(12,13.5f),(16,14.625f),(span-16,14.625f),
            (span-12,13.5f),(span-9,12.75f),(span-8,11));
        int count=width/16;
        float pitch=(span-18f)/count;
        for(int i=0;i<count;i++)
        {
            float x=9+pitch*i,end=x+pitch;
            Roof(1.25f,11,6,(x,7),(x+1,7.875f),(end-1,7.875f),(end,7));
            Roof(9,15,7,(x,11.875f),(x+1,12),(x+3,i==0?12.5f:i==count-1?13:14),
                (end-3,i==count-1?12.5f:i==0?13:14),(end-1,12),(end,11.875f));
        }
        void Arm(bool reverse)
        {
            float U(float x)=>reverse?span-x:x;
            var section=new (float X,float Z)[]{(1,10),(2,11),(3,11.75f),(5,12),(7,11.5f),(9,11),(10,10)};
            var lower=new (float X,float Z)[]{(1,8),(2,7.5f),(3,7),(5,6.75f),(7,4.5f),(9,3),(10,3)};
            var hull=section.Select(k=>(U(k.X),k.Z)).ToArray();
            if(reverse){Array.Reverse(hull);Array.Reverse(lower);}
            Extrude(1,14,3,0,hull,frontAt:x=>U(x)<2?2.75f:U(x)<3?1.75f:1,
                backAt:x=>U(x) switch {1=>4,2=>6,3=>8.75f,5=>10.5f,7=>13,_=>14},underside:lower);
        }
        Arm(false);
        Arm(true);
    }

    void RolledSettee(bool mirror)
    {
        int start=faces.Count;
        foreach(float x in new[]{4,25})
        foreach(float d in new[]{1,19})Box(x,x+3,d,d+3,0,5);
        Box(3,29,1,22,3,9);
        Box(2,30,1,22,5,9.25f);
        Box(28,30,1,22,4,5);
        Box(30,31,1,21,5,9);
        Box(2,30,1,2,9,10);
        Roof(4,20,9,(2,10),(3,11),(5,11.5f),(18,11.5f),(24,10.5f));
        Box(3,22,4,6,9.25f,10);
        Box(3,22,18,20,9.25f,10);

        // Front and rear rolled ends narrow where they meet the base.
        Box(2,28,1,4,8,11);
        Extrude(0,4,10,0,new[]{(0f,11f),(1,11),(2,12),(21,12),(26,13)},
            frontAt:x=>x<1?2.375f:1);
        Box(3,28,20,23,8,12);
        // Raised crest of the far end, then the tall side bolster.
        Extrude(20,24,12,0,new[]{(1f,12.75f),(2,13.875f),(3,13.875f),(16,13.875f),(17,14.625f),(19,15),
            (20,15.625f),(22,16.5f),(24,17.625f),(28,18),(29,17.625f),(30,16.625f),(31,15.875f)},
            frontAt:x=>x<=2?20.75f:20);
        Roof(1,23,8,(22,13),(24,16),(26,18),(28,18.75f),(30,18),(31,16));
        Roof(5,19,11,(19,11.5f),(22,15),(24,16.5f));
        if(!mirror)return;
        static System.Numerics.Vector3 Flip(System.Numerics.Vector3 p)=>new(32-p.X,p.Y,p.Z);
        for(int i=start;i<faces.Count;i++)
        {
            var (a,b,c,n)=faces[i];
            faces[i]=(Flip(a),Flip(c),Flip(b),new(-n.X,n.Y,n.Z));
        }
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
