namespace StardewPBR;

internal static class FlowerDanceCliffs
{
    internal const int NorthFoot=17;

    // The two festival layouts share the same bluff. The railing fronts
    // and the asymmetric end caps distinguish it from ordinary courses.
    internal static bool Native(Func<int,int,int> wall,Func<int,int,int> front)=>
        (wall(48,13),wall(48,16),wall(49,13),wall(50,13),wall(51,14))==(294,369,295,470,496) &&
        (front(49,17),front(50,17),wall(58,17),wall(59,17),wall(60,16))==(898,899,542,543,-1) &&
        (wall(55,29),wall(56,29),wall(60,29))==(542,543,543);

    internal static bool NorthReturn(int x,int y)=>x==48 && y==16;
    internal static CliffArt? NorthCourse(int x,int y,int foot,Func<int,int> above)
    {
        if(x is <49 or >=60 || y!=NorthFoot || foot is not (542 or 543))return null;
        return x>=52?CliffArt.ShortCourse(foot,above(2),above(1)):CliffArt.Match(foot,above);
    }

    internal const int CoveLeft=51*16,CoveRight=62*16;
    internal const int CoveApproach=18*16,CoveTop=20*16,CoveBottom=33*16;
    // These are the first and last Buildings cells of the connected
    // rock face. The south end steps around the native beach entrance.
    static readonly (int Top,int Bottom)[] coveRows={
        (24,32),(23,31),(22,30),(21,29),(20,29),(20,29),
        (20,29),(20,29),(20,29),(20,29),(20,26)
    };

    internal sealed class Cove
    {
        const int Width=CoveRight-CoveLeft,Height=CoveBottom-CoveTop;
        readonly SpriteProfiles paint=new(Width,Height);
        readonly int[] lip=new int[Width],toe=new int[Width];
        readonly float[] detail=new float[Width*Height];

        internal Cove(Func<int,int,uint> pixel,HashSet<uint> turf)
        {
            for(int x=0;x<Width;x++)
            {
                var (top,bottom)=coveRows[x/16];
                for(int y=top*16;y<(bottom+1)*16;y++)
                {
                    uint color=pixel(CoveLeft+x,y);
                    if(color>>24<200)continue;
                    byte tone=(byte)Math.Max(1,(int)((color&255)+2*(color>>8&255)+(color>>16&255))/4);
                    paint.Stone(x,y-CoveTop,tone,turf.Contains(color));
                }
            }
            for(int x=0;x<Width;x++)
            {
                var (top,bottom)=coveRows[x/16];
                int first=top*16-CoveTop,last=(bottom+1)*16-CoveTop;
                while(first<last && paint.Sample(x,first)==0)first++;
                while(last>first && paint.Sample(x,last-1)==0)last--;
                lip[x]=CoveTop+paint.Lip(x,first,Math.Min(last,first+16),first);
                toe[x]=CoveTop+last;
                if(toe[x]-lip[x]<16)continue;
                for(int y=lip[x]+1;y<toe[x];y++)
                {
                    int row=y-CoveTop;
                    float cap=Math.Clamp(Math.Min(y-lip[x],toe[x]-y)/7f,0,1);
                    detail[row*Width+x]=Math.Clamp((Tone(x,row,2)-Tone(x,row,6))*.14f,-2,3.8f)*cap;
                }
                // Keep rock growth inside the front and prevent the
                // filtered highlights from folding back through it.
                for(int y=lip[x]+2;y<toe[x];y++)
                {
                    int i=(y-CoveTop)*Width+x;
                    detail[i]=Math.Clamp(detail[i],detail[i-Width]-.9f,detail[i-Width]+.32f);
                }
            }
        }

        float Tone(int x,int y,int r)
        {
            int n=0,sum=0;
            for(int u=x-r;u<=x+r;u+=2)
            for(int v=y-r;v<=y+r;v+=2)
            {
                byte tone=paint.Sample(u,v);
                if(tone==0 || paint.Turf(u,v))continue;
                sum+=tone;n++;
            }
            return n==0?paint.Sample(x,y):sum/(float)n;
        }

        int Column(int x)=>Math.Clamp(x-CoveLeft,0,Width-1);
        internal int Top(int x)=>lip[Column(x)];
        internal int Toe(int x)=>toe[Column(x)];
        internal bool Rock(int x,int y)=>y>=Top(x) && y<Toe(x) &&
            paint.Sample(Column(x),y-CoveTop)!=0 && !paint.Turf(Column(x),y-CoveTop);

        internal float Vertex(int x,int y,int rise)
        {
            float Sample(int u)
            {
                int col=Column(u);
                float s=Math.Clamp((toe[col]-y)/(float)Math.Max(1,toe[col]-lip[col]),0,1);
                float shape=(uint)(y-CoveTop)<Height?detail[(y-CoveTop)*Width+col]:0;
                return Math.Clamp(rise*s+shape,0,rise);
            }
            // Adjacent faces share a vertex even where a tile moves
            // the toe back by an entire row.
            return (Sample(x-2)+3*Sample(x-1)+3*Sample(x)+Sample(x+1))*.125f;
        }
    }

    internal static float CoveEdgeWeight(int x)
    {
        float edge=Math.Clamp(Math.Min(x-CoveLeft,CoveRight-x)/16f,0,1);
        return edge*edge*(3-2*edge);
    }
}

internal sealed partial class Terrain
{
    void FitFlowerDanceCove(Frame frame)
    {
        if(frame.Profiles?.FlowerDanceCove is not { } cove)return;
        var area=frame.Area;
        int rise=frame.Reconstruction.Calibrated?frame.Reconstruction.CliffRise:frame.TerraceRise;
        int first=Math.Max(0,FlowerDanceCliffs.CoveLeft-area.X);
        int end=Math.Min(w,FlowerDanceCliffs.CoveRight-area.X);
        for(int x=first;x<end;x++)
        {
            int col=x+area.X;
            int start=Math.Max(FlowerDanceCliffs.CoveApproach,Math.Min(cove.Top(col),cove.Top(col+1))-32);
            int endRow=Math.Max(cove.Toe(col),cove.Toe(col+1))+2;
            float Z(int u,int row)
            {
                int lip=cove.Top(u),back=Math.Max(FlowerDanceCliffs.CoveApproach,lip-32);
                float t=Math.Clamp((row-back)/(float)Math.Max(1,lip-back),0,1);
                return cove.Vertex(u,row,rise)*FlowerDanceCliffs.CoveEdgeWeight(u)*t*t*(3-2*t);
            }
            for(int y=Math.Max(0,start-area.Y);y<Math.Min(h,endRow-area.Y);y++)
            {
                var tile=Tile(x,y);
                int i=y*w+x,row=y+area.Y;
                if(!HilltopDry(tile) || tile.NativeGrade!=null || tile.NativeWalk.HasValue ||
                    tile.CliffOpening || tile.Molten || IsRamp(i) || Bank(i))continue;
                var cell=new BankCell(Z(col,row),Z(col+1,row),Z(col+1,row+1),Z(col,row+1));
                SetHilltopFlat(x,y,0);
                if(cove.Rock(col,row))SetRockCourseCell(i,cell);
                else if(cell.Center>0)SetHilltopCell(x,y,cell,false);
            }
        }
    }
}
