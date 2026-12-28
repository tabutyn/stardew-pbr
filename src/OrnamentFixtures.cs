using System.Numerics;

namespace StardewPBR;

internal static class OrnamentArt
{
    internal static bool Model(Design shape)=>shape==Design.Pedestal ||
        shape is >=Design.VesselEmblem and <=Design.PlushBunny;
}

internal sealed partial class Builder
{
    static (int Width,int Depth) OrnamentShell(Design shape)=>shape switch
    {
        Design.HayBale or Design.VesselEmblem or Design.TeddyTimer or Design.DecorativeSpears=>(16,9),
        Design.DeadTreeOrnament or Design.PlushBunny or Design.Pedestal=>(16,11),
        _=>(16,12)
    };

    void Ornament(Design shape)
    {
        switch(shape)
        {
            case Design.VesselEmblem:VesselSign();break;
            case Design.HayBale:StrawBale();break;
            case Design.TeddyTimer:BearClock();break;
            case Design.DeadTreeOrnament:BareTreePot();break;
            case Design.DecorativeSpears:SpearPair();break;
            case Design.PlushBunny:Bunny();break;
            case Design.Pedestal:ItemStand();break;
        }
    }

    void VesselSign()
    {
        CornerBody(.42f,15.58f,.3f,8.63f,0,2.2f,1.45f,1.25f,3);
        Box(3.2f,12.8f,1.65f,7.18f,2f,3.37f);
        DisplayRod(P(8.0f,4.5f,3.05f),P(8.0f,4.95f,18.7f),1.1f,1.24f);
        Sweep(4.95f,(7.95f,17.17f,1.05f,1.15f),(5.14f,14.05f,1.19f,1.06f),
            (3.5f,14.75f,.9f,.89f),(.64f,17.65f,.31f,.54f));
        Sweep(4.95f,(8.05f,17.17f,1.05f,1.15f),(10.86f,14.05f,1.19f,1.06f),
            (12.5f,14.75f,.9f,.89f),(15.36f,17.65f,.31f,.54f));
    }

    void StrawBale()
    {
        // The bindings cross three compressed handfuls of straw. Each
        // handful carries three pointed bundles across its depth.
        // The rear tips reach the crest of the 22-row
        // silhouette. The three raised ends span 2..4, 6..8, 11..13.
        foreach(var (left,right,tip) in new[]{(0f,5f,2f),(5f,10f,6f),(10f,16f,11f)})
        {
            CornerBody(left,right,.05f,8.65f,0,12.65f,.65f,.75f,3);
            // Three rows of pointed bundles across each tied section.
            for(int row=0;row<3;row++)
            {
                float d=2.9f*row;
                var peak=P(tip+1.5f,d+1.45f,14.7f);
                var a=P(left,d,12.65f);var b=P(right,d,12.65f);
                var c=P(right,d+2.9f,12.65f);var e=P(left,d+2.9f,12.65f);
                Tri(a,b,peak,Vector3.UnitZ);Tri(b,c,peak,Vector3.UnitZ);
                Tri(c,e,peak,Vector3.UnitZ);Tri(e,a,peak,Vector3.UnitZ);
            }
        }
        CornerBody(0,16,0,8.6f,3,4,1,.75f,3);
        CornerBody(0,16,0,8.6f,5,6,1,.75f,3);
    }

    void BearClock()
    {
        CornerBody(.65f,15.35f,.43f,8.63f,0,2.15f,1.15f,.82f,3);
        // The dark panel is a recessed pendulum bay, behind wooden sides
        // and a separate bob. The bear head closes the bay from above.
        Box(3.12f,12.88f,6.15f,8.1f,1.7f,16.65f);
        Box(2.3f,4.45f,1.8f,6.4f,1.8f,13.75f);
        Box(11.55f,13.7f,1.8f,6.4f,1.8f,13.75f);
        Box(3.27f,12.73f,2.65f,6.4f,13.0f,16.38f);
        DisplayRod(P(8.0f,4.15f,14.85f),P(8.0f,4.1f,6.9f),.47f,.39f,9);
        DisplayRod(P(8,4.65f,6.65f),P(8,3.52f,6.65f),1.94f,1.69f,16);
        Sweep(4.65f,(3.92f,14.54f,1.41f,1.45f),(2.68f,11.3f,1.54f,1.39f),(3.4f,9.05f,1.0f,1.12f));
        Sweep(4.65f,(12.08f,14.54f,1.41f,1.45f),(13.32f,11.3f,1.54f,1.39f),(12.6f,9.05f,1.0f,1.12f));
        Turn(8,4.78f,5.53f,3.1f,18,(14.95f,.74f),(17.05f,.97f),(20.25f,1),(22.65f,.77f));
        Turn(3.05f,4.84f,2.1f,1.89f,14,(20.75f,.66f),(22.64f,1),(23.73f,.68f));
        Turn(12.95f,4.84f,2.1f,1.89f,14,(20.75f,.66f),(22.64f,1),(23.73f,.68f));
        Turn(8,2.67f,2.43f,1.48f,14,(16.62f,.65f),(18.12f,1),(19.55f,.69f));
    }

