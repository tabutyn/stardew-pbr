using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    static bool AuthoredFireFixture(Design design)=>FireFixtureShell(design).Width>0;

    static (int Width,int Depth) FireFixtureShell(Design design)=>design switch {
        Design.TripodBrazier=>(16,10),
        Design.StoneFireBowl or Design.GoldFireBowl or Design.CarvedFireBowl or
        Design.SkullFireBowl or Design.MarbleFireBowl=>(14,11),
        Design.StumpFireBowl=>(14,12), Design.BarrelFireBowl or Design.Campfire or Design.CookoutFire or Design.Bonfire=>(16,12),
        Design.TimberLantern or Design.IronLantern=>(10,9),
        _=>default
    };

    void FireFixture(Design design)
    {
        switch(design)
        {
            case Design.StoneFireBowl:
                CornerBody(.1f,13.9f,0,10.8f,0,2.5f,1.8f,1.3f,2);
                Turn(7,5.1f,4.45f,3.35f,16,(2,1),(3.35f,.86f),(7.5f,.48f),(11.3f,.6f));
                FireBowl(7,5.55f,7,5.05f,10.8f,14.6f);
                break;
            case Design.GoldFireBowl:
                CornerBody(0,14,0,6,0,1.7f,4.6f,3,8);
                Turn(7,3.35f,3.85f,2.4f,24,(1.7f,1),(3.7f,.78f),(11.5f,.78f));
                int bowl=faces.Count;
                Turn(7,5.45f,7,4.85f,32,(9.2f,.45f),(10.6f,.79f),(12.6f,1),
                    (13.7f,1),(13.7f,.74f),(12,.55f));
                // Flatten the rear bevel over the eight painted rim pixels.
                static Vector3 Rim(Vector3 p)=>p with {Y=Math.Max(-10.3f,p.Y-.13f*Math.Max(0,-p.Y-7))};
                for(int i=bowl;i<faces.Count;i++)
                {
                    var (a,b,c,n)=faces[i];
                    faces[i]=(Rim(a),Rim(b),Rim(c),n);
                }
                break;
            case Design.CarvedFireBowl:
                CornerBody(.05f,13.95f,0,10.7f,0,2.25f,2.4f,1.45f,3);
                Turn(7,5.35f,6.9f,5.35f,20,(1.85f,.92f),(3.15f,1),
                    (4.2f,.83f),(5.5f,.56f),(8,.32f),(12.7f,.37f));
                Turn(7,5.6f,7,5.15f,24,(10.25f,.44f),(11.5f,.65f),(13.25f,1),
                    (14.65f,1),(14.65f,.73f),(13,.55f));
                break;
            case Design.MarbleFireBowl:
                CornerBody(0,14,0,10.6f,0,3.65f,1.85f,1.35f,2);
                Turn(6.9f,5.55f,2.9f,2.65f,16,(3.2f,.83f),(4.7f,1),(6.1f,.57f),
                    (7.85f,.88f),(9.45f,.55f),(10.95f,.8f),(12.15f,.55f));
                FireBowl(7,5.45f,7,5.15f,10.75f,14.9f);
                break;
            case Design.SkullFireBowl:
                CornerBody(.15f,13.85f,0,10.8f,0,2.35f,1.85f,1.35f,2);
                Turn(7,5.8f,4.65f,3.5f,20,(2,.72f),(4.1f,.8f),(5.2f,.92f),(8,1),(9.7f,.82f));
                Box(4.85f,6.45f,1.4f,4.3f,2.3f,5.6f);
                Box(7.55f,9.15f,1.4f,4.3f,2.3f,5.6f);
                FireBowl(7,5.6f,6.85f,5.05f,8.9f,13.75f);
                break;
            case Design.StumpFireBowl:
                // A single cylindrical stump. Keep the hollow mouth
                // and no square plinth under the end grain.
                Turn(7,5,7,5,32,(0,1),(14,1),(14,.68f),(11.5f,.61f));
                break;
            case Design.BarrelFireBowl:
                // The native barrel is fourteen pixels wide on either
                // side of the raised sixteen-pixel hoop at rows 16..24.
                Turn(8,4.85f,7,4.85f,32,(0,1),(6,1));
                Turn(8,5,8,5,32,(3.95f,1),(9.5f,1),(9.7f,.95f));
                // The mouth ends on source row 14. The pale vertical
                // staves immediately below it are the front, not the lid.
                // The rear arc is deeper than the front in the art.
                // Fit it to the two outside staves and the last row of the lip.
                int rim=faces.Count;
                Turn(8,5.85f,7.25f,5.85f,32,(8,1),(17,1),(17,.72f),(14.5f,.64f));
                static Vector3 Lip(Vector3 p)=>p with {Y=p.Y < -5.85f ?
                    Math.Max(-8,p.Y+3.3f) : p.Y*(2.55f/5.85f)};
                for(int i=rim;i<faces.Count;i++)
                {
                    var (a,b,c,n)=faces[i];
                    faces[i]=(Lip(a),Lip(b),Lip(c),n);
                }
                break;
            case Design.Campfire: case Design.CookoutFire:
                CornerBody(.5f,15.5f,0,11.65f,0,2.1f,3.55f,2.15f,3);
                for(int i=0;i<8;i++)
                {
                    float a=i*MathF.Tau/8;
                    float crest=4.85f+.9f*MathF.Max(0,MathF.Sin(a));
                    Turn(8+5.85f*MathF.Cos(a),6+3.98f*MathF.Sin(a),2.12f,1.95f,8,
                        (0,.65f),(1.6f,1),(crest-.65f,.88f),(crest,.56f));
                }
                Firewood(8,5.65f,.35f);
                Firewood(8,5.65f,-.75f);
                if(design==Design.CookoutFire)
                {
                    // Suspend the pot clear of the burning logs. Moving the bail
                    // forward keeps the support and rim inside the native frame.
                    const float d=3.45f;
                    foreach(float post in new[]{1.6f,14.4f})
                        Turn(post,d,.54f,.54f,12,(0,1),(12,1));
                    Beam(P(1,d,12),P(15,d,12),.4f,.4f);
                    Turn(8,d,4.1f,2.62f,24,(6.65f,.55f),(7.1f,.85f),(8.35f,1),
                        (9.2f,.9f),(9.35f,.99f),(9.75f,.99f),(9.75f,.8f),(8.55f,.75f));
                    Vector3 Handle(int i)=>P(8+3.82f*MathF.Cos(i*MathF.PI/12),d,
                        9+3*MathF.Sin(i*MathF.PI/12));
                    for(int i=0;i<12;i++)Beam(Handle(i),Handle(i+1),.42f,.42f);
                }
                break;
            case Design.Bonfire:
                // A teepee of tapered split logs. Leave the center
                // open at its feet, where the embers are painted.
                for(int i=0;i<9;i++)
                {
                    float a=(i+.2f)*MathF.Tau/9;
                    float x=MathF.Cos(a),y=MathF.Sin(a);
                    var foot=P(8+5.70f*x,6+4.15f*y,.58f);
                    var tip=P(7.68f+1.10f*x,6+.82f*y,13.55f+(i%4)*.96f);
                    Beam(foot,tip,1.0f+(i%3)*.15f,.54f+(i%3)*.1f);
                }
                CornerBody(5.97f,8.86f,4.97f,7.42f,0,1.25f,.66f,.64f,2);
                CornerBody(7.95f,10.19f,6.82f,8.30f,0,.77f,.58f,.55f,2);
                break;
            case Design.TimberLantern:
                CornerBody(.1f,9.9f,0,8.45f,0,2.15f,1.85f,1.5f,2);
                CornerBody(.95f,9.05f,.55f,8,1.85f,4.35f,1.5f,1.25f,2,.94f);
                Box(3.45f,6.55f,3.25f,5.7f,3.8f,17.95f);
                Turn(5,4.65f,4.8f,3.15f,12,(16.8f,.65f),(17.35f,.84f),(19.25f,1),(19.85f,.75f));
                Box(.05f,1.15f,3.2f,6.1f,17.9f,19.5f);
                Box(8.85f,9.95f,3.2f,6.1f,17.9f,19.5f);
                LanternHead(4.65f,3.5f,2.8f,19.35f,26.05f);
                Turn(5,4.65f,4.05f,2.9f,12,(25.8f,.9f),(26.7f,1),(27.55f,.72f),(28.25f,.47f));
                break;
            case Design.IronLantern:
                CornerBody(.05f,9.95f,0,8.7f,0,2.15f,1.85f,1.5f,3);
                Turn(5,4.45f,5,4.35f,20,(1.65f,.95f),(2.6f,1),(4.25f,.74f));
                Turn(5,4.45f,2.15f,1.75f,16,(3,1),(6.1f,.83f),(16.8f,.77f),(18.9f,.9f));
                Turn(5,4.45f,3.95f,2.95f,16,(17.55f,.52f),(18.05f,.76f),(19.45f,1),(20.25f,.86f));
                LanternHead(4.45f,3.95f,2.6f,19.5f,26.05f);
                Turn(5,4.45f,3.95f,2.9f,16,(25.55f,.86f),(26.5f,1),(27.65f,.73f),(28.3f,.42f));
                break;
        }
    }

    void LanternHead(float depth,float radius,float halfDepth,float bottom,float top)
    {
        // The glass owns painted pixels and participates in picking.
        // Only the cap, base and thin frame contribute shadow columns.
        int first=faces.Count;
        Turn(5,depth,radius,halfDepth,16,(bottom,.9f),(bottom+.8f,1),
            (top-.9f,1),(top,.87f));
        transparentFaces??=new();
        for(int i=first;i<faces.Count;i++)transparentFaces.Add(i);
        foreach(float x in new[]{5-radius*.72f,5+radius*.72f})
        foreach(float y in new[]{depth-halfDepth*.7f,depth+halfDepth*.7f})
            Box(x-.34f,x+.34f,y-.34f,y+.34f,bottom-.25f,top+.25f);
    }

    void FireBowl(float x,float d,float radius,float depth,float baseZ,float rim)
    {
        Turn(x,d,radius,depth,24,(baseZ,.42f),(baseZ+.7f,.59f),(rim-1.4f,1),
            (rim,1),(rim,.73f),(rim-1.65f,.55f));
    }

    void Firewood(float x,float depth,float yaw)
    {
        int start=faces.Count;
        CornerBody(x-4.7f,x+4.7f,depth-1.1f,depth+1.1f,1.5f,4.05f,.85f,.75f,1);
        Vector3 axis=P(x,depth,0);
        var turn=Matrix4x4.CreateRotationZ(yaw);
        Vector3 Rotate(Vector3 p)=>Vector3.Transform(p-axis,turn)+axis;
        for(int i=start;i<faces.Count;i++)
        {
            var (a,b,c,normal)=faces[i];
            faces[i]=(Rotate(a),Rotate(b),Rotate(c),Vector3.TransformNormal(normal,turn));
        }
    }
}
