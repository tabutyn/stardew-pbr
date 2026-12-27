using System.Numerics;

namespace StardewPBR;

internal enum DresserStyle { Plain, Mahogany, Joja, Junimo, Retro, Wizard }

internal readonly record struct DresserLayout(DresserStyle Style,int Top,int FrontEdge,int SideEdge,
    int FrontFeet,int SideFeet)
{
    internal static DresserLayout? Stock(string id)=>id switch
    {
        "(F)704" or "(F)709" or "(F)714"=>new(DresserStyle.Plain,21,10,27,30,46),
        "(F)719"=>new(DresserStyle.Mahogany,20,12,27,28,45),
        "(F)JojaDresser" or "(F)GrayJojaDresser"=>new(DresserStyle.Joja,21,10,27,30,46),
        "(F)JunimoDresser"=>new(DresserStyle.Junimo,16,15,31,29,45),
        "(F)RetroDresser"=>new(DresserStyle.Retro,17,13,28,26,43),
        "(F)WizardDresser"=>new(DresserStyle.Wizard,24,8,21,29,44),
        _=>null
    };

    internal static int Width(int turn)=>(turn&1)==0?32:16;
    internal static int Height(int turn)=>(turn&1)==0?32:48;

    // A stock dresser has front, left side, and back consecutively in
    // the same atlas row. The fourth view mirrors the side in-game.
    internal static int Offset(int turn)=>turn switch {0=>0,2=>48,_=>32};
    internal const int AtlasWidth=80;
}

internal sealed class DresserArt
{
    readonly uint[][] frames=new uint[3][];
    readonly int[] crest,woodTop;
    readonly HashSet<uint> vineInk=new();
    internal readonly DresserLayout Layout;
    internal readonly int Turn,Width,Height,Toe,Front,Back,Clearance;
    readonly int sideLeft,sideRight;
    bool Side=>(Turn&1)!=0;

    internal DresserArt(DresserLayout layout,int turn,Func<int,int,uint> pixel)
    {
        Layout=layout;Turn=turn;
        Width=DresserLayout.Width(turn);Height=DresserLayout.Height(turn);
        for(int i=0;i<frames.Length;i++)
        {
            int width=DresserLayout.Width(i),height=DresserLayout.Height(i);
            frames[i]=new uint[width*height];
            for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)frames[i][y*width+x]=pixel(DresserLayout.Offset(i)+x,y);
        }

        if(layout.Style==DresserStyle.Junimo)
        {
            // The upper rows contain nothing but vines in each native
            // frame. Their dark outlines belong to leaves as well.
            for(int y=0;y<(Side?25:10);y++)
            for(int x=0;x<Width;x++)
                if(Solid(Pixel(Turn,x,y)))vineInk.Add(Pixel(Turn,x,y));
        }

