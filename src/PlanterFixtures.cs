using System.Numerics;

namespace StardewPBR;

internal static class PlanterArt
{
    internal static bool Model(Design design)=>design is >=Design.PottedFlowerSprigs and <=Design.BoxedConifer or
        Design.SpringFlowerBarrel or Design.SummerDecorPot or Design.FallSunflowerPot;

    internal static Design Frame(int slot)=>slot switch
    {
        0=>Design.PottedFlowerSprigs,1=>Design.PottedRosette,2=>Design.PottedVine,3=>Design.PottedSapling,
        4=>Design.PottedBroadleaf,5=>Design.PottedSucculent,6=>Design.PottedForkCactus,7=>Design.PottedRushes,
        48=>Design.SpringFlowerBarrel,49=>Design.SummerDecorPot,50=>Design.FallSunflowerPot,
        184 or 186 or 187=>Design.SeasonBasket,185=>Design.SeasonBlossoms,
        188 or 189 or 190=>Design.SeasonFern,191=>Design.SeasonEmptyPot,
        192=>Design.SeasonDaisy,193=>Design.SeasonSunflower,194=>Design.SeasonBouquet,195=>Design.SeasonBranches,
        196 or 198=>Design.BoxedCactus,197=>Design.BoxedCactusBloom,199=>Design.BoxedEmpty,
        >=200 and <=203=>Design.SeasonHedge,
        204 or 205=>Design.BoxedFlowers,206=>Design.BoxedMushrooms,207=>Design.BoxedConifer,
        _=>Design.None
    };
}

internal sealed partial class Builder
{
    static (int Width,int Depth) PlanterShell(Design design)=>design switch
    {
        Design.PottedFlowerSprigs or Design.PottedSapling or Design.PottedRushes=>(16,9),
        Design.PottedVine or Design.PottedBroadleaf or Design.PottedSucculent or
        Design.SeasonFern or Design.SeasonEmptyPot or Design.SeasonHedge=>(16,10),
        Design.PottedRosette or Design.PottedForkCactus or Design.SeasonBasket or Design.SeasonBlossoms or
        Design.SpringFlowerBarrel or Design.SummerDecorPot or Design.FallSunflowerPot=>(16,11),
        Design.SeasonDaisy or Design.SeasonSunflower or Design.SeasonBouquet or Design.SeasonBranches=>(16,12),
        _=>(16,13)
    };

    float SaplingPot(float center)
    {
        Turn(8,center,6.3f,3.5f,24,(0,.85f),(1.5f,1),(4,1),
            (4,.72f),(2.55f,.68f));
        return 2.55f;
    }

