namespace StardewPBR;

internal sealed partial class Builder
{
    // Merge each store display's structural frame and painted details
    // once, so floor contacts, previews and shadow casters all see them.
    Structure DisplayModel(int w,int h,int depth)
    {
        var hull=new List<Facet>();
        AppendTown(hull,true);
        return new(hull.ToArray(),w,h,depth,true,separateShadowParts:true){NativeContacts=true};
    }

    static RoomProfile Chiller(Design design,int doors)
    {
        var cells=new List<int>();
        for(int r=0;r<3;r++)
        for(int i=0;i<doors;i++)
        {
            int first=1966+32*r+(i==0?0:i==doors-1?4:2);
            cells.Add(first);cells.Add(first+1);
        }
        return Town(design,1966,doors*2,3,16,b=>b.ColdCase(doors)) with {
            Pattern=cells.ToArray(),Freestanding=true,
            Fit=Measure((_,ink)=>{
                var b=new Builder();
                b.ColdCase(doors);
                for(int x=32;x<32*doors;x+=32)
                    if(ink(x,2)==0xff703f3bu && ink(x,13)==0xff703f3bu)b.CaseLabel(x);
                return b.DisplayModel(32*doors,48,16);
            }),
            Overlay=(u,v,tile)=>v==0 && tile-(1-u%2) is 1900 or 1932 or 1964
        };
    }

    // The sign belongs to the pair of center stamps above a door
    // joint. Its bottom row meets the top of the case at z=32.
    void CaseLabel(int x)
    {
        var profile=new (float X,float Z)[]{(x-13,39),(x-12,42),(x-10,44),(x+11,44),(x+13,42),(x+14,39)};
        var foot=new (float X,float Z)[]{(x-13,34),(x-12,33),(x-10,32),(x+11,32),(x+13,33),(x+14,34)};
        Extrude(2,3,0,0,profile,underside:foot);
    }

    // The compressor fascia is rounded at the top, the kicker at
    // the front bottom. Each two-column bay has its own glass and pull.
    void ColdCase(int doors)
    {
        int w=32*doors;
        float Edge(float x)=>Math.Min(x-1,w-x);
        float Toe(float x)=>Edge(x)>=4?0:Edge(x)>=2?1.15f:3.25f-Edge(x);
        float Crown(float x)=>Edge(x)>=5?16:Edge(x)>=4?14.95f:Edge(x)>=3?14.8f:11.75f+Edge(x);
        var profile=new float[]{1,2,3,4,5,6,w-5,w-4,w-3,w-2,w-1,w};
        Extrude(0,12,0,0,profile.Select(x=>(x,3f)).ToArray(),frontAt:Toe);
        Extrude(1,16,28,0,profile.Select(x=>(x,32f)).ToArray(),backAt:Crown);
        Box(2,w-1,14,16,3,28);
        Box(1,4,2,14,3,28);
        Box(w-3,w,2,14,3,28);
        for(int i=0;i<doors;i++)
        {
            int left=32*i,right=left+32;
            if(i>0)Box(left-1,left+2,1,14,3,28);
            int a=i==0?4:left+2,b=right-(i==doors-1?3:1);
            for(int z=9;z<=23;z+=7)Box(a,b,4,14,z,z+.75f);
            Box(a,b,2,14,2,3);
            int start=faces.Count;
            Box(a,b,2,2.5f,3,28);
            (transparentFaces??=new()).UnionWith(Enumerable.Range(start,faces.Count-start));
            Box(right-6,right-4,0,1,11,19);
            Box(right-6,right-4,1,2,11,12);
            Box(right-6,right-4,1,2,18,19);
        }
    }
}

internal static partial class RoomFinish
{
    static uint ChillerPaint(Cutout art,int x,int d,int z,bool top,bool front)
    {
        int w=art.Width,index=x/32*32;
        uint Ink(int i,int j)=>art.Pixel(art.X-w/2+i,art.Y-48+j);
        if(z>=32)return front?Ink(x,Math.Clamp(45-z,2,13)):Ink(7,6);
        if(z>=28)
        {
            if(top)return Ink(8,d>12?1:2);
            if(front)return Ink(8,40-z);
            return Ink(7,8);
        }
        if(z<3)return Ink(Math.Clamp(x,5,w-5),top?44:47-z);
        if(!front)return Ink(d>10?1:2,Math.Clamp(45-z,16,42));
        if(d<=1 && x%32 is 26 or 27)return Ink(index+27,Math.Clamp(47-z,27,35));
        return Ink(x,Math.Clamp(45-z,16,44));
    }
}
