using System.Numerics;

namespace StardewPBR;

internal readonly record struct BookcaseLayout(int Width,int Height,int Depth,int Left,int Right,
    int[] OpenRows,bool Artist=false,bool Gable=false,bool Foliage=false,bool Door=false,bool Library=false)
{
    // The paired rows bound the painted space above each shelf. The
    // boards end at the front and the books sit inside those openings.
    internal static BookcaseLayout? Stock(string id)=>id switch
    {
        "(F)1283"=>new(32,48,7,3,29,new[]{9,45},Artist:true),
        "(F)1285"=>new(32,48,7,4,28,new[]{10,18,22,30,34,42}),
        "(F)1287"=>new(32,48,6,4,28,new[]{22,30,34,42},Gable:true),
        "(F)1289"=>new(32,48,6,5,27,new[]{11,19,21,29,32,41}),
        "(F)GrayJojaBookcase" or "(F)JojaBookcase"=>new(32,48,6,5,27,new[]{22,30,34,42}),
        "(F)JunimoBookcase"=>new(32,48,7,7,25,new[]{17,24,31,38},Foliage:true),
        "(F)RetroBookcase"=>new(32,48,8,3,29,new[]{10,17,21,28,32,41},Door:true),
        "(F)ShortBookcase"=>new(32,32,7,4,28,new[]{10,17,20,27}),
        "(F)LargeWizardBookcase"=>new(48,48,6,5,43,new[]{10,16,19,25,28,34,37,43}),
        "(F)WizardBookcase"=>new(32,48,6,5,27,new[]{10,16,19,25,28,34,37,43}),
        "(F)ShortWizardBookcase"=>new(32,32,6,5,27,new[]{12,18,21,27}),
        "(F)SmallWizardBookcase"=>new(16,32,6,5,11,new[]{12,18,21,27}),
        _=>null
    };
}

internal sealed class BookcaseArt
{
    readonly uint[] ink;
    readonly int[] crown;
    readonly HashSet<uint> wood=new();
    readonly HashSet<uint>[] backing;
    internal readonly BookcaseLayout Layout;
    internal int Width=>Layout.Width;
    internal int Height=>Layout.Height;
    internal readonly int Front,Back;

    internal BookcaseArt(BookcaseLayout layout,Func<int,int,uint> pixel)
    {
        Layout=layout;
        ink=new uint[Width*Height];
        for(int y=0;y<Height;y++)
        for(int x=0;x<Width;x++)ink[y*Width+x]=pixel(x,y);

        int last=Height-1;
        while(last>0 && !Enumerable.Range(0,Width).Any(x=>Solid(Pixel(x,last))))last--;
        Front=Height-1-last;
        Back=Front+layout.Depth;

        crown=new int[Width];
        for(int x=0;x<Width;x++)
        {
            // The Junimo vines have their own volume above the wooden
            // cabinets. Their irregular edge doesn't set the case top.
            int y=layout.Foliage?17:0;
            while(y<Height && !Solid(Pixel(x,y)))y++;
            crown[x]=y;
        }

        if(layout.Artist)
        {
            for(int y=0;y<9;y++)
            for(int x=0;x<Width;x++)
                if(Solid(Pixel(x,y)))wood.Add(Pixel(x,y));
            wood.Add(Pixel(layout.Left,9));
        }

        backing=new HashSet<uint>[layout.OpenRows.Length/2];
        for(int i=0;i<backing.Length;i++)
        {
            if(layout.Library)
            {
                // Library stamps repeat the same spine colors across
                // several bays. Only the dark stile shade behind them is
                // lining, even when many matching books share a shelf.
                backing[i]=new(){Pixel(0,layout.OpenRows[i*2])};
                continue;
            }
            var colors=Enumerable.Range(layout.Left,layout.Right-layout.Left)
                .Select(x=>Pixel(x,layout.OpenRows[i*2]))
                .Where(Solid).GroupBy(c=>c).OrderByDescending(g=>g.Count());
            // Wide dark spans belong to the lining. Leave the narrow
            // stacks at the front of the bay, even on the upper row.
            backing[i]=colors.Where(g=>g.Count()>=4).Select(g=>g.Key).ToHashSet();
        }
    }

