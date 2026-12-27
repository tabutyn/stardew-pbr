using System.Numerics;

namespace StardewPBR;

internal readonly record struct AquariumLayout(int Width,int Left,int Right,int Top,int Bottom,int Water,int Depth,
    bool RoundWindow=false,bool OpenTop=false,bool Plants=false)
{
    internal static AquariumLayout? Stock(string id)=>id switch
    {
        "(F)2304"=>new(64,2,62,13,41,14,12),
        "(F)2312"=>new(80,2,78,13,40,14,13),
        "(F)2322"=>new(32,2,30,13,41,14,12),
        "(F)2400"=>new(112,4,108,10,40,12,13),
        "(F)2414"=>new(32,5,27,17,38,22,13,RoundWindow:true),
        "(F)CCFishTank"=>new(96,8,82,4,42,20,12,OpenTop:true),
        "(F)JungleTank"=>new(64,4,60,13,40,14,13,Plants:true),
        _=>null
    };
}

internal sealed class AquariumArt
{
    internal const int Height=48;
    readonly uint[] backdrop,glazing;
    internal readonly AquariumLayout Layout;
    internal int Width=>Layout.Width;
    internal readonly int Front,Back,Floor,Water,Top;
    internal AquariumArt(AquariumLayout layout,Func<int,int,uint> atlas)
    {
        Layout=layout;
        backdrop=new uint[Width*Height];
        glazing=new uint[backdrop.Length];
        for(int y=0;y<Height;y++)
        for(int x=0;x<Width;x++)
        {
            backdrop[y*Width+x]=atlas(x,y);
            glazing[y*Width+x]=atlas(x+Width,y);
        }
        int last=Height-1;
        while(last>0 && !Enumerable.Range(0,Width).Any(x=>Rim(x,last)))last--;
        Front=Height-1-last;
        Back=layout.Depth;
        Floor=Height-layout.Bottom-Front;
        Water=Height-layout.Water-Front;
        Top=Height-layout.Top-Front;
    }

    uint Sample(uint[] ink,int x,int row)=>(uint)x<Width && (uint)row<Height?ink[row*Width+x]:0;
    uint BackInk(int x,int y)=>Sample(backdrop,x,y);
    uint PaneInk(int x,int y)=>Sample(glazing,x,y);
    static bool Opaque(uint ink)=>ink>>24>=224;
    static bool Tint(uint ink)=>(ink>>24) is >0 and <224 && (ink&0xffffff)!=0;

    internal bool Window(int x,int y)
    {
        var l=Layout;
        if(x<l.Left || x>=l.Right || y<l.Top || y>=l.Bottom)return false;
        if(l.RoundWindow)return Tint(PaneInk(x,y));
        if(l.OpenTop && y is 18 or 19)return false;
        return !(Opaque(PaneInk(x,y)) && !l.Plants);
    }

    internal bool Rim(int x,int y)
    {
        if(Window(x,y))return false;
        return Opaque(PaneInk(x,y)) || Opaque(BackInk(x,y));
    }

    internal bool Stile(int x,int d,int z)
    {
        if(d<Front)return false;
        int row=Height-1-d-z;
        if(z<Floor)
        {
            // Keep the native gaps below the Deluxe and Jungle bases.
            int foot=Math.Min(2,(Back-Front-1)/3);
            bool separated=Floor-z>=Floor-1;
            return Rim(x,row) && Rim(x,row-1) && (!separated || d<Front+foot || d>=Back-foot);
        }
        if(Layout.RoundWindow)
        {
            if(d>=Back-2 || x<=1 || x>=Width-2)
                return Rim(x,row) && Rim(x,row-1) || z<Top && Painted(x,row) && Painted(x,row-1);
            return d<Front+3 && Rim(x,row) && Rim(x,row-1) ||
                z>=Top && Rim(x,row) && Rim(x,row-1);
        }
        if(z>=Top)
            return Rim(x,row) && Rim(x,row-1) &&
                (!Layout.OpenTop || x<Layout.Left || x>=Layout.Right || d<Front+1 || d>=Back-1);
        if(d<=Front+1 && Rim(x,row) && Rim(x,row-1))return true;
        if((x<Layout.Left || x>=Layout.Right) && (d<Front+2 || d>=Back-2))
            return Rim(x,row) && Rim(x,row-1);
        // The Community Center tank's light/pipe sits on the back rail,
        // over the glass. Its narrow footprint is read from the opaque art.
        return Layout.OpenTop && d>=Back-2 && Rim(x,row) && Rim(x,row-1);
    }

