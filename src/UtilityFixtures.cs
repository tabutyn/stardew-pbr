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
                CornerBody(2.15f,12.85f,0,8.65f,0,2.6f,2.1f,1.3f,3);
                Turn(7.5f,4.5f,6.5f,4.35f,24,(2.05f,.93f),(7.9f,1),
                    (9.75f,.93f),(9.75f,.73f),(7.55f,.62f));
                Box(.1f,2.45f,3.8f,6.2f,5.5f,7.65f);
                Box(12.55f,14.9f,3.8f,6.2f,5.5f,7.65f);
                Turn(7.5f,5.25f,1.03f,1.0f,12,(7.9f,1),(19.85f,1));
                Eaves(4.6f,8.8f,1.15f,(.2f,17.65f),(2.15f,19.25f),(4.55f,17.9f),
                    (6.2f,21.2f),(8.8f,21.2f),(10.45f,17.9f),(12.85f,19.25f),(14.8f,17.65f));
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
                // The bright arch ends at the side pilasters. The
                // colorful raised selector overhangs the lower grille.
                Box(0,16,.6f,10,0,3);
                Box(0,2,.6f,10,3,19);
                Box(14,16,.6f,10,3,19);
                Box(2,14,1.7f,10,3,10.5f);
                Box(3,13,1.25f,2,3,8.8f);
                Box(2,14,3.6f,10,10,18);
                Roof(.6f,10,16,(0,17),(1,19),(2,20.5f),(4,22),(12,22),(14,20.5f),(15,19),(16,17));
                Box(2,14,.2f,4,10.8f,13);
                Box(5,11,0,2,10,13.2f);
                foreach(int x in new[]{2,11})Box(x,x+3,0,2,11.8f,13.9f);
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
                Box(.05f,4.55f,0,9.75f,0,8.9f);
                Box(11.2f,15.95f,0,9.75f,0,8.9f);
                Box(4.55f,11.2f,1.15f,9.8f,3.4f,8.9f);
                Box(6,10,.25f,4.6f,0,3.65f);
                CornerBody(.1f,15.9f,0,9.85f,7.85f,10.55f,1.15f,1.0f,2);
                CornerBody(9.15f,15.3f,2.0f,8.65f,10.1f,17.4f,1.35f,1.2f,2);
                Roof(2.75f,7.75f,15.3f,(1.05f,15.9f),(2.55f,17.35f),(7.3f,17.8f),
                    (11.55f,18.8f),(14.7f,17.25f));
                Box(1.05f,4.1f,3.2f,6.65f,12.9f,15.8f);
                Box(2.35f,2.9f,4.55f,5.15f,11.6f,13.15f);
                Turn(12.55f,6.15f,1.55f,1.45f,12,(16.65f,1),(19.05f,.78f));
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
