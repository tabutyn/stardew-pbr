using System.Numerics;

namespace StardewPBR;

internal static class GlassRoomArt
{
    internal static bool Native(int width,int height,Func<int,int,int> wall,Func<int,int,int> front)=>
        width==20 && height==24 && wall(2,1)==1979 && wall(16,4)==1979 &&
        (wall(9,7) is 2009 or 2046) && (wall(10,7) is 1977 or 2047) && front(9,6)==2014 && front(18,4)==2077;

    internal static bool Basin(int index)=>index is 2014 or 2015 or 2009 or 1977 or 2046 or 2047;
    // Native townInterior sprites. The roof turns are layered over the
    // outer pane, so both 3 and 11 belong to the right bay.
    internal static bool Pane(int index)=>index is >=1978 and <=1981 or >=2010 and <=2013 or
        >=2042 and <=2045 or 2074 or 2077;
    internal static bool Rear(int id)=>id is 10 or 1979 or 1980 or 2011 or 2012 or 2043 or 2044;
    internal static bool LeftBay(int id)=>id is 1 or 1978 or 2010 or 2042 or 2074;
    internal static bool RightBay(int id)=>id is 3 or 11 or 1981 or 2013 or 2045 or 2077;

    // First rim pixel is at row 8, rear sill at row 112. The cutaway
    // paint above the side bays projects into their existing walls.
    // At the south entrance the last 165 is a threshold, never a dam.
    internal const int RailHeight=112-8;
    internal static IndoorWall.Trim? Border(int x,int y,int id)
    {
        bool matches=(x,y,id) switch
        {
            (0,1,32) or (19,1,11 or 36)=>true,
            (0,>=2 and <=21,64) or (19,>=2 and <=21,68)=>true,
            (0,22,160) or (1,22,161) or (9,22,162) or (11,22,163) or
            (18,22,166) or (19,22,167)=>true,
            (>=2 and <=8 or >=12 and <=17,22,165)=>true,
            (9,23,96) or (10,23,165) or (11,23,130)=>true,
            _=>false
        };
        if(!matches)return null;
        var side=id switch
        {
            32 or 64 or 96=>IndoorWall.Side.Left,
            36 or 68 or 130=>IndoorWall.Side.Right,
            _=>IndoorWall.Side.Front
        };
        return new(RailHeight,false,y<8 || y==23 && id==165,side,id);
    }

    // The orange band is eight texels wide. Sweep it around the two
    // chamfered corners and turn the jambs south at the open door.
    // Native-view caps keep the painted top at its original projection.
    internal static int Setback(int id)=>id is >=160 and <=167?16:0;
    internal static Structure Wall(Facet[] caps,int id)
    {
        // The rail is painted over the last planting row. Seat its
        // physical band on the outside course beside the threshold.
        // Lengthen both returns so the corner still seals the room.
        int shift=Setback(id);
        var faces=new List<Facet>(12);
        void Strip(float x0,float x1,float back0,float back1,float front0,float front1)
        {
            if(shift!=0)
            {
                if(id is not (160 or 167)){back0+=shift;back1+=shift;}
                front0+=shift;front1+=shift;
            }
            var a=new Vector3(x0,back0-16,0);var b=new Vector3(x1,back1-16,0);
            var c=new Vector3(x1,front1-16,0);var d=new Vector3(x0,front0-16,0);
            var up=Vector3.UnitZ*RailHeight;
            faces.Add(new(a+up,b+up,c+up,Vector3.UnitZ));
            faces.Add(new(c+up,d+up,a+up,Vector3.UnitZ));
            Side(a,b);Side(b,c);Side(c,d);Side(d,a);
            void Side(Vector3 p,Vector3 q)
            {
                var n=Vector3.Normalize(Vector3.Cross(q-p,up));
                faces.Add(new(p,q,q+up,n));faces.Add(new(q+up,p+up,p,n));
            }
        }
        switch(id)
        {
            case 64: Strip(8,16,0,0,16,16);break;
            case 68: Strip(0,8,0,0,16,16);break;
            // The jambs bridge the two rows, each owning half of
            // the corner so no coplanar wall sits inside another.
            case 96: Strip(8,16,-8,-8,16,16);break;
            case 130: Strip(0,8,-8,-8,16,16);break;
            case 162: Strip(0,8,8,8,16,16);break;
            case 163: Strip(8,16,8,8,16,16);break;
            case 160: Strip(8,16,0,0,8,16);break;
            case 167: Strip(0,8,0,0,16,8);break;
            case 161: Strip(0,8,0,8,16,16);Strip(8,16,8,8,16,16);break;
            case 166: Strip(0,8,8,8,16,16);Strip(8,16,8,0,16,16);break;
            default: Strip(0,16,8,8,16,16);break;
        }
        return new(caps,16,16,id is 96 or 130?24:16,forwardDepth:shift,physicalFaces:faces.ToArray());
    }

