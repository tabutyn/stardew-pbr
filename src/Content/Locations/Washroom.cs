namespace StardewPBR;

internal sealed partial class Builder
{
    static RoomProfile Bath(Design id,int depth,Action<Builder> template,bool mounted,params int[] courses)=>
        new(id,16,courses.Length*16,depth,template,Raised:true,Origin:new("bathhouse_tiles",15,courses[0]),
            Pattern:courses,Freestanding:!mounted,Mounted:mounted);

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
