namespace StardewPBR;

internal sealed partial class Terrain
{
    readonly record struct HilltopCourse(int Start,int Rim,int Toe,int End,float High,int Low)
    {
        public float At(int row)
        {
            if(row<=Start)return High;
            if(row<Rim)return High+(Toe+Low-Rim-High)*((row-Start)/(float)(Rim-Start));
            return Math.Max(Low,Toe+Low-row);
        }
    }

    // Average only shared corners. The sprite still defines the rim and
    // toe in screen space. In world space the adjacent strips share the
    // very same edge from the upper slope down to the lower floor.
    void JoinHilltopCourse(int left,HilltopCourse?[] columns)
    {
        for(int col=1;col+1<columns.Length;col++)
        {
            if(columns[col]!=null || columns[col-1] is not HilltopCourse a ||
               columns[col+1] is not HilltopCourse b || Math.Abs(a.Rim-b.Rim)>4 ||
               Math.Abs(a.Toe-b.Toe)>4)continue;
            var gap=new HilltopCourse((a.Start+b.Start)/2,(a.Rim+b.Rim)/2,
                (a.Toe+b.Toe)/2,Math.Max(a.End,b.End),(a.High+b.High)*.5f,a.Low);
            bool dry=true;
            for(int y=gap.Start;y<gap.End && dry;y++)dry=HilltopDry(Tile(left+col,y));
            if(dry)columns[col]=gap;
        }

        for(int col=0;col<columns.Length;col++)
        {
            if(columns[col] is not HilltopCourse current)continue;
            var west=col>0?columns[col-1]??current:current;
            var east=col+1<columns.Length?columns[col+1]??current:current;
            int first=Math.Min(current.Start,Math.Min(west.Start,east.Start));
            int end=Math.Max(current.End,Math.Max(west.End,east.End));
            int x=left+col;
            for(int y=first;y<end;y++)
            {
                if(!HilltopDry(Tile(x,y)))continue;
                float a=current.At(y),b=current.At(y+1);
                var cell=new BankCell((west.At(y)+a)*.5f,(east.At(y)+a)*.5f,
                    (east.At(y+1)+b)*.5f,(west.At(y+1)+b)*.5f);
                SetHilltopCell(x,y,cell,y>=current.Rim && y<current.Toe);
            }
        }
    }

    // The small lip beside the stairs belongs to the side of the raised
    // ground. Grade the surrounding grass across the opening, then drop
    // vertically only through the painted lip before rejoining the grade.
    void FitHilltopShoulder(SpriteProfiles art,int left,int cap,int stairs)
    {
        const int width=32;
        int top=cap-16,end=cap+32;
        if(left<1 || left+width>=w || top<1 || end>=h)return;
        var basis=new float[width+2,end-top+2];
        for(int col=0;col<width+2;col++)
        for(int y=top;y<=end+1;y++)
        {
            int i=y*w+left-1+col;
            basis[col,y-top]=HasCorners(i)?Corners(i).Top:
                IsRamp(i)||Traced(i)?Edges(i).Top:Height(i);
        }

        var rims=new int[width+2];
        var toes=new int[width+2];
        for(int col=1;col<=16;col++)
        {
            int x=left-1+col;
            int rim=cap;
            while(rim<cap+16 && art.Sample(x,rim)==0)rim++;
            if(rim==cap+16)continue;
            int toe=rim;
            while(toe<rim+8 && art.Sample(x,toe)!=0)toe++;
            if(toe-rim<4)continue;
            rims[col]=rim;
            toes[col]=toe;
        }

        float Grass(int col,int y)
        {
            int row=y-top;
            float original=basis[col,row];
            float across=(col-1)/31f;
            float weight=Math.Clamp(Math.Min(Math.Min(col-1,32-col)/4f,
                Math.Min((y-top)/12f,(end-y)/8f)),0,1);
            // The treads set the west elevation. The east side meets
            // the existing shoulder, which is higher in this bay.
            float upper=Math.Max(stairs,basis[width+1,row]);
            float slope=stairs+(upper-stairs)*across;
            return original+(slope-original)*weight;
        }

        float Grade(int col,int y)
        {
            float z=Grass(col,y);
            int rim=rims[col],toe=toes[col];
            if(rim==0 || y>=toe)return z;
            float plane=toe+Grass(col,toe);
            if(y>=rim)return plane-y;
            return z+(plane-rim-Grass(col,rim))*Math.Clamp((y-top)/(float)(rim-top),0,1);
        }

        for(int col=1;col<=width;col++)
        {
            int x=left-1+col;
            var west=new float[end-top+1];
            var east=new float[end-top+1];
            for(int y=end;y>=top;y--)
            {
                int row=y-top,i=y*w+x;
                float leftZ=basis[col,row],rightZ=leftZ;
                if(HasCorners(i))
                {
                    var existing=Corners(i);
                    leftZ=existing.A;
                    rightZ=existing.B;
                }
                bool fixedEdge=IsFace(i) || !HilltopDry(Tile(x,y));
                float weight=fixedEdge?0:Math.Clamp(Math.Min(y-top,end-y)/6f,0,1);
                float center=Grade(col,y);
                west[row]=leftZ+((center+Grade(col-1,y))*.5f-leftZ)*weight;
                east[row]=rightZ+((center+Grade(col+1,y))*.5f-rightZ)*weight;
                // Keep the projected row sequence moving forward where
                // the shoulder reconnects to an uneven lower rim.
                if(y==end || fixedEdge)continue;
                west[row]=Math.Min(west[row],west[row+1]+1);
                east[row]=Math.Min(east[row],east[row+1]+1);
            }
            for(int y=top;y<end;y++)
            {
                if(!HilltopDry(Tile(x,y)) || IsFace(y*w+x))continue;
                int row=y-top;
                var cell=new BankCell(west[row],east[row],east[row+1],west[row+1]);
                SetHilltopCell(x,y,cell,rims[col]>0 && y>=rims[col] && y<toes[col]);
            }
        }
    }

    internal static bool HilltopCreekSite(Func<int,int,int> back,Func<int,int,int> wall)=>
        back(21,33)==1299 && back(20,34)==175 && wall(20,34)==175 &&
        wall(20,36)==384 && back(26,36)==657 && wall(26,36)==384;

    void SetHilltopCell(int x,int y,BankCell cell,bool wall)
    {
        int i=y*w+x;
        ClearHilltopJoin(i);
        traced.Remove(i);
        if(cell.A==cell.B && cell.A==cell.C && cell.A==cell.D && cell.A==MathF.Floor(cell.A))
        {
            face[i]=0;
        }
        else if(wall)
        {
            gradedCourses[i]=cell;
            face[i]=16;
        }
        else
        {
            crossGrades[i]=cell;
            face[i]=15;
        }
        elevation[i]=(short)MathF.Floor(cell.Center);
    }
}
