using System.Numerics;

namespace StardewPBR;

internal static class TownFenceArt
{
    // A turned picket is spread across Front and Buildings. Own both
    // corner pairs together with the return, only when the adjoining
    // straight stamp proves its direction. Single end panels stay flat.
    internal static bool JoinedEnd(int id,int x,int y,Func<int,int,int,bool> has)
    {
        if(id is not (800 or 802 or 896 or 898))return false;
        int run=id%32==0?864:866;
        return has(x,y,id) && has(x,y+1,id+32) && has(x,id<864?y+2:y-1,run);
    }

    // A Front turn can occupy the last Buildings repeat. Consume the
    // underlying repeat too, but let the visible stamp define the turn.
    internal static int ReturnEnd(int x,int start,int limit,int run,Func<int,int,int,bool> has)
    {
        int end=start+1;
        while(end<limit && has(x,end,run))
        {
            if(end+1<limit && JoinedEnd(run+32,x,end,has))break;
            end++;
        }
        return end;
    }

    internal static bool Rail(Design d)=>d is Design.TownRail or Design.TownRailStart or
        Design.TownRailEnd or Design.TownRailFoot;

    internal static bool Pickets(Design d)=>d is Design.MapTownFence or Design.TownPanel or
        Design.TownEnd or Design.TownShort;

