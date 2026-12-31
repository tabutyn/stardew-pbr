namespace StardewPBR;

// Tree.draw anchors each of these source frames at the tile bottom.
// The mature tree uses multiple independent parts instead.
internal readonly record struct SaplingFrame(int X,int Y,int Height)
{
    internal static SaplingFrame? ForStage(int stage)=>stage switch
    {
        0=>new(32,128,16),
        1=>new(0,128,16),
        2=>new(16,128,16),
        3 or 4=>new(0,96,32),
        _=>null
    };
}

// Only changes to the fixed silhouette require a new capture. Neither
// changing hit points nor loose wood, sap or leaves enter this signature.
internal record struct TreeState
{
    int stumps;
    public bool Falling { get; private set; }

    public void Add(int x,int y,bool stump,bool falling)
    {
        Falling|=falling;
        if(stump)stumps^=HashCode.Combine(x,y);
    }
}
