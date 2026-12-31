using System.Numerics;

namespace StardewPBR;

internal enum UpholsteryStyle { Rolled, Leather, Flared, Wood, Vines, Square }

internal readonly record struct UpholsteryLayout(UpholsteryStyle Style,int Width,int Crest,int Seat,int Arm)
{
    internal static UpholsteryLayout? Stock(string id)=>id switch
    {
        "(F)288" or "(F)294" or "(F)300" or "(F)306" or "(F)312"=>new(UpholsteryStyle.Rolled,32,18,9,13),
        "(F)416" or "(F)424" or "(F)432" or "(F)440" or "(F)520"=>new(UpholsteryStyle.Rolled,48,18,9,13),
        "(F)512" or "(F)MoldyCouch"=>new(UpholsteryStyle.Leather,48,16,9,13),
        "(F)2720"=>new(UpholsteryStyle.Leather,64,16,9,13),
        "(F)JojaCouch"=>new(UpholsteryStyle.Leather,64,16,9,13),
        "(F)528"=>new(UpholsteryStyle.Flared,48,18,8,13),
        "(F)536"=>new(UpholsteryStyle.Wood,48,20,8,14),
        "(F)JunimoCouch"=>new(UpholsteryStyle.Vines,48,17,8,14),
        "(F)RetroCouch"=>new(UpholsteryStyle.Square,48,20,10,15),
        _=>null
    };
    internal int FrameWidth(int turn)=>(turn&1)==0?Width:32;
    internal int FrameHeight(int turn)=>(turn&1)==0?32:Width;
    internal int Offset(int turn)=>turn==0?0:turn==2?Width+32:Width;
    internal int AtlasWidth=>Width*2+32;
}

internal sealed class UpholsteryArt
{
    readonly uint[][] frames=new uint[3][];
    readonly HashSet<uint> leaves=new();
    readonly int backLine,backAt,armWidth,seatBack;
    readonly int[] highOutline;
    internal readonly UpholsteryLayout Layout;
    internal readonly int Turn,Width,Height,Toe,Clearance,Depth;

    bool Side=>(Turn&1)!=0;
    internal UpholsteryArt(UpholsteryLayout layout,int turn,Func<int,int,uint> atlas)
    {
        Layout=layout;Turn=turn;
        Width=layout.FrameWidth(turn);Height=layout.FrameHeight(turn);
        for(int i=0;i<3;i++)
        {
            int w=layout.FrameWidth(i),h=layout.FrameHeight(i);
            frames[i]=new uint[w*h];
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
                frames[i][y*w+x]=atlas(layout.Offset(i)+x,y);
        }
        if(layout.Style==UpholsteryStyle.Vines)
            for(int y=0;y<(Side?11:turn==2?10:8);y++)
            for(int x=0;x<Width;x++)
                if(Solid(Pixel(turn,x,y)))leaves.Add(Pixel(turn,x,y));

        int last=Height-1;
        while(last>0 && !Enumerable.Range(0,Width).Any(x=>Painted(x,last)))last--;
        Toe=Height-1-last;
        int yToe=last;
        // The two painted feet merge at the true underside of the apron.
        // Only their strokes may touch the floor below that row.
        while(yToe>0 && !Enumerable.Range(Width/3,Width/3).Any(x=>Painted(x,yToe)))yToe--;
        Clearance=Math.Max(1,last-yToe);

        highOutline=new int[Width];
        for(int x=0;x<Width;x++)
        {
            int y=0;
            while(y<Height && !Painted(x,y))y++;
            highOutline[x]=y;
        }
        int first=Side?highOutline.Min():Enumerable.Range(Width/3,Width/3).Min(x=>highOutline[x]);
        backAt=Math.Clamp(Height-layout.Crest-first,Toe+2,Height-3);
        Depth=Math.Clamp(Side?Math.Max(backAt,Height-12):Math.Max(backAt,15),Toe+5,Height-1);
        if(layout.Style==UpholsteryStyle.Vines && Side)Depth=Math.Max(Depth,Height-8);

        backLine=layout.Style switch
        {
            UpholsteryStyle.Wood=>9,UpholsteryStyle.Square=>11,UpholsteryStyle.Vines=>10,
            UpholsteryStyle.Rolled when layout.Width==32=>10,_=>12
        };
        armWidth=layout.Style switch {UpholsteryStyle.Wood=>5,UpholsteryStyle.Square=>9,
            UpholsteryStyle.Flared=>8,_=>9};
        // This is the first continuous painted seat surface between
        // the arms. The horizontal seat ends at the same Z in every pose.
        int seatRow=layout.Style switch
        {
            UpholsteryStyle.Rolled when Side && layout.Width==32=>14,
            UpholsteryStyle.Rolled when Side=>15,
            UpholsteryStyle.Leather when Side=>19,
            UpholsteryStyle.Flared when Side=>20,
            UpholsteryStyle.Wood or UpholsteryStyle.Vines=>16,
            UpholsteryStyle.Square=>Side?12:14,
            _=>17
        };
        seatBack=Height-layout.Seat-seatRow;
    }

