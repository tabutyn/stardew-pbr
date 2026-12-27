using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class FishingTackle
{
    internal static ForageForm Frame(int slot)=>slot switch
    {
        685=>ForageForm.PlainBait,686=>ForageForm.Spinner,687=>ForageForm.DressedSpinner,
        691=>ForageForm.BarbedHook,692=>ForageForm.LeadBobber,693=>ForageForm.TreasureHunter,
        694=>ForageForm.TrapBobber,695=>ForageForm.CorkBobber,703=>ForageForm.MagnetBait,
        774=>ForageForm.WildBait,856=>ForageForm.CuriosityLure,877=>ForageForm.QualityBobber,
        908=>ForageForm.MagicBait,_=>ForageForm.None
    };

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        var foot=At(8.05f,12.43f,0);
        switch(art)
        {
            case ForageForm.PlainBait:
                BaitPieces(new[]{(3.78f,12.73f,.17f),(5.52f,6.29f,.52f),(9.62f,11.06f,-.34f),(11.05f,4.07f,.22f)},false);
                break;
            case ForageForm.DeluxeBait:
                BaitPieces(new[]{(4.35f,4.73f,-.13f),(10.88f,5.99f,.50f),(4.74f,12.20f,.44f),(10.8f,11.95f,-.57f)},false);
                break;
            case ForageForm.SpecificBait:
                BaitPieces(new[]{(4.07f,11.56f,.22f),(6.71f,6.18f,-.48f),(11.09f,4.78f,.81f),(11.26f,11.21f,-.19f)},true);
                break;
            case ForageForm.ChallengeBait:
                BaitPieces(new[]{(4.53f,11.08f,.64f),(7.86f,4.58f,-.37f),(12.23f,9.94f,.57f)},true);
                break;
            case ForageForm.MagicBait:
                BaitPieces(new[]{(3.43f,12.6f,.32f),(4.2f,4.61f,-.24f),(8.06f,8.34f,.54f),
                    (12.35f,5.18f,.79f),(11.55f,12.18f,-.29f)},true);
                break;
            case ForageForm.WildBait:WildBait();break;
            case ForageForm.MagnetBait:Magnet();break;
            case ForageForm.Spinner:Spinner(false);break;
            case ForageForm.DressedSpinner:Spinner(true);break;
            case ForageForm.BarbedHook:Hook();break;
            case ForageForm.CuriosityLure:Curiosity();break;
            case ForageForm.QualityBobber:Quality();break;
            case ForageForm.SonarBobber:Sonar();break;
            case ForageForm.LeadBobber:
                Turn(foot,3.73f,3.09f,new(0,.63f),new(.68f,.87f),new(2.48f,1),new(3.51f,.81f),new(4.75f,.46f));
                break;
            case ForageForm.TreasureHunter:
                Turn(foot,3.53f,2.72f,new(0,.70f),new(.64f,.89f),new(2.20f,1),new(3.26f,.95f),
                    new(4.49f,.78f),new(4.88f,.56f),new(5.04f,.43f));
                Turn(foot,2.09f,1.83f,new(4.81f,.93f),new(5.52f,1),new(5.96f,.80f),new(6.38f,.58f));
                break;
            case ForageForm.TrapBobber:Trap();break;
            case ForageForm.CorkBobber:
                Turn(foot,2.80f,2.35f,new(0,.78f),new(.82f,.92f),new(5.35f,1),
                    new(6.22f,.88f),new(6.57f,.70f));
                break;
            case ForageForm.GoldenBobber:
                Turn(foot,4.25f,3.86f,new(0,.54f),new(.52f,.78f),new(2.21f,.97f),new(3.21f,1),
                    new(5.07f,.92f),new(6.33f,.62f),new(6.74f,.30f));
                break;
        }
        PlantGeometry.Seat(faces);
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        void Turn(Vector3 center,float rx,float ry,params Ring[] rings)=>
            PickupVessel.Turn(faces,center,rx,ry,18,false,rings);

        void Wire(Vector3 a,Vector3 b,float r,float tip)=>
            PickupVessel.Bottle(faces,a,b,r,r*.87f,new Ring(0,1),new Ring(Vector3.Distance(a,b),tip/r));

        void Eye(Vector3 center,float rx,float ry,float thickness,float start=0,float sweep=Tau)=>
            PickupVessel.Loop(faces,center,new(rx,0,0),new(0,ry,ry*.22f),thickness,start,sweep);

        void BaitPieces((float X,float Row,float Tilt)[] pieces,bool magical)
        {
            foreach(var (x,row,tilt) in pieces)
            {
                var center=At(x,row,.56f);
                var angle=new Vector3(Cos(tilt),Sin(tilt),0);
                if(magical)
                {
                    PlantGeometry.Lobe(faces,center,new(1.25f,.96f,.65f));
                    foreach(float side in new[]{-1f,1f})
                    {
                        var end=center+side*angle*1.2f+new Vector3(0,.43f*side,.51f);
                        Wire(center,end,.49f,.21f);
                    }
                }
                else
                {
                    var a=center-angle*1.47f;var b=center+angle*.36f+new Vector3(0,.31f,.67f);
                    var c=center+angle*1.35f+new Vector3(0,-.38f,.12f);
                    Wire(a,b,.42f,.60f);
                    Wire(b,c,.60f,.29f);
                }
            }
        }

        void WildBait()
        {
            Turn(At(8.04f,11.12f,0),4.63f,3.23f,new(0,.77f),new(.81f,.97f),new(2.32f,1),
                new(3.67f,.78f),new(4.27f,.58f));
            for(int i=0;i<6;i++)
            {
                float a=Tau*(i+.1f)/6;
                var root=At(7.88f,10.53f,2.11f);
                PlantGeometry.Blade(faces,root,root+new Vector3(Cos(a)*4.12f,Sin(a)*2.91f,1.21f+i%2*.43f),.99f,.42f);
            }
            BaitPieces(new[]{(3.29f,13.65f,.25f),(11.92f,4.38f,-.59f)},false);
        }

        void Magnet()
        {
            // The handle terminates in an open U. The end of one pole
            // is identifiable by its paint in the native frame.
            var basePoint=At(7.91f,13.76f,0);
            Turn(basePoint,1.54f,1.23f,new(0,.76f),new(.50f,1),new(1.35f,.90f),new(3.55f,.80f),new(3.88f,.61f));
            var center=At(7.91f,7.77f,2.62f);
            PickupVessel.Loop(faces,center,new(2.58f,0,0),new(0,1.43f,.65f),.62f,0,PI);
            foreach(float sign in new[]{-1f,1f})
                Wire(center+new Vector3(sign*2.58f,0,0),At(7.91f+sign*2.58f,3.52f,3.2f),.56f,.52f);
            Wire(basePoint+Vector3.UnitZ*2.0f,center,.48f,.46f);
        }

        void Spinner(bool dressed)
        {
            var end=At(dressed?4.02f:4.91f,dressed?13.20f:12.03f,.64f);
            var blade=At(dressed?10.20f:9.14f,dressed?4.78f:6.95f,dressed?2.18f:1.70f);
            Eye(end,1.49f,1.07f,.26f,.1f,5.14f);
            Wire(end,blade,.29f,.33f);
            Turn(blade-Vector3.UnitZ*.76f,dressed?2.87f:2.52f,dressed?1.62f:1.48f,
                new(0,.57f),new(.42f,.91f),new(.82f,1),new(1.44f,.73f),new(1.69f,.43f));
            if(!dressed)return;
            for(int i=0;i<4;i++)
            {
                var root=Vector3.Lerp(end,blade,.38f+i*.04f);
                var tip=At(2.22f+i*1.91f,10.51f+i*.62f,.68f+i*.21f);
                PlantGeometry.Blade(faces,root,tip,.66f+.1f*(i%2),.33f);
            }
        }

        void Hook()
        {
            var arc=At(8.06f,11.06f,.76f);
            Eye(arc,2.91f,1.96f,.53f,-.16f,4.22f);
            var heel=At(11.02f,10.43f,.88f);
            var eye=At(10.48f,3.12f,2.15f);
            Wire(heel,eye,.48f,.43f);
            Eye(eye,.69f,.58f,.23f);
            Wire(At(5.14f,9.86f,.74f),At(6.61f,10.17f,1.09f),.37f,.10f);
        }

        void Curiosity()
        {
            var center=At(9.32f,7.33f,2.67f);
            PickupVessel.Loop(faces,center,new(3.56f,0,0),new(0,2.81f,.69f),.87f,-2.65f,4.52f);
            var bottom=At(5.55f,11.24f,.95f);
            var eye=At(3.21f,13.94f,.38f);
            Wire(center+new Vector3(1.04f,1.37f,-.49f),bottom,.74f,.46f);
            Wire(bottom,eye,.46f,.36f);
            Eye(eye,1.57f,1.0f,.30f);
        }

        void Quality()
        {
            var center=At(8.33f,8.94f,1.69f);
            PlantGeometry.Lobe(faces,center,new(2.86f,2.09f,1.68f));
            var back=At(11.43f,5.43f,2.39f);
            Wire(center,back,.69f,.65f);
            PlantGeometry.Lobe(faces,back,new(1.52f,1.25f,1.17f));
            foreach(float sign in new[]{-1f,1f})
                PlantGeometry.Blade(faces,center,At(8.23f+sign*3.68f,9.9f,.82f),.71f,.53f);
            Eye(At(4.31f,13.25f,.46f),1.3f,1.0f,.23f);
        }

        void Sonar()
        {
            PickupVessel.Turn(faces,foot,4.12f,3.37f,16,true,new(0,.82f),new(.72f,.98f),
                new(4.88f,1),new(6.32f,.80f),new(6.71f,.65f));
            Turn(foot+new Vector3(0,1.06f,0),3.03f,2.44f,new(3.21f,.86f),new(4.29f,1),new(4.58f,.78f));
            PickupVessel.Handle(faces,foot+new Vector3(.02f,-.44f,7.15f),1.73f,1.47f,.44f);
        }

        void Trap()
        {
            // Four posts support the cap. The channel between top and
            // base remains open when the spinner is viewed from the side.
            Turn(foot,3.10f,2.28f,new(0,.86f),new(.40f,1),new(1.34f,.94f));
            Turn(foot,3.10f,2.28f,new(4.23f,.88f),new(4.52f,1),new(5.43f,.91f));
            foreach(float x in new[]{-2.23f,2.23f})
            foreach(float y in new[]{-1.21f,1.21f})
                Wire(foot+new Vector3(x,y,1.02f),foot+new Vector3(x,y,4.57f),.37f,.35f);
        }
    }
}
