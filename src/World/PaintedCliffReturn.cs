namespace StardewPBR;

// The grass strips in the two edge courses turn the wall sideways.
// Their width is read separately from the stone course they meet.
internal readonly record struct PaintedCliffReturn(int X,int Bottom,bool GrassEast,float GrassWidth,bool Covered=false,
    bool AtNorthEdge=false,int JoinBottom=0)
{
    internal const int Width=16,Length=64;

    internal static bool Matches(int foot,int upper,int lower)=>(foot,upper,lower) is (366,316,341) or (369,319,344);

    internal static bool CoveredFoot(int lower,int crest,int upper)=>
        (lower,crest,upper) is (341,291,316) or (344,294,319);

    internal static float? FindGrass(int foot,bool northEdge,Func<int,int,int,uint> texel,HashSet<uint> grass,bool covered=false)
    {
        Span<int> widths=stackalloc int[Length];
        int count=0;
        // A narrow shaded stripe borders the west-facing turf. Start
        // within the grass and trace out toward the actual rock.
        for(int y=northEdge?16:0;y<(covered?Length-16:Length);y++)
        {
            int frame=foot-25*(3-y/16);
            int width=3;
            while(width<Width)
            {
                uint c=texel(frame,foot==366?15-width:width,y%16);
                if(c>>24<128 || !grass.Contains(c))break;
                width++;
            }
            if(width>4)widths[count++]=width;
        }
        if(count<(northEdge?24:32))return null;
        widths[..count].Sort();
        return widths[count/2];
    }
}
