using System.Numerics;

namespace StardewPBR;

internal enum HearthShell { Masonry, Boiler, Maw, Adobe, Burrow, Mantel, BentFlue }

internal readonly record struct HearthLayout(HearthShell Shell,int FlueEnd,int MantelEnd,
    int MouthTop,int JambTop,int Left,int Right,int Sill)
{
    internal bool BrickArch {get;init;}=false;
    // The opening is drawn in the front of the masonry. Dark pixels
    // inside it depict the back of the hearth rather than a flat door.
    internal static HearthLayout? Stock(string id)=>id switch
    {
        "(F)1792"=>new HearthLayout(HearthShell.Masonry,28,35,40,51,6,26,74){BrickArch=true},
        "(F)1794" or "(F)1796"=>new(HearthShell.Masonry,28,35,40,51,6,26,74),
        "(F)1798"=>new(HearthShell.Boiler,43,54,55,61,8,25,74),
        "(F)1800"=>new(HearthShell.Maw,0,39,49,58,7,26,73),
        "(F)1866"=>new(HearthShell.Masonry,15,27,31,39,6,26,74),
        "(F)DesertFireplace"=>new(HearthShell.Adobe,42,50,51,55,7,25,72),
        "(F)JojaFireplace"=>new(HearthShell.Masonry,36,48,50,55,6,26,74),
        "(F)JunimoFireplace"=>new(HearthShell.Burrow,0,46,46,57,7,25,73),
        "(F)RetroFireplace"=>new(HearthShell.Mantel,0,49,51,55,7,25,72),
        "(F)WizardFireplace"=>new(HearthShell.BentFlue,43,50,51,58,7,26,72),
        _=>null
    };
}

internal sealed class HearthArt
{
    internal const int Width=32,Height=80,Depth=16;
    readonly uint[] ink=new uint[Width*Height];
    readonly (int Left,int Right)[] outline=new (int,int)[Height];
    internal readonly HearthLayout Layout;
    internal readonly bool Lit,CandleHandle;

    internal HearthArt(HearthLayout layout,Func<int,int,uint> read,bool lit)
    {
        Layout=layout;Lit=lit;
        for(int y=0;y<Height;y++)
        {
            int left=Width,right=0;
            for(int x=0;x<Width;x++)
            {
                uint pixel=read(x,y);
                ink[y*Width+x]=pixel;
                if(!SolidInk(pixel))continue;
                left=Math.Min(left,x);
                right=x+1;
            }
            outline[y]=(left,right);
        }
        CandleHandle=Layout.Shell==HearthShell.Mantel && SolidInk(Ink(11,36)) &&
            Ink(10,34)==Ink(11,36) && Ink(10,35)==Ink(11,36) && Ink(12,37)==Ink(11,36);
    }

    internal static bool SolidInk(uint color)=>color>>24>=224;
    internal static bool FlameFrame(int x,int y)=>y==1985 && x is >=240 and <=336 && (x-240)%12==0;
    uint Ink(int x,int y)=>(uint)x<Width && (uint)y<Height?ink[y*Width+x]:0;

    internal bool Mouth(int x,int y)
    {
        if(y<Layout.MouthTop || y>=Layout.Sill)return false;
        var (l,r)=(Layout.Left,Layout.Right);
        if(y<Layout.JambTop)
        {
            float t=(y-Layout.MouthTop+.5f)/(Layout.JambTop-Layout.MouthTop);
            float half=(r-l)*.5f;
            float recess=half*(1-MathF.Sqrt(t*(2-t)));
            l+=(int)MathF.Round(recess);
            r-=(int)MathF.Round(recess);
        }
        if(y>=Layout.Sill-3 && Layout.Shell is HearthShell.Boiler or HearthShell.Maw or HearthShell.Burrow)
        {
            l+=y-Layout.Sill+4;
            r-=y-Layout.Sill+4;
        }
        return x>=l && x<r;
    }

    bool ShellInk(int x,int row)=>SolidInk(Ink(x,row)) &&
        !(CandleHandle && x is >=10 and <=12 && row==x+25);

    internal bool Body(int x,int d,int z)
    {
        int row=Height-1-d-z;
        if(!ShellInk(x,row) || !ShellInk(x,row-1))return false;
        var (left,right)=outline[row];
        float side=(x+.5f-(left+right)*.5f)/Math.Max(1,(right-left)*.5f);
        float depth=d+.5f;
        // On the stock brick mantel the wings begin at row 28, but
        // the center flue continues to row 35. Cut the shelf in world
        // height so the front cannot step out a course at every depth.
        const int flueDepth=7;
        if(Layout.Shell==HearthShell.Masonry && Layout.FlueEnd==28 && z>=Height-flueDepth-Layout.MantelEnd-1)
            return d>=flueDepth && x>=Layout.Left && x<Layout.Right;
        if(row<Layout.FlueEnd)
        {
            if(Layout.Shell==HearthShell.Masonry)return depth>=flueDepth;
            // Each pipe cross-section follows the painted lateral run.
            // The stove and Wizard bends move across X along that run.
            float radius=Math.Clamp((right-left)*.42f,1,5.75f);
            return Math.Abs(depth-10.5f)<=radius*MathF.Sqrt(Math.Max(.1f,1-side*side));
        }

        if(Mouth(x,row) && Mouth(x,row-1))
        {
            // A solid back and a level firebed sit inside the opening.
            if(d>=Depth-3 || z<=3)return true;
            // The native Monster teeth hang from the upper jaw. Their
            // lighter tips stand in front of the nearly black recess.
            uint color=Ink(x,row);
            int red=(int)(color&255),green=(int)((color>>8)&255),blue=(int)((color>>16)&255);
            return Layout.Shell==HearthShell.Maw && row is >=52 and <=55 &&
                red+green+blue>=112 && depth<3.5f;
        }
        if(row>=Layout.Sill)return true;
        if(Layout.Shell is HearthShell.Boiler or HearthShell.Maw or HearthShell.Adobe or HearthShell.Burrow)
        {
            float lip=3*(1-MathF.Sqrt(Math.Max(0,1-side*side)));
            return depth>=lip;
        }

        // The ledge projects in front of the chimney and narrow jambs.
        return row<=Layout.MantelEnd || depth>=1;
    }

