namespace StardewPBR;

// The native stair cheeks straddle two mixed-atlas columns on each
// side. Resolve them as one bank around the same board profile used by
// the terrain editor, even when the captured view starts below the head.
internal sealed class StairCliffBank
{
    internal const int Width=48,Height=80,Parts=4;
    internal readonly int Left;
    internal readonly bool West;
    readonly CliffReliefField relief;
    readonly float[] toe=new float[Width+1],gap=new float[Height+1];
    readonly float[] looseStone=new float[(Width+1)*(Height+1)];

    internal StairCliffBank(int left,bool west,CliffReliefField relief)
    {
        Left=left;
        West=west;
        this.relief=relief;
        var joined=new bool[Width*Height];
        var pending=new Queue<(int X,int Y)>();
        void Visit(int x,int y)
        {
            if((uint)x>=Width || (uint)y>=Height || joined[y*Width+x] || !relief.Painted(x,y))return;
            joined[y*Width+x]=true;
            pending.Enqueue((x,y));
        }
        for(int x=0;x<Width;x++)Visit(x,32);
        while(pending.TryDequeue(out var p))
        {
            Visit(p.X-1,p.Y);Visit(p.X+1,p.Y);
            Visit(p.X,p.Y-1);Visit(p.X,p.Y+1);
        }
        var last=new int[Width];
        for(int x=0;x<Width;x++)
        {
            int y=Height-1;
            while(y>69 && !joined[y*Width+x])y--;
            last[x]=Math.Clamp(y+1,72,78);
            for(int row=Math.Max(y+1,70);row<Height;row++)
            {
                if(!relief.Painted(x,row))continue;
                int start=row;
                while(row<Height && relief.Painted(x,row))row++;
                for(int v=start+1;v<row;v++)
                {
                    float z=Math.Min(1.6f,.8f*Math.Min(v-start,row-v));
                    int i=v*(Width+1)+x;
                    looseStone[i]=Math.Max(looseStone[i],z);
                    looseStone[i+1]=Math.Max(looseStone[i+1],z);
                }
            }
        }
        for(int x=0;x<=Width;x++)
        {
            int At(int d)=>last[Math.Clamp(x+d,0,Width-1)];
            toe[x]=(At(-2)+2*At(-1)+2*At(0)+At(1))/6f;
        }
        var clear=new int[Height];
        for(int y=0;y<Height;y++)
        {
            int n=0;
            while(n<10 && !joined[y*Width+(west?Width-1-n:n)])n++;
            clear[y]=n;
        }
        for(int y=0;y<=Height;y++)
        {
            int At(int d)=>clear[Math.Clamp(y+d,0,Height-1)];
            gap[y]=(At(-2)+2*At(-1)+2*At(0)+At(1))/6f;
        }
    }

    internal float At(float x,int y,GroundRamp ramp)
    {
        int u=(int)x;
        float floor=ramp.Z(y);
        float front=u==Width?toe[u]:toe[u]+(toe[u+1]-toe[u])*(x-u);
        float z=new CliffPlane(front,ramp.Low,ramp.Shelf).Height(y);
        float rim=Math.Clamp(Math.Min(z-ramp.Low,ramp.Shelf-z)/6,0,1);
        float distance=West?Width-x:x;
        float bevel=Math.Clamp((distance-gap[y]*.85f)/2.5f,0,1);
        float inside=bevel*bevel*(3-2*bevel);
        float previous=Math.Min(1,Math.Min(x,Width-x)/4);
        float chip=looseStone[y*(Width+1)+u];
        if(u<Width)chip+=(looseStone[y*(Width+1)+u+1]-chip)*(x-u);
        z=Math.Max(floor+chip,z+relief.Depth(u,y)*rim*previous);
        return Math.Clamp(floor+(z-floor)*inside,ramp.Low,ramp.Shelf);
    }
}

internal sealed partial class Terrain
{
    void FitMountainTrailCliffs(Frame frame)
    {
        if(!frame.Reconstruction.Calibrated || frame.Profiles?.MountainTrailCliffs is not { Count:>0 } banks)return;
        var area=frame.Area;
        var ramp=MountainTrailSteps.Stair.Ramp;
        ramp=ramp with {Ease=GroundRamp.ApproachEase(ramp.Bottom-ramp.Top,ramp.High-ramp.Low,frame.Reconstruction)};
        foreach(var bank in banks)
        for(int row=Math.Max(area.Y,0);row<Math.Min(area.Y+h,StairCliffBank.Height);row++)
        for(int col=Math.Max(bank.Left,area.X);col<Math.Min(bank.Left+StairCliffBank.Width,area.X+w);col++)
        {
            int x=col-area.X,y=row-area.Y,i=y*w+x;
            var tile=Tile(x,y);
            if(!HilltopDry(tile) || Bank(i) || CoastAt(x,y)!=null || tile.NativeGrade.HasValue || tile.CliffOpening)continue;
            int s=col-bank.Left;
            float Z(int r,float u)=>bank.At(s+u,r,ramp);
            BankCell Section(int r)=>new(Z(r,0),Z(r,1),Z(r+1,1),Z(r+1,0));
            static bool Detailed(BankCell c)=>Math.Abs(c.Normal.X)>.35f;
            var cell=Section(row);
            bool tread=row<ramp.Bottom && cell.A==ramp.Z(row) && cell.B==cell.A &&
                cell.C==ramp.Z(row+1) && cell.D==cell.C;
            SetHilltopCell(x,y,cell,!tread);
            if(!GradedCourse(i) || !Detailed(cell))continue;
            // Match the undivided front beyond a turn in the cheek,
            // including when the adjoining row is outside the viewport.
            bool top=row>0 && !Detailed(Section(row-1));
            bool bottom=row+1<StairCliffBank.Height && !Detailed(Section(row+1));
            float Upper(float t)=>top?cell.A+(cell.B-cell.A)*t:Z(row,t);
            float Lower(float t)=>bottom?cell.D+(cell.C-cell.D)*t:Z(row+1,t);
            var detail=new BankCell[StairCliffBank.Parts];
            for(int k=0;k<detail.Length;k++)
            {
                float a=k/(float)detail.Length,b=(k+1)/(float)detail.Length;
                detail[k]=new(Upper(a),Upper(b),Lower(b),Lower(a));
            }
            returnDetail[i]=detail;
        }
    }
}