    internal static bool Solid(uint pixel)=>pixel>>24>=224;
    uint Pixel(int x,int row)=>(uint)x<Width && (uint)row<Height?ink[row*Width+x]:0;

    internal int Crest(int x)=>Height-Back-crown[x];
    internal bool Leaf(int x,int row)
    {
        if(!Layout.Foliage || row>=24)return false;
        uint c=Pixel(x,row);
        uint r=c&255,g=c>>8&255,b=c>>16&255;
        return Solid(c) && (row<17 || g>=r+5 && g>=b+8 && b<48);
    }

    internal int Bay(int x,int row)
    {
        if(x<Layout.Left || x>=Layout.Right || Layout.Door && x<16 && row>=32)return -1;
        for(int i=0;i<backing.Length;i++)
            if(row>=Layout.OpenRows[i*2] && row<Layout.OpenRows[i*2+1] &&
                (!Layout.Artist || !wood.Contains(Pixel(x,row))))return i;
        return -1;
    }

    internal bool Carcass(int x,int z)
    {
        int row=Height-1-Front-z;
        return z<Crest(x) && Solid(Pixel(x,row)) && !Leaf(x,row) && Bay(x,row)<0;
    }

    internal bool Lining(int x,int z)
    {
        int row=Height-1-Front-z;
        return z<Crest(x) && Bay(x,row)>=0 && Solid(Pixel(x,row)) && !Leaf(x,row);
    }

    internal bool CoversDepth(int x,int z,int d)=>
        Solid(Pixel(x,Height-1-d-z)) && Solid(Pixel(x,Height-2-d-z));

    internal bool Contents(int x,int z)
    {
        int row=Height-2-Front-z;
        int bay=Bay(x,row);
        uint c=Pixel(x,row);
        return z<Crest(x) && bay>=0 && Solid(c) && !Leaf(x,row) &&
            (Layout.Artist || !backing[bay].Contains(c));
    }

    internal uint Sample(Vector3 p,Vector3 n)
    {
        int x=Math.Clamp((int)p.X,0,Width-1);
        float d=-p.Y;
        int row=Math.Clamp((int)MathF.Floor(Height-d-p.Z),0,Height-1);
        uint c=Pixel(x,row);
        if(Leaf(x,row))return c|0xff000000u;
        if(n.Y>.45f && Solid(c))return c|0xff000000u;
        if(n.Z>.7f && p.Z>=Crest(x)-.1f)
        {
            // Use actual cap paint, avoiding a second copy of signage
            // or books on the horizontal top.
            c=Pixel(x,Math.Min(Height-2,crown[x]+1));
            if(Solid(c) && !Layout.Foliage)return c|0xff000000u;
        }

        // Extend the native stile's material over the concealed back,
        // straight sides and the newly visible edges of the shelves.
        int edge=n.X<-.2f?Layout.Left-2:Layout.Right+1;
        c=Pixel(edge,row);
        if(!Solid(c) || Leaf(edge,row))c=Pixel(edge,Height-12);
        return c|0xff000000u;
    }
}

internal sealed partial class Builder
{
    // The stock case is also a map fitting. The measurement pass below
    // replaces the bare shelves with the actual painted books and feet.
    void LibraryCase(BookcaseLayout layout)
    {
        int back=layout.Depth+1,height=layout.Height-back;
        Box(0,layout.Left,1,back,3,height);
        Box(layout.Right,layout.Width,1,back,3,height);
        Box(layout.Left,layout.Right,back-1,back,3,height);
        for(int z=3;z<height;z++)
        {
            int y=layout.Height-2-z;
            if(!Enumerable.Range(0,layout.OpenRows.Length/2).Any(i=>
                y>=layout.OpenRows[i*2] && y<layout.OpenRows[i*2+1]))
                Box(layout.Left,layout.Right,1,back-1,z,z+1);
        }
        foreach(int x in new[]{2,layout.Width-6})Box(x,x+4,1,back,0,3);
    }

