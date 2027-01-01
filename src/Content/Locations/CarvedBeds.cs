using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    // The pillows sit behind the first row of the quilt on another
    // layer. Both halves must match, including the feet and the fold.
    static RoomProfile Bedding(Design design,int quilt,bool wideFeet=false,bool wide=false)
    {
        int first=wide?739:324,n=wide?3:2;
        var parts=new List<RoomLayer>();
        for(int x=0;x<n;x++)
        {
            int side=x==0?0:1;
            bool middle=wide && x==1;
            int cover=middle?804:quilt+(quilt==803?x:side);
            void Add(int row,int id,string atlas="towninterior")=>parts.Add(new(x,row,new(atlas,32,id)));
            Add(0,first+x);
            Add(1,first+32+x);
            Add(1,cover);
            if(quilt==422)Add(2,1191+x,"towninterior_2");
            else Add(2,cover+32);
            Add(3,middle?868:wideFeet?867+2*side:320+side);
        }
        return Town(design,first,n,4,32,b=>b.CarvedBed(n*16)) with {Freestanding=true,Layers=parts.ToArray()};
    }

    static RoomProfile WalnutProfile()
    {
        RoomLayer Member(int x,int row,int tile,int? floor=null)=>new(x,row,new("elliotthousetiles",4,tile),floor);
        return new(Design.RoomWalnutBed,32,48,32,b=>b.WalnutBed(),Raised:true,Freestanding:true,
            Origin:new("elliotthousetiles",4,12),Layers:new[]{
                Member(0,0,12),Member(1,0,13),
                Member(0,1,16,5),Member(1,1,17,5),
                Member(0,1,24),Member(1,1,25),
                Member(0,2,20),Member(1,2,21)
            });
    }

    void WalnutBed()
    {
        // A pierced headboard with a low arch beneath the top rail.
        Box(3,29,31,32,14,16);
        Roof(30,32,5,(4,9.5f),(5,10.75f),(6,11.875f),(8,12.625f),(24,12.625f),(26,11.875f),(27,10.75f),(28,9.5f));
        foreach(int x in new[]{0,28})
        {
            Box(x,x+4,30,32,0,14);
            Box(x==0?1:28,x==0?4:31,30,32,14,15);
            Box(x,x+4,0,3,0,11);
            Box(x==0?4:27,x==0?5:28,1,3,4,8);
            Box(x,x+4,3,30,5,9);
        }
        // Mattress, pillow and the folded blue blanket.
        Box(2,30,3,30,6,9);
        VesselCourse[] pillow={
            new(9,16,7,25,3,4),new(11,16,8,25,4,5),
            new(12,16,7,25,3,4),new(12.5f,16,5,25,2,4)
        };
        Vase(pillow,pillow.Length,24);
        Roof(2,21,8,(0,9),(3,10),(9,11),(23,11),(29,10),(32,9));
        Across(4,28,10,(17,11),(19,11.5f),(20,11.375f),(21,10));
        Roof(0,2,6,(4,9),(8,12),(12,13),(20,13),(24,12),(28,9));
    }

    void CarvedBed(int w)
    {
        foreach(int x in new[]{0,w-5})
        {
            int side=x==0?1:w-5;
            Box(side,side+4,30,32,0,19);
            Box(x+1,x+4,30,32,19,24);
            Box(x,x+5,30,32,22,23);
            Box(side,side+4,1,3,0,19);
            Box(x,x+5,1,3,18,19);
            Box(x==0?5:w-7,x==0?7:w-5,1,3,4,6);
            int rail=x==0?1:w-3;
            Box(rail,rail+2,3,30,5,10);
        }

        // Saddle on either side of the carved crown. On a double the
        // upper rail continues into the flat diamond panel in the centre.
        Roof(30,32,6,(4,19),(5,19.83f),(14.5f,23),(w-14.5f,23),(w-5,19.83f),(w-4,19));
        if(w>32)Box(16,w-16,30,32,23,24);
        Roof(1,3,5,(5,16),(7,16),(13,18),(w-13,18),(w-7,16),(w-5,16));
        Box(7,w-7,1,3,5,7);
        Box(5,w-5,3,4,6,10);
        Box(5,w-5,29,30,6,10);

        // Curved quilt roll on the mattress, folded over the long rails.
        Box(2,w-2,3,30,9,12);
        Roof(3,19,12,(2,12.125f),(4,13),(w-4,13),(w-2,12.125f));
        Across(3,w-3,12,(18,13),(19,13.625f),(20,13.4f),(21,12.1f));
        foreach(int x in new[]{1,w-3})Box(x,x+2,3,19,7,12);
        foreach(int center in w==32?new[]{16}:new[]{13,w-13})
        {
            VesselCourse[] pillow={
                new(12,center,5.75f,25,3.5f,4),
                new(13.5f,center,7,25,4.5f,4),
                new(14,center,7,25,4.5f,4),
                new(15.625f,center,6,25,3.75f,3.5f),
                new(16,center,4,25,2.375f,3)
            };
            Vase(pillow,pillow.Length,24);
        }
    }
}

internal static partial class RoomFinish
{
    static uint BedFinish(Cutout art,Vector3 p,Vector3 normal)
    {
        int w=art.Width,x=(int)p.X,d=(int)-p.Y,z=(int)p.Z;
        uint Ink(int u,int v)=>art.Pixel(art.X-w/2+u,art.Y-64+v);
        if(d>=30)
        {
            if(normal.Y>.95f && z>=13)return 0;
            return Ink(Math.Clamp(x,1,w-2),z>=20?14:17);
        }
        if(d<3)
        {
            if(normal.Y>.95f)return 0;
            return Ink(Math.Clamp(x,1,w-2),z<6?55:z>=16?47:52);
        }
        if(z<7 || z<10 && d>18)return Ink(3,54);
        if(z<12 && (x<3 || x>=w-3))return Ink(x<=2?2:w-3,36);
        if(d>=20 && z>=12)
        {
            // The cover starts to overlap the projected pillow near
            // the fold. Stop the stripe on the fabric at that boundary.
            if(z==12 && normal.Z>.95f)return Ink(3,25);
            int center=w==32?16:x<w/2?13:w-13;
            return Ink(Math.Clamp(x,center-6,center+5),Math.Clamp(47-d,20,25));
        }
        if(d>=19 && z<12)return Ink(3,25);
        if(normal.Z>.5f)return 0;
        return Ink(Math.Clamp(x,2,w-3),37);
    }
}
