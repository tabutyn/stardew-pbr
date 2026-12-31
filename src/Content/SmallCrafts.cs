using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class SmallCrafts
{
    internal static ForageForm Frame(int slot)=>slot switch
    {
        261 or 688 or 689 or 690 or 886=>ForageForm.WarpTotem,
        286=>ForageForm.CherryBomb,287=>ForageForm.Bomb,288=>ForageForm.MegaBomb,
        326=>ForageForm.TranslationGuide,349=>ForageForm.EnergyTonic,351=>ForageForm.MuscleRemedy,
        403=>ForageForm.FieldSnack,434=>ForageForm.Stardrop,461=>ForageForm.DecorativePot,
        681=>ForageForm.RainTotem,746=>ForageForm.PumpkinLantern,874=>ForageForm.BugSteak,
        879=>ForageForm.MonsterMusk,891=>ForageForm.MushroomTreeSeed,
        893 or 894 or 895=>ForageForm.Firework,896=>ForageForm.GalaxySoul,
        911=>ForageForm.HorseFlute,922=>ForageForm.IceCrate,923=>ForageForm.LatchedCrate,
        924=>ForageForm.BoardedCrate,926=>ForageForm.CookoutKit,
        _=>ForageForm.None
    };

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        var foot=At(8.03f,12.65f,0);
        switch(art)
        {
            case ForageForm.WarpTotem:Totem(false,false);break;
            case ForageForm.RainTotem:Totem(true,false);break;
            case ForageForm.TreasureTotem:Totem(false,true);break;
            case ForageForm.CherryBomb:CartoonBomb(2.55f,2.15f,3.65f);break;
            case ForageForm.Bomb:CartoonBomb(4.93f,3.99f,6.84f);break;
            case ForageForm.MegaBomb:CartoonBomb(6.83f,5.14f,7.92f);break;
            case ForageForm.TranslationGuide:Book();break;
            case ForageForm.EnergyTonic:Medicine(false);break;
            case ForageForm.MuscleRemedy:Medicine(true);break;
            case ForageForm.FieldSnack:Snack(false);break;
            case ForageForm.BugSteak:Snack(true);break;
            case ForageForm.Stardrop:Star();break;
            case ForageForm.DecorativePot:Pot();break;
            case ForageForm.PumpkinLantern:Lantern();break;
            case ForageForm.MonsterMusk:Musk();break;
            case ForageForm.MushroomTreeSeed:Seed();break;
            case ForageForm.Firework:Rocket();break;
            case ForageForm.GalaxySoul:Soul();break;
            case ForageForm.HorseFlute:Flute();break;
            case ForageForm.IceCrate:Crate(0);break;
            case ForageForm.LatchedCrate:Crate(1);break;
            case ForageForm.BoardedCrate:Crate(2);break;
            case ForageForm.CookoutKit:Pack(false);break;
            case ForageForm.TentKit:Pack(true);break;
        }
        PlantGeometry.Seat(faces);
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        void Turn(Vector3 point,float rx,float ry,bool square,params Ring[] rings)=>
            PickupVessel.Turn(faces,point,rx,ry,20,square,rings);

        void Stick(Vector3 a,Vector3 b,float start,float tip)=>
            PickupVessel.Bottle(faces,a,b,start,start*.86f,new Ring(0,1),new Ring(Vector3.Distance(a,b),tip/start));

        void Totem(bool rain,bool treasure)
        {
            Turn(foot,6.13f,4.39f,true,new(0,.66f),new(.74f,.84f),new(1.90f,1),new(2.48f,.91f));
            Turn(foot,3.60f,2.77f,true,new(2.1f,.77f),new(3.53f,.99f),new(5.68f,1),
                new(8.42f,.93f),new(9.92f,.72f),new(10.57f,.60f));
            var face=foot+new Vector3(0,1.43f,7.42f);
            Turn(face,1.72f,1.41f,true,new(-.61f,.77f),new(.51f,1),new(1.41f,.87f));
            foreach(float side in new[]{-1f,1f})
            {
                var at=foot+new Vector3(3.32f*side,-.19f,6.33f);
                var edge=foot+new Vector3(6.14f*side,-.37f,7.41f);
                Stick(at,edge,1.03f,1.12f);
                if(rain)
                    Stick(at+new Vector3(0,.14f,-2.37f),edge+new Vector3(-side*.96f,.15f,-2.74f),.74f,.63f);
                else
                    PlantGeometry.Lobe(faces,foot+new Vector3(4.31f*side,1.35f,1.69f),new(1.69f,1.33f,1.11f));
            }
            if(treasure)
                for(int i=0;i<5;i++)
                {
                    float angle=Tau*(i+.35f)/5;
                    Turn(foot+new Vector3(4.75f*Cos(angle),3.20f*Sin(angle),.14f),1.19f,1.03f,true,
                        new(0,.88f),new(.46f,1),new(1.20f+(i%3)*.37f,.70f));
                }
        }

        void CartoonBomb(float rx,float ry,float h)
        {
            Turn(foot,rx,ry,false,new(0,.58f),new(.15f*h,.84f),new(.38f*h,.99f),
                new(.57f*h,1),new(.76f*h,.89f),new(.91f*h,.67f),new(h,.32f));
            Turn(foot,rx*.31f,ry*.35f,false,new(h-.31f,.78f),new(h+.10f,1),new(h+.43f,.89f));
            var wick=foot+new Vector3(-.14f,-.37f,h+.39f);
            var bend=wick+new Vector3(-rx*.17f,-.10f,1.40f);
            Stick(wick,bend,.28f,.26f);
            Stick(bend,bend+new Vector3(-rx*.30f,.45f,.51f),.26f,.21f);
        }

        void Book()
        {
            var corner=At(7.99f,12.41f,0);
            Turn(corner,5.70f,4.14f,true,new(0,.91f),new(.48f,1),new(.82f,.98f));
            Turn(corner,5.38f,3.88f,true,new(.70f,.98f),new(2.67f,1),new(2.87f,.95f));
            Turn(corner,5.73f,4.23f,true,new(2.67f,.97f),new(3.12f,1),new(3.46f,.92f));
            Stick(corner+new Vector3(-5.27f,-3.64f,1.64f),corner+new Vector3(-5.23f,3.78f,1.65f),.92f,.91f);
        }

        void Medicine(bool muscle)
        {
            Turn(foot,muscle?4.58f:4.25f,muscle?3.48f:3.37f,true,new(0,.67f),new(.98f,.88f),
                new(2.2f,1),new(5.35f,.94f),new(6.31f,.68f),new(7.16f,.54f),new(7.65f,.48f));
            Turn(foot,2.62f,2.23f,false,new(7.47f,.82f),new(7.90f,1),
                new(8.90f,.96f),new(9.22f,.82f));
        }

        void Snack(bool steak)
        {
            var start=At(steak?5.11f:4.16f,12.91f,1.25f);
            var end=At(steak?11.09f:12.75f,steak?7.22f:3.65f,1.59f);
            float d=Vector3.Distance(start,end);
            PickupVessel.Bottle(faces,start,end,steak?3.09f:2.04f,steak?1.51f:1.46f,
                new Ring(0,.47f),new Ring(d*.19f,.86f),new Ring(d*.43f,1),
                new Ring(d*.79f,.97f),new Ring(d,.54f));
            if(!steak)
            {
                PlantGeometry.Blade(faces,start+Vector3.UnitZ*.4f,At(2.35f,13.26f,.48f),1.18f,.32f);
                PlantGeometry.Blade(faces,start,At(5.43f,8.67f,1.39f),.86f,.31f);
            }
        }

        void Star()
        {
            var center=At(8.05f,9.34f,3.11f);
            Vector3 Edge(int i)
            {
                float a=Tau*i/10-PI/2,r=i%2==0?6.58f:2.95f;
                return center+new Vector3(r*Cos(a),r*.47f*Sin(a),-r*.40f*Sin(a));
            }
            for(int i=0;i<10;i++)
            {
                var a=Edge(i);var b=Edge(i+1);
                PickupVessel.Cap(faces,center+new Vector3(0,.98f,.75f),a,b);
                PickupVessel.Cap(faces,center-new Vector3(0,.93f,.68f),b,a);
            }
            foreach(float side in new[]{-1f,1f})
                PlantGeometry.Blade(faces,At(8.15f,6.1f,4.48f),At(8.09f+side*4.15f,2.67f,4.58f),1.10f,.37f);
        }

        void Pot()
        {
            Turn(foot,6.35f,4.51f,false,new(0,.47f),new(.67f,.68f),new(2.19f,.95f),new(4.81f,1),
                new(6.72f,.85f),new(7.68f,.66f),new(8.14f,.60f),new(8.36f,.69f),
                new(8.72f,.69f),new(8.77f,.53f),new(8.16f,.48f),new(2.24f,.47f));
            PickupVessel.Loop(faces,foot+new Vector3(5.18f,.05f,4.02f),new(1.94f,0,0),
                new(0,0,1.48f),.55f);
            PickupVessel.Loop(faces,foot+new Vector3(-5.18f,.05f,4.02f),new(1.94f,0,0),
                new(0,0,1.48f),.55f);
        }

        void Lantern()
        {
            const int count=30;
            var rings=new[]{(Z:0f,R:.68f),(Z:1.39f,R:.92f),(Z:2.79f,R:1f),(Z:4.06f,R:1f),
                (Z:5.84f,R:.95f),(Z:7.01f,R:.80f),(Z:7.53f,R:.54f)};
            bool Rind(int i,int layer)
            {
                if(layer<0 || layer>=rings.Length-1)return false;
                float a=Tau*(i+.5f)/count;
                bool front=Sin(a)>.55f;
                return !(front && (layer==1 && Abs(Cos(a))<.45f ||
                    layer==3 && Abs(Cos(a)) is >.26f and <.64f));
            }
            Vector3 Point(int i,int ring,bool inside)
            {
                float a=Tau*i/count,flute=1+.045f*Cos(10*a);
                var p=rings[ring];
                float radius=p.R*flute*(inside?.83f:1);
                return foot+new Vector3(6.76f*radius*Cos(a),4.86f*radius*Sin(a),p.Z);
            }
            // Use the actual rind and cut openings. Connect walls only
            // where a rim or the edge of a carving exposes thickness.
            for(int i=0;i<count;i++)
            for(int k=0;k<rings.Length-1;k++)
            {
                if(!Rind(i,k))continue;
                var a=Point(i,k,false);var b=Point(i+1,k,false);
                var c=Point(i+1,k+1,false);var d=Point(i,k+1,false);
                var e=Point(i,k,true);var f=Point(i+1,k,true);
                var g=Point(i+1,k+1,true);var h=Point(i,k+1,true);
                SpriteProfiles.Quad(faces,a,b,c,d);
                SpriteProfiles.Quad(faces,f,e,h,g);
                if(!Rind(i-1,k))SpriteProfiles.Quad(faces,a,d,h,e);
                if(!Rind(i+1,k))SpriteProfiles.Quad(faces,b,f,g,c);
                if(!Rind(i,k+1))SpriteProfiles.Quad(faces,d,c,g,h);
                if(!Rind(i,k-1))SpriteProfiles.Quad(faces,e,f,b,a);
            }
            Turn(foot,5.94f,4.16f,false,new(0,.75f),new(.91f,.93f),new(1.16f,.85f));
            Turn(foot,3.53f,2.77f,false,new(7.09f,.97f),new(7.49f,1),new(7.76f,.65f));
            Stick(foot+new Vector3(0,-.19f,7.53f),foot+new Vector3(.86f,-.46f,9.48f),.78f,.56f);

        }

        void Musk()
        {
            Turn(foot,4.57f,3.59f,false,new(0,.51f),new(.69f,.77f),new(2.49f,1),new(4.0f,.92f),
                new(5.14f,.71f),new(6.1f,.42f),new(7.29f,.35f),new(7.62f,.47f));
            var shoulder=foot+new Vector3(-.53f,.05f,6.59f);
            var lid=foot+new Vector3(-.56f,-.13f,8.14f);
            Turn(lid,1.91f,1.51f,true,new(-.71f,.78f),new(0,.94f),new(.45f,.78f));
            foreach(float side in new[]{-1f,1f})
                PlantGeometry.Blade(faces,shoulder,foot+new Vector3(4.32f*side,-.47f,9.71f),1.31f,.31f);
        }

        void Seed()
        {
            Turn(foot,4.98f,3.82f,false,new(0,.56f),new(.95f,.81f),new(3.12f,1),
                new(5.34f,.89f),new(6.84f,.64f),new(7.41f,.28f));
            Turn(foot+new Vector3(-1.16f,1.97f,0),1.83f,1.64f,false,new(0,.79f),new(1.52f,1),new(2.41f,.76f));
        }

        void Rocket()
        {
            var stick=At(2.28f,14.58f,.54f);
            var motor=At(7.74f,9.14f,1.11f);
            var tip=At(13.16f,3.53f,2.47f);
            Stick(stick,motor,.49f,.52f);
            float length=Vector3.Distance(motor,tip);
            PickupVessel.Bottle(faces,motor,tip,2.62f,2.10f,new Ring(0,.72f),new Ring(length*.22f,.87f),
                new Ring(length*.68f,1),new Ring(length*.86f,.87f),new Ring(length,.18f));
        }

        void Soul()
        {
            Turn(foot,6.11f,4.49f,false,new(0,.50f),new(.79f,.84f),new(2.89f,.98f),
                new(3.91f,1),new(5.52f,.92f),new(6.77f,.57f),new(7.04f,.25f));
            var first=faces.Count;
            PickupVessel.Loop(faces,foot+new Vector3(0,.19f,3.06f),new(6.24f,0,0),new(0,4.47f,1.30f),.38f);
            for(int i=first;i<faces.Count;i++)faces[i]=faces[i] with {CastsShadow=false};
        }

        void Flute()
        {
            var start=At(3.56f,13.71f,.96f);
            var end=At(12.34f,4.05f,2.45f);
            float length=Vector3.Distance(start,end);
            PickupVessel.Bottle(faces,start,end,1.59f,1.34f,new Ring(0,.49f),
                new Ring(length*.22f,.74f),new Ring(length*.58f,.9f),new Ring(length*.79f,1.08f),
                new Ring(length,1.22f),new Ring(length*1.02f,.75f),new Ring(length*.92f,.57f));
        }

        void Crate(int variant)
        {
            float w=variant==0?6.61f:7.04f,depth=variant==2?5.08f:4.52f;
            Turn(foot,w,depth,true,new(0,.80f),new(.57f,1),new(5.87f,.97f),new(6.73f,.90f),new(6.93f,.81f));
            if(variant==0)
            {
                Turn(foot+new Vector3(-.32f,-.21f,.18f),w*.98f,depth*.98f,true,
                    new(1.02f,.96f),new(1.21f,1),new(1.62f,.97f));
                return;
            }
            foreach(float x in new[]{-4.58f,4.58f})
                Stick(foot+new Vector3(x,3.76f,1.01f),foot+new Vector3(x,3.66f,6.16f),.48f,.50f);
            if(variant==2)
                for(int i=0;i<3;i++)
                    Stick(foot+new Vector3((i-1)*2.71f-1.26f,-3.04f,6.54f),
                        foot+new Vector3((i-1)*2.71f+1.12f,3.63f,6.58f),.36f,.35f);
            else
                Turn(foot+new Vector3(1.21f,4.36f,0),1.04f,.49f,true,new(3.33f,.93f),new(4.54f,1),new(4.94f,.84f));
        }

        void Pack(bool tent)
        {
            Turn(foot,tent?6.72f:5.45f,tent?4.06f:3.92f,true,
                new(0,.72f),new(.61f,.93f),new(2.67f,1),new(5.09f,.94f),
                new(6.99f,.78f),new(7.28f,.65f));
            if(tent)
            {
                Stick(foot+new Vector3(-5.16f,-1.81f,6.24f),foot+new Vector3(4.94f,-1.56f,6.12f),1.54f,1.39f);
                foreach(float x in new[]{-3.56f,3.41f})
                    Stick(foot+new Vector3(x,3.57f,1.44f),foot+new Vector3(x,3.02f,6.43f),.37f,.34f);
            }
            else
            {
                var fold=foot+new Vector3(0,2.83f,7.05f);
                PickupVessel.ThinTriangle(faces,fold+new Vector3(-4.71f,0,0),fold+new Vector3(4.68f,0,0),
                    fold+new Vector3(0,.64f,-2.76f),.44f);
            }
        }
    }
}
