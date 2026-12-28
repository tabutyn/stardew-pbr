namespace StardewPBR;

// Coordinates in source pixels. Keep the camera well inside a tile-aligned
// capture so a single step across a section boundary does not rebuild twice.
internal readonly record struct MapWindow(int X,int Y,int Width,int Height)
{
    // Startup and the editor must agree on which maps can supply a bare
    // scene. Only the editor pans independently of the player's viewport.
    internal static MapWindow? ReviewExtent(string name,string? asset,int width,int height)
    {
        if(name is not ("Town" or "Forest"))return null;
        return (name,TerrainMapKey.From(asset,name).Value,width,height) switch
        {
            ("Town","maps/town",2080,1760)=>new(0,0,width,height),
            ("Forest","maps/forest",ForestLines.Size,ForestLines.Size)=>new(0,0,width,height),
            _=>null
        };
    }

    public static MapWindow Around(int width,int height,int centerX,int centerY)
    {
        if(width<=0 || height<=0)throw new ArgumentOutOfRangeException();
        int w=Math.Min(width,1536),h=Math.Min(height,1280);
        return new(Math.Clamp((centerX-w/2)/16*16,0,width-w),
            Math.Clamp((centerY-h/2)/16*16,0,height-h),w,h);
    }

    public bool NeedsRefresh(int width,int height,int x,int y,int viewW,int viewH)
    {
        int mx=Math.Clamp((Width-viewW)/4,0,128),my=Math.Clamp((Height-viewH)/4,0,128);
        if((X==0 || x>=X+mx) && (Y==0 || y>=Y+my)
            && (X+Width>=width || x+viewW<=X+Width-mx)
            && (Y+Height>=height || y+viewH<=Y+Height-my))return false;
        return this!=Around(width,height,x+viewW/2,y+viewH/2);
    }
}
