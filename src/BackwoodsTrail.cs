namespace StardewPBR;

internal static class BackwoodsTrail
{
    // The southern flight has one more plank course than the common
    // three-course stair. Both checks are on the native three-wide run.
    internal const int Left=204,Right=260,Top=505,Bottom=592;
    internal const int WestCheek=12*16,EastCheek=17*16;
    internal const int ShortcutTop=18*16+8,ShortcutBottom=23*16;
    internal const byte Landing=1,Step=2,Foot=3,Apron=4,Shortcut=5,Surround=6;

    internal static bool Native(Func<int,int,int> back,Func<int,int,int> wall)
    {
        if((back(13,31),back(14,31),back(15,31))!=(736,769,737) ||
            (back(13,36),back(14,36),back(15,36))!=(752,768,753) ||
            (wall(12,31),wall(16,31),wall(12,36),wall(16,36))!=(419,416,394,391) ||
            back(14,37)!=512)return false;
        for(int y=32;y<36;y++)
        for(int x=13;x<=15;x++)
            if(back(x,y) is not (338 or 339))return false;
        return true;
    }

    internal static bool NativeShortcut(Func<int,int,int> back,Func<int,int,int> wall)=>
        (back(38,18),back(39,18),back(38,22),back(39,22))==(288,289,338,339) &&
        (wall(37,18),wall(40,18),wall(37,22),wall(40,22))==(444,441,544,541) &&
        Enumerable.Range(19,3).All(y=>(back(38,y),back(39,y))==(337,339));

    internal static bool ShortcutTread(int x,int y)=>x is 38 or 39 && y is >=18 and <=22;

    // Fence posts and the pen collision cells sit on the same grass as
    // the path. Wet tiles and actual rock courses cannot extend the run.
    internal static bool TerraceInk(int wall)=>wall is 102 or 111 or 113 or 114 or 125 or 126 or
        136 or 232 or 257 or 307 or 383 or 384 or 385 or 386 or 411 or 436;

    internal static HashSet<(int X,int Y)> Measure(int width,Func<int,int,bool> walkable)
    {
        var visits=new HashSet<(int X,int Y)>();
        var queue=new Queue<(int X,int Y)>();
        void Visit(int x,int y)
        {
            if((uint)x>=width || y<0 || y>30 || x>=22 && y>=28 ||
                visits.Contains((x,y)) || !walkable(x,y))return;
            visits.Add((x,y));
            queue.Enqueue((x,y));
        }
        Visit(14,30);
        while(queue.TryDequeue(out var p))
        {
            Visit(p.X-1,p.Y);Visit(p.X+1,p.Y);
            Visit(p.X,p.Y-1);Visit(p.X,p.Y+1);
        }
        return visits;
    }

    internal static byte Band(int x,int y,HashSet<(int X,int Y)> raised,bool shortcut=false)
    {
        if(shortcut && x is 38 or 39 && y is >=18 and <=24)return ShortcutTread(x,y)?Shortcut:Foot;
        if(x is >=12 and <=16 && y is >=31 and <=36)return Step;
        if(x is >=13 and <=15 && y is 37 or 38)return Foot;
        if(raised.Contains((x,y)))return Landing;
        // Retain the native map identification in a capture that contains
        // only the high shelf or road, far from either staircase.
        return x is 11 or 17 && y is >=29 and <=36?Apron:Surround;
    }

    internal static float GrassHeight(int x,int y)
    {
        int edge=x<WestCheek?WestCheek-x:x-EastCheek;
        float lateral=Math.Clamp(1-edge/16f,0,1);
        return Height(y)*lateral*Math.Clamp((y-464)/32f,0,1);
    }

    internal static float ShortcutHeight(int worldRow)=>
        WalkLevels.Rise*Math.Clamp((ShortcutBottom-worldRow)/(float)(ShortcutBottom-ShortcutTop),0,1);

    internal static float Height(int worldRow)=>
        WalkLevels.Rise*Math.Clamp((Bottom-worldRow)/(float)(Bottom-Top),0,1);
}

internal sealed partial class Terrain
{
    void FitBackwoodsTrail(MapWindow area)
    {
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            byte band=Tile(x,y).BackwoodsBand;
            if(band is 0 or BackwoodsTrail.Surround)continue;
            int worldColumn=x+area.X,worldRow=y+area.Y;
            if(band==BackwoodsTrail.Step &&
                (worldColumn<BackwoodsTrail.WestCheek || worldColumn>=BackwoodsTrail.EastCheek))continue;
            int i=y*w+x;
            face[i]=0;
            crossGrades.Remove(i);
            traced.Remove(i);
            crossSlope.Remove(i);
            if(band==BackwoodsTrail.Apron)
            {
                float Z(int u,int v)=>BackwoodsTrail.GrassHeight(worldColumn+u,worldRow+v);
                var cell=new BankCell(Z(0,0),Z(1,0),Z(1,1),Z(0,1));
                crossGrades[i]=cell;
                face[i]=15;
                elevation[i]=(short)MathF.Floor(cell.Center);
            }
            else if(band==BackwoodsTrail.Step && worldRow>=BackwoodsTrail.Top && worldRow<BackwoodsTrail.Bottom)
                SetIncline(i,BackwoodsTrail.Height(worldRow),BackwoodsTrail.Height(worldRow+1));
            else if(band==BackwoodsTrail.Shortcut && worldRow>=BackwoodsTrail.ShortcutTop && worldRow<BackwoodsTrail.ShortcutBottom)
                SetIncline(i,BackwoodsTrail.ShortcutHeight(worldRow),BackwoodsTrail.ShortcutHeight(worldRow+1));
            else
                elevation[i]=(short)(band==BackwoodsTrail.Foot?0:WalkLevels.Rise);
        }
    }
}
