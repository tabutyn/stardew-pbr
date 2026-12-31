using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class RarePickups
{
    internal static ForageForm Frame(int slot)=>slot switch
    {
        73=>ForageForm.GoldenWalnut,373=>ForageForm.GoldenPumpkin,390=>ForageForm.LooseStone,
        413 or 437 or 439 or 680=>ForageForm.SlimeEgg,460=>ForageForm.MermaidPendant,
        684=>ForageForm.BugMeat,766=>ForageForm.SlimeDrop,767=>ForageForm.BatWing,
        768=>ForageForm.SolarEssence,769=>ForageForm.VoidEssence,797=>ForageForm.Pearl,
        808=>ForageForm.VoidPendant,814=>ForageForm.SquidInk,857=>ForageForm.TigerSlimeEgg,
        858=>ForageForm.QiGem,872=>ForageForm.FairyDust,889=>ForageForm.QiFruit,
        _=>ForageForm.None
    };

    internal static (int Slot,ForageForm Form) Modern(string? id)=>id switch
    {
        "(O)FarAwayStone"=>(0,ForageForm.FarAwayStone),
        "(O)CalicoEgg"=>(7,ForageForm.CalicoEgg),
        _=>(-1,ForageForm.None)
    };

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        void Lobe(Vector3 center,float w,float d,float h)=>PlantGeometry.Lobe(faces,center,new(w,d,h));
        void Turn(Vector3 foot,float w,float d,int sides,params Ring[] rings)=>PickupVessel.Turn(faces,foot,w,d,sides,false,rings);

        switch(art)
        {
            case ForageForm.GoldenWalnut:
            {
                var body=At(7.75f,7.83f,2.56f);
                Lobe(body+new Vector3(-1.05f,.23f,-.11f),4.11f,4.18f,2.45f);
                Lobe(body+new Vector3(1.61f,-.30f,.26f),3.56f,3.92f,2.58f);
                PlantGeometry.Stem(faces,At(5.58f,4.19f,3.94f),At(3.13f,3.13f,4.96f),.76f,.35f);
                break;
            }
            case ForageForm.GoldenPumpkin:
            case ForageForm.QiFruit:
                Squash(art==ForageForm.QiFruit);
                break;
            case ForageForm.LooseStone:
                Turn(At(8.09f,11.64f,0),5.7f,3.95f,7,new(0,.26f),new(1.24f,.78f),
                    new(3.20f,1),new(5.08f,.82f),new(6.74f,.38f));
                // Balance the mass on a small foot at the right side of the stone.
                Vector3 Tilt(Vector3 p)=>p with {X=p.X+1.3f-.46f*p.Z};
                var tilted=faces.ToArray();
                faces.Clear();
                foreach(var f in tilted)SpriteProfiles.Quad(faces,Tilt(f.A),Tilt(f.B),Tilt(f.C),Tilt(f.C));
                break;
            case ForageForm.SlimeEgg:
            case ForageForm.TigerSlimeEgg:
                Egg(art==ForageForm.TigerSlimeEgg);
                break;
            case ForageForm.MermaidPendant:
            case ForageForm.VoidPendant:
                Pendant(art==ForageForm.VoidPendant);
                break;
            case ForageForm.BugMeat:
                Lobe(At(6.19f,10.62f,1.56f),2.91f,2.54f,1.56f);
                Lobe(At(7.84f,8.03f,2.03f),3.47f,2.48f,1.89f);
                Lobe(At(10.56f,5.71f,2.55f),2.71f,2.36f,1.97f);
                break;
            case ForageForm.SlimeDrop:
                Turn(At(7.82f,12.63f,0),5.56f,4.12f,16,new(0,.72f),new(.52f,1),new(1.52f,.98f),
                    new(3.43f,.84f),new(5.30f,.52f),new(6.43f,.25f),new(6.77f,0));
                Lobe(At(4.83f,11.15f,1.03f),2.58f,2.46f,1.03f);
                break;
            case ForageForm.BatWing:
                Wing();
                break;
            case ForageForm.SolarEssence:
            case ForageForm.VoidEssence:
                Essence(art==ForageForm.SolarEssence);
                break;
            case ForageForm.Pearl:
                Lobe(At(8.44f,7.96f,3.76f),4.70f,4.31f,3.76f);
                break;
            case ForageForm.SquidInk:
            case ForageForm.FairyDust:
                SmallBottle(art==ForageForm.FairyDust);
                break;
            case ForageForm.QiGem:
            case ForageForm.FarAwayStone:
                Crystal(art==ForageForm.FarAwayStone);
                break;
            case ForageForm.CalicoEgg:
            {
                var a=At(5.10f,10.64f,1.61f);
                var b=At(10.84f,5.38f,3.14f);
                float length=Vector3.Distance(a,b);
                PickupVessel.Bottle(faces,a,b,2.76f,2.62f,new(0,.35f),new(length*.22f,.91f),
                    new(length*.55f,1),new(length*.86f,.74f),new(length,.19f));
                break;
            }
        }
        PlantGeometry.Seat(faces);
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true,
            physicalStencil:art==ForageForm.LooseStone);

        void Squash(bool qi)
        {
            var center=At(7.98f,8.42f,qi?2.54f:3.01f);
            int lobes=qi?5:7;
            for(int i=0;i<lobes;i++)
            {
                float angle=i*Tau/lobes;
                Lobe(center+new Vector3(Cos(angle)*(qi?2.70f:3.05f),Sin(angle)*2.44f,0),
                    qi?2.70f:3.17f,2.92f,qi?2.54f:3.01f);
            }
            var root=center+new Vector3(0,-.45f,qi?2.29f:2.79f);
            var stem=At(qi?7.64f:5.42f,3.25f,root.Z+1.5f);
            PlantGeometry.Stem(faces,root,stem,.83f,.55f);
            if(qi)
            {
                PlantGeometry.Blade(faces,stem,At(2.22f,3.18f,stem.Z-.76f),1.20f,.34f);
                PlantGeometry.Blade(faces,stem,At(12.28f,3.48f,stem.Z-.95f),1.33f,.40f);
                PlantGeometry.Blade(faces,stem,At(10.82f,5.71f,stem.Z-.51f),.83f,.35f);
            }
        }

        void Egg(bool tiger)
        {
            Turn(At(8.0f,13.33f,0),tiger?5.26f:5.58f,tiger?3.99f:4.30f,20,
                new(0,.58f),new(.77f,.89f),new(2.58f,1),new(4.53f,.92f),new(6.30f,.72f),
                new(7.50f,.45f),new(8.11f,.23f),new(8.33f,0));
        }

        void Pendant(bool ghost)
        {
            var lower=At(3.88f,12.15f,.76f);
            var upper=At(11.56f,4.08f,2.81f);
            var middle=Vector3.Lerp(lower,upper,.53f);
            float length=Vector3.Distance(lower,upper);
            PickupVessel.Bottle(faces,lower,upper,ghost?2.31f:2.57f,1.28f,new(0,.19f),
                new(length*.18f,.54f),new(length*.46f,1),new(length*.79f,.74f),new(length,.39f));
            Lobe(middle+new Vector3(.33f,-.03f,.39f),1.76f,1.34f,.77f);
            var chain=At(10.53f,10.93f,.72f);
            PickupVessel.Loop(faces,chain,new(2.45f,.75f,0),new(-.41f,1.44f,.40f),.36f,16);
        }

        void Wing()
        {
            var root=At(7.96f,10.90f,.74f);
            var crown=At(11.79f,4.78f,2.25f);
            var tip=At(13.57f,7.06f,1.72f);
            var thumb=At(10.85f,8.04f,1.77f);
            var leftTip=At(3.76f,4.98f,1.41f);
            var fold=At(3.02f,8.32f,1.24f);
            PickupVessel.ThinTriangle(faces,root,crown,thumb,.28f);
            PickupVessel.ThinTriangle(faces,thumb,crown,tip,.25f);
            PickupVessel.ThinTriangle(faces,root,leftTip,fold,.29f);
            PickupVessel.ThinTriangle(faces,root,fold,At(5.36f,10.24f,.78f),.26f);
            PlantGeometry.Stem(faces,root,crown,.49f,.28f);
            PlantGeometry.Stem(faces,root,leftTip,.51f,.24f);
        }

        void Essence(bool solar)
        {
            float rise=solar?2.42f:1.73f;
            var center=At(8.18f,8.0f,rise);
            Lobe(center,solar?2.82f:3.11f,solar?2.34f:2.61f,rise);
            int rays=solar?4:6;
            for(int i=0;i<rays;i++)
            {
                float angle=i*Tau/rays,span=solar?(i%2==0?5.29f:4.55f):4.36f;
                var end=center+new Vector3(Cos(angle)*span,Sin(angle)*span*.86f,i==3?.94f:-.72f);
                PlantGeometry.Blade(faces,center,end,solar?1.32f:.93f,solar?.48f:.18f);
            }
        }

        void SmallBottle(bool dust)
        {
            var foot=At(dust?8.72f:7.71f,dust?12.45f:12.69f,0);
            float neck=dust?5.58f:6.73f;
            Turn(foot,dust?5.07f:3.88f,dust?3.75f:3.14f,18,new(0,.69f),new(.76f,.93f),
                new(2.01f,1),new(3.27f,.86f),new(neck-1,.47f),new(neck,.43f));
            Turn(foot+Vector3.UnitZ*neck,dust?2.03f:1.69f,dust?1.52f:1.29f,12,
                new(0,1),new(.44f,.88f),new(1.22f,.91f),new(1.50f,.72f));
            if(dust)
            {
                var knot=foot+new Vector3(-1.14f,-.29f,neck-.42f);
                PlantGeometry.Blade(faces,knot,At(2.64f,7.01f,neck-.93f),.69f,.35f);
                PlantGeometry.Blade(faces,knot,At(2.99f,3.86f,neck+.91f),.63f,.39f);
            }
        }

        void Crystal(bool far)
        {
            var foot=At(7.90f,11.85f,0);
            Turn(foot,far?3.79f:6.19f,far?3.67f:4.56f,far?5:8,
                new(0,far?.35f:.39f),new(far?1.24f:.66f,.65f),new(far?3.17f:2.06f,1),
                new(far?5.73f:3.56f,.69f),new(far?7.44f:4.44f,far?.22f:.42f),new(far?8.21f:4.72f,0));
        }
    }
}
