using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class FossilPickups
{
    internal static ForageForm IslandFrame(int slot)=>slot switch
    {
        820=>ForageForm.IslandSkull,821=>ForageForm.IslandSpine,822=>ForageForm.IslandTail,
        823=>ForageForm.IslandLeg,824=>ForageForm.IslandRibs,825=>ForageForm.SnakeSkull,
        826=>ForageForm.SnakeVertebrae,827=>ForageForm.MummifiedBat,828=>ForageForm.MummifiedFrog,
        852=>ForageForm.DragonTooth,881=>ForageForm.BoneFragment,
        _=>ForageForm.None
    };

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float y,float z)=>ArtCamera.Surface(x-left,y-top-height,z);
        switch(art)
        {
            case ForageForm.Scapula:Scapula();break;
            case ForageForm.Tibia:Tibia();break;
            case ForageForm.PrehistoricSkull:Skull();break;
            case ForageForm.SkeletalHand:Hand();break;
            case ForageForm.PrehistoricRib:Rib();break;
            case ForageForm.PrehistoricVertebra:Vertebra();break;
            case ForageForm.SkeletalTail:Tail();break;
            case ForageForm.NautilusFossil:Nautilus();break;
            case ForageForm.AmphibianFossil:Matrix(false);break;
            case ForageForm.PalmFossil:Matrix(true);break;
            case ForageForm.Trilobite:Trilobite();break;
            case ForageForm.IslandSkull:FracturedSkull(false);break;
            case ForageForm.SnakeSkull:FracturedSkull(true);break;
            case ForageForm.IslandSpine:Spine();break;
            case ForageForm.IslandTail:CurvedTail(false);break;
            case ForageForm.SnakeVertebrae:CurvedTail(true);break;
            case ForageForm.IslandLeg:KneelingLeg();break;
            case ForageForm.IslandRibs:RibCage();break;
            case ForageForm.MummifiedBat:Bat();break;
            case ForageForm.MummifiedFrog:Frog();break;
            case ForageForm.DragonTooth:Tooth();break;
            case ForageForm.BoneFragment:Chip();break;
        }
        PlantGeometry.Seat(faces);
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        void Tube(Vector3 a,Vector3 b,float radius,float tip)
        {
            float length=Vector3.Distance(a,b);
            PickupVessel.Bottle(faces,a,b,radius,radius*.91f,new(0,.87f),new(length*.15f,1),
                new(length*.72f,tip/radius),new(length,tip/radius*.88f));
        }

        void Knot(Vector3 center,Vector3 shape)=>PlantGeometry.Lobe(faces,center,shape);
        void Turn(Vector3 foot,float w,float d,params Ring[] rings)=>PickupVessel.Turn(faces,foot,w,d,22,false,rings);

        void Plate(Vector3 center,Vector2[] edge,float ridge)
        {
            for(int i=0;i<edge.Length;i++)
            {
                int j=(i+1)%edge.Length;
                var a=center+new Vector3(edge[i],ridge*(.62f+(i%3)*.09f));
                var b=center+new Vector3(edge[j],ridge*(.62f+(j%3)*.09f));
                var c=center+new Vector3(edge[i]*.85f,0);
                var d=center+new Vector3(edge[j]*.85f,0);
                PickupVessel.Cap(faces,a,b,center+new Vector3(-.18f,-.26f,ridge));
                SpriteProfiles.Quad(faces,c,d,b,a);
                PickupVessel.Cap(faces,center,d,c);
            }
        }

        void Scapula()
        {
            var blade=At(6.31f,10.13f,0);
            Plate(blade,new[]{new Vector2(-3.11f,-1.85f),new(-.62f,-3.17f),new(2.67f,-2.25f),
                new(3.61f,-.48f),new(2.43f,2.24f),new(-.14f,3.24f),new(-2.47f,2.14f)},2.01f);
            var socket=At(10.03f,6.83f,2.54f);
            Tube(blade+new Vector3(1.70f,-.65f,1.62f),socket,1.24f,.88f);
            Knot(socket,new(1.53f,1.47f,1.15f));
            PlantGeometry.Blade(faces,blade+new Vector3(-1.81f,.89f,1.35f),socket,1.12f,.86f);
        }

        void Tibia()
        {
            var heel=At(4.06f,12.64f,1.33f);
            var bend=At(8.52f,8.73f,1.78f);
            var socket=At(12.16f,4.81f,2.2f);
            Tube(heel,bend,1.24f,1.08f);
            Tube(bend,socket,1.06f,1.40f);
            Knot(heel+new Vector3(-.61f,.19f,0),new(1.73f,1.48f,1.33f));
            Knot(socket+new Vector3(-.25f,1.01f,-.16f),new(1.45f,1.64f,1.47f));
            Knot(socket+new Vector3(.77f,-.47f,.14f),new(1.62f,1.58f,1.53f));
        }

        void Skull()
        {
            var foot=At(7.84f,12.94f,0);
            var dome=foot+new Vector3(.72f,-1.02f,4.46f);
            Knot(dome,new(3.62f,3.11f,3.51f));
            var jaw=foot+new Vector3(-1.06f,1.26f,1.25f);
            Knot(jaw,new(2.97f,1.90f,1.25f));
            Tube(jaw+new Vector3(-1.91f,.46f,.67f),dome+new Vector3(-2.1f,1.06f,-1.67f),.76f,.92f);
            Tube(jaw+new Vector3(1.86f,.45f,.81f),dome+new Vector3(2.03f,1.24f,-1.79f),.69f,.84f);
            PickupVessel.Handle(faces,foot+new Vector3(-1.35f,1.92f,4.53f),1.73f,1.45f,.52f);
            for(int i=0;i<4;i++)
                Knot(jaw+new Vector3(-1.96f+i*.73f,1.01f,1.04f),new(.39f,.50f,.62f));
        }

        void Hand()
        {
            var wrist=At(7.09f,12.31f,1.05f);
            var palm=At(8.64f,8.97f,1.78f);
            Knot(wrist,new(2.71f,1.63f,1.05f));
            Knot(palm,new(2.74f,2.14f,1.05f));
            for(int i=0;i<4;i++)
            {
                float x=6.40f+i*1.85f;
                var knuckle=At(x,7.84f,1.87f+i*.17f);
                var bend=At(x-.23f,5.23f-i*.42f,2.24f+i*.41f);
                var tip=At(x-.83f,2.86f-i*.47f,2.02f+i*.53f);
                Tube(palm+new Vector3((i-1.5f)*1.05f,.1f,.01f),knuckle,.65f,.57f);
                Tube(knuckle,bend,.54f,.40f);
                Tube(bend,tip,.45f,.29f);
            }
            Tube(wrist+new Vector3(-1.71f,-.66f,.58f),At(3.27f,6.34f,1.64f),.67f,.40f);
        }

        void Rib()
        {
            Vector3[] bend={At(3.22f,3.32f,1.13f),At(7.61f,4.36f,1.54f),At(10.64f,6.33f,1.81f),
                At(10.86f,9.77f,1.31f),At(8.42f,12.45f,.79f)};
            float[] width={1.12f,1.01f,.89f,.75f,.44f};
            for(int i=0;i<bend.Length-1;i++)
            {
                Tube(bend[i],bend[i+1],width[i],width[i+1]);
                Knot(bend[i],new(width[i],width[i]*.90f,width[i]*.79f));
            }
        }

        void Vertebra()
        {
            var basePoint=At(7.98f,11.94f,0);
            Turn(basePoint,3.49f,3.14f,new(0,.64f),new(.51f,.89f),new(1.44f,1),new(2.48f,.79f));
            var arch=basePoint+new Vector3(.04f,.16f,3.86f);
            PickupVessel.Handle(faces,arch,2.68f,2.49f,1.17f);
            Tube(arch+Vector3.UnitZ*1.75f,arch+new Vector3(-.3f,-1.33f,3.67f),.97f,.59f);
            for(int sign=-1;sign<=1;sign+=2)
                Tube(arch+new Vector3(sign*1.74f,-.56f,-.15f),arch+new Vector3(sign*4.7f,-1.18f,.35f),.88f,.48f);
        }

        void Tail()
        {
            for(int i=0;i<6;i++)
            {
                float x=3.82f+i*1.27f,y=4.36f+i*.64f+i*i*.13f;
                float r=1.25f-i*.14f;
                var joint=At(x,y,r);
                Knot(joint,new(r,r*1.18f,r));
                if(i<5)Tube(joint,new Vector3(joint.X+.96f,joint.Y+.47f+i*.12f,joint.Z-.13f),r*.56f,r*.49f);
            }
        }

        void Nautilus()
        {
            var foot=At(7.56f,12.35f,0);
            Turn(foot,5.77f,4.40f,new(0,.62f),new(.61f,.85f),new(1.91f,1),
                new(3.33f,.82f),new(4.16f,.59f),new(4.53f,.34f));
            Vector3 Spiral(int i)
            {
                float t=i/16f,theta=t*Tau*1.29f+.41f,r=.49f+4.30f*t;
                return foot+new Vector3(Cos(theta)*r,Sin(theta)*r*.74f,4.30f-2.42f*t*t);
            }
            for(int i=0;i<16;i++)
                Tube(Spiral(i),Spiral(i+1),.34f+i*.018f,.36f+i*.018f);
        }

        void Matrix(bool palm)
        {
            var foot=At(7.93f,11.92f,0);
            var edge=new[]{new Vector2(-5.45f,-2.66f),new(-3.72f,-4.26f),new(.88f,-4.44f),
                new(4.26f,-2.89f),new(5.35f,-.21f),new(4.41f,2.72f),new(1.08f,3.66f),new(-3.59f,3.17f),new(-5.73f,1.06f)};
            Plate(foot,edge,palm?2.49f:2.86f);
            var joint=foot+new Vector3(.09f,-.10f,2.78f);
            if(palm)
            {
                Tube(joint+new Vector3(0,2.71f,-.17f),joint+new Vector3(0,-1.91f,.13f),.39f,.34f);
                for(int i=0;i<6;i++)
                {
                    float angle=Tau*i/6;
                    Tube(joint+new Vector3(0,-1.59f,.13f),
                        joint+new Vector3(Cos(angle)*3.31f,Sin(angle)*1.49f-1.35f,-.16f),.34f,.19f);
                }
                return;
            }
            Knot(joint+new Vector3(-1.91f,-1.61f,0),new(1.57f,1.25f,.67f));
            Tube(joint+new Vector3(-2.02f,-1.05f,.02f),joint+new Vector3(2.65f,1.87f,-.34f),.71f,.45f);
            for(int sign=-1;sign<=1;sign+=2)
                Tube(joint+new Vector3(-.38f,-.42f,0),
                    joint+new Vector3(sign*2.63f,sign*1.41f,-.15f),.38f,.25f);
        }

        void Trilobite()
        {
            var foot=At(8.21f,11.94f,0);
            Turn(foot,5.69f,4.36f,new(0,.66f),new(.48f,.87f),new(1.61f,1),
                new(2.69f,.88f),new(3.22f,.58f));
            Knot(foot+new Vector3(0,-2.43f,3.11f),new(2.93f,1.39f,.88f));
            for(int i=0;i<6;i++)
            {
                float w=2.70f-i*.32f;
                Knot(foot+new Vector3(.10f,i*.79f-1.52f,3.03f-i*.18f),new(w,.69f,.58f));
            }
        }

        void FracturedSkull(bool snake)
        {
            var foot=At(snake?6.80f:7.42f,12.61f,0);
            var crown=foot+new Vector3(.03f,-1.51f,snake?3.56f:4.89f);
            Knot(crown,snake?new(3.27f,2.37f,2.11f):new(4.16f,2.99f,2.25f));
            var muzzle=foot+new Vector3(snake?.24f:-.53f,2.35f,1.58f);
            Knot(muzzle,snake?new(2.21f,1.47f,1.58f):new(2.94f,2.26f,1.58f));
            for(int side=-1;side<=1;side+=2)
            {
                var cheek=crown+new Vector3(side*(snake?2.32f:3.36f),1.48f,-1.02f);
                var temple=crown+new Vector3(side*(snake?2.00f:2.92f),.47f,.47f);
                var jaw=muzzle+new Vector3(side*(snake?1.53f:2.47f),.41f,-.39f);
                Tube(temple,cheek,snake?.69f:.93f,snake?.60f:.76f);
                Tube(cheek,jaw,snake?.60f:.83f,snake?.47f:.56f);
                if(!snake)
                {
                    var bend=temple+new Vector3(side*1.48f,-.62f,1.33f);
                    var tip=bend+new Vector3(side*.68f,-.74f,1.50f);
                    Tube(temple,bend,1.03f,.74f);
                    Tube(bend,tip,.73f,.26f);
                }
            }
            if(snake)
                Tube(crown+new Vector3(2.17f,-1f,-.66f),At(12.38f,8.29f,1.16f),.7f,.32f);
        }

        void Spine()
        {
            for(int i=0;i<4;i++)
            {
                float z=1.07f+i*.12f;
                var joint=At(3.09f+i*3.04f,11.36f-i*1.89f,z);
                Knot(joint,new(1.29f,1.43f,z));
                var fin=joint+new Vector3(.15f,-.64f,1.25f+i*.19f);
                Tube(joint,fin,1.05f,.27f);
                Tube(joint,joint+new Vector3(-.43f,1.59f,-.38f),.62f,.28f);
                if(i<3)
                    Tube(joint,At(4.94f+i*3.04f,10.42f-i*1.89f,z+.06f),.70f,.59f);
            }
        }

        void CurvedTail(bool snake)
        {
            Vector2[] path=snake
                ?new[]{new Vector2(2.21f,3.5f),new(6f,3.59f),new(9.25f,4.43f),new(11.74f,6.54f),
                    new(12.74f,8.13f),new(11.51f,10.20f),new(9.01f,11.39f),new(5.97f,11.86f),new(4.48f,10.52f)}
                :new[]{new Vector2(6.53f,3.32f),new(4.59f,4.29f),new(3.61f,6.24f),new(3.17f,8.68f),
                    new(4.23f,10.85f),new(6.26f,12.22f),new(8.60f,12.69f),new(11.12f,13.07f),new(12.67f,13.09f)};
            for(int i=0;i<path.Length-1;i++)
            {
                float radius=(snake?1.08f:1.24f)-i*.092f;
                var a=At(path[i].X,path[i].Y,radius);
                var b=At(path[i+1].X,path[i+1].Y,radius*.89f);
                Tube(a,b,radius*.78f,radius*.69f);
                Knot(a,new(radius,radius*1.10f,radius));
            }
        }

        void KneelingLeg()
        {
            var heel=At(8.88f,10.06f,1.19f);
            var shin=At(8.45f,7.14f,1.69f);
            var joint=At(9.37f,4.26f,2.19f);
            var hip=At(11.26f,2.74f,2.64f);
            Tube(heel,shin,1.21f,.89f);
            Tube(shin,joint,.91f,.82f);
            Tube(joint,hip,.91f,1.25f);
            Knot(hip,new(1.34f,1.24f,1.36f));
            for(int i=0;i<3;i++)
            {
                var toe=At(4.06f+i*.54f,9.71f+i*1.46f,.61f);
                Tube(heel,toe,.86f,.43f);
                Knot(toe,new(.68f,.62f,.61f));
            }
        }

        void RibCage()
        {
            for(int i=0;i<4;i++)
            {
                float x=3.23f+i*2.55f;
                var crest=At(x,3.01f+i*.45f,3.28f-i*.25f);
                var shoulder=At(x-.57f,6.30f,3.64f-i*.30f);
                var cheek=At(x-.42f,8.90f,2.19f-i*.17f);
                var toe=At(x+1.12f,12.23f-i*.19f,.63f);
                Tube(crest,shoulder,.71f,.84f);
                Tube(shoulder,cheek,.84f,.68f);
                Tube(cheek,toe,.68f,.40f);
                if(i<3)
                    Tube(toe,toe+new Vector3(1.35f,.11f,0),.42f,.37f);
            }
        }

        void Bat()
        {
            var torso=At(8.13f,9.55f,1.48f);
            Knot(torso,new(2.25f,2.06f,1.48f));
            Knot(At(8.06f,6.61f,2.34f),new(1.56f,1.41f,1.40f));
            for(int side=-1;side<=1;side+=2)
            {
                var shoulder=torso+new Vector3(side*1.06f,-.61f,.60f);
                var wing=At(8f+side*4.67f,6.41f,2.04f);
                var tip=At(8f+side*6.70f,6.86f,1.15f);
                var edge=At(8f+side*4.06f,11.29f,.69f);
                var bottom=At(8f+side*2.36f,11.61f,.39f);
                PickupVessel.ThinTriangle(faces,shoulder,wing,edge,.23f);
                PickupVessel.ThinTriangle(faces,wing,tip,edge,.22f);
                PickupVessel.ThinTriangle(faces,shoulder,edge,bottom,.22f);
                Tube(shoulder,wing,.61f,.42f);
                Tube(wing,tip,.42f,.25f);
                Tube(wing,edge,.37f,.14f);
                Tube(At(8f+side*.94f,6f,2.71f),At(8f+side*1.61f,4.01f,3.65f),.59f,.24f);
            }
        }

        void Frog()
        {
            var body=At(8.08f,8.62f,1.81f);
            Knot(body,new(2.52f,2.62f,1.72f));
            Knot(At(8.11f,5.24f,2.06f),new(2.02f,1.95f,1.63f));
            for(int side=-1;side<=1;side+=2)
            {
                var shoulder=body+new Vector3(side*1.20f,-1.31f,.18f);
                var knuckle=At(8f+side*3.78f,7.69f,.71f);
                Tube(shoulder,knuckle,.66f,.44f);
                var hip=body+new Vector3(side*1.32f,1.11f,-.61f);
                var knee=At(8f+side*3.57f,10.96f,1.05f);
                var ankle=At(8f+side*3.24f,13.61f,.46f);
                Tube(hip,knee,1.18f,.91f);
                Tube(knee,ankle,.85f,.46f);
                Tube(ankle,At(8f+side*4.67f,14.39f,.29f),.42f,.25f);
            }
        }

        void Tooth()
        {
            var basePoint=At(7.04f,12.99f,0);
            Turn(basePoint,3.43f,2.70f,new(0,.76f),new(.78f,1),new(2.32f,.72f));
            var root=At(6.66f,10.48f,1.93f);
            var bow=At(6.53f,6.78f,3.58f);
            var bend=At(8.51f,4.63f,4.79f);
            var point=At(11.64f,3.64f,5.21f);
            Tube(root,bow,2.13f,1.71f);
            Tube(bow,bend,1.71f,1.14f);
            Tube(bend,point,1.14f,.21f);
            Knot(bow,new(1.67f,1.44f,1.53f));
        }

        void Chip()
        {
            var a=At(6.30f,10.55f,.65f);
            var b=At(8.93f,8.95f,1.0f);
            Tube(a,b,.77f,.68f);
            Tube(b,At(10.71f,6.46f,1.45f),.68f,.32f);
            Tube(b,At(8.47f,12.01f,.46f),.55f,.30f);
        }
    }
}
