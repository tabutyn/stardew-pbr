using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class CountertopFood
{
    internal static ForageForm Frame(int slot)=>slot switch
    {
        203=>ForageForm.StrangeBun,206=>ForageForm.Pizza,213=>ForageForm.FishTaco,
        216=>ForageForm.BreadLoaf,220=>ForageForm.ChocolateCake,221=>ForageForm.PinkCake,
        222=>ForageForm.RhubarbPie,223=>ForageForm.Cookies,229=>ForageForm.Tortilla,
        233=>ForageForm.IceCream,234=>ForageForm.BlueberryTart,241=>ForageForm.SurvivalBurger,
        243=>ForageForm.MinersTreat,279=>ForageForm.RockCandy,604=>ForageForm.PlumPudding,
        608=>ForageForm.PumpkinPie,611=>ForageForm.BlackberryCobbler,612=>ForageForm.CranberryCandy,
        651=>ForageForm.PoppyseedMuffin,731=>ForageForm.MapleBar,772=>ForageForm.OilOfGarlic,
        773=>ForageForm.LifeElixir,873=>ForageForm.PinaColada,903=>ForageForm.GingerAle,
        _=>ForageForm.None
    };

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        var foot=At(8,12.84f,0);
        switch(art)
        {
            case ForageForm.StrangeBun:Bun();break;
            case ForageForm.Pizza:Pizza();break;
            case ForageForm.FishTaco:Taco();break;
            case ForageForm.BreadLoaf:Bread(false);break;
            case ForageForm.ChocolateCake:Cake(false);break;
            case ForageForm.PinkCake:Cake(true);break;
            case ForageForm.RhubarbPie:Pie(false);break;
            case ForageForm.PumpkinPie:Pie(true);break;
            case ForageForm.Cookies:Cookies();break;
            case ForageForm.Tortilla:Tortilla();break;
            case ForageForm.IceCream:Cone();break;
            case ForageForm.BlueberryTart:Tart(false);break;
            case ForageForm.BlackberryCobbler:Tart(true);break;
            case ForageForm.SurvivalBurger:Burger();break;
            case ForageForm.MinersTreat:Candy(false);break;
            case ForageForm.RockCandy:Candy(true);break;
            case ForageForm.PlumPudding:Pudding();break;
            case ForageForm.CranberryCandy:CranberryDrink();break;
            case ForageForm.PoppyseedMuffin:Muffin();break;
            case ForageForm.MapleBar:Bread(true);break;
            case ForageForm.OilOfGarlic:Flask(true);break;
            case ForageForm.LifeElixir:Flask(false);break;
            case ForageForm.PinaColada:Colada();break;
            case ForageForm.GingerAle:Ale();break;
        }
        PlantGeometry.Seat(faces);
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        void Turn(Vector3 at,float rx,float ry,bool squared,params Ring[] rings)=>
            PickupVessel.Turn(faces,at,rx,ry,22,squared,rings);

        void Stick(Vector3 a,Vector3 b,float start,float tip)=>
            PickupVessel.Bottle(faces,a,b,start,start*.86f,new Ring(0,1),new Ring(Vector3.Distance(a,b),tip/start));

        void Bun()
        {
            Turn(foot,5.33f,3.92f,false,new(0,.69f),new(.59f,.86f),new(1.59f,1),
                new(3.1f,.97f),new(4.82f,.87f),new(6.33f,.68f,.40f),new(7.67f,.46f,.62f),new(8.18f,.25f,.63f));
            PlantGeometry.Lobe(faces,foot+new Vector3(.18f,-.72f,8.04f),new(1.60f,1.41f,1.34f));
        }

        void Pizza()
        {
            Turn(foot,7.46f,5.02f,false,new(0,.81f),new(.36f,.93f),new(.91f,1),
                new(1.66f,.98f),new(2.08f,.93f),new(2.12f,.84f),new(1.31f,.77f));
            foreach(var (x,y,r) in new[]{(-3.0f,1.03f,1.14f),(-1.83f,-2.02f,.91f),(1.49f,-.59f,1.03f),
                (3.56f,1.06f,.92f),(3.24f,-2.28f,.71f),(.28f,2.39f,.82f)})
                Turn(foot+new Vector3(x,y,1.23f),r,r*.84f,false,new(0,.88f),new(.19f,1),new(.34f,.81f));
        }

        void Taco()
        {
            // The tortilla has separate sides joined at its soft fold.
            // The filling remains recessed between its curved edges.
            const int steps=14;
            var axis=new Vector3(.92f,-.39f,0);
            var cross=new Vector3(.39f,.92f,0);
            Vector3 P(int i,int end,bool interior)
            {
                float t=PI*(i/(float)steps);
                float side=(interior?2.52f:2.82f)*Cos(t);
                float z=(interior?4.03f:4.29f)*(1-Sin(t));
                return foot+axis*end*(4.43f+Abs(Cos(t))*.25f)+cross*side+new Vector3(0,0,z+(interior?.33f:0));
            }
            for(int i=0;i<steps;i++)
            {
                SpriteProfiles.Quad(faces,P(i,-1,false),P(i+1,-1,false),P(i+1,1,false),P(i,1,false));
                SpriteProfiles.Quad(faces,P(i,1,true),P(i+1,1,true),P(i+1,-1,true),P(i,-1,true));
                SpriteProfiles.Quad(faces,P(i,-1,true),P(i+1,-1,true),P(i+1,-1,false),P(i,-1,false));
                SpriteProfiles.Quad(faces,P(i,1,false),P(i+1,1,false),P(i+1,1,true),P(i,1,true));
            }
            SpriteProfiles.Quad(faces,P(0,-1,false),P(0,1,false),P(0,1,true),P(0,-1,true));
            SpriteProfiles.Quad(faces,P(steps,1,false),P(steps,-1,false),P(steps,-1,true),P(steps,1,true));
            var start=foot-axis*3.42f+Vector3.UnitZ*1.42f;
            var end=foot+axis*3.33f+Vector3.UnitZ*1.72f;
            PickupVessel.Bottle(faces,start,end,1.55f,1.32f,new Ring(0,.65f),
                new Ring(2.21f,.97f),new Ring(4.63f,1),new Ring(Vector3.Distance(start,end),.77f));
            for(int i=0;i<5;i++)
            {
                var mound=foot+axis*(i*1.60f-3.17f)+Vector3.UnitZ*2.53f;
                PlantGeometry.Lobe(faces,mound+cross*((i%2-.5f)*1.48f),new(.86f,1.06f,.78f));
            }
        }

        void Bread(bool bar)
        {
            var start=At(bar?3.55f:2.23f,bar?12.17f:13.15f,bar?1.27f:1.31f);
            var end=At(bar?12.68f:13.46f,bar?4.48f:3.44f,bar?1.43f:1.65f);
            float len=Vector3.Distance(start,end);
            float radius=bar?2.59f:1.51f;
            PickupVessel.Bottle(faces,start,end,radius,bar?1.52f:1.81f,
                new Ring(0,.54f),new Ring(len*.14f,.92f),new Ring(len*.35f,1),
                new Ring(len*.68f,.95f),new Ring(len*.89f,.80f),new Ring(len,.50f));
            if(bar)
            {
                var layer=Vector3.Lerp(start,end,.5f)+Vector3.UnitZ*1.34f;
                PlantGeometry.Lobe(faces,layer,new(4.28f,2.72f,.42f));
            }
            else
                for(int i=0;i<4;i++)
                {
                    var topSlice=Vector3.Lerp(start,end,.23f+i*.17f)+Vector3.UnitZ*(1.5f+i*.034f);
                    PlantGeometry.Lobe(faces,topSlice,new(.76f,.96f,.25f));
                }
        }

        void Cake(bool pink)
        {
            float rx=pink?6.58f:6.34f;
            float ry=pink?4.33f:4.41f;
            Turn(foot,rx,ry,false,new(0,.85f),new(.52f,1),new(1.13f,.94f));
            if(pink)
            {
                Turn(foot,rx*.87f,ry*.86f,false,new(.93f,.93f),new(1.64f,1),
                    new(5.39f,1),new(6.26f,.95f),new(6.69f,.83f),new(6.83f,.58f));
                for(int i=0;i<8;i++)
                {
                    float t=Tau*i/8;
                    PlantGeometry.Lobe(faces,foot+new Vector3(3.63f*Cos(t),2.21f*Sin(t),6.53f),new(.56f,.49f,.47f));
                }
            }
            else
            {
                Turn(foot,rx*.89f,ry*.89f,false,new(1.04f,1),new(2.13f,.98f),new(2.31f,.82f),new(2.69f,.81f));
                Turn(foot,rx*.66f,ry*.73f,false,new(2.52f,1),new(3.89f,.98f),new(4.08f,.75f));
                Turn(foot,rx*.45f,ry*.49f,false,new(4.0f,.99f),new(5.5f,.98f),new(5.86f,.73f));
                PlantGeometry.Lobe(faces,foot+new Vector3(.39f,-.43f,6.37f),new(.85f,.74f,.76f));
            }
        }

        void Pie(bool pumpkin)
        {
            Turn(foot,7.30f,4.84f,false,new(0,.67f),new(.47f,.86f),new(1.76f,.98f),
                new(2.21f,1),new(2.45f,.96f),new(2.37f,.86f),new(1.89f,.77f));
            Turn(foot,6.39f,4.15f,false,new(1.80f,.96f),new(2.0f,1),new(pumpkin?2.17f:2.53f,.91f));
            if(!pumpkin)
            {
                for(int i=0;i<4;i++)
                {
                    float a=Tau*i/4+.38f;
                    Stick(foot+new Vector3(2.17f*Cos(a),1.58f*Sin(a),2.34f),
                        foot+new Vector3(3.53f*Cos(a),2.58f*Sin(a),2.22f),.32f,.26f);
                }
            }
        }

        void Cookies()
        {
            foreach(var (x,y,tilt) in new[]{(-3.01f,.43f,.26f),(2.79f,.91f,.3f),(.24f,-2.18f,.41f)})
                Turn(foot+new Vector3(x,y,tilt),2.74f,2.02f,false, new(0,.79f),new(.34f,.98f),
                    new(1.09f,1),new(1.59f,.82f),new(1.69f,.62f));
        }

        void Tortilla()=>
            Turn(foot,7.07f,4.90f,false,new(0,.78f),new(.28f,.99f),new(.59f,1),new(.91f,.95f),new(.97f,.86f));

        void Cone()
        {
            Turn(At(8.91f,14.98f,0),3.8f,3.22f,false,new(0,.12f),new(1.21f,.26f),
                new(5.43f,.68f,-.25f),new(6.90f,.89f,-.35f),new(7.29f,.90f,-.38f),new(7.21f,.72f,-.38f));
            PlantGeometry.Lobe(faces,At(7.96f,6.67f,7.44f),new(3.57f,3.03f,2.59f));
            PlantGeometry.Lobe(faces,At(7.88f,3.80f,9.86f),new(3.42f,2.82f,2.65f));
        }

        void Tart(bool lattice)
        {
            Turn(foot,7.24f,4.06f,true,new(0,.82f),new(.63f,.90f),new(1.61f,.98f),new(2.38f,1),
                new(2.49f,.92f),new(2.43f,.83f),new(1.75f,.76f));
            Turn(foot,5.54f,3.16f,true,new(1.68f,.92f),new(2.04f,1),new(2.33f,.91f));
            if(lattice)
            {
                for(int i=0;i<6;i++)
                {
                    float x=(i-2.5f)*1.83f;
                    Stick(foot+new Vector3(x-1.26f,-2.17f,2.43f),foot+new Vector3(x+1.22f,2.27f,2.53f),.31f,.27f);
                }
                for(int i=0;i<3;i++)
                    Stick(foot+new Vector3(-5.44f,(i-1)*1.56f,2.67f),
                        foot+new Vector3(5.43f,(i-1)*1.58f,2.72f),.27f,.24f);
            }
            else for(int i=0;i<6;i++)
                PlantGeometry.Lobe(faces,foot+new Vector3((i%3-1)*2.58f,(i/3-.5f)*2.04f,2.37f),new(.95f,.83f,.55f));
        }

        void Burger()
        {
            Turn(foot,6.47f,4.71f,false,new(0,.78f),new(.72f,.96f),new(1.49f,1),new(1.94f,.91f));
            Turn(foot,6.11f,4.6f,false,new(1.73f,.93f),new(2.01f,1),new(3.00f,.96f),new(3.31f,.91f));
            for(int i=0;i<9;i++)
            {
                float a=Tau*i/9;
                var root=foot+new Vector3(3.18f*Cos(a),2.39f*Sin(a),3.21f);
                var tip=foot+new Vector3(6.84f*Cos(a),4.81f*Sin(a),3.32f+i%2*.27f);
                PlantGeometry.Blade(faces,root,tip,1.05f,.35f);
            }
            Turn(foot,6.36f,4.67f,false,new(3.41f,.96f),new(3.76f,1),new(4.45f,.96f));
            Turn(foot,6.59f,4.78f,false,new(4.31f,.92f),new(4.79f,1),new(6.46f,.94f),new(7.78f,.73f),new(8.61f,.43f));
        }

        void Candy(bool rock)
        {
            var start=At(rock?2.82f:7.92f,14.71f,.36f);
            var end=At(rock?12.31f:8.23f,rock?3.20f:4.77f,rock?1.42f:1.58f);
            Stick(start,end,.39f,.27f);
            if(rock)
            {
                for(int i=0;i<5;i++)
                {
                    var crystal=Vector3.Lerp(start,end,.31f+i*.16f);
                    Turn(crystal-Vector3.UnitZ*.47f,1.36f+i*.09f,.96f+i*.05f,true,
                        new(0,.50f),new(.47f,1),new(1.21f,.88f),new(1.75f,.22f));
                }
            }
            else PlantGeometry.Lobe(faces,end,new(3.84f,2.73f,2.10f));
        }

        void Pudding()
        {
            Turn(foot,6.33f,4.13f,false,new(0,.85f),new(.42f,1),new(.95f,.95f),new(1.19f,.81f));
            Turn(foot,4.24f,3.57f,false,new(1.08f,.81f),new(1.55f,1),new(3.83f,.99f),
                new(5.35f,.87f),new(6.27f,.64f),new(6.86f,.39f),new(6.99f,.21f));
        }

        void CranberryDrink()
        {
            Turn(foot,3.81f,3.22f,false,new(0,.74f),new(.73f,.84f),new(6.96f,.98f),
                new(7.55f,1),new(7.62f,.92f),new(7.57f,.80f),new(6.34f,.71f));
            Turn(foot,3.02f,2.63f,false,new(1.14f,.88f),new(5.02f,.96f),new(6.34f,1));
            Stick(foot+new Vector3(-.35f,.17f,6.03f),foot+new Vector3(-2.60f,-.81f,10.57f),.28f,.27f);
            Stick(foot+new Vector3(-2.60f,-.81f,10.57f),foot+new Vector3(-4.42f,-.24f,10.81f),.27f,.27f);
        }

        void Muffin()
        {
            // Flutes in the wrapper persist through the underside and
            // its lip. The domed baked top is a separate rounded lobe.
            const int ribs=20,layers=3;
            Vector3 P(int i,int layer)
            {
                float a=Tau*i/ribs,radius=(i%2==0?1:.86f)*(.67f+layer*.16f);
                return foot+new Vector3(5.37f*radius*Cos(a),3.24f*radius*Sin(a),layer*1.79f);
            }
            for(int i=0;i<ribs;i++)
            {
                for(int layer=0;layer<layers-1;layer++)
                    SpriteProfiles.Quad(faces,P(i,layer),P(i+1,layer),P(i+1,layer+1),P(i,layer+1));
                PickupVessel.Cap(faces,foot,P(i+1,0),P(i,0));
                PickupVessel.Cap(faces,foot+Vector3.UnitZ*3.58f,P(i,2),P(i+1,2));
            }
            Turn(foot,6.36f,4.55f,false,new(3.26f,.82f),new(3.72f,1),new(4.77f,.97f),
                new(6.1f,.80f),new(7.16f,.53f),new(7.43f,.24f));
        }

        void Flask(bool garlic)
        {
            float rx=garlic?6.73f:5.79f,ry=garlic?4.58f:4.35f;
            Turn(foot,rx*.86f,ry*.87f,false,new(0,.57f),new(.62f,.85f),new(2.30f,1),
                new(4.6f,.89f),new(6.18f,.63f),new(7.12f,.36f),new(7.65f,.25f));
            int glass=faces.Count;
            Turn(foot,rx,ry,false,new(0,.60f),new(.53f,.86f),new(2.11f,1),new(4.46f,.96f),
                new(6.02f,.68f),new(7.66f,.34f),new(8.61f,.25f),new(9.31f,.27f),new(9.43f,.20f));
            for(int i=glass;i<faces.Count;i++)faces[i]=faces[i] with {CastsShadow=false};
            Turn(foot,1.46f,1.22f,false,new(8.79f,.75f),new(9.21f,1),new(9.87f,.91f),new(10.28f,.78f));
        }

        void Colada()
        {
            Turn(foot,6.54f,4.92f,false,new(0,.61f),new(.61f,.82f),new(2.90f,1),new(4.94f,.95f),
                new(5.86f,.85f),new(6.21f,.76f),new(6.22f,.65f),new(5.08f,.58f));
            Stick(foot+new Vector3(2.17f,.57f,5.32f),foot+new Vector3(3.24f,-.23f,9.83f),.32f,.29f);
            Stick(foot+new Vector3(3.24f,-.23f,9.83f),foot+new Vector3(4.64f,.11f,10.34f),.29f,.28f);
            PlantGeometry.Blade(faces,foot+new Vector3(-2.53f,.52f,5.32f),
                foot+new Vector3(-4.18f,-.98f,9.75f),1.48f,.32f);
        }

        void Ale()
        {
            Turn(foot,3.97f,3.12f,false,new(0,.81f),new(.68f,1),new(4.98f,.97f),new(6.11f,.83f),
                new(7.13f,.58f),new(8.19f,.40f),new(10.33f,.36f),new(10.75f,.47f),new(11.13f,.42f));
        }
    }
}
