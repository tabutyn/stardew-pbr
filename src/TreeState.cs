namespace StardewPBR;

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