    // Use the captured rail grain on the previously hidden faces.
    // The light/dark edges at each panel joint come from the same tile.
    internal static uint WallInk(Cutout art,IndoorWall.Trim trim,Vector3 point,float level)
    {
        int strip=9+((int)Math.Max(0,point.Z-level)%32)/5;
        int u=((int)MathF.Floor(point.X)-art.Left)&15;
        int v=((int)MathF.Floor(point.Y-level)-art.Y-Setback(trim.GlassTile))&15;
        if(trim.Side==IndoorWall.Side.Left)u=strip;
        else if(trim.Side==IndoorWall.Side.Right)u=15-strip;
        else v=strip;
        uint sample=art.Pixel(art.Left+u,art.Y-16+v);
        return sample==0?0xff284c82u:sample;
    }

    // The pane inclines by one source row per column at the chamfers.
    // Keep the rotated rail on its own orange strip, clear of the matte.
    internal static int CapRow(Sprite art,int x,int y)
    {
        int u=Math.Clamp(x-art.X,0,art.Width-1);
        int first=art.Y+6+(art.Design switch {
            Design.MapGlassLeft=>art.Width-1-u,
            Design.MapGlassRight=>u,
            _=>0
        });
        return Math.Clamp(y,first+2,first+9);
    }

    internal static bool Frame(Design shape)=>shape is Design.MapGlassRear or Design.MapGlassLeft or Design.MapGlassRight;
    internal static bool Model(Design shape)=>Frame(shape) || shape is Design.MapGlassPlanter or Design.MapGlassShelf or Design.MapGlassHose
        or Design.MapGlassPalm or Design.MapGlassFlower or Design.MapGlassPot or Design.MapGlassSprout or Design.MapGlassEdging;

    internal static bool Backdrop(int r,int g,int b)=>r<8 && g<8 && b<8;
    internal static bool Glazing(int r,int g,int b)=>g>=r+14 && b+8>=g;

    internal static uint Glaze(Cutout art,Sprite sprite,Vector3 local)
    {
        int x=Math.Clamp((int)local.X,0,sprite.Width-1);
        int y=Math.Clamp((int)MathF.Floor(sprite.Height+local.Y-local.Z),0,sprite.Height-1);
        uint ink=art.Pixel(sprite.X+x,sprite.Y+y);
        if(!Glazing((int)(ink&255),(int)(ink>>8&255),(int)(ink>>16&255)))return 0;
        const uint alpha=106;
        uint Channel(int shift)=>((ink>>shift&255)*alpha+127)/255;
        return alpha<<24 | Channel(16)<<16 | Channel(8)<<8 | Channel(0);
    }

    // The native images behind the glazed wall have no floor behind the
    // walkable boundary. The original angle composites the painted panes.
    internal static void KeepBackdrop(bool[] matte,int width,int height,int originX,int originY)
    {
        int left=Math.Max(0,16-originX),right=Math.Min(width,304-originX);
        if(right<=left)return;
        int top=Math.Max(0,-originY),bottom=Math.Min(height,112-originY);
        for(int y=top;y<bottom;y++)Array.Fill(matte,true,y*width+left,right-left);
    }
}

internal sealed partial class Builder
{
    void MapGlassFrame(Design shape)
    {
        if(shape==Design.MapGlassRear)
        {
            foreach(int x in new[]{1,23,55,87,119,151,183,215,247,254})
                Box(x,x+2,1,5,0,96);
            // Keep the sill and roof rail as physical casters. The
            // narrow glazing strips stay in the fitted camera artwork.
            Box(1,256,1,5,0,2);
            Box(1,256,1,5,94,96);
            return;
        }
        float inset=shape==Design.MapGlassLeft?7:5;
        foreach(int d in new[]{1,23,46,66})Box(inset,inset+3,d,d+3,0,58);
        Box(inset,inset+3,1,69,0,2);
        Box(inset,inset+3,1,69,56,58);
    }

    void MapGlassFixture(Design shape)
    {
        if(shape==Design.MapGlassPlanter)
        {
            Box(2,30,2,14,0,5);
            Box(1,31,1,15,4,8);
            Turn(8,7,6.7f,5,10,(6,1),(10,.94f),(15,.5f));
            Turn(16,8,6.8f,5.8f,10,(6,.91f),(11,1),(18,.51f));
            Turn(24,7,6.5f,5,10,(6,1),(11,.94f),(15,.42f));
        }
        if(shape==Design.MapGlassShelf)
        {
            Box(2,30,3,12,0,6);
            Box(2,30,3,12,8,11);
            foreach(int x in new[]{2,25})Box(x,x+5,2,13,0,9);
            Box(2,5,9,13,8,24);
        }
        if(shape==Design.MapGlassHose)
            Turn(8,5,4.8f,4,10,(0,.6f),(1,1),(3,1),(4,.65f));
    }
}