    internal bool Painted(int x,int y)=>Window(x,y) || Rim(x,y);

    internal int CrownRow(int x)
    {
        for(int row=0;row<Height;row++)if(Painted(x,row))return row;
        return Height;
    }

    internal uint SolidInk(Vector3 p,Vector3 normal)
    {
        int x=Math.Clamp((int)p.X,0,Width-1);
        float d=-p.Y;
        int y=(int)MathF.Floor(Height-d-p.Z);
        if(normal.Z>.6f && p.Z<=Floor+.2f)
        {
            // The native sand or foliage paint stays on the lower tray.
            int sourceRow=Math.Clamp(Layout.Bottom-2-(int)MathF.Round(d*.6f),Layout.Bottom-10,Layout.Bottom-1);
            uint sand=BackInk(Math.Clamp(x,Layout.Left+1,Layout.Right-2),sourceRow);
            if(Opaque(sand))return sand;
        }
        if(normal.Y>.6f || normal.Z>.6f)
        {
            uint own=PaneInk(x,y);
            if(Opaque(own) && Rim(x,y))return own;
            own=BackInk(x,y);
            if(Opaque(own))return own;
        }
        // Sample the actual wood/metal end trim for concealed sides.
        int row=Math.Clamp(y,0,Height-1);
        int stile=normal.X>0?Layout.Right:Layout.Left-1;
        uint edge=BackInk(stile,row);
        return Opaque(edge)?edge:BackInk(Layout.Left,Layout.Bottom+1)|0xff000000u;
    }

    internal uint Glaze(Vector3 p,Vector3 normal)
    {
        int x=Math.Clamp((int)p.X,Layout.Left,Layout.Right-1);
        if(Layout.Plants && normal.Y>.8f)
        {
            if(Math.Abs(p.Y+Back-1)<.02f)
            {
                // The painted jungle backdrop hangs behind the plants
                // and inside the glass. Its paint cannot cast a wall.
                int backdropRow=Math.Clamp(Height-1-Front-(int)p.Z,Layout.Top,Layout.Bottom-1);
                return Retint(BackInk(x,backdropRow),175);
            }
            if(Math.Abs(p.Y+Front+.55f)<.02f)
            {
                int foliageRow=(int)MathF.Floor(Height+p.Y-p.Z);
                uint leaf=PaneInk(x,foliageRow);
                return Opaque(leaf)?leaf:0;
            }
        }
        if(normal.Z>.7f)
        {
            // This film follows the measured horizontal water line.
            uint wet=PaneInk(Width/2,Layout.Water+1);
            return Retint(wet,117);
        }
        bool wetGlass=p.Z<Water;
        int row=Math.Clamp(Height-1-Front-(int)p.Z,Layout.Top,Layout.Bottom-1);
        uint pane=PaneInk(x,row);
        if(!Tint(pane))
            pane=PaneInk(Width/2,wetGlass?Layout.Water+2:Layout.Top+1);
        return Retint(pane,wetGlass?96u:58u);

        static uint Retint(uint ink,uint alpha)
        {
            uint a=ink>>24;
            if(a==0 || a==255)return alpha<<24 | 0x0035210eu;
            uint Channel(int bit)=>Math.Min(alpha,((ink>>bit&255)*alpha+a/2)/a);
            return alpha<<24 | Channel(16)<<16 | Channel(8)<<8 | Channel(0);
        }
    }
}

