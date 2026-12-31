using System.Numerics;

namespace StardewPBR;

internal static class MineLobbyArt
{
    const string Atlas="maps/mines/mine";
    internal const byte Rock=1,Void=2,Floor=3;

    internal static bool WallTile(int index)=>index is >=7 and <=15 or >=23 and <=31 or >=39 and <=47 or >=55 and <=63 or
        65 or 66 or >=68 and <=79 or 81 or 82 or >=84 and <=95 or
        97 or 98 or >=100 and <=111 or 113 or 114 or >=116 and <=127 or
        >=132 and <=134 or >=141 and <=143 or 148 or >=156 and <=159 or 164 or 174 or 175 or
        180 or >=189 and <=191 or 196 or 197 or >=205 and <=207 or >=213 and <=216 or
        >=220 and <=223 or 230 or 231 or 232 or 236;

    internal static bool MixedWall(Design design)=>design is Design.MapMineElevator or Design.MapMineHoist or Design.MapMineBoarded;

    internal static bool VoidInk(int red,int green,int blue)=>red==5 && green==3 && blue==4;

    internal const float WallTop=44;
    internal static float Rise(int rows,float slope)=>Math.Clamp(rows*slope,0,WallTop);

    internal static bool Sheet(string asset)=>asset.Replace((char)92,'/').Equals(Atlas,StringComparison.OrdinalIgnoreCase);
    internal static bool Model(Design design)=>design is Design.MapMineElevator or Design.MapMineHoist or Design.MapMineBoarded or
        Design.MapMineCart or Design.MapMineHatch or Design.MapMineSupply or Design.MapMineCrate or Design.MapMineCoal;

    internal static bool Tile(Design design,int x,int y,int index)=>design switch
    {
        Design.MapMineElevator=>(x,y,index) is (1,0,48) or (0,1,64) or (1,1,96) or (1,2,112),
        Design.MapMineHoist=>HoistTile(x,y,index),
        Design.MapMineBoarded=>x is 0 or 1 && (uint)y<3 && index==130+16*y+x,
        Design.MapMineCart=>(x,y,index) is (0,0,179) or (1,0,208) or (0,1,195) or (1,1,224),
        _=>x==0 && y==0 && (design,index) is (Design.MapMineHatch,173) or (Design.MapMineSupply,239) or
            (Design.MapMineCrate,238) or (Design.MapMineCoal,237)
    };

    static bool HoistTile(int x,int y,int index)
    {
        if((uint)x>=4 || (uint)y>=4)return false;
        if((x,y,index) is (1,2,50) or (3,1,51))return true;
        return index==4+16*y+(x==0?0:x==3?2:1);
    }

    // The shaft and elevator atlases include stone behind the wood. Keep
    // the adjacent wall pixels with the cave and take only the rails and trim.
    internal static bool Ink(Design design,int u,int v,int red,int green,int blue)
    {
        int index=u/16+16*(v/16),x=u%16,y=v%16;
        if(design==Design.MapMineElevator)
            return index switch
            {
                48=>y>=9 || x is >=4 and <13 && y is >=3 and <10,
                64=>x is >=6 and <13 && y is >=6 and <14,
                _=>true
            };
        if(design==Design.MapMineBoarded)
        {
            bool rail=index%16==2?x is >=1 and <7:x is >=10 and <15;
            return index is 130 or 131?y>=7 && (rail || y<13):
                rail || y is >=3 and <7 || y is >=9 and <12 && index is 146 or 147;
        }
        // The entire cutout is painted on transparent pixels. The open
        // bore and lower rungs are part of this sprite too.
        if(design==Design.MapMineHatch)return index==173;
        if(design!=Design.MapMineHoist)return true;
        if(index==51)return true;
        if(index<=6)return y>=10 || y>=6 && x is >=4 and <11 && green-blue<9;
        if(index<=22)return y<4 || x is >=4 and <12;
        if(index<=50)return y is >=3 and <10 || x is >=4 and <12;
        return x is >=4 and <12 || x is >=3 and <13 && red-green is 14 or 20 && green-blue<9;
    }

