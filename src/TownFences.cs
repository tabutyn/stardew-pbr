using System.Numerics;

namespace StardewPBR;

internal static class TownFenceArt
{
    internal static bool Rail(Design d)=>d is Design.TownRail or Design.TownRailStart or
        Design.TownRailEnd or Design.TownRailFoot;

    internal static bool Pickets(Design d)=>d is Design.MapTownFence or Design.TownPanel or
        Design.TownEnd or Design.TownShort;

    internal static bool Ground(Design d,int row,int r,int g,int b)
    {
        int color=r<<16|g<<8|b;
        // Ground colors are part of the lower stamp even where wood is
        // completely absent. The two sheets use different seasonal inks.
        if(Rail(d))return row>=8 && color is
            0x328530 or 0x1a5318 or 0x002f37 or 0x44a318 or 0x70c725 or
            0x4d740b or 0x76a300 or 0x133f1b or 0x9fcb02 or 0xcdf507 or
            0x873d42 or 0xd06b41 or 0xf7a32c or 0xf2833a or 0xb94752 or
            0x87d9ff or 0x6488d1 or 0xc4ffff or 0xfdffff;
        return row>=12 && color is 0x0e5d3a or 0x328530 or 0x70c725 or
            0x72a710 or 0x97cf27 or 0x55870e or
            0xc4593c or 0xe07d33 or 0x9e4a46 or 0x4d74c3;
    }
}

internal sealed partial class Builder
{
    const int FenceWidth=16,FenceHeight=32;

