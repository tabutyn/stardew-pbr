namespace StardewPBR;

internal sealed partial class Builder
{
    static bool AuthoredSculpture(Design design)=>SculptureShell(design).Width>0;

    static (int Width,int Depth) SculptureShell(Design design)=>design switch {
        Design.StoneFrog or Design.WickedSculpture or Design.MiniObelisk=>(16,12),
        Design.ClawedOwl=>(14,10), Design.PlinthOwl=>(15,11),
        Design.SingingCrystal=>(16,14), _=>default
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
                Turn(7.95f,6.05f,6.55f,3.55f,8,(20.15f,.24f),(23.2f,1),(26.65f,.14f));
                break;
        }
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
