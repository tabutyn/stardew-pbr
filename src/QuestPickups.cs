using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class QuestPickups
{
    internal static ForageForm Frame(int slot)=>slot switch
    {
        71=>ForageForm.TrimmedShorts,191=>ForageForm.OrnateNecklace,742=>ForageForm.LostBracelet,
        788=>ForageForm.LostAxe,789=>ForageForm.PurpleShorts,790=>ForageForm.BerryBasket,
        791=>ForageForm.GoldenCoconut,864=>ForageForm.WarMemento,865=>ForageForm.TomatoSalt,
        866=>ForageForm.ValleyRose,867=>ForageForm.RemoteControl,868=>ForageForm.ArcticShard,
        869=>ForageForm.WrigglingWorm,870=>ForageForm.PirateLocket,875=>ForageForm.Ectoplasm,
        876=>ForageForm.PrismaticJelly,897=>ForageForm.MissingStocklist,_=>ForageForm.None
    };

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        var foot=At(8,12.81f,0);
        switch(art)
        {
            case ForageForm.TrimmedShorts:Shorts(true);break;
            case ForageForm.PurpleShorts:Shorts(false);break;
            case ForageForm.OrnateNecklace:Necklace(false);break;
            case ForageForm.PirateLocket:Necklace(true);break;
            case ForageForm.LostBracelet:Bracelet();break;
            case ForageForm.LostAxe:Axe();break;
            case ForageForm.BerryBasket:Basket();break;
            case ForageForm.GoldenCoconut:Coconut();break;
            case ForageForm.WarMemento:Paper(false);break;
            case ForageForm.MissingStocklist:Paper(true);break;
            case ForageForm.TomatoSalt:Jar(false);break;
            case ForageForm.PrismaticJelly:Jar(true);break;
            case ForageForm.ValleyRose:Rose();break;
            case ForageForm.RemoteControl:Remote();break;
            case ForageForm.ArcticShard:Shard();break;
            case ForageForm.WrigglingWorm:Worm();break;
            case ForageForm.Ectoplasm:Ectoplasm();break;
        }
        PlantGeometry.Seat(faces);
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        void Turn(Vector3 p,float rx,float ry,bool square,params Ring[] rings)=>
            PickupVessel.Turn(faces,p,rx,ry,20,square,rings);

        void Stick(Vector3 a,Vector3 b,float start,float end)=>
            PickupVessel.Bottle(faces,a,b,start,start*.86f,new Ring(0,1),new Ring(Vector3.Distance(a,b),end/start));

        void Cloth(Vector3[] hem,Vector3 crown,float thickness)
        {
            for(int i=0;i<hem.Length;i++)
                PickupVessel.ThinTriangle(faces,crown,hem[i],hem[(i+1)%hem.Length],thickness);
        }

        void Shorts(bool trimmed)
        {
            var waistA=At(3.38f,4.36f,1.07f);
            var waistB=At(6.33f,2.18f,1.52f);
            var waistC=At(14.03f,5.80f,1.22f);
            var waistD=At(14.69f,9.22f,1.07f);
            var seam=At(8.61f,9.33f,1.14f);
            Cloth(new[]{waistA,waistB,waistC,waistD,seam},At(8.19f,5.54f,2.02f),.34f);
            Cloth(new[]{waistA,seam,At(6.54f,10.0f,.77f),At(5.54f,13.2f,.31f),At(1.65f,9.48f,.43f)},
                At(4.37f,9.21f,1.09f),.37f);
            Cloth(new[]{seam,waistD,At(11.36f,15.23f,.58f),At(7.52f,12.61f,.45f)},
                At(10.30f,11.21f,1.32f),.37f);
            if(!trimmed)return;
            Stick(waistB,waistC,.32f,.30f);
            Stick(At(11.36f,15.23f,.59f),At(7.52f,12.61f,.45f),.26f,.26f);
        }

        void Necklace(bool locket)
        {
            var center=At(locket?8.77f:8.0f,locket?8.75f:8.09f,.69f);
            PickupVessel.Loop(faces,center,new(5.69f,0,0),new(0,3.78f,.31f),locket?.36f:.50f,0,Tau);
            var point=At(locket?3.64f:7.83f,locket?12.89f:13.27f,0);
            Turn(point,locket?2.22f:1.63f,locket?1.88f:1.39f,false,new(0,.66f),
                new(.44f,.94f),new(1.0f,1),new(1.64f,.78f),new(1.93f,.44f));
        }

        void Bracelet()
        {
            var center=At(9.55f,4.15f,.72f);
            PickupVessel.Loop(faces,center,new(2.71f,0,0),new(0,2.18f,.32f),.54f);
            PlantGeometry.Lobe(faces,At(11.92f,3.48f,1.31f),new(.90f,.70f,.60f));
        }

        void Axe()
        {
            var end=At(2.03f,14.88f,.63f);
            var socket=At(11.39f,4.83f,2.05f);
            var grip=At(6.62f,9.69f,1.44f);
            Stick(end,grip,.67f,.78f);
            Stick(grip,socket,.78f,.90f);
            var core=At(12.28f,6.62f,2.04f);
            Cloth(new[]{At(11.19f,3.96f,1.99f),At(14.14f,4.77f,2.13f),At(14.65f,7.42f,1.74f),
                At(12.87f,9.25f,1.33f),At(10.89f,7.44f,1.49f)},core,1.34f);
        }

        void Basket()
        {
            Turn(foot,7.22f,4.94f,false,new(0,.58f),new(.81f,.72f),new(3.49f,.91f),
                new(5.67f,.98f),new(6.34f,1),new(6.69f,.96f),new(6.69f,.77f),
                new(6.04f,.72f),new(1.69f,.60f));
            for(int i=0;i<10;i++)
            {
                float a=Tau*(i+.18f)/10;
                var end=foot+new Vector3(4.54f*Cos(a),3.11f*Sin(a),.74f);
                var rim=foot+new Vector3(6.69f*Cos(a),4.52f*Sin(a),6.32f);
                Stick(end,rim,.39f,.44f);
            }
        }

        void Coconut()
        {
            Turn(foot,5.89f,4.28f,false,new(0,.56f),new(.95f,.82f),new(3.16f,1),
                new(5.19f,.95f),new(6.79f,.78f),new(7.55f,.49f),new(7.83f,.24f));
            for(int i=0;i<3;i++)
            {
                float a=Tau*(i+.14f)/3;
                Turn(foot+new Vector3(1.27f*Cos(a),1.14f*Sin(a),7.26f),.74f,.69f,false,
                    new(0,.82f),new(.43f,1),new(.63f,.66f));
            }
        }

        void Paper(bool rolled)
        {
            var topLeft=At(rolled?2.52f:3.65f,2.2f,rolled?.94f:.36f);
            var topRight=At(rolled?13.47f:11.86f,3.48f,.51f);
            var frontRight=At(13.75f,13.61f,.38f);
            var frontLeft=At(2.24f,14.29f,.31f);
            Cloth(new[]{topLeft,topRight,frontRight,frontLeft},At(8.55f,7.53f,rolled?.73f:.69f),.27f);
            if(rolled)
            {
                Stick(topLeft,topRight,.81f,.57f);
                Stick(frontLeft,frontRight,.64f,.78f);
            }
            else
                Cloth(new[]{At(11.34f,11.61f,.49f),frontRight,At(10.72f,14.13f,.47f)},At(11.63f,13.04f,.76f),.21f);
        }

        void Jar(bool jelly)
        {
            Turn(foot,jelly?5.19f:5.71f,jelly?4.06f:4.14f,false,new(0,.70f),new(.86f,.87f),
                new(2.40f,1),new(jelly?7.14f:5.15f,.96f),new(jelly?7.92f:5.74f,.81f),new(jelly?8.62f:6.19f,.75f));
            float lid=jelly?8.30f:5.85f;
            Turn(foot,5.28f,4.09f,false,new(lid,.82f),new(lid+.41f,1),
                new(lid+1.12f,.97f),new(lid+1.49f,.87f));
        }

        void Rose()
        {
            var a=At(2.95f,13.34f,.48f);var b=At(6.89f,9.09f,1.12f);var bud=At(10.59f,4.55f,2.92f);
            Stick(a,b,.54f,.52f);
            Stick(b,bud,.52f,.58f);
            PlantGeometry.Blade(faces,b,At(3.86f,7.82f,1.42f),1.26f,.62f);
            PlantGeometry.Blade(faces,b,At(9.83f,10.44f,1.43f),.95f,.62f);
            PlantGeometry.Lobe(faces,bud,new(2.72f,2.21f,2.42f));
            for(int i=0;i<6;i++)
            {
                float a0=Tau*(i+.17f)/6;
                var petal=bud+new Vector3(Cos(a0)*1.72f,Sin(a0)*1.37f,.34f);
                PlantGeometry.Lobe(faces,petal,new(1.29f,1.11f,1.36f));
            }
        }

        void Remote()
        {
            var a=At(3.08f,13.21f,.74f);
            var b=At(12.44f,3.62f,.89f);
            var along=Vector3.Normalize(b-a);
            var across=Vector3.Normalize(Vector3.Cross(Vector3.UnitZ,along));
            var x=a+across*2.27f;var y=b+across*2.27f;
            var z=b-across*2.27f;var w=a-across*2.27f;
            Cloth(new[]{x,y,z,w},Vector3.Lerp(a,b,.47f)+Vector3.UnitZ*.16f,1.44f);
            for(int i=0;i<5;i++)
            foreach(float side in new[]{-.80f,.83f})
            {
                var key=Vector3.Lerp(a,b,.22f+i*.14f)+across*side+Vector3.UnitZ*.88f;
                PlantGeometry.Lobe(faces,key,new(.58f,.53f,.27f));
            }
        }

        void Shard()
        {
            Turn(foot,3.18f,2.43f,false,new(0,.64f),new(.66f,.96f),new(1.79f,1),new(2.61f,.73f));
            for(int i=0;i<7;i++)
            {
                float a=Tau*(i+.19f)/7;
                var root=foot+new Vector3(Cos(a)*1.28f,Sin(a)*1.07f,1.43f);
                var tip=root+new Vector3(4.36f*Cos(a),3.34f*Sin(a),2.51f+(i%3)*.92f);
                Stick(root,tip,1.17f,.21f);
            }
            Stick(foot+new Vector3(.11f,-.41f,1.5f),At(8.94f,2.64f,7.32f),1.56f,.29f);
        }

        void Worm()
        {
            var bend=new[]{At(12.14f,3.99f,1.15f),At(8.08f,2.83f,1.64f),At(5.72f,4.62f,1.42f),
                At(8.78f,6.82f,1.25f),At(11.34f,8.95f,1.06f),At(10.70f,11.43f,.82f),
                At(8.02f,13.20f,.71f),At(4.12f,13.40f,.68f),At(2.72f,11.55f,.71f)};
            for(int i=0;i<bend.Length-1;i++)Stick(bend[i],bend[i+1],.65f-i*.043f,.61f-i*.049f);
        }

        void Ectoplasm()
        {
            PlantGeometry.Lobe(faces,foot+new Vector3(.19f,-.24f,1.61f),new(3.68f,2.99f,1.61f));
            int haze=faces.Count;
            for(int i=0;i<8;i++)
            {
                float a=Tau*(i+.14f)/8;
                PlantGeometry.Lobe(faces,foot+new Vector3(Cos(a)*4.27f,Sin(a)*3.41f,2.10f+i%3*.49f),
                    new(2.13f,1.48f,1.76f));
            }
            for(int i=haze;i<faces.Count;i++)faces[i]=faces[i] with {CastsShadow=false};
        }
    }
}