        int foot=Height-1;
        while(foot>0 && !Enumerable.Range(0,Width).Any(x=>Ink(x,foot)))foot--;
        Toe=Height-1-foot;
        int rail=Side?layout.SideFeet:layout.FrontFeet;
        Clearance=Math.Max(1,Height-rail-Toe);
        Front=Math.Max(0,Height-(Side?layout.SideEdge:layout.FrontEdge)-layout.Top);
        if(layout.Style==DresserStyle.Wizard)Front=Toe;
        crest=new int[Width];woodTop=new int[Width];
        for(int x=0;x<Width;x++)
        {
            int y=0;
            while(y<Height && (!Ink(x,y) || Leaf(x,y)))y++;
            woodTop[x]=y;
            crest[x]=layout.Style==DresserStyle.Wizard && !Side?WizardFront(x):layout.Top;
        }
        int untrimmed=woodTop.Min();
        Back=Math.Max(Toe+3,Height-Layout.Top-untrimmed);
        if(layout.Style==DresserStyle.Junimo)
        {
            // Leaves hide the rear of the wooden top. Use the width of
            // the solid rail in the perpendicular native frame.
            int crossTurn=Side?0:1;
            int railWidth=DresserLayout.Width(crossTurn);
            int railRow=(Side?layout.FrontFeet:layout.SideFeet)-2;
            int left=0,right=railWidth;
            while(left<right && !Solid(Pixel(crossTurn,left,railRow)))left++;
            while(right>left && !Solid(Pixel(crossTurn,right-1,railRow)))right--;
            Back=Math.Max(Back,right-left);
        }
        int yRail=Math.Min(Height-1,rail-2);
        sideLeft=0;sideRight=Width;
        while(sideLeft<sideRight && !Ink(sideLeft,yRail))sideLeft++;
        while(sideRight>sideLeft && !Ink(sideRight-1,yRail))sideRight--;
    }

    static uint Rgb(uint ink)=>ink|0xff000000u;
    internal static bool Solid(uint pixel)=>pixel>>24>=224;
    uint Pixel(int turn,int x,int y)
    {
        int width=DresserLayout.Width(turn);
        if((uint)x>=width || (uint)y>=DresserLayout.Height(turn))return 0;
        return turn==3?frames[1][y*width+width-1-x]:frames[turn][y*width+x];
    }
    bool Ink(int x,int row)=>Solid(Pixel(Turn,x,row));

    internal bool Leaf(int x,int row)
    {
        if(Layout.Style!=DresserStyle.Junimo || row>=(Side?30:15))return false;
        uint c=Pixel(Turn,x,row);
        if(vineInk.Contains(c))return true;
        // The dark branch paint joins the last leaf row to the wood.
        // Continue only where that ink actually sits beneath a vine.
        return row==(Side?25:10) && Solid(c) && (c&255)+(c>>8&255)+(c>>16&255)<170 &&
            vineInk.Contains(Pixel(Turn,x,row-1));
    }

    int WizardFront(int x)
    {
        if(Turn==2)x=Width-1-x;
        // The native back mirrors the four stepped columns. Their first
        // painted roof rows are 13, 12, 6 and 0 in the forward view.
        return x<5?11:x<13?12:x<23?18:24;
    }

    int WizardSide(int d)=>d<4?11:d<8?12:d<13?18:24;

    bool Opening(int x,int row)=>Layout.Style switch
    {
        DresserStyle.Plain=>x is >=5 and <27 && row is (>=14 and <18) or (>=22 and <26),
        DresserStyle.Joja=>x is >=5 and <27 && row is (>=13 and <18) or (>=21 and <26),
        DresserStyle.Mahogany=>x is (>=6 and <13) or (>=19 and <26) && row is >=18 and <25,
        DresserStyle.Junimo=>x is (>=7 and <15) or (>=17 and <26) &&
            row is (>=13 and <=15) or (>=17 and <=20) or (>=22 and <=25),
        DresserStyle.Retro=>x is (>=2 and <9) or (>=10 and <18) && row is (>=15 and <17) or (>=19 and <21) or (>=23 and <25) ||
            x is >=19 and <30 && row is (>=15 and <19) or (>=21 and <25),
        _=>false
    };
    bool Pull(int x,int row)=>Layout.Style switch
    {
        DresserStyle.Plain=>x is >=14 and <18 && row is 16 or 24,
        DresserStyle.Joja=>x is >=14 and <18 && row is 15 or 16 or 23 or 24,
        DresserStyle.Mahogany=>x is (>=7 and <11) or (>=21 and <25) && row is 21 or 22,
        DresserStyle.Junimo=>x is (>=8 and <12) or (>=19 and <23) && row is 14 or 19 or 24,
        DresserStyle.Retro=>x is >=7 and <11 && row==15 || x is (>=3 and <6) or (>=12 and <16) && row==19 ||
            x is >=7 and <12 && row==23 || x is >=21 and <26 && row is 16 or 22,
        _=>false
    };

    internal int DepthLimit=>Layout.Style==DresserStyle.Wizard?Math.Min(Height-1,Side?32:11):Math.Min(Height-1,Back);

    internal bool Body(int x,int d,int z)
    {
        int row=Height-1-d-z;
        bool paint=Ink(x,row),adjacent=Ink(x,row-1);
        // At an outline, a whole cell can only fit if both pixel centers
        // along its projected diagonal belong to the native object.
        if(!paint || !adjacent)return false;
        if(d<Front+5 && (Leaf(x,row) || Leaf(x,row-1)))return false;

        int top=crest[x];
        if(Layout.Style==DresserStyle.Wizard && Side)top=WizardSide(d);
        if(z>=top)return false;
        if(d<Toe)return false;

        if(z<Clearance)
        {
            // Both facing atlas views supply the outline of the feet.
            // Leave the space between the nearest and farthest pairs.
            int length=Math.Min(3,(DepthLimit-Toe-1)/2);
            if(d>=Toe+length && d<DepthLimit-length)return false;
            int footRow=Height-1-Toe-z;
            if(!Ink(x,footRow))return false;
            int feet=Side?Layout.SideFeet:Layout.FrontFeet;
            return footRow>=feet-1;
        }

        // The native side frame exposes the ends of the drawer trim
        // beyond the straight side board, including its upper run.
        if(Side && (x<sideLeft || x>=sideRight))return true;
        if(z<top-2 && d<Front && d>Toe && Layout.Style!=DresserStyle.Wizard)return false;
        if(Turn==0 && d<Front+1 && Opening(x,row) && !Pull(x,row))return false;
        if(Turn==2 && d>=DepthLimit-1 && Opening(Width-1-x,row) && !Pull(Width-1-x,row))return false;
        return true;
    }

    internal uint Sample(Vector3 p,Vector3 n)
    {
        float d=-p.Y;
        int x=Math.Clamp((int)p.X,0,Width-1);
        int y=(int)MathF.Floor(Height-d-p.Z);
        uint current=Pixel(Turn,x,y);
        if(Leaf(x,y))return Rgb(current);
        if(n.Z>=.65f)
        {
            uint top=Pixel(Turn,x,Math.Max(woodTop[x],y));
            return Rgb(Solid(top) && !Leaf(x,y)?top:Pixel(Turn,Width/2,Side?Layout.SideEdge:Layout.FrontEdge));
        }

        int face=Turn;
        float across=x+.5f,along=d;
        if(n.Y<-.6f)
        {
            face=(Turn+2)&3;
            across=Width-p.X;
            along=DepthLimit-d;
        }
        else if(Math.Abs(n.X)>.6f)
        {
            face=(Turn+(n.X>0?3:1))&3;
            float width=DresserLayout.Width(face);
            float span=Math.Clamp(d/Math.Max(1,DepthLimit),0,1);
            across=(n.X>0?span:1-span)*width;
            along=(n.X>0?Width-p.X:p.X)/Width*(DresserLayout.Height(face)-Layout.Top);
        }
        int u=Math.Clamp((int)across,0,DresserLayout.Width(face)-1);
        int row=Math.Clamp((int)MathF.Floor(DresserLayout.Height(face)-along-p.Z),0,DresserLayout.Height(face)-1);
        uint ink=Pixel(face,u,row);
        if(!Solid(ink))ink=Pixel(face,DresserLayout.Width(face)/2,(face&1)==0?Layout.FrontEdge:Layout.SideEdge);
        return Rgb(ink);
    }
}

