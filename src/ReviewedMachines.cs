using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool AuthoredMachine(Design design)=>MachineShell(design).Width>0;

    static (int Width,int Depth) MachineShell(Design design)=>design switch {
        Design.StandardFurnace=>(14,12), Design.Keg=>(16,12),
        Design.PreservesJar=>(16,15), Design.Cask=>(16,13), Design.MayonnaiseMachine=>(14,11),
        Design.CheesePress=>(14,10), Design.Hive=>(16,10),
        Design.FarmTapper=>(11,7), Design.SeedMaker=>(14,8),
        Design.Textile=>(16,8), Design.RecyclingMachine=>(14,8),
        Design.OilMaker=>(14,8), Design.Dehydrator=>(16,10),
        Design.Smoker=>(15,12),
        Design.BoneMill=>(16,12), Design.WoodChipper=>(16,11), Design.Deconstructor=>(16,11),
        Design.FeedHopper=>(16,10), Design.ItemHopper=>(16,11), Design.BaitMaker=>(16,12),
        Design.WormBin=>(16,12), Design.HeavyFurnace=>(14,13), Design.MiniForge=>(16,12),
        Design.SlimePress=>(16,12), Design.GeodeCrusher=>(16,10),
        Design.SlimeIncubator=>(16,12), Design.OstrichIncubator=>(16,13), _=>default
    };

    // Source-pixel profiles use the cropped sprite's lower edge as the
    // origin. A point at depth d and height z is painted d+z rows above it.
    void ReviewedMachine(Design design)
    {
        switch(design)
        {
            case Design.StandardFurnace:
                CornerBody(.25f,13.75f,.4f,11.5f,0,12.5f,2,1.65f,3);
                Roof(.65f,11.4f,10.75f,(.5f,12.5f),(1.8f,14.6f),(3.9f,16),
                    (6.5f,16.7f),(7.5f,16.7f),(10.1f,16),(12.2f,14.6f),(13.5f,12.5f));
                Box(1.55f,12.45f,.15f,2.7f,2.5f,12.5f);
                break;
            case Design.Keg:
                KegBarrel();
                foreach(int x in new[]{.75f,12})
                {
                    Box(x,x+3.25f,.6f,3,0,9);
                    Box(x,x+3.25f,8,11,0,9);
                }
                Box(5.75f,10.25f,.6f,2.3f,3.4f,7.2f);
                Box(7.2f,8.8f,0,1.4f,2.6f,5.5f);
                break;
            case Design.PreservesJar:
                // Full 14-pixel stave body with a six-pixel ground
                // contact. The wider lid extends over it on both sides.
                Turn(8,5,7,5,32,(0,1),(10.5f,1),(12,.97f));
                Turn(8,6.75f,7.95f,6.75f,32,(9.6f,1),(12.5f,1));
                LidPull(design);
                break;
            case Design.Cask:
                // The lid is a full twelve-row ellipse. Seat the pull
                // on that plane, with no missing stave rows at the foot.
                BarrelFoot();
                Turn(8,4.35f,8,4.35f,32,(3.3f,1),(10,1));
                // The lid goes further behind the body than the foot.
                // Keep one perimeter with straight sides between the arcs.
                CaskLid();
                LidPull(design);
                break;
            case Design.MayonnaiseMachine:
                Turn(7,5.5f,7,5.5f,20,(0,.86f),(2,1),(12.5f,1),(14,.92f));
                Turn(7,5,3.6f,3.2f,16,(13,.98f),(17.8f,1),(17.8f,.62f),(15.7f,.62f));
                break;
            case Design.CheesePress:
                Turn(7,4.75f,6.5f,4.55f,20,(0,.86f),(1.5f,1),(11.7f,1),(12.55f,.89f));
                Turn(7,4.75f,4.3f,3.35f,20,(11.8f,.98f),(17.8f,1),(19,.88f));
                Turn(7,4.7f,1.15f,1.15f,12,(18.3f,1),(23.1f,1));
                break;
            case Design.Hive:
                foreach(int x in new[]{1,12})
                {
                    Box(x,x+3,.5f,2.5f,0,7);
                    Box(x,x+3,7,9,0,7);
                }
                Box(1,15,.5f,9,6,14);
                // Follow the near gable first. The colored face below its
                // eaves is vertical and the two shingle slopes run back.
                Roof(.25f,9,13.5f,(0,14.5f),(8,22),(16,14.5f));
                break;
            case Design.FarmTapper:
                Turn(5.5f,3.05f,5.45f,3.05f,24,(0,.60f),(1.1f,.79f),(3,.91f),
                    (8.75f,.94f),(10.3f,1),(11.4f,1),(11.4f,.77f),(9.1f,.69f));
                Turn(5.5f,3.5f,.85f,1,10,(11,1),(19,1));
                Eaves(2.1f,6.25f,1.05f,(2.25f,17.4f),(3.5f,18.65f),(7.5f,18.65f),(8.75f,17.4f));
                Eaves(2.9f,5.55f,1.05f,(.25f,15.5f),(2.25f,17.4f));
                Eaves(2.9f,5.55f,1.05f,(8.75f,17.4f),(10.75f,15.5f));
                break;
            case Design.SeedMaker:
                SeedMakerBase();
                Turn(7,4,3.4f,2.75f,20,(12,.86f),(14,1),(17.15f,1),(17.15f,.68f),(14.5f,.68f));
                break;
            case Design.Textile:
                CornerBody(1.9f,14.1f,.2f,8,0,6.25f,2.35f,1.55f,1);
                Box(5.5f,10.5f,4.5f,7,6.15f,13);
                LoomWheel();
                break;
            case Design.RecyclingMachine:
                CornerBody(0,3.9f,0,6,0,4,1,1,2);
                CornerBody(10.1f,14,0,6,0,4,1,1,2);
                // Flat panel between the feet and the ochre top. Roll
                // the upper and lower edges in elevation as well as plan.
                CornerBody(0,14,.5f,7.5f,3,16.5f,2.7f,3.15f,6,roundOver:1.8f);
                break;
            case Design.OilMaker:
                // One matte worktop at the line above the wooden legs.
                CornerBody(0,14,.1f,7.9f,0,6,1.4f,1.35f,3);
                Turn(3.65f,3.7f,3.38f,3.1f,24,(6,.92f),(7,1),(10.8f,1),(12,.55f));
                Turn(4.4f,3.5f,1.15f,1.1f,12,(11,1),(17.55f,1));
                Turn(9.5f,3.5f,1.1f,1.05f,12,(6,1),(17.55f,1));
                DisplayRod(P(4.4f,3.5f,17.8f),P(9.5f,3.5f,17.8f),1.08f,1.08f,16);
                break;
            case Design.Dehydrator:
                Box(.5f,3.5f,0,9.5f,0,4);
                Box(12.5f,15.5f,0,9.5f,0,4);
                Box(.5f,15.5f,.55f,9.5f,2,18);
                Roof(.6f,7.45f,16,(.25f,19),(1.8f,21.5f),(4.7f,21.5f),(5.5f,19.8f),
                    (10.5f,19.8f),(11.3f,21.5f),(14.2f,21.5f),(15.75f,19));
                break;
            case Design.Smoker:
                // Hollow smoking chamber, with a recessed firebox behind
                // the hinged door. Leave air between floor and ceiling.
                Box(.75f,14.25f,1,11.5f,0,1.25f);
                Box(.75f,14.25f,10.5f,11.5f,1.25f,17.8f);
                foreach(float x in new[]{.75f,7.35f,13.25f})Box(x,x+1,0,10.5f,1.25f,17.8f);
                Box(7.35f,14.25f,0,1,0,3);
                Box(7.35f,14.25f,0,1,16.6f,17.8f);
                Box(.75f,7.6f,.5f,1,0,3);
                Box(.75f,7.6f,.5f,1,16.9f,17.8f);
                // Left firebox door, hinge leaves and latch.
                Box(1,7.15f,.35f,1,3.45f,16.45f);
                Box(7.35f,8.35f,0,1,0,17.8f);
                Box(5.8f,6.8f,0,.35f,8,11);
                foreach(float z in new[]{5f,13.5f})Box(.75f,2.25f,0,.35f,z,z+1.35f);
                Roof(.23f,7.45f,16.6f,(.75f,17.8f),(1.5f,22.1f),(4.6f,24.5f),
                    (10.1f,24.5f),(13.5f,22.1f),(14.25f,17.8f));
                Across(2,13,17.1f,(6.9f,20.8f),(10.5f,20.8f),(11.5f,17.8f));
                break;
            case Design.BoneMill:
                CornerBody(.4f,15.6f,.25f,11,0,9.5f,2,1.6f,2);
                Roof(.55f,10.4f,8.5f,(.9f,10.5f),(3,15),(12.5f,15),(15.1f,10.5f));
                Inlet(8,6.25f,18.5f,5.7f,4.65f,-MathF.PI/3);
                break;
            case Design.WoodChipper:
                Box(.75f,6,0,8,0,10);
                Box(10,15.25f,0,8,0,10);
                // Cylindrical cutter below the trapezoidal chute. Four
                // sloping walls surround a real open throat, not a cap.
                Turn(8,5,7,4.55f,24,(4,.78f),(6,1),(11,1),(13,.77f));
                Box(4.5f,11.5f,2,8,11.5f,15.5f);
                Vector3 Chute(int i,float halfX,float halfD,float z)=>
                    P(8+(i is 0 or 3?-halfX:halfX),5.5f+(i<2?-halfD:halfD),z);
                for(int i=0;i<4;i++)
                {
                    int j=(i+1)%4;
                    var a=Chute(i,4.5f,2.5f,14.5f);var b=Chute(j,4.5f,2.5f,14.5f);
                    var c=Chute(j,8,5.4f,19);var d=Chute(i,8,5.4f,19);
                    var e=Chute(i,8,5.4f,19.95f);var f=Chute(j,8,5.4f,19.95f);
                    var g=Chute(j,6,3.5f,19.95f);var h=Chute(i,6,3.5f,19.95f);
                    var side=(a+b)*.5f-P(8,5.5f,14.5f);
                    Quad(a,b,c,d,side);Quad(d,c,f,e,side);Quad(e,f,g,h,Vector3.UnitZ);
                    Quad(h,g,Chute(j,2,1.5f,15),Chute(i,2,1.5f,15),-side);
                }
                break;
            case Design.Deconstructor:
                // Feet, drive housing and tapered throat intersect.
                // The hollow mouth starts at row 0 and rolls forward to
                // row 12. A pitched detached disk left an open seam.
                foreach(int x in new[]{2,9})Box(x,x+5,0,8,0,6);
                CornerBody(0,16,0,9,5,14.5f,1,1,2);
                int hopper=faces.Count;
                Turn(8,5.5f,8,5.5f,40,(12,.59f),(15,.70f),(17,.90f),
                    (20,1),(20,.77f),(15,.52f));
                // Rounded square lip with a ten-pixel back edge.
                float Widen(float t)=>MathF.CopySign(MathF.Pow(MathF.Abs(t),.74f),t);
                Vector3 Mouth(Vector3 p)=>p.Z<20?p:new(8+8*Widen((p.X-8)/8),
                    -5.5f+5.5f*Widen((p.Y+5.5f)/5.5f),p.Z);
                for(int i=hopper;i<faces.Count;i++)
                {
                    var (a,b,c,n)=faces[i];
                    faces[i]=(Mouth(a),Mouth(b),Mouth(c),n);
                }
                break;
            case Design.FeedHopper:
                CornerBody(.25f,15.75f,.1f,9.7f,0,8,1.4f,1.15f,2);
                Box(.8f,2.1f,.6f,9.5f,7.5f,16.5f);
                Box(13.9f,15.2f,.6f,9.5f,7.5f,16.5f);
                Box(2.1f,13.9f,7.3f,9.5f,7.5f,16.5f);
                Across(.4f,15.6f,14,(.35f,14.8f),(8.7f,21));
                Box(6.15f,9.85f,5.75f,8.65f,18.8f,23.3f);
                break;
            case Design.ItemHopper:
                Box(1,4,.15f,7.7f,0,8.5f);
                Box(12,15,.15f,7.7f,0,8.5f);
                Box(4,12,0,7.7f,0,1.25f);
                Box(4,12,2.5f,7.7f,1.25f,9.5f);
                CornerBody(.35f,15.65f,.5f,10.25f,7.8f,13.5f,1.15f,1.5f,2,.58f);
                Across(.35f,15.65f,12.5f,(.45f,15.1f),(5.9f,19.8f),(9.65f,17.1f));
                break;
            case Design.BaitMaker:
                CornerBody(.05f,15.95f,0,10.9f,0,7.65f,3.1f,1.55f,3);
                Turn(8,6.3f,8,5.25f,24,(7.45f,.77f),(10.5f,.98f),(15.3f,1),(18.4f,.78f),(19.2f,.59f));
                Turn(4.05f,6.1f,2.35f,1.65f,12,(17.5f,1),(20.75f,1));
                Turn(11.95f,6.1f,2.35f,1.65f,12,(17.5f,1),(20.75f,1));
                break;
            case Design.WormBin:
                CornerBody(.05f,15.95f,0,10.7f,0,12,2.35f,1.35f,3);
                Turn(8,5.7f,8,5.4f,24,(10.8f,.8f),(12.75f,1),(15,1),(15.5f,.43f),(13.45f,.4f));
                Box(4.4f,11.6f,8.2f,10.15f,14.3f,16.4f);
                break;
            case Design.HeavyFurnace:
                HeavyHearth();
                break;
            case Design.MiniForge:
                Box(1.2f,5.1f,.1f,10.8f,0,10.5f);
                Box(10.9f,14.8f,.1f,10.8f,0,10.5f);
                Box(5.1f,10.9f,1.4f,10.8f,1.15f,10.5f);
                Box(.5f,15.5f,.35f,11.4f,9.4f,12.25f);
                Across(.45f,2.6f,11.5f,(.5f,12.8f),(11.4f,17.15f));
                Across(13.4f,15.55f,11.5f,(.5f,12.8f),(11.4f,17.15f));
                Box(2.6f,13.4f,.45f,2.35f,11.5f,13.4f);
                Box(2.6f,13.4f,9.55f,11.4f,11.5f,17.15f);
                Across(2.6f,13.4f,11.4f,(2.35f,12.35f),(9.55f,15.65f));
                break;
            case Design.SlimePress:
                // The sight glasses run through rows 12..19, separated
                // from the plinth by daylight. Keep the white ends with
                // the liquid and connect them through the middle crossbar.
                Roof(0,6.5f,0,(0,.6f),(4,2.9f),(12,2.9f),(16,.6f));
                Turn(8,4,5.75f,3,24,(2,1),(4,1),(5,.53f));
                Turn(8,4,1.95f,1.55f,16,(4,1),(17,1),(18.8f,1.58f));
                Box(2,14,3.5f,4.5f,10,11.5f);
                foreach(float x in new[]{2f,14f})
                    Turn(x,4,2,1.15f,20,(7.8f,.68f),(8.6f,1),(13.35f,1),(14.15f,.62f));
                // Fit the funnel in the actual 31-row solid frame. An
                // oversized inlet used to scale the entire press down.
                Turn(8,4.6f,7,4.4f,24,(15,.38f),(18,.68f),(20,.95f),(22,1),
                    (22,.71f),(18.7f,.42f),(18,.23f));
                break;
            case Design.GeodeCrusher:
                // Only the bottom three rows split into feet. The
                // front of the hopper cabinet is a single painted panel.
                Box(0,3,0,9,0,3);
                Box(11,14,0,9,0,3);
                Box(0,14,0,9,3,15);
                Box(14,16,0,1,7.2f,11);
                Box(14,16,0,1,15.2f,19);
                CrusherHopper();
                break;
            case Design.SlimeIncubator:
                CornerBody(.025f,15.975f,0,11.25f,0,4.4f,2.95f,1.6f,3);
                Turn(8,6,7.95f,5.7f,24,(3.35f,.99f),(4.8f,1),(6.35f,.89f),(6.75f,.72f));
                CornerBody(2.3f,13.7f,.65f,10.15f,4.75f,12.6f,1.55f,1.2f,3);
                IncubatorGlass(12.2f,23.4f);
                break;
            case Design.OstrichIncubator:
                CornerBody(.15f,15.85f,0,12.4f,0,13,2.5f,1.85f,3,.95f);
                Turn(8,6.25f,7.85f,5.95f,24,(10.5f,.88f),(13.35f,1),(14.9f,.94f),
                    (14.9f,.67f),(12.65f,.65f));
                IncubatorGlass(13.5f,23.4f);
                break;
        }
    }

    void HeavyHearth()
    {
        CornerBody(.1f,13.9f,0,12.85f,0,7.4f,2.25f,1.7f,3);
        Box(.44f,3.05f,.35f,12.55f,6.3f,16.25f);
        Box(10.95f,13.56f,.35f,12.55f,6.3f,16.25f);
        Box(3.05f,10.95f,8.9f,12.55f,6.3f,18.25f);

        (float X,float Z)[] crown={(.44f,16),(3.05f,19.8f),(5.15f,21.15f),
            (8.85f,21.15f),(10.95f,19.8f),(13.56f,16)};
        (float X,float Z)[] mouth={(.44f,15.65f),(3.05f,15.65f),(5.15f,17.1f),
            (8.85f,17.1f),(10.95f,15.65f),(13.56f,15.65f)};
        Extrude(.35f,10.15f,0,0,crown,underside:mouth);
        Turn(7,8.45f,4.35f,2.6f,20,(19.1f,1),(22.5f,.9f),
            (23.1f,.73f),(23.1f,.42f),(21.5f,.39f));
    }

    void IncubatorGlass(float bottom,float top)
    {
        Turn(8,6.4f,6.0f,4.5f,24,(bottom,.91f),(bottom+1.3f,1),(top-2.1f,1),
            (top-.85f,.94f),(top,.65f));
    }

    // A hollow ring with an inset floor follows the painted opening.
    // Tilt about X so the throat points toward the front and upward.
    void Inlet(float x,float depth,float height,float radiusX,float radiusD,float pitch)
    {
        int start=faces.Count;
        Turn(x,depth,radiusX,radiusD,24,(-4,.64f),(-1,.86f),(1.65f,1),
            (2.3f,.89f),(2.3f,.66f),(.05f,.56f));
        var pivot=P(x,depth,0);
        var offset=Vector3.UnitZ*height;
        var rotation=Matrix4x4.CreateRotationX(pitch);
        Vector3 Transform(Vector3 point)=>Vector3.Transform(point-pivot,rotation)+pivot+offset;
        for(int i=start;i<faces.Count;i++)
        {
            var (a,b,c,normal)=faces[i];
            faces[i]=(Transform(a),Transform(b),Transform(c),Vector3.TransformNormal(normal,rotation));
        }
    }

    void CaskLid()
    {
        Vector3 At(int i,float z)
        {
            int k=i%34;
            float angle=(k<17?k:k-1)*MathF.PI/16;
            float d=k<17?8.4f+4.35f*MathF.Sin(angle):5.2f+5.2f*MathF.Sin(angle);
            return P(8+8*MathF.Cos(angle),d,z);
        }
        for(int i=0;i<34;i++)
        {
            var a=At(i,8.5f);var b=At(i+1,8.5f);
            var c=At(i+1,15.25f);var d=At(i,15.25f);
            Quad(a,b,c,d,(a+b)*.5f-P(8,6,8.5f));
            Tri(P(8,6,15.25f),d,c,Vector3.UnitZ);
            Tri(P(8,6,8.5f),b,a,-Vector3.UnitZ);
        }
    }

    void CrusherHopper()
    {
        // Taper four sides to the recessed throat. This is also the
        // surface used for top-down column and tool-light tests.
        Vector3[] rim={P(2,1,19),P(12,1,19),P(12,8,19),P(2,8,19)};
        Vector3[] throat={P(6,4,15),P(8,4,15),P(8,5,15),P(6,5,15)};
        Box(0,2,0,9,15,19);
        Box(12,14,0,9,15,19);
        Box(2,12,0,1,15,19);
        Box(2,12,8,9,15,19);
        for(int i=0;i<4;i++)
        {
            int j=(i+1)%4;
            Quad(rim[i],rim[j],throat[j],throat[i],Vector3.UnitZ);
        }
        Quad(throat[0],throat[1],throat[2],throat[3],Vector3.UnitZ);
    }

    void LidPull(Design design)
    {
        var pull=MachinePaint.Pull(design);
        if(design==Design.Cask)
        {
            RoundPull(pull);
            return;
        }
        float d0=pull.Depth-.48f,d1=pull.Depth+.48f,z=pull.Lid;
        Box(pull.Left,pull.Left+.72f,d0,d1,z,z+.65f);
        Box(pull.Right-.72f,pull.Right,d0,d1,z,z+.65f);
        Eaves(d0,d1,.48f,(pull.Left,z+.55f),(pull.Left+.75f,z+pull.Rise),
            (pull.Right-.75f,z+pull.Rise),(pull.Right,z+.55f));
    }

    void RoundPull(MachinePaint.Handle pull)
    {
        const int steps=12;
        (float X,float Z)[] path={
            (pull.Left,pull.Lid+.24f),(pull.Left+.65f,pull.Lid+.57f),
            (pull.Left+1.35f,pull.Lid+.95f),(pull.Right-1.35f,pull.Lid+.95f),
            (pull.Right-.65f,pull.Lid+.57f),(pull.Right,pull.Lid+.24f)
        };
        Vector3 Ring(int i,int step)
        {
            float angle=MathF.Tau*step/steps;
            return P(path[i].X,pull.Depth+.68f*MathF.Cos(angle),path[i].Z+.48f*MathF.Sin(angle));
        }
        for(int k=0;k<steps;k++)
        {
            for(int i=1;i<path.Length;i++)
            {
                var a=Ring(i-1,k);var b=Ring(i-1,k+1);
                var c=Ring(i,k+1);var d=Ring(i,k);
                var radial=(a+b+c+d)*.25f-P((path[i].X+path[i-1].X)*.5f,pull.Depth,(path[i].Z+path[i-1].Z)*.5f);
                Quad(a,b,c,d,radial);
            }
            int last=path.Length-1;
            Tri(P(path[0].X,pull.Depth,path[0].Z),Ring(0,k),Ring(0,k+1),-Vector3.UnitX);
            Tri(P(path[last].X,pull.Depth,path[last].Z),Ring(last,k),Ring(last,k+1),Vector3.UnitX);
        }
    }

    // A plumb central panel joins either eased corners or an eight-sided
    // tapered base. Both rings are closed so the wall casts its own shadow.
    void CornerBody(float left,float right,float front,float back,float bottom,float top,
        float cornerX,float cornerD,int steps,float foot=1,float roundOver=0)
    {
        int count=4*(steps+1);
        float midX=(left+right)*.5f,midD=(front+back)*.5f;
        Vector3 At(int index,float z,float scale)
        {
            index%=count;
            int corner=index/(steps+1);
            float angle=(corner+(float)(index%(steps+1))/steps)*MathF.PI*.5f;
            float x=(corner is 0 or 3?right-cornerX:left+cornerX)+cornerX*MathF.Cos(angle);
            float d=(corner<2?back-cornerD:front+cornerD)+cornerD*MathF.Sin(angle);
            return P(midX+(x-midX)*scale,midD+(d-midD)*scale,z);
        }
        for(int i=0;i<count;i++)
        {
            var a=At(i,bottom,foot);var b=At(i+1,bottom,foot);
            var c=At(i+1,top,1);var d=At(i,top,1);
            var outward=(c+d)*.5f-P(midX,midD,top);
            if(roundOver>0)
            {
                // Inset only the rolled courses, preserving the exact
                // front and top planes between tangent points.
                Vector3 Ring(Vector3 p,float angle,float sign)
                {
                    float inset=roundOver*(1-MathF.Cos(angle));
                    return P(p.X+(midX-p.X)*inset/(midX-left),
                        -p.Y+(midD+p.Y)*inset/(midD-front),
                        p.Z+sign*roundOver*(1-MathF.Sin(angle)));
                }
                var l=Ring(a,0,1);var r=Ring(b,0,1);
                var u=Ring(d,0,-1);var v=Ring(c,0,-1);
                Quad(l,r,v,u,outward);
                for(int j=1;j<=4;j++)
                {
                    float angle=j*MathF.PI/8;
                    var ll=Ring(a,angle,1);var rr=Ring(b,angle,1);
                    var uu=Ring(d,angle,-1);var vv=Ring(c,angle,-1);
                    Quad(l,r,rr,ll,outward-Vector3.UnitZ);
                    Quad(u,v,vv,uu,outward+Vector3.UnitZ);
                    l=ll;r=rr;u=uu;v=vv;
                }
                a=l;b=r;c=v;d=u;
            }
            else Quad(a,b,c,d,outward);
            Tri(P(midX,midD,bottom),a,b,-Vector3.UnitZ);
            Tri(P(midX,midD,top),c,d,Vector3.UnitZ);
        }
    }

    void SeedMakerBase()
    {
        const float top=12.55f;
        var corners=new[]{(X:.25f,D:.35f),(X:13.75f,D:.35f),(X:8.8f,D:7.75f),(X:5.2f,D:7.75f)};
        for(int i=0;i<corners.Length;i++)
        {
            var (x,d)=corners[i];
            var (u,v)=corners[(i+1)%corners.Length];
            var a=P(x,d,0);var b=P(u,v,0);var c=P(u,v,top);var e=P(x,d,top);
            Quad(a,b,c,e,new Vector3(v-d,u-x,0));
            Tri(P(7,3.5f,top),e,c,Vector3.UnitZ);
            Tri(P(7,3.5f,0),a,b,-Vector3.UnitZ);
        }
    }

    void KegBarrel()
    {
        const int steps=20;
        (float Depth,float Scale)[] rings={(.6f,.92f),(1.7f,.96f),(5,1),(8,1),(10,.95f),(11.25f,.86f)};
        Vector3 Rim(int ring,int step)
        {
            var (d,scale)=rings[ring];
            float angle=MathF.Tau*step/steps;
            float z=12.7f+6.9f*scale*MathF.Sin(angle);
            // Keep the first two painted rows of the upper hoop on the
            // sloping shoulder instead of extending the flat wood cap.
            if(ring==0)z=MathF.Min(z,15.7f);
            return P(8+8*scale*MathF.Cos(angle),d,z);
        }
        for(int step=0;step<steps;step++)
        {
            for(int ring=1;ring<rings.Length;ring++)
            {
                var a=Rim(ring-1,step);var b=Rim(ring-1,step+1);
                var c=Rim(ring,step+1);var d=Rim(ring,step);
                var radial=(a+b+c+d)*.25f;
                Quad(a,b,c,d,new Vector3(radial.X-8,0,radial.Z-12.7f));
            }
            int last=rings.Length-1;
            Tri(P(8,rings[0].Depth,12.7f),Rim(0,step),Rim(0,step+1),Vector3.UnitY);
            Tri(P(8,rings[last].Depth,12.7f),Rim(last,step),Rim(last,step+1),-Vector3.UnitY);
        }
    }

    void LoomWheel()
    {
        const int steps=24;
        const float z=12.75f,front=1.5f,back=4.1f,outer=7.25f,inner=5.65f;
        Vector3 Rim(int step,float d,float radius)
        {
            float a=MathF.Tau*step/steps;
            return P(8+radius*MathF.Cos(a),d,z+radius*MathF.Sin(a));
        }
        for(int step=0;step<steps;step++)
        {
            var a=Rim(step,front,outer);var b=Rim(step+1,front,outer);
            var c=Rim(step+1,back,outer);var d=Rim(step,back,outer);
            var e=Rim(step,front,inner);var f=Rim(step+1,front,inner);
            var g=Rim(step+1,back,inner);var h=Rim(step,back,inner);
            var radial=(a+b)*.5f-P(8,front,z);
            Quad(a,b,c,d,radial);Quad(e,f,g,h,-radial);
            Quad(a,b,f,e,Vector3.UnitY);Quad(d,c,g,h,-Vector3.UnitY);
        }
        Box(6.65f,9.35f,1.25f,5,11.4f,14.1f);
        for(int i=0;i<4;i++)
        {
            float angle=MathF.PI*(.15f+.5f*i);
            int first=faces.Count;
            Box(8,14,front+.2f,back-.2f,z-.65f,z+.65f);
            Vector3 Rotate(Vector3 p)
            {
                float x=p.X-8,dz=p.Z-z;
                return new(8+x*MathF.Cos(angle)-dz*MathF.Sin(angle),p.Y,
                    z+x*MathF.Sin(angle)+dz*MathF.Cos(angle));
            }
            for(int j=first;j<faces.Count;j++)
            {
                var (a,b,c,n)=faces[j];
                faces[j]=(Rotate(a),Rotate(b),Rotate(c),Rotate(P(8,0,z)+n)-P(8,0,z));
            }
        }
    }
}
