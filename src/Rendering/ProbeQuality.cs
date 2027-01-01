namespace StardewPBR;

// Width counts cells along each horizontal axis. Height counts intervals
// between the floor and ceiling, so the two endpoints are always retained.
internal sealed record ProbeQuality(int Face,int Width,int Levels)
{
    // Keep the full reference available for comparisons and validation.
    internal static readonly ProbeQuality Standard=new(4,128,7);
    internal static readonly ProbeQuality Balanced=new(2,64,6);
    internal static readonly ProbeQuality Fast=new(2,32,5);
    internal static readonly ProbeQuality Adaptive=new(4,32,5){Refine=true};
    internal bool Refine {get;init;}
    internal int Components=>Refine?9:6;
    internal int Height=>Width/2+1;
    internal int Page=>Face*Width;
    internal int Columns=>Width<=64?3:5;
    internal int Rows=>(Height+Columns-1)/Columns;
    internal int LastFace=>Face<<(Levels-1);
    internal int Steps=>Enumerable.Range(0,Levels).Sum(i=>1+(Width/2>>i));
    internal int MaxLayers=>System.Numerics.BitOperations.Log2((uint)Width);
    internal string Density=>Width switch {32=>"0.25x",64=>"0.5x",128=>"1x",_=>"2x"};
    internal bool Valid=>Face is 1 or 2 or 4 or 8 or 16 && Width is 32 or 64 or 128 or 256 &&
        Levels is >=3 and <=8 && Levels<=MaxLayers;
    internal int MaxTexture=>Math.Max(Refine?LocalProbes.AtlasHeight:0,Math.Max(6*Page,Math.Max(Components*Width*Columns,Width*Rows)));
    internal long HistoryBytes=>16L*Components*Columns*Rows*Width*Width;
    internal long PageBytes=>8L*6*Page*Page*(2*Levels-1);
    // Two float4 first-hit buffers, and the two ping-pong reduction targets.
    internal long InspectBytes=>16L*6*LastFace*LastFace+
        8L*6*Page*Page*((LastFace>2?4:0)+(LastFace>4?1:0))/16;
    internal long PeakBytes=>PageBytes+HistoryBytes+InspectBytes+(Refine?LocalProbes.Bytes:0);
    internal string? Warning(int limit,long budget)
    {
        if(!Valid)return $"Max {MaxLayers} layers at {Density}";
        if(MaxTexture>limit)return $"Atlas over {limit} px";
        if(PeakBytes>budget)return "Not enough GPU memory";
        return null;
    }
}
