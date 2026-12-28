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
        Design.MapMazeWitchHut or Design.MapMazeSpider or Design.MapMazePen;

    internal static bool Tile(Design model,int x,int y,int index)=>model switch
    {
        Design.MapMazeAcross=>y==0?Top(index):Foot(index),
        Design.MapMazeAlong=>Leaf(index),
        Design.MapMazeWitchHut=>index==622+x+y*32,
        Design.MapMazeSpider=>index==528+x+y*32,
        _=>false
    };

    internal static bool Backdrop(int tile)=>tile==482;
    internal static bool PenTile(int tile)=>tile is 571 or 573 or 602 or 603 or 605 or 634 or
        635 or 636 or 637 or 667 or 668 or 669;

    internal static IEnumerable<Hedge> Pens(int width,int height,Func<int,int,int> solid,
        Func<int,int,int> front)
    {
        int Paint(int x,int y)
        {
            int cell=front(x,y);
            return PenTile(cell)?cell:solid(x,y);
        }
        for(int y=0;y+5<height;y++)
        for(int x=0;x+2<width;x++)
        {
            if(Paint(x,y)!=571 || solid(x,y+1)!=603)continue;
            int right=x+1;
            while(right<width && Paint(right,y)==636 && solid(right,y+1)==668)right++;
            if(right<=x+1 || right==width || Paint(right,y)!=573 || solid(right,y+1)!=605)continue;
            int lower=y+2;
            while(lower+1<height && solid(x,lower)==602 && solid(right,lower)==634)lower++;
            if(lower+1>=height || Paint(x,lower)!=635 || Paint(right,lower)!=637 ||
                solid(x,lower+1)!=667 || solid(right,lower+1)!=669)continue;
            bool complete=true;
            for(int column=x+1;column<right;column++)
                complete&=Paint(column,lower)==636 && solid(column,lower+1)==668;
            if(complete)yield return new(Design.MapMazePen,x,y,right-x+1,lower-y+2);
        }
    }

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
    void MapMazePen()
    {
        // Use the two native cap lengths and repeated 3-pixel bar strokes
        // for previews that have no individual layer captures yet.
        foreach(int y in new[]{1,65})
        {
            Box(1,143,y,y+2.8f,25.4f,30);
            Box(1,143,y,y+2.8f,0,4.1f);
            for(int x=3;x<141;x+=8)Box(x,x+3,y+.35f,y+2.45f,3.6f,26.2f);
            Box(1,6,y,y+2.8f,0,29.8f);
            Box(138,143,y,y+2.8f,0,29.8f);
        }
        Box(1,6,1,67.8f,26.2f,29.7f);
        Box(138,143,1,67.8f,26.2f,29.7f);
    }

    internal static Structure FitMazePen(int w,int h,byte[] mask)
    {
        int front=h-32,mid=(32+front)/2;
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        int left=0,right=w;
        while(left<w/2 && !Ink(left,mid))left++;
        int leftEnd=left;
        while(leftEnd<w/2 && Ink(leftEnd,mid))leftEnd++;
        while(right>w/2 && !Ink(right-1,mid))right--;
        int rightStart=right;
        while(rightStart>w/2 && Ink(rightStart-1,mid))rightStart--;
        bool Side(int x,int y)=>y>=4 && y<front+4 && (x<leftEnd || x>=rightStart) && Ink(x,y);
        bool Rail(int x,int y)=>Ink(x,y) && (y<32 || y>=front) && !Side(x,y);
        var builder=new Builder();

        // The two cross-panels stand vertically. Preserve the painted
        // cap, bottom trim and every air gap between the thin uprights.
        builder.AppendPaintedVolume(w,h,Rail,(x,y,n)=>
        {
            float panel=y<=32?front:0;
            float center=Math.Max(0,h-y-panel-2.55f);
            float radius=n==4?1.23f:.89f;
            return(Math.Clamp(center+radius,0,h-y),Math.Max(0,center-radius));
        },compact:true);

        // The side stripes are the top of a narrow rail running in the
        // depth direction. It meets the cross-panel caps at their height.
        builder.AppendPaintedVolume(w,h,Side,(x,y,n)=>
        {
            bool west=x<=leftEnd;
            float middle=west?(left+leftEnd)*.5f:(rightStart+right)*.5f;
            float span=west?leftEnd-left:right-rightStart;
            float edge=Math.Clamp(2*MathF.Abs(middle-x)/Math.Max(1,span),0,1);
            float cap=29.2f-1.05f*edge;
            return(Math.Min(h-y,cap),Math.Max(0,cap-1.6f-.33f*n));
        },compact:true);

        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,front+5,true,separateShadowParts:true){NativeContacts=true};
    }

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

    internal static Structure FitMazeHedge(Design design,int w,int h,byte[] mask)
    {
        bool across=design==Design.MapMazeAcross;
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        var builder=new Builder();
        var cap=new float[w+1];
        if(across)
        {
            float CapAt(int x)
            {
                int rows=0,count=0;
                for(int column=Math.Max(0,x-3);column<Math.Min(w,x+4);column++)
                {
                    int row=0;
                    while(row<12 && !Ink(column,row))row++;
                    rows+=row;count++;
                }
                return 18.65f-.32f*rows/Math.Max(1,count);
            }
            // The greenery still cuts every native outline. Fit the
            // crown between neighboring sprigs as one continuous mantle.
            for(int left=0;left<w;left+=8)
            {
                int right=Math.Min(left+8,w);
                float a=CapAt(left),b=CapAt(right);
                for(int x=left;x<=right;x++)cap[x]=a+(b-a)*(x-left)/(right-left);
            }
        }
        builder.AppendPaintedVolume(w,h,Ink,(x,y,_)=>
        {
            float p=h-y;
            if(across)
            {
                // Exact visible leaf edges ride a shallow arc in world
                // Y. The paired solid foot, never the paint-only top of
                // a secret passage, supplies this enclosing hedge.
                float near=Math.Min(p,Math.Max(0,Math.Min(cap[x],p-.38f)));
                return(near,Math.Max(0,Math.Min(near-.24f,p-15.2f)));
            }
            float edge=MathF.Abs(8-x);
            float crown=edge<=4?17.55f-.12f*edge:edge<=6?17.07f-.62f*(edge-4):
                15.83f-1.69f*(edge-6);
            return(Math.Min(p,crown),0);
        },compact:true);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new Structure(faces.ToArray(),w,h,across?17:h,true,separateShadowParts:true){NativeContacts=true};
    }

    void MapMazeWitchHut()
    {
        Box(3.6f,60.4f,3.6f,42.5f,16.9f,45.2f);
        Gable(3.6f,42.5f,44.5f,3f,1.35f,45.75f,1.5f,(0,48.95f),(32,81.95f),(64,48.95f));
        Box(24.95f,41.2f,.6f,4.3f,14.45f,42.35f);
        Box(26.1f,40.25f,.18f,3.9f,12.45f,15.55f);
        Box(8.85f,17.8f,2.25f,4.6f,28.8f,53.5f);
        foreach(int offset in new[]{0,30})
        {
            var hip=P(16.8f+offset,4.45f,18.95f);
            var joint=P(16.65f+offset,3.65f,10.7f);
            var ankle=P(15.85f+offset,2.45f,6.55f);
            TownRod(hip,joint,1.98f,1.48f);
            TownRod(joint,ankle,1.48f,1.3f);
            TownRod(ankle,P(11f+offset,1.2f,.6f),1.28f,.45f);
            TownRod(ankle,P(16.4f+offset,.65f,.48f),1.05f,.37f);
            TownRod(ankle,P(19.65f+offset,2.45f,4.35f),1.02f,.37f);
        }
    }

    internal static Structure FitMazeWitchHut(byte[] mask,Func<int,int,uint> pixel)
    {
        const int w=64,h=128;
        var builder=new Builder();
        builder.MapMazeWitchHut();
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        var shell=new Structure(faces.ToArray(),w,h,47,true,separateShadowParts:true);
        var fitted=SpriteSkin.Shape(shell,mask,true,.4f,stenciledShadowGaps:true,compactRuns:true,
            surfaceOffset:(x,y)=>
            {
                uint ink=pixel(x,y);
                int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
                // The red curtain is behind its gilded door jamb.
                // Small slate boards in the gable sit below the sash.
                if(x is >=25 and <=39 && y is >=87 and <=109 && r>g+42 && b>g+10)return -1.12f;
                if(x is >=26 and <=37 && y is >=54 and <=69 && g>b+8 && b>r+6)return -.82f;
                if(y<78 && (ink&0xffffff)==0x022056)return -.41f;
                return 0;
            });
        fitted.UsePaintedContacts();
        return fitted;
    }

    readonly record struct SpiderJoint(float X,float Y,float Z)
    {
        internal Vector3 World=>ArtCamera.Surface(X,Y-32,Z);
    }

    // The atlas has separate front, middle, and rear strokes along both
    // sides of its body. Keep the painted corners and the ground toes.
    static readonly SpiderJoint[][] SpiderLegs={
        new SpiderJoint[]{new(13.4f,4.4f,12),new(8.4f,4.4f,13.2f),new(4.8f,2.15f,10.6f),new(2.15f,3.65f,5.7f),new(1.05f,6.6f,.65f)},
        new SpiderJoint[]{new(12.3f,11.1f,11.3f),new(8.2f,11.15f,12.25f),new(5.2f,8.4f,9.85f),new(2.75f,9.15f,6.6f),new(1.15f,15.85f,.46f)},
        new SpiderJoint[]{new(13.75f,17.8f,9.5f),new(8.55f,17.85f,10.9f),new(5.15f,20.3f,7.1f),new(2.25f,21.3f,4.8f),new(1.25f,24.5f,.44f)},
        new SpiderJoint[]{new(13.2f,21.4f,8.2f),new(8.25f,21.65f,9.5f),new(4.5f,23.2f,6.45f),new(3.0f,26.75f,2.9f),new(8.3f,30.3f,.46f)},
        new SpiderJoint[]{new(19.05f,4.65f,12),new(23.1f,4.6f,13.3f),new(27.1f,2.0f,10.65f),new(29.85f,3.45f,5.8f),new(30.8f,6.6f,.65f)},
        new SpiderJoint[]{new(20.65f,11.1f,11.1f),new(24.15f,11.15f,12.6f),new(27.1f,8.35f,9.65f),new(29.35f,9.3f,6.35f),new(30.8f,16.5f,.45f)},
        new SpiderJoint[]{new(20.35f,17.65f,9.85f),new(23.25f,17.95f,11.0f),new(26.55f,20.0f,7.15f),new(29.6f,21.7f,4.7f),new(30.25f,24.5f,.46f)},
        new SpiderJoint[]{new(20.25f,21.2f,8.05f),new(24.2f,21.35f,9.35f),new(27.9f,23.25f,6.55f),new(29.3f,26.1f,3.0f),new(23.65f,29.95f,.43f)}
    };

    void MapMazeSpider()
    {
        Turn(16.4f,9.25f,7.42f,6.45f,16,(7.5f,.55f),(9.2f,.96f),(13.6f,1),(16.6f,.56f));
        Turn(16.6f,4.55f,5.0f,3.55f,14,(4.3f,.51f),(6.2f,1),(9.7f,.74f));
        foreach(var leg in SpiderLegs)
        for(int i=1;i<leg.Length;i++)
            TownRod(leg[i-1].World,leg[i].World,.7f,i==leg.Length-1?.28f:.7f);
    }

    internal static Structure FitMazeSpider(byte[] mask,Func<int,int,uint> pixel)
    {
        const int w=32,h=32;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        static float Oval(int x,int y,float cx,float cy,float rx,float ry)
        {
            float u=(x-cx)/rx,v=(y-cy)/ry;
            return Math.Max(0,1-u*u-v*v);
        }
        bool Body(int x,int y)=>Oval(x,y,16.3f,11.1f,7.6f,9.35f)>0;
        bool Head(int x,int y)=>y>=19 && Oval(x,y,16.8f,24.1f,6.3f,6.6f)>0;
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && (Body(x,y) || Head(x,y)),(x,y,_)=>
        {
            bool head=y>=19;
            float shape=head?Oval(x,y,16.8f,24.1f,6.3f,6.6f):Oval(x,y,16.3f,11.1f,7.6f,9.35f);
            uint c=pixel(Math.Min(x,w-1),Math.Min(y,h-1));
            float eye=(c&0xffffff) is 0x3700ff or 0x44009e?.4f:0;
            float z=Math.Clamp((head?4.15f:8.15f)+(head?3.95f:7.7f)*MathF.Sqrt(shape)+eye,0,h-y);
            return(z,Math.Max(0,z-(head?3.6f:6.1f)));
        },compact:true);
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && !Body(x,y) && !Head(x,y),(x,y,n)=>
        {
            float closest=float.PositiveInfinity,z=0;
            var point=new Vector2(x,y);
            foreach(var leg in SpiderLegs)
            for(int i=1;i<leg.Length;i++)
            {
                var a=leg[i-1];var b=leg[i];
                Vector2 start=new(a.X,a.Y),dir=new(b.X-a.X,b.Y-a.Y);
                float t=Math.Clamp(Vector2.Dot(point-start,dir)/dir.LengthSquared(),0,1);
                float d=Vector2.DistanceSquared(point,start+dir*t);
                if(d>=closest)continue;
                closest=d;
                z=a.Z+(b.Z-a.Z)*t;
            }
            z=Math.Min(h-y,z+.14f*n);
            return(z,Math.Max(0,z-.7f-.2f*n));
        },compact:true);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new Structure(faces.ToArray(),w,h,32,true,separateShadowParts:true){NativeContacts=true};
    }
}
