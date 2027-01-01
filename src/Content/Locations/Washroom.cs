using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    static RoomProfile Bath(Design id,int depth,Action<Builder> template,bool mounted,params int[] courses)=>
        new(id,16,courses.Length*16,depth,template,Raised:true,Origin:new("bathhouse_tiles",15,courses[0]),
            Pattern:courses,Freestanding:!mounted,Mounted:mounted);

    static RoomProfile BathSet(Design id,int depth,Action<Builder> template,params int[] stamps)
    {
        var layers=new List<RoomLayer>();
        for(int i=0;i<stamps.Length;i++)
            if(stamps[i]>=0)layers.Add(new(i%3,i/3,new("bathhouse_tiles",15,stamps[i])));
        return new(id,48,16*(stamps.Length/3),depth,template,Raised:true,
            Origin:layers[0].Source,Freestanding:true,Layers:layers.ToArray());
    }

    // The overhead planks span two louvered partitions. Keep the
    // passage clear all the way through, including the last two tiles.
    void ChangingBooth()
    {
        foreach(int x in new[]{0,32})
        {
            Box(x,x+16,1,48,0,29);
            Box(x,x+2,0,1,0,29);
            Box(x+14,x+16,0,1,0,29);
            for(int z=0;z<29;z+=6)Box(x+2,x+14,0,1,z,z+3);
        }
        Box(0,48,3,48,29,31);
        for(int d=0;d<48;d+=4)Box(0,48,Math.Max(1,d),d+3.875f,31,32);
        // Four slats and a raised frame over the roof vent.
        Box(14,34,16,18,32,33);
        Box(14,34,30,32,32,33);
        foreach(int x in new[]{14,32})Box(x,x+2,18,30,32,33);
        for(int d=20;d<28;d+=2)Box(17,31,d,d+1,32,32.75f);
    }

    // Cast ends of the hand weight, a short distance apart on the
    // floor, with a clear gap beneath the thinner steel grip.
    void HandWeight(int x,int front,int spacing)
    {
        foreach(int d in new[]{front,front+spacing})
        {
            Box(x-2,x+2,d,d+2,0,6);
            Box(x-3,x+3,d,d+2,1,5);
            Box(x-4,x+4,d,d+2,2,4);
        }
        Box(x-2,x+2,front+2,front+spacing,2,4);
    }

    void WeightBench()
    {
        // Six metal feet and the red upholstered pad.
        foreach(int x in new[]{18,27})
        foreach(int d in new[]{1,14,25})Box(x,x+3,d,d+2,0,8);
        Box(17,31,1,27,6,9);
        foreach(int x in new[]{13,31})
        {
            Box(x,x+4,18,21,0,21);
            Box(x-1,x+5,19,21,21,23);
        }
        Box(9,17,18,23,0,2);
        Box(31,38,18,19,0,1);
        Box(31,37,19,20,0,1);
        Box(31,36,20,21,0,1);
        // The two pairs of plates have a thin collar between them.
        // Their axle rests in the two outside supports.
        Box(2,46,20,20.5f,22,22.5f);
        void Plate(int x,int width,float radius)
        {
            for(int i=0;i<24;i++)
            {
                Vector3 Edge(int u,int step)
                {
                    float theta=step*MathF.PI/12;
                    return P(u,20.25f+radius*MathF.Cos(theta),22.25f+radius*MathF.Sin(theta));
                }
                var a=Edge(x,i);var b=Edge(x,i+1);
                var c=Edge(x+width,i+1);var e=Edge(x+width,i);
                var center=P(x,20.25f,22.25f);
                Quad(a,b,c,e,a-center);
                Tri(center,a,b,-Vector3.UnitX);
                Tri(P(x+width,20.25f,22.25f),c,e,Vector3.UnitX);
            }
        }
        foreach(int x in new[]{5,36})
        {
            Plate(x,7,3.25f);
            Plate(x+1,2,3.875f);
            Plate(x+4,2,3.875f);
        }
        // A loose iron plate lies flat on the left of the frame.
        VesselCourse[] spare={new(0,7.5f,5.25f,21.25f,4.5f),new(.5f,7.5f,6.5f,21.25f,4.25f),
            new(1,8,6.5f,21.25f,4),new(1.5f,8,5,21.25f,4.25f),
            new(1.5f,7.5f,1,21.25f,1),new(0,7.5f,1,21.25f,1)};
        Vase(spare,3,24);
        HandWeight(43,16,9);
    }

    void SlattedBench()
    {
        foreach(int x in new[]{2,12})
        {
            foreach(int d in new[]{1,13})Box(x,x+3,d,d+2,0,6);
            Box(x,x+3,1,16,4,6);
        }
        for(int d=1;d<17;d+=4)
        {
            Box(2,15,d,d+4,5,7);
            Box(1,16,d+1,d+3,6,7);
        }
    }

    // The row of lockers has an opaque end and a repeated metal lid.
    // The collision layer continues below each lid. Keep the painted
    // symbols on the exposed end and the side clasps between bays.
    static RoomProfile LockerBank(Design id,int bays)
    {
        var tiles=new List<int>();
        for(int i=0;i<bays;i++)tiles.AddRange(new[]{163,164});
        tiles.AddRange(new[]{178,179,193,194});
        return new(id,32,16*(bays+2),16*bays,b=>b.LockerRow(bays),Raised:true,
            Origin:new("bathhouse_tiles",15,163),Freestanding:true,Pattern:tiles.ToArray(),
            Overlay:(x,y,t)=>y>=1 && y<bays && t==178+x || y==bays && x==1 && t==239);
    }

    void LockerRow(int bays)
    {
        int depth=bays*16;
        Box(3,30,1,depth,3,25);
        foreach(int x in new[]{3,27})
        foreach(int d in new[]{1,depth-4})Box(x,x+3,d,d+3,0,4);
        for(int d=0;d<depth;d+=16)
        {
            float start=d==0?1:d+.125f;
            Box(2,31,start,d+16,25,26);
            Box(2,3,start,d+16,3,25);
            Box(30,31,start,d+16,3,25);
            Box(1,2,d+1,d+4,16,19);
            Box(0,1,d+1,d+4,17,18);
            Box(31,32,d+8,d+12,d==0?11:10,21);
        }
        Box(31,32,depth-3,depth-1,21,24);
        Box(31,32,1,4,5,9);
    }

    // One whole frame per native locker stack. The top ledge is
    // seven pixels deep. Behind it the back meets the wall below
    // the rim. The vent slats stand proud of both recessed panels.
    void Locker()
    {
        Box(0,16,7,16,0,32);
        Box(0,16,1,7,0,41);
        Box(0,16,0,1,0,1);
        Box(0,16,0,1,13,14);
        Box(0,16,0,1,40,41);
        Box(0,1,0,1,1,40);
        Box(15,16,0,1,1,40);
        foreach(int z in new[]{1,14})
        {
            Box(1,15,.5f,1,z,z==1?13:40);
            Box(12,14,0,.5f,z==1?4:24,z==1?9:32);
        }
        foreach(int row in new[]{10,25,38})
        for(int j=0;j<6;j+=2)
            Box(3,10,0,.5f,47-row-j,48-row-j);
    }

    // The stool seats are painted into the front lip of the vanity.
    // Only two columns continue to the final course. The mirror corners
    // sit over the rounded ends of the worktop on the preceding course.
    static RoomProfile VanityProfile()
    {
        var parts=new List<RoomLayer>();
        void Add(int x,int y,int id)=>parts.Add(new(x,y,new("bathhouse_tiles",15,id)));
        void Row(int y,params int[] row)
        {
            for(int x=0;x<row.Length;x++)Add(x,y,row[x]);
        }
        Row(0,196,197,197,197,197,198);
        Row(1,225,226,226,226,226,227);
        Row(2,169,170,170,170,170,171);
        Add(0,2,211);Add(5,2,213);
        Row(3,184,183,188,185,188,186);
        Add(2,4,203);Add(4,4,203);
        return new(Design.RoomVanity,96,80,32,b=>b.Vanity(),Raised:true,Origin:parts[0].Source,
            Freestanding:true,Layers:parts.ToArray());
    }

    void Vanity()
    {
        Box(14,83,31,32,5,42);
        Box(13,14,31,32,6,41);
        Box(83,84,31,32,6,41);
        Box(12,13,31,32,7,40);
        Box(84,85,31,32,7,40);
        for(int x=16;x<80;x+=16)
        foreach(int i in new[]{x+3,x+10})
        {
            Box(i,i+4,31,32,42,43);
            Box(i+1,i+3,31,32,43,44);
        }

        // Rounded front corners, the small bottle and its stopper.
        void Corner(int a,int b,int front,int rear,int bottom)
        {
            Box(a,b,front,rear,bottom,5);
            Box(96-b,96-a,front,rear,bottom,5);
        }
        Corner(0,1,21,26,2);
        Corner(1,2,20,28,2);
        Corner(2,3,19,29,2);
        Corner(3,5,19,30,1);
        Box(5,91,19,31,1,5);
        Box(18,22,23,26,5,6);
        Box(19,21,24,26,6,7);
        Box(25,27,24,26,5,5.5f);
        foreach(int x in new[]{3,90})
        {
            Box(x,x+3,16,20,0,3);
            Box(x,x+3,27,30,0,3);
        }
        BathStool(32,2);
        BathStool(64,2);
    }

    void BathStool(int left=0,int offset=0)
    {
        foreach(int x in new[]{left+3,left+11})
        foreach(int d in new[]{offset+1,offset+7})
        {
            Box(x==left+3?x:x+1,x==left+3?x+2:x+3,d,d+2,0,1);
            Box(x,x+3,d,d+2,1,7);
        }
        VesselCourse[] seat={
            new(5,8.5f,5,5.5f,4.5f,4),new(6.25f,8.5f,6.625f,5.625f,4.875f,3),
            new(8,8.5f,6.5f,5.5f,4.5f),new(9,8.5f,5,5.5f,3.5f)
        };
        for(int i=0;i<seat.Length;i++)
            seat[i]=seat[i] with {X=seat[i].X+left,Depth=seat[i].Depth+offset};
        Vase(seat,seat.Length,20);
    }

    // The rounded edges of adjacent mirrors can share an atlas cell.
    // Their clear strip between the two rims remains open to the wall.
    void MirrorFrame(bool left,bool right)
    {
        void Edge(int a,int b,int step)=>Box(a,b,1,2,3+step,24-step);
        if(left){Edge(14,16,0);Edge(13,14,1);Edge(12,13,2);}
        if(right){Edge(0,3,0);Edge(3,4,1);Edge(4,5,2);}
    }

    void Washstand(bool lit)
    {
        // Both patterns include a tap on the bottom of the mirror
        // stamp. Its drain and porcelain bowl belong to the next stamp.
        Box(0,16,9,10,11,32);
        if(lit)
        foreach(int x in new[]{3,10})
        {
            Box(x,x+4,9,10,32,33);
            Box(x+1,x+3,9,10,33,34);
        }
        Box(6,11,8,10,6,8);
        Box(5,12,8,10,6,7);
        Box(8,9,6,8,6,7);
        // Recessed basin with clipped outer corners.
        Box(3,14,9,10,4,6);
        Box(2,15,8,9,4,6);
        Box(2,4,5,8,4,6);
        Box(13,15,5,8,4,6);
        Box(3,14,3,5,5,6);
        Box(4,13,3,8,4,5);
        Box(5,12,3,8,3,4);
        Box(6,11,3,10,1,3);
        Box(7,10,3,10,0,1);
    }
}
