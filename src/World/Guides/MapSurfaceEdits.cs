namespace StardewPBR;

// Source coordinates are pre-elevation atlas pixels in the native map view.
internal readonly record struct MapRegion(int X,int Y,int Width,int Height)
{
    internal bool Contains(int x,int y)=>x>=X && x<X+Width && y>=Y && y<Y+Height;
    internal bool Intersects(int x,int y,int width,int height)=>
        x<X+Width && X<x+width && y<Y+Height && Y<y+height;
    internal bool Valid=>X is >=0 and <65536 && Y is >=0 and <65536 &&
        Width is >0 and <=65536 && Height is >0 and <=65536;
}

internal readonly record struct CliffCourse(MapRegion Source,int Foundation,int Crest);
internal readonly record struct RaisedShelf(MapRegion Source,int Height);
internal readonly record struct RecessedBackdrop(MapRegion Source,int Foot);

internal sealed record MapSurfaceEdits(CliffCourse[] Cliffs,RaisedShelf[] Shelves,
    MapRegion[] LowGround,MapRegion[] PondBanks,RecessedBackdrop[] Backdrops)
{
    internal bool SameGeometry(MapSurfaceEdits? other)=>ReferenceEquals(this,other) || other!=null &&
        Cliffs.AsSpan().SequenceEqual(other.Cliffs) && Shelves.AsSpan().SequenceEqual(other.Shelves) &&
        LowGround.AsSpan().SequenceEqual(other.LowGround) && PondBanks.AsSpan().SequenceEqual(other.PondBanks) &&
        Backdrops.AsSpan().SequenceEqual(other.Backdrops);

    internal bool Valid=>Cliffs!=null && Shelves!=null && LowGround!=null &&
        PondBanks!=null && Backdrops!=null &&
        Cliffs.All(c=>c.Source.Valid && c.Foundation>=0 && c.Crest>c.Foundation && c.Crest<=144) &&
        Shelves.All(s=>s.Source.Valid && s.Height is >0 and <=144) &&
        LowGround.All(r=>r.Valid) && PondBanks.All(r=>r.Valid) &&
        Backdrops.All(b=>b.Source.Valid && b.Foot>=b.Source.Y+b.Source.Height && b.Foot<=65536);
}
