using System.Numerics;

namespace StardewPBR;

internal enum FixtureKind
{
    Fabric, Box, Globe, Ornate, Lantern, Tripod, Cup, Stump, Table,
    Mushroom, Spindle, Cage, Bulb, Candle, Fan, Flush, Pendant, Branch, Letter, Window
}

internal readonly record struct FixtureLayout(FixtureKind Kind,int Height,int ShadeTop,int ShadeBottom,int BulbRow,
    int Depth,bool Wall=false,bool AlwaysLit=false)
{
    // The row boundaries follow the native rims, cage openings and joins.
    // Heights are measured in the original 16-pixel-wide fixture frames.
    internal static FixtureLayout? Stock(string id)=>id switch
    {
        "(F)1443"=>new(FixtureKind.Fabric,48,13,27,23,11),
        "(F)1445"=>new(FixtureKind.Box,48,9,41,21,12),
        "(F)1447"=>new(FixtureKind.Globe,48,12,25,18,12),
        "(F)1449" or "(F)1758"=>new(FixtureKind.Ornate,48,12,28,20,12),
        "(F)1751"=>new(FixtureKind.Lantern,48,13,33,22,12),
        "(F)1614" or "(F)1616" or "(F)1673" or "(F)1678" or "(F)1682" or "(F)1749" or "(F)TriangleWindow"
            =>new(FixtureKind.Window,32,0,32,0,3,Wall:true),
        "(F)2331"=>new(FixtureKind.Tripod,32,2,12,5,11,AlwaysLit:true),
        "(F)2397"=>new(FixtureKind.Cup,32,2,16,5,11,AlwaysLit:true),
        "(F)2398"=>new(FixtureKind.Stump,32,1,11,4,13,AlwaysLit:true),
        "(F)2734"=>new(FixtureKind.Bulb,32,11,18,14,6,Wall:true),
        "(F)2736"=>new(FixtureKind.Candle,32,11,17,14,5,Wall:true),
        "(F)2738"=>new(FixtureKind.Fan,32,10,20,15,7,Wall:true),
        "(F)2740"=>new(FixtureKind.Flush,32,11,21,16,4,Wall:true),
        "(F)2748"=>new(FixtureKind.Pendant,32,14,21,17,6,Wall:true),
        "(F)2750"=>new(FixtureKind.Branch,32,12,20,16,7,Wall:true),
        "(F)2812"=>new(FixtureKind.Pendant,32,6,13,9,6,Wall:true),
        "(F)JLight"=>new(FixtureKind.Letter,32,12,24,16,4,Wall:true),
        "(F)OakLampEndTable" or "(F)WalnutLampEndTable" or "(F)BirchLampEndTable" or "(F)MahoganyLampEndTable"
            =>new(FixtureKind.Table,32,2,11,9,12),
        "(F)JojaLamp"=>new(FixtureKind.Ornate,48,7,23,15,12),
        "(F)JunimoLamp"=>new(FixtureKind.Mushroom,48,2,14,12,13),
        "(F)RetroLamp"=>new(FixtureKind.Spindle,48,13,22,18,12),
        "(F)WizardLamp"=>new(FixtureKind.Cage,48,5,24,15,10),
        _=>null
    };
    internal bool Paired=>Kind is not (FixtureKind.Cup or FixtureKind.Tripod or FixtureKind.Stump or FixtureKind.Window);
}

internal readonly record struct FixtureEmitter(Vector3 Position,Vector3 Tint,float Reach,bool NightOnly=false);

internal sealed class FixtureArt
{
    internal const int Width=16;
    readonly uint[] paint;
    readonly bool[]? glass;
    readonly (int Left,int Right)[] rows;
    readonly int last;
    internal readonly FixtureLayout Layout;
    internal int Height=>Layout.Height;
    internal int Toe=>Height-last-1;
    internal readonly bool Lit;
    internal FixtureArt(FixtureLayout layout,Func<int,int,uint> read,bool lit,Func<int,int,bool>? windowGlass=null)
    {
        Layout=layout;Lit=lit;
        paint=new uint[Width*Height];
        if(windowGlass!=null)glass=new bool[paint.Length];
        rows=new (int,int)[Height];
        for(int y=0;y<Height;y++)
        {
            int left=Width,right=0;
            for(int x=0;x<Width;x++)
            {
                uint rgba=read(x,y);
                int i=y*Width+x;
                paint[i]=rgba;
                if(glass!=null)glass[i]=windowGlass!(x,y);
                if(Opaque(rgba)){left=Math.Min(left,x);right=x+1;last=y;}
            }
            rows[y]=(left,right);
        }
    }

