namespace StardewPBR;

internal static class FieldOfficeChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Wall(int x,int y)=>(x,y) switch
        {
            (4,3)=>34,(5,3)=>35,(1,5)=>51,(4,6)=>64,(4,7)=>74,(8,7)=>78,_=>-1
        };
        check(FieldOfficeArt.Native(Wall) && !FieldOfficeArt.Native((x,y)=>x==1?-1:Wall(x,y)) &&
            FieldOfficeArt.Sheet(@"Maps\Island_FieldOffice_Tilesheet") && !FieldOfficeArt.Sheet("Maps/IslandNorth"),
            "field office geometry requires native landmarks and atlas");
        check(FieldOfficeArt.Tile(Design.MapFieldTable,1,0,118) &&
            FieldOfficeArt.Tile(Design.MapFieldTable,1,2,74) &&
            !FieldOfficeArt.Tile(Design.MapFieldTable,2,2,74) &&
            !FieldOfficeArt.Ink(Design.MapFieldTable,64,112,25,30,19) &&
            FieldOfficeArt.Ink(Design.MapFieldTable,64,112,81,52,18),
            "field office display keeps floor color and leg gaps distinct from wood");
        var table=Builder.Make(Design.MapFieldTable,48,48,23);
        var heights=new byte[128*128];
        var owners=new int[heights.Length];
        var overhang=new Dictionary<int,(int Owner,float Bottom)>();
        table.Stamp(1,30,101,0,128,128,heights,owners,overhang);
        int row=(101-3)*128+30;
        check(table.Underside(24,10)>=15 && table.Underside(4,20)<=.1f &&
            overhang.TryGetValue(row+24,out var gap) && gap.Bottom>=11 &&
            !overhang.ContainsKey(row+4),
            "display table stands on short legs with clear light paths underneath");
        check(!FieldOfficeArt.Ink(Design.MapFieldPlaque,40,49,81,52,18) &&
            FieldOfficeArt.Ink(Design.MapFieldPlaque,41,49,81,52,18) &&
            !FieldOfficeArt.Ink(Design.MapFieldPlaque,41,49,25,30,19),
            "specimen backboards do not pull nearby canvas into the display");
        check(FieldOfficeArt.Restoration("loosesprites/cursors2",210,184,46,43,48,68) is
              {Design:Design.MapFieldSkeleton,Foot:130} &&
            FieldOfficeArt.Restoration("loosesprites/cursors2",212,171,16,12,41,44) is
              {Design:Design.MapFieldSpecimen} &&
            FieldOfficeArt.Restoration("loosesprites/cursors2",210,184,46,43,48,67)==default &&
            FieldOfficeArt.Restoration("loosesprites/cursors",210,184,46,43,48,68)==default,
            "restoration draws require exact authored source, destination and upright support");
        check(FieldOfficeArt.Tile(Design.MapFieldCanvas,4,2,24) &&
            !FieldOfficeArt.Ink(Design.MapFieldCanvas,49,43,81,52,18) &&
            FieldOfficeArt.Ink(Design.MapFieldCanvas,49,38,25,30,19) &&
            FieldOfficeArt.FloorBehind(Design.MapFieldTable,49,100) &&
            !FieldOfficeArt.FloorBehind(Design.MapFieldCanvas,49,56),
            "rear canvas and hidden mat keep their own layers and depth");
        var skull=Builder.Make(Design.MapFieldSkeleton,46,62,20);
        check(skull.WorldFaces.SelectMany(f=>new[]{f.A,f.B,f.C})
            .All(p=>p.Z>16 && p.Z-p.Y<=62.01f) &&
            skull.Underside(9,16) is >=16 and <20,
            "large fossil rises from the tabletop and casts no floor-height column");
        var snake=Builder.Make(Design.MapFieldSnake,14,56,32);
        check(snake.WorldFaces.SelectMany(f=>new[]{f.A,f.B,f.C}).All(p=>p.Z>=13.9f),
            "snake bones follow the elevated cabinet face");
        check(FieldOfficeArt.RestoreMask(false,false,false,false,false,false)==0 &&
            FieldOfficeArt.RestoreMask(false,true,false,false,true,false)==18 &&
            FieldOfficeArt.RestoreMask(true,true,true,true,true,true)==63,
            "visible restorations invalidate the lighting scene independently");
    }
}
