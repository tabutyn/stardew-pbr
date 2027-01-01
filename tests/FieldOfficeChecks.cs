namespace StardewPBR;

internal static class FieldOfficeChecks
{
    internal static void Run(Action<bool,string> check)
    {
        RoomDrawing Drawing(Design id)=>FieldOfficeArt.Drawings.First(t=>t.Model==id);
        var display=Drawing(Design.MapFieldTable);
        bool Manifest(int x,int y,int id)=>id==(y==0?117:53+y*10)+x;
        check(display.Complete(Manifest) && !display.Complete((x,y,i)=>x!=1 && Manifest(x,y,i)) &&
            FieldOfficeArt.Sheet(@"Maps\Island_FieldOffice_Tilesheet") && !FieldOfficeArt.Sheet("Maps/IslandNorth"),
            "field office geometry requires native landmarks and atlas");
        check(display.Contains(1,0,118) &&
            display.Contains(1,2,74) &&
            !display.Contains(2,2,74) &&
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
        check(Drawing(Design.MapFieldCanvas).Contains(4,2,24) &&
            !FieldOfficeArt.Ink(Design.MapFieldCanvas,49,43,81,52,18) &&
            FieldOfficeArt.Ink(Design.MapFieldCanvas,49,38,25,30,19) &&
            FieldOfficeArt.FloorBehind(Design.MapFieldTable,49,100) &&
            !FieldOfficeArt.FloorBehind(Design.MapFieldCanvas,49,56),
            "rear canvas and hidden mat keep their own layers and depth");
        var wall=Builder.Make(Design.MapFieldCanvas,160,80,19);
        check(Enumerable.Range(41,78).All(x=>wall.Column(x,2)>=45 && wall.Underside(x,2)<=0) &&
            Drawing(Design.MapFieldSurvey).Contains(1,0,25) && Drawing(Design.MapFieldSurvey).Contains(0,1,34) &&
            FieldOfficeArt.Ink(Design.MapFieldSurvey,73,42,51,32,11),
            "the full chart hangs on the same continuous wall as the plaques");
        var desk=Drawing(Design.MapFieldDesk);
        check(desk.Contains(0,0,29) && desk.Contains(1,1,58) &&
            FieldOfficeArt.Ink(Design.MapFieldDesk,150,44,86,25,33) &&
            FieldOfficeArt.Ink(Design.MapFieldDesk,120,80,86,25,33) &&
            !FieldOfficeArt.Ink(Design.MapFieldDesk,120,98,62,84,52),
            "the entire lamp and rail belong to the desk while the mat stays below it");
        var vessel=Builder.Make(Design.MapFieldPot,16,16,Designs.Depth(Design.MapFieldPot,16,16,0));
        check(vessel.Column(8,5)<2 && vessel.Column(1,5)>=5 && vessel.Column(14,5)>=5,
            "both planter rims have an open cavity for the restored plant");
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
