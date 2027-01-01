namespace StardewPBR;

// When an object and its support are painted on one opaque source,
// keep their ownership separate. Rows are measured at pixel centers
// in the complete drawing. The wall and floor patches supply the
// material revealed when the viewer moves off the original camera.
internal sealed record RoomMotif(int Wall,int Floor,int Start,params (int Left,int Right)[] Rows)
{
    // Some foreground overlays repeat the object on transparent
    // pixels to cover a passing actor. Both stamps share one model.
    internal (int Front,int Back)? Overlay {get;init;}
    internal int Stamp(int tile)=>Overlay is { } pair && pair.Front==tile?pair.Back:tile;

    internal bool Owns(int x,int y)=>(uint)(y-Start)<Rows.Length &&
        x>=Rows[y-Start].Left && x<=Rows[y-Start].Right;

    internal static readonly RoomMotif Perch=new(-1,30,6,
        (5,15),(5,15),(5,15),(9,11),(9,11),(9,11),(9,11),(9,11),(9,11),(9,11),
        (9,11),(7,12),(7,13),(6,14),(6,14),(6,14),(6,14),(6,14),(7,13),(8,12)){Overlay=(49,29)};
    internal static readonly RoomMotif Tall=new(10,17,10,
        (6,11),(5,12),(4,13),(3,14),(3,14),(2,15),
        (2,15),(2,15),(2,15),(2,15),(2,15),(2,15),(2,15),(2,15),
        (2,15),(2,15),(2,14),(2,14),(3,14),(3,13),(4,12));
    internal static readonly RoomMotif Low=new(10,18,1,
        (2,10),(2,10),(1,11),(1,11),(1,11),(1,11),
        (0,11),(0,11),(0,11),(0,11),(0,11),(1,10),(2,9));
}

internal sealed partial class Builder
{
    void Perch()
    {
        Box(5,16,9,11,14,15);
        Box(9,12,9,12,2,14);
        VesselCourse[] foot={
            new(0,10.5f,4.375f,9.5f,3.5f,2.25f),new(1,10.5f,4.5f,9.5f,3.85f),
            new(2,10.5f,4.5f,9.5f,4),new(2.5f,10.375f,3.875f,9.5f,3.875f)
        };
        Vase(foot,foot.Length,16);
    }

    // The tall basket leans slightly out from its foot. Its top
    // binding sits proud of the taper and surrounds an inset lid.
    void WovenJar()
    {
        VesselCourse[] shape={
            new(0,8.25f,6,6.125f,5.625f,2.875f),new(1.25f,8.925f,6.875f,6.25f,6,2.5f),
            new(5,9,7,7,6.5f),new(8.75f,9,6.75f,7,6.375f),
            new(9.875f,9,6.125f,7,5.375f,1.875f),new(10.5f,9,6,7,5,1.75f),
            new(11,9,5.6f,7,4.3f),new(11,9,4.45f,7,3.25f),new(10.5f,9,4.45f,7,3.25f)
        };
        Vase(shape,shape.Length-2,16);
    }

    void ClayJar()
    {
        VesselCourse[] shape={
            new(0,5.75f,5.525f,5.25f,3.75f,2.125f),new(.75f,6.125f,5.825f,5.4f,4.5f),
            new(2.625f,6,6,5,4.575f),new(4,6.25f,5,5.5f,4.25f),
            new(5,6.5f,5.5f,5.25f,4.25f),new(6,6.5f,5.5f,5.25f,4.125f,2.6f),
            new(6,6.5f,4.5f,5.25f,3.25f),new(5.375f,6.5f,4.5f,5.25f,3.25f)
        };
        Vase(shape,shape.Length-2,16);
    }
}
