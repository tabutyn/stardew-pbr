using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    // Board tips just pass the edge of the deck. The two moorings
    // have different crowns, one clipped by the heavier post on its left.
    void PierEdge(bool cleat)
    {
        void Tip(int left,int right,float reach=.5f)=>Box(left,right,0,reach,0,.5f);
        if(cleat)
        {
            Tip(0,4,1.5f);Tip(4,12);Tip(12,18,1.5f);Tip(18,23);
            Box(25,32,0,2,0,1);
            Box(26,32,0,2,1,2);
            Box(27,31,0,2,2,3);
        }
        else
        {
            Tip(0,1);Tip(21,27);Tip(35,41);Tip(42,48);Tip(56,63);
            Box(6,14,0,1.5f,0,.5f);
            Box(7,13,0,1.5f,.5f,1.5f);
            Box(8,12,0,1.5f,1.5f,2.5f);
        }
    }

    // The two side feet are painted with the outer plank ends.
    // Fold their narrow extensions onto the deck. The top corners of
    // the ticket housing step in above the coin plate and access door.
    void TicketMachine()
    {
        Box(16,32,1,7,0,20);
        Box(17,31,1,7,20,21);
        Box(18,30,1,7,21,22);
        Box(16,32,0,2,0,2);
        Box(18,30,.375f,1,2,12);
        Box(26,27,0,.375f,5,9);
        Box(18,24,0,1,13,19);
        foreach(int x in new[]{26,28})
            foreach(int z in new[]{15,17})Box(x,x+1,0,1,z,z+1);
        foreach(int x in new[]{14,32})
        {
            Box(x,x+2,0,3,0,10);
            Box(x==14?15:32,x==14?16:33,0,3,10,11);
        }
        Box(0,1,0,2.5f,0,.5f);
        Box(1,8,0,.5f,0,.5f);
        Box(8,14,0,1.5f,0,.5f);
        Box(34,35,0,.5f,0,.5f);
        Box(43,48,0,.5f,0,.5f);
    }

    // The rear edge starts at row 5. With the base against the
    // wall one tile back, that leaves eleven pixels of rise. The
    // front three pixels of the slab are the finished wooden lip.
    const int Worktop=11;
    void Cooktop(Design design)
    {
        bool oven=design==Design.RoomRange;
        Box(0,16,0,16,0,1);
        Box(0,16,1,16,1,10);
        if(design==Design.RoomDrawers)
        {
            foreach(int z in new[]{1,5})
            {
                Box(1,15,.5f,1,z,z+3.875f);
                Box(5,11,0,.5f,z+2,z+3);
            }
        }
        else
        {
            Box(1,15,.5f,1,1,9);
            if(oven)
            {
                Box(3,13,0,.5f,2,6);
                Box(2,14,0,.5f,7,8);
            }
            else Box(11,12,0,.5f,3,7);
        }
        if(design==Design.RoomSink)
        {
            // The basin is cut into the worktop. The upper cabinet
            // has a stepped sill above the two clear corner pixels.
            Box(0,2,0,15,10,Worktop);
            Box(14,16,0,16,10,Worktop);
            Box(2,14,0,2,10,Worktop);
            Box(2,14,9,16,10,Worktop);
            Box(2,14,2,9,10,10.125f);
            foreach(int x in new[]{4,10})Box(x,x+2,10,12,Worktop,13);
            Box(7,9,10,11,Worktop,15);
            Box(7,9,7,10,14,15);
            Box(7,9,7,8,13,14);
            Box(0,16,10,16,21,32);
            Box(0,1,8,16,20,21);
            Box(1,2,7,16,20,21);
            Box(2,16,6,16,20,21);
            foreach(int x in new[]{0,8})Box(x+.0625f,x+7.9375f,9,10,21,36);
            foreach(int x in new[]{5,10})Box(x,x+1,8,9,26,30);
            Box(0,16,10,12,32,36);
            return;
        }
        if(design==Design.RoomCupboard)
        {
            Box(0,16,0,15,10,Worktop);
            Box(1,16,15,16,10,Worktop);
        }
        else Box(0,16,0,16,10,Worktop);
        if(oven)
        {
            foreach(int x in new[]{4,12})
            foreach(int d in new[]{5,10})
            {
                Turn(x,d,2.6f,2.2f,12,(11,.92f),(11.5f,1),(11.5f,.54f),(11.25f,.54f));
                Box(x-3,x+3,d-.5f,d+.5f,11.5f,12);
            }
            Box(0,16,14,16,11,12);
            foreach(int x in new[]{3,6,9,12})Box(x,x+1,13,14,11,12);
        }
        if(design==Design.RoomDrawers)
        {
            Box(2,14,4,11,11,12);
            Box(2,14,10,11,12,13);
            foreach(int x in new[]{2,13})Box(x,x+1,4,10,12,13);
            foreach(int x in new[]{6,8,10})Turn(x,8,1,1,8,(12,.7f),(13,1),(14,.64f));
        }
    }

    void EnamelFridge()
    {
        Box(0,13,0,16,0,1);
        Box(13,15,1,16,0,1);
        Box(0,16,2,16,1,18);
        Box(0,15,2,16,18,28);
        Box(15,16,2,6,18,28);
        Box(0,16,1,2,1,13);
        Box(0,16,1,2,14,28);
        foreach(int z in new[]{9,17})Box(13,14,0,1,z,z+4);
        // The bottle stands in the recess below the stepped header.
        Turn(6,5,1.6f,1.6f,10,(28,.9f),(29,1),(32,1),(33,.5f),(35,.5f));
        Box(0,15,9,16,28,30);
        Box(0,14,11,16,30,31);
        Box(0,12,11,16,31,32);
        Box(0,15,9,11,30,35);
        Box(1,14,8,9,30,34);
    }

    void WallBooks()
    {
        // Rounded one-pixel corners around the open, divided case.
        Box(5,28,5,6,4,22);
        Box(5,28,0,5,3,5);
        Box(5,28,0,5,20,22);
        foreach(int x in new[]{4,28})Box(x,x+1,0,6,4,21);
        Box(5,28,0,5,11,12);
        Box(15,17,0,5,5,20);
        foreach(int z in new[]{5,12})
        foreach(int x in new[]{6,8,11,13,17,20,22,25})
            Box(x,x+1.85f,1+(x%3)*.4f,5,z,z+5+(x+z)%2);
    }

    void WallVials()
    {
        Box(2,31,0,6,3,5);
        foreach(int x in new[]{1,31})Box(x,x+1,0,5,4,5);
        Box(3,30,5,6,5,6);
        foreach(int x in new[]{4,7,10,13,16,19,23,26,27})
        {
            Box(x-1,x+2,1,5,5,7);
            Box(x,x+2,2,5,7,8);
        }
    }

    void DishRack()
    {
        // The china rack has clear margins on all four sides. Its two
        // shelves are open in front, with a thin liner behind the dishes.
        Box(5,28,7,8,1,20);
        Box(4,6,3,7,1,20);
        Box(26,29,3,7,1,20);
        foreach(int x in new[]{4,28})Box(x,x+1,7,8,1,19);
        Box(5,28,3,8,0,1);
        Box(6,26,3,7,10,11);
        Box(6,26,3,7,18,20);
        foreach(var (x,z) in new[]{(11,1),(21,11)})
        {
            for(int i=0;i<3;i++)
                Turn(x,5,4,2,12,(z+2*i, .76f),(z+2*i+1.8f,1));
        }
        foreach(int x in new[]{8,12})Turn(x,5,1.65f,1.65f,8,(11,.9f),(15,1),(16,.65f));
        foreach(int x in new[]{18,22,25})
            Turn(x,5,1.35f,1.35f,8,(1,.8f),(4,1),(6,.55f),(7,.55f));
    }

    void CounterTins()
    {
        // The front tin sits three pixels nearer. Both have a
        // rolled lip and a narrower, rounded foot.
        foreach(var (x,d) in new[]{(4.5f,7.125f),(10.5f,4.125f)})
        {
            Vase(new VesselCourse[]{
                new(0,x,2.75f,d,3),new(1,x,3.5f,d,3.25f,2.35f),new(5.5f,x,3.5f,d,3),
                new(5.5f,x,3.625f,d,3.125f),new(6,x,3.625f,d,3.125f,2.5f),
                new(6,x,2.5f,d,2.25f),new(5.625f,x,2.5f,d,2.25f)},5,16);
        }
    }

    void SupperPlate()
    {
        Vase(new VesselCourse[]{
            new(0,8.5f,4,6.5f,3),new(.75f,8.5f,6.5f,6.5f,5.25f),
            new(1.25f,8.5f,6.5f,6.5f,5.25f),new(1.25f,8.5f,5,6.5f,4.25f),
            new(1,8.5f,4.25f,6.5f,3)},3,24);
        Turn(8.5f,6.5f,4.2f,2.8f,12,(1,.9f),(1.75f,1),(2.5f,.8f));
    }

    void CoffeeCup()
    {
        Turn(10,4.875f,2,2,12,(0,.9f),(.625f,1),(2.875f,1),(3,1),(3,.72f),(2.375f,.72f));
        // Both lugs meet the body. The opening between them stays clear.
        Box(11.75f,13,4,4.5f,.25f,.875f);
        Box(11.75f,13,4,4.875f,2.625f,3);
        Box(13,14,4.125f,4.75f,.875f,2.625f);
    }

    void WasteBin()
    {
        // The rolled lip occupies rows 12..21. The black patch
        // between those arcs is the visible inside of the bin.
        VesselCourse[] shape={
            new(0,8,5.85f,5.625f,5,2.425f),new(2.5f,8,6.1f,6,5.25f,2.2f),
            new(4.125f,8,7.025f,5.875f,5.875f,2.25f),new(8,8,6.9f,7,5),
            new(8,8,7,7,5),new(9,8,7,7,4.375f,2.4f),
            new(9,8,5.8f,7,3.6f,2.4f),new(1,8,4.9f,5.625f,3.7f)
        };
        Vase(shape,shape.Length-2,16);
    }

    void Tuner()
    {
        Box(3,13,2,6,0,6);
        Box(2,14,3,5,0,6);
        Box(3,8,2,3,1,5);
        Box(9,13,2,3,3,5);
        foreach(int x in new[]{10,12})Box(x,x+1,2,3,1,2);
        var mount=P(9.5f,6,6);
        Beam(P(5.5f,6,9.5f),mount,.26f,.31f);
        Beam(P(13.5f,6,9.5f),mount,.26f,.31f);
    }

    void TableLamp()
    {
        VesselCourse[] lamp={
            new(0,9.5f,3.5f,4.5f,3.5f),new(3,9.5f,3.5f,4.5f,3.5f),new(4,9.5f,3,4.5f,3),
            new(4,9.5f,5.25f,4.625f,3.5f,1.875f),new(5.5f,9.5f,5.5f,4.5f,3.5f),
            new(9,9.5f,2.25f,4.5f,1.5f),new(9.5f,9.5f,1.5f,4.5f,1)
        };
        Vase(lamp,lamp.Length,16);
    }

    void SaplingPot()
    {
        VesselCourse[] pot={
            new(0,8.375f,3.875f,4.5f,2.625f,2.125f),new(3.5f,8.625f,5.125f,4.25f,3.375f,2.25f),
            new(3.5f,8.5f,5.5f,4.5f,3),new(4.5f,8.5f,5.5f,4.625f,3),
            new(4.5f,8.5f,4.5f,4.625f,2.5f),new(4,8.5f,4.5f,4.625f,2.5f)
        };
        Vase(pot,pot.Length-2,16);
        DisplayRod(P(8.5f,4.5f,4),P(8.5f,4.5f,8.25f),.38f,.38f);
        Frond(16,(1,5,8,5),(2,6,8,5),(3,8,9,4.5f));
        Frond(16,(1,9,12,5),(2,9,11,5),(3,8,9,4.5f));
    }

    // Size each pair of covers separately from the recessed pages.
    // The lower volumes project one corner further than the other.
    void BookStack(Design design)
    {
        void Book(int l,int r,int front,int back,int low,int high,bool right=false,bool left=false)
        {
            void Cover(float z)
            {
                Box(l+(left?1:0),r-(right?1:0),front,back,z,z+.25f);
                if(left)Box(l,l+1,front,back-1,z,z+.25f);
                if(right)Box(r-1,r,front+1,back,z,z+.25f);
            }
            Cover(low);Cover(high-.25f);
            Box(l+.375f,r-.375f,front+.375f,back-.375f,low+.25f,high-.25f);
        }
        if(design==Design.RoomRedBooks)
        {
            Book(3,15,3,9,0,2,right:true);
            Book(4,14,3,9,2,4);
            Book(5,14,4,9,4,5);
            Book(7,13,4,9,5,7);
        }
        else if(design==Design.RoomAmberBooks)
        {
            Book(2,14,3,9,0,2,right:true,left:true);
            Book(3,13,3,8,2,5);
            Book(4,13,4,8,5,6);
            Book(4,10,5,9,6,7);
        }
        else
        {
            Book(1,16,3,8,0,2);
            Book(3,15,3,7,2,4);
            Book(4,15,4,7,4,6);
            Book(5,15,5,8,6,7);
            Book(7,14,5,8,7,8);
        }
    }

    void OpenVolume()
    {
        // Each spread bends up at the spine. The rear corners recede
        // to the left, with a longer right edge on the open cover.
        Vector3[] Edge(float x,float d)
        {
            Vector3 At(float u,float h)=>P(u,d,h);
            return new[]{At(x,0),At(x+3.5f,.25f),At(x+5.5f,1.375f),At(x+7.5f,.25f),At(x+11,0)};
        }
        var front=Edge(3,4);
        front[0]+=Vector3.UnitX*.125f;
        front[^1]+=Vector3.UnitX;
        var back=Edge(.75f,10.5f);
        back[1]-=Vector3.UnitY*.5f;
        back[3]-=Vector3.UnitY*.5f;
        var up=Vector3.UnitZ*1.375f;
        for(int i=1;i<front.Length;i++)
        {
            var p=front[i-1];var q=front[i];var s=back[i-1];var t=back[i];
            Quad(p,q,t,s,-Vector3.UnitZ);Quad(p+up,q+up,t+up,s+up,Vector3.UnitZ);
            Quad(p,q,q+up,p+up,Vector3.UnitY);Quad(s,t,t+up,s+up,-Vector3.UnitY);
            if(i==1)Quad(p,s,s+up,p+up,-Vector3.UnitX);
            if(i==front.Length-1)Quad(q,t,t+up,q+up,Vector3.UnitX);
        }
    }

    void CorkBottles(Design design)
    {
        // The same seven-pixel bottle appears on its own and in pairs,
        // with each bottle offset in depth on its supporting surface.
        void Flask(float x,float d)=>Vase(new VesselCourse[]{
            new(0,x,2.5f,d,2.25f),new(1,x,3.5f,d,2.5f,2.5f),
            new(2.875f,x,3.5f,d,2.5f,2.5f),new(3.25f,x,2.375f,d,2),
            new(3.25f,x,2.5f,d,2),new(4,x,2.5f,d,2),
            new(4,x,1.625f,d,1.5f),new(5,x,1.625f,d,1.5f)},7,16);
        if(design==Design.RoomFlask)Flask(8.5f,5.375f);
        else
        {
            Flask(4.5f,6.375f);
            Flask(12.5f,design==Design.RoomBlueBottles?9.375f:5.375f);
        }
    }

    void LibraryPalm()
    {
        Vase(new VesselCourse[]{
            new(0,9,3.875f,6,4,3.75f),new(1.5f,9,4.875f,5.625f,4.125f,4),
            new(3,9,4.75f,5.5f,4.25f,2),new(3,9,5,5.5f,4.375f,2),
            new(4,9,5,5.25f,4),new(4,9,4,5.25f,3.5f),new(3.75f,9,4,5.25f,3.5f)},5,24);
        // Leaves fan out from one crown. Each section measures both
        // edges of the leaf in the drawing and the rise of its midrib.
        void Frond(params (float Left,float Right,float Row,float Rise)[] sections)
        {
            var l=P(9,6,3.75f);var r=l;var vein=l;
            foreach(var (a,b,row,h) in sections)
            {
                var nextL=P(a,16-row-h,h);var nextR=P(b,16-row-h,h);
                var mid=P((a+b)*.5f,16-row-h-.375f,h+.375f);
                if(l==r) { Tri(l,nextL,mid,Vector3.UnitZ);Tri(l,mid,nextR,Vector3.UnitZ); }
                else
                {
                    Quad(l,nextL,mid,vein,Vector3.UnitZ);
                    Quad(vein,mid,nextR,r,Vector3.UnitZ);
                }
                l=nextL;r=nextR;vein=mid;
            }
        }
        Frond((5,10,3,6),(4,8,2.875f,5.5f),(4,8,2,5));
        Frond((8,12,4.125f,6.5f),(8,15,4,6.5f),(11,14,2.875f,6),(11,14,2,5.5f));
        Frond((5,13,4,7),(6,12,3,7.5f));
        foreach(bool left in new[]{false,true})
        {
            (float,float,float,float) Pair(float a,float b,float row,float h)=>
                left?(a,b,row,h):(18-b,18-a,row,h);
            Frond(Pair(5.125f,9,4,7.25f),Pair(5,9,5,7),Pair(2.25f,7,7,6),Pair(2,3.75f,8.75f,5),Pair(2,3,10,4));
            Frond(Pair(6,9,5,7),Pair(5,8,8,6),Pair(5,6,11,3.5f));
        }
    }

    void Letter()
    {
        var a=P(3.75f,5.25f,0);var b=P(10.75f,1.75f,0);var c=P(15.5f,10.75f,0);var d=P(8.25f,14,0);
        var up=Vector3.UnitZ*.25f;
        Quad(a,b,c,d,-Vector3.UnitZ);Quad(a+up,b+up,c+up,d+up,Vector3.UnitZ);
        Quad(a,b,b+up,a+up,Vector3.UnitY);Quad(b,c,c+up,b+up,Vector3.UnitX);
        Quad(c,d,d+up,c+up,-Vector3.UnitY);Quad(d,a,a+up,d+up,-Vector3.UnitX);
    }

    void Nightstand()
    {
        foreach(int x in new[]{1,13})
        foreach(int d in new[]{1,9})Box(x==1?1:12,x==1?4:15,d,d+2,0,4);
        Box(1,15,0,12,4,5);
        Box(0,16,.875f,12,5,11);
        Box(0,16,0,.875f,5,6);
        Box(1,15,.5f,.875f,6,10);
        Box(7,9,0,.5f,7,9);
        Box(0,16,0,11,11,12);
    }
}

