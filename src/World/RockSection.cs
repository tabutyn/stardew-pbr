namespace StardewPBR;

// Projected rows and Z share units. One unit down per row holds world
// Y constant. Any extra length belongs to the two edge bevels.
internal readonly struct RockSection
{
    internal readonly float Lip,Toe;
    readonly float rise,top,bottom,edgeDrop,datum;

    internal RockSection(float lip,float toe,float front,float upper,float lower)
        :this(lip,toe,upper-lower,front-(upper+lower)*.5f)
    {
        datum=lower;
        // An authored plane fixes world Y. Fit the two short facets to
        // that plane when it can actually reach both surveyed landings.
        if(upper>lower && front>=lip+upper && front<=toe+lower)
        {
            edgeDrop=Math.Min(1,rise*.125f);
            top=front-upper+edgeDrop;
            bottom=front-lower-edgeDrop;
        }
    }

    internal float Z(float row)=>datum+Height(row);

    internal RockSection(float lip,float toe,float height):this(lip,toe,height,(lip+toe)*.5f) {}

    internal bool Face(float row)=>rise>0 && row>=Lip && row<Toe;

    internal RockSection(float lip,float toe,float height,float axis)
    {
        datum=0;
        Lip=lip;
        Toe=toe;
        rise=Math.Max(0,height);
        float spare=toe-lip-rise;
        edgeDrop=Math.Clamp(spare*.125f,0,Math.Min(1,rise*.125f));
        float half=rise*.5f-edgeDrop;
        float center=spare>0?Math.Clamp(axis,lip+rise*.5f,toe-rise*.5f):(lip+toe)*.5f;
        top=spare>0?center-half:lip;
        bottom=spare>0?center+half:toe;
    }

    internal static RockSection Between(float lip,float toe,float rise)=>new(lip,toe,rise);

    // Convert a front in world Y to the projected centre of the face.
    internal static RockSection FromFront(float lip,float toe,float low,float high,float front)=>
        new(lip,toe,front,high,low);

    internal static Terrain.BankCell Join(RockSection west,RockSection east,float row)=>
        new(west.Height(row),east.Height(row),east.Height(row+1),west.Height(row+1));

    internal float Height(float row)
    {
        if(row<=Lip)return rise;
        if(row>=Toe)return 0;
        if(row<top)return rise-edgeDrop*(row-Lip)/(top-Lip);
        if(row>bottom)return edgeDrop*(Toe-row)/(Toe-bottom);
        return edgeDrop+(rise-2*edgeDrop)*(bottom-row)/(bottom-top);
    }
}
