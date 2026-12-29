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

    internal static ElevationEdits HilltopStairGuides(ElevationEdits survey)=>survey with {
        Stairs=survey.Stairs.Concat(new StairGuide[]{
            new(true,128,201,160,201),new(false,128,272,160,272),
            new(true,496,345,528,345),new(false,496,416,528,416),
            new(true,1008,345,1040,345),new(false,1008,416,1040,416),
            new(true,992,713,1040,713),new(false,992,784,1040,784),
            new(true,240,729,288,729),new(false,240,800,288,800)
        }).Distinct().ToArray()
    };

    internal static bool HilltopCreekSite(Func<int,int,int> back,Func<int,int,int> wall)=>
        back(21,33)==1299 && back(20,34)==175 && wall(20,34)==175 &&
        wall(20,36)==384 && back(26,36)==657 && wall(26,36)==384;

    static readonly (int X,int Bank,int Grass)[] CreekShoulder={
        (240,488,534),(256,496,534),(279,496,534),(304,514,548),(322,528,557),
        (342,542,569),(366,544,574),(448,544,577),(470,546,590),(496,546,592),(512,550,592)
    };

    void FitHilltopCreek(MapWindow area)
    {
        if(!tiles.Any(tile=>tile.HilltopCreek))return;
        const int left=240,right=512,top=480,bottom=592;
        int firstX=Math.Max(0,left-area.X),lastX=Math.Min(w,right-area.X);
        int firstY=Math.Max(0,top-area.Y),lastY=Math.Min(h,bottom-area.Y);
        if(firstX>=lastX || firstY>=lastY)return;
        int stride=lastX-firstX+1;
        var corners=new float[stride*(lastY-firstY+1)];
        int Point(int x,int y)=>(y-firstY)*stride+x-firstX;
        for(int y=firstY;y<=lastY;y++)
        for(int x=firstX;x<=lastX;x++)
        {
            int col=x+area.X,row=y+area.Y;
            int xx=Math.Min(x,w-1),yy=Math.Min(y,h-1),j=yy*w+xx;
            float prior=HasCorners(j)?Corners(j).A:Height(j);
            float weight=Smooth(Math.Min(col-left,right-col)/24f);
            float grade=CreekGrade(col,row);
            if(col<256)grade=Math.Max(prior,grade);
            corners[Point(x,y)]=prior+(grade-prior)*weight;
        }

        for(int y=firstY;y<lastY;y++)
        for(int x=firstX;x<lastX;x++)
        {
            int i=y*w+x;
            var tile=Tile(x,y);
            if(!tile.HilltopCreek || !HilltopDry(tile) || IsFace(i) || IsRamp(i) || Bank(i) ||
                CoastAt(x,y)!=null)continue;
            int p=Point(x,y);
            float lo=corners[p],hi=corners[p+1],above=corners[p+stride],below=corners[p+stride+1];
            if(lo>above+1 || hi>below+1)continue;
            SetHilltopCell(x,y,new(lo,hi,below,above),false);
        }
    }

    static float CreekGrade(int x,int row)
    {
        for(int i=1;i<CreekShoulder.Length;i++)
        {
            var a=CreekShoulder[i-1];
            var b=CreekShoulder[i];
            if(x>b.X && i+1<CreekShoulder.Length)continue;
            float u=(x-a.X)/(float)(b.X-a.X);
            float low=a.Bank+(b.Bank-a.Bank)*u,high=a.Grass+(b.Grass-a.Grass)*u;
            return WalkLevels.HilltopRise*Smooth((row-low)/(high-low));
        }
        return 0;
    }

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

