using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal static class MineralPickups
{
    readonly record struct Band(float Height,float Radius,float Lean=0);

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 Point(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        Vector3 Ground(float x,float row)=>Point(x,row,0);
        switch(art)
        {
            case ForageForm.Emerald:
                Crown(Ground(7.95f,10.1f),4.7f,2.9f,8,.29f,0,
                    new(0,.34f),new(1.7f,.72f),new(2.9f,1),new(4.55f,.68f),new(4.85f,.50f));
                break;
            case ForageForm.Aquamarine:
                Crown(Ground(8.18f,10.6f),5.45f,4.0f,10,.24f,.1f,
                    new(0,.49f),new(1.65f,.83f),new(3.5f,1),new(5.15f,.86f),new(6.05f,.55f));
                break;
            case ForageForm.Ruby:
                Crown(Ground(7.95f,10.15f),4.15f,3.28f,8,.29f,.08f,
                    new(0,.48f),new(1.72f,.78f),new(4.35f,1),new(6.25f,.77f),new(7.15f,.51f,-.31f));
                break;
            case ForageForm.Amethyst:
                Crown(Ground(6.25f,10.95f),4.85f,3.48f,8,.20f,.1f,
                    new(0,.55f),new(2.5f,1),new(4.5f,.8f),new(5.45f,.50f,-.35f));
                Crown(Ground(10.15f,8.8f),4.68f,3.92f,7,.52f,.13f,
                    new(0,.46f),new(2.35f,.86f),new(3.92f,1),new(5.9f,.60f),new(6.35f,.34f));
                break;
            case ForageForm.Topaz:
                Crown(Ground(8.05f,11.6f),5.35f,4.23f,10,.24f,.11f,
                    new(0,.55f),new(1.22f,.91f),new(2.7f,1),new(4.0f,.70f),new(4.55f,.45f));
                break;
            case ForageForm.Jade:
                Crown(Ground(8.38f,11.24f),4.0f,3.25f,14,.12f,.13f,
                    new(0,.49f),new(1.22f,.83f),new(3.92f,1),new(5.9f,.68f,-.28f),
                    new(7.27f,.43f,-.53f),new(7.82f,.16f,-.67f));
                break;
            case ForageForm.Diamond:
                Crown(Ground(7.94f,10.9f),6.0f,4.35f,8,.39f,0,
                    new(0,.18f),new(1.9f,.55f),new(3.8f,1),new(4.65f,.94f),
                    new(6.2f,.59f),new(6.46f,.41f));
                break;
            case ForageForm.PrismaticShard:
                Crown(Ground(7.9f,10.75f),6.8f,4.85f,10,.32f,.08f,
                    new(0,.43f),new(1.75f,.69f),new(4.4f,1),new(6.15f,.96f),
                    new(8.02f,.60f,.38f),new(8.3f,.32f,.48f));
                break;
            case ForageForm.Quartz:
            case ForageForm.FireQuartz:
                Quartz(art==ForageForm.FireQuartz);
                break;
            case ForageForm.FrozenTear:
                Crown(Ground(7.4f,11.23f),3.3f,2.53f,14,.21f,.06f,
                    new(0,.37f),new(1.42f,.94f),new(3.38f,1),new(4.6f,.7f,-.16f),
                    new(6.7f,.33f,-.42f),new(7.75f,.07f,-.52f));
                break;
            case ForageForm.EarthCrystal:
                Crown(Ground(8.0f,11.3f),4.77f,3.11f,7,.06f,.14f,
                    new(0,.3f),new(1.45f,.63f),new(2.9f,1),new(4.9f,.70f),new(5.72f,.30f,-.23f));
                break;
            case ForageForm.Geode:
                // Upright, gently elongated ellipsoid with a rounded base.
                Crown(Ground(8.14f,13.68f),4.6f,4.32f,24,0,.015f,
                    new(0,.13f),new(.45f,.43f),new(1.4f,.71f),new(3,.93f),new(4.95f,1),
                    new(6.9f,.93f),new(8.5f,.71f),new(9.45f,.43f),new(9.9f,.13f));
                break;
            case ForageForm.FrozenGeode:
                Crown(Ground(8.04f,11.8f),4.97f,3.65f,7,.24f,.08f,
                    new(0,.74f),new(1.17f,.98f),new(2.33f,1),new(4.31f,.79f),
                    new(6.02f,.58f,-.31f),new(8.43f,.28f,-.52f),new(9.22f,.08f,-.47f));
                break;
            case ForageForm.MagmaGeode:
                Crown(Ground(8.9f,11.75f),4.55f,3.55f,11,.17f,.19f,
                    new(0,.53f),new(1.62f,.87f),new(3.26f,1),new(4.15f,.93f),
                    new(4.67f,.99f),new(6.5f,.83f,-.25f),new(7.95f,.44f,-.33f),new(8.2f,.16f,-.29f));
                break;
            case ForageForm.OmniGeode:
                Crown(Ground(8.03f,10.65f),7.82f,5.62f,13,.13f,.20f,
                    new(0,.46f),new(1.85f,.76f),new(3.46f,1),new(4.7f,.95f),
                    new(6.65f,.81f,-.15f),new(7.72f,.6f,-.40f),new(8.51f,.30f,-.43f));
                break;
            case ForageForm.Bar:Ingot(11.3f,5.95f,3.55f,.9f);break;
            case ForageForm.IridiumBar:Ingot(11.65f,6.6f,3.75f,1.13f);break;
            case ForageForm.RefinedQuartz:Ingot(10.02f,3.88f,2.8f,.78f);break;
            case ForageForm.RadioactiveBar:Ingot(12.22f,6.5f,4.0f,1.05f);break;
            case ForageForm.CopperOre:
                Crown(Ground(8.2f,9.75f),2.23f,1.63f,7,.21f,.17f,
                    new(0,.41f),new(.76f,.86f),new(1.64f,1),new(2.32f,.62f,-.32f),new(2.68f,.20f,-.43f));
                Crown(Ground(8.88f,7.95f),1.5f,1.17f,6,.32f,.1f,
                    new(0,.55f),new(1.05f,1),new(1.85f,.62f));
                break;
            case ForageForm.IronOre:
                Crown(Ground(7.45f,10.48f),3.35f,2.83f,8,.13f,.12f,
                    new(0,.49f),new(1.04f,.88f),new(2.35f,1),new(3.77f,.73f),new(4.5f,.34f,-.24f));
                Crown(Ground(10.98f,10.38f),2.93f,2.05f,7,.42f,.13f,
                    new(0,.42f),new(.83f,1),new(1.84f,.93f),new(2.58f,.47f,.21f));
                break;
            case ForageForm.Coal:
                Crown(Ground(7.7f,10.3f),3.17f,2.43f,9,.33f,.21f,
                    new(0,.58f),new(1.1f,.99f),new(2.68f,.96f),new(3.72f,.72f,.39f),new(4.2f,.34f,.47f));
                Crown(Ground(9.65f,10.77f),1.6f,1.28f,7,.27f,.13f,
                    new(0,.50f),new(.74f,1),new(2.08f,.79f),new(2.54f,.42f,.18f));
                break;
            case ForageForm.GoldOre:
                Crown(Ground(7.93f,10.22f),4.08f,3.11f,10,.2f,.20f,
                    new(0,.46f),new(1.12f,.81f),new(2.2f,1),new(3.29f,.82f),new(4.0f,.62f,-.32f));
                break;
            case ForageForm.IridiumOre:
                Crown(Ground(7.97f,10.11f),3.2f,2.91f,8,.35f,.17f,
                    new(0,.39f),new(.86f,.78f),new(1.61f,1),new(2.33f,.85f),new(3.07f,.49f));
                Spike(Point(7.56f,9.54f,1.38f),Point(7.22f,4.1f,5.64f),1.15f,.28f,5,.18f);
                Spike(Point(8.42f,9.8f,1.39f),Point(12.64f,8.5f,3.28f),1.04f,.35f,5,.19f);
                Spike(Point(6.64f,10.11f,.94f),Point(3.55f,7.22f,2.93f),1.16f,.28f,5,.35f);
                break;
            case ForageForm.RadioactiveOre:
                Crown(Ground(8.02f,10.3f),2.85f,2.45f,11,.10f,.19f,
                    new(0,.43f),new(.98f,.85f),new(2.31f,1),new(3.61f,.80f),new(4.31f,.47f,-.2f));
                break;
            case ForageForm.CinderShard:Cinder();break;
            default:Specimen();break;
        }
        if(art>=ForageForm.Alamite)PlantGeometry.Seat(faces);
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true,
            physicalStencil:art is ForageForm.CopperOre or ForageForm.Geode or ForageForm.IronOre or
                ForageForm.GoldOre or ForageForm.IridiumOre or ForageForm.Quartz,
            floatHeight:art is ForageForm.CopperOre or ForageForm.Geode ? .8f : 0);

        void Specimen()
        {
            switch(art)
            {
                case ForageForm.Alamite:
                    Matrix(7.82f,12.45f,5.82f,3.45f,1.95f);
                    Pointed(4.39f,11.90f,5.04f,6.46f,1.48f,4.34f,1.36f,.51f,5);
                    Pointed(7.96f,11.26f,7.19f,4.34f,1.26f,6.08f,1.60f,.63f,5);
                    Pointed(10.73f,12.0f,11.81f,7.54f,.94f,3.78f,1.52f,.71f,5);
                    break;
                case ForageForm.Bixite:
                    Block(8.04f,11.32f,4.62f,3.80f,6.64f,4,.77f,.78f);
                    break;
                case ForageForm.Baryte:
                    Nodules(2.67f,2.13f,5,.52f);
                    Block(6.45f,10.48f,3.12f,2.89f,5.89f,5,.56f,.23f);
                    Block(10.43f,9.8f,2.68f,2.34f,6.11f,5,.71f,.41f);
                    break;
                case ForageForm.Aerinite:
                    Matrix(8.12f,12.73f,5.67f,3.46f,2.84f);
                    Pointed(6.09f,11.75f,3.65f,5.75f,1.8f,5.85f,1.87f,.59f,6);
                    Pointed(8.14f,11.22f,7.75f,4.72f,1.9f,6.35f,1.47f,.37f,6);
                    Pointed(10.08f,11.55f,12.17f,5.07f,1.83f,6.62f,1.66f,.47f,6);
                    break;
                case ForageForm.Calcite:
                    Matrix(7.88f,12.61f,4.71f,2.86f,1.71f);
                    Pointed(6.67f,12.20f,4.75f,6.50f,1.1f,6.21f,1.68f,.21f,5);
                    Pointed(7.92f,12.0f,8.03f,4.52f,1.05f,7.25f,2.27f,.44f,6);
                    Pointed(9.01f,12.21f,11.23f,7.17f,1.22f,5.35f,1.26f,.31f,5);
                    break;
                case ForageForm.Dolomite:
                    Matrix(8.00f,12.81f,5.23f,3.42f,2.23f);
                    Pointed(6.01f,11.23f,3.85f,7.16f,1.49f,5.08f,1.72f,.46f,5);
                    Pointed(7.90f,11.63f,7.22f,5.06f,1.52f,6.68f,1.94f,.21f,6);
                    Pointed(9.76f,11.64f,11.9f,8.06f,1.52f,4.97f,1.51f,.36f,5);
                    break;
                case ForageForm.Esperite:
                    Block(7.82f,12.45f,5.72f,3.79f,5.65f,8,.45f,.08f);
                    Nodules(1.97f,1.54f,4,1.74f);
                    break;
                case ForageForm.Fluorapatite:
                    Block(8.55f,11.51f,3.30f,2.63f,7.91f,6,.69f,.18f);
                    break;
                case ForageForm.Geminite:
                    Matrix(8.13f,12.62f,5.21f,3.71f,2.15f);
                    Pointed(4.87f,11.31f,4.75f,6.98f,1.54f,4.82f,1.43f,.47f,6);
                    Pointed(8.58f,11.49f,9.61f,4.85f,1.35f,7.14f,1.62f,.51f,6);
                    Pointed(10.91f,12.22f,12.11f,8.52f,1.17f,4.98f,1.22f,.38f,5);
                    break;
                case ForageForm.Helvite:
                    Block(8.21f,12.21f,4.14f,3.18f,8.36f,7,.67f,.10f);
                    break;
                case ForageForm.Jamborite:
                    Crown(Ground(8.08f,11.91f),3.37f,2.83f,9,.13f,.19f,
                        new(0,.57f),new(.81f,.95f),new(2.27f,1),new(3.94f,.72f),new(4.73f,.36f));
                    for(int k=0;k<7;k++)
                    {
                        float a=Tau*(k+.09f)/7;
                        var root=Point(8.02f+Cos(a)*1.99f,10.26f+Sin(a)*1.31f,2.32f);
                        var tip=root+new Vector3(Cos(a)*2.94f,Sin(a)*2.3f,1.47f+k%3*.52f);
                        Spike(root,tip,1.04f,.13f,5,.28f);
                    }
                    break;
                case ForageForm.Jagoite:
                    Nodules(2.81f,2.47f,4,0);
                    Crown(Ground(9.04f,10.82f),3.02f,2.42f,9,.31f,.13f,
                        new(0,.58f),new(1.08f,.83f),new(2.71f,1),new(4.13f,.81f),new(4.91f,.47f));
                    break;
                case ForageForm.Kyanite:
                    Block(8.28f,11.95f,4.84f,3.52f,7.24f,7,.64f,.13f);
                    break;
                case ForageForm.Lunarite:
                    Matrix(7.82f,12.24f,5.97f,4.15f,3.01f);
                    Nodules(2.55f,2.09f,5,1.58f);
                    break;
                case ForageForm.Malachite:
                    Polish(8.03f,12.37f,5.71f,4.18f,2.79f,.52f);
                    break;
                case ForageForm.Neptunite:
                    Blade(2.51f,13.22f,13.12f,4.36f,1.83f,1.71f,4);
                    break;
                case ForageForm.LemonStone:
                    Polish(7.97f,11.67f,4.41f,3.38f,3.41f,.43f);
                    break;
                case ForageForm.Nekoite:
                    Exposed(5.62f,4.21f,4.47f);
                    break;
                case ForageForm.Orpiment:
                    Crown(Ground(7.87f,12.18f),5.25f,4.04f,10,.22f,.20f,
                        new(0,.62f),new(1.78f,.92f),new(3.81f,1),new(5.44f,.94f,-.28f),
                        new(7.18f,.72f,-.82f),new(7.68f,.31f,-1.13f));
                    break;
                case ForageForm.PetrifiedSlime:
                    Block(8.17f,12.47f,5.39f,4.05f,4.60f,9,.69f,.03f);
                    break;
                case ForageForm.ThunderEgg:
                    Exposed(4.74f,3.79f,4.44f);
                    break;
                case ForageForm.Pyrite:
                    Block(5.12f,12.82f,3.0f,2.47f,4.48f,4,.82f,.52f);
                    Block(10.41f,12.58f,3.27f,2.72f,4.87f,4,.87f,.41f);
                    Block(8.06f,10.42f,3.31f,2.70f,7.12f,4,.83f,.65f);
                    break;
                case ForageForm.OceanStone:
                    Matrix(8.14f,12.56f,5.89f,4.05f,2.44f);
                    Pointed(5.08f,11.8f,3.51f,6.84f,1.56f,5.14f,1.52f,.31f,5);
                    Pointed(8.62f,11.1f,8.43f,4.68f,1.56f,7.08f,1.44f,.39f,6);
                    Pointed(10.74f,11.78f,12.38f,6.85f,1.38f,5.61f,1.32f,.31f,6);
                    break;
                case ForageForm.GhostCrystal:
                    Matrix(8.03f,12.31f,3.64f,2.51f,1.71f);
                    Pointed(6.32f,11.39f,2.78f,7.30f,1.02f,3.95f,1.18f,.25f,5);
                    Pointed(8.33f,11.65f,8.48f,5.42f,1.14f,7.03f,1.98f,.58f,6);
                    Pointed(9.77f,11.67f,13.03f,7.38f,1.01f,4.82f,1.33f,.27f,5);
                    break;
                case ForageForm.Tigerseye:
                    Polish(8.06f,12.19f,5.11f,3.75f,3.49f,.62f);
                    break;
                case ForageForm.Jasper:
                    Crown(Ground(8.04f,12.29f),3.81f,3.18f,11,.32f,.16f,
                        new(0,.65f),new(1.65f,.9f),new(3.44f,1),new(5.69f,.88f,-.39f),
                        new(6.82f,.72f,-.82f),new(7.17f,.39f,-.91f));
                    break;
                case ForageForm.Opal:
                    Polish(8.13f,12.05f,6.14f,4.19f,2.35f,.64f);
                    break;
                case ForageForm.FireOpal:
                    Polish(8.0f,12.39f,6.58f,4.02f,2.54f,.39f);
                    break;
                case ForageForm.Celestine:
                    Blade(5.09f,13.43f,10.98f,3.43f,2.47f,3.02f,6);
                    break;
                case ForageForm.Marble:
                    Block(8.16f,12.20f,5.89f,4.07f,4.83f,5,.64f,.18f);
                    break;
                case ForageForm.Sandstone:
                    Block(8.08f,12.19f,5.72f,4.22f,4.61f,4,.92f,.77f);
                    break;
                case ForageForm.Granite:
                    Block(8.06f,12.42f,5.52f,4.43f,4.52f,4,.88f,.71f);
                    break;
                case ForageForm.Basalt:
                    Matrix(7.82f,12.54f,6.08f,4.17f,2.64f);
                    Block(8.03f,11.10f,4.41f,3.38f,5.63f,8,.60f,.21f);
                    break;
                case ForageForm.Limestone:
                    Polish(8.12f,12.57f,4.82f,3.42f,3.52f,.75f);
                    break;
                case ForageForm.Soapstone:
                    Nodules(2.43f,2.2f,4,0);
                    Block(9.17f,10.60f,3.66f,2.93f,6.27f,7,.79f,.49f);
                    break;
                case ForageForm.Hematite:
                    Matrix(8.03f,12.19f,5.11f,3.75f,3.53f);
                    Nodules(1.51f,1.24f,6,2.25f);
                    break;
                case ForageForm.Mudstone:
                    Crown(Ground(8.19f,13.24f),6.16f,3.61f,8,.43f,.20f,
                        new(0,.68f),new(.92f,.91f),new(2.61f,1),new(4.42f,.62f),new(6.27f,.28f,.45f));
                    break;
                case ForageForm.Obsidian:
                    Crown(Ground(8.28f,12.72f),4.83f,3.64f,7,.29f,.10f,
                        new(0,.57f),new(.98f,.83f),new(2.41f,1),new(4.47f,.86f),
                        new(6.42f,.55f,-.29f),new(7.06f,.21f,-.62f));
                    break;
                case ForageForm.Slate:
                    Blade(4.18f,12.88f,11.66f,6.02f,2.94f,1.24f,5);
                    break;
                case ForageForm.FairyStone:
                    Matrix(8.02f,12.58f,5.91f,3.86f,2.48f);
                    Nodules(2.18f,1.84f,5,1.53f);
                    Block(8.02f,11.45f,3.11f,2.59f,5.97f,7,.55f,.37f);
                    break;
                case ForageForm.StarShards:
                    Matrix(8.24f,13.12f,4.31f,2.96f,2.14f);
                    Pointed(7.54f,11.66f,7.58f,3.26f,1.18f,8.21f,1.78f,.34f,6);
                    Pointed(6.33f,12.24f,3.33f,7.91f,1.16f,5.31f,1.44f,.31f,5);
                    Pointed(9.33f,12.47f,12.68f,8.73f,1.11f,4.92f,1.63f,.33f,5);
                    break;
            }

            void Matrix(float x,float y,float w,float d,float h)=>
                Crown(Ground(x,y),w,d,11,.16f,.20f,new(0,.57f),new(h*.42f,.93f),
                    new(h*.72f,1),new(h,.65f));

            void Pointed(float x,float y,float tipX,float tipY,float z,float tipZ,float r,float point,int sides)=>
                Spike(Point(x,y,z),Point(tipX,tipY,tipZ),r,point,sides,.19f);

            void Block(float x,float y,float w,float d,float h,int sides,float cap,float phase)=>
                Crown(Ground(x,y),w,d,sides,phase,.088f,new(0,.76f),new(h*.16f,.97f),
                    new(h*.67f,1),new(h*.90f,cap),new(h,cap*.81f));

            void Polish(float x,float y,float w,float d,float h,float cap)=>
                Crown(Ground(x,y),w,d,16,.12f,.033f,new(0,.70f),new(h*.32f,.95f),new(h*.58f,1),
                    new(h*.89f,.82f),new(h,cap));

            void Nodules(float w,float d,int count,float z)
            {
                for(int k=0;k<count;k++)
                {
                    float a=Tau*(k+.16f)/count,h=w*(.86f+(k%3)*.23f);
                    var root=Point(8.06f+2.31f*Cos(a),11.73f+1.51f*Sin(a),z+(k%2)*.18f);
                    Crown(root,w,d,7,a,.17f,new(0,.55f),new(h*.44f,.94f),new(h*.70f,1),new(h,.53f));
                }
            }

            void Exposed(float w,float d,float h)
            {
                // The specimen is a cut half with crystals below the
                // exposed lip, rather than a solid purple or pink cap.
                var basePoint=Ground(8.0f,12.49f);
                PickupVessel.Turn(faces,basePoint,w,d,19,false,
                    new(0,.51f),new(h*.4f,.82f),new(h*.75f,1),new(h,.96f),
                    new(h+.12f,.75f),new(h-.91f,.66f),new(h-1.57f,.44f));
                for(int k=0;k<6;k++)
                {
                    float a=Tau*(k+.17f)/6;
                    var center=basePoint+new Vector3(w*.41f*Cos(a),d*.37f*Sin(a),h-1.29f);
                    Crown(center,.91f,.76f,5,a,.09f,new(0,.82f),new(.47f,1),
                        new(1.08f+(k%3)*.23f,.28f));
                }
            }

            void Blade(float x,float y,float tx,float ty,float w,float z,int sides)
            {
                var a=Point(x,y,z*.52f);
                var b=Point(tx,ty,z*.74f);
                Spike(a,b,w,w*.38f,sides,.24f);
            }
        }

        void Ingot(float length,float breadth,float rise,float clip)
        {
            // All three planes use the same diagonal in world space.
            // The smaller flat top and clipped corners retain the mold
            // edge without changing the planted footprint.
            var center=Ground(8.02f,10.41f);
            var along=Vector3.Normalize(new Vector3(.675f,-.738f,0));
            var across=new Vector3(-along.Y,along.X,0);
            Vector2[] corners=new Vector2[8];
            float east=length*.5f,north=breadth*.5f;
            corners[0]=new(east,north-clip);
            corners[1]=new(east-clip,north);
            corners[2]=new(-east+clip,north);
            corners[3]=new(-east,north-clip);
            corners[4]=new(-east,-north+clip);
            corners[5]=new(-east+clip,-north);
            corners[6]=new(east-clip,-north);
            corners[7]=new(east,-north+clip);

            Vector3 Corner(int i,float height,float scale)
            {
                var v=corners[i%8];
                return center+scale*(along*v.X+across*v.Y)+Vector3.UnitZ*height;
            }
            for(int i=0;i<8;i++)
            {
                var foot=Corner(i,0,.83f);var nextFoot=Corner(i+1,0,.83f);
                var lower=Corner(i,rise*.26f,1);var nextLower=Corner(i+1,rise*.26f,1);
                var bevel=Corner(i,rise*.79f,.93f);var nextBevel=Corner(i+1,rise*.79f,.93f);
                var crown=Corner(i,rise,.79f);var nextCrown=Corner(i+1,rise,.79f);
                SpriteProfiles.Quad(faces,foot,nextFoot,nextLower,lower);
                SpriteProfiles.Quad(faces,lower,nextLower,nextBevel,bevel);
                SpriteProfiles.Quad(faces,bevel,nextBevel,nextCrown,crown);
                Cap(center,nextFoot,foot);
                Cap(center+Vector3.UnitZ*rise,crown,nextCrown);
            }
        }

        void Cinder()
        {
            Lobe(Point(8.15f,12.7f,1.22f),new(3.56f,2.28f,1.22f));
            Spike(Point(7.1f,12.43f,1.39f),Point(7.65f,3.0f,8.75f),1.55f,.39f,5,.2f);
            Spike(Point(8.75f,12.1f,1.44f),Point(12.91f,6.24f,7.5f),1.62f,.48f,5,.32f);
            Spike(Point(6.93f,12.05f,1.25f),Point(3.76f,8.9f,4.37f),1.23f,.33f,5,.4f);
            Spike(Point(8.83f,13.19f,1.05f),Point(12.0f,13.81f,2.77f),1.08f,.29f,5,.18f);
            Spike(Point(6.61f,13.46f,.78f),Point(4.7f,14.39f,1.77f),.83f,.27f,5,.3f);
        }

        void Quartz(bool fire)
        {
            var stem=Point(7.15f,12.45f,1.29f);
            Spike(stem,Point(fire?8.8f:6.16f,4.7f,7.36f),2.47f,fire?.47f:.64f,6,.15f);
            Spike(Point(8.97f,13.08f,1.14f),Point(11.85f,8.25f,5.87f),
                fire?1.85f:1.71f,.39f,5,.32f);
            Spike(Point(5.75f,13.75f,1.05f),Point(fire?2.27f:1.38f,fire?8.83f:9.68f,3.91f),
                1.62f,.26f,5,.20f);
            Spike(Point(7.45f,14.2f,.68f),Point(fire?10.95f:9.53f,12,3.45f),
                1.35f,.46f,5,.14f);
            Lobe(Point(7.9f,13.33f,1.35f),new(3.75f,2.34f,1.35f));
        }

        void Crown(Vector3 center,float wide,float deep,int sides,float phase,float irregularity,params Band[] bands)
        {
            Vector3 Vertex(int i,int level)
            {
                var section=bands[level];
                float angle=phase+(i%sides)*Tau/sides;
                float rough=1+irregularity*(.61f*Cos(angle*3.0f)+.24f*Sin(angle*5));
                return center+new Vector3(section.Lean+wide*Cos(angle)*rough*section.Radius,
                    deep*Sin(angle)*rough*section.Radius,section.Height);
            }
            int last=bands.Length-1;
            for(int i=0;i<sides;i++)
            {
                for(int j=0;j<last;j++)
                    SpriteProfiles.Quad(faces,Vertex(i,j),Vertex(i+1,j),Vertex(i+1,j+1),Vertex(i,j+1));
                Cap(center+new Vector3(bands[0].Lean,0,bands[0].Height),Vertex(i+1,0),Vertex(i,0));
                Cap(center+new Vector3(bands[last].Lean,0,bands[last].Height),Vertex(i,last),Vertex(i+1,last));
            }
        }

        void Spike(Vector3 bottom,Vector3 tip,float radius,float point,int sides,float turn)
        {
            var axis=Vector3.Normalize(tip-bottom);
            var side=Vector3.Cross(Vector3.UnitZ,axis);
            side=side.LengthSquared()>.0001f?Vector3.Normalize(side):Vector3.UnitX;
            var across=Vector3.Cross(axis,side);
            Vector3 At(Vector3 center,float r,int i)
            {
                float a=i*Tau/sides+turn;
                var p=center+r*(Cos(a)*side+Sin(a)*across*.78f);
                p.Z=Max(0,p.Z);
                return p;
            }
            var shoulder=Vector3.Lerp(bottom,tip,.67f);
            var flared=Vector3.Lerp(bottom,tip,.33f);
            for(int i=0;i<sides;i++)
            {
                var a=At(bottom,radius*.76f,i);var b=At(bottom,radius*.76f,i+1);
                var c=At(flared,radius,i+1);var d=At(flared,radius,i);
                var e=At(shoulder,radius*.84f,i+1);var f=At(shoulder,radius*.84f,i);
                var g=At(tip,point,i+1);var h=At(tip,point,i);
                SpriteProfiles.Quad(faces,a,b,c,d);
                SpriteProfiles.Quad(faces,d,c,e,f);
                SpriteProfiles.Quad(faces,f,e,g,h);
                Cap(bottom,b,a);
                Cap(tip,h,g);
            }
        }

        void Cap(Vector3 center,Vector3 a,Vector3 b)
        {
            var n=Vector3.Cross(a-center,b-center);
            if(n.LengthSquared()>1e-8f)faces.Add(new(center,a,b,Vector3.Normalize(n)));
        }

        void Lobe(Vector3 p,Vector3 r)=>PlantGeometry.Lobe(faces,p,r);
    }
}
