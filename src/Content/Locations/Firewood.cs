namespace StardewPBR;

internal sealed partial class Builder
{
    // Follow the six cut ends in the drawing. The short split between
    // the two large billets leaves a notch on either side at the foot.
    void Firewood(bool bound)
    {
        void Billet(float left,float right,float floor,float top,float front,float back,float heel,float crown)
        {
            float inset=Math.Min(heel,crown);
            Extrude(front,back,0,0,
                new[]{(left,top-crown),(left+inset,top),(right-inset,top),(right,top-crown)},
                underside:new[]{(left,floor+heel),(left+inset,floor),(right-inset,floor),(right,floor+heel)});
        }
        Billet(1,6.25f,0,6,0,7.5f,1.25f,1.25f);
        Billet(9.75f,15,0,6,0,7.5f,1.25f,1.25f);
        Billet(6.25f,9.75f,0,5,0,7,1,1);
        // The upper split pieces lean into the centre billet.
        Extrude(.25f,5.25f,6,0,new[]{(2f,9.5f),(3,10.75f),(5,10.75f)},
            underside:new[]{(2f,7f),(3,6),(5,6)});
        Extrude(.25f,5.25f,6,0,new[]{(11f,10.75f),(13,10.75f),(14,9.5f)},
            underside:new[]{(11f,6f),(13,6),(14,7)});
        Billet(5,11,5,12,0,7,1.25f,1.25f);
        if(!bound)return;
        // Each of the two bright bands crosses the high center,
        // follows the shoulders and returns down both sides.
        foreach(float d in new[]{1,3})
        {
            Eaves(d,d+1,.375f,(1,5.25f),(2,10),(3,11.125f),(5,11.125f),
                (6.25f,12.375f),(9.75f,12.375f),(11,11.125f),(13,11.125f),(14,10),(15,5.25f));
            Box(.875f,1.25f,d,d+1,1.25f,5.25f);
            Box(14.75f,15.125f,d,d+1,1.25f,5.25f);
        }
    }
}
