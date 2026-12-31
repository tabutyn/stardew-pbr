namespace StardewPBR;

// Camera stops only. Resolve the head from the assembled flight so the
// view follows changes to its length and pitch. No height data lives here.
internal readonly record struct StairVisit(string Map,int X,int Y,string Name)
{
    internal static readonly StairVisit[] Stops={
        new("Town",48,47,"Town central stone steps"),
        new("Town",20,46,"Town west stone steps"),
        new("Town",74,35,"Town north timber steps"),
        new("Town",106,40,"Town east timber steps"),
        new("Forest",5,34,"Forest west steps"),
        new("Forest",98,99,"Forest sewer steps"),
        new("Backwoods",14,37,"Backwoods south steps")
    };

    internal static int Next(int current,bool previous)
    {
        if(current<0)return previous?Stops.Length-1:0;
        return (current+(previous?-1:1)+Stops.Length)%Stops.Length;
    }

    internal SpriteLandscape.Stair? Flight(SpriteLandscape land)
    {
        foreach(var run in land.Flights)
            if(X*16>=run.X && X*16<run.X+run.Width && Y*16>=run.Bottom && Y*16<run.Bottom+16)
                return run;
        return null;
    }
}
