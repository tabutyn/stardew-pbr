namespace StardewPBR;

// Asset names only. Neither a cached texture nor a reference to a game
// object needs to survive the scene it came from. SMAPI supplies names
// without locale. Game textures can use either directory separator.
internal sealed class SceneArt
{
    readonly HashSet<string> names=new(StringComparer.OrdinalIgnoreCase);

    static string Key(string name)
    {
        name=name.Replace('\\','/');
        if(name.EndsWith(".xnb",StringComparison.OrdinalIgnoreCase) ||
           name.EndsWith(".png",StringComparison.OrdinalIgnoreCase))name=name[..^4];
        return name;
    }

    public void Track(string? name)
    {
        if(!string.IsNullOrEmpty(name) && name[0]!='@')names.Add(Key(name));
    }
    public bool Contains(string? name)=>!string.IsNullOrEmpty(name) && names.Contains(Key(name));
    public bool AffectedBy(SceneArt batch)=>names.Overlaps(batch.names);
}

// Several hundred unrelated items share the same stock sheet. A reloaded
// bottle doesn't affect a baked chest or stump on another part of it.
internal sealed class SheetCoverage
{
    readonly HashSet<(int X,int Y,int Right,int Bottom)> frames=new();
    readonly int width,height;
    public SheetCoverage(int width,int height){this.width=width;this.height=height;}

    public void Include(float u,float v,float du,float dv)
    {
        // Flips reverse a span. Include both edges of sub-texel insets.
        int x=(int)MathF.Floor(Math.Min(u,u+du)),y=(int)MathF.Floor(Math.Min(v,v+dv));
        int r=(int)MathF.Ceiling(Math.Max(u,u+du)),b=(int)MathF.Ceiling(Math.Max(v,v+dv));
        frames.Add((x,y,r,b));
    }

    public bool Matches<T>(T[] before,T[] after,int w,int h) where T:struct,IEquatable<T>
    {
        if(w!=width || h!=height || (long)w*h!=before.Length || after.Length!=before.Length)return false;
        foreach(var (x,y,r,b) in frames)
        {
            if(x<0 || y<0 || r>width || b>height || r<=x || b<=y)return false;
            for(int j=y;j<b;j++)
            {
                int start=j*width+x;
                if(!before.AsSpan(start,r-x).SequenceEqual(after.AsSpan(start,r-x)))return false;
            }
        }
        return true;
    }
}
