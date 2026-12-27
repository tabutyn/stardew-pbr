using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal static class NativeUtilityFixtures
{
    internal static bool Model(Design design)=>design is Design.Incubator or Design.Kiln or
        Design.FiringKiln or Design.Anvil or Design.FarmComputer;

    internal static Design KilnFrame(int columns,int x,int y)
    {
        if(columns!=8 || x<0 || x>=128 || y<0 || x%16!=0 || y%32!=0)return Design.None;
        int slot=x/16+y/32*columns;
        return slot switch {114=>Design.Kiln,115=>Design.FiringKiln,_=>Design.None};
    }
}

internal sealed partial class Builder
{
    void WorkshopFixture(Design design)
    {
        switch(design)
        {
            case Design.Incubator:ChickenIncubator();break;
            case Design.Kiln:CharcoalKiln(false);break;
            case Design.FiringKiln:CharcoalKiln(true);break;
            case Design.Anvil:WorkshopAnvil();break;
            case Design.FarmComputer:ComputerDesk();break;
        }
    }

    void ChickenIncubator()
    {
        // Tall octagonal cradle. The top is a straw bed below the lip,
        // so a placed egg and the rim do not cast from a solid cap.
        // Rear edge at row zero and front at row twelve. Widen the
        // entire shell in depth so the rim retains its circular plan.
        TurnRings(7.5f,6.5f,7.49f,6.48f,24,true,
            (0,.88f),(.68f,.96f),(2.3f,1),(16.40f,.96f),(18.49f,.96f),
            (19.33f,.97f),(19.85f,.90f),(19.85f,.70f),(17.45f,.62f));
        for(int i=0;i<8;i++)
        {
            float angle=Tau*i/8;
            var start=P(7.33f+5.77f*Cos(angle),6.5f+5.66f*Sin(angle),.55f);
            var end=P(7.33f+5.95f*Cos(angle),6.5f+5.88f*Sin(angle),17.40f);
            Vector3 wide=new(-.23f*Sin(angle),-.29f*Cos(angle),0);
            var inwards=new Vector3(-.24f*Cos(angle),.24f*Sin(angle),0);
            Quad(start-wide,start+wide,end+wide,end-wide,-inwards);
            Quad(start+wide+inwards,start-wide+inwards,end-wide+inwards,end+wide+inwards,inwards);
            Quad(start-wide+inwards,start-wide,end-wide,end-wide+inwards,-wide);
            Quad(start+wide,start+wide+inwards,end+wide+inwards,end+wide,wide);
        }
    }

    void CharcoalKiln(bool firing)
    {
        Turn(7.93f,5.02f,6.80f,4.68f,24,(0,.82f),(.46f,.92f),(2.31f,1),(3.81f,.99f));
        // Only the two jambs and back carry the upper shell. The dark
        // central pixels belong to the firebox or its inset iron door.
        const int sides=24;
        for(int i=0;i<sides;i++)
        {
            float t=Tau*(i+.5f)/sides;
            if(Sin(t)<-.72f)continue;
            Vector3 Edge(int index,float radius,float z)
            {
                float angle=Tau*index/sides;
                return P(7.93f+6.8f*radius*Cos(angle),5.02f+4.68f*radius*Sin(angle),z);
            }
            Vector3 normal=new(Cos(t),-Sin(t),0);
            var a=Edge(i,1,3.3f);var b=Edge(i+1,1,3.3f);var c=Edge(i+1,.98f,12.95f);var d=Edge(i,.98f,12.95f);
            var e=Edge(i,.69f,3.3f);var f=Edge(i+1,.69f,3.3f);var g=Edge(i+1,.68f,12.95f);var h=Edge(i,.68f,12.95f);
            Quad(a,b,c,d,normal);Quad(f,e,h,g,-normal);
            Quad(d,c,g,h,Vector3.UnitZ);
            Quad(e,f,b,a,-Vector3.UnitZ);
            if(Sin(Tau*(i-.5f)/sides)<-.72f)Quad(e,a,d,h,new(Sin(t),Cos(t),0));
            if(Sin(Tau*(i+1.5f)/sides)<-.72f)Quad(b,f,g,c,new(-Sin(t),-Cos(t),0));
        }
        Turn(7.93f,5.02f,6.80f,4.68f,24,(12.62f,.99f),(14.28f,1),(18.65f,.98f),(19.25f,.94f));
        Turn(10.24f,5.92f,2.30f,2.21f,18,(18.92f,.91f),(23.06f,.86f),
            (24.76f,1),(25.52f,.84f),(25.52f,.53f),(23.80f,.50f));
        if(firing)
        {
            Box(4.06f,11.78f,1.2f,1.94f,4.33f,12.61f);
            Box(5.37f,10.54f,.63f,1.3f,9.91f,10.55f);
        }
    }

    void WorkshopAnvil()
    {
        CornerBody(.40f,15.60f,.41f,9.67f,0,3.62f,.83f,.83f,2);
        Roof(1.46f,8.65f,3.61f,(3.26f,5.27f),(5.58f,5.93f),(10.48f,5.93f),(12.64f,5.26f));
        CornerBody(6.01f,10.51f,3.15f,7.33f,5.54f,10.89f,.66f,.66f,2);
        Roof(2.66f,7.57f,10.02f,(2.20f,11.65f),(4.93f,12.91f),(10.82f,12.91f),(14.83f,12.02f));
        Roof(3.70f,6.31f,10.82f,(.86f,11.48f),(2.36f,12.48f),(5.26f,12.91f));
        Box(5.32f,12.23f,2.81f,7.17f,12.64f,13.84f);
    }

    void ComputerDesk()
    {
        Box(.73f,3.90f,.51f,2.78f,0,5.38f);
        Box(12.02f,15.13f,.58f,2.87f,0,5.38f);
        Box(1.04f,3.72f,6.69f,9.74f,0,5.38f);
        Box(12.25f,14.97f,6.64f,9.73f,0,5.38f);
        CornerBody(.20f,15.80f,0,10,4.72f,6.73f,.56f,.56f,2);
        Across(1.63f,13.83f,6.63f,(.47f,7.36f),(3.10f,9.33f),(4.09f,9.33f));
        Box(5.93f,12.17f,5.41f,9.16f,6.72f,10.88f);
        Roof(4.31f,9.67f,10.18f,(3.08f,15.81f),(4.38f,19.41f),(12.56f,19.41f),(14.86f,16.85f));
        Box(4.44f,12.53f,3.95f,4.70f,12.04f,17.68f);
        Box(1.13f,2.44f,7.19f,8.27f,6.64f,24.71f);
        Box(1.03f,2.53f,6.51f,8.37f,22.69f,23.81f);
        Box(9.83f,10.67f,6.06f,6.93f,18.81f,25.25f);
        Box(9.43f,11.06f,5.67f,7.24f,24.86f,26.23f);
    }
}
