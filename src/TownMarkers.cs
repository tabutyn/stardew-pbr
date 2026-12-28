namespace StardewPBR;

internal static class TownMarkerArt
{
    internal static bool GroundShade(int u,int v,uint ink)=>
        (u/16+32*(v/16) is 320 or 384) && v%16>=8 &&
        (ink&0xffffff) is 0x0b0e13 or 0x090c11 or 0x08040d or 0x07030b or 0x01040a or 0x010408;
}

internal sealed partial class Builder
{
    void FitTownGrave(bool side,Func<int,int,bool> ink)
    {
        const int width=16,height=32;
        bool Tuft(int x,int y)=>side && y>=23 && (x<4 || x>=13);
        AppendPaintedVolume(width,height,(x,y)=>ink(x,y) && !Tuft(x,y),(x,y,_)=>
        {
            // The side stamp has a diagonal footprint. The face stamp
            // instead has a nearly level foot and two narrow bevels.
            float near=side?1.55f+(x-4)*.33f:
                .85f+Math.Clamp(Math.Max(4-x,x-12),0,2)*.57f;
            float bevel=y<8?.55f:0;
            float at=height-y;
            return (Math.Clamp(at-near-bevel,0,side?26.4f:24),
                Math.Clamp(at-near-(side?4.6f:3.6f),0,side?26.4f:24));
        },compact:true);
        // The tiny leaves at the feet of the side stone sit on the path.
        AppendPaintedVolume(width,height,(x,y)=>ink(x,y) && Tuft(x,y),(x,y,n)=>
            (.28f+n*.16f,.08f),compact:true);
    }

    void FitTownSewer(Func<int,int,bool> ink)
    {
        const int size=32;
        // The round corners come from the cutout. The lettering is
        // flush while both metal handholds have a shallow recess.
        AppendPaintedVolume(size,size,ink,(x,y,neighbors)=>
        {
            bool grip=x is >14 and <19 && y is >3 and <8 or >22 and <27;
            float height=neighbors<4?.7f:grip?1.55f:2.25f;
            return (height,0);
        },compact:true);
    }
}
