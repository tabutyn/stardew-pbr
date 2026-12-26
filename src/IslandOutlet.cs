namespace StardewPBR;

internal static class IslandOutlet
{
    internal const int Left=31*16,Right=35*16,Top=51*16+12,Bottom=57*16;
    internal const int BankWidth=56,SouthRun=28,NorthRun=76;

    internal static bool Native(Func<int,int,int> rock,Func<int,int,int> ground,Func<int,int,int> boards)=>
        Terrain.WaterfallArch(30,51,rock)==1 &&
        (rock(31,52),rock(34,52),rock(31,53),rock(34,53))==(758,760,779,782) &&
        (ground(31,52),ground(34,52),ground(31,56),ground(34,56))==(1246,1246,1246,1246) &&
        (boards(32,53),boards(33,53))==(937,938) && (rock(32,56),rock(33,56))==(302,303);

    internal static bool Covers(int x,int y)=>x>=27 && x<=38 && y>=47 && y<59;
}

internal sealed partial class Terrain
{
    internal bool OutletGrade(int i)=>face[i]==17;

    void FitIslandOutlet(MapWindow area)
    {
        const int high=WalkLevels.Rise;
        int left=IslandOutlet.Left-area.X,right=IslandOutlet.Right-area.X;
        int top=IslandOutlet.Top-area.Y,bottom=IslandOutlet.Bottom-area.Y;
        int north=top-IslandOutlet.NorthRun,south=bottom+IslandOutlet.SouthRun;
        int first=Math.Max(0,left-IslandOutlet.BankWidth),last=Math.Min(w,right+IslandOutlet.BankWidth);
        int start=Math.Max(0,north),end=Math.Min(h,south);
        if(first>=last || start>=end)return;

        float Edge(int x,int y,int corner)
        {
            if((uint)x>=w || (uint)y>=h)return 0;
            int i=y*w+x;
            if(HasCorners(i))
            {
                var cell=Corners(i);
                return Math.Min(0,corner switch {0=>cell.A,1=>cell.B,2=>cell.C,_=>cell.D});
            }
            return Math.Min(0,Height(i));
        }
        float Inner(int x,int y,bool east)
        {
            int u=east?x-1:x;
            if(y==bottom)return Edge(u,y-1,east?2:3);
            return Edge(u,y,east?1:0);
        }
        float[] Rim(int x,bool east)
        {
            var limits=new float[bottom-north+1];
            for(int y=bottom;y>=north;y--)
            {
                float placed=y<top?high:Inner(x,y,east);
                // Descending screen rows cannot go backwards in world Y.
                limits[y-north]=y==bottom?placed:Math.Min(placed,limits[y+1-north]+1);
            }
            return limits;
        }
        var west=Rim(left,false);
        var east=Rim(right,true);
        // The two dry middle tiles end the pool a row before its wet
        // corners. Follow that turn instead of building a box behind it.
        int SouthToe(int x)=>bottom-Math.Min(16,Math.Min(x-left,right-x));
        var downstream=new float[right-left+1];
        for(int x=left+1;x<right;x++)downstream[x-left]=Edge(x,SouthToe(x)-1,3);
        static float Ease(float t)
        {
            t=Math.Clamp(t,0,1);
            return t*t*(3-2*t);
        }
        float Rise(float z,float t)=>z+(high-z)*Ease(t);
        float Z(int x,int y)
        {
            if(x>left && x<right)return Rise(downstream[x-left],(y-SouthToe(x))/(float)IslandOutlet.SouthRun);
            bool onWest=x<=left;
            float edge=(onWest?west:east)[Math.Min(y,bottom)-north];
            float distance=onWest?left-x:x-right;
            float z=Rise(edge,distance/IslandOutlet.BankWidth);
            return y<=bottom?z:Rise(z,(y-bottom)/(float)IslandOutlet.SouthRun);
        }

        for(int y=start;y<end;y++)
        for(int x=first;x<last;x++)
        {
            if(x>=left && x<right && y<Math.Min(SouthToe(x),SouthToe(x+1)))continue;
            int i=y*w+x;
            if(Tile(x,y) is not {Water:false,Deck:false,SurfaceZ:null,Material:null} ||
                face[i]!=0 || elevation[i]!=high)continue;
            var cell=new BankCell(Z(x,y),Z(x+1,y),Z(x+1,y+1),Z(x,y+1));
            if(cell.A==high && cell.B==high && cell.C==high && cell.D==high)continue;
            crossGrades[i]=cell;
            face[i]=17;
            elevation[i]=(short)MathF.Floor(cell.Center);
        }
    }
}
