using System.Numerics;

namespace StardewPBR;

internal readonly record struct BedLayout(int HeadRows,int FootRow,int PillowRow,
    int Slots=0,bool CarvedFoot=false,bool Platform=false,bool DeepHead=false,bool Bolster=false,bool TaperedRails=false,bool FineHead=false)
{
    internal const int Height=64;
    // The Fisher net is thin. Seat its face within the first shadow
    // column so the one-pixel strands survive grazing lantern rays.
    internal float Head=>DeepHead?35.5f:FineHead?33.25f:33.75f;
    internal float HeadThickness=>DeepHead?3.7f:1.65f;
    internal float Mattress=>Slots==41?15:12.6f;

    // Rows are the end-board and linen transitions in the native
    // 64-pixel bed frames. Keep unknown content-pack frames generic.
    internal static BedLayout? Stock(string id)=>id switch
    {
        "(F)2048" or "(F)2052" or "(F)2058" or "(F)2064" or "(F)2070" or "(F)2076"
            =>new(19,41,19,CarvedFoot:true),
        "(F)2176" or "(F)2180"=>new(18,42,19,TaperedRails:true),
        "(F)2186"=>new(19,43,18,CarvedFoot:true),
        "(F)2192"=>new(23,50,0,Platform:true,DeepHead:true),
        "(F)2496" or "(F)2514"=>new(18,41,19,Slots:45),
        "(F)2502"=>new(18,44,19,CarvedFoot:true,FineHead:true),
        "(F)2508"=>new(20,40,20,CarvedFoot:true),
        "(F)BluePinstripeBed" or "(F)BluePinstripeDoubleBed"=>new(19,37,20,Slots:41),
        "(F)JojaBed"=>new(19,44,20),
        "(F)JunimoBed"=>new(19,47,19,DeepHead:true,Bolster:true),
        "(F)MidnightBeachBed" or "(F)MidnightBeachDoubleBed"=>new(18,41,18,CarvedFoot:true),
        "(F)RetroBed"=>new(19,57,20),
        "(F)WizardBed"=>new(15,51,0,DeepHead:true),
        _=>null
    };
}

internal sealed class BedArt
{
    readonly uint[] rear,front;
    readonly bool[] headboard,footboard;
    internal readonly BedLayout Layout;
    internal readonly int Width,Foot,Left,Right;
    internal readonly (int Left,int Right) LeftPost,RightPost;

    internal BedArt(BedLayout layout,int width,Func<int,int,uint> pixel)
    {
        Layout=layout;Width=width;
        rear=new uint[width*BedLayout.Height];front=new uint[rear.Length];
        headboard=new bool[rear.Length];footboard=new bool[rear.Length];
        var wood=new HashSet<uint>();
        for(int y=0;y<BedLayout.Height;y++)
        for(int x=0;x<width;x++)
        {
            int i=y*width+x;
            rear[i]=pixel(x,y);front[i]=pixel(x+width,y);
            if(y>=layout.HeadRows || !Solid(rear[i]))continue;
            headboard[i]=true;
            wood.Add(rear[i] | 0xff000000u);
        }

        int last=BedLayout.Height-1;
        while(last>0 && !Enumerable.Range(0,width).Any(x=>Solid(Ink(x,last))))last--;
        Foot=BedLayout.Height-1-last;
        LeftPost=Run(0,width/2,last);
        RightPost=Run(width/2,width,last);
        (Left,Right)=Run(0,width,34);

        // Let the painted posts continue a short way beside the pillow,
        // keeping the actual colored edges rather than widening the bed.
        for(int y=layout.HeadRows;y<layout.HeadRows+4;y++)
        for(int x=0;x<Width;x++)
            if(x<4 || x>=Width-4)
                headboard[y*Width+x]=Solid(rear[y*Width+x]) && wood.Contains(rear[y*Width+x]|0xff000000u);

        for(int x=0;x<Width;x++)
        {
            int start=layout.FootRow;
            bool post=x>=LeftPost.Left && x<LeftPost.Right || x>=RightPost.Left && x<RightPost.Right;
            if(layout.CarvedFoot)
            {
                // The first rear-frame color in each column locates the
                // carved rise and shoulder independently of the quilt.
                for(int y=Math.Max(0,start-4);y<=layout.FootRow+5;y++)
                    if(Wood(x,y) && Wood(x,y+1))
                    {
                        start=y;break;
                    }
            }
            // The round finial can project outside the post footprint.
            // Trace its contiguous wood above the board, stopping at
            // the first quilt texel instead of squaring off the corners.
            if(layout.CarvedFoot && (x<6 || x>=width-6))
            {
                int top=start;
                while(top>layout.FootRow-7 && Wood(x,top-1))top--;
                start=top;
            }
            else if(post && !layout.Platform)start=Math.Min(start,layout.FootRow-3);
            if(layout.Slots==41 && Wood(x,layout.FootRow-1))start=Math.Min(start,layout.FootRow-1);
            for(int y=start;y<=last;y++)
            {
                // Cloth visible through a row of slats stays behind
                // the rail, even when the composed pixel is opaque.
                bool slot=layout.Slots>0 && y>=layout.Slots && y<layout.Slots+5 && !Wood(x,y);
                footboard[y*width+x]=!slot && Solid(Ink(x,y));
            }
        }

        bool Wood(int x,int y)=>Solid(Ink(x,y)) && wood.Contains(Ink(x,y)|0xff000000u);
        (int Left,int Right) Run(int left,int right,int y)
        {
            int a=left,b=right;
            while(a<b && !Solid(Ink(a,y)))a++;
            while(b>a && !Solid(Ink(b-1,y)))b--;
            return (a,b);
        }
    }