// Keep decals on the cabinet doors. Other planes draw their
// material from clean patches in the same source drawing.
internal static partial class RoomFinish
{
    internal static uint Sample(Cutout art,Design design,Vector3 point,Vector3 normal)
    {
        if(design==Design.RoomCompactKitchen)return FarmKitchen.Paint(art,design,point,normal);
        point-=normal*.01f;
        int x=(int)point.X,d=(int)-point.Y,z=(int)point.Z;
        bool front=normal.Y>.95f,top=normal.Z>.95f;
        uint Ink(int i,int j)=>art.Pixel(art.X-art.Width/2+i,art.Y-art.Height+j);
        switch(design)
        {
            case Design.RoomStoneLectern:
                return z>=5?Ink(Math.Clamp(x,3,12),Math.Clamp(31-z-d,11,24)):
                    Ink(Math.Clamp(x,0,15),top?27:31-z);
            case Design.RoomParchment:
                // Read the writing on the upper face, even along the curl.
                return normal.Z>0?0:Ink(7,10);
            case Design.RoomWalnutBed:
                if(d>=30)return front && z>=9?0:Ink(Math.Clamp(x,1,30),7);
                if(d<3)return front?0:Ink(Math.Clamp(x,1,30),z<5?39:36);
                if(z>=9 && d>=21)return Ink(Math.Clamp(x,10,21),12);
                if(z<8)return Ink(1,39);
                return top?0:Ink(Math.Clamp(x,3,28),25);
            case Design.RoomUprightPiano:
                if(d<9)return top || front?0:Ink(25,z<3?43:38);
                if(front || top && z is >=10 and <=18)return 0;
                if(top && z>=25)return Ink(Math.Clamp(x,6,57),8);
                return Ink(x<32?6:57,z<7?32:17);
            case Design.RoomOakSeat:
                if(top || front)return 0;
                return Ink(13,z<6?23:8);
            case Design.RoomLetterDesk:
            case Design.RoomPottedDesk:
            case Design.RoomPlantStand:
                if(top || front)return 0;
                return Ink(2,z<10?27:19);
            case Design.RoomSwitchboard:
                if(top)return Ink(Math.Clamp(x,1,44),x<31?34:15);
                if(!front)return Ink(x<31?2:32,z<10?54:40);
                return Ink(Math.Clamp(x,0,45),Math.Clamp(61-z,x<31?36:20,61));
            case Design.RoomDamagedDisplay:
                return DisplayPaint(art,x,d,z,front,top);
            case Design.RoomWreckFront:
            case Design.RoomWreckLong:
                if(top)return Ink(x,z>=13?Math.Clamp(17-d,10,16):29);
                return Ink(front?x:2,z>=12?17:31-z);
            case Design.RoomWreckLeft:
            case Design.RoomWreckRight:
                if(x is >=10 and <22)return Ink(top?x:12,top?Math.Clamp(art.Height-17-d,20,art.Height-17):art.Height-1-z);
                return Ink(x,top?Math.Clamp(art.Height-17-d,21,art.Height-17):art.Height-1-2*z);
            case Design.RoomEnamelBin:
                if(top)return Ink(Math.Clamp(x,6,25),z>=9?2:12);
                return Ink(Math.Clamp(x,1,30),z>13?20:Math.Clamp(31-z,22,31));
            case Design.RoomConsoleDesk:
                if(z<8)return Ink(x<32?10:62,31-z);
                if(z<10 && !top)return Ink(x,31-z);
                if(z>=10 && x is >=26 and <47 && d>=3)return Ink(x,20-d);
                return Ink(x,21-d);
            case Design.RoomLounge:
                // The lower back hides the nearer seat in the painting.
                // Borrow its matching cushion and tufting from the mate.
                bool near=d<25;
                if((near?d<=10:d>=47) && z>=10)
                {
                    if(normal.Z>.4f)return Ink(Math.Clamp(x,13,22),near?43:4);
                    if(near?normal.Y<-.4f:normal.Y>.4f)
                        return Ink(Math.Clamp(x,10,24),Math.Clamp((near?39:33)-z,6,23));
                    return Ink(Math.Clamp(x,10,27),Math.Clamp(74-z,48,71));
                }
                if(top && z>=11)return Ink(4,25);
                if(z<7 && !top)return Ink(13+Math.Clamp(x/3,0,9),77-z);
                if(top && near)return Ink(Math.Clamp(x,6,15),Math.Clamp(d+17,28,36));
                if(Math.Abs(normal.X)>.75f)return Ink(16,64-z%8);
                return 0;
            case Design.RoomPrizeMachine:
                if(z>=34)return front?Ink(Math.Clamp(x,11,25),Math.Clamp(54-z,8,21)):Ink(14,11);
                if(z>=31)return Ink(x<18?8:28,top && d is >=2 and <=14 && x is >=7 and <30?16:14);
                if(z>=16)return Ink(front?x:x<18?7:29,Math.Clamp(62-z,22,46));
                return Ink(front?x:x<18?6:30,63-z);
            case Design.RoomRedSale:
            case Design.RoomGreenSale:
            case Design.RoomOrangeSale:
            case Design.RoomPurpleSale:
                if(top || z>=9)return 0;
                return Ink(front?Math.Clamp(x,5,26):x<16?5:26,31-z);
            case Design.RoomFruitRack:
                if(top || z>=10)return 0;
                if(z<5)return Ink(x<40?3:76,46-z);
                if(front)return Ink(x,46-z);
                return Ink(23,z>=8?38:41);
            case Design.RoomReels:
            case Design.RoomCherryReels:
                if(x>=14 || z>=15 || front && (z<10 || d<=4))return 0;
                if(top && z is 11 or 15)return 0;
                return Ink(d<4?1:12,z>=10?7:25);
            case Design.RoomTokenMachine:
                if(front || top && z<14)return 0;
                return Ink(d==3?2:8,z>11?6:25);
            case Design.RoomCardTable:
                if(top && z>=10 || front && d<=2)return 0;
                return Ink(Math.Clamp(d+5,4,42),z>=8?37:z>=3?40:42);
            case Design.RoomCardSeat:
                if(z<2)return Ink(5,14);
                return normal.Z>0?0:Ink(10,11);
            case Design.RoomGymBank:
            case Design.RoomPoolBank:
                if(top || front)return 0;
                if(x is 0 or 1 or 31)return Ink(x==31?31:1,27);
                if(z<3)return Ink(x<10?4:28,art.Height-3);
                if(d%16 is 0 or 15 || z==14)return Ink(3,6);
                return Ink(x<16?6:21,art.Height-12);
            case Design.RoomPress:
                if(front || top)return 0;
                if(z>=17)return Ink(x<13?7:x>=36?39:14,6);
                if(x is >=17 and <31 && z>=7)return Ink(18,23);
                return x>=39?Ink(44,18):x<12?Ink(7,26):Ink(15,19);
            case Design.RoomChangingBooth:
                if(z>=29)return top?0:Ink(Math.Clamp(x,0,47),46);
                if(front)return 0;
                return Ink(x<24?6:40,79-z);
            case Design.RoomShowerBench:
                if(z<5)return Ink(x<8?3:13,28);
                return top?0:Ink(7,24);
            case Design.RoomBathDoor:
                if(front && d==0)return 0;
                if(top && z>=31)return Ink(x,d>=7?4:6-d);
                return Ink(2,z>=34?8:20);
            case Design.RoomBasin:
            case Design.RoomLitBasin:
                if(z>=11 || top || front)return 0;
                return Ink(8,z>=6?31:38);
            case Design.RoomVanity:
                if(d>=30 && z>=5)return 0;
                if(d>=16)return top || front?0:Ink(6,z<2?60:57);
                if(z<5)return Ink(x%32<8?36:44,73);
                return top?0:Ink(Math.Clamp(x%32,3,13)+32,z>=8?64:69);
            case Design.RoomBathStool:
                if(z<5)return Ink(x<8?4:12,27);
                return top?0:Ink(Math.Clamp(x,3,13),z>=8?18:23);
            case Design.RoomSpiceShelf:
            case Design.RoomProduceShelf:
            case Design.RoomPantryShelf:
                if(z>=24)
                {
                    if(front || top)return 0;
                    return x<10?Ink(5,14):x<16?Ink(12,z>30?9:16):Ink(x<28?18:30,14);
                }
                if(front)return 0;
                if(top && z==23)return Ink(41,17);
                if(x<3 || x>=45 || d>=14)return Ink(d%3==0?1:2,28);
                if(z is 1 or 8 or 16 or 23)return Ink(2,22);
                return Ink(x,47-z);
            case Design.RoomGroceryTill:
                if(top || front)return 0;
                return z>=12?Ink(21,12):Ink(5,31-z);
            case Design.RoomColdCase:
            case Design.RoomLongColdCase:
                return ChillerPaint(art,x,d,z,top,front);
            case Design.RoomSingleAisle:
            case Design.RoomLowAisle:
            case Design.RoomShortAisle:
            case Design.RoomLongAisle:
                return AislePaint(art,x,d,z,top,front);
            case Design.RoomWallFountain:
                if(z>=8 || front || top)return 0;
                return Ink(x<24?14:33,z<=2?73:68);
            case Design.RoomBlossom:
            case Design.RoomIris:
                if(z>=9 && top || front)return 0;
                if(z<9)return Ink(6+d%3,Math.Clamp(58-z,50,58));
                return 0;
            case Design.RoomBerry:
                if(z>=5 || front)return 0;
                return Ink(3,28-z);
            case Design.RoomCitrus:
                if(z<9)return Ink(Math.Clamp(x,19,28),53+(8-z)/2);
                if(z<24)return Ink(Math.Clamp(x,22,27),37+z%7);
                return 0;
            case Design.RoomTeaTree:
                if(z<9)return Ink(Math.Clamp(x,22,26),37+z%6);
                return 0;
            case Design.RoomBroadleaf:
            case Design.RoomSpearleaf:
                if(z<7 && d>=2 && (!top || z<4))return Ink(Math.Clamp(x,3,12),Math.Clamp(30-z,24,29));
                return 0;
            case Design.RoomRubberPlant:
            case Design.RoomBirdNest:
                if(z<6 && d>=3 && !top)return Ink(Math.Clamp(x,5,12),29-z);
                return 0;
            case Design.RoomParlorPalm:
                if(z<5)return Ink(Math.Clamp(x,21,30),Math.Clamp(45-z,42,44));
                if(z==5 && (x<22 || x>28 || d<3 || d>=8))return Ink(x<26?21:30,38);
                if(z<16)return Ink(Math.Clamp(x,23,27),30+z%3);
                return 0;
            case Design.RoomPerch:
                if(z>=14)return Ink(Math.Clamp(x,5,15),top?7:8);
                if(z>=3)return Ink(x==10?10:9,14);
                return Ink(Math.Clamp(x,7,13),z==0?24:top?20:22);
            case Design.RoomWindowLadder:
                int rungRow=Math.Clamp((int)(48+point.Y-point.Z),0,46);
                if(x is >=4 and <=9)return Ink(x,rungRow);
                int postX=x<4?2:11;
                return Ink(top || front?postX:postX-1,rungRow);
            case Design.RoomOchreJar:
                if(z>=5)return Ink(Math.Clamp(x,4,11),Math.Clamp(9-d,1,5));
                return Ink(Math.Clamp(x,4,11),z>=4?6:z==0?11:11-z);
            case Design.RoomReedJar:
            case Design.RoomWovenJar:
                if(z>=10)return Ink(Math.Clamp(x,5,12),Math.Clamp(21-d,12,15));
                return Ink(Math.Clamp(x,3,13),z<2?28:Math.Clamp(27-z,17,25));
            case Design.RoomClayJar:
                if(z>=5)return Ink(Math.Clamp(x,3,9),Math.Clamp(10-d,2,5));
                return Ink(Math.Clamp(x,2,9),z>=4?6:z==0?12:11-z);
            case Design.RoomWoodStool:
                if(point.Z>5.25f)return top?Ink(Math.Clamp(x,3,13),Math.Clamp(9-d,1,8)):Ink(3,9);
                return Ink(x>=10?11:5,z==0?14:z>=4?10:13);
            case Design.RoomBrickHearth:
            case Design.RoomStoneHearth:
                if(z>=36)
                {
                    if(top)return Ink(Math.Clamp(x,6,25),Math.Clamp(16-d,0,5));
                    return Ink(front?Math.Clamp(x,6,25):8+d%16,63-z);
                }
                if(z>=33)return Ink(Math.Clamp(x,3,28),top?Math.Clamp(44-d,28,32):34);
                if(z==0)return Ink(Math.Clamp(x,0,31),top?74+(d-2)/4:77);
                if(d<4 && x<6 && z<21)return Ink(4,Math.Clamp(77-z,57,72));
                if(z<=5 && x is >=6 and <26 && d is >=8 and <14)
                    return Ink(Math.Clamp(x,9,22),Math.Clamp(71-z,65,70));
                if(normal.Y<-.9f || MathF.Abs(normal.X)>.95f && (x<1 || x>30))
                    return Ink(26+d%6,Math.Clamp(75-z,40,73));
                if(!front && x is >=5 and <=26 && d>=4 && z<24)
                    return Ink(12+d%8,Math.Clamp(67-z,50,63));
                return 0;
            case Design.RoomLongTuftedSofa:
            case Design.RoomTuftedSofa:
                if(z<3)return Ink(x<16?10:art.Width-10,29);
                if(x<9 || x>art.Width-9)
                    return Ink(x<9?Math.Clamp(x,3,8):Math.Clamp(x,art.Width-8,art.Width-3),
                        Math.Clamp(21-d,11,20));
                if(normal.Y<-.5f || d>=12)return Ink(Math.Clamp(x,10,art.Width-10),Math.Clamp(19-z,5,16));
                if(top)return Ink(x,Math.Clamp(25-d,17,24));
                return 0;
            case Design.RoomRedSettee:
            case Design.RoomCharcoalSettee:
                bool reverse=design==Design.RoomCharcoalSettee;
                uint Cloth(int u,int v)=>Ink(reverse?31-u:u,v);
                int across=reverse?31-x:x;
                if(z<3)return Cloth(across<16?5:26,45);
                if(z<9)return Cloth(Math.Clamp(across,3,28),Math.Clamp(46-z,38,42));
                if(across>=22 && z>=10)
                {
                    int piping=normal.Z>.55f?27:z>=15?26:24;
                    return Cloth(piping,Math.Clamp(33-d,10,30));
                }
                if(d<5 || d>=19)
                    return Cloth(Math.Clamp(across,2,21),normal.Z>.55f?11:z>=11?13:14);
                return Cloth(Math.Clamp(across,3,19),Math.Clamp(36-d,17,30));
            case Design.RoomChairBack:
                if(z<5)return Ink(x<8?2:13,Math.Clamp(30-z,26,30));
                if(d>=3 && z>=6)return Ink(Math.Clamp(x,2,13),top?18:21);
                return Ink(Math.Clamp(x,1,14),Math.Clamp(30-z,10,25));
            case Design.RoomChairLeft:
            case Design.RoomChairRight:
            case Design.RoomChairFront:
            case Design.RoomCushionStool:
                bool stool=design==Design.RoomCushionStool;
                bool side=design is Design.RoomChairLeft or Design.RoomChairRight;
                bool post=side?(design==Design.RoomChairLeft?x<5:x>=11):!stool && d>=9 && (x<5 || x>=11);
                if(!stool && (point.Z>8.25f || post && z>=6))
                {
                    int row=Math.Clamp((int)(32-point.Z-(side?9:11)),side?3:5,15);
                    int col=side?Math.Clamp(design==Design.RoomChairLeft?x:15-x,2,3):Math.Clamp(x,1,14);
                    return Ink(col,row);
                }
                if(point.Z>=(stool?4:6))
                {
                    if(!top && normal.Z<.5f)return Ink(8,stool?9:23);
                    if(side)
                    {
                        int u=design==Design.RoomChairLeft?x:15-x;
                        if(design==Design.RoomChairRight)u=15-Math.Clamp(u,5,14);
                        return Ink(u,Math.Clamp(24-d,15,22));
                    }
                    return Ink(Math.Clamp(x,2,13),stool?Math.Clamp(9-d,1,9):Math.Clamp(26-d,17,23));
                }
                return Ink(x<8?2:13,art.Height-(z==0?2:z>3?6:3));
            case Design.RoomPhoneHutch:
                if(z>=27 && x is >3 and <28 && d<9 && point.Z>27.01f ||
                    z is >=3 and <24 && x is >2 and <29 && d<10 && !top)return 0;
                if(top)return Ink(Math.Clamp(x,1,30),z>=32?1:z>=24?20:45);
                if(front)return 0;
                return Ink(x<16?1:29,Math.Clamp(47-z,2,46));
            case Design.RoomReadingDesk:
            case Design.RoomReadingTable:
                if(top && z>=10 || front && d==2)return 0;
                return Ink(x<art.Width/2?6:art.Width-6,z<5?43:39);
            case Design.RoomLibraryDesk:
            case Design.RoomLibraryLamp:
                if(z>=12 || top || front && d==2)return 0;
                return Ink(x<16?2:30,z>=10?18:25);
            case Design.RoomLongTable:
            case Design.RoomDiningTable:
                if(top && point.Z>9)return 0;
                if(point.Z>=7)return Ink(Math.Clamp(x,3,46),art.Height-(z>=9?10:8));
                return Ink(x<24?5:44,z==0?art.Height-1:art.Height-2-z%4);
            case Design.RoomMug:
                if(x>=12)return Ink(13,9);
                return Ink(9,top && point.Z>2.75f?6:top?8:z==0?12:10);
            case Design.RoomServingBowl:
                if(x>=10 && d<=6)return Ink(10,d<=4?12:10);
                return Ink(6,point.Z>3.25f?0:top?4:z>=2?7:9);
            case Design.RoomBlueSetting:
            case Design.RoomRoseSetting:
            case Design.RoomBlueRoll:
            case Design.RoomRoseRoll:
                if(point.Z<.24f)return 0;
                if(point.Z>1.3f)return Ink(design==Design.RoomBlueRoll?2:13,normal.Z>.4f?10:12);
                return top?0:Ink(8,6);
            case Design.RoomBoundLogs:
            case Design.RoomSplitLogs:
                if(Math.Abs(normal.Y)>.95f)
                    return Ink(Math.Clamp(x,2,13),Math.Clamp(31-z,20,30));
                if(design==Design.RoomBoundLogs && d is 1 or 3)
                    return Ink(normal.Z>.7f?8:4,normal.X>.25f?19:17);
                // The bark on the uncovered end of the long billet
                // provides the clean longitudinal grain for both sets.
                return Ink(normal.Z<0?5:normal.X>.25f?6:normal.X<-.25f?7:6+x%4,d>=6?15:14);
            case Design.RoomFilmReel:
                if(x<5 || d<12)return Ink(6,20);
                return top?Ink(Math.Clamp(x,6,15),Math.Clamp(28-d,9,14)):Ink(12,17);
            case Design.RoomProjector:
                if(x is 22 or 23 && d<10)return Ink(22,50);
                if(z<10)return Ink(x<16?4:26,50);
                if(z<13)return Ink(Math.Clamp(x,2,29),top?40:42);
                if(z==13 && top)return Ink(x<16?4:27,Math.Clamp(50-d,20,40));
                if(x<10)return Ink(6,26);
                if(d>=26)return Ink(Math.Clamp(x,13,18),14);
                if(top)return Ink(Math.Clamp(x,10,21),Math.Clamp(43-d,18,28));
                return Ink(front?Math.Clamp(x,10,21):11,Math.Clamp(51-z,27,35));
            case Design.RoomAuditoriumSeat:
                if(z>=12)
                {
                    if(top)return Ink(Math.Clamp(x,4,11),7);
                    return Ink(Math.Clamp(x,1,14),normal.Y>0?Math.Clamp(31-z,8,24):12);
                }
                if(x is <2 or >=14)return Ink(x<2?1:14,z>=9?11:21);
                if(top && z>=6)return Ink(x,10);
                return Ink(x,z<2?28:23);
            case Design.RoomPrintBaths:
                if(z>=10 && x is >=2 and <45)
                {
                    if(front)return Ink(x,16);
                    if(!top)return Ink(x,14);
                    return Ink(x,Math.Clamp(20-d,7,15));
                }
                if(top)return Ink(Math.Clamp(x,1,47),20);
                if(front)return Ink(x,Math.Clamp(31-z,21,31));
                return Ink(x is 0 or 47?0:8,z==9?20:z==0?31:24);
            case Design.RoomEnlarger:
                if(z>=27)return Ink(7,Math.Clamp(32-z,0,5));
                if(z>=23)return top?Ink(Math.Clamp(x,3,11),7):
                    Ink(Math.Clamp(x,2,12),front?Math.Clamp(36-z,9,13):8);
                if(z>=16)return d>=13?Ink(7,4):Ink(7,17);
                if(z>=11)return top?Ink(x,Math.Clamp(33-d,18,33)):Ink(x,34);
                return Ink(Math.Clamp(x,1,14),Math.Clamp(46-z,37,46));
            case Design.RoomPierCleat:
            case Design.RoomPierBollard:
                return Ink(x,Math.Clamp(15-z,12,15));
            case Design.RoomTicketMachine:
                if(normal.Y<-.9f && x is >=16 and <32)
                    return Ink(x is 16 or 31?16:19,Math.Clamp(31-z,16,31));
                if(x is <14 or >=34)return Ink(Math.Clamp(x,0,47),31);
                if(x is <16 or >=32)return Ink(x,Math.Clamp(31-z,19,31));
                if(top && z>=20)return Ink(Math.Clamp(x,18,29),4);
                return Ink(normal.X==0?Math.Clamp(x,19,29):x<24?16:31,Math.Clamp(28-z,6,29));
            case Design.MapAnimalBarrel:
                if(top && z>=18)return 0;
                // Extend the planks around the back. The darker two
                // courses are hoops, independent of the lid boards.
                return Ink(Math.Clamp(x,3,12),z switch {
                    >=16=>14,>=9=>29-z,>=7=>22,_=>Math.Min(27,29-z)
                });
            case Design.MapAnimalBeam:
                if(z>=30)return Ink(Math.Clamp(x,0,15),top?Math.Clamp(15-d,0,11):12);
                if(x<3)return Ink(1,22);
                return Ink(front?Math.Clamp(x,3,11):Math.Clamp(12-d,4,10),Math.Clamp(44-z,17,44));
            case Design.MapAnimalWood:
                if(front)return 0;
                if(normal.Y<-.95f)return Ink(Math.Clamp(x,2,14),z>=5?24:29);
                return Ink(Math.Clamp(x,2,14),Math.Clamp(22-d/2,17,22));
            case Design.MapAnimalTools:
                // The back brace passes under the front piece at the joint.
                if(normal.Y>=0)return 0;
                return Ink(x>=9?12:4,z<5?27:x>=9?6:11);
            case Design.MapAnimalBucket:
                if(top && z==5)return Ink(Math.Clamp(x,5,9),Math.Clamp(10-d,4,6));
                if(z>=6)return Ink(Math.Clamp(x,3,11),top?1:8);
                if(normal.X*(point.X-7.5f)-normal.Y*(d-4.5f)<0)return Ink(7,2);
                return Ink(Math.Clamp(x,5,9),14-z);
            case Design.RoomDockKeg:
            case Design.RoomKeg:
            case Design.RoomCask:
                return CooperagePaint.Sample(art,point,design==Design.RoomCask);
            case Design.RoomLetter:
                return top?0:Ink(7,6);
            case Design.RoomRedPlanter:
                if(point.Z>4 || z>=3 && (d<2 || x is <4 or >=14))
                    return normal.Z>.8f?Ink(6,5):Ink(7,normal.X<0?4:6);
                return Ink(8,z==0?13:12);
            case Design.RoomFlask:
                return Ink(8,z>=4?5:10);
            case Design.RoomElixirs:
                return Ink(x<8?4:12,z>=4?5:9);
            case Design.RoomBlueBottles:
                return Ink(x<8?4:12,(x<8?4:1)+(z>=4?0:4));
            case Design.RoomArcaneBooks:
                return Ink(Math.Clamp(x,7,13),z switch {<2=>11,<4=>8,<6=>5,6=>3,_=>2});
            case Design.RoomGreenVolume:
                if(normal.Z>.65f)return Ink(Math.Clamp(x,3,10),6);
                return Ink(x<8?4:12,11);
            case Design.RoomRedBooks:
            case Design.RoomAmberBooks:
                if(front)return 0;
                if(top && z>=6)return Ink(design==Design.RoomAmberBooks?7:10,1);
                return Ink(design==Design.RoomAmberBooks?8:9,z switch {0=>11,1=>10,2=>9,3=>8,4=>7,5=>5,_=>3});
            case Design.RoomWallBooks:
                if(front && d<5)return 0;
                if(d>=5 || x is 4 or 28 or 15 or 16)return Ink(6,8);
                if(z is 3 or 4 or 11 or >=20)return Ink(10,5);
                return Ink(Math.Clamp(x,6,26),z>=12?13:23);
            case Design.RoomWallVials:
                if(z<5)return Ink(6,10);
                return Ink(Math.Clamp(x,3,29),z>=7?4:6);
            case Design.RoomDishRack:
                if(front && d<7)return 0;
                if(top && z>=19)return Ink(Math.Clamp(x,5,26),5+((d-3)/2));
                if(x is <6 or >=26 || z is 0 or 10 or >=18)return Ink(d>5?5:6,7);
                if(d>=7)return Ink(7,9);
                if(z>10 && x>16 || z<=10 && x<15)
                    return Ink(9,21+(z&1));
                return 0;
            case Design.RoomFridge:
                if(z>=28 && d<8 && x is >=4 and <=7)return Ink(x,Math.Clamp(42-z,9,13));
                if(front && (d<2 || z>=28))return 0;
                if(z>=28)return Ink(d>13?2:4,4);
                if(top && z>=27)return d<3?Ink(3,15):d>11?Ink(12,13):Ink(9,15);
                if(d<3 && z==13 || z<1)return Ink(9,30);
                return Ink(d<3?1:d<5?3:d>=14?10:7,20);
            case Design.RoomSink:
                if(z>=20)
                {
                    if(front && d<=9)return 0;
                    return Ink(d>13?1:3,7);
                }
                if(point.Z>11.125f)return Ink(x is 7 or 8?7:6,top?22:23);
                if(point.Z>=10 && x is >1 and <14)
                {
                    if(d is >=2 and <9)return Ink(Math.Clamp(x,3,12),top?30-(d-2):27);
                    return Ink(x,d<2?31:22);
                }
                goto case Design.RoomCupboard;
            case Design.RoomCupboard:
            case Design.RoomDrawers:
                if(top && point.Z>=11.125f)return 0;
                if(top && point.Z>=10.75f)
                    return Ink(x,art.Height-32+Math.Clamp(17-(13*d)/16,6,17));
                if(front && d<2)return Ink(x,art.Height-1-(14*z)/11);
                return Ink(4,art.Height-(z>=9?13:9));
            case Design.RoomNightstand:
                if(front || top)return 0;
                return Ink(d<2?0:4,z>=10?18:22);
            case Design.RoomRange:
                if(top && point.Z>10.75f)return Ink(x,Math.Clamp(17-(13*d)/16,4,17));
                if(front && d<2)return Ink(x,art.Height-1-(14*z)/11);
                return Ink(d>13?3:2,20);
            case Design.RoomCanisters:
                int center=x<7?4:10;
                int lid=center==4?1:4;
                if(top)return Ink(Math.Clamp(x,center-2,center+2),lid);
                return Ink(Math.Clamp(x,center-2,center+2),z==0?lid+9:lid+8-z);
            case Design.RoomPlate:
                if(point.Z>1.26f)return Ink(Math.Clamp(x,5,10),Math.Clamp(9-d/2,5,9));
                return Ink(8,top?3:z>=1?11:13);
            case Design.RoomWasteBin:
                if(point.Z>=8.96f)return Ink(8,d<7?21:13);
                if(normal.X*(point.X-8)-normal.Y*(d-7)<0 || top && z<2)return Ink(8,z>4?16:19);
                return Ink(Math.Clamp(x,2,13),Math.Clamp(30-z,22,28));
            case Design.RoomSteelKeg:
                if(point.Z>=9.35f)
                    return Ink(Math.Clamp(x,3,12),Math.Clamp(21-d,13,18));
                if(z==9)return Ink(7,18);
                if(z==0 || point.Z is >=6.5f and <7.5f or >=2 and <3)return Ink(6,z==0?28:23);
                return Ink(Math.Clamp(x,3,12),Math.Clamp(28-z,19,28));
            case Design.RoomIvy:
                return front || top?0:Ink(8,z<7?25:11);
            case Design.RoomSideDesk:
            case Design.RoomLongSideDesk:
                if(front)return 0;
                if(top && z==11)return Ink(x,art.Height-13-d);
                return Ink(z<3?4:6,art.Height-1-z);
            case Design.RoomBureau:
            case Design.RoomWritingDesk:
                int cap=design==Design.RoomBureau?20:13;
                if(front)return 0;
                if(top && z==cap-1)return Ink(x,32-cap-1-d);
                if(z<4)return Ink(design==Design.RoomBureau?4:2,Math.Min(30,31-z));
                return Ink(Math.Clamp(3+d,3,28),z>=cap-1?31-cap:design==Design.RoomBureau?19:24);
            case Design.RoomCarvedBed or Design.RoomGoldBed or Design.RoomRedBed or Design.RoomGreenBed or
                Design.RoomJadeBed or Design.RoomShortBed or Design.RoomShortRedBed or
                Design.RoomDoubleBed or Design.RoomWideBed:
                return BedFinish(art,point,normal);
            case Design.RoomNotice:
                return front?0:Ink(1,13);
            case Design.RoomLedger:
                if(x is >=13 and <=19 && d>=8)return front?0:Ink(15,2);
                return normal.Z>0?0:Ink(x<16?3:20,12);
            case Design.RoomDeskPlant:
                return front || top?0:Ink(8,z>=4?5:11);
            case Design.RoomRadio:
                if(z>=6)return Ink(7,2);
                return front?0:Ink(4,top?5:11);
            case Design.RoomSprout:
                if(z>4)return Ink(8,3);
                return Ink(7,top?6:z>3?8:10);
            case Design.RoomLamp:
                if(z>=4)return Ink(7,z>8?3:5);
                return Ink(7,11);
            default:
                return 0;
        }
    }
}
