namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool WorkshopModel(Design design)=>WorkshopShell(design).Width>0;

    static (int Width,int Depth) WorkshopShell(Design design)=>design switch {
        Design.Crystalarium=>(16,10),Design.CoffeeMaker=>(16,10),Design.Telephone=>(16,9),
        Design.SodaCabinet=>(16,8),Design.MushroomTray=>(16,13),_=>default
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
        // The dark cap projects beyond both sides of the chamber.
        // Two bright rails flank a recessed crystal strip on the lid.
        CornerBody(0,16,0,10,12,14.75f,1.72f,1.8f,4);
        foreach(int x in new[]{1,11})
            Across(x,x+4,14.6f,(.7f,15.35f),(2,16.85f),(6.85f,18.95f),(7.65f,18.35f));
        Box(5,11,2.25f,9.9f,14.65f,15.15f);
        foreach(int d in new[]{3,6,8})Box(5,11,d,d+1,15,15.85f);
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
        // Flat two-board cabinet, with the red phone seated on it.
        // The handset spans columns 2..13 above the inset keypad.
        // The cabinet spans atlas rows 18..26. The four-row gap
        // below it remains open between the two pairs of legs.
        Stand(1,15,0,8.5f,4.5f,3);
        Box(0,16,0,9,4,13);
        Box(1,15,0,1,3,4);
        Box(7,9,0,.4f,9,10);
        CornerBody(3,12,1,8,13,14.5f,.6f,.55f,2);
        Across(3,12,14,(1.25f,14.6f),(5.7f,16.4f),(7.25f,16.4f));
        foreach(int x in new[]{4,12})
            Turn(x,5.8f,2,1.85f,16,(15.7f,.78f),(17.15f,1),(18.7f,.75f));
        CornerBody(4,12,5,7.3f,17,18.7f,.8f,.7f,3);
    }

    void DrinkCabinet()
    {
        // One flat door below the eight-row vent. Only the silver
        // grip stands clear of the painted lettering.
        Extrude(.35f,8,0,0,new[]{(0f,21.8f),(1f,23f),(15f,23f),(16f,21.8f)});
        Box(10,14,0,.75f,7,15);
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