    internal static bool Opaque(uint ink)=>ink>>24>=224;
    internal uint Ink(int x,int y)=>(uint)x<Width && (uint)y<Height?paint[y*Width+x]:0;
    internal bool Painted(int x,int y)=>Opaque(Ink(x,y));

    internal static bool WindowPane(uint day,uint night)
    {
        // Vanilla changes the transmitted sky color across the pane.
        // Differences in the trim and curtain are much smaller.
        static int Light(uint color)=>(int)(2*(color&255)+3*(color>>8&255)+(color>>16&255))/6;
        return Opaque(day) && Opaque(night) && Light(day)-Light(night)>=96;
    }

    internal bool Pane(int x,int y)=>glass!=null && (uint)x<Width && (uint)y<Height && glass[y*Width+x];
    internal (int Left,int Right) Row(int y)=>(uint)y<Height?rows[y]:(Width,0);

    bool Diffuser(int x,int row)
    {
        if(row<Layout.ShadeTop || row>=Layout.ShadeBottom)return false;
        var (l,r)=rows[row];
        return Layout.Kind switch
        {
            FixtureKind.Box=>x>l && x<r-1 && row is not (9 or 10 or 18 or 19 or 25 or 26 or 32 or 33 or 39 or 40),
            FixtureKind.Lantern=>x is >=4 and <12 && row is >=17 and <30,
            FixtureKind.Cage=>x is >3 and <13 && (x&1)==1 && row is >=13 and <18,
            FixtureKind.Tripod or FixtureKind.Cup or FixtureKind.Stump=>false,
            FixtureKind.Branch=>row<19,
            FixtureKind.Flush or FixtureKind.Letter=>Painted(x-1,row) && Painted(x+1,row) &&
                Painted(x,row-1) && Painted(x,row+1),
            FixtureKind.Ornate=>row<Layout.ShadeBottom-1,
            _=>true
        };
    }

    bool Flat(int row)=>Layout.Kind is FixtureKind.Box or FixtureKind.Lantern or FixtureKind.Cage or FixtureKind.Letter ||
        Layout.Kind==FixtureKind.Table && row>=Layout.ShadeBottom ||
        Layout.Kind==FixtureKind.Globe && row>=39 ||
        Layout.Kind==FixtureKind.Flush;

    internal int Body(int x,int d,int z)
    {
        int row=Height-1-d-z;
        if(z<0 || !Painted(x,row) || !Painted(x,row-1))return 0;
        if(Layout.Kind==FixtureKind.Window)
        {
            // The glass is recessed out of the room. The sill and the
            // frame come forward of it while the rear seats at the wall.
            if(Pane(x,row) && Pane(x,row-1))return d==Layout.Depth-1?2:0;
            return d>0 || row>=last-2?1:0;
        }
        var (l,r)=rows[row];
        float across=(x+.5f-(l+r)*.5f)/Math.Max(1,(r-l)*.5f);
        float radius=Math.Clamp((r-l)*.39f,1,(Layout.Depth-.125f)*.5f);
        float center=Layout.Depth*.5f;
        if(Layout.Wall)
        {
            // The backplate or cord seats against the wall. The glass
            // and the flame crowns extend out into the room.
            center=Diffuser(x,row)?Layout.Depth*.38f:Layout.Depth-1.1f;
            if(!Diffuser(x,row))radius=1.15f;
        }
        else if(Layout.Kind==FixtureKind.Tripod && row>=23)
        {
            // The painted outer feet sit further back than the central
            // post. Each arm slopes into its footprint from the stem.
            bool middle=x is >=6 and <=10;
            float foot=middle?Toe+.5f:Height-27-.5f;
            float t=Math.Clamp((row-22)/5f,0,1);
            center+=(foot-center)*t;
            radius=middle?1.35f:2;
        }
        else if(SeatedBase(row))
        {
            // The rows around the foot are the top of a shallow plinth.
            // Recover their depth by laying them back from the actual toe.
            return z<=1?1:0;
        }
        else if(z==0)
        {
            center=Toe+.85f;
            radius=1.1f;
        }
        if(Math.Abs(d+.5f-center)>Math.Max(.51f,radius*(Flat(row)?1:MathF.Sqrt(Math.Max(.15f,1-across*across)))))
            return 0;
        if(Layout.Kind==FixtureKind.Table && row>=27 && d>=Toe+3 && d<Layout.Depth-3)return 0;
        return Diffuser(x,row) && Diffuser(x,row-1)?2:1;
    }

