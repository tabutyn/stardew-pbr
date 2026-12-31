namespace StardewPBR;

// The visible surface and mouse capture use the same dimensions in UI pixels.
internal readonly record struct PanelLayout(int Count,int Capacity,int First)
{
    internal const int Top=96,Step=38,Footer=46,Padding=10;
    internal bool Paged=>Count>Capacity;
    internal int Visible=>Math.Min(Count,Capacity);
    internal int End=>Top+Visible*Step;
    internal int Height=>End+(Paged?Footer:Padding);
    internal int Rail=>Visible*Step-4;
    internal int Thumb=>Paged?Math.Min(Rail,Math.Max(26,Rail*Visible/Count)):Rail;
    internal int ThumbY=>Paged?(int)Math.Round(First*(double)(Rail-Thumb)/(Count-Visible)):0;
    internal int FromThumb(int y)=>Rail<=Thumb?0:
        (int)Math.Round(Math.Clamp(y,0,Rail-Thumb)*(double)(Count-Visible)/(Rail-Thumb));

    internal static PanelLayout Fit(int height,int count,int first)
    {
        int available=height-24-Top;
        int capacity=Math.Max(1,(available-(count*Step+Padding<=available?Padding:Footer))/Step);
        return new(count,capacity,Math.Clamp(first,0,Math.Max(0,count-capacity)));
    }

    // Reveal the new controls without scrolling their header out of sight.
    internal int Reveal(int header,int last)=>Math.Clamp(First,
        Math.Max(0,Math.Min(header,last-Capacity+1)),header);
}

internal enum PanelSection { Review,Camera,Study,Views,Scene,Time,Lighting,Probes,Lab }

internal sealed class PanelNavigation
{
    internal sealed record Page(string Title,bool ByTopic=false,string? Group=null,string? Subgroup=null);
    readonly Stack<(Page? Page,int Offset)> parents=new();
    readonly HashSet<PanelSection> expanded=new(){PanelSection.Review,PanelSection.Camera,PanelSection.Study};
    int scenesOffset,graphicsOffset;
    internal bool Graphics;
    internal bool Compact;
    internal Page? Current {get;private set;}
    internal int First
    {
        get=>Graphics?graphicsOffset:scenesOffset;
        set {if(Graphics)graphicsOffset=value;else scenesOffset=value;}
    }
    internal bool Expanded(PanelSection section)=>expanded.Contains(section);
    internal void Toggle(PanelSection section)
    {
        if(!expanded.Remove(section))expanded.Add(section);
    }
    internal void Enter(Page page)
    {
        parents.Push((Current,scenesOffset));
        Current=page;
        scenesOffset=0;
    }
    internal void Back()
    {
        if(parents.TryPop(out var parent))(Current,scenesOffset)=parent;
    }
    internal void Home()
    {
        Current=null;
        parents.Clear();
        scenesOffset=0;
    }
}