    internal static bool Solid(uint ink)=>ink>>24>=224;
    uint Ink(int x,int y)
    {
        int i=y*Width+x;
        return Solid(front[i])?front[i]:rear[i];
    }

    internal bool Board(bool head,int x,int y)=>(head?headboard:footboard)[y*Width+x];

    internal uint Sample(Vector3 p,Vector3 n)
    {
        float d=-p.Y,z=p.Z;
        int x=Math.Clamp((int)MathF.Floor(p.X),0,Width-1);
        int row=Math.Clamp((int)MathF.Floor(BedLayout.Height-d-z),0,BedLayout.Height-1);
        bool head=d>=Layout.Head-.02f;
        bool foot=d<=Foot+1.72f;
        if(head || foot)
        {
            float plane=head?Layout.Head:Foot;
            int v=Math.Clamp((int)MathF.Floor(BedLayout.Height-plane-z),0,BedLayout.Height-1);
            uint ink=Ink(x,v);
            if(n.Y>.12f && Board(head,x,v))return ink|0xff000000u;
            // Continue the end-post finish on the side and rear instead
            // of projecting another pillow or decoration onto them.
            int post=x<Width/2?LeftPost.Left+1:RightPost.Right-2;
            post=Math.Clamp(post,1,Width-2);
            int edge=head?Math.Clamp(v,8,Layout.HeadRows-1):
                Math.Clamp(v,Layout.FootRow,Math.Min(61,Layout.FootRow+6));
            uint side=Ink(post,edge);
            return Solid(side)?side|0xff000000u:Ink(post,54)|0xff000000u;
        }
        if(z<Layout.Mattress-3.25f)
        {
            int post=x<Width/2?LeftPost.Left+1:RightPost.Right-2;
            return Ink(Math.Clamp(post,0,Width-1),56)|0xff000000u;
        }
        int lo=Math.Clamp(Left+1,0,Width-1),hi=Math.Clamp(Right-2,lo,Width-1);
        x=Math.Clamp(x,lo,hi);
        if(n.Z<.7f)
        {
            x=x<Width/2?lo+1:hi-1;
            row=Math.Clamp(row,30,38);
        }
        else
        {
            int clothEnd=Layout.FootRow-(Layout.Slots==41?2:1);
            row=Math.Clamp(row,Layout.PillowRow>0?Layout.PillowRow:24,clothEnd);
        }
        uint linen=Ink(Math.Clamp(x,lo,hi),row);
        return Solid(linen)?linen|0xff000000u:Ink(Width/2,33)|0xff000000u;
    }
}