    internal static Structure TownFence(Design d,byte[] mask)
    {
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<FenceWidth && (uint)y<FenceHeight && mask[y*FenceWidth+x]!=0;
        int depth=TownFenceArt.Rail(d)?builder.HorizontalTownRail(Ink):builder.NativeTownPickets(d,Ink);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),FenceWidth,FenceHeight,depth,true,separateShadowParts:true){NativeContacts=true};
    }

    int HorizontalTownRail(Func<int,int,bool> ink)
    {
        // The shaft is exposed without either beam on rows 16 and 17.
        int left=0,right=FenceWidth;
        bool Shaft(int x)=>ink(x,16) || ink(x,17);
        while(left<right && !Shaft(left))left++;
        while(right>left && !Shaft(right-1))right--;
        if(right-left<2 || right-left>10)
        {
            // A clipped or unfamiliar stamp can still show a rail.
            return AppendPaintedVolume(FenceWidth,FenceHeight,ink,RailProfile,compact:true);
        }
        float center=(left+right)*.5f,radius=(right-left)*.5f;
        bool Post(int x,int y)=>ink(x,y) &&
            (x>=left && x<right || (y<10 || y>=24) && x>=left-1 && x<=right);
        int rear=AppendPaintedVolume(FenceWidth,FenceHeight,Post,(x,y,_)=>
        {
            float u=(x-center)/radius;
            float round=MathF.Sqrt(Math.Max(0,1-u*u));
            float axis=FenceHeight-y-3.48f;
            return (Math.Clamp(axis+2.45f*round,0,FenceHeight-y),
                Math.Max(0,axis-2.75f*round));
        },compact:true);
        int beams=AppendPaintedVolume(FenceWidth,FenceHeight,(x,y)=>ink(x,y) && !Post(x,y),
            RailProfile,compact:true);
        return Math.Max(rear,beams);
    }

    static (float Front,float Rear) RailProfile(int x,int y,int neighbors)
    {
        // Exposed boards carry a slight bevel along the painted edge.
        float near=2.22f+(4-neighbors)*.11f;
        return (Math.Max(0,FenceHeight-y-near),Math.Max(0,FenceHeight-y-5.1f));
    }

    int NativeTownPickets(Design d,Func<int,int,bool> ink)
    {
        int division=d==Design.TownShort?9:8;
        var left=BodyExtent(0,division);
        var right=BodyExtent(division,FenceWidth);
        bool AtPost(int x)=>(x>=left.Left && x<left.Right) || (x>=right.Left && x<right.Right);
        // A continuous painted crosspiece sits in front of its two
        // pickets. Blanks between those rows remain open from both sides.
        var bands=new bool[FenceHeight];
        for(int y=0;y<FenceHeight;y++)
        {
            if(y is not (>=4 and <=11 or >=22 and <=28))continue;
            bands[y]=ink(division,y) && !AtPost(division) ||
                ink(division-1,y) && !AtPost(division-1) ||
                ink(0,y) && !AtPost(0);
        }
        // At a joint the front beam and the picket share one volume.
        // Keep the beam's shallow front and the picket's full rear depth.
        return AppendPaintedVolume(FenceWidth,FenceHeight,ink,(x,y,_)=>
        {
            var (l,r)=x<=division?left:right;
            bool post=x>=l && x<=r && r>l;
            float edge=Math.Clamp(Math.Min(x-l,r-x),0,1);
            float near=y<FenceHeight && bands[y]?.16f:post?.46f+.67f*(1-edge):.72f;
            float far=post?3.77f-.44f*(1-edge):2.2f;
            return (Math.Max(0,FenceHeight-y-near),Math.Max(0,FenceHeight-y-far));
        },compact:true);

        (int Left,int Right) BodyExtent(int start,int end)
        {
            bool Vertical(int x)=>ink(x,14) && ink(x,17) && ink(x,20);
            while(start<end && !Vertical(start))start++;
            while(end>start && !Vertical(end-1))end--;
            return (start,end);
        }
    }

    void MergeFenceFaces(int w,int h,Func<int,int,bool> ink,float[] front,float[] rear)
    {
        int stride=w+1;
        const float epsilon=.00005f;
        float Read(float[] z,int x,int y)=>z[y*stride+x];
        Vector3 Point(float[] z,int x,int y)=>ArtCamera.Surface(x,y-h,Read(z,x,y));
        var used=new bool[w*h];

        // Keep exact depth at every grid corner. A rectangle may cover
        // several native texels only while both faces remain planar.
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            bool Available(int a,int b)=>ink(a,b) && !used[b*w+a];
            if(!Available(x,y))continue;
            float a0=Read(front,x,y),b0=Read(rear,x,y);
            float ax=Read(front,x+1,y)-a0,ay=Read(front,x,y+1)-a0;
            float bx=Read(rear,x+1,y)-b0,by=Read(rear,x,y+1)-b0;
            bool OnPlanes(int u,int v)=>
                MathF.Abs(Read(front,u,v)-(a0+ax*(u-x)+ay*(v-y)))<=epsilon &&
                MathF.Abs(Read(rear,u,v)-(b0+bx*(u-x)+by*(v-y)))<=epsilon;
            int r=x+1,bottom=y+1;
            if(OnPlanes(r,bottom))
            {
                while(r<w && Available(r,y) && OnPlanes(r+1,y) && OnPlanes(r+1,bottom))r++;
                while(bottom<h)
                {
                    bool full=OnPlanes(r,bottom+1);
                    for(int i=x;i<r && full;i++)full=Available(i,bottom) && OnPlanes(i,bottom+1);
                    if(!full)break;
                    bottom++;
                }
            }
            for(int v=y;v<bottom;v++)Array.Fill(used,true,v*w+x,r-x);
            Quad(Point(front,x,y),Point(front,r,y),Point(front,r,bottom),Point(front,x,bottom),
                Vector3.UnitY+Vector3.UnitZ);
            Quad(Point(rear,x,y),Point(rear,x,bottom),Point(rear,r,bottom),Point(rear,r,y),
                -Vector3.UnitY-Vector3.UnitZ);
        }

        // Boundary edges may share a straight strip. A hole or any bend
        // ends the strip so no solid crosses a gap between pickets.
        for(int y=0;y<=h;y++)Edges(y,w,true);
        for(int x=0;x<=w;x++)Edges(x,h,false);
        void Edges(int row,int size,bool horizontal)
        {
            int Order(int i)=>horizontal
                ?(ink(i,row-1)?1:0)-(ink(i,row)?1:0)
                :(ink(row-1,i)?1:0)-(ink(row,i)?1:0);
            float Z(float[] z,int i)=>horizontal?Read(z,i,row):Read(z,row,i);
            Vector3 At(float[] z,int i)=>horizontal?Point(z,i,row):Point(z,row,i);
            for(int start=0;start<size;)
            {
                int side=Order(start);
                if(side==0){start++;continue;}
                float f=Z(front,start),r=Z(rear,start);
                float df=Z(front,start+1)-f,dr=Z(rear,start+1)-r;
                int end=start+1;
                while(end<size && Order(end)==side &&
                    MathF.Abs(Z(front,end+1)-(f+df*(end+1-start)))<=epsilon &&
                    MathF.Abs(Z(rear,end+1)-(r+dr*(end+1-start)))<=epsilon)end++;
                var normal=horizontal?Vector3.UnitY*side:Vector3.UnitX*side;
                Quad(At(rear,start),At(rear,end),At(front,end),At(front,start),normal);
                start=end;
            }
        }
    }
}