    void Planter(Design design)
    {
        int depth=PlanterShell(design).Depth;
        float center=depth*.51f;
        float soil;
        switch(design)
        {
            case Design.SpringFlowerBarrel:
                Turn(8,center,7.32f,5.26f,24,(0,.72f),(1.30f,.85f),(3.78f,.94f),(7.62f,1),
                    (10.08f,.98f),(11.08f,.91f),(11.64f,.91f),(11.64f,.74f),(9.90f,.73f));
                foreach(float band in new[]{2.65f,7.55f})
                    TurnRings(8,center,7.59f,5.38f,24,false,(band,.94f),(band+.65f,1),
                        (band+1.04f,.97f),(band+1.23f,.92f));
                soil=9.90f;
                break;
            case Design.SummerDecorPot:
                soil=RoundPot(center,7.51f,5.36f,9.12f);
                break;
            case Design.FallSunflowerPot:
                soil=RoundPot(center,6.82f,5.25f,6.32f);
                break;
            case Design.BoxedCactus:
                // The blue rim starts at row 15 and ends at 23.
                // The pot's underside ends one row above the tile.
                soil=SquarePlanter(9,8.2f,1);
                break;
            case Design.BoxedCactusBloom or Design.BoxedEmpty:
                soil=SquarePlanter(depth,8.15f);
                break;
            case Design.BoxedFlowers:
                // Four plank rows sit below a visible strip of soil.
                soil=SquarePlanter(10,6.7f,1);
                break;
            case Design.BoxedMushrooms or Design.BoxedConifer:
                soil=SquarePlanter(depth,8.0f);
                break;
            case Design.PottedFlowerSprigs or Design.PottedRushes:
                soil=RoundPot(center,4.1f,3.95f,7.15f);
                break;
            case Design.PottedVine or Design.PottedBroadleaf or Design.PottedSucculent:
                soil=RoundPot(center,4.95f,4.65f,7.55f);
                break;
            case Design.PottedRosette or Design.PottedForkCactus:
                soil=RoundPot(center,6.4f,4.85f,4.65f);
                break;
            case Design.PottedSapling:
                soil=SaplingPot(center);
                break;
            case Design.SeasonFern or Design.SeasonEmptyPot:
                soil=RoundPot(center,5.58f,4.75f,7.75f);
                break;
            case Design.SeasonBasket or Design.SeasonBlossoms:
                soil=RoundPot(center,5.9f,4.7f,7.15f);
                break;
            case Design.SeasonHedge:
                soil=RoundPot(center,6.25f,4.6f,5.65f);
                break;
            default:
                soil=RoundPot(center,7.15f,5.4f,6.6f);
                break;
        }

        int firstGrowth=faces.Count;
        var parts=new List<Facet>();
        var root=P(8,center,soil);
        switch(design)
        {
            case Design.SpringFlowerBarrel:
                Fan(5.8f,1.3f,7,3.0f);
                Sprig(3.83f,center+.11f,16.95f,2.12f);
                Sprig(10.03f,center+1.35f,24.5f,2.2f);
                Sprig(11.60f,center-1.99f,17.61f,1.97f);
                Sprig(8.34f,center-2.12f,14.49f,1.8f);
                break;
            case Design.SummerDecorPot:
                Fan(8.95f,1.28f,7,3.15f);
                Fan(12.12f,1.25f,6,3.0f);
                Leaf(root,P(6.2f,center+.88f,21.70f),1.35f,1.34f);
                Leaf(root,P(12.85f,center-.24f,19.8f),1.01f,.78f);
                break;
            case Design.FallSunflowerPot:
                FaceFlower(4.42f,22.55f);
                break;
            case Design.PottedFlowerSprigs:
                Sprig(5.0f,center-1.1f,15.1f,1.45f);
                Sprig(8.55f,center+1.6f,17.8f,1.35f);
                Sprig(11.1f,center-.72f,14.5f,1.6f);
                break;
            case Design.PottedRosette:
                Fan(3.7f,1.16f,6,3.2f);
                Fan(7.0f,.81f,5,2.05f);
                Leaf(root,P(9.05f,center+.9f,soil+11.45f),1.25f,1.2f);
                break;
            case Design.PottedVine:
                Vines();
                break;
            case Design.PottedSapling:
                // A single asymmetric stem, with two opposing low
                // shoots and staggered pairs in the split crown. The
                // centerline is column 7 of the native 16 by 32 art.
                Stem(root,P(7.5f,center,23.5f),1.2f,.95f);
                void Shoot(float z,float x,float d,float tip,float width)
                {
                    // A plump leaf with a turned tip. Keep its spread
                    // in elevation as well as in the overhead shadow.
                    var a=P(7.5f,center,z+1.8f);
                    var b=P(x,d,32-d-tip);
                    Stem(a,b,width*.74f,.32f);
                    Bulb(Vector3.Lerp(a,b,.61f),width,1.23f,width*1.32f);
                }
                Shoot(7.4f,1.15f,4.25f,13.25f,2);
                Shoot(7.5f,13.85f,4.9f,14.35f,2);
                Shoot(13.5f,3.4f,3.4f,9.15f,1.8f);
                Shoot(13.7f,13.75f,4.05f,8.3f,2);
                Shoot(17.75f,2.15f,5.35f,4.8f,1.9f);
                Shoot(17.6f,11.85f,5.55f,2.15f,2);
                Shoot(20.7f,6.35f,4.3f,1,1.65f);
                Bulb(P(6.5f,4.4f,24.5f),1.85f,1.1f,1.6f);
                break;
            case Design.PottedBroadleaf:
                // Tips are measured on the native frame. Separate the
                // upright, spreading and low drooping leaves in depth.
                Stem(root,P(8,center,17),.75f,.4f);
                void Blade(float start,float x,float d,float row,float width,float arch)=>
                    Leaf(P(8,center,start),P(x,d,32-row-d),width,arch);
                Blade(13,10.5f,6.4f,1.5f,2.1f,1.5f);
                Blade(12,1.6f,5.8f,3.5f,2.15f,1.35f);
                Blade(14,14.8f,5.5f,4.6f,2.15f,1.55f);
                Blade(12,3,2.4f,9.5f,1.92f,2);
                Blade(13,10,2.6f,8.5f,1.82f,1.8f);
                Blade(11,5.8f,8.7f,7,1.72f,2.45f);
                Blade(11,12,8.4f,10.4f,1.8f,2.65f);
                Blade(10,.8f,2.8f,22.9f,2.2f,5.4f);
                Blade(11,15.4f,2.9f,22.5f,2.25f,5.8f);
                Blade(10,12.8f,.65f,28.2f,1.85f,5);
                break;
            case Design.PottedSucculent:
                Fan(4.1f,1.75f,7,2.75f);
                Fan(7.9f,1.6f,6,2.95f);
                Bulb(P(8.18f,center-.65f,soil+7.85f),2.45f,1.9f,2.8f);
                break;
            case Design.PottedForkCactus:
                Cactus(12.05f,2.1f,true);
                break;
            case Design.PottedRushes:
                for(int i=0;i<7;i++)
                {
                    float a=i*MathF.Tau/7;
                    var baseStem=P(8+1.8f*MathF.Cos(a),center+1.55f*MathF.Sin(a),soil);
                    Leaf(baseStem,P(8+3.38f*MathF.Cos(a),center+2.5f*MathF.Sin(a),
                        soil+8.1f+(i%3)*1.05f),.72f,1.03f);
                }
                break;
            case Design.SeasonBasket:
            case Design.SeasonBlossoms:
                Fan(4.65f,1.59f,7,3.6f);
                Fan(7.65f,1.35f,5,2.75f);
                if(design==Design.SeasonBlossoms)
                {
                    Sprig(4.55f,center-.6f,17.7f,1.7f);
                    Sprig(10.6f,center+.9f,21.25f,1.65f);
                    Sprig(11.95f,center-2.2f,15.45f,1.5f);
                }
                break;
            case Design.SeasonFern:
                Fan(4.8f,1.65f,6,3.8f);
                Fan(8.35f,1.3f,5,3.21f);
                Leaf(P(7.95f,center,soil+3.46f),P(9.25f,center+1.35f,21.05f),1.55f,1.55f);
                break;
            case Design.SeasonDaisy:
            case Design.SeasonSunflower:
                FaceFlower(design==Design.SeasonSunflower?4.6f:4.2f,23.5f);
                break;
            case Design.SeasonBouquet:
                Fan(5.65f,1.18f,6,3.5f);
                Sprig(4.8f,center-.55f,16.05f,2.1f);
                Sprig(10.1f,center+.85f,18.55f,2.06f);
                Sprig(10.6f,center-2.4f,12.45f,1.93f);
                break;
            case Design.SeasonBranches:
                BareBranches();
                break;
            case Design.BoxedCactus:
                // Rows 10..22 sit in front of the blue rim. Place
                // the full green run on the cylinder, with the rounded
                // crown ending at the painted four-pixel tip.
                Turn(8,5.35f,4,1.95f,28,(soil-.2f,.92f),(soil+.8f,1),(12.75f,1),
                    (14.25f,.89f),(15.5f,.6f),(16.12f,.4f));
                break;
            case Design.BoxedCactusBloom:
                Cactus(16.7f,2.9f,true);
                Flower(P(8.1f,center,soil+17.25f),2.65f,7);
                break;
            case Design.SeasonHedge:
                // The blue hedge spreads beyond the pot to both tile
                // edges. Lower branches hide its rim down to row 26.
                foreach(var (x,d,z,rx,rz) in new[]{
                    (3.05f,5f,11f,3.05f,5f),(6f,6.4f,13.3f,3.4f,4f),
                    (10.5f,6f,13.7f,3.4f,4.1f),(13.1f,5f,10.25f,2.9f,5.6f),
                    (4f,2.9f,8.4f,3.7f,4.5f),(8.2f,3.2f,10.4f,4.1f,5.8f),
                    (12.1f,3f,8.45f,3.8f,4.1f)})
                {
                    var end=P(x,d,z);
                    Stem(root,end,.57f,.35f);
                    Bulb(end,rx,2.55f,rz);
                }
                break;
            case Design.BoxedFlowers:
                // Four gold flowers, including the one dipping over
                // the near board. Depth plus height matches each center.
                Sprig(8.5f,7,15.3f,2.1f);
                Sprig(2.5f,5.6f,10.85f,1.45f);
                Sprig(13.5f,6,11.55f,1.45f);
                Sprig(7.5f,2.3f,8.05f,1.45f);
                break;
            case Design.BoxedMushrooms:
                Cap(4.55f,center,8.95f,2.35f);
                Cap(8.3f,center+2.25f,11.15f,3.55f);
                Cap(11.8f,center-.85f,9.65f,2.85f);
                break;
            case Design.BoxedConifer:
                Stem(root,P(7.8f,center+1.0f,23.9f),.92f,.31f);
                Turn(8,center,6.95f,4.75f,12,(soil+.55f,.49f),(soil+2.55f,1),(soil+7.8f,.38f));
                Turn(8,center+.34f,5.65f,4.2f,12,(soil+4.7f,.57f),(soil+6.85f,1),(soil+12.55f,.34f));
                Turn(8,center+.7f,4.55f,3.5f,12,(soil+10.15f,.77f),(soil+11.65f,1),(24.15f,.14f));
                break;
        }
        foreach(var f in parts)faces.Add((f.A,f.B,f.C,f.Normal));
        FitPlanterGrowth(firstGrowth,soil);

        void Leaf(Vector3 a,Vector3 b,float breadth,float arch)=>PlantGeometry.Blade(parts,a,b,breadth,arch);
        void Stem(Vector3 a,Vector3 b,float start,float end)=>PlantGeometry.Stem(parts,a,b,start,end);
        void Bulb(Vector3 at,float rx,float ry,float rz)=>PlantGeometry.Lobe(parts,at,new Vector3(rx,ry,rz));

        void Fan(float rise,float breadth,int count,float spread)
        {
            for(int i=0;i<count;i++)
            {
                float a=(i+.35f)*MathF.Tau/count;
                var tip=P(8+MathF.Cos(a)*spread*1.5f,center+MathF.Sin(a)*spread,soil+rise+(i%3)*.55f);
                Leaf(root,tip,breadth,.95f);
            }
        }

        void Sprig(float x,float y,float height,float radius)
        {
            var head=P(x,y,height);
            var neck=Vector3.Lerp(root,head,.58f);
            Stem(root,neck,.48f,.36f);
            Stem(neck,head,.36f,.29f);
            Leaf(neck,P(x+(x>8?1.65f:-1.72f),y-.9f,height-2.8f),1.0f,.59f);
            Flower(head,radius,5);
        }

        void Flower(Vector3 at,float radius,int petals)
        {
            Bulb(at,radius*.6f,radius*.55f,radius*.6f);
            for(int i=0;i<petals;i++)
            {
                float a=i*MathF.Tau/petals;
                Bulb(at+new Vector3(radius*MathF.Cos(a),radius*MathF.Sin(a),.34f),radius*.55f,radius*.52f,radius*.64f);
            }
        }

        void FaceFlower(float radius,float height)
        {
            var head=P(8.2f,center+.55f,height);
            Stem(root,head,.78f,.49f);
            Leaf(P(8,center,soil+7.05f),P(3.28f,center+1.9f,soil+10.95f),1.45f,.85f);
            Leaf(P(8.15f,center,soil+9.5f),P(12.85f,center-1.52f,soil+13.1f),1.43f,.85f);
            Bulb(head,radius*.7f,1.31f,radius*.7f);
            for(int i=0;i<9;i++)
            {
                float a=i*MathF.Tau/9;
                Bulb(head+new Vector3(radius*MathF.Cos(a),.33f,radius*MathF.Sin(a)),
                    radius*.43f,.95f,radius*.47f);
            }
        }

        void BareBranches()
        {
            var fork=P(7.35f,center+.35f,13.05f);
            Stem(root,fork,.85f,.68f);
            Stem(fork,P(6.6f,center+.85f,19.25f),.68f,.37f);
            foreach(var (x,d,z) in new[]{(3.45f,center+1.36f,19.0f),(11.15f,center-.71f,20.5f),(13.4f,center+1.75f,16.9f)})
            {
                var tip=P(x,d,z);
                var elbow=Vector3.Lerp(fork,tip,.57f)-Vector3.UnitZ*.68f;
                Stem(fork,elbow,.66f,.49f);
                Stem(elbow,tip,.49f,.24f);
            }
        }

        void Cactus(float rise,float radius,bool fork)
        {
            Turn(8.0f,center,radius,radius*.83f,14,(soil-.18f,.78f),(soil+1.35f,.96f),
                (soil+rise*.75f,1),(soil+rise*.91f,.88f),(soil+rise,.61f));
            if(!fork)return;
            foreach(var (x,d,height) in new[]{(4.23f,center+.5f,soil+rise*.66f),(11.9f,center-.64f,soil+rise*.77f)})
            {
                var crotch=P(x,d,height-2.05f);
                Stem(P(8,center,height-3.55f),crotch,radius*.46f,radius*.45f);
                Stem(crotch,P(x,d,height),radius*.48f,radius*.43f);
                Bulb(P(x,d,height),radius*.45f,radius*.41f,radius*.58f);
            }
        }

        void Vines()
        {
            var fork=P(8.1f,center,soil+4.1f);
            Stem(root,fork,.76f,.54f);
            foreach(var (x,d,z) in new[]{(3.9f,center-2.3f,2.4f),(12.65f,center-.95f,3.6f),
                (5.1f,center+2.4f,soil+2.15f),(12.05f,center+1.6f,soil+11.45f),(4.62f,center+.58f,soil+9.65f)})
            {
                var tip=P(x,d,z);
                var elbow=Vector3.Lerp(tip,fork,.52f)+Vector3.UnitZ*.7f;
                Stem(fork,elbow,.49f,.36f);
                Leaf(elbow,tip,1.52f,.84f);
                Bulb(tip,1.29f,1.26f,1.45f);
            }
        }

        void Cap(float x,float d,float rise,float radius)
        {
            Turn(x,d,.88f,.72f,12,(soil-.2f,1),(rise,.93f));
            Turn(x,d,radius,radius*.82f,16,(rise-.65f,.62f),(rise,1),(rise+1.34f,.95f),(rise+2.5f,.48f));
        }
    }

