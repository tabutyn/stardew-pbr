using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class TradeMaterials
{
    internal static ForageForm Frame(int slot)=>slot switch
    {
        166=>ForageForm.TradeChest,245=>ForageForm.SugarBowl,246=>ForageForm.FlourSack,
        275=>ForageForm.ArtifactTrove,341=>ForageForm.TeaSet,423=>ForageForm.RicePackage,
        787=>ForageForm.BatteryPack,803=>ForageForm.IridiumMilk,805=>ForageForm.TreeFertilizer,
        809=>ForageForm.MovieTicket,913=>ForageForm.Enricher,915=>ForageForm.PressureNozzle,
        917=>ForageForm.QiSeasoning,_=>ForageForm.None
    };

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        var foot=At(8.0f,12.78f,0);
        switch(art)
        {
            case ForageForm.TradeChest:Treasure();break;
            case ForageForm.ArtifactTrove:Trove();break;
            case ForageForm.TeaSet:TeaSet();break;
            case ForageForm.StardropTea:Cup(foot,5.57f,4.27f,6.59f,true);break;
            case ForageForm.SugarBowl:Cup(foot,6.07f,4.40f,5.58f,false);break;
            case ForageForm.FlourSack:Sack(false);break;
            case ForageForm.TreeFertilizer:Sack(true);break;
            case ForageForm.RicePackage:Packet();break;
            case ForageForm.BatteryPack:Battery();break;
            case ForageForm.IridiumMilk:Milk();break;
            case ForageForm.MovieTicket:Paper(0);break;
            case ForageForm.PrizeTicket:Paper(1);break;
            case ForageForm.PetLicense:Paper(2);break;
            case ForageForm.Enricher:Attachment(false);break;
            case ForageForm.PressureNozzle:Attachment(true);break;
            case ForageForm.QiSeasoning:Seasoning();break;
            case ForageForm.MysticSyrup:Bottle(6.99f,4.61f,5.92f,false);break;
            case ForageForm.Raisins:Raisins();break;
            case ForageForm.DriedFruit:Bottle(5.64f,4.07f,7.38f,true);break;
            case ForageForm.DriedMushrooms:Bottle(6.12f,4.23f,6.70f,false);break;
            case ForageForm.GoldCoin:Coin();break;
            case ForageForm.MysteryBox:Box(false);break;
            case ForageForm.GoldenMysteryBox:Box(true);break;
            case ForageForm.ButterflyPowder:Powder();break;
            case ForageForm.TroutDerbyTag:Tag();break;
            case ForageForm.GoldenAnimalCracker:Cracker();break;
        }
        PlantGeometry.Seat(faces);
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        void Turn(Vector3 at,float rx,float ry,bool square,params Ring[] rings)=>
            PickupVessel.Turn(faces,at,rx,ry,20,square,rings);

        void Stick(Vector3 start,Vector3 tip,float r,float t)=>
            PickupVessel.Bottle(faces,start,tip,r,r*.85f,new Ring(0,1),new Ring(Vector3.Distance(start,tip),t/r));

        void Treasure()
        {
            Turn(foot,7.1f,4.77f,true,new(0,.79f),new(.57f,.94f),new(3.09f,1),new(3.49f,.95f),
                new(3.48f,.80f),new(1.57f,.66f));
            for(int i=0;i<7;i++)
            {
                float angle=Tau*(i+.19f)/7;
                Turn(foot+new Vector3(4.12f*Cos(angle),3.03f*Sin(angle),1.83f+(i%3)*.52f),
                    1.46f,1.21f,false,new(0,.75f),new(.37f,1),new(.74f,.86f));
            }
            var hinge=foot+new Vector3(0,-4.03f,3.23f);
            var outer=hinge+new Vector3(0,.73f,5.17f);
            var a=hinge-Vector3.UnitX*6.64f;var b=hinge+Vector3.UnitX*6.64f;
            var c=outer+Vector3.UnitX*5.99f;var d=outer-Vector3.UnitX*5.99f;
            PickupVessel.ThinTriangle(faces,a,b,c,.76f);
            PickupVessel.ThinTriangle(faces,a,c,d,.76f);
        }

        void Trove()
        {
            Turn(foot,6.96f,4.68f,false,new(0,.70f),new(.86f,.87f),new(2.70f,1),
                new(5.43f,.96f),new(6.22f,.85f),new(6.42f,.87f),new(6.58f,.76f),new(6.58f,.68f),new(5.39f,.64f));
            foreach(float x in new[]{-4.36f,-.25f,3.75f})
                PlantGeometry.Lobe(faces,foot+new Vector3(x,3.71f,3.23f+Abs(x)*.27f),new(1.10f,.78f,.91f));
        }

        void Cup(Vector3 at,float w,float d,float h,bool handle)
        {
            Turn(at,w,d,false,new(0,.57f),new(.43f,.76f),new(h*.44f,.91f),new(h-.28f,1),
                new(h,.96f),new(h,.79f),new(h-1.57f,.74f),new(h-2.01f,.67f));
            if(handle)PickupVessel.Handle(faces,at+new Vector3(w*.89f,0,h*.62f),1.84f,1.80f,.45f);
        }

        void TeaSet()
        {
            Turn(foot,7.13f,4.88f,false,new(0,.78f),new(.35f,.96f),new(.87f,1),new(1.12f,.87f),new(.64f,.78f));
            var kettle=foot+new Vector3(1.89f,-.49f,.61f);
            Turn(kettle,3.47f,2.94f,false,new(0,.60f),new(.68f,.86f),
                new(2.29f,1),new(3.78f,.87f),new(4.25f,.62f),new(4.55f,.68f));
            Turn(kettle,1.19f,.92f,false,new(4.42f,.74f),new(4.94f,.95f),new(5.13f,.73f));
            Stick(kettle+new Vector3(2.23f,.19f,2.13f),kettle+new Vector3(4.13f,.70f,3.58f),.81f,.43f);
            PickupVessel.Handle(faces,kettle+new Vector3(-2.77f,-.22f,2.96f),1.35f,1.62f,.47f);
            Cup(foot+new Vector3(-2.96f,1.68f,.68f),1.71f,1.49f,2.27f,true);
        }

        void Sack(bool fertilizer)
        {
            Turn(foot,fertilizer?6.02f:5.48f,fertilizer?4.36f:3.97f,true,new(0,.73f),new(.57f,.91f),
                new(2.48f,1),new(5.79f,.95f),new(6.88f,.82f),new(7.32f,.65f),new(7.87f,.50f));
            Stick(foot+new Vector3(-3.51f,-.32f,7.34f),foot+new Vector3(3.11f,-.25f,7.63f),.58f,.46f);
        }

        void Packet()
        {
            Turn(foot,4.79f,3.39f,true,new(0,.81f),new(.77f,1),new(6.14f,.97f),new(7.18f,.8f),new(7.52f,.68f));
            Turn(foot,4.62f,3.28f,true,new(6.81f,.91f),new(7.45f,1),new(7.78f,.89f));
        }

        void Battery()
        {
            var a=At(3.84f,12.43f,1.80f);
            var b=At(12.42f,3.81f,2.04f);
            float length=Vector3.Distance(a,b);
            PickupVessel.Bottle(faces,a,b,2.55f,2.22f,new Ring(0,.74f),new Ring(.68f,.98f),
                new Ring(length*.84f,1),new Ring(length*.96f,.89f),new Ring(length,.76f));
            var terminal=b+Vector3.Normalize(b-a)*.67f;
            Stick(b,terminal,1.05f,.94f);
        }

        void Milk()
        {
            Turn(foot,5.83f,4.23f,true,new(0,.74f),new(.69f,.92f),new(2.20f,1),
                new(6.32f,.96f),new(7.43f,.81f),new(7.72f,.68f),new(8.83f,.64f));
            Turn(foot,4.12f,3.31f,true,new(8.11f,.86f),new(8.72f,1),new(9.77f,.91f),new(10.03f,.76f));
        }

        void Paper(int type)
        {
            var a=At(type==1?2.73f:2.33f,type==1?11.11f:3.26f,.52f);
            var b=At(type==1?10.78f:13.62f,type==1?2.83f:3.21f,.66f);
            var c=At(type==1?14.44f:13.55f,type==1?6.17f:13.24f,.30f);
            var d=At(type==1?6.16f:2.48f,type==1?14.46f:13.13f,.38f);
            var at=Vector3.Lerp(a,c,.51f)+Vector3.UnitZ*.22f;
            PickupVessel.ThinTriangle(faces,at,a,b,.23f);
            PickupVessel.ThinTriangle(faces,at,b,c,.23f);
            PickupVessel.ThinTriangle(faces,at,c,d,.23f);
            PickupVessel.ThinTriangle(faces,at,d,a,.23f);
        }

        void Attachment(bool nozzle)
        {
            var at=nozzle?At(8.43f,12.05f,0):foot;
            Turn(at,nozzle?4.92f:3.53f,nozzle?3.60f:2.55f,
                false,new(0,.76f),new(.52f,.98f),new(1.91f,1),new(2.49f,.89f),
                new(4.92f,nozzle?.87f:.70f),new(5.59f,.91f),new(5.84f,.70f),new(4.54f,.61f),new(3.12f,.57f));
            if(nozzle)
                Stick(at+new Vector3(-3.23f,0,3.49f),at+new Vector3(-5.05f,.65f,3.81f),.7f,.62f);
        }

        void Seasoning()
        {
            SmallFlask(At(4.82f,13.04f,0),2.63f,2.06f,5.24f);
            SmallFlask(At(9.50f,12.39f,0),2.59f,2.18f,6.37f);
            SmallFlask(At(6.44f,8.86f,0),2.01f,1.83f,7.56f);
        }

        void SmallFlask(Vector3 at,float w,float d,float h)
        {
            Turn(at,w,d,false,new(0,.67f),new(.61f,.93f),new(h*.41f,1),new(h*.67f,.84f),new(h*.79f,.38f));
            Turn(at,w*.46f,d*.46f,false,new(h*.74f,.80f),new(h*.87f,1),new(h,.83f));
        }

        void Bottle(float w,float d,float h,bool square)
        {
            Turn(foot,w,d,square,new(0,.67f),new(.72f,.87f),new(h*.42f,1),
                new(h*.75f,.92f),new(h*.90f,.62f),new(h,.50f));
            Turn(foot,w*.54f,d*.59f,square,new(h-.19f,.85f),new(h+.33f,1),
                new(h+1.04f,.94f),new(h+1.36f,.75f));
        }

        void Raisins()
        {
            Turn(foot,5.86f,4.23f,true,new(0,.76f),new(1.29f,.94f),new(2.78f,1),new(5.43f,.94f),
                new(6.85f,.76f),new(7.26f,.65f));
            Stick(foot+new Vector3(-3.91f,-.47f,6.93f),foot+new Vector3(3.62f,-.27f,7.27f),.61f,.49f);
        }

        void Coin()
        {
            Turn(At(8.06f,10.95f,0),3.86f,3.70f,false,new(0,.90f),new(.31f,1),
                new(.84f,1),new(1.11f,.88f),new(1.09f,.77f),new(.93f,.73f));
        }

        void Box(bool gold)
        {
            Turn(foot,6.79f,4.98f,true,new(0,.83f),new(.53f,.94f),new(6.93f,1),new(7.48f,.96f));
            Turn(foot,7.03f,5.16f,true,new(7.03f,.94f),new(7.44f,1),new(8.37f,.96f),new(8.66f,.85f));
            if(gold)Stick(foot+new Vector3(-2.19f,4.16f,5.74f),foot+new Vector3(2.19f,4.14f,5.75f),.41f,.42f);
        }

        void Powder()
        {
            Turn(foot,5.95f,4.52f,true,new(0,.72f),new(.82f,.89f),new(4.18f,1),
                new(6.13f,.91f),new(7.16f,.63f),new(7.38f,.51f));
            PickupVessel.Handle(faces,foot+new Vector3(0,.02f,8.66f),2.23f,1.52f,.43f);
        }

        void Tag()
        {
            var a=At(4.10f,6.83f,.53f);var b=At(10.94f,6.89f,.69f);var c=At(13.78f,11.18f,.68f);
            var d=At(9.37f,13.75f,.46f);var e=At(4.84f,11.72f,.28f);
            var at=At(8.36f,8.99f,.77f);
            PickupVessel.ThinTriangle(faces,at,a,b,.61f);
            PickupVessel.ThinTriangle(faces,at,b,c,.61f);
            PickupVessel.ThinTriangle(faces,at,c,d,.61f);
            PickupVessel.ThinTriangle(faces,at,d,e,.61f);
            PickupVessel.ThinTriangle(faces,at,e,a,.61f);
            PickupVessel.Loop(faces,At(3.5f,4.09f,1.12f),new(1.51f,0,0),new(0,1.13f,.31f),.38f);
        }

        void Cracker()
        {
            var body=At(9.0f,8.23f,1.34f);
            PlantGeometry.Lobe(faces,body,new(4.36f,2.53f,1.13f));
            PlantGeometry.Lobe(faces,At(4.36f,6.14f,1.43f),new(1.92f,1.47f,1.06f));
            foreach(var (x,y) in new[]{(5.48f,11.67f),(7.09f,12.76f),(10.97f,11.86f),(12.62f,12.32f)})
            {
                var leg=At(x,y,.61f);
                Stick(body+new Vector3((x-9)*.75f,.68f,-.24f),leg,.61f,.58f);
            }
        }
    }
}
