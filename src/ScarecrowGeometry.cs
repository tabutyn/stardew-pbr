using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool IsScarecrow(Design shape)=>shape==Design.FarmScarecrow || ScarecrowShell(shape).Width>0;

    static (int Width,int Depth) ScarecrowShell(Design shape)=>shape switch {
        Design.TopHatScarecrow or Design.CritterScarecrow=> (16,9),
        Design.DeluxeScarecrow=> (16,10), Design.WitchScarecrow=> (15,10),
        Design.AlienScarecrow=> (14,9), Design.SnowScarecrow=> (16,12),
        Design.HoodedScarecrow=> (12,8), Design.MaskScarecrow=> (16,8), _=>default
    };

    void ScarecrowGeometry(Design shape)
    {
        switch(shape)
        {
            case Design.TopHatScarecrow:
                Box(6.8f,9.2f,0,2.9f,0,17.3f);
                CornerBody(3.55f,12.45f,1.65f,7.15f,8.6f,16.6f,1.15f,1.2f,2);
                Eaves(.5f,5.9f,5.4f,(2.15f,10.0f),(5.5f,13.7f),(7.35f,11.35f));
                Eaves(.5f,5.9f,5.4f,(8.65f,11.35f),(10.5f,13.7f),(13.85f,10.0f));
                Sleeve(3.7f,14.3f,1.1f,11.65f,4.15f,2.1f);
                Sleeve(12.3f,14.3f,14.9f,11.65f,4.15f,2.1f);
                Turn(8,4.25f,5.1f,3.5f,20,(15.75f,.82f),(18.5f,1),(21,.88f));
                TopHat(8,4.6f,21,6.65f,4.15f,6.4f);
                break;
            case Design.WitchScarecrow:
                Box(6.2f,8.8f,0,2.9f,0,17.6f);
                Turn(7.5f,4.85f,7.5f,4.4f,20,(6.9f,.97f),(8.55f,1),(12.7f,.84f),(16.9f,.54f));
                Eaves(1.05f,6.4f,3.1f,(.7f,7.8f),(2.75f,9.3f),(4.85f,8.3f));
                Eaves(1.05f,6.4f,3.0f,(5.6f,8.2f),(7.5f,9.3f),(9.6f,8.2f));
                Eaves(1.05f,6.4f,3.1f,(10.15f,8.3f),(12.25f,9.3f),(14.3f,7.8f));
                Turn(7.5f,4.6f,5.4f,3.4f,20,(15.15f,.78f),(18.35f,1),(21.05f,.85f));
                Sleeve(3.45f,14.6f,1.45f,8.25f,5.15f,2.35f);
                Sleeve(11.55f,14.6f,13.55f,8.25f,5.15f,2.35f);
                Turn(7.5f,4.8f,7.35f,4.5f,24,(19.95f,.93f),(21.35f,1),(22.25f,.76f));
                HatCrown(7.5f,5.15f,22.1f,5.5f,3.55f,6.55f,3.45f);
                break;
            case Design.AlienScarecrow:
                // Rows 0..10 are the head, 11..24 the suit and feet.
                // Keep the hands wide only at the ends of the sleeves.
                Box(5,9,0,2,0,13);
                Turn(7,4,4,2,20,(5.5f,.73f),(6,1),(11,1),(11.6f,.8f),(12,.68f));
                Box(4,10,2,6,11,15);
                // The two suit shoulders turn in by one pixel under
                // the helmet. Keep the stepped collar behind the sleeves.
                Box(2,12,3,5,10,11);
                Box(3,11,3,5,11,12);
                Box(3,11,2,4,6,8);
                Sleeve(3.3f,11.25f,1.65f,9.45f,3,1.75f);
                Sleeve(10.7f,11.25f,12.35f,9.45f,3,1.75f);
                foreach(int wrist in new[]{0,11})Box(wrist,wrist+3,2,3,9,10);
                foreach(int hand in new[]{1,11})Box(hand,hand+2,2,3,8,10);
                foreach(int leg in new[]{4,8})
                {
                    Box(leg,leg+2,1,4,4,9);
                    Box(leg-.75f,leg+2.75f,.5f,2,3.8f,4);
                }
                Turn(7,4.5f,6,3,24,(14.5f,.47f),(15.9f,.69f),(17.55f,1),(20,1),
                    (21.6f,.87f),(22.6f,.66f),(23.3f,.32f));
                break;
            case Design.SnowScarecrow:
                // The hat brim spans x2..13, the face x3..12. The
                // snowball below the scarf alone spans the full tile.
                Box(7,9,0,3,0,14);
                Box(5,11,3,6,11,14);
                Box(6,10,4,6,18,20);
                Box(6,10,0,3,1,9);
                Turn(8,5,8,3.25f,24,(4.55f,.43f),(5.65f,.75f),(8,1),(9,1),(11,.82f),(12,.56f));
                Turn(8,5,5,2,24,(13,.68f),(14,.8f),(15.65f,1),(17,1),(18.6f,.95f));
                Turn(8,4,5.1f,1.7f,24,(13,.88f),(14.2f,.96f));
                Box(11,13,2,3.5f,8.4f,14);
                Turn(8,4.75f,6,2,24,(19.6f,1),(21,1),(22,.9f));
                Turn(8,5,3,1.9f,20,(20,1),(24,1),(24.5f,.78f));
                break;
            case Design.HoodedScarecrow:
                Box(4.0f,8.0f,0,3.1f,0,17.15f);
                CornerBody(1.75f,10.25f,.8f,7.45f,8.25f,14.95f,1.5f,1.25f,2);
                Sleeve(3.25f,15.1f,1.05f,11.0f,3.65f,1.7f);
                Sleeve(8.75f,15.1f,10.95f,11.0f,3.65f,1.7f);
                Turn(6,4.45f,5.9f,3.55f,20,(14.25f,.79f),(17.4f,1),(21.1f,.9f),(23.2f,.58f));
                Roof(3.15f,6.5f,20.5f,(1.25f,21.65f),(2.15f,24.25f),(4.55f,23.15f));
                Roof(3.15f,6.5f,20.5f,(7.45f,23.15f),(9.85f,24.25f),(10.75f,21.65f));
                break;
            case Design.CritterScarecrow:
                Box(6.35f,9.65f,0,2.8f,0,14.75f);
                Turn(8,4.35f,6.05f,4.0f,20,(4.75f,.65f),(7.6f,1),(13.75f,.79f));
                Sleeve(3.45f,12.05f,1.0f,9.0f,4.25f,2.0f);
                Sleeve(12.55f,12.05f,15.0f,9.0f,4.25f,2.0f);
                Box(3.45f,6.15f,.75f,5.25f,3.7f,7.3f);
                Box(9.85f,12.55f,.75f,5.25f,3.7f,7.3f);
                Turn(8,4.35f,5.7f,4.05f,20,(12.1f,.72f),(14.5f,1),(18.15f,.87f),(19.05f,.66f));
                Turn(4.0f,5.05f,2.45f,2.0f,16,(16.05f,.77f),(18.4f,1),(20.95f,.73f));
                Turn(12.0f,5.05f,2.45f,2.0f,16,(16.05f,.77f),(18.4f,1),(20.95f,.73f));
                Turn(8,1.2f,2.4f,1.1f,12,(12.95f,.70f),(14.65f,1),(15.75f,.78f));
                break;
            case Design.MaskScarecrow:
                Box(6.15f,9.85f,0,3.15f,0,23.15f);
                CornerBody(.05f,15.95f,.5f,7.7f,6.2f,19.1f,1.6f,1.25f,3,.91f);
                Roof(.55f,7.55f,16.9f,(.15f,18.9f),(2.45f,21.6f),(5.75f,23.1f),(10.25f,23.1f),
                    (13.55f,21.6f),(15.85f,18.9f));
                Box(6.85f,9.15f,.05f,2.4f,13.2f,19.3f);
                Roof(2.65f,6.8f,21.0f,(1.55f,24.65f),(3.75f,25.8f),(5.8f,22.9f));
                Roof(2.65f,6.8f,21.0f,(10.2f,22.9f),(12.25f,25.8f),(14.45f,24.65f));
                break;
            case Design.DeluxeScarecrow:
                Box(6.0f,10.0f,0,3.4f,0,21.75f);
                Turn(8,5.0f,6.15f,4.55f,20,(4.75f,.85f),(7.55f,1),(12.45f,.78f),(16.1f,.9f));
                Sleeve(3.9f,15.75f,1.55f,8.4f,3.75f,3.1f);
                Sleeve(12.1f,15.75f,14.45f,8.4f,3.75f,3.1f);
                Eaves(.85f,7.15f,4.05f,(1.4f,9.35f),(4.55f,12.05f),(7.35f,10.3f));
                Eaves(.85f,7.15f,4.05f,(8.65f,10.3f),(11.45f,12.05f),(14.6f,9.35f));
                Turn(8,4.85f,5.65f,4,20,(14.9f,.78f),(17.45f,1),(20.45f,.88f));
                Turn(8,5.15f,7.95f,4.75f,24,(19.9f,.9f),(21.7f,1),(22.6f,.76f));
                HatCrown(8,5.4f,22.05f,5.75f,3.7f,5.45f,-1.25f);
                Roof(4.55f,6.75f,22.0f,(.15f,26.15f),(1.3f,27.4f),(3.65f,24.75f));
                break;
        }
    }

    void TopHat(float x,float depth,float z,float radius,float run,float rise)
    {
        Turn(x,depth,radius,run,24,(z-.35f,.88f),(z+.7f,1),(z+1.15f,.84f));
        Turn(x,depth+.2f,radius*.75f,run*.85f,20,(z+.65f,.9f),(z+rise,1),(z+rise+.55f,.86f));
    }

    void HatCrown(float x,float depth,float bottom,float radius,float run,float rise,float lean)
    {
        int first=faces.Count;
        Turn(x,depth,radius,run,20,(bottom,1),(bottom+rise*.35f,.77f),
            (bottom+rise*.69f,.54f),(bottom+rise,.2f));
        Vector3 Bend(Vector3 p)
        {
            float t=(p.Z-bottom)/rise;
            return p with {X=p.X+lean*t*t};
        }
        for(int i=first;i<faces.Count;i++)
        {
            var (a,b,c,normal)=faces[i];
            faces[i]=(Bend(a),Bend(b),Bend(c),normal);
        }
    }

    void Sleeve(float shoulder,float high,float wrist,float low,float depth,float size)
    {
        int first=faces.Count;
        Box(wrist-size*.5f,wrist+size*.5f,depth-size*.68f,depth+size*.68f,low,high);
        Vector3 Slant(Vector3 p)=>p with {X=p.X+(shoulder-wrist)*(p.Z-low)/(high-low)};
        for(int i=first;i<faces.Count;i++)
        {
            var (a,b,c,normal)=faces[i];
            faces[i]=(Slant(a),Slant(b),Slant(c),normal);
        }
    }
}