internal sealed partial class Builder
{
    internal static Structure FitDresser(DresserArt art,byte[] mask)
    {
        var model=new Builder();
        int width=art.Width,height=art.Height,depth=art.DepthLimit;
        var cells=new bool[width*height*depth];
        int At(int x,int d,int z)=>(z*depth+d)*width+x;
        for(int z=0;z<height;z++)
        for(int d=0;d<depth;d++)
        for(int x=0;x<width;x++)cells[At(x,d,z)]=art.Body(x,d,z);

        // Coalesce native silhouette cuts into a few axis-aligned
        // solids. A drawer line or paint texture adds no mesh ridges.
        for(int z=0;z<height;z++)
        for(int d=0;d<depth;d++)
        for(int x=0;x<width;)
        {
            if(!cells[At(x,d,z)]){x++;continue;}
            int right=x+1,back=d+1,top=z+1;
            while(right<width && cells[At(right,d,z)])right++;
            while(back<depth && Row(back,z))back++;
            while(top<height && Layer(top))top++;
            for(int k=z;k<top;k++)
            for(int y=d;y<back;y++)Array.Fill(cells,false,At(x,y,k),right-x);
            model.Box(x,right,d,back,z,top);

            bool Row(int y,int level)
            {
                for(int u=x;u<right;u++)if(!cells[At(u,y,level)])return false;
                return true;
            }
            bool Layer(int level)
            {
                for(int y=d;y<back;y++)if(!Row(y,level))return false;
                return true;
            }
            x=right;
        }

        if(art.Layout.Style==DresserStyle.Junimo)
            model.FurnitureVines(width,height,(x,y)=>y<30 && art.Leaf(x,y),art.Front,depth);
        return model.SkinMeasuredFurniture(width,height,depth,mask);
    }
}