internal sealed partial class Builder
{
    internal static Structure FitBed(BedArt art,Structure template,byte[] paint)
    {
        var model=new Builder();
        var l=art.Layout;
        float head=l.Head,foot=art.Foot;
        float left=art.Left+.95f,right=art.Right-.95f;
        float top=l.Mattress,railTop=top-3.25f,railBottom=l.Platform?0:4.15f;
        model.BedBoard(art,true,head,l.HeadThickness);
        model.BedBoard(art,false,foot,1.65f);

        // Both mattress and support rails are axis aligned. The gap
        // between the rails remains open all the way under the bed.
        // End the flat bedding at its measured rise in the painted
        // frame. A low connecting rail behind the pillows reaches the head.
        float rear=Math.Min(head+.2f,BedLayout.Height-top-l.HeadRows-.08f);
        model.Box(left,right,foot+1.45f,rear,railTop,top);
        // The high Pinstripe slots continue below the projected edge of
        // the front panel. Seat the rear supports below those holes.
        float join=l.Slots==41?BedLayout.Height-head-l.HeadThickness-22.05f:railTop;
        if(rear<head+.2f)model.Box(left,right,rear,head+.2f,railBottom,join);
        if(l.Platform)model.Box(left-.5f,right+.5f,foot+.8f,head+.8f,0,railTop);
        else
        {
            float edge=l.TaperedRails?.25f:.45f;
            float railRear=l.Slots==41?rear:head+.2f;
            model.Box(left-edge,left+1.25f,foot+1,railRear,railBottom,railTop);
            model.Box(right-1.25f,right+edge,foot+1,railRear,railBottom,railTop);
            model.Box(left,right,head-.6f,head+l.HeadThickness,railBottom,join);
            model.Box(left,right,foot+.9f,foot+2.4f,railBottom,railTop);
        }
        foreach(var post in new[]{art.LeftPost,art.RightPost})
            if(post.Left<post.Right)
                model.Box(post.Left,post.Right,head,head+l.HeadThickness,0,join);

        if(l.PillowRow>0)
        {
            float upper=top+1.75f;
            float back=Math.Min(rear-.12f,BedLayout.Height-l.PillowRow-upper-.05f);
            int pillows=art.Width<=32 || l.Bolster?1:2;
            float section=(right-left)/pillows;
            for(int i=0;i<pillows;i++)
                model.BedPillow(left+section*(i+.5f),Math.Max(3,section*.37f),
                    back-3.85f,3.85f,top,upper);
        }
        // The fitted headboard can reach farther back than the fallback
        // template. Keep its physical legs in the shadow footprint.
        int depth=Math.Max(template.RearDepth,(int)MathF.Ceiling(head+l.HeadThickness));
        return model.SkinMeasuredFurniture(template.Width,template.Height,depth,paint);
    }

    void BedPillow(float x,float rx,float d,float rd,float low,float high)
    {
        const float corner=1.35f;
        Vector2[] outline={new(x-rx+corner,d-rd),new(x+rx-corner,d-rd),
            new(x+rx,d-rd+corner),new(x+rx,d+rd-corner),new(x+rx-corner,d+rd),
            new(x-rx+corner,d+rd),new(x-rx,d+rd-corner),new(x-rx,d-rd+corner)};
        var center=new Vector2(x,d);
        Vector3 At(Vector2 p,float z)=>P(p.X,p.Y,z);
        for(int i=0;i<outline.Length;i++)
        {
            var a=outline[i];var b=outline[(i+1)%outline.Length];
            var c=Vector2.Lerp(a,center,.13f);var e=Vector2.Lerp(b,center,.13f);
            var normal=At((a+b)/2-center,0);
            Quad(At(a,low),At(b,low),At(b,high-.7f),At(a,high-.7f),normal);
            Quad(At(a,high-.7f),At(b,high-.7f),At(e,high),At(c,high),Vector3.UnitZ);
            Tri(At(center,high),At(c,high),At(e,high),Vector3.UnitZ);
            Tri(At(center,low),At(b,low),At(a,low),-Vector3.UnitZ);
        }
    }

    void BedBoard(BedArt art,bool head,float depth,float thickness)
    {
        int w=art.Width,h=BedLayout.Height;
        bool Board(int x,int y)=>(uint)x<w && (uint)y<h && art.Board(head,x,y);
        // The visible outline is on the forward plane. The rear bevel
        // follows the same profile, so thickness does not bridge native
        // slat openings or add a second edge above the headboard.
        Vector3 At(int x,int v,float d)=>P(x,d,Math.Max(0,h-v-d));
        float back=depth+thickness;
        for(int y=0;y<h;y++)
        {
            // Each straight course is one vertical face in either view.
            for(int x=0;x<w;)
            {
                if(!Board(x,y)){x++;continue;}
                int end=x+1;while(Board(end,y))end++;
                Quad(At(x,y,depth),At(end,y,depth),At(end,y+1,depth),At(x,y+1,depth),Vector3.UnitY);
                Quad(At(x,y,back),At(x,y+1,back),At(end,y+1,back),At(end,y,back),-Vector3.UnitY);
                x=end;
            }
            for(int x=0;x<w;x++)
            {
                if(!Board(x,y))continue;
                if(!Board(x,y-1))
                    Quad(At(x,y,depth),At(x,y,back),At(x+1,y,back),At(x+1,y,depth),Vector3.UnitZ);
                if(!Board(x,y+1))
                    Quad(At(x,y+1,depth),At(x+1,y+1,depth),At(x+1,y+1,back),At(x,y+1,back),-Vector3.UnitZ);
                if(!Board(x-1,y))
                    Quad(At(x,y,depth),At(x,y+1,depth),At(x,y+1,back),At(x,y,back),-Vector3.UnitX);
                if(!Board(x+1,y))
                    Quad(At(x+1,y,depth),At(x+1,y,back),At(x+1,y+1,back),At(x+1,y+1,depth),Vector3.UnitX);
            }
        }
    }
}