    bool SeatedBase(int row)=>Layout.Kind switch
    {
        FixtureKind.Fabric or FixtureKind.Ornate or FixtureKind.Mushroom or FixtureKind.Spindle=>row>=43,
        FixtureKind.Cup or FixtureKind.Stump=>row>=27,
        _=>false
    };

    internal FixtureEmitter[] Sources(bool? active=null)
    {
        if(!(active??Lit) || Layout.Kind==FixtureKind.Window)return Array.Empty<FixtureEmitter>();
        int row=Layout.BulbRow;
        float depth=Layout.Wall?Layout.Depth*.36f:Layout.Depth*.5f;
        float reach=Layout.Wall?64:Layout.Kind==FixtureKind.Table?71:76;
        Vector3 tint=Layout.Kind==FixtureKind.Globe?new(1,.89f,.76f):
            Layout.Kind==FixtureKind.Letter?new(.58f,.81f,1):new(1,.73f,.42f);
        FixtureEmitter Source(float x,int y)
        {
            float inset=depth;
            if(!Layout.AlwaysLit)
            {
                // Locate the painted luminous surface from the room side.
                // The lamp starts inside that volume, clear of its frame.
                int column=(int)MathF.Floor(x);
                for(int d=0;d<Layout.Depth;d++)
                {
                    int z=Height-1-y-d;
                    if(Body(column,d,z)!=2)continue;
                    inset=d+.25f;
                    break;
                }
            }
            return new(new(x,-inset,Height-y-.5f-inset),tint,reach);
        }
        if(Layout.Kind==FixtureKind.Branch)return new[]{Source(2.5f,row-1),Source(8.5f,row),Source(13.5f,row-1)};
        var (l,r)=Row(row);
        float x=Layout.Kind switch
        {
            FixtureKind.Letter=>10.5f,
            FixtureKind.Cage=>7.5f,
            _=>(l+r)*.5f
        };
        var light=Source(x,row);
        if(Layout.AlwaysLit)
        {
            // The flame sits above the painted torch cup. Use the same
            // crown profile as the caster to leave the forward ray clear.
            float z=light.Position.Z;
            int column=(int)MathF.Floor(light.Position.X);
            for(int d=0;d<=depth;d++)
            for(int h=Math.Max(0,(int)MathF.Floor(z));h<Height;h++)
                if(Body(column,d,h)==1)z=h+1.5f;
            light=light with {Position=light.Position with {Z=z}};
        }
        return new[]{light};
    }

    internal uint Sample(Vector3 p,Vector3 normal)
    {
        int row=(int)MathF.Floor(Height+p.Y-p.Z);
        int x=Math.Clamp((int)MathF.Floor(p.X),0,Width-1);
        uint ink=Ink(x,row);
        if(normal.Y>.45f && Opaque(ink))return ink;
        var (l,r)=Row(row);
        if(r>l)
        {
            int side=normal.X<-.12f?l+1:r-2;
            uint finish=Ink(Math.Clamp(side,l,r-1),row);
            if(Opaque(finish))return finish;
        }
        return Ink(8,Math.Clamp(last-9,0,Height-1))|0xff000000u;
    }
}

internal sealed partial class Builder
{
    internal static Structure FitFixture(FixtureArt art,byte[] paint)
    {
        var model=new Builder();
        int depth=art.Layout.Depth;
        model.FurnitureVolume(FixtureArt.Width,art.Height,depth,(x,d,z)=>art.Body(x,d,z)==1,exterior:true);
        int translucent=model.faces.Count;
        model.FurnitureVolume(FixtureArt.Width,art.Height,depth,(x,d,z)=>art.Body(x,d,z)==2,exterior:true);
        model.transparentFaces=new HashSet<int>(Enumerable.Range(translucent,model.faces.Count-translucent));
        return model.SkinMeasuredFurniture(FixtureArt.Width,art.Height,depth,paint);
    }
}
