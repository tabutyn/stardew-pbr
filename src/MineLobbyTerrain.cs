namespace StardewPBR;

internal sealed partial class Terrain
{
    readonly byte[]? minePaint;

    byte[]? mineRgb;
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
        // The lobby has no explicit floor channel. Seed the same chamber
        // solver from exposed feet only. A single hole inside a wall
        // (e.g. rail or lamp ink) must not split an entire vertical strip.
        var room=(byte[])minePaint.Clone();
        for(int y=1;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(room[i-w]!=MineLobbyArt.Rock || room[i]!=0 ||
               frame.Sprites[frame.Owner[i]].Kind is not (Kind.Ground or Kind.Paving) ||
               frame.Rgb[i*3]<=5)continue;
            bool open=true;
            for(int d=1;d<=4 && y+d<h;d++)
                if(minePaint[i+d*w]==MineLobbyArt.Rock){open=false;break;}
            if(open)room[i]=MineLobbyArt.Floor;
        }
        FitDungeonWalls(room,frame);
    }
}