    internal IEnumerable<FixtureEmitter> Sources(bool? active=null)
    {
        if(!(active??Lit))yield break;
        // The two 12x11 flames begin at (7,56) and (13,56). Keep their
        // projected midpoint at (16,61.5), just inside the open throat so
        // the firebed does not hide the light from the floor at the lip.
        yield return new(new(16,-2.5f,16),new(1,.62f,.25f),88);
    }

    internal uint Sample(Vector3 local,Vector3 normal)
    {
        int row=Math.Clamp((int)MathF.Floor(Height+local.Y-local.Z),0,Height-1);
        int x=Math.Clamp((int)MathF.Floor(local.X),0,Width-1);
        uint color=Ink(x,row);
        if(normal.Y>.45f && SolidInk(color))return color;
        var (l,r)=outline[row];
        if(r<=l)return 0;
        // Continue the brick, clay or metal from the end of this course.
        // The recessed coals and firebox paint stay on the inside.
        int side=normal.X<0?l+2:r-3;
        return Ink(Math.Clamp(side,l,r-1),row);
    }
}

internal sealed partial class Builder
{
    internal static Structure FitHearth(HearthArt art,byte[] paint)
    {
        var builder=new Builder();
        if(art.Layout.BrickArch)builder.BrickHearth();
        else builder.FurnitureVolume(HearthArt.Width,HearthArt.Height,HearthArt.Depth,art.Body,exterior:true);
        if(art.CandleHandle)builder.HearthHandle();
        return builder.SkinMeasuredFurniture(HearthArt.Width,HearthArt.Height,HearthArt.Depth,paint);
    }

    void BrickHearth()
    {
        // The arch is cut in a vertical plane. The same arc reaches all
        // the way to the back of the firebox, independent of camera depth.
        // A full-height straight flue starts at the top of the ledge.
        // Leave just the projecting lip in front of the masonry.
        Box(6,26,1.5f,16,44,73);
        Box(0,32,0,16,37,44);
        Box(0,32,2,16,0,4);
        Box(0,6,1,16,4,37);
        Box(26,32,1,16,4,37);
        Box(6,26,13,16,4,37);
        HearthArch(1,13,26,10,37,1.8f);
    }

    // Both freestanding and built-in hearths have a real opening all
    // the way through the lintel. Keep the raised edge in front of it.
    void HearthArch(float face,float back,float spring,float rise,float top,float lip)
    {
        var arc=Enumerable.Range(0,25).Select(i=>{
            float angle=MathF.PI*i/24;
            return (X:16-10*MathF.Cos(angle),Z:spring+rise*MathF.Sin(angle));
        }).ToArray();
        Extrude(face,back,0,0,arc.Select(p=>(p.X,top)).ToArray(),underside:arc);
        Eaves(face-.9f,face+.15f,lip,arc.Select(p=>(p.X,p.Z+lip)).ToArray());
    }

    void RoomChimney(bool brick)
    {
        // The outer shoulders start in rows 31, 29 and 28. Only the
        // inner twenty pixels of flue continue up to the top of the tile.
        Box(0,32,2,16,0,1);
        Box(0,6,4,16,1,33);
        Box(26,32,4,16,1,33);
        Box(6,26,14,16,1,33);
        HearthArch(4,14,23,8,33,brick?1.5f:2);
        Box(0,32,2.75f,15,33,33.75f);
        Box(2,30,3,16,33.75f,35);
        Box(3,29,4,16,35,36);
        Box(6,26,7,16,36,64);
        Box(6,26,6.5f,7,61,64);

        // Split wood sits behind the grate. Only the brick drawing
        // carries the iron poker leaning against the left jamb.
        Roof(9,13,1,(8,2),(10,4),(15,3.5f),(18,5),(22,4),(24,2));
        foreach(float x in new[]{9f,14,19,22})Box(x,x+1,8,9,1,4);
        Box(9,23,8,9,2,3);
        if(!brick)return;
        Box(3,6,2,3.5f,1,4);
        Box(4,5,2.25f,3,4,19);
        Box(3.75f,5.5f,2,3.25f,18.5f,20.5f);
    }

    void HearthHandle()
    {
        // The three diagonal handle pixels meet the mantel underneath.
        // The strip stays in the candle's plane as the camera rotates.
        Box(10,11,4.75f,5.25f,40.1f,41);
        var a=P(10,4.75f,40.25f);var b=P(13,4.75f,37.25f);
        var c=P(13,5.25f,37.25f);var d=P(10,5.25f,40.25f);
        var down=-Vector3.UnitZ*.5f;
        Quad(a,b,c,d,Vector3.UnitZ);
        Quad(a,b,b+down,a+down,Vector3.UnitY);
        Quad(c,d,d+down,c+down,-Vector3.UnitY);
        Quad(d,a,a+down,d+down,-Vector3.UnitX);
        Quad(b,c,c+down,b+down,Vector3.UnitX);
        Quad(d+down,c+down,b+down,a+down,-Vector3.UnitZ);
    }
}