    // Native rails are laid into the floor atlas. Their ballast is level
    // with the surrounding dirt, including each bend and the cart bay.
    internal static bool Rail(int index)=>index is >=209 and <=212 or >=225 and <=228;
}

internal sealed partial class Builder
{
    void MapMineElevator()
    {
        Box(18,31,9,18,1,33);
        Box(16,19,6,12,0,36);
        Box(29,32,6,12,0,36);
        Box(16,32,6,12,33,39);
        Box(16,32,1,13,0,3);
        Box(16,32,5,13,3,6);
        Box(6,13,8,12,12,20);
        Turn(24,8,3.3f,3.7f,14,(38,.66f),(41,1),(44,.66f),(45,.32f));
    }

    void MapMineHoist()
    {
        foreach(float x in new[]{6f,22f,38f,54f})
            Box(x-3,x+3,8,15,0,52);
        Box(1,63,7,16,48,54);
        Box(1,63,6,13,29,34);
        Box(45,48,9,13,36,50);
        Turn(46.5f,9,3,2.5f,12,(34,.65f),(36,1),(40,.66f));
    }

    void MapMineBoarded()
    {
        Box(1,6,4,11,0,38);
        Box(26,31,4,11,0,38);
        Box(1,31,4,11,35,41);
        Roof(5,10,20,(4,22),(10,24),(22,25),(28,24));
        Roof(5,10,9,(4,14),(10,14),(22,13),(28,12));
    }

    void MapMineCart()
    {
        Box(4,28,3,15,5,8);
        Box(3,6,3,15,7,17);
        Box(26,29,3,15,7,17);
        Box(4,28,2,5,7,17);
        Box(4,28,13,16,7,17);
        Box(2,30,1,4,16,18);
        Box(2,30,14,17,16,18);
        foreach(float x in new[]{8f,24f})
        foreach(float d in new[]{3f,14f})
        {
            var center=P(x,d,3.8f);
            var axle=new Vector3(0,-2,0);
            for(int i=0;i<12;i++)
            {
                Vector3 Rim(int j)
                {
                    float angle=j*MathF.Tau/12;
                    return new(3.8f*MathF.Cos(angle),0,3.8f*MathF.Sin(angle));
                }
                var a=Rim(i);var b=Rim(i+1);
                Tri(center,center+a,center+b,-axle);
                Tri(center+axle,center+b+axle,center+a+axle,axle);
                Quad(center+a,center+b,center+b+axle,center+a+axle,a+b);
            }
        }
    }

    void MapMineHatch()
    {
        var center=MineShaftMouth.Center;
        var bottom=Vector3.UnitZ*MineShaftMouth.Bottom;
        for(int i=0;i<MineShaftMouth.Sides;i++)
        {
            var a=MineShaftMouth.Bore(i);
            var b=MineShaftMouth.Bore(i+1);
            var lowA=a with {Z=bottom.Z};
            var lowB=b with {Z=bottom.Z};
            Quad(MineShaftMouth.Lip(i),MineShaftMouth.Lip(i+1),b,a,Vector3.UnitZ);
            Quad(a,b,lowB,lowA,center-(a+b)*.5f);
            Tri(center+bottom,lowA,lowB,Vector3.UnitZ);
        }
        // Native 173: uprights at columns 2..4 and 11..13, exposed
        // crossbars at rows 3 and 8. Project their fronts through those
        // rows while keeping the rails inside the same circular cut.
        Box(3,4.75f,10.75f,12,-24,2);
        Box(11.25f,13,10.75f,12,-24,2);
        foreach(int z in new[]{0,-5,-10,-15,-20,-23})
            Box(2.75f,13.25f,11.2f,12.65f,z-.85f,z+.4f);
    }

    void MapMineSupply()=>Turn(8,7,7,6,16,(0,.72f),(3,.94f),(7,1),(11,.94f),(13,.80f));

    void MapMineCrate()
    {
        Box(1,4,3,12,0,9);
        Box(12,15,3,12,0,9);
        Box(0,16,2,13,8,13);
    }

    void MapMineCoal()=>Turn(8,7,6.5f,5.5f,12,(0,.73f),(4,.94f),(9,1),(13,.82f),(15,.56f));
}