    // Fit the growing part to the native frame about its soil anchor.
    // A taller season's flowers should not squash the pot beneath them.
    void FitPlanterGrowth(int start,float soil)
    {
        float scale=1;
        for(int i=start;i<faces.Count;i++)
        {
            var (a,b,c,_)=faces[i];
            Fit(a);Fit(b);Fit(c);
        }
        void Fit(Vector3 p)
        {
            if(p.Z>soil)scale=Math.Min(scale,(31.95f+p.Y-soil)/(p.Z-soil));
        }
        if(scale>=1)return;
        Vector3 Scale(Vector3 p)=>p.Z<=soil?p:p with {Z=soil+(p.Z-soil)*scale};
        for(int i=start;i<faces.Count;i++)
        {
            var (a,b,c,n)=faces[i];
            a=Scale(a);b=Scale(b);c=Scale(c);
            var normal=Vector3.Cross(b-a,c-a);
            faces[i]=(a,b,c,normal.LengthSquared()>1e-9f?Vector3.Normalize(normal):n);
        }
    }

    float RoundPot(float center,float rx,float ry,float rim,float foot=.68f)
    {
        float soil=rim-1.8f;
        Turn(8,center,rx,ry,20,(0,foot),(rim*.21f,Math.Max(.81f,foot)),(rim*.8f,.99f),(rim-.5f,1),
            (rim,.95f),(rim,.73f),(soil,.7f));
        return soil;
    }

    float SquarePlanter(int depth,float rim,float front=0)
    {
        float soil=rim-2.0f;
        CornerBody(.42f,15.58f,front+.38f,depth-.4f,0,soil,front>0 ? .15f : 1,front>0 ? .15f : 1.05f,3);
        Box(.48f,15.52f,front+.41f,2.12f,soil-.15f,rim);
        Box(.48f,2.07f,2.12f,depth-1.92f,soil-.15f,rim);
        Box(13.93f,15.52f,2.12f,depth-1.92f,soil-.15f,rim);
        if(front>0)CornerBody(.48f,15.52f,depth-1.94f,depth-.45f,soil-.15f,rim,.95f,.73f,4);
        else Box(.48f,15.52f,depth-1.94f,depth-.45f,soil-.15f,rim);
        return soil;
    }
}