    internal static bool Ground(Design d,int u,int v,int r,int g,int b)
    {
        int row=v%16;
        if(d==Design.TownPost && u/16+25*(v/16)!=436 ||
            d==Design.TownRight && (u/16+32*(v/16)!=772 || u%16>=8))return false;
        int color=r<<16|g<<8|b;
        // Ground colors are part of the lower stamp even where wood is
        // completely absent. The two sheets use different seasonal inks.
        if(Rail(d) || d==Design.TownPost)return row>=8 && color is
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

    internal static Structure TownFenceReturn(Design d,int height,byte[] mask,int[] tiles)
    {
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<FenceWidth && (uint)y<height && mask[y*FenceWidth+x]!=0;
        int depth=d==Design.TownPost?builder.NorthSouthTownRail(height,tiles,Ink):
            builder.EndTownPickets(d,height,tiles,Ink);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),FenceWidth,height,depth,true,separateShadowParts:true){NativeContacts=true};
    }

    int NorthSouthTownRail(int height,int[] tiles,Func<int,int,bool> ink)
    {
        const float crown=22, radius=3.5f;
        var posts=new List<(int Row,float Depth)>();
        int depth=1;
        for(int tile=0;tile<tiles.Length;tile++)
        {
            // The turnout post (411) begins three rows above the
            // ordinary repeat (386). The painted foot (436) has no cap.
            int cap=tiles[tile] switch {361 or 411=>4,386=>7,_=>-1};
            if(cap<0)continue;
            int row=tile*16+cap;
            float center=Math.Max(radius,height-row-crown-radius);
            posts.Add((row,center));
            int toe=Math.Min(height, (int)MathF.Ceiling(height-center+radius));
            // Project the rounded shaft and taper the crown and hoof to
            // their actual paint. Part rows use the full site's datum.
            depth=Math.Max(depth,AppendPaintedVolume(FenceWidth,toe-row,
                (x,y)=>ink(x,y+row),(x,y,_)=>
                {
                    float u=(x-8)*.25f;
                    float round=radius*MathF.Sqrt(Math.Max(0,1-u*u));
                    float at=height-y-row-center;
                    return (Math.Clamp(at+round,0,crown),Math.Clamp(at-round,0,crown));
                },compact:true,origin:toe-height));
        }

        // The two boards share the posts but leave a real gap between
        // their heights. A continuation stamp carries both to the join.
        float near=posts.Count==0?0:posts[^1].Depth;
        float far=posts.Count==0?height:posts[0].Depth;
        if(tiles[0]!=361)far=Math.Max(far,height-7);
        if(tiles[^1]!=436)near=Math.Min(near,0);
        AddBoard(7,10,6,10);
        // The upper rail covers the full eight painted columns of 386.
        // Its top starts one pixel below the cap. A narrow low beam lets
        // the previous shaft steal the striped pixels between crowns.
        AddBoard(18,21,4,12);
        return Math.Max(depth,(int)MathF.Ceiling(far));

        void AddBoard(float low,float high,int left,int right)
        {
            int start=Math.Max(0,(int)Math.Floor(height-far-high));
            int end=Math.Min(height,(int)Math.Ceiling(height-near-low));
            if(end<=start)return;
            AppendPaintedVolume(FenceWidth,end-start,(x,y)=>x>=left && x<right && ink(x,y+start),(x,y,_)=>
                (Math.Clamp(height-y-start-near,low,high),
                 Math.Clamp(height-y-start-far,low,high)),compact:true,origin:end-height);
        }
    }

    int EndTownPickets(Design d,int height,int[] tiles,Func<int,int,bool> ink)
    {
        if(tiles[0] is 800 or 802 || tiles[^1] is 928 or 930)
        {
            // Preserve the actual four-pixel side rail from the straight
            // tile. The other pickets are perpendicular to it at each end.
            int start=Array.FindIndex(tiles,t=>t is 864 or 866);
            int left=d==Design.TownLeft?5:8,right=left+4;
            if(start>=0)
            {
                int row=start*16+8;
                int a=0,b=16;
                while(a<b && !ink(a,row))a++;
                while(b>a && !ink(b-1,row))b--;
                if(b-a is >=2 and <=6){left=a;right=b;}
            }
            bool Side(int x)=>x>=left && x<right;
            int far=AppendPaintedVolume(16,height,(x,y)=>Side(x) && ink(x,y),(x,y,_)=>
                (Math.Min(29,height-y),Math.Max(0,29-y)),compact:true);
            for(int j=0;j<tiles.Length-1;j++)
            {
                if(tiles[j] is not (800 or 802 or 896 or 898))continue;
                int offset=j*16;
                far=Math.Max(far,AppendPaintedVolume(16,32,(x,y)=>!Side(x) && ink(x,y+offset),
                    (x,y,_)=>(Math.Clamp(30-y,0,29),Math.Clamp(27-y,0,29)),compact:true,origin:offset+32-height));
            }
            return far;
        }
        float rise=Math.Min(26,height-2);
        bool Cap(int x,int row)=>x<7 && tiles[row/16] is 740 or 772;
        int depth=AppendPaintedVolume(FenceWidth,height,(x,y)=>!Cap(x,y) && ink(x,y),(x,y,_)=>
            (rise,rise-2),compact:true);
        for(int tile=0;tile<tiles.Length;tile++)
        {
            if(tiles[tile] is not (740 or 772))continue;
            int start=tile*16;
            // Normally two tiles share the upright. An exposed lower
            // stamp can stand by itself where it meets another run.
            if(tiles[tile]==740 && tile+1<tiles.Length && tiles[tile+1]==772)tile++;
            int limit=(tile+1)*16;
            bool End(int x,int y)=>x<7 && y>=start && y<limit && ink(x,y);
            int toe=start;
            for(int y=start;y<limit;y++)
            for(int x=0;x<7;x++)
                if(End(x,y))toe=y+1;
            depth=Math.Max(depth,AppendPaintedVolume(FenceWidth,height,End,(x,y,_)=>
                (Math.Max(0,toe-y),Math.Max(0,toe-y-3.1f)),compact:true));
        }
        return depth;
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
        // One bright top row is a horizontal cap. The body starts
        // immediately below it, with the rails behind it.
        int Crown((int Left,int Right) post)
        {
            for(int y=0;y<12;y++)
            for(int x=post.Left;x<post.Right;x++)if(ink(x,y))return y;
            return -1;
        }
        int leftCap=Crown(left),rightCap=Crown(right);
        // Boards run along the back. Construct them separately so that
        // no crosspiece or bevel ever projects onto a picket front.
        bool Upright(int x)=>x>=left.Left && x<left.Right || x>=right.Left && x<right.Right;
        int posts=AppendPaintedVolume(FenceWidth,FenceHeight,(x,y)=>ink(x,y) && Upright(x),(x,y,_)=>
        {
            int cap=x<division?leftCap:rightCap;
            float top=cap>=0?FenceHeight-cap-1.75f:FenceHeight;
            return (Math.Clamp(FenceHeight-y-.75f,0,top),Math.Clamp(FenceHeight-y-1.75f,0,top));
        },compact:true);
        // Follow each exposed crossbar through the hidden backs of both
        // uprights. Use the paint mask to keep gaps between boards open.
        var band=new bool[FenceHeight];
        for(int y=0;y<FenceHeight;y++)
        for(int x=0;x<FenceWidth;x++)
            if(!Upright(x) && ink(x,y)){band[y]=true;break;}
        int boards=AppendPaintedVolume(FenceWidth,FenceHeight,(x,y)=>band[y] && ink(x,y),(x,y,_)=>
            (Math.Max(0,FenceHeight-y-1.75f),Math.Max(0,FenceHeight-y-2.75f)),compact:true);
        return Math.Max(posts,boards);

        (int Left,int Right) BodyExtent(int start,int end)
        {
            bool Vertical(int x)=>ink(x,14) && ink(x,17) && ink(x,20);
            while(start<end && !Vertical(start))start++;
            while(end>start && !Vertical(end-1))end--;
            return (start,end);
        }
    }

    void MergeFenceFaces(int w,int h,Func<int,int,bool> ink,float[] front,float[] rear,int origin)
    {
        int stride=w+1;
        const float epsilon=.00005f;
        float Read(float[] z,int x,int y)=>z[y*stride+x];
        Vector3 Point(float[] z,int x,int y)=>ArtCamera.Surface(x,y-h+origin,Read(z,x,y));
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