    internal static bool Solid(uint pixel)=>pixel>>24>=224;
    internal bool Painted(int x,int row)=>Solid(Pixel(Turn,x,row));
    uint Pixel(int turn,int x,int row)
    {
        int w=Layout.FrameWidth(turn);
        if((uint)x>=w || (uint)row>=Layout.FrameHeight(turn))return 0;
        return turn==3?frames[1][row*w+w-x-1]:frames[turn][row*w+x];
    }
    internal uint Ink(int x,int row)=>Pixel(Turn,x,row);
    internal bool Leaf(int x,int row)
    {
        if(Layout.Style!=UpholsteryStyle.Vines || row>=Height-Clearance-2)return false;
        return leaves.Contains(Ink(x,row));
    }

    internal bool Body(int x,int d,int z)
    {
        int row=Height-1-d-z;
        if(!Painted(x,row) || !Painted(x,row-1) || d<Toe)return false;
        if(z<Clearance)
        {
            int size=Math.Min(Layout.Style==UpholsteryStyle.Wood?4:3,(Depth-Toe-1)/2);
            return (d<Toe+size || d>=Depth-size) && Painted(x,Height-1-Toe-z);
        }

        // The front half of a cushion has a level sitting surface. The
        // arms and back are distinct solids above that plane.
        if(z<Layout.Seat)return true;
        int u=Turn==3?Width-x-1:x;
        int inset=Math.Min(x,Width-x-1);
        bool arm=Side?d<Toe+5 || d>=Depth-5:inset<armWidth;
        if(arm && z<Layout.Arm && (Layout.Style!=UpholsteryStyle.Wood || z>=Layout.Arm-2))return true;

        int aboveSeat=z-Layout.Seat;
        int tuck=(int)MathF.Round(Math.Clamp(aboveSeat/(float)(Layout.Crest-Layout.Seat),0,1)*BackRun);
        bool back=Side?u<backLine || (u<backLine+5 && d>=backAt-2):
            Turn==0?d>=seatBack+tuck-1:d>=backAt-4 && d<backAt+1;
        if(!back)return false;
        int crest=Layout.Crest;
        if(!Side)
        {
            crest=Math.Min(crest,Height-backAt-highOutline[x]);
            if(crest<=Layout.Seat && Layout.Style==UpholsteryStyle.Vines)crest=Layout.Crest-2;
        }
        return z<crest;
    }

    int BackRun=>Math.Max(0,backAt-seatBack-2);

    // The physical cushion is built from whole-texel slices. Interpolate
    // the lighting normal over the same rise and run, before applying
    // fabric relief. Keep the seat, arms and rolled piping independent.
    internal Vector3 CushionNormal(int x,int row,Vector3 face)
    {
        if(Turn!=0 || BackRun==0 || x<armWidth || x>=Width-armWidth ||
            Layout.Style is UpholsteryStyle.Wood or UpholsteryStyle.Vines ||
            (face!=Vector3.UnitY && face!=Vector3.UnitZ))return face;
        int aboveSeat=Height-Layout.Seat-seatBack-row;
        int rise=Layout.Crest-Layout.Seat;
        if(aboveSeat<=0 || aboveSeat>rise+BackRun-1 || row<=highOutline[x]+1)return face;
        return Vector3.Normalize(new Vector3(0,rise,BackRun));
    }

