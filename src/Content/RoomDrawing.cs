namespace StardewPBR;

// A connected drawing can be part of a larger mural, repeated on Back
// and Buildings, with a few details from a separate row on Front. A hole
// in the stamp contributes no ownership, even when its map tile is solid.
internal sealed record RoomDrawing(Design Model,int Columns,params int[] Tiles)
{
    static RoomDrawing Back(int width,int thickness,int[] stamps,params RoomFold.Point[] sections)
    {
        var drawing=new RoomDrawing(Design.RoomWall,width,stamps);
        drawing.Fold=new RoomFold(drawing,thickness,sections);
        return drawing;
    }

    static readonly RoomDrawing[] Canvas=
    {
        Back(4,5,new[]{1025,1026,1027,1028,1057,1058,1059,1060,1089,1090,1091,1092},
            new(0,27,48),new(16,11,32),new(27,0,32),new(37,0,32),new(48,11,32),new(64,27,48))
    };
    internal static RoomDrawing[]? For(string sheet,int columns)=>(sheet,columns) switch {
        ("towninterior",32)=>Canvas,
        ("island_fieldoffice_tilesheet",FieldOfficeArt.Columns)=>FieldOfficeArt.Drawings,
        _=>null
    };

    internal RoomFold? Fold {get; private set;}
    internal readonly int Anchor=Array.FindIndex(Tiles,i=>i>=0);
    internal int Rows=>Tiles.Length/Columns;
    internal bool Contains(int u,int v,int tile)=>(uint)u<Columns && (uint)v<Rows &&
        tile>=0 && Tiles[v*Columns+u]==tile;

    internal bool Complete(Func<int,int,int,bool> present)
    {
        for(int i=0;i<Tiles.Length;i++)
            if(Tiles[i]>=0 && !present(i%Columns,i/Columns,Tiles[i]))return false;
        return true;
    }
}