    internal static Structure FitBookcase(BookcaseArt art,Structure template,byte[] mask)
    {
        var model=new Builder();
        // Vertical face boards and horizontal shelves occupy the same
        // span between the two side panels. A thinner plane at the back
        // and a shallower row of contents leave real recesses.
        int width=art.Width,height=art.Height,front=art.Front,back=art.Back;
        int ridgeLimit=art.Layout.Gable?height-back-14:height;
        if(art.Layout.Artist)
        {
            // Each board remains straight in X/Z. At the irregular display
            // openings, stop the depth wherever the native sightline is clear.
            for(int d=front;d<back;d++)
                model.BookcasePanels(width,height,d,d+1,(x,z)=>art.CoversDepth(x,z,d) &&
                    (art.Carcass(x,z) || (d==back-1?art.Lining(x,z):d>front && art.Contents(x,z))));
        }
        else
        {
            model.BookcasePanels(width,height,front,back,(x,z)=>z<ridgeLimit && art.Carcass(x,z));
            model.BookcasePanels(width,height,back-1,back,art.Lining);
            model.BookcasePanels(width,height,front+1,back-1,art.Contents);
        }

        if(art.Layout.Gable)
        {
            // The original diagonal goes one column inward per row. The
            // ridge and level eaves bridge the 32-pixel case.
            float ridge=height-back-.125f;
            model.Roof(front,back,ridgeLimit,(0,ridgeLimit),(14,ridge),(18,ridge),(32,ridgeLimit));
        }
        if(art.Layout.Foliage)model.FurnitureVines(width,height,(x,y)=>y<24 && art.Leaf(x,y),front,back);
        return model.SkinMeasuredFurniture(width,height,template.RearDepth,mask);
    }

    void FurnitureVines(int width,int height,Func<int,int,bool> covered,int front,int back)
    {
        // Keep leaf openings in the projection. The three vine groups
        // round in and out over the top instead of spanning a flat panel.
        bool Leaf(int x,int row)=>(uint)x<width && (uint)row<height && covered(x,row);
        float Depth(float x,int row)
        {
            float center=x<width*.3125f?width*.15625f:x<width*.6875f?width*.5f:width*.84375f;
            float edge=Math.Min(1,Math.Abs(x-center)/6);
            return Math.Min(back-2.4f,front+1.5f+edge*edge*2.2f+(row<8?1.2f:0));
        }
        Vector3 At(int x,int row,float d)=>P(x,d,height-row-d);
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            if(!Leaf(x,y))continue;
            float near=Depth(x,y),right=Depth(x+1,y);
            float far=near+2.4f,farRight=right+2.4f;
            var a=At(x,y,near);var b=At(x+1,y,right);
            var c=At(x+1,y+1,right);var d=At(x,y+1,near);
            var e=At(x,y,far);var f=At(x+1,y,farRight);
            var g=At(x+1,y+1,farRight);var h=At(x,y+1,far);
            Quad(a,b,c,d,Vector3.UnitY);Quad(e,h,g,f,-Vector3.UnitY);
            if(!Leaf(x-1,y))Quad(a,d,h,e,-Vector3.UnitX);
            if(!Leaf(x+1,y))Quad(b,f,g,c,Vector3.UnitX);
            if(!Leaf(x,y-1) || y==8)Quad(a,e,f,b,Vector3.UnitZ);
            if(!Leaf(x,y+1) || y==7)Quad(d,c,g,h,-Vector3.UnitZ);
        }
    }

    void BookcasePanels(int width,int height,int front,int back,Func<int,int,bool> solid)
    {
        // Merge equal upright runs so a straight painted rail produces a
        // single planar board rather than a separate solid for each texel.
        var started=new int[width*(width+1)];
        Array.Fill(started,-1);
        var row=new bool[started.Length];
        for(int z=0;z<=height;z++)
        {
            if(z<height)
                for(int x=0;x<width;)
                {
                    if(!solid(x,z)){x++;continue;}
                    int end=x+1;
                    while(end<width && solid(end,z))end++;
                    row[x*(width+1)+end]=true;
                    x=end;
                }
            for(int i=0;i<started.Length;i++)
            {
                if(row[i])
                {
                    if(started[i]<0)started[i]=z;
                    row[i]=false;
                }
                else if(started[i]>=0)
                {
                    Box(i/(width+1),i%(width+1),front,back,started[i],z);
                    started[i]=-1;
                }
            }
        }
    }
}
