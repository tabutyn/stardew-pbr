using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class GatheredPlants
{
    internal static ForageForm Frame(int slot)=>slot switch
    {
        69 or >=628 and <=633 or 835=>ForageForm.FruitSaplingBag,
        188=>ForageForm.GreenBean,277=>ForageForm.WiltedBouquet,278=>ForageForm.BokChoy,
        376=>ForageForm.Poppy,421=>ForageForm.Sunflower,458=>ForageForm.Bouquet,
        591=>ForageForm.Tulip,593=>ForageForm.SummerSpangle,595=>ForageForm.FairyRose,597=>ForageForm.BlueJazz,
        747=>ForageForm.RottenPlant,748=>ForageForm.RottenLeaves,815=>ForageForm.PickedTeaLeaves,
        _=>ForageForm.None
    };

    internal static bool Foliage(ForageForm art)=>art is >=ForageForm.FruitSaplingBag and <=ForageForm.PickedTeaLeaves;

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        switch(art)
        {
            case ForageForm.FruitSaplingBag:Sapling();break;
            case ForageForm.GreenBean:Bean();break;
            case ForageForm.WiltedBouquet:Bundle(true);break;
            case ForageForm.Bouquet:Bundle(false);break;
            case ForageForm.BokChoy:Greens(false);break;
            case ForageForm.PickedTeaLeaves:Greens(true);break;
            case ForageForm.Poppy:Flower(8.22f,2.87f,7.76f,5,2.59f,.95f,1);break;
            case ForageForm.Sunflower:Flower(7.67f,3.82f,9.49f,11,3.09f,.86f,2);break;
            case ForageForm.Tulip:Flower(8.23f,3.45f,6.90f,5,2.84f,1.49f,3);break;
            case ForageForm.SummerSpangle:Flower(8.06f,5.13f,7.19f,5,2.80f,.67f,2);break;
            case ForageForm.FairyRose:Flower(8.22f,4.18f,8.14f,7,2.69f,1.42f,4);break;
            case ForageForm.BlueJazz:Flower(7.80f,4.03f,8.36f,6,2.84f,1.05f,0);break;
            case ForageForm.RottenPlant:Compost(false);break;
            case ForageForm.RottenLeaves:Compost(true);break;
        }
        PlantGeometry.Seat(faces);
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        void Stem(Vector3 a,Vector3 b,float start,float tip)=>PlantGeometry.Stem(faces,a,b,start,tip);
        void Leaf(Vector3 a,Vector3 b,float span,float arch)=>PlantGeometry.Blade(faces,a,b,span,arch);
        void Bulb(Vector3 p,float x,float y,float z)=>PlantGeometry.Lobe(faces,p,new(x,y,z));

        void Sapling()
        {
            // The carried sapling comes in a tied bag. Its stem
            // originates above the knot, before it is planted.
            var bag=At(5.41f,12.48f,0);
            PickupVessel.Turn(faces,bag,4.58f,3.56f,20,true,new(0,.68f),
                new(.69f,.92f),new(2.93f,1),new(4.07f,.87f),new(5.09f,.65f),new(5.31f,.43f));
            var knot=At(8.40f,8.93f,4.12f);
            Bulb(knot,1.99f,1.39f,1.43f);
            PickupVessel.Loop(faces,knot+new Vector3(.31f,-.54f,.27f),
                new(1.26f,0,0),new(0,.55f,.66f),.32f);
            var fork=At(10.58f,5.37f,6.66f);
            Stem(knot,fork,.49f,.41f);
            Stem(fork,At(11.28f,1.64f,8.16f),.41f,.24f);
            Leaf(fork,At(8.17f,3.92f,7.02f),1.12f,.51f);
            Leaf(fork,At(13.94f,6.28f,6.91f),.93f,.48f);
            Leaf(Vector3.Lerp(knot,fork,.53f),At(14.04f,9.19f,5.51f),.98f,.45f);
        }

        void Bean()
        {
            var joints=new[]{At(4.21f,4.12f,1.69f),At(4.91f,7.23f,1.73f),At(6.57f,10.26f,1.44f),
                At(9.43f,12.19f,1.20f),At(12.53f,12.55f,.81f),At(14.08f,11.87f,.69f)};
            for(int i=0;i<joints.Length-1;i++)
            {
                float a=1.03f-.14f*i,b=.99f-.153f*i;
                var p=joints[i];var q=joints[i+1];
                PickupVessel.Bottle(faces,p,q,a,a*.85f,new Ring(0,1),new Ring(Vector3.Distance(p,q),b/a));
                Bulb(p,a*.74f,a*.61f,a*.57f);
            }
            Stem(joints[0],At(6.72f,2.37f,2.02f),.34f,.19f);
        }

        void Greens(bool tea)
        {
            var basePoint=At(7.63f,13.04f,0);
            Bulb(basePoint+new Vector3(0,0,tea?.73f:1.38f),tea?1.76f:2.42f,
                tea?1.19f:2.05f,tea?.61f:1.38f);
            foreach(var (x,y,z) in new[]{(4.09f,5.51f,4.30f),(6.48f,3.32f,6.37f),
                (9.42f,4.77f,5.32f),(12.52f,5.10f,5.66f),(12.60f,9.82f,3.98f),(5.72f,10.9f,2.50f)})
            {
                var hub=basePoint+new Vector3((x-8)*.197f,-.71f,.94f);
                Leaf(hub,At(x,y,tea?z*.54f:z),tea?1.35f:1.79f,tea?.47f:1.03f);
            }
        }

        void Bundle(bool wilt)
        {
            var bottom=At(7.62f,13.96f,.58f);
            for(int i=0;i<5;i++)
            {
                float a=Tau*(i+.11f)/5;
                var root=bottom+new Vector3(.56f*Cos(a),.43f*Sin(a),.31f);
                var bend=root+new Vector3(2.24f*Cos(a),1.02f*Sin(a),wilt?2.87f:4.82f);
                var head=At(8.07f+4.11f*Cos(a),5.20f+2.28f*Sin(a),wilt?2.49f+(i%3)*.78f:6.39f+(i%3)*.87f);
                Stem(root,bend,.37f,.32f);
                Stem(bend,head,.32f,.27f);
                Leaf(Vector3.Lerp(root,bend,.65f),At(9.54f+3.4f*Cos(a),9.15f+1.18f*Sin(a),2.84f),
                    wilt?.67f:1.08f,wilt?.36f:.43f);
                if(wilt)Bulb(head,.97f,.68f,.68f);
                else Blossom(head,2.03f+i%2*.29f,.76f,5,i*.17f);
            }
            PickupVessel.Loop(faces,bottom+new Vector3(-.02f,.03f,1.38f),
                new(1.70f,0,0),new(0,1.04f,.29f),.31f);
        }

        void Flower(float centerX,float row,float z,int petals,float radius,float depth,int leaves)
        {
            var root=At(7.91f,14.09f,.36f);
            var middle=At(8.16f,9.51f,z*.38f);
            var bloom=At(centerX,row,z);
            Stem(root,middle,.54f,.44f);
            Stem(middle,bloom,.44f,.33f);
            for(int i=0;i<leaves;i++)
            {
                float side=i%2==0?-1:1;
                var start=Vector3.Lerp(root,middle,.60f+i*.10f);
                var tip=At(8.0f+side*(4.11f-i*.42f),9.19f+i*.84f,z*.30f+i*.25f);
                Leaf(start,tip,1.19f-.13f*i,.60f);
            }
            Blossom(bloom,radius,depth,petals,.16f);
        }

        void Blossom(Vector3 center,float radius,float depth,int petals,float phase)
        {
            Bulb(center,radius*.69f,depth,radius*.68f);
            for(int i=0;i<petals;i++)
            {
                float a=Tau*i/petals+phase;
                var p=center+new Vector3(radius*.83f*Cos(a),depth*.38f+Cos(a)*depth*.1f,radius*.79f*Sin(a));
                Bulb(p,radius*.47f,depth*.78f,radius*.42f);
            }
        }

        void Compost(bool scattered)
        {
            for(int i=0;i<(scattered?5:8);i++)
            {
                float a=Tau*(i*.618034f+.09f);
                var basePoint=At(8.22f+4.25f*Cos(a),11.47f+2.44f*Sin(a),0);
                float h=scattered?.68f+(i%3)*.35f:1.68f+(i%3)*.84f;
                PickupVessel.Turn(faces,basePoint,1.61f+(i%3)*.41f,1.37f,14,false,
                    new(0,.69f),new(h*.38f,.94f),new(h*.77f,1),new(h,.59f));
                Leaf(basePoint+Vector3.UnitZ*h*.75f,basePoint+new Vector3(2.19f*Cos(a),1.53f*Sin(a),h*.68f),
                    .71f,.35f);
            }
        }
    }
}
