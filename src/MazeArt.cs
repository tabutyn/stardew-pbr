using System.Numerics;

namespace StardewPBR;

internal static class MazeArt
{
    internal readonly record struct Hedge(Design Model,int X,int Y,int Width,int Height);

    internal static bool Native(bool shop,int wallTop,int towerFoot)=>shop && wallTop==654 && towerFoot==849;
    internal static bool Top(int tile)=>tile is >=563 and <=565 or >=626 and <=630;
    internal static bool Foot(int tile)=>tile is >=659 and <=661;
    internal static bool Side(int tile)=>tile is >=595 and <=597 or >=626 and <=630;
    internal static bool Leaf(int tile)=>Top(tile) || Foot(tile) || Side(tile);
    internal static bool Model(Design model)=>model is Design.MapMazeAcross or Design.MapMazeAlong or
        Design.MapMazeTower or Design.MapMazeHands;

    internal static bool Tile(Design model,int x,int y,int index)=>model switch
    {
        Design.MapMazeAcross=>y==0?Top(index):Foot(index),
        Design.MapMazeAlong=>Leaf(index),
        Design.MapMazeTower=>index==622+x+y*32,
        Design.MapMazeHands=>index==528+x+y*32,
        _=>false
    };

    internal static Vector2 OrbitPaint(Proxy proxy,Vector3 point,Vector3 normal,float level,Vector2 uv)
    {
        var art=proxy.Art;
        float depth=proxy.Front+level-point.Y;
        float z=point.Z-level;
        if(art.Design==Design.MapMazeAcross && normal.Y<.25f)
        {
            // Back and top borrow the native leaves, not the path below.
            float x=Math.Clamp(point.X,art.X+1,art.X+art.Width-1);
            float row=normal.Z>.35f?3+depth*.6f:Math.Clamp(28-z*.75f,8,28);
            return new(x,art.Y+row);
        }
        if(art.Design==Design.MapMazeAlong && normal.Y<.25f)
        {
            float x=Math.Clamp(point.X,art.X+2,art.X+art.Width-2);
            float row=Math.Clamp(proxy.Front-depth-z*.25f,art.Y+2,art.Y+art.Height-2);
            return new(x,row);
        }
        return uv;
    }

    internal static IEnumerable<Hedge> Trace(int width,int height,Func<int,int,int> solid,
        Func<int,int,int> front,Func<int,int,int> upper)
    {
        var used=new bool[width*height];
        bool Across(int x,int y)=>(Top(front(x,y)) || Top(upper(x,y)) || Top(solid(x,y))) &&
            Foot(solid(x,y+1)) && !used[y*width+x] && !used[(y+1)*width+x];
        // A top edge alone can hang over a passable secret path. Group it
        // with a physical hedge only when the native foot is solid.
        for(int y=0;y+1<height;y++)
        for(int x=0;x<width;)
        {
            int first=x++;
            if(!Across(first,y))continue;
            while(x<width && x-first<24 && Across(x,y))x++;
            Array.Fill(used,true,y*width+first,x-first);
            Array.Fill(used,true,(y+1)*width+first,x-first);
            yield return new(Design.MapMazeAcross,first,y,x-first,2);
        }
        for(int x=0;x<width;x++)
        for(int y=0;y<height;)
        {
            int first=y++;
            if(used[first*width+x] || !Leaf(solid(x,first)))continue;
            while(y<height && y-first<24 && !used[y*width+x] && Leaf(solid(x,y)))y++;
            yield return new(Design.MapMazeAlong,x,first,1,y-first);
        }
    }
}

internal sealed partial class Builder
{
    void MapMazeHedge(bool across)
    {
        if(across)
        {
            Box(0,100,1,14,0,13);
            Box(0,100,2,13,12,17);
            Box(0,100,3,12,16,19);
            return;
        }
        Box(1,15,0,100,0,13);
        Box(2,14,0,100,12,16);
        Box(3,13,0,100,15,18);
    }

    void MapMazeTower()
    {
        Box(1,63,1,35,0,5);
        Box(3,61,3,34,5,56);
        Box(7,57,6,31,56,70);
        Box(13,51,9,29,66,82);
        Roof(3,34,68,(3,76),(9,81),(31,94),(50,83),(61,76));
        Box(47,55,19,28,74,99);
        Box(45,57,17,30,96,101);
        Box(17,22,0,6,3,31);
        Box(40,45,0,6,3,31);
        Box(16,46,0,7,27,33);
    }

    void MapMazeHands()
    {
        Box(1,31,1,18,0,4);
        Turn(9,9,5,6.8f,10,(0,.7f),(4,1),(9,.83f),(16,.46f));
        Turn(22,9,4.6f,6.2f,10,(0,.74f),(4,.96f),(12,1),(19,.48f));
        Box(26,29,8,12,7,13);
    }
}
