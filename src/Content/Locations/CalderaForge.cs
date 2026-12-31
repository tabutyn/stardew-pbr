using System.Numerics;

namespace StardewPBR;

internal static class CalderaArt
{
    internal static float BuddyBob(float milliseconds,int index)=>
        4*(float)Math.Sin(milliseconds/500d+index*100d);

    internal static float BuddyBottom(float bob)=>bob+4*(12-(int)bob/2);

    internal static bool Sheet(string asset) =>
        asset.Replace((char)92,'/').Equals("Maps/Mines/volcano_caldera",StringComparison.OrdinalIgnoreCase);

    internal static bool Tile(int x,int y,int index)
    {
        if((uint)x>=8 || (uint)y>=5 || index<0)return false;
        return (x,y) switch
        {
            (>=2 and <=5,0)=>index==111+x,
            (3,1)=>index is 152 or 161 or 170 or 179,
            (4,1)=>index is 108 or 109 or 110 or 117,
            (_,1)=>index==144+x,
            (3,2)=>index is 123 or 124 or 156,
            (4,2)=>index is 133 or 134 or 157,
            (_,2)=>index==153+x,
            (not (3 or 4),3)=>index==162+x,
            (0 or 7,4)=>index==171+x,
            _=>false
        };
    }

    internal static bool Native(Func<int,int,bool> lava,Func<int,int,int> forge)=>
        lava(21,18) && lava(12,26) && lava(30,29) &&
        (forge(21,20),forge(24,20),forge(21,21),forge(24,21))==(146,149,155,158);

    internal static bool LavaFloor(string asset,int id,int columns)=>
        id>=0 && columns==VolcanoArt.Columns && VolcanoArt.Sheet(asset) && MoltenTile(asset,id%columns,id/columns);

    internal static bool LavaInk(uint ink)
    {
        uint red=ink&255,green=ink>>8&255,blue=ink>>16&255;
        return red>=194 && red>green+22 && red>blue+40;
    }

    internal static bool CoolingRim(string asset,int id)=>
        id>=0 && Sheet(asset) && MoltenTile(asset,id%9,id/9);

    // The animated lava runs under the rail elbows. Its sheet quads
    // and the dark cooling margin are the continuous ground surface.
    internal static bool MoltenTile(string asset,int col,int row)
    {
        if(col<0 || row<0)return false;
        asset=asset.Replace((char)92,'/');
        if(asset.Equals("Maps/Mines/volcano_dungeon",StringComparison.OrdinalIgnoreCase))
            return col<=2 && row is >=20 and <=23;
        return col<9 && Sheet(asset) && col+9*row is 49 or 50 or 51 or >=58 and <=61 or >=67 and <=70;
    }
}

internal sealed partial class Builder
{
    void MapCalderaForge()
    {
        // A low working apron projects in front of the rear furnace.
        Box(37,91,4,46,0,4);
        Box(42,86,8,38,4,6);
        Box(43,85,33,56,6,23);
        Box(46,82,37,55,23,35);
        Box(44,84,33,56,35,37);

        for(int side=0;side<2;side++)
        {
            float X(float x)=>side==0?x:128-x;
            float p=X(40);
            Turn(p,26,5,4.5f,12,(4,1),(7,1),(8,.82f),(35,.82f),(36,.94f),(41,.94f),(43,.60f));
            Box(p-7,p+7,19,34,4,10);
            ForgePipe(5.6f,P(X(7),12,5),P(X(7),12,11),P(X(12),12,16),
                P(X(26),13,16),P(X(37),18,13));
            ForgePipe(5.1f,P(X(17),47,10),P(X(17),47,17),P(X(21),46,22),
                P(X(29),44,22),P(X(36),41,21));
        }
    }

    // Transport the circular section along the tangent of each elbow.
    // The elevated segments have real undersides for light rays.
    void ForgePipe(float radius,params Vector3[] path)
    {
        const int sides=10;
        var rings=new Vector3[path.Length,sides];
        var axis=new Vector3[path.Length];
        for(int i=0;i<path.Length;i++)
        {
            axis[i]=Vector3.Normalize(path[Math.Min(i+1,path.Length-1)]-path[Math.Max(i-1,0)]);
            var u=Vector3.Normalize(Vector3.Cross(axis[i],Vector3.UnitY));
            var v=Vector3.Cross(axis[i],u);
            for(int j=0;j<sides;j++)
            {
                float t=2*MathF.PI*j/sides;
                rings[i,j]=path[i]+radius*(u*MathF.Cos(t)+v*MathF.Sin(t));
            }
        }
        for(int j=0;j<sides;j++)
        {
            int k=(j+1)%sides,last=path.Length-1;
            for(int i=0;i<last;i++)
            {
                var a=rings[i,j];var b=rings[i,k];var c=rings[i+1,k];var d=rings[i+1,j];
                Quad(a,b,c,d,(a+b+c+d)*.25f-(path[i]+path[i+1])*.5f);
            }
            Tri(path[0],rings[0,j],rings[0,k],-axis[0]);
            Tri(path[last],rings[last,j],rings[last,k],axis[last]);
        }
    }
}