    void BareTreePot()
    {
        float soil=RoundPot(5.65f,7.45f,5.05f,6.6f);
        var fork=P(7.55f,5.85f,13.65f);
        var tip=P(7.34f,6.06f,25.25f);
        DisplayRod(P(8.1f,5.47f,soil-.22f),fork,1.55f,1.02f);
        DisplayRod(fork,P(6.75f,6.1f,19.8f),1.03f,.68f);
        DisplayRod(P(6.75f,6.1f,19.8f),tip,.69f,.21f);
        DisplayRod(P(6.95f,6.17f,18.8f),P(3.28f,5.28f,20.5f),.65f,.24f);
        DisplayRod(P(6.95f,6.05f,16.4f),P(10.24f,7.5f,17.65f),.79f,.58f);
        DisplayRod(P(10.24f,7.5f,17.65f),P(14.09f,7.64f,19.2f),.57f,.23f);
        DisplayRod(fork,P(3.6f,3.75f,11.8f),.87f,.57f);
        DisplayRod(P(3.6f,3.75f,11.8f),P(1.05f,3.57f,13.55f),.59f,.27f);
        DisplayRod(P(7.82f,5.5f,10.58f),P(12.61f,3.1f,10.81f),.76f,.29f);
        DisplayRod(P(7.75f,5.73f,7.2f),P(4.94f,3.4f,soil+.36f),.85f,.38f);
    }

    void SpearPair()
    {
        var leaf=new List<Facet>();
        foreach(float x in new[]{4.0f,12.0f})
        {
            CornerBody(x-1.57f,x+1.57f,2.64f,6.65f,0,1.0f,.53f,.68f,2);
            DisplayRod(P(x,4.72f,.55f),P(x,4.72f,17.05f),1.11f,.76f,12);
            Turn(x,4.72f,1.32f,1.08f,12,(14.45f,.85f),(15.31f,1),(16.03f,.79f));
            Turn(x,4.72f,2.33f,.84f,4,(15.55f,.44f),(17.06f,1),(21.1f,.25f),(23.3f,.08f));
            PlantGeometry.Blade(leaf,P(x,4.57f,15.35f),P(x-2.73f,3.45f,12.01f),.75f,.54f);
            PlantGeometry.Blade(leaf,P(x,4.65f,15.45f),P(x+2.68f,5.65f,12.66f),.78f,.63f);
        }
        foreach(var face in leaf)faces.Add((face.A,face.B,face.C,face.Normal));
    }

    void Bunny()
    {
        foreach(float x in new[]{3.63f,12.37f})
        {
            Turn(x,4.25f,3.61f,3.67f,16,(0,.63f),(1.45f,.9f),(3.17f,1),(4.85f,.66f));
            Turn(x,4.54f,2.37f,2.5f,16,(4.8f,.62f),(6.15f,1),(8.6f,.92f),(10.75f,.66f));
        }
        Turn(8,6.12f,5.65f,4.54f,20,(2.2f,.65f),(4.74f,.91f),(8.39f,1),(12.08f,.76f),(13.13f,.61f));
        Turn(8.2f,5.39f,6.28f,4.69f,20,(10.9f,.66f),(13.54f,.91f),(16.82f,1),(18.75f,.88f),(20.12f,.67f));
        Turn(8.0f,2.91f,3.32f,2.42f,16,(12.34f,.66f),(14.08f,1),(15.66f,.84f),(16.41f,.56f));
        Sweep(6.44f,(5.66f,18.15f,1.71f,1.44f),(4.14f,22.0f,1.39f,1.19f),
            (2.44f,24.06f,1.1f,1.06f),(1.16f,23.77f,.55f,.68f));
        Sweep(6.5f,(10.53f,18.06f,1.65f,1.46f),(12.56f,20.79f,1.49f,1.27f),
            (13.51f,20.42f,1.36f,1.23f),(14.68f,18.94f,.5f,.65f));
        Turn(8.21f,9.14f,1.95f,1.45f,16,(4.05f,.65f),(5.49f,.99f),(6.96f,1),(7.65f,.54f));
    }

    void ItemStand()
    {
        Turn(8,5.65f,7.55f,5.11f,20,(0,.69f),(1.03f,.92f),(2.57f,1),(3.69f,.81f),(4.03f,.59f));
        Turn(8,5.68f,5.25f,3.79f,12,(3.62f,.83f),(5.36f,1),(8.78f,.67f),(10.52f,.88f));
        Turn(8,5.65f,7.15f,4.93f,24,(10.08f,.68f),(11.54f,.91f),(13.2f,1),
            (14.14f,.97f),(14.38f,.81f),(14.38f,.72f),(13.83f,.66f));
    }
}
