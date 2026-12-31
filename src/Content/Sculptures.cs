namespace StardewPBR;

internal sealed partial class Builder
{
    static bool AuthoredSculpture(Design design)=>SculptureShell(design).Width>0;

    static (int Width,int Depth) SculptureShell(Design design)=>design switch {
        Design.StoneFrog or Design.WickedSculpture or Design.MiniObelisk=>(16,12),
        Design.ClawedOwl=>(14,10), Design.PlinthOwl=>(15,11),
        Design.SingingCrystal=>(16,14), Design.FortuneCat=>(15,11),
        Design.HeartEffigy or Design.BlessingFigure or Design.DwarfFigure=>(16,12), _=>default
    };

    void Sculpture(Design design)
    {
        switch(design)
        {
            case Design.StoneFrog:
                CornerBody(.05f,15.95f,0,11.85f,0,3,1.65f,1.2f,2);
                Turn(8,5.85f,6.6f,4.5f,20,(2,.79f),(5.7f,1),(8.35f,.92f),(12.9f,.7f));
                Turn(8,5.65f,7.3f,4.25f,20,(11.5f,.66f),(12.8f,.89f),(14.75f,1),(17.15f,.76f));
                foreach(float x in new[]{4,12})
                {
                    Turn(x,4.75f,2.3f,2.2f,12,(15.3f,1),(18.25f,.89f),(18.85f,.64f));
                    Turn(x,2.6f,3.65f,2.4f,12,(2.3f,.77f),(4.5f,1),(6.8f,.8f));
                }
                break;
            case Design.ClawedOwl:
                Owl(7,5.35f,2.6f,18.8f,4.05f);
                Box(4,10,2.25f,6.35f,1.85f,4.1f);
                foreach(float x in new[]{3.6f,10.4f})
                    CornerBody(x-2.55f,x+2.55f,0,6.2f,0,3.85f,1.15f,.95f,2);
                break;
            case Design.PlinthOwl:
                CornerBody(.05f,14.95f,0,10.85f,0,5.7f,1.7f,1.85f,2);
                CornerBody(.35f,14.65f,.2f,10.6f,5.5f,6.7f,1.2f,1.2f,2);
                Owl(7.5f,5.8f,6.4f,22.65f,5.0f);
                break;
            case Design.WickedSculpture:
                CornerBody(.05f,15.95f,0,11.7f,0,3.5f,1.15f,1.35f,1);
                Turn(8,6.65f,5.4f,3.9f,16,(3.25f,1),(10.6f,.68f),(13.7f,.99f),(15.6f,.79f));
                Box(2.25f,5.4f,.8f,7.3f,3.15f,13);
                Box(10.6f,13.75f,.8f,7.3f,3.15f,13);
                Roof(2.15f,6.45f,11.5f,(.25f,15.25f),(2.6f,17.3f),(5.5f,15.6f));
                Roof(2.15f,6.45f,11.5f,(10.5f,15.6f),(13.4f,17.3f),(15.75f,15.25f));
                Turn(8,6.15f,7.95f,4.45f,16,(15.05f,.83f),(17.8f,.99f),(21.3f,1),(23.05f,.86f));
                Roof(3.3f,8.75f,21.5f,(1.35f,23.2f),(3.7f,25.3f),(6.5f,23.7f));
                Roof(3.3f,8.75f,21.5f,(9.5f,23.7f),(12.3f,25.3f),(14.65f,23.2f));
                break;
            case Design.SingingCrystal:
                CornerBody(.05f,15.95f,0,13.5f,0,4.45f,1.55f,1.4f,2);
                Turn(8,7,8,6,8,(3.5f,.76f),(6.2f,.97f),(18.8f,.98f),
                    (21.1f,.8f),(25.15f,.1f));
                break;
            case Design.MiniObelisk:
                Turn(8,6,8,5.98f,4,(0,1),(2.8f,1),(6.45f,.92f),
                    (11.25f,.63f),(18.7f,.26f),(20.05f,.13f));
                Turn(8,5.6f,1.25f,1.15f,10,(18.6f,1),(22.25f,1));
                // Central ball at (8,6) in the native tile. The bright
                // points belong to the finial and the two side lugs.
                Turn(8,5.6f,4,2.3f,20,(20,.34f),(20.8f,.76f),(22.1f,.97f),
                    (22.9f,1),(24.1f,.91f),(25.3f,.64f),(25.9f,.17f));
                DisplayRod(P(2,5.6f,22.9f),P(14,5.6f,22.9f),.75f,.75f);
                break;
            case Design.FortuneCat:
                Turn(7.5f,5.2f,5.6f,4.35f,16,(0,.8f),(3.6f,1),(9.7f,1),(14.4f,.68f));
                foreach(float x in new[]{2.65f,12.35f})
                {
                    CornerBody(x-2.55f,x+2.55f,0,6.75f,0,4.5f,1.15f,1.15f,2);
                    Turn(x,5.4f,2.5f,2.8f,16,(5.15f,.75f),(8.8f,1),(12.5f,.84f),(14.7f,.64f));
                }
                CornerBody(4.55f,10.45f,.25f,3.65f,0,13.4f,2.1f,1.2f,3);
                Turn(7.5f,5.35f,7.2f,4.55f,20,(13.6f,.66f),(16.75f,1),(20.5f,.94f),(22.2f,.76f));
                Roof(3.35f,8.15f,19.5f,(.35f,23.85f),(2.65f,24.6f),(4.7f,22.65f));
                Roof(3.35f,8.15f,19.5f,(10.3f,22.65f),(12.35f,24.6f),(14.65f,23.85f));
                break;
            case Design.HeartEffigy:
                CornerBody(5.5f,10.5f,0,8.05f,0,6.75f,.85f,1.2f,2);
                Turn(8,6.25f,6.5f,5.75f,20,(2.3f,.72f),(6.25f,1),
                    (10.6f,.95f),(14.7f,.7f));
                foreach(float x in new[]{3.2f,12.8f})
                {
                    CornerBody(x-2.75f,x+2.75f,0,8.7f,0,4.2f,1.25f,1.5f,2);
                    Turn(x,5.65f,3.15f,3.0f,16,(7.5f,.75f),(11.15f,1),(14.7f,.58f));
                }
                Turn(8.35f,5.9f,7.55f,4.4f,20,(13.25f,.76f),(17.35f,1),(21.4f,.96f),(22.7f,.77f));
                Roof(3.7f,7.5f,20.7f,(1.1f,23.8f),(3.0f,25.2f),(5.15f,22.6f));
                Roof(3.7f,7.5f,20.7f,(10.85f,22.6f),(13.5f,25.2f),(15.95f,23.8f));
                HeartRelief();
                break;
            case Design.BlessingFigure:
                CornerBody(.1f,15.9f,0,11.75f,0,3.4f,1.35f,1.35f,2);
                Turn(8,6.15f,7.75f,5.8f,16,(1.5f,1),(6.2f,.93f),(11,.79f),
                    (15.75f,.65f),(18.9f,.68f));
                Turn(8,6.35f,7.7f,4.9f,16,(13.35f,.7f),(16.9f,.99f),
                    (20.95f,1),(23.55f,.78f),(24.9f,.59f));
                Turn(8,3.8f,3.4f,2.05f,16,(16.4f,.77f),(18.35f,1),(21.6f,.89f));
                foreach(float x in new[]{4.3f,11.7f})
                    Turn(x,3.2f,2.6f,2.2f,12,(10.3f,.6f),(12.75f,1),(15.1f,.85f));
                Turn(8,2.25f,2.65f,1.65f,12,(4.3f,.64f),(6.55f,1),(8.8f,.86f));
                break;
            case Design.DwarfFigure:
                CornerBody(.1f,15.9f,0,11.7f,0,5.95f,1.35f,1.25f,2);
                Box(2.4f,6.35f,.65f,9.2f,5.25f,11.2f);
                Box(9.65f,13.6f,.65f,9.2f,5.25f,11.2f);
                CornerBody(2.35f,13.65f,2.45f,10.7f,9.3f,17.5f,1.9f,1.5f,2);
                Turn(2.55f,4.5f,2.5f,2.9f,16,(9.7f,.58f),(13,1),(16.35f,.83f));
                Turn(13.45f,4.5f,2.5f,2.9f,16,(9.7f,.58f),(13,1),(16.35f,.83f));
                CornerBody(2.15f,13.85f,3.7f,10.65f,16.75f,23.15f,1.75f,1.35f,2);
                Roof(.8f,10.5f,20.4f,(.65f,20.9f),(3.6f,23.5f),(12.4f,23.5f),(15.35f,20.9f));
                Roof(3.3f,7.95f,22.1f,(.55f,24),(2.45f,26.2f),(4.8f,23.9f));
                Roof(3.3f,7.95f,22.1f,(11.2f,23.9f),(13.55f,26.2f),(15.45f,24));
                break;
        }
    }

