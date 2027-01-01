namespace StardewPBR;

// A connected drawing can be part of a larger mural, repeated on Back
// and Buildings, with a few details from a separate row on Front. A hole
// in the stamp contributes no ownership, even when its map tile is solid.
internal sealed record RoomDrawing(Design Model,int Columns,params int[] Tiles)
{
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
