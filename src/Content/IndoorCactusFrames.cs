namespace StardewPBR;

internal readonly record struct IndoorCactusFrames(int Crown,int Body,int Pot)
{
    internal const string Sheet="TileSheets/FreeCactuses";
    internal const int Atlas=128,Width=17,Height=40,Left=-1,Top=-24;

    internal bool Valid=>(uint)Crown<24 && (uint)Body<24 && (uint)Pot<16;

    internal static bool Matches(string? asset,int width,int height)=>
        width==Atlas && height==Atlas &&
        string.Equals(asset?.Replace('\\','/'),Sheet,StringComparison.OrdinalIgnoreCase);

    internal IndoorPlantLayout Layout()
    {
        var vessel=Pot switch
        {
            5 or 6 or 7 or 8 or 9 or 10 or 11=>PlantVessel.TallPot,
            14 or 15=>PlantVessel.PlanterBox,
            _=>PlantVessel.Bowl
        };
        return new(Sheet,Pot,Width,Height,vessel==PlantVessel.TallPot?27:28,vessel,HouseGrowth.Cactus,this);
    }

    internal uint[] Paint(ReadOnlySpan<uint> atlas)
    {
        var image=new uint[Width*Height];
        Copy(atlas,image,Pot,96,1,24);
        Copy(atlas,image,Body,48,0,16);
        Copy(atlas,image,Crown,0,0,0);
        return image;
    }

    static void Copy(ReadOnlySpan<uint> source,Span<uint> dest,int index,int row,int left,int top)
    {
        int x=index%8*16,y=row+index/8*16;
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
        {
            int target=(top+v)*Width+left+u;
            dest[target]=WorldGeometry.IconInk(dest[target],source[(y+v)*Atlas+x+u],uint.MaxValue);
        }
    }
}