internal sealed partial class Terrain
{
    // These are reverse cliffs: their silhouettes are on Front and the
    // player's floor runs behind them. There is no visible toe from which
    // the southern wall solver could infer a rise.
    void FitHilltopShelves(Frame frame)
    {
        if(frame.TerrainSprites is not { } map || map.Wall(56,5)!=441 ||
            map.Wall(33,20)!=439 || map.Wall(76,51)!=365)return;
        var area=frame.Area;
        int rise=terraceRise;
        var guides=new Dictionary<int,List<int>>();
        if(frame.ElevationEdits is { } drawing)
        {
            var crests=drawing.CrestEdges.ToHashSet();
            foreach(var s in drawing.Stencils)
            {
                if(s.Line!=CliffLine.Crest && !crests.Contains(s.Edge))continue;
                for(int col=Math.Min(s.AX,s.BX);col<Math.Max(s.AX,s.BX);col++)
                {
                    if(!guides.TryGetValue(col,out var rows))guides[col]=rows=new();
                    rows.Add((s.AY+s.BY+1)/2);
                }
            }
        }
        int Rim(int col,int row,string layer)
        {
            int first=row*16;
            int guess=first+6;
            if(guides.TryGetValue(col,out var rows))
                foreach(int guide in rows)
                    if(Math.Abs(guide-guess)<9){guess=guide;break;}
            // A stroke chooses the course. The first covered texel makes
            // the actual cut, including a one-pixel tooth in the grass.
            for(int j=first;j<first+16;j++)
            {
                if(map.Pixel(layer,col,j) is not uint ink)return guess;
                if(ink>>24>=128)return j;
            }
            return first+16;
        }

        void Flat(int x,int first,int end,int z,bool front=false)
        {
            for(int y=Math.Max(0,first-area.Y);y<Math.Min(h,end-area.Y);y++)
            {
                int i=y*w+x;
                var tile=Tile(x,y);
                if(Edited(i) || IsRamp(i) && tile.Stair!=0 || tile.SurfaceZ!=null || tile.Material!=null ||
                    tile.Deck || tile.Molten || tile.Water && !front)continue;
                SetHilltopFlat(x,y,z);
                distance[i]=0;
            }
        }

        void Rear(int tx,int ty,int last)
        {
            int id=map.Tile(tx,ty,"Front");
            if(id is not (389 or 390 or >=412 and <=415 or 438 or 439))return;
            for(int col=tx*16;col<(tx+1)*16;col++)
            {
                int x=col-area.X;
                if((uint)x>=w)continue;
                int lip=Rim(col,ty,"Front"),y=lip-area.Y;
                // The low approach stays level right up to the rear cut.
                // Retain the river and the timber crossing behind the lip.
                Flat(x,ty*16,lip,0);
                Flat(x,lip,(ty+1)*16,rise,true);
                Flat(x,(ty+1)*16,last*16,rise);
                if(y<=0 || y>=h || Edited(y*w+x) || Level(x,y)!=rise)continue;
                int i=y*w+x;
                short low=(short)Math.Min(rise,Level(x,y-1));
                if(low==rise)continue;
                farmBacks[i]=low;
                for(int j=y;j<Math.Min(h,(ty+1)*16-area.Y);j++)farmFeet[j*w+x]=low;
            }
        }

        for(int tx=7;tx<=31;tx++)
        {
            int ty=tx<11?tx+22:tx<=28?33:36;
            Rear(tx,ty,tx<=28?37:38);
        }
        for(int tx=42;tx<=65;tx++)Rear(tx,61,map.Height);
        for(int tx=56;tx<=76;tx++)
            Rear(tx,tx>=74?34:35,tx>=74?48:39);

        // The 366 above the NE return and the thin 441 on the orchard
        // shelf are side trim. Neither can create an extra storey.
        for(int x=0;x<w;x++)
        {
            int u=x+area.X,tx=u/16;
            if(tx>=78 && map.Wall(78,9)==366)Flat(x,0,12*16,2*rise);
            if(tx==56)
            {
                int end=6*16-area.Y;
                Flat(x,4*16,6*16,2*rise);
                // Join the short return to the front without extruding
                // the ragged edge through the entire wall.
                for(int y=Math.Max(0,end);y<Math.Min(h,end+12);y++)
                {
                    int i=y*w+x;
                    if(!HilltopDry(Tile(x,y)) || Edited(i) || IsRamp(i))continue;
                    int plane=10*16-4+rise-area.Y;
                    float Z(int row)=>Math.Min(2*rise,plane-row);
                    SetHilltopCell(x,y,new(Z(y),Z(y),Z(y+1),Z(y+1)),true);
                }
            }
            if(tx is 30 or 33 && map.Wall(tx,20) is 438 or 439)
            {
                int lip=Rim(u,20,"Buildings");
                Flat(x,20*16,lip,rise);
                // A side cap borders the entry to the stairs. The bare
                // side follows the height of the adjoining tread.
                int dir=tx==30?1:-1;
                int board=(tx+dir)*16+8-area.X;
                if((uint)board>=w)continue;
                for(int row=Math.Max(0,lip-area.Y);row<Math.Min(h,23*16-area.Y);row++)
                {
                    int i=row*w+x;
                    if(Edited(i) || !HilltopDry(Tile(x,row)))continue;
                    bool open=map.Pixel("Buildings",u,row+area.Y) is uint ink && ink>>24<128;
                    if(open && IsRamp(row*w+board))
                    {
                        var (a,b)=Edges(row*w+board);
                        ClearHilltopJoin(i);
                        SetIncline(i,a,b);
                    }
                    else if(!open && row+area.Y<21*16)SetHilltopFlat(x,row,rise);
                }
            }
        }
        WaterPixels.RemoveAll(i=>distance[i]==0);
    }
}
