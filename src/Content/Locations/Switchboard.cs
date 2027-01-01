namespace StardewPBR;

internal sealed partial class Builder
{
    // The switchboard and instrument share a base. A two-pixel
    // shadow beyond the bottom of the metal casing stays on deck.
    static RoomProfile SwitchboardProfile()=>new(Design.RoomSwitchboard,48,64,12,
        b=>b.Switchboard(),Raised:true,Origin:new("submarine_tilesheet",24,147),
        Pattern:new[]{-1,147,148,-1,171,172,194,195,196,218,219,220},Freestanding:true,
        Motif:new(148,220,0)
        {
            Folded=true,
            Outline=(x,y)=>x<46 && y<62 && y>=(x<31?32:12),
            Sample=(x,y,ground)=>ground?16*14+x%14:16*8+x%5
        });

    void Switchboard()
    {
        Box(0,46,2,12,0,2);
        // Framed access panel beneath the three banks of switches.
        Box(0,31,4,12,2,11);
        Box(5,27,3,4,3,10);
        Box(6,26,2,3,4,5);
        Box(0,31,3,12,11,19);
        Box(0,31,2,12,19,20);
        foreach(int x in new[]{3,6,9})Box(x,x+2,2,3,17,19);
        for(int i=0;i<6;i++)Box(3+2*i,4+2*i,2.5f,3,13,16);
        foreach(var (x,z) in new[]{(14,16),(19,13),(24,15)})
        {
            Box(x,x+3,2.5f,3,11,18);
            Box(x,x+3,2,2.5f,z,z+1);
        }

        // The tall gauge is recessed between metal uprights.
        Box(31,46,6,12,2,40);
        Box(31,34,2,6,2,40);
        Box(43,46,2,6,2,40);
        Box(34,43,2,6,2,4);
        Box(34,43,2,6,38,40);
        int start=faces.Count;
        Box(34,43,3,3.5f,4,38);
        (transparentFaces??=new()).UnionWith(Enumerable.Range(start,faces.Count-start));
    }
}
