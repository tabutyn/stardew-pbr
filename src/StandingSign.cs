namespace StardewPBR;

internal static class StandingSign
{
    internal static bool Model(Design shape)=>shape is Design.Sign or Design.StoneSign or Design.DarkSign or Design.TextSign;

    // The magenta contact tint is part of the atlas frame. It is paint
    // on the ground, never part of the base supporting the sign.
    internal static bool FootPaint(int row,uint ink)=>row>=28 && ink==0x8f11001eu;

    internal static bool DisplayPlacement(float x,float y,float width,float height,bool large)
    {
        // Object.drawInMenu adds a 32-pixel center. Small objects use 75%
        // scale (one extra display pixel to the right) and have a second
        // tinted pass three display pixels below the sticker.
        static bool Close(float a,float b)=>Math.Abs(a-b)<.025f;
        return Close(x,large?5:2.25f) && Close(width,large?6:12) && Close(height,12) &&
            (Close(y,-8) || !large && Close(y,-7.25f));
    }
}

internal sealed partial class Builder
{
    void StandingBoard(Design shape)
    {
        switch(shape)
        {
            case Design.Sign:
                Box(5.05f,9.95f,.35f,3.55f,0,27.9f);
                Box(.10f,15.90f,1f,3.65f,7.25f,25.25f);
                Box(.95f,15.05f,.62f,3.85f,24.2f,26.15f);
                Box(.85f,15.15f,.56f,3.72f,7.05f,8.55f);
                break;
            case Design.StoneSign:
                // The narrow post is visible only above and below
                // the slab. Its top and the two bevels are three rows.
                Box(5,10,1.5f,4.75f,1,24);
                Box(5,10,.5f,4.75f,.5f,7);
                Box(6,9,0,3,0,1);
                Roof(2,5,23,(5,24),(6,25),(9,25),(10,24));
                Extrude(.5f,3.5f,6.5f,0,new[]{(0f,22f),(1f,23.5f),(15f,23.5f),(16f,22f)},
                    x=>x is 0 or 16?2:.5f);
                break;
            case Design.TextSign:
                Box(4.5f,9.50f,.45f,3.60f,0,18.25f);
                Box(.10f,13.90f,1.20f,3.80f,7.4f,16.28f);
                Box(.55f,13.45f,.64f,3.95f,15.75f,17.2f);
                Box(.45f,13.55f,.72f,3.9f,6.85f,8.25f);
                break;
            case Design.DarkSign:
                Box(1.2f,4.25f,.18f,4.15f,0,6.8f);
                Box(11.75f,14.8f,.18f,4.15f,0,6.8f);
                Box(0,16,1.05f,4.80f,5f,25.85f);
                Box(.05f,15.95f,.46f,4.7f,4.8f,7.6f);
                Box(.12f,1.6f,.52f,4.75f,6.5f,25.3f);
                Box(14.4f,15.88f,.52f,4.75f,6.5f,25.3f);
                Roof(1.25f,4.6f,25.5f,(.1f,25.55f),(.55f,27.55f),(2.65f,28.0f),(4.5f,25.5f));
                Roof(1.25f,4.6f,25.5f,(4.9f,25.55f),(6.3f,27.2f),(8.0f,28.4f),(9.7f,27.2f),(11.1f,25.55f));
                Roof(1.25f,4.6f,25.5f,(11.5f,25.5f),(13.35f,28.0f),(15.45f,27.55f),(15.9f,25.55f));
                break;
        }
    }
}
