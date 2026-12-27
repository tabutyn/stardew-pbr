using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class BowlMeals
{
    internal static ForageForm Frame(int slot)=>slot switch
    {
        199=>ForageForm.ParsnipSoup,207=>ForageForm.BeanHotpot,218=>ForageForm.TomKhaSoup,
        219=>ForageForm.TroutSoup,232=>ForageForm.RicePudding,236=>ForageForm.PumpkinSoup,
        238=>ForageForm.CranberrySauce,239=>ForageForm.Stuffing,265=>ForageForm.SeafoamPudding,
        456=>ForageForm.AlgaeSoup,457=>ForageForm.PaleBroth,605=>ForageForm.ArtichokeDip,
        606=>ForageForm.StirFry,607=>ForageForm.RoastedHazelnuts,610=>ForageForm.FruitSalad,
        648=>ForageForm.Coleslaw,727=>ForageForm.Chowder,728=>ForageForm.FishStew,
        729=>ForageForm.Escargot,730=>ForageForm.LobsterBisque,733=>ForageForm.ShrimpCocktail,
        904=>ForageForm.BananaPudding,905=>ForageForm.MangoStickyRice,906=>ForageForm.Poi,
        907=>ForageForm.TropicalCurry,921=>ForageForm.SquidInkRavioli,
        _=>ForageForm.None
    };

    readonly record struct Dish(float X,float Row,float RadiusX,float RadiusY,float Rim,float Foot,bool Square=false);

    static Dish Vessel(ForageForm art)=>art switch
    {
        ForageForm.ParsnipSoup or ForageForm.TomKhaSoup or ForageForm.MossSoup=>new(8,12.5f,6.78f,4.47f,5.62f,.59f),
        ForageForm.BeanHotpot=>new(8,12.42f,7.0f,4.62f,5.37f,.76f),
        ForageForm.TroutSoup or ForageForm.FishStew=>new(8,12.67f,6.99f,4.89f,5.67f,.66f),
        ForageForm.RicePudding or ForageForm.ArtichokeDip=>new(8,12.51f,6.15f,4.42f,4.98f,.53f),
        ForageForm.CranberrySauce=>new(8,12.29f,4.66f,3.93f,5.3f,.72f),
        ForageForm.Stuffing=>new(8,12.80f,6.45f,4.45f,5.9f,.57f),
        ForageForm.SeafoamPudding or ForageForm.BananaPudding=>new(8,12.95f,5.60f,4.05f,5.86f,.46f),
        ForageForm.ShrimpCocktail=>new(8,13.33f,5.83f,3.95f,6.52f,.44f),
        ForageForm.FruitSalad=>new(8,12.72f,6.42f,4.75f,4.86f,.63f),
        ForageForm.Coleslaw or ForageForm.LobsterBisque=>new(8,12.86f,6.15f,4.46f,4.12f,.62f,true),
        ForageForm.SquidInkRavioli=>new(8,12.89f,6.73f,4.85f,3.89f,.69f,true),
        ForageForm.Chowder=>new(7.18f,12.91f,5.61f,4.18f,4.42f,.66f),
        ForageForm.Escargot or ForageForm.Poi=>new(8,12.35f,6.82f,4.79f,3.61f,.71f),
        ForageForm.RoastedHazelnuts=>new(8,13.08f,5.82f,3.94f,4.35f,.61f),
        ForageForm.MangoStickyRice=>new(8,13.1f,5.13f,3.94f,4.82f,.57f),
        ForageForm.TropicalCurry=>new(8,12.57f,6.91f,4.84f,6.26f,.70f),
        _=>new(8,12.81f,6.60f,4.52f,5.20f,.64f)
    };

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        var bowl=Vessel(art);
        var foot=ArtCamera.Surface(bowl.X-left,bowl.Row-top-height,0);
        float fill=bowl.Rim-1.09f;
        bool stem=art is ForageForm.SeafoamPudding or ForageForm.BananaPudding or ForageForm.ShrimpCocktail;
        if(stem)
        {
            Turn(foot,bowl.RadiusX*.89f,bowl.RadiusY*.89f,false,new(0,.79f),new(.40f,1),new(.91f,.88f));
            Turn(foot,1.41f,1.28f,false,new(.64f,1),new(1.05f,.76f),new(2.95f,.62f),new(3.19f,1));
        }
        Turn(foot,bowl.RadiusX,bowl.RadiusY,bowl.Square,new(stem?2.72f:0,bowl.Foot),
            new(bowl.Rim*.57f,.83f),new(bowl.Rim-.52f,.98f),new(bowl.Rim,1),
            new(bowl.Rim+.15f,.93f),new(bowl.Rim+.08f,.84f),new(bowl.Rim-1.82f,.65f));
        // Keep the liquid or food layer below the rim and independent of
        // the solid vessel. It can sit lower than projecting ingredients.
        Turn(foot,bowl.RadiusX*.83f,bowl.RadiusY*.83f,bowl.Square,
            new(fill-.65f,.88f),new(fill-.22f,.96f),new(fill,1));

        switch(art)
        {
            case ForageForm.BeanHotpot:
                Ingredients(8,.76f,.62f);
                Leaves(.4f,-.46f,1);
                break;
            case ForageForm.CranberrySauce:
                Ingredients(7,.83f,.82f);
                Handle(-1);
                Handle(1);
                break;
            case ForageForm.Stuffing:
            case ForageForm.RoastedHazelnuts:
                Ingredients(10,1.12f,.94f);
                Ingredients(6,.72f,1.66f);
                break;
            case ForageForm.RicePudding:
            case ForageForm.SeafoamPudding:
                Ingredients(7,.61f,.34f);
                Spoon(1);
                break;
            case ForageForm.ArtichokeDip:
                Ingredients(5,.79f,.37f);
                Petal(1.23f,.84f,.78f);
                Petal(-.82f,-1.1f,.65f);
                break;
            case ForageForm.StirFry:
                Leaves(-1.52f,.32f,1);
                Leaves(1.22f,-.26f,.95f);
                Ingredients(8,.73f,.91f);
                break;
            case ForageForm.FruitSalad:
                Ingredients(8,.91f,.72f);
                Ingredients(4,.72f,1.43f);
                Spoon(1);
                break;
            case ForageForm.Coleslaw:
                for(int i=0;i<7;i++)Petal((i%3-1)*1.65f,(i%4-1.5f)*.79f,.60f+(i%2)*.42f);
                break;
            case ForageForm.Chowder:
                Ingredients(6,.56f,.42f);
                Cracker();
                break;
            case ForageForm.FishStew:
                Ingredients(4,.94f,.43f);
                Leaves(-.31f,.21f,.75f);
                break;
            case ForageForm.Escargot:
                foreach(var (x,y) in new[]{(-.28f,-1.74f),(-2.43f,.52f),(2.29f,.58f),(.25f,1.73f)})
                    Turn(Food(x,y,.03f),1.72f,1.29f,false,new(0,.69f),new(.48f,1),
                        new(1.27f,.94f),new(1.55f,.78f),new(1.62f,.47f),new(.81f,.37f));
                break;
            case ForageForm.ShrimpCocktail:
                for(int i=0;i<6;i++)
                {
                    float a=Tau*(i+.17f)/6;
                    Vector3 shrimp=Food(3.39f*Cos(a),2.41f*Sin(a),.83f);
                    Turn(shrimp,1.27f,.76f,false,new(-.38f,.66f),new(.20f,1),new(.89f,.73f),new(1.27f,.53f));
                }
                break;
            case ForageForm.BananaPudding:
                Ingredients(4,.88f,.44f);
                Garnish(-1);
                Garnish(1);
                break;
            case ForageForm.MangoStickyRice:
                Ingredients(7,.80f,.62f);
                PlantGeometry.Lobe(faces,Food(.15f,-.24f,1.50f),new(2.34f,1.50f,1.68f));
                Handle(-1);
                Handle(1);
                break;
            case ForageForm.TropicalCurry:
                Ingredients(8,.82f,.53f);
                for(int i=0;i<8;i++)
                {
                    float a=Tau*i/8;
                    var skin=foot+new Vector3(bowl.RadiusX*.93f*Cos(a),bowl.RadiusY*.93f*Sin(a),bowl.Rim-1.53f);
                    PlantGeometry.Lobe(faces,skin,new(.62f,.59f,.96f));
                }
                break;
            case ForageForm.SquidInkRavioli:
                for(int i=0;i<5;i++)
                {
                    float x=(i%3-1)*2.22f,y=(i/3-.4f)*1.77f;
                    Turn(Food(x,y,.10f),1.36f,1.15f,true,new(0,.86f),new(.44f,1),new(.96f,.83f),new(1.17f,.62f));
                }
                Spoon(1);
                break;
            case ForageForm.AlgaeSoup:
            case ForageForm.MossSoup:
                Leaves(.26f,-.19f,.74f);
                Ingredients(5,.54f,.35f);
                break;
            case ForageForm.Poi:
                PlantGeometry.Lobe(faces,Food(.11f,-.04f,.24f),new(4.53f,3.28f,.51f));
                break;
            default:
                Ingredients(6,.57f,.34f);
                break;
        }

        PlantGeometry.Seat(faces);
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        Vector3 Food(float x,float y,float height)=>foot+new Vector3(x,y,fill+height);

        void Turn(Vector3 at,float rx,float ry,bool square,params Ring[] rings)=>
            PickupVessel.Turn(faces,at,rx,ry,22,square,rings);

        void Ingredients(int n,float radius,float z)
        {
            for(int i=0;i<n;i++)
            {
                float a=Tau*(i*.618034f+.22f),scale=.68f+(i%4)*.14f;
                PlantGeometry.Lobe(faces,Food(bowl.RadiusX*.55f*scale*Cos(a),bowl.RadiusY*.50f*scale*Sin(a),z+(i%2)*.19f),
                    new(radius*1.08f,radius*.86f,radius*.56f));
            }
        }

        void Leaves(float x,float y,float size)
        {
            var root=Food(x,y,0);
            for(int i=0;i<4;i++)
            {
                float a=Tau*(i+.19f)/4;
                PlantGeometry.Blade(faces,root,root+new Vector3(Cos(a)*size*2.05f,Sin(a)*size*1.53f,size*.58f),size*.63f,.36f);
            }
        }

        void Petal(float x,float y,float size)
        {
            var root=Food(x,y,.12f);
            PlantGeometry.Blade(faces,root+new Vector3(-.92f,-.4f,0),root+new Vector3(.86f,.38f,.74f),size,.20f);
        }

        void Spoon(float side)
        {
            var scoop=Food(.8f*side,-.28f,.22f);
            PlantGeometry.Lobe(faces,scoop,new(1.18f,1.64f,.31f));
            var neck=scoop+new Vector3(.53f*side,-.95f,.43f);
            var tip=Food(4.63f*side,-2.59f,3.83f);
            PickupVessel.Bottle(faces,neck,tip,.33f,.22f,new Ring(0,.84f),
                new Ring(Vector3.Distance(neck,tip)*.41f,.86f),new Ring(Vector3.Distance(neck,tip),1.04f));
        }

        void Handle(int side)
        {
            var point=foot+new Vector3(side*(bowl.RadiusX*.96f),.09f,bowl.Rim-.46f);
            var begin=faces.Count;
            PickupVessel.Handle(faces,point,1.36f,.86f,.43f);
            for(int i=begin;i<faces.Count;i++)
            {
                var f=faces[i];
                Vector3 Rotate(Vector3 p)
                {
                    var d=p-point;
                    return point+new Vector3(d.X,-d.Z,d.Y);
                }
                faces[i]=new(Rotate(f.A),Rotate(f.B),Rotate(f.C),new(f.Normal.X,-f.Normal.Z,f.Normal.Y),f.CastsShadow);
            }
        }

        void Cracker()
        {
            var a=foot+new Vector3(5.08f,.91f,.57f);var b=foot+new Vector3(7.75f,.46f,.62f);
            var c=foot+new Vector3(8.26f,2.91f,.47f);var d=foot+new Vector3(5.46f,3.10f,.37f);
            PickupVessel.ThinTriangle(faces,a,b,c,.57f);
            PickupVessel.ThinTriangle(faces,a,c,d,.57f);
        }

        void Garnish(float side)
        {
            var root=Food(2.03f*side,-.36f,.21f);
            var tip=Food(5.37f*side,-2.44f,2.7f);
            PlantGeometry.Blade(faces,root,tip,1.65f,.36f);
        }
    }
}
