namespace StardewPBR;

internal static class FourCornersPassages
{
    const int West=11,East=70,Top=38,Bottom=43;
    const int Width=2;
    static readonly WalkLevels.NativeStair WestFlight=Flight(West);
    static readonly WalkLevels.NativeStair EastFlight=Flight(East);

    static WalkLevels.NativeStair Flight(int left)=>
        new(new GroundRamp(left*16,(left+Width)*16,Top*16,Bottom*16,WalkLevels.Rise,0,0,0){High=48},25);

    internal static WalkLevels.NativeStair? Stair(int x,int y)=>
        WestFlight.CoversTile(x,y)?WestFlight:EastFlight.CoversTile(x,y)?EastFlight:null;

    internal static (float Top,float Bottom) CheekHeights(int column,int row,Reconstruction camera)
    {
        var ramp=(column>=East*16-16?EastFlight:WestFlight).Ramp;
        ramp=ramp with {Ease=GroundRamp.ApproachEase(ramp.Bottom-ramp.Top,ramp.High,camera)};
        return (ramp.Z(row),ramp.Z(row+1));
    }

    internal static readonly Pond EastPond=new(72,31),WestPond=new(25,28);
    internal readonly record struct Pond(int Left,int Top)
    {
        internal bool Native(Func<int,int,int> floor,Func<int,int,int> wall)=>
            (floor(Left,Top),floor(Left+3,Top),floor(Left+1,Top+1),floor(Left+2,Top+1),
                wall(Left,Top),wall(Left+3,Top))==(1243,1244,1269,1269,183,185);

        internal bool Covers(int x,int y)=>x>=Left-1 && x<Left+5 && y>=Top-1 && y<Top+4;
    }

    // The two farm paths use a dirt cap and repeated treads instead of
    // the board sprites used by the separate flight in the center.
    internal static bool Native(Func<int,int,int> floor,Func<int,int,int> wall)
    {
        if((wall(West-1,Bottom-1),wall(West+Width,Bottom-1),wall(East-1,Bottom-1),wall(East+Width,Bottom-1))
           !=(544,541,544,541) || wall(68,9)!=544)
            return false;
        for(int y=Top;y<Bottom;y++)
        {
            int tread=y==Top?745:537;
            if((floor(West,y),floor(West+1,y),floor(East,y),floor(East+1,y))!=(tread,tread,tread,tread))
                return false;
        }
        return (floor(West,Bottom),floor(West+1,Bottom),floor(East,Bottom),floor(East+1,Bottom))==(562,562,562,562);
    }

    internal static short? Field(int x,int y)
    {
        if(y>=Top)return null;
        // The west path is inset into grass. The eastern one continues
        // into the open planting field beside the upper rock return.
        if(x is >=West and <West+Width && y>=8 || x is >=East and <=76 && y>=10)return WalkLevels.Rise;
        return null;
    }

    internal static WalkLevels.Grade? Grade(int x,int y)
    {
        if(y<Top || y>=Bottom || !(x is >=West-1 and <=West+Width or >=East-1 and <=East+Width))return null;
        const int step=WalkLevels.Rise/(Bottom-Top);
        int z=WalkLevels.Rise-(y-Top)*step;
        var shape=x is West-1 or West+Width or East-1 or East+Width?
            WalkLevels.GradeShape.FarmPassageCheek:WalkLevels.GradeShape.FullTile;
        return new((short)z,(short)(z-step),shape);
    }

    // The rock tile extends past its painted stone. Bare sand beside
    // the path is the tread too, including the narrow strip in the cheeks.
    internal static bool Cheek(int x)
    {
        const int fringe=6;
        return x is >=West*16-fringe and <West*16 or >=(West+Width)*16 and <(West+Width)*16+fringe or
            >=East*16-fringe and <East*16 or >=(East+Width)*16 and <(East+Width)*16+fringe;
    }
}
