using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool YardSculptureModel(Design design)=>YardSculptureShell(design).Width>0;

    static (int Width,int Depth) YardSculptureShell(Design design)=>design switch {
        Design.ChickenFigure or Design.StoneParrot or Design.StoneJunimo=>(16,10),
        Design.StoneCairn or Design.StardewTrophy or Design.GoldLewis=>(16,11),
        Design.GraveMarker=>(14,8), Design.ArmorDisplay=>(13,8), Design.YardFlamingo=>(16,8),_=>default
    };

    void YardSculpture(Design design)
    {
        switch(design)
        {
            case Design.ChickenFigure:Chicken();break;
            case Design.StoneParrot:Parrot();break;
            case Design.StoneJunimo:JunimoFigure();break;
            case Design.YardFlamingo:Flamingo();break;
            case Design.StoneCairn:Cairn();break;
            case Design.GraveMarker:Gravestone();break;
            case Design.StardewTrophy:Trophy();break;
            case Design.GoldLewis:MayorFigure();break;
            case Design.ArmorDisplay:Armor();break;
        }
    }

    void Chicken()
    {
        // Carved body, overlapping wings and side-on head above the breast.
        CornerBody(1.65f,14.5f,.95f,9.0f,0,3.15f,1.35f,1.45f,3);
        Turn(7.9f,5.1f,6.9f,4.35f,16,(2.4f,.78f),(5.4f,1),(8.9f,1),(12.35f,.75f),(13.35f,.61f));
        Turn(9.0f,2.55f,4.05f,2.22f,13,(5.05f,.5f),(7.65f,.92f),(10.0f,1),(12.65f,.71f));
        Turn(10.0f,7.56f,3.9f,1.91f,13,(5.1f,.56f),(8.45f,.93f),(11.3f,1),(12.9f,.63f));
        Turn(5.35f,5.55f,3.55f,3.05f,16,(11.0f,.8f),(14.25f,1),(16.7f,.93f),(17.55f,.62f));
        Sweep(5.3f,(3.8f,16.6f,1.17f,1.28f),(5.2f,18.95f,1.26f,.91f),(6.8f,18.2f,.38f,.65f));
        Sweep(4.85f,(3.6f,14.2f,1.43f,1.15f),(1.3f,13.4f,.2f,.43f));
        Sweep(5.35f,(11.5f,8.9f,2.35f,2.35f),(13.75f,12.2f,1.87f,2.55f),(14.65f,15.1f,.72f,1.85f));
    }

    void Parrot()
    {
        foreach(float x in new[]{4.15f,11.8f})
        {
            CornerBody(x-2.85f,x+2.85f,.55f,7.15f,0,1.8f,1.35f,.6f,3);
            Turn(x,4.95f,1.24f,1.44f,12,(1.4f,.92f),(4.7f,1),(6.15f,1.06f));
        }
        Turn(8.0f,5.45f,6.65f,4.1f,18,(4.25f,.61f),(6.35f,.9f),(9.4f,1),(12.2f,.95f),(14.15f,.72f));
        Turn(8.1f,5.2f,4.45f,3.62f,16,(12.35f,.8f),(15.0f,1),(17.65f,.93f),(19.5f,.55f));
        Sweep(5.9f,(6.3f,18.45f,1.2f,1.0f),(8.15f,20.7f,1.25f,.87f),(10.05f,19.7f,.49f,.63f));
        Turn(8.1f,2.23f,2.43f,1.35f,12,(11.85f,.34f),(13.9f,.95f),(15.25f,1),(15.75f,.71f));
    }

    void JunimoFigure()
    {
        CornerBody(1.05f,14.95f,.5f,9.65f,0,2.75f,1.1f,1.1f,3);
        Turn(8,5.0f,5.6f,4.1f,18,(2.15f,.7f),(4.25f,1),(7.35f,.96f),(9.6f,.65f));
        Turn(8,2.75f,3.12f,1.95f,14,(3.1f,.64f),(5.7f,1),(7.55f,.78f));
        Sweep(6.2f,(3.85f,6.5f,1.0f,1.13f),(3.0f,9.7f,.66f,.85f),(5.3f,13.15f,.68f,.92f));
        Sweep(6.2f,(12.15f,6.5f,1.0f,1.13f),(13.0f,9.7f,.66f,.85f),(10.7f,13.15f,.68f,.92f));
        // The star is a carved relief with a slim rear, suspended above the head.
        const float crown=17.9f;
        Vector3 Rim(int i,float y)
        {
            float a=(i%10)*MathF.Tau/10;
            float r=i%2==0?8.05f:3.5f;
            return P(8+MathF.Sin(a)*r,y,crown+MathF.Cos(a)*r);
        }
        for(int i=0;i<10;i++)
        {
            var a=Rim(i,4.3f);var b=Rim(i+1,4.3f);
            var c=Rim(i,7.05f);var d=Rim(i+1,7.05f);
            Tri(P(8,3.42f,crown),a,b,Vector3.UnitY);
            Tri(P(8,7.74f,crown),d,c,-Vector3.UnitY);
            Quad(a,c,d,b,(a+b)*.5f-P(8,4.3f,crown));
        }
    }

    void Flamingo()
    {
        // A single wire upright supports the slim molded body and S-shaped neck.
        CornerBody(3.9f,11.15f,1.15f,7.05f,0,1.6f,1.1f,1.05f,3);
        Sweep(4.6f,(7.8f,.96f,.78f,.65f),(8.32f,6.95f,.57f,.55f),(8.17f,10.25f,.83f,.81f));
        Turn(9.55f,4.7f,6.35f,2.35f,16,(9.425f,.32f),(10.85f,.76f),(12.7f,1),
            (14.2f,.97f),(15.9f,.64f),(16.35f,.32f));
        Sweep(4.5f,(11.75f,13.0f,1.55f,1.95f),(13.65f,14.6f,1.5f,1.72f),(15.38f,17.15f,.28f,.92f));
        Sweep(4.52f,(5.15f,13.1f,1.28f,1.58f),(4.16f,16.1f,.99f,1.17f),(6.21f,19.0f,.88f,.98f),
            (6.74f,21.85f,1.02f,.94f),(5.16f,23.15f,1.28f,1.3f));
        Sweep(4.4f,(6.15f,22.95f,1.36f,1.15f),(4.55f,23.35f,1.51f,1.26f),(2.42f,21.65f,.62f,.69f),
            (1.1f,20.65f,.12f,.23f));
    }

    void Cairn()
    {
        // Unequal, individually seated stones expose the dark horizontal joints.
        Turn(7.9f,5.65f,7.9f,5.33f,10,(0,.68f),(1.1f,.92f),(2.8f,1),(4.45f,.84f),(4.9f,.67f));
        Turn(8.22f,5.8f,6.72f,4.85f,11,(4.25f,.76f),(5.2f,1),(7.55f,.9f),(8.65f,.65f));
        Turn(7.63f,5.9f,5.33f,3.88f,9,(8.15f,.78f),(9.55f,1),(11.45f,.91f),(12.45f,.62f));
        Turn(8.05f,5.85f,3.48f,2.97f,9,(11.95f,.67f),(13.15f,.99f),(15.55f,.89f),(16.65f,.53f));
    }

    void Gravestone()
    {
        // Native occupied crop x1..14, rows 2..29. The cap wraps a
        // broad stone tablet, with the carved face above a separate base.
        Turn(7,4,7,4,40,(0,1),(2.5f,1),(3,.93f));
        Box(3,11,3,6,2,9);
        Box(1,13,2,6,4,8);
        Box(0,14,2,5,3,7);
        Extrude(2,7,6,0,new[]{(0f,18f),(2f,20f),(4f,21f),(10f,21f),(12f,20f),(14f,18f)});
        // Recess the two central columns (atlas x7,8) on rows 11..18.
        // The stepped branches open out to x4 and x11 on rows 13..14.
        // Leave the underlying slab intact in the engraved channels.
        void Face(int l,int r,int start,int end)=>Box(l,r,1,2,29-end,29-start);
        Face(0,14,10,11);
        Face(0,6,11,12);Face(8,14,11,12);
        Face(0,5,12,13);Face(9,14,12,13);
        Face(0,3,13,15);Face(11,14,13,15);
        Face(0,6,15,18);Face(8,14,15,18);
        Face(1,6,18,19);Face(8,13,18,19);
        Face(2,12,19,20);Face(3,11,20,21);
    }

    void Trophy()
    {
        CornerBody(.2f,15.8f,.22f,10.7f,0,10.3f,.7f,.82f,3);
        CornerBody(.78f,15.22f,.45f,10.3f,10.0f,11.5f,.78f,.82f,3);
        Turn(8,5.8f,3.65f,2.82f,20,(11.3f,.9f),(12.3f,1),(13.5f,.86f),(14.5f,.4f),(16.1f,.4f));
        Turn(8,5.9f,4.9f,3.65f,24,(15.35f,.42f),(16.65f,.65f),(19.1f,.97f),(20.95f,1),
            (21.1f,.91f),(21.1f,.72f),(19.6f,.69f),(17.38f,.32f));
        Sweep(5.55f,(3.98f,20.1f,.65f,.74f),(1.74f,20.32f,.66f,.66f),
            (.86f,18.9f,.61f,.62f),(1.92f,17.45f,.56f,.65f),(4.65f,17.25f,.53f,.7f));
        Sweep(5.55f,(12.02f,20.1f,.65f,.74f),(14.26f,20.32f,.66f,.66f),
            (15.14f,18.9f,.61f,.62f),(14.08f,17.45f,.56f,.65f),(11.35f,17.25f,.53f,.7f));
    }

    void MayorFigure()
    {
        CornerBody(.35f,15.65f,.3f,10.7f,0,4.5f,1.15f,1.15f,3);
        foreach(float x in new[]{5.05f,10.95f})
        {
            CornerBody(x-2.15f,x+2.15f,.85f,7.35f,4.2f,6.25f,.88f,.9f,3);
            Turn(x,5.5f,1.75f,1.65f,12,(5.75f,.92f),(10.25f,.82f),(12.3f,1));
        }
        Turn(8,5.4f,3.75f,2.95f,18,(10.9f,.84f),(13.45f,1),(16.3f,.87f),(17.65f,.58f));
        Sweep(5.0f,(4.8f,16.2f,1.31f,1.2f),(3.22f,13.3f,1.15f,1.2f),(2.85f,10.7f,.93f,1.04f));
        Sweep(5.0f,(11.2f,16.2f,1.31f,1.2f),(12.78f,13.3f,1.15f,1.2f),(13.15f,10.7f,.93f,1.04f));
        Turn(8,5.35f,4.18f,3.08f,20,(16.45f,.56f),(18.05f,.93f),(20.55f,1),(22.65f,.62f));
        Turn(8,5.5f,5.45f,3.8f,20,(21.0f,.8f),(21.8f,1),(22.4f,.92f),(23.95f,.74f),(24.4f,.62f));
    }

    void Armor()
    {
        // The native armor is a 13-column cutout, centered at 6.5.
        // Keep the pedestal, greaves, breastplate and pauldrons separate.
        // The front of each gauntlet ends at atlas row 23.
        Turn(6.5f,3,5.65f,3,32,(0,1),(2.4f,1));
        foreach(float x in new[]{3.5f,9.5f})
        {
            Turn(x,3.75f,2.15f,2.7f,16,(1.25f,1),(3.5f,1),(7.8f,.84f),(10,1));
            CornerBody(x-2,x+2,1,6,2,4,.55f,.65f,3);
        }
        Turn(6.5f,3.85f,4.6f,3,20,(6,.94f),(9,1),(10,.84f),(14.5f,1),(16,.72f));
        Turn(6.5f,3.65f,4.9f,3.55f,20,(8.4f,1),(9.6f,1));
        Box(6,7,0,2.25f,0,11);
        foreach(float x in new[]{2f,11f})
        {
            Turn(x,4.6f,2,2.56f,18,(5.4f,1),(11,1),(13,1),(14,.76f));
            Turn(x,4.5f,2,3,18,(11,.95f),(13,1),(14.3f,.62f));
        }
        // Domed helm, distinct brow, short socket and a swept plume.
        Turn(6.5f,4.65f,5.58f,3.35f,24,(14,.72f),(16,1),(18.6f,1),(20.6f,.7f),(21.4f,.43f));
        Turn(6.5f,4.45f,5.63f,3.55f,24,(16.9f,1),(18,1));
        Turn(6.5f,5,1.42f,1.26f,12,(20,1),(24,1));
        CornerBody(4,8,4.5f,6,22,24,.4f,.45f,3);
        Box(4,10,4.5f,6,23,24);
        Box(5,10,4.5f,6,24,25);
        Box(6,9,4.5f,6,25,26);
    }

    // Tapered oval cross-sections follow a limb, neck or metal handle
    // in the vertical plane. The end caps remain attached to the body.
    void Sweep(float depth,params (float X,float Z,float Width,float Thickness)[] knots)
    {
        const int facets=10;
        Vector3 Center(int i)=>P(knots[i].X,depth,knots[i].Z);
        Vector3 Point(int i,int j)
        {
            var now=Center(i);
            var tangent=Center(Math.Min(knots.Length-1,i+1))-Center(Math.Max(0,i-1));
            var across=Vector3.Normalize(Vector3.Cross(tangent,Vector3.UnitY));
            float a=(j%facets)*MathF.Tau/facets;
            return now+across*(MathF.Cos(a)*knots[i].Width)+Vector3.UnitY*(MathF.Sin(a)*knots[i].Thickness);
        }
        for(int j=0;j<facets;j++)
        {
            for(int i=1;i<knots.Length;i++)
            {
                var a=Point(i-1,j);var b=Point(i-1,j+1);var c=Point(i,j+1);var d=Point(i,j);
                Quad(a,b,c,d,(a+b+c+d)*.25f-(Center(i-1)+Center(i))*.5f);
            }
            int last=knots.Length-1;
            Tri(Center(0),Point(0,j),Point(0,j+1),Center(0)-Center(1));
            Tri(Center(last),Point(last,j),Point(last,j+1),Center(last)-Center(last-1));
        }
    }
}
