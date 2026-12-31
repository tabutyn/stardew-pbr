namespace StardewPBR;

internal sealed partial class Terrain
{
    readonly byte[]? minePaint;

    byte[]? mineRgb;
    byte[]? chamber;
    internal bool CaveFace(int i)=>chamber?[i]==MineLobbyArt.Rock;
    internal bool CaveContact(int a,int b)=>chamber!=null &&
        (CaveFace(a) && chamber[b]==MineLobbyArt.Floor || CaveFace(b) && chamber[a]==MineLobbyArt.Floor);
    internal bool DungeonWallField {get;private set;}

    internal bool OrbitBackdropAt(int x,int y)
    {
        var tile=Tile(x,y);
        if(tile.OrbitBackdrop)return true;
        int i=y*w+x;
        if(orbitMatte?[i]==true)return !tile.IslandShore || !CavernCourse(i);
        if(summitPaint?[i]==SummitArt.Sky)return true;
        if(minePaint==null)return false;
        return minePaint[i]==MineLobbyArt.Void || minePaint[i]==0 && mineRgb is { } rgb &&
            (rgb[i*3]|rgb[i*3+1]|rgb[i*3+2])==0;
    }

    void FitMineWalls(Frame frame)
    {
        if(minePaint==null)return;
        mineRgb=frame.Rgb;
        DungeonWallField=frame.World.EntryRoom!=null || Array.IndexOf(minePaint,MineLobbyArt.Floor)>=0;
        if(DungeonWallField)
        {
            FitDungeonWalls(minePaint,frame);
            return;
        }
        // Infer the lobby floor from uncovered Back paint. Classify
        // lateral contacts too, so a north/south return knows which side
        // faces the room. Rails and fixtures are never support edges.
        var room=(byte[])minePaint.Clone();
        for(int i=0;i<room.Length;i++)
        {
            if(room[i]!=0)continue;
            if((frame.Rgb[3*i]|frame.Rgb[3*i+1]|frame.Rgb[3*i+2])==0)
                room[i]=MineLobbyArt.Void;
            else if(frame.Sprites[frame.Owner[i]].Kind is Kind.Ground or Kind.Paving)
                room[i]=MineLobbyArt.Floor;
        }
        FitDungeonWalls(room,frame);
    }
}
