namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool OrnateChairModel(Design design)=>design is >=Design.FurnitureDarkThrone and <=Design.FurnitureWizardChair;

    static readonly (float Depth,float Drop)[] throneCrest={(0,3),(.18f,1),(.34f,0),(.66f,0),(.82f,1),(1,3)};
    static readonly (float Depth,float Drop)[] crystalCrest={(0,1),(.18f,0),(.32f,2),(.5f,1),(.68f,2),(.82f,0),(1,1)};
    static readonly (float Depth,float Drop)[] wizardCrest={(0,7),(.1f,4),(.2f,2.5f),(.33f,1),(.44f,0),(.56f,0),(.67f,1),(.8f,2.5f),(.9f,4),(1,7)};

    static Structure? FitOrnateChair(Design design,int turn,Structure template,byte[] mask)
    {
        bool side=(turn&1)!=0,back=turn==2;
        int w=template.Width,h=template.Height,d=template.RearDepth;
        var rows=design switch
        {
            Design.FurnitureDarkThrone=>new PaddedChair(new(16,15,22),new(25,25,24),31,9,5.75f),
            Design.FurnitureKingChair=>new PaddedChair(new(17,16,23),new(27,27,26),31,8.5f,3.75f),
            Design.FurnitureCrystalChair=>new PaddedChair(new(16,12,22),new(24,25,24),29,7.875f,4.5f),
            _=>new PaddedChair(new(16,16,22),new(26,26,25),30,8.875f,4.375f)
        };
        int trim=rows.Floor+1-h;
        int first=rows.Cushion.At(turn)-trim,last=rows.Apron.At(turn)-trim;
        if(w is <14 or >16 || d!=16 || trim is <0 or >8 || first<5 || last>=h-1)return null;
        var model=new Builder();
        int SideX(int x)=>turn==3?w-1-x:x;
        int armTop=design==Design.FurnitureDarkThrone?11:12;
        int upright=side?PaddedUpright(w,armTop-trim+2,turn,mask):0;
        int spine=design==Design.FurnitureDarkThrone?4:upright;
        float rear=model.SeatDeck(w,h,d,mask,first,last,rows.Underside,rows.Seat,
            firstColumns:x=>!side || SideX(x)>=spine);
        model.TracedChairFeet(w,h,mask,last+1,back?8:Math.Max(5,rear),rows.Underside);

        if(side)
        {
            var crown=design switch
            {
                Design.FurnitureWizardChair=>wizardCrest,
                Design.FurnitureCrystalChair=>crystalCrest,
                Design.FurnitureDarkThrone=>throneCrest,
                _=>squareSeatCrest
            };
            model.FixedChairPanel(w,h,d,mask,Math.Min(first+5,last-4),.625f,9.5f,
                x=>SideX(x)<spine,crown);
            if(spine<upright)
                model.FixedChairPanel(w,h,d,mask,10-trim,3.5f,3.5f,
                    x=>SideX(x)>=spine && SideX(x)<upright);
            float joint=turn==3?w-upright-1.25f:upright-1.25f;
            model.Box(joint,joint+2.5f,2.5f,Math.Clamp(rear,3.5f,7),rows.Underside,rows.Seat);
            if(design!=Design.FurnitureCrystalChair)
                model.OrnateSideArms(w,h,d,mask,trim,turn,spine,design,rows.Seat);
        }
        else
        {
            int start=first+trim;
            float panel=back?1.25f:MathF.Max(3,rows.Floor-start-rows.Seat);
            if(design is Design.FurnitureWizardChair or Design.FurnitureCrystalChair or Design.FurnitureKingChair ||
                design==Design.FurnitureDarkThrone && !back)
                model.CutChairBack(w,h,mask,back?last-1:first,panel,1.75f);
            else model.FixedChairPanel(w,h,d,mask,back?last-1:first,panel,2.75f);
            model.Box(2,w-2,back?2.125f:3,back?8:Math.Max(4,panel+.625f),rows.Underside,rows.Seat);
            if(back && design==Design.FurnitureWizardChair)
                model.Box(1,w-1,.25f,1,4.875f,5.75f);
            if(design!=Design.FurnitureCrystalChair)
                model.OrnateFaceArms(w,h,d,mask,trim,back,design,rows.Seat);
        }
        return model.SkinMeasuredFurniture(w,h,d,mask);
    }

    void OrnateSideArms(int w,int h,int d,byte[] mask,int trim,int turn,int upright,Design design,float seat)
    {
        int high=design==Design.FurnitureDarkThrone?11:12;
        int low=high+8;
        // The near and far crossbars are eight projected texels apart on
        // both thrones. Keep real space between the rails and their posts.
        var bars=new byte[mask.Length];
        for(int y=high;y<=low+3;y++)
        for(int x=0;x<w;x++)
            if((turn==3?w-1-x:x)>=upright)
                bars[(y-trim)*w+x]=mask[(y-trim)*w+x];
        SeatDeck(w,h,d,bars,high-trim,high+3-trim,seat+.625f,seat+2.5f);
        SeatDeck(w,h,d,bars,low-trim,low+3-trim,seat+.625f,seat+2.5f);
        int front=turn==3?2:w-4;
        Box(front,front+2,.75f,2.25f,seat-.25f,10.25f);
    }

    void OrnateFaceArms(int w,int h,int d,byte[] mask,int trim,bool back,Design design,float seat)
    {
        int first=design==Design.FurnitureDarkThrone?13:design==Design.FurnitureKingChair?15:14;
        if(back)first+=1;
        foreach(int edge in new[]{0,w-3})
        {
            var arm=new byte[mask.Length];
            for(int y=first;y<=22;y++)
            for(int x=edge;x<edge+3;x++)arm[(y-trim)*w+x]=mask[(y-trim)*w+x];
            SeatDeck(w,h,d,arm,first-trim,22-trim,seat-.75f,seat+3);
        }
    }
}
