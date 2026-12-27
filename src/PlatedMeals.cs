using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class PlatedMeals
{
    internal static ForageForm Frame(int slot)=>slot switch
    {
        194=>ForageForm.FriedEgg,195=>ForageForm.Omelet,196=>ForageForm.Salad,
        197=>ForageForm.CheeseCauliflower,198=>ForageForm.BakedFish,200=>ForageForm.VegetableMedley,
        201=>ForageForm.CompleteBreakfast,202=>ForageForm.FriedCalamari,204=>ForageForm.LuckyLunch,
        205=>ForageForm.FriedMushroom,208=>ForageForm.GlazedYams,209=>ForageForm.CarpSurprise,
        210=>ForageForm.Hashbrowns,211=>ForageForm.Pancakes,212=>ForageForm.SalmonDinner,
        214=>ForageForm.CrispyBass,215=>ForageForm.PepperPoppers,224=>ForageForm.Spaghetti,
        225=>ForageForm.FriedEel,226=>ForageForm.SpicyEel,227=>ForageForm.Sashimi,228=>ForageForm.MakiRoll,
        230=>ForageForm.RedPlate,231=>ForageForm.EggplantParmesan,235=>ForageForm.AutumnBounty,
        237=>ForageForm.SuperMeal,240=>ForageForm.FarmersLunch,242=>ForageForm.DishOfTheSea,
        244=>ForageForm.RootsPlatter,609=>ForageForm.RadishSalad,618=>ForageForm.Bruschetta,
        649=>ForageForm.FiddleheadRisotto,732=>ForageForm.CrabCakes,
        _=>ForageForm.None
    };

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        bool tray=art is ForageForm.SalmonDinner or ForageForm.Sashimi or ForageForm.FiddleheadRisotto;
        var (row,rx,ry)=art switch
        {
            ForageForm.RadishSalad or ForageForm.Bruschetta=>(12.84f,6.31f,3.93f),
            ForageForm.FriedEgg or ForageForm.CrabCakes=>(12.51f,6.62f,4.45f),
            _ when tray=>(12.15f,7.58f,4.32f),
            _=>(12.15f,6.96f,4.85f)
        };
        var foot=ArtCamera.Surface(8.0f-left,row-top-height,0);
        const float well=1.34f;
        if(art!=ForageForm.MakiRoll)
            Turn(foot,rx,ry,tray,new(0,.73f),new(.47f,.86f),new(1.27f,.98f),new(1.75f,1),
                new(1.96f,.95f),new(1.98f,.88f),new(well,.77f));

        switch(art)
        {
            case ForageForm.FriedEgg:Egg(.13f,-.11f,1);break;
            case ForageForm.Omelet:Omelet(.14f,.07f,1);break;
            case ForageForm.CompleteBreakfast:
                Toast(-2.27f,-.48f,.21f,.75f);
                Egg(.33f,-.33f,.75f);
                Slice(3.21f,.81f,.21f,1.32f,.58f,.56f,-.49f);
                break;
            case ForageForm.FriedCalamari:Calamari();break;
            case ForageForm.LuckyLunch:
                Sprinkle(6,.85f,2.87f,1.77f);
                Star(0,-.28f,2.99f,2.21f);
                break;
            case ForageForm.BakedFish:Fillet(5.81f,1.24f,1.36f);break;
            case ForageForm.CrispyBass:Fillet(4.13f,2.32f,1.35f);break;
            case ForageForm.CarpSurprise:
                Fillet(3.45f,1.95f,1.47f);
                Greens(2.43f,-1.02f,.85f);
                break;
            case ForageForm.SalmonDinner:
                Slice(-1.73f,.74f,0,3.10f,1.20f,1.07f,.17f);
                Slice(-1.79f,.08f,.73f,2.47f,1.03f,.58f,.19f);
                Greens(2.47f,-.82f,1.04f);
                break;
            case ForageForm.Hashbrowns:
                for(int i=0;i<7;i++)
                    Slice((i%3-1)*1.68f,(i%4-1.5f)*.76f,i%2*.35f,2.56f,.35f,.42f,i%2==0?.23f:-.36f);
                break;
            case ForageForm.Pancakes:
                for(int i=0;i<3;i++)
                    Turn(Base(.10f*i,-.06f*i,i*.83f),3.78f-i*.10f,2.65f-i*.07f,false,
                        new(0,.91f),new(.20f,1),new(.83f,.96f),new(1.12f,.86f));
                Slice(.24f,-.39f,3.53f,1.09f,.82f,.36f,.19f);
                break;
            case ForageForm.Spaghetti:
                Noodles();
                Cluster(.42f,-.45f,1.09f,2.33f,1.64f,1.19f);
                Cluster(-.50f,-.34f,1.52f,1.55f,1.37f,1.05f);
                break;
            case ForageForm.FriedEel:
                EelOnPlate(2.91f,false);
                Greens(-2.66f,-.74f,.57f);
                break;
            case ForageForm.SpicyEel:EelOnPlate(3.08f,true);break;
            case ForageForm.Sashimi:
                Slice(-2.07f,.05f,0,2.09f,1.19f,.77f,-.25f);
                Slice(-.12f,-.43f,.38f,1.94f,1.07f,.72f,-.27f);
                Slice(2.0f,-.16f,.13f,1.99f,1.17f,.86f,-.25f);
                break;
            case ForageForm.MakiRoll:
                foreach(var (x,y) in new[]{(-2.49f,-1.49f),(2.44f,-1.51f),(-2.44f,1.61f),(2.49f,1.63f)})
                    Turn(foot+new Vector3(x,y,0),1.75f,1.55f,false,
                        new(0,.85f),new(.35f,.96f),new(2.10f,1),new(2.68f,.89f),new(2.70f,.73f));
                break;
            case ForageForm.EggplantParmesan:
                for(int i=0;i<4;i++)
                    Turn(Base((i%2-.5f)*2.15f,(i/2-.5f)*1.57f,i%3*.20f),1.92f,1.55f,false,
                        new(0,.82f),new(.36f,1),new(.98f,.93f),new(1.38f,.66f));
                break;
            case ForageForm.FarmersLunch:
                Omelet(-1.84f,.66f,.57f);
                Greens(1.40f,-.39f,.94f);
                Cluster(1.44f,-1.36f,.80f,.83f,.72f,.67f);
                break;
            case ForageForm.FiddleheadRisotto:
                Cluster(0,0,.54f,4.42f,2.67f,.69f);
                for(int i=0;i<4;i++)Curl(Base((i%2-.5f)*3.31f,(i/2-.5f)*2.03f,1.0f),.84f,.40f,.22f,1.46f);
                break;
            case ForageForm.Bruschetta:
                Toast(-.48f,.07f,-.20f,1.03f);
                Cluster(.68f,-.51f,1.42f,1.43f,1.32f,.69f);
                Cluster(-.18f,-.17f,1.45f,1.09f,.93f,.53f);
                break;
            case ForageForm.CrabCakes:
                foreach(var (x,y) in new[]{(-1.64f,.23f),(1.81f,-.55f)})
                    Turn(Base(x,y,0),2.46f,2.11f,false,new(0,.86f),new(.58f,1),
                        new(1.39f,.94f),new(1.74f,.80f),new(1.79f,.66f));
                break;
            default:Pieces(art);break;
        }
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        Vector3 Base(float x,float y,float z)=>foot+new Vector3(x,y,well+z);

        void Turn(Vector3 at,float rx,float ry,bool squared,params Ring[] rings)=>
            PickupVessel.Turn(faces,at,rx,ry,20,squared,rings);

        void Cluster(float x,float y,float z,float rx,float ry,float rz)=>
            PlantGeometry.Lobe(faces,Base(x,y,z),new(rx,ry,rz));

        void Egg(float x,float y,float scale)
        {
            var center=Base(x,y,0);
            Turn(center,3.81f*scale,2.99f*scale,false,new(0,.74f),new(.21f,.99f),new(.49f,.87f),new(.60f,.54f));
            Turn(center+new Vector3(.18f*scale,-.11f*scale,.34f),1.70f*scale,1.39f*scale,false,
                new(0,.84f),new(.34f,1),new(.97f,.82f),new(1.22f,.40f));
        }

        void Omelet(float x,float y,float scale)
        {
            Vector2[] edge={new(-3.62f,-.15f),new(-2.47f,-1.2f),new(-.25f,-1.87f),new(2.02f,-1.42f),
                new(3.1f,-.74f),new(2.75f,.71f),new(1.56f,1.54f),new(-.75f,1.66f),new(-2.71f,.89f)};
            var center=Base(x,y,0);
            for(int i=0;i<edge.Length;i++)
            {
                var a=center+new Vector3(edge[i]*scale,.16f);
                var b=center+new Vector3(edge[(i+1)%edge.Length]*scale,.16f);
                PickupVessel.Cap(faces,center+new Vector3(-.23f,0,1.29f*scale),a,b);
                PickupVessel.Cap(faces,center,b,a);
            }
            Slice(x+.40f*scale,y+.22f*scale,.40f,2.12f*scale,.68f*scale,.47f*scale,.28f);
        }

        void Slice(float x,float y,float z,float rx,float ry,float thickness,float yaw)
        {
            var center=Base(x,y,z);
            var along=new Vector2(Cos(yaw),Sin(yaw));
            var across=new Vector2(-along.Y,along.X);
            var a=center+new Vector3(-rx*along-ry*across,0);
            var b=center+new Vector3(rx*along-ry*across,0);
            var c=center+new Vector3(rx*along+ry*across,0);
            var d=center+new Vector3(-rx*along+ry*across,0);
            PickupVessel.ThinTriangle(faces,a,b,c,thickness);
            PickupVessel.ThinTriangle(faces,a,c,d,thickness);
        }

        void Toast(float x,float y,float yaw,float scale)
        {
            Slice(x,y,.60f,2.65f*scale,1.86f*scale,1.03f*scale,yaw);
            Cluster(x+.45f,y-.29f,.87f,2.14f*scale,1.12f*scale,.45f*scale);
        }

        void Calamari()
        {
            foreach(var (x,y) in new[]{(-2.67f,-1.11f),(.47f,-1.23f),(-1.17f,1.01f),(2.25f,.66f),(3.11f,-1.33f)})
                Curl(Base(x,y,.42f),1.35f,.51f,.32f,2);
        }

        void Curl(Vector3 center,float radius,float section,float rise,float sweep)
        {
            const int sides=16,rings=8;
            Vector3 P(int i,int j)
            {
                float a=PI*sweep*i/sides,b=Tau*j/rings;
                float r=radius+section*Cos(b);
                return center+new Vector3(r*Cos(a),r*Sin(a),rise*Sin(b));
            }
            for(int i=0;i<sides;i++)
            for(int j=0;j<rings;j++)
                SpriteProfiles.Quad(faces,P(i,j),P(i+1,j),P(i+1,j+1),P(i,j+1));
            if(sweep>=2)return;
            var start=center+new Vector3(radius,0,0);
            var end=center+new Vector3(radius*Cos(PI*sweep),radius*Sin(PI*sweep),0);
            for(int j=0;j<rings;j++)
            {
                PickupVessel.Cap(faces,start,P(0,j),P(0,j+1));
                PickupVessel.Cap(faces,end,P(sides,j+1),P(sides,j));
            }
        }

        void Star(float x,float y,float radius,float height)
        {
            var center=Base(x,y,.19f);
            Vector3 At(int i)
            {
                float a=Tau*i/10-PI/2,radiusAt=i%2==0?radius:radius*.45f;
                return center+new Vector3(radiusAt*Cos(a),.81f*radiusAt*Sin(a),0);
            }
            for(int i=0;i<10;i++)
            {
                var a=At(i);var b=At(i+1);
                PickupVessel.Cap(faces,center+Vector3.UnitZ*height,a+Vector3.UnitZ*.8f,b+Vector3.UnitZ*.8f);
                PickupVessel.Cap(faces,center,b,a);
                SpriteProfiles.Quad(faces,a,b,b+Vector3.UnitZ*.8f,a+Vector3.UnitZ*.8f);
            }
        }

        void Fillet(float length,float widthAt,float z)
        {
            var tail=Base(-length*.78f,.53f,z*.56f);
            var nose=Base(length*.60f,-.92f,z);
            float d=Vector3.Distance(tail,nose);
            PickupVessel.Bottle(faces,tail,nose,widthAt,z*.91f,
                new Ring(0,.33f),new Ring(d*.26f,.59f),new Ring(d*.56f,1),new Ring(d*.83f,.90f),new Ring(d,.48f));
            PickupVessel.ThinTriangle(faces,tail,tail+new Vector3(-1.44f,.86f,-.15f),
                tail+new Vector3(-1.84f,-.64f,-.19f),.39f);
        }

        void EelOnPlate(float radius,bool spicy)
        {
            Curl(Base(.61f,-.21f,.80f),radius,.78f,.48f,1.51f);
            Curl(Base(.52f,-.25f,1.20f),radius*.58f,.61f,.42f,1.38f);
            if(spicy)Greens(-1.39f,-1.36f,.57f);
        }

        void Noodles()
        {
            for(int i=0;i<6;i++)
                Curl(Base((i%3-1)*.60f,(i/3-.5f)*.51f,.27f+(i%3)*.28f),
                    1.85f+i*.19f,.24f,.23f,1.74f);
        }

        void Greens(float x,float y,float scale)
        {
            var stem=Base(x,y,0);
            for(int i=0;i<5;i++)
            {
                float a=Tau*(i+.2f)/5;
                var tip=stem+new Vector3(scale*2.48f*Cos(a),scale*1.86f*Sin(a),1.2f+(i%3)*.31f);
                PlantGeometry.Blade(faces,stem,tip,scale*.91f,.52f);
            }
            Cluster(x+.35f,y-.37f,1.22f,scale,scale*.86f,.68f);
        }

        void Sprinkle(int n,float size,float spreadX,float spreadY)
        {
            for(int i=0;i<n;i++)
            {
                float a=Tau*(i*.618034f+.15f),scale=size*(.81f+(i%3)*.17f);
                float rad=.55f+(i%4)*.13f;
                Cluster(spreadX*rad*Cos(a),spreadY*rad*Sin(a),.46f+(i%2)*.31f,
                    scale,scale*.82f,scale*.71f);
            }
        }

        void Pieces(ForageForm meal)
        {
            switch(meal)
            {
                case ForageForm.Salad or ForageForm.RadishSalad or ForageForm.SuperMeal:
                    Greens(-.74f,.13f,1);
                    Greens(1.51f,-.56f,.81f);
                    Sprinkle(6,meal==ForageForm.RadishSalad?.95f:.72f,3.98f,2.34f);
                    break;
                case ForageForm.CheeseCauliflower or ForageForm.FriedMushroom or ForageForm.GlazedYams:
                    Sprinkle(meal==ForageForm.FriedMushroom?5:8,1.19f,3.99f,2.82f);
                    Cluster(-.20f,.01f,1.25f,1.17f,1.06f,1.00f);
                    break;
                case ForageForm.PepperPoppers or ForageForm.RootsPlatter:
                    for(int i=0;i<4;i++)Slice((i%2-.5f)*3.48f,(i/2-.5f)*2.58f,.79f,1.89f,.84f,.99f,i%2==0?.52f:-.39f);
                    Greens(.40f,-.74f,.69f);
                    break;
                case ForageForm.DishOfTheSea:
                    Fillet(3.28f,1.70f,1.37f);
                    Sprinkle(6,.71f,4.35f,2.14f);
                    break;
                default:
                    Greens(1.19f,-.66f,.77f);
                    Sprinkle(8,1.03f,4.27f,2.57f);
                    break;
            }
        }
    }
}