    internal bool RoundedCrest=>!Side && Layout.Style is UpholsteryStyle.Rolled or UpholsteryStyle.Leather or UpholsteryStyle.Flared;
    internal int CrestDepth=>backAt;

    internal int CrestAt(int x)=>Math.Min(Layout.Crest,Height-backAt-highOutline[x]);

    internal uint Sample(Vector3 p,Vector3 n)
    {
        int x=Math.Clamp((int)p.X,0,Width-1);
        float d=-p.Y;
        int row=(int)MathF.Floor(Height-d-p.Z);
        uint ink=Pixel(Turn,x,row);
        if(Leaf(x,row) && n.Y>-.6f)return ink;
        if(n.Z>.6f || n.Y>.6f)
        {
            if(Solid(ink))return ink;
        }

        int face=Turn;
        float across=p.X,along=d;
        if(n.Y<-.6f)
        {
            face=(Turn+2)&3;
            across=Width-p.X;along=Depth-d;
        }
        else if(Math.Abs(n.X)>.55f)
        {
            face=(Turn+(n.X>0?3:1))&3;
            float span=Math.Clamp(d/Depth,0,1);
            across=(n.X>0?span:1-span)*Layout.FrameWidth(face);
            along=(n.X>0?Width-p.X:p.X)/Width*(Layout.FrameHeight(face)-Layout.Seat-6);
        }
        int u=Math.Clamp((int)across,0,Layout.FrameWidth(face)-1);
        int v=(int)MathF.Floor(Layout.FrameHeight(face)-along-p.Z);
        ink=Pixel(face,u,v);
        if(!Solid(ink))
        {
            int y=Layout.FrameHeight(face)-8;
            ink=Pixel(face,Math.Clamp(u,10,Layout.FrameWidth(face)-11),y);
        }
        return Solid(ink)?ink:Pixel(Turn,Width/2,Height-Clearance-Toe-2);
    }
}

internal sealed partial class Builder
{
    internal static Structure? FitUpholstery(UpholsteryArt art,byte[] mask)
    {
        var model=new Builder();
        bool Beveled(int x)=>art.RoundedCrest && art.CrestAt(x)>=art.Layout.Arm+2;
        model.FurnitureVolume(art.Width,art.Height,art.Depth,(x,d,z)=>
        {
            int row=art.Height-1-d-z;
            bool bevel=Beveled(x) && d>=art.CrestDepth-3 && d<art.CrestDepth && z>=art.CrestAt(x)-1;
            return !bevel && art.Body(x,d,z) && (d>=5 || !art.Leaf(x,row) && !art.Leaf(x,row-1));
        },exterior:true);
        if(art.RoundedCrest)model.RollCrest(art,Beveled);
        if(art.Layout.Style==UpholsteryStyle.Vines)
            model.FurnitureVines(art.Width,art.Height,art.Leaf,art.Toe,art.Depth);
        return model.faces.Count==0?null:model.SkinMeasuredFurniture(art.Width,art.Height,art.Depth,mask);
    }

    void RollCrest(UpholsteryArt art,Func<int,bool> rounded)
    {
        int left=0,right=art.Width;
        while(left<right && !rounded(left))left++;
        while(right>left && !rounded(right-1))right--;
        if(right-left<2)return;
        // The broad outline comes from the measured crown. Bevel the
        // two edges through the thickness shown by the top piping.
        var profile=new List<(float X,float Z)>();
        profile.Add((left,art.CrestAt(left)));
        for(int x=left;x<right;x++)profile.Add((x+.5f,art.CrestAt(x)));
        profile.Add((right,art.CrestAt(right-1)));
        var section=profile.ToArray();
        var floor=section.Select(p=>(p.X,p.Z-1.25f)).ToArray();
        var lip=section.Select(p=>(p.X,p.Z-.7f)).ToArray();
        float edge=art.CrestDepth;
        Extrude(edge-3,edge-2,0,0,lip,underside:floor,rearRise:_=>.7f);
        Extrude(edge-2,edge-.5f,0,0,section,underside:floor);
        Extrude(edge-.5f,edge,0,0,section,underside:floor,rearRise:_=>-.3f);
    }
}
