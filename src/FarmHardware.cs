namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool AuthoredHardware(Design shape)=>HardwareShell(shape).Width>0;

    static (int Width,int Depth) HardwareShell(Design shape)=>shape switch
    {
        Design.LightningRod=>(7,6),Design.AutoGrabber=>(16,11),Design.AutoPetter=>(15,11),_=>default
    };

    void HardwareGeometry(Design shape)
    {
        switch(shape)
        {
            case Design.LightningRod:
                Turn(3.5f,3f,3.42f,2.95f,20,(0,.72f),(1,.94f),(2.5f,1),(3.45f,.78f));
                Turn(3.5f,3f,1.25f,1.2f,16,(2.8f,.93f),(19.5f,1),(21,.90f));
                foreach(float z in new[]{5.45f,10.45f,15.55f})
                    Turn(3.5f,3f,3.1f,2.55f,20,(z-.65f,.64f),(z,.93f),(z+.85f,1),
                        (z+1.6f,.80f),(z+1.83f,.58f));
                Turn(3.5f,3.05f,3.28f,2.75f,24,(18.45f,.51f),(19.7f,.79f),
                    (21.05f,1),(22.25f,.97f),(23.35f,.78f),(24.2f,.44f));
                break;
            case Design.AutoGrabber:
                Turn(8,5.45f,7.95f,5.38f,24,(0,.67f),(1.1f,.92f),(2.7f,1),(4.45f,.83f));
                Box(2.05f,13.95f,3.05f,10.05f,3.0f,18.8f);
                Box(1.55f,14.45f,1.50f,4.45f,3.10f,7.1f);
                Box(1.50f,14.50f,1.30f,4.6f,13.2f,16.2f);
                Box(1.45f,4.05f,1.35f,4.65f,6.8f,13.35f);
                Box(11.95f,14.55f,1.35f,4.65f,6.8f,13.35f);
                Box(4.0f,12f,2.15f,4.1f,6.5f,7.6f);
                Turn(8,5.75f,7.0f,4.85f,26,(16.5f,.70f),(18.9f,.79f),
                    (20.4f,.94f),(22.8f,1),(23.65f,.88f),(23.25f,.69f),
                    (21.2f,.63f),(18.85f,.47f));
                break;
            case Design.AutoPetter:
                Turn(7.5f,5.45f,7.5f,5.4f,24,(0,.70f),(1.45f,.91f),(3.45f,1),
                    (6.35f,.85f),(9.75f,.78f),(10f,.68f));
                Box(3.1f,10.9f,3.05f,8.65f,8f,11.5f);
                CornerBody(2.25f,5.7f,2.35f,7.5f,9.1f,12.2f,.52f,.64f,2);
                Box(9.6f,11.6f,3.9f,8.75f,9.4f,12.7f);
                Box(6.45f,8.55f,1.75f,4.2f,12.5f,16.45f);
                Eaves(3.8f,8.7f,1.23f,(6.15f,13.0f),(8.25f,14.15f),(10.4f,13.55f),(12.2f,11.35f));
                break;
        }
    }
}