internal sealed partial class Builder
{
    internal static Structure FitAquarium(AquariumArt art,byte[] paint)
    {
        var model=new Builder();
        int front=art.Front,back=art.Back,floor=art.Floor;
        model.FurnitureVolume(art.Width,AquariumArt.Height,back,art.Stile,exterior:true);
        var l=art.Layout;
        // A flat tray under the gravel gets the shadow of the actual
        // stand. Water and glass have surfaces for picking but pass light.
        model.Box(l.Left,l.Right,front+1,back-1,floor-.75f,floor);
        int glassStart=model.faces.Count;

        // Trace the window tint in the front atlas. This preserves the
        // Modern tank's round glass inside its rectangular case.
        var runs=new Dictionary<(int Left,int Right),int>();
        for(int y=l.Top;y<=l.Bottom;y++)
        {
            var current=new HashSet<(int,int)>();
            if(y<l.Bottom)
                for(int x=l.Left;x<l.Right;)
                {
                    if(!art.Window(x,y)){x++;continue;}
                    int right=x+1;
                    while(right<l.Right && art.Window(right,y))right++;
                    current.Add((x,right));
                    runs.TryAdd((x,right),y);
                    x=right;
                }
            foreach(var (span,start) in runs.ToArray())
            {
                if(current.Contains(span))continue;
                float lo=AquariumArt.Height-front-y,hi=AquariumArt.Height-front-start;
                int x=span.Left,right=span.Right;
                model.Quad(P(x,front,lo),P(right,front,lo),P(right,front,hi),P(x,front,hi),Vector3.UnitY);
                runs.Remove(span);
            }
        }
        if(!l.RoundWindow)
        {
            int left=l.Left,right=l.Right;
            float RearTop(int x)=>Math.Min(art.Top,AquariumArt.Height-back-art.CrownRow(x));
            model.Quad(P(left,front,floor),P(left,back,floor),P(left,back,RearTop(left)),P(left,front,art.Top),-Vector3.UnitX);
            model.Quad(P(right,back,floor),P(right,front,floor),P(right,front,art.Top),P(right,back,RearTop(right-1)),Vector3.UnitX);
            // The rear pane ends under the native bevel of the hood.
            // Merge every run that reaches the same height.
            for(int x=left;x<right;)
            {
                float top=RearTop(x);
                int end=x+1;
                while(end<right && RearTop(end)==top)end++;
                model.Quad(P(x,back,floor),P(end,back,floor),P(end,back,top),P(x,back,top),-Vector3.UnitY);
                x=end;
            }
        }
        if(l.Plants)
        {
            float high=Math.Min(art.Top,AquariumArt.Height-back+1-
                Math.Max(art.CrownRow(l.Left),art.CrownRow(l.Right-1)));
            model.Quad(P(l.Left,back-1,floor),P(l.Right,back-1,floor),
                P(l.Right,back-1,high),P(l.Left,back-1,high),Vector3.UnitY);
            // The original front layer is opaque only at the actual
            // foreground foliage. Sample its cutouts at this inner plane.
            const float inside=.55f;
            model.Quad(P(l.Left,front+inside,floor),P(l.Right,front+inside,floor),
                P(l.Right,front+inside,art.Top),P(l.Left,front+inside,art.Top),Vector3.UnitY);
        }
        float waterBack=Math.Clamp(AquariumArt.Height-art.Water-
            Math.Max(art.CrownRow(l.Left),art.CrownRow(l.Right-1)),front+2,back-1);
        model.Quad(P(l.Left,front+1,art.Water),P(l.Right,front+1,art.Water),
            P(l.Right,waterBack,art.Water),P(l.Left,waterBack,art.Water),Vector3.UnitZ);
        model.transparentFaces=new HashSet<int>(Enumerable.Range(glassStart,model.faces.Count-glassStart));
        return model.SkinMeasuredFurniture(art.Width,AquariumArt.Height,back,paint);
    }
}