    void HeartRelief()
    {
        (float X,float Z)[] top={(3.2f,12.2f),(4.7f,14.05f),(6.45f,14.3f),(8,12.65f),
            (9.55f,14.3f),(11.3f,14.05f),(12.8f,12.2f)};
        (float X,float Z)[] point={(3.2f,10.4f),(4.7f,9.1f),(6.45f,7.65f),(8,6.3f),
            (9.55f,7.65f),(11.3f,9.1f),(12.8f,10.4f)};
        Extrude(.55f,2.85f,0,0,top,underside:point);
    }

    void Owl(float x,float d,float bottom,float crown,float ear)
    {
        float h=crown-bottom;
        Turn(x,d,5.45f,4.15f,20,(bottom,.78f),(bottom+h*.25f,1),
            (bottom+h*.58f,.85f),(bottom+h*.71f,.79f));
        Turn(x,d-.15f,5.55f,3.65f,20,(bottom+h*.52f,.73f),(bottom+h*.68f,1),
            (bottom+h*.91f,.88f),(crown,.71f));
        foreach(float offset in new[]{-1,1})
        {
            Turn(x+offset*3.8f,d+.3f,3.1f,3.3f,16,(bottom+h*.14f,.52f),
                (bottom+h*.37f,1),(bottom+h*.67f,.73f));
            Turn(x+offset*ear,d-.25f,1.65f,1.45f,10,(crown-2.45f,1),(crown+.95f,.54f));
        }
        Turn(x,d-2.7f,1.35f,1.45f,10,(bottom+h*.59f,.37f),
            (bottom+h*.7f,1),(bottom+h*.76f,.82f));
    }
}
