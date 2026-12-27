namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool WorkshopModel(Design design)=>WorkshopShell(design).Width>0;

    static (int Width,int Depth) WorkshopShell(Design design)=>design switch {
        Design.Crystalarium=>(16,10),Design.CoffeeMaker=>(16,10),Design.Telephone=>(16,9),
        Design.SodaCabinet=>(16,11),Design.MushroomTray=>(16,13),_=>default
    };

    void Workshop(Design design)
    {
        switch(design)
        {
            case Design.Crystalarium:CrystalChamber();break;
            case Design.CoffeeMaker:CoffeeStation();break;
            case Design.Telephone:DeskPhone();break;
            case Design.SodaCabinet:DrinkCabinet();break;
            case Design.MushroomTray:GrowTray();break;
        }
    }

    void CrystalChamber()
    {
        CornerBody(.55f,15.45f,.45f,9.65f,0,4.25f,1.85f,1.3f,3);
        // The blue opening is a round inset chamber. Rim and side stiles
        // surround an inner crystal, with the pane ahead of it.
        Box(1.1f,3.95f,.75f,8.45f,3.8f,12.9f);
        Box(12.05f,14.9f,.75f,8.45f,3.8f,12.9f);
        Box(2.85f,13.15f,7.2f,9.0f,4f,13.0f);
        Turn(8,4.75f,2.65f,2.2f,6,(4.65f,.78f),(5.9f,1),(9.2f,.93f),(10.45f,.19f));
        Box(3.15f,12.85f,.62f,2.65f,4.25f,5.45f);
        Box(3.15f,12.85f,.62f,2.65f,11.05f,12.55f);
        int pane=faces.Count;
        CornerBody(3.8f,12.2f,1.12f,1.62f,5.35f,11.45f,1.25f,.2f,3);
        transparentFaces??=new();
        for(int i=pane;i<faces.Count;i++)transparentFaces.Add(i);
        CornerBody(1.0f,15.0f,1.45f,9.25f,12.5f,15.8f,1.5f,1.1f,3);
        Box(3f,5.05f,4.1f,8.6f,15.45f,17.25f);
        Box(10.95f,13f,4.1f,8.6f,15.45f,17.25f);
        Box(4.4f,11.6f,5.15f,7.25f,15.5f,16.2f);
    }

    void CoffeeStation()
    {
        Stand(1.4f,14.6f,.9f,8.8f,4.35f,2.45f);
        CornerBody(.28f,15.72f,.35f,9.75f,3.85f,6.35f,1.15f,1.25f,3);
        Box(1.15f,14.85f,6.7f,9.25f,6.1f,17.9f);
        Box(1.15f,3.2f,1.6f,7.0f,6.1f,13.6f);
        Box(12.7f,14.85f,1.4f,7.0f,6.1f,14.15f);
        CornerBody(1.35f,14.65f,1.15f,9.3f,13.05f,18.8f,1.05f,.85f,3);
        Box(2.1f,13.9f,3.85f,8.85f,18.4f,20.4f);
        Turn(8,3.0f,1.22f,1.06f,12,(11.35f,.68f),(11.7f,.83f),(13.25f,1));
        Box(4.2f,11.75f,1.05f,5.35f,6.2f,6.75f);
    }

    void DeskPhone()
    {
        Stand(1.25f,14.75f,.75f,8.65f,3.3f,2.55f);
        CornerBody(.25f,15.75f,.4f,8.85f,3.05f,9.5f,.8f,1.05f,3);
        Box(2.45f,13.55f,.43f,2.1f,4.5f,7.5f);
        CornerBody(2.4f,13.6f,2.3f,8.0f,9.2f,12.8f,1.05f,1.1f,3);
        Box(4.25f,11.75f,3.35f,6.6f,12.6f,14.45f);
        // Two rounded receiver cups are attached to the bridge. Clearance
        // under its midsection is kept separate from the telephone base.
        Turn(4.15f,5.85f,2.15f,1.75f,18,(13.9f,.61f),(14.4f,.91f),(15.45f,1),(16.25f,.71f));
        Turn(11.85f,5.85f,2.15f,1.75f,18,(13.9f,.61f),(14.4f,.91f),(15.45f,1),(16.25f,.71f));
        CornerBody(4.4f,11.6f,4.45f,7.25f,15.25f,17.15f,.74f,.6f,3);
    }

    void DrinkCabinet()
    {
        CornerBody(.05f,15.95f,.22f,10.75f,1.0f,4.45f,.95f,.92f,3);
        Stand(1.15f,14.85f,.95f,9.65f,1.3f,2.0f);
        Box(.32f,4.15f,.35f,10.4f,4.1f,20.7f);
        Box(11.95f,15.68f,.35f,10.4f,4.1f,20.7f);
        Box(4.05f,12.05f,3.7f,10.6f,4.1f,20.7f);
        Box(4.05f,12.05f,.45f,4.0f,11.75f,20.7f);
        CornerBody(.3f,15.7f,.27f,10.5f,20.25f,22.25f,.96f,1.05f,3);
        Box(1.4f,4.05f,.02f,1.0f,2.45f,16.8f);
        Box(12.1f,14.5f,.04f,1.1f,2.45f,17.0f);
        Box(4.05f,12.1f,.04f,1.15f,2.45f,4.8f);
        Box(4.05f,12.1f,.04f,1.15f,10.1f,12.05f);
        Box(3.85f,12.75f,.12f,1.25f,16.15f,20.7f);
        Box(11.3f,13.75f,.04f,.65f,7.6f,13.25f);
    }

    void GrowTray()
    {
        CornerBody(.25f,15.75f,.35f,12.7f,0,3.1f,.85f,.95f,3);
        Box(.45f,15.55f,.35f,2.1f,2.7f,7.85f);
        Box(.5f,2.15f,2.1f,11.25f,2.7f,7.85f);
        Box(13.85f,15.5f,2.1f,11.25f,2.7f,7.85f);
        Box(.5f,15.5f,11.25f,12.55f,2.7f,7.85f);
        Box(2.1f,13.9f,2.05f,11.35f,2.65f,4.45f);
    }

    void Stand(float left,float right,float front,float back,float rise,float size)
    {
        Box(left,left+size,front,front+size,0,rise);
        Box(right-size,right,front,front+size,0,rise);
        Box(left,left+size,back-size,back,0,rise);
        Box(right-size,right,back-size,back,0,rise);
    }
}
