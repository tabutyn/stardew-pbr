namespace StardewPBR;

internal static class FieldBlockArt
{
    internal static bool Model(Design design)=>design is Design.DrumBlock or Design.FluteBlock;

    internal static Design Match(string? id,int columns,int x,int y)
    {
        int index=id switch { "(O)463"=>463,"(O)464"=>464,_=>-1 };
        if(index<0 || columns!=24 || x!=index%columns*16 || y!=index/columns*16)return Design.None;
        return index==463?Design.DrumBlock:Design.FluteBlock;
    }
}

internal sealed partial class Builder
{
    void FieldBlock(Design design)
    {
        // Both native blocks are short cases that sit on the ground.
        // Only the drum has a circular head and a raised tension rim.
        CornerBody(.45f,15.55f,.1f,8.9f,0,5.35f,1.85f,1.1f,3,.91f);
        Box(1.85f,14.15f,.6f,8.4f,.0f,1.5f);
        if(design==Design.DrumBlock)
        {
            Turn(8,4.43f,5.1f,3.72f,24,(4.85f,.94f),(5.75f,1),(6.9f,1),
                (7.55f,.93f),(7.55f,.73f),(6.58f,.69f));
            return;
        }

        CornerBody(.45f,15.55f,.12f,8.88f,4.9f,6.45f,1.85f,1.1f,3,.97f);
        Box(1.8f,14.2f,1.3f,7.7f,6.45f,6.74f);
        Box(.7f,2.1f,.8f,8.2f,6.2f,7.12f);
        Box(13.9f,15.3f,.8f,8.2f,6.2f,7.12f);
        Box(2.1f,13.9f,.33f,1.53f,6.2f,7.12f);
        Box(2.1f,13.9f,7.47f,8.67f,6.2f,7.12f);
    }
}
