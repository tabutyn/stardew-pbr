using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    static bool AuthoredUtility(Design shape)=>UtilityShell(shape).Width>0;

    static (int Width,int Depth) UtilityShell(Design shape)=>shape switch {
        Design.Workbench or Design.MiniJukebox or Design.SewingStation=>(16,10),
        Design.HeavyTapper=>(15,9), Design.SolarCollector=>(16,12), Design.PanelHeater=>(16,8),
        _=>default
    };

    void UtilityGeometry(Design shape)
    {
        switch(shape)
        {
            case Design.Workbench:
                // The bench edge is at row 23. Five visible rows of
                // worktop lead to the vertical tool board at row 14.
                Box(0,5,0,9.6f,0,8);
                Box(11,16,0,9.6f,0,8);
                Box(5,11,.3f,9,2.65f,8);
                Box(0,16,0,10,7,10);
                Box(0,16,7.5f,10,10,17);
                Box(0,2,5,8,10,17);
                Box(14,16,5,8,10,17);
                Box(2,14,5,8,16,17);
                // Short shelf and the two hanging tools below it.
                Box(2,14,5.6f,8,10,11.25f);
                Box(4,6,6.5f,7.6f,11,16);
                Box(8,13,6.8f,7.6f,11.25f,15.65f);
                DisplayRod(P(10.9f,3.45f,10.35f),P(14.65f,.45f,10.35f),.49f,.44f);
                DisplayRod(P(9.35f,1.65f,10.8f),P(12.35f,4.3f,10.8f),1.24f,1.07f);
                break;
            case Design.HeavyTapper:
                // 15 x 24 after cropping. The two lateral lugs only
                // appear at rows 13..15, below a narrow winding stem.
                Turn(7.5f,3.65f,5.5f,3.65f,32,(0,.95f),(2,.96f),(4,1),
                    (7.9f,1),(7.9f,.72f),(5.8f,.65f));
                Box(0,2.6f,3,4.6f,5,6.4f);
                Box(12.4f,15,3,4.6f,5,6.4f);
                Turn(7.5f,4.15f,1.5f,1.1f,16,(5.7f,1),(17,1));
                Eaves(3.75f,5.6f,3.1f,(.15f,16.5f),(2.3f,17.85f),(4,17.25f),
                    (5.6f,18.4f),(9.4f,18.4f),(11,17.25f),(12.7f,17.85f),(14.85f,16.5f));
                break;
            case Design.SolarCollector:
                foreach(float x in new[]{1f,12.25f})
                {
                    Box(x-.75f,x+3.5f,0,3.65f,0,4.6f);
                    Box(x,x+2.75f,8.6f,11.65f,0,14.0f);
                }
                Box(2.25f,13.75f,8.35f,11.0f,4.7f,6.25f);
                Box(.1f,15.9f,.15f,2.95f,2.45f,3.85f);
                CollectorPlate();
                break;
            case Design.MiniJukebox:
                // Only the first five rows of the arch turn over the crown.
                // Keep the dial, selector and grille on the same upright
                // fascia, with a deeper back below the shoulder.
                foreach(int x in new[]{0,14})Box(x,x+2,0,5,0,2);
                Roof(0,5,1,(0,23.75f),(1,25.25f),(2,26),(4,27),
                    (12,27),(14,26),(15,25.25f),(16,23.75f));
                break;
            case Design.PanelHeater:
                Box(.15f,3.6f,0,7.75f,0,4.7f);
                Box(12.35f,15.85f,0,7.75f,0,4.7f);
                Box(3.6f,12.35f,.22f,7.2f,.65f,1.55f);
                Box(.25f,15.75f,.65f,6.65f,1.55f,5.25f);
                Box(.25f,15.75f,3.75f,6.1f,16.15f,17.65f);
                foreach(float x in new[]{1.3f,3.95f,6.6f,9.3f,11.95f,14.65f})
                    Turn(x,4.25f,.98f,3.15f,12,(3.9f,.89f),(5.2f,1),(16.8f,1),(18.05f,.84f));
                break;
            case Design.SewingStation:
                // The last four rows split into two feet and the treadle.
                // The apron runs right up to the nine-pixel work surface.
                foreach(int side in new[]{0,11})
                {
                    Box(side,side+5,0,6,0,1.55f);
                    Box(side+1,side+4,.25f,6,1,5);
                }
                Box(6,10,0,4,0,4);
                Box(0,16,0,8.5f,3,9);
                Box(0,16,0,10,8,9);
                // The arm has a real opening. Its needle and the raised
                // wheel sit directly over the painted columns, 2 and 12.
                Box(9,15,3,7,9,16);
                Turn(14.35f,5.5f,1.65f,1.6f,12,(9,1),(15.3f,1),(15.8f,.7f));
                Roof(3.15f,6,14.5f,(1,16.5f),(3,18),(6,16),(9,17.25f),(14,17));
                Box(1,4,3.4f,5.8f,12.2f,16.5f);
                Box(0,1.25f,7.5f,10,9,10);
                Turn(2.45f,4.5f,.52f,.5f,10,(9,.65f),(12.5f,1));
                Turn(12,5,2.95f,1.35f,20,(14,1),(16.8f,1),(17.65f,.87f));
                break;
        }
    }

    void CollectorPlate()
    {
        const float front=1.6f,back=10.6f,low=3.85f,high=15.75f;
        int first=faces.Count;
        Box(.05f,15.95f,front,back,low-.98f,low);
        Vector3 Tilt(Vector3 p)=>p with {Z=p.Z+(high-low)*(-p.Y-front)/(back-front)};
        for(int i=first;i<faces.Count;i++)
        {
            var (a,b,c,normal)=faces[i];
            faces[i]=(Tilt(a),Tilt(b),Tilt(c),normal);
        }
    }
}
