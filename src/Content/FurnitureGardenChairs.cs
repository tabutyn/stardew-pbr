using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool GardenChairModel(Design design)=>design is >=Design.FurnitureTropicalChair and <=Design.FurnitureJunimoChair;

    static Structure? FitGardenChair(Sprite sprite,Structure template,byte[] mask,Cutout art)
    {
        int w=template.Width,h=template.Height,d=template.RearDepth;
        int turn=sprite.Turn;
        bool stump=sprite.Design==Design.FurnitureStumpSeat;
        bool junimo=sprite.Design==Design.FurnitureJunimoChair;
        bool side=(turn&1)!=0,back=turn==2;
        int floor=junimo?30:31;
        int trim=floor+1-h;
        if(w is <15 or >16 || d!=16 || trim is <0 or >3)return null;

        SeatRows cushionRows=stump?new(17,16,17):junimo?new(18,16,22):new(18,15,22);
        int cushion=cushionRows.At(turn)-trim;
        int apron=(stump?24:junimo?(back?23:25):27)-trim;
        var wood=new byte[mask.Length];
        var shoots=new byte[mask.Length];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            if(mask[y*w+x]==0)continue;
            uint ink=art.Pixel(sprite.X+x,sprite.Y+y);
            int r=(byte)ink,g=(byte)(ink>>8),b=(byte)(ink>>16);
            bool green=g>r && g>b;
            int raw=y+trim;
            int across=turn==3?w-1-x:x;
            bool branch=stump?y<cushion || green:
                junimo?green || side && raw is >=12 and <=14 && across>=8:
                green && y<cushion;
            if(branch)shoots[y*w+x]=1;
            else wood[y*w+x]=1;
        }
        if(!shoots.Contains((byte)1))return null;

        var model=new Builder();
        if(stump)
        {
            // Follow the measured ellipse of the exposed cut and the
            // lower bark separately. The cut plane stays level.
            float rim=model.SeatDeck(w,h,d,wood,cushion,apron,5.5f,8.5f);
            model.SeatDeck(w,h,d,wood,apron+1,h-3,.75f,5.5f,inset:3,fixedBase:true);
            model.Box(3,w-3,2.25f,Math.Max(3,rim-.5f),0,5.75f);
            var roots=new byte[mask.Length];
            for(int y=apron+1;y<h-3;y++)
            for(int x=0;x<w;x++)
                if(x<3 || x>=w-3)roots[y*w+x]=wood[y*w+x];
            model.GardenShoots(w,h,roots,turn,stump,junimo,3);
            model.TracedChairFeet(w,h,wood,h-3,Math.Max(4,rim),2);
            model.GardenShoots(w,h,shoots,turn,stump,junimo,Math.Max(4,rim));
        }
        else
        {
            int SideX(int x)=>turn==3?w-1-x:x;
            int upright=side?PaddedUpright(w,cushion,turn,wood):0;
            float seat=junimo?8.25f:7.875f;
            float underside=junimo?4.25f:3.5f;
            float rim=model.SeatDeck(w,h,d,mask,cushion,apron,underside,seat,
                firstColumns:x=>!side || SideX(x)>=upright,inset:junimo?1:0);
            model.TracedChairFeet(w,h,wood,apron+1,back?7:Math.Max(4,rim),underside);
            float panel=back?1.25f:5.5f;
            if(side)
            {
                model.FixedChairPanel(w,h,d,wood,Math.Min(cushion+8,apron-1),.75f,9,
                    x=>SideX(x)<upright,junimo?squareSeatCrest:throneCrest);
                float joint=turn==3?w-upright-1:upright-1;
                model.Box(joint,joint+2,2,4.25f,underside,seat);
            }
            else
            {
                model.CutChairBack(w,h,wood,back?apron:cushion,panel,2);
                model.Box(2,w-2,junimo && back?3.125f:2.25f,back?7:6.75f,underside,seat);
            }
            model.GardenShoots(w,h,shoots,turn,stump,junimo,Math.Max(4,rim));
        }
        return model.SkinMeasuredFurniture(w,h,d,mask);
    }

    void GardenShoots(int w,int h,byte[] mask,int turn,bool stump,bool junimo,float rim)
    {
        for(int x=0;x<w;x++)
        {
            // Place the left, central and right growth at their own
            // depths around the rim, without making a full leaf curtain.
            int across=turn==3?w-1-x:x;
            float ring=turn==2?1.625f:Math.Max(3,rim-1);
            float near=ring+(across<w/3?-.75f:across>=w*2/3?1:.25f);
            if(junimo)
            {
                float center=2*(across+.5f)/w-1;
                near=.875f+Math.Min(2,rim*.35f)*(1-center*center);
            }
            for(int y=0;y<h;)
            {
                while(y<h && mask[y*w+x]==0)y++;
                int first=y;
                while(y<h && mask[y*w+x]!=0)y++;
                if(y==first)break;
                float front=Math.Clamp(near,0,Math.Max(0,h-y-.25f));
                float width=Math.Min(stump?1.625f:1.25f,(y-first)*.65f);
                float back=front+width;
                float upper=h-first-front,lower=h-y-front;
                var a=P(x,front,upper);var b=P(x+1,front,upper);
                var c=P(x+1,back,upper-width);var e=P(x,back,c.Z);
                var f=P(x,front,lower);var g=P(x+1,front,lower);
                var j=P(x+1,back,Math.Max(0,lower-width));var k=P(x,back,j.Z);
                Quad(a,b,c,e,Vector3.UnitZ);
                Quad(f,k,j,g,-Vector3.UnitZ);
                Quad(f,g,b,a,Vector3.UnitY);
                Quad(k,e,c,j,-Vector3.UnitY);
                Quad(f,a,e,k,-Vector3.UnitX);
                Quad(g,j,c,b,Vector3.UnitX);
            }
        }
    }
}
