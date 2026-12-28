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
        var bases=new int[w*h];
        var slopes=new float[w*h];
        for(int x=0;x<w;x++)
        for(int bottom=h;bottom>0;)
        {
            int end=bottom--;
            if(minePaint[bottom*w+x]!=MineLobbyArt.Rock)continue;
            int first=bottom;
            while(first>0)
            {
                int above=first-1;
                // Small gaps between stones share the same wall foundation.
                // Their own matte still controls which pixels are drawn.
                while(above>=0 && first-above<=3 && minePaint[above*w+x]!=MineLobbyArt.Rock)above--;
                if(above<0 || first-above>3)break;
                first=above;
            }
            int at=end*w+x;
            bool landing=end<h && minePaint[at]!=MineLobbyArt.Void &&
                frame.Sprites[frame.Owner[at]].Kind is Kind.Ground or Kind.Paving &&
                frame.Rgb[at*3]>5;
            float slope=landing?.9f:.42f;
            for(int row=first;row<end;row++)
            {
                int i=row*w+x;
                if(minePaint[i]!=MineLobbyArt.Rock)continue;
                bases[i]=end;
                slopes[i]=slope;
            }
            bottom=first;
        }

        float Edge(int i,int neighbor,int y)
        {
            float here=MineLobbyArt.Rise(bases[i]-y,slopes[i]);
            if((uint)neighbor>=w)return here;
            int j=i-i%w+neighbor;
            if(bases[j]==0 || Math.Abs(bases[i]-bases[j])>6)return here;
            return (here+MineLobbyArt.Rise(bases[j]-y,slopes[j]))*.5f;
        }
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(bases[i]==0)continue;
            var grade=new BankCell(Edge(i,x-1,y),Edge(i,x+1,y),Edge(i,x+1,y+1),Edge(i,x-1,y+1));
            gradedCourses[i]=grade;
            face[i]=16;
            elevation[i]=(short)MathF.Floor(grade.Center);
        }
    }
}
