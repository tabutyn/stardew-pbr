using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class AquaticPickups
{
    internal static ForageForm Frame(int slot)=>slot switch
    {
        148=>ForageForm.Eel,149=>ForageForm.Octopus,151=>ForageForm.Squid,
        154=>ForageForm.SeaCucumber,155=>ForageForm.SuperCucumber,162=>ForageForm.LavaEel,
        715=>ForageForm.Lobster,716=>ForageForm.Crayfish,717=>ForageForm.Crab,
        720=>ForageForm.Shrimp,721=>ForageForm.Snail,722=>ForageForm.Periwinkle,
        798=>ForageForm.MidnightSquid,836=>ForageForm.Stingray,
        _=>ForageForm.None
    };

    readonly record struct Joint(Vector3 Center,float Radius,float Rise);

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        switch(art)
        {
            case ForageForm.Eel:Eel(false);break;
            case ForageForm.LavaEel:Eel(true);break;
            case ForageForm.SeaCucumber:Cucumber(false);break;
            case ForageForm.SuperCucumber:Cucumber(true);break;
            case ForageForm.Octopus:Cephalopod(false,false);break;
            case ForageForm.Squid:Cephalopod(true,false);break;
            case ForageForm.MidnightSquid:Cephalopod(true,true);break;
            case ForageForm.Lobster:Crustacean(false);break;
            case ForageForm.Crayfish:Crustacean(true);break;
            case ForageForm.Crab:Crab();break;
            case ForageForm.Shrimp:Shrimp();break;
            case ForageForm.Snail:Snail();break;
            case ForageForm.Periwinkle:Periwinkle();break;
            case ForageForm.Stingray:Stingray();break;
        }
        PlantGeometry.Seat(faces);
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        Joint J(float x,float row,float z,float r,float height)=>new(At(x,row,z),r,height);

        // A tube keeps one continuous skin through the bends. Adjacent
        // sections share a ring, so there are no seams or interior caps.
        void Tube(params Joint[] path)
        {
            const int sides=12;
            var rings=new Vector3[path.Length,sides];
            for(int j=0;j<path.Length;j++)
            {
                var k=path[j];
                var travel=path[Math.Min(j+1,path.Length-1)].Center-path[Math.Max(0,j-1)].Center;
                var across=Vector3.Normalize(Vector3.Cross(Vector3.UnitZ,travel));
                var up=Vector3.Cross(Vector3.Normalize(travel),across);
                for(int i=0;i<sides;i++)
                {
                    float t=Tau*i/sides;
                    rings[j,i]=k.Center+across*(k.Radius*Cos(t))+up*(k.Rise*Sin(t));
                }
            }
            int last=path.Length-1;
            for(int i=0;i<sides;i++)
            {
                int next=(i+1)%sides;
                for(int j=0;j<last;j++)
                    SpriteProfiles.Quad(faces,rings[j,i],rings[j,next],rings[j+1,next],rings[j+1,i]);
                PickupVessel.Cap(faces,path[0].Center,rings[0,next],rings[0,i]);
                PickupVessel.Cap(faces,path[last].Center,rings[last,i],rings[last,next]);
            }
        }

        void Eel(bool lava)
        {
            if(lava)
                Tube(J(13.62f,3.52f,2.27f,1.10f,.93f),J(10.85f,3.86f,2.37f,1.32f,1.07f),
                    J(9.29f,6.44f,1.99f,1.14f,.97f),J(5.17f,7.30f,1.70f,.98f,.94f),
                    J(2.30f,9.30f,1.32f,.83f,.87f),J(3.19f,12.18f,1.21f,.75f,.74f),
                    J(6.72f,13.61f,1.09f,.62f,.66f),J(11.08f,13.22f,.88f,.47f,.59f),
                    J(13.92f,12.0f,.66f,.35f,.39f),J(14.38f,9.93f,.57f,.10f,.21f));
            else
                Tube(J(12.87f,3.61f,2.0f,1.54f,1.20f),J(10.83f,4.63f,1.91f,1.12f,1.08f),
                    J(9.85f,6.71f,1.63f,1.02f,.92f),J(6.23f,7.22f,1.53f,.9f,.82f),
                    J(2.45f,8.75f,1.22f,.82f,.75f),J(2.92f,11.85f,1.11f,.64f,.65f),
                    J(6.26f,13.16f,.88f,.50f,.58f),J(10.32f,12.64f,.76f,.39f,.44f),
                    J(12.51f,11.49f,.65f,.16f,.28f));
        }

        void Cucumber(bool spined)
        {
            Tube(J(3.65f,12.19f,1.37f,1.31f,1.25f),J(5.6f,11.65f,2.22f,2.30f,2.21f),
                J(9.11f,9.57f,2.68f,2.81f,2.31f),J(11.07f,6.57f,2.88f,2.32f,2.23f),
                J(12.23f,3.74f,2.36f,1.59f,1.68f),J(10.9f,2.64f,2.0f,1.25f,1.06f));
            if(!spined)return;
            foreach(var (x,y,z) in new[]{(4.8f,11.6f,2.9f),(7.15f,11.4f,3.92f),(7.85f,8.76f,4.27f),
                (10.28f,8.97f,4.1f),(10.6f,5.17f,4.8f),(12.5f,5.85f,4.05f),(11.92f,3.1f,3.77f)})
                PlantGeometry.Lobe(faces,At(x,y,z),new(.74f,.79f,.64f));
        }

        void Cephalopod(bool squid,bool midnight)
        {
            if(!squid)
            {
                var throat=At(8.41f,8.91f,2.55f);
                PlantGeometry.Lobe(faces,At(10.92f,5.28f,3.92f),new(3.3f,2.76f,3.85f));
                for(int i=0;i<8;i++)
                {
                    float a=Tau*(i+.16f)/8,u=Cos(a),v=Sin(a);
                    var spread=new Vector3(u*4.32f,v*2.86f,-1.11f);
                    var reach=At(7.99f,11.38f,1.28f)+spread;
                    var hook=reach+new Vector3(-u*.64f,-v*.52f,.52f);
                    Tube(new(throat+new Vector3(u*.85f,v*.8f,0),.80f,.71f),
                        new(Vector3.Lerp(throat,reach,.58f),.67f,.59f),new(reach,.54f,.61f),
                        new(hook,.24f,.27f));
                }
                return;
            }

            float z=midnight?3.64f:3.32f;
            Tube(J(8.12f,9.72f,z,1.64f,1.67f),J(8.01f,8.02f,z+.32f,2.71f,2.44f),
                J(8.22f,5.53f,z+.54f,2.52f,2.76f),J(8.1f,3.10f,z+.38f,1.57f,1.89f),
                J(7.90f,1.72f,3.77f,.71f,.67f));
            foreach(float sign in new[]{-1f,1f})
            {
                Thin(At(8+sign*1.1f,3.42f,3.44f),At(8+sign*3.28f,5.74f,2.97f),At(8+sign*.64f,7.41f,2.82f),.28f);
                for(int i=0;i<4;i++)
                {
                    float x=8.04f+sign*(2.65f+i*1.05f);
                    Tube(J(8.05f+sign*(.49f+i*.20f),8.94f,2.78f,.61f,.57f),
                        J(x*.84f+1.29f,11.73f+i*.23f,1.19f,.51f,.42f),
                        J(x,13.16f-i*.40f,.63f,.38f,.35f),
                        J(x+sign*.61f,12.52f-i*.44f,.82f,.14f,.18f));
                }
            }
        }

        void Crustacean(bool crawfish)
        {
            float breadth=crawfish?1.76f:2.33f;
            Tube(J(3.21f,13.53f,.86f,.91f,.83f),J(5.10f,11.37f,1.28f,1.19f,1.17f),
                J(7.08f,9.74f,1.89f,breadth*.78f,1.66f),J(9.14f,7.93f,2.67f,breadth,2.31f),
                J(10.4f,6.51f,2.29f,breadth*.65f,1.77f));
            Thin(At(5.11f,11.82f,1.1f),At(2.50f,12.63f,.44f),At(2.82f,15.41f,.54f),.34f);
            Thin(At(5.04f,11.96f,1.12f),At(5.81f,14.09f,.58f),At(2.85f,15.41f,.59f),.32f);
            for(int i=0;i<3;i++)
            {
                foreach(float sign in new[]{-1f,1f})
                {
                    float x=8.12f-i*.94f,row=8.95f+i*.98f;
                    Tube(J(x,row,1.88f,.53f,.49f),J(x+sign*2.05f,row+sign*.47f,1.0f,.39f,.38f),
                        J(x+sign*2.68f,row+1.4f,.53f,.19f,.25f));
                }
            }
            Claw(At(9.77f,7.83f,2.44f),At(12.16f,9.19f,1.61f),At(13.78f,7.40f,2.09f),
                new(.32f,-.95f,0),crawfish?.72f:.94f);
            Claw(At(9.76f,7.25f,2.40f),At(8.50f,4.26f,1.50f),At(10.24f,2.64f,2.36f),
                new(.57f,-.82f,0),crawfish?.78f:1.17f);
        }

        void Crab()
        {
            var shell=At(7.99f,10.36f,2.98f);
            PlantGeometry.Lobe(faces,shell,new(4.42f,3.26f,2.45f));
            foreach(float sign in new[]{-1f,1f})
            {
                for(int i=0;i<4;i++)
                {
                    float row=8.96f+i*1.18f,x=7.99f+sign*(3.23f-i*.37f);
                    Tube(J(x,row,2.16f,.56f,.54f),J(x+sign*1.87f,row+.15f,.95f,.43f,.42f),
                        J(x+sign*2.16f,row+.94f,.48f,.21f,.22f));
                }
                Claw(shell+new Vector3(sign*2.51f,.08f,-1.18f),At(8+sign*5.53f,7.81f,1.64f),
                    At(8+sign*4.84f,4.31f,2.46f),new(-sign*.31f,-.95f,0),1.03f);
            }
        }

        void Claw(Vector3 stem,Vector3 elbow,Vector3 palm,Vector3 along,float scale)
        {
            Tube(new(stem,.63f*scale,.58f*scale),new(elbow,.60f*scale,.52f*scale),
                new(palm,.76f*scale,.69f*scale));
            PlantGeometry.Lobe(faces,palm,new Vector3(1.33f,1.13f,.83f)*scale);
            var side=Vector3.Normalize(Vector3.Cross(Vector3.UnitZ,along));
            for(int sign=-1;sign<=1;sign+=2)
                Tube(new(palm+side*sign*scale*.71f,.51f*scale,.51f*scale),
                    new(palm+(along+side*sign*.91f)*scale,.39f*scale,.37f*scale),
                    new(palm+(along*1.83f+side*sign*.49f)*scale,.17f*scale,.18f*scale));
        }

        void Shrimp()
        {
            Tube(J(4.78f,12.94f,.82f,.55f,.53f),J(3.3f,10.04f,1.05f,.84f,.72f),
                J(3.36f,7.92f,1.44f,1.23f,1.28f),J(5.39f,5.66f,1.94f,1.62f,1.52f),
                J(8.09f,4.91f,2.04f,1.57f,1.65f),J(10.70f,5.62f,1.53f,1.0f,1.07f));
            Thin(At(4.34f,12.06f,.77f),At(6.72f,13.48f,.58f),At(5.64f,15.0f,.23f),.23f);
            foreach(float sign in new[]{-1f,1f})
                Tube(J(9.55f,5.47f,1.93f,.23f,.22f),J(11.73f,5.39f+sign*.75f,1.44f,.17f,.15f),
                    J(14.1f,5.45f+sign*1.15f,.96f,.065f,.08f));
            for(int i=0;i<4;i++)
                Tube(J(5.82f+i*1.09f,6.62f+i*.12f,1.1f,.25f,.21f),
                    J(7.25f+i*.79f,8.06f+i*.57f,.55f,.16f,.13f),
                    J(6.38f+i*.92f,9.56f+i*.42f,.23f,.08f,.08f));
        }

        void Snail()
        {
            var foot=At(8.64f,12.92f,0);
            PickupVessel.Turn(faces,foot,5.69f,2.04f,18,false,new(0,.78f),new(.47f,1),new(1.24f,.91f),new(1.79f,.73f));
            PlantGeometry.Lobe(faces,At(7.02f,9.23f,3.55f),new(3.58f,3.53f,3.21f));
            PlantGeometry.Lobe(faces,At(12.58f,10.66f,1.96f),new(1.36f,1.20f,1.17f));
            foreach(float off in new[]{-.42f,.57f})
                Tube(J(12.60f+off,10.32f,2.45f,.26f,.26f),
                    J(13.66f+off,8.82f,3.01f,.18f,.19f),J(14.10f+off,7.67f,3.45f,.21f,.21f));
        }

        void Periwinkle()
        {
            var rim=At(4.93f,12.29f,1.45f);
            var tip=At(11.75f,4.06f,1.23f);
            float length=Vector3.Distance(rim,tip);
            // The final inward ring traces the dark opening in the shell.
            PickupVessel.Bottle(faces,tip,rim,2.40f,1.88f,new Ring(0,.24f),
                new Ring(length*.19f,.49f),new Ring(length*.39f,.77f),
                new Ring(length*.65f,.91f),new Ring(length*.84f,1),
                new Ring(length*.97f,.90f),new Ring(length,.68f),new Ring(length*.88f,.54f));
        }

        void Stingray()
        {
            var topSide=At(8.22f,8.34f,2.34f);
            var baseSide=At(8.22f,8.34f,.40f);
            Vector3[] wing={At(8.51f,3.16f,.61f),At(12.72f,3.81f,.49f),At(14.69f,6.52f,.48f),
                At(12.52f,11.14f,.57f),At(10.19f,13.42f,.48f),At(5.31f,12.06f,.44f),
                At(2.22f,8.37f,.40f),At(2.18f,4.54f,.46f)};
            for(int i=0;i<wing.Length;i++)
            {
                int next=(i+1)%wing.Length;
                PickupVessel.Cap(faces,topSide,wing[i],wing[next]);
                PickupVessel.Cap(faces,baseSide,wing[next],wing[i]);
            }
            Tube(J(6.4f,11.84f,.89f,.61f,.51f),J(4.59f,13.17f,.73f,.39f,.36f),
                J(2.07f,14.92f,.41f,.26f,.28f),J(.81f,15.56f,.24f,.12f,.12f));
        }

        void Thin(Vector3 a,Vector3 b,Vector3 c,float thickness)=>PickupVessel.ThinTriangle(faces,a,b,c,thickness);

    }

}
