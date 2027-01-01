namespace StardewPBR;

internal sealed partial class Builder
{
    // The end view describes the number of shelves. The repeated pale
    // strips between the shoulder and the end view describe aisle length.
    static RoomProfile Aisle(Design id,int repeats,int bays,int columns=2)
    {
        int rows=repeats+bays+4,depth=(repeats+2)*16-2;
        var cells=new List<int>{1862,1863,1894,1895};
        for(int k=0;k<repeats;k++)cells.AddRange(new[]{1926,1927});
        cells.AddRange(new[]{1958,1959});
        for(int k=0;k<bays;k++)cells.AddRange(new[]{1990,1991});
        cells.AddRange(new[]{2022,2023});
        return Town(id,1862,columns,rows,depth,b=>b.DisplayRack(columns,depth,bays,null)) with {
            Pattern=cells.Where((_,i)=>i%2<columns).ToArray(),Freestanding=true,
            Fit=Measure((mask,ink)=>{
                var b=new Builder();
                b.DisplayRack(columns,depth,bays,ink);
                var faces=new List<Facet>();
                b.AppendTown(faces,true);
                return new(faces.ToArray(),columns*16,rows*16,depth,true,separateShadowParts:true){NativeContacts=true};
            }),
            Overlay=(u,v,tile)=>v>=1 && v<=repeats+2
                ?tile-u is 1896 or 1898 or 1928 or 1930 or 1960 or 1962
                :bays==2 && (v==rows-3 && tile==2080+u ||
                    v==rows-2 && (u==0?tile is >=2048 and <=2053:tile==2082))
        };
    }

    // The shelf edges are fixed, while the two product fronts on each
    // tier can vary independently. Never join a nearby floor display.
    internal static RoomProfile? Stocked(RoomProfile source,Func<int,int,int,bool> has)
    {
        int columns=source.Width/16;
        var pattern=(int[])source.Pattern!.Clone();
        for(int i=0;i<pattern.Length;i++)
        {
            int t=pattern[i];
            if(has(i%columns,i/columns,t))continue;
            if(t is not (1990 or 1991 or 2022 or 2023))return null;
            if(has(i%columns,i/columns,t+2))pattern[i]=t+2;
            else if(has(i%columns,i/columns,t+4))pattern[i]=t+4;
            else return null;
        }
        return source with {Pattern=pattern};
    }

    void DisplayRack(int columns,int depth,int bays,Func<int,int,uint>? ink)
    {
        int deck=(bays+1)*16,height=depth+deck+18;
        Box(10,columns==1?16:22,0,depth,0,deck+8);
        Box(0,16*columns,0,depth-1,0,2);
        for(int column=0;column<columns;column++)
        {
            int left=column*22;
            int right=left+10;
            // The rear corners are clipped a pixel inside the outer stile.
            int a=left==0?1:left,b=right==32?31:right;
            for(int z=16;z<=deck;z+=16)
            {
                Box(left,right,0,depth-2,z-2,z);
                Box(a,b,depth-2,depth-1,z-2,z);
            }
            Box(left,right,depth-3,depth-2,2,deck-2);
            Box(left,right,11,12,2,deck-2);
            for(int z=0;z<deck;z+=16)
            {
                Box(left+1,right-1,1,11,z+2,z+13);
                Box(left,left+1,0,11,z+2,z+14);
                Box(right-1,right,0,11,z+2,z+14);
                // Visible side stock occupies separate bays. Sample
                // the corresponding end labels when turning the camera.
                for(int d=13;d<depth-9;d+=8)
                    Box(left+1,right-1,d,d+6,z+2,z+12);
            }
            if(ink==null)continue;
            // Only the stock colors contribute to the upper outline.
            // Preserve cap widths, gaps and bottle shoulders, including
            // the few rows protruding beyond the far shelf.
            bool Product(int x,int row)=>row<19?ink(x,row)>>24>=128:ink(x,row) is >=0x80000000u and not
                (0xff91554fu or 0xffefbcbau or 0xffffe1e0u or 0xffe59695u or 0xffbc746du or
                 0xffb2665eu or 0xfffff2f1u or 0xff703f3bu or 0xffd3837au);
            for(int row=16;row<height-deck;row+=16)
            {
                for(int x=a;x<b;x++)
                {
                    int first=row,last=row+15;
                    while(first<=last && !Product(x,first))first++;
                    while(last>=first && !Product(x,last))last--;
                    if(first>last)continue;
                    int far=Math.Min(depth-1,height-deck-first-3);
                    int near=Math.Max(1,height-deck-last-1);
                    if(far<near+1)far=near+1;
                    Box(x,x+1,near,far,deck,height-first-far);
                }
            }
        }
    }
}

internal static partial class RoomFinish
{
    static uint AislePaint(Cutout art,int x,int d,int z,bool top,bool front)
    {
        uint Ink(int i,int j)=>art.Pixel(art.X-art.Width/2+i,art.Y-art.Height+j);
        int deck=art.Height==192?48:32;
        int row=Math.Clamp(art.Height-d-z-1,10,art.Height-1);
        if(top || z>=deck)return Ink(x,row);
        if(x is >=10 and <22)return Ink(x,art.Height-1-z);
        if(front && d<2)return Ink(x,art.Height-1-z);
        int side=x<10?0:22;
        if(z%16 is 0 or 1 or 14 or 15 || !front && (x is 0 or 31))
            return Ink(side+1,art.Height-1-16*(z/16));
        return Ink(side+1+d%8,art.Height-1-z);
    }
}
