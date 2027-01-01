using System.Text.Json;
using System.Text.Json.Serialization;

namespace StardewPBR;

// A view selects either a surface channel or a diagnostic in the live light pass.
internal enum Inspection { RGB, Original, Normal, Metal, Roughness, Occlusion, Mesh, Height, Shadows, Reflections, Direct, Bounce, Send,
    Emission, Interval0, Interval1, Interval2, Interval3, Coverage, Direction, Visibility, Error, CursorShadow, BounceDirection, Grid0, Grid1, Grid2, Grid3 }

internal static class InspectionViews
{
    internal static bool ProbeGrid(this Inspection view)=>view is >=Inspection.Grid0 and <=Inspection.Grid3;
    internal static bool StudyOnly(this Inspection view)=>view is >=Inspection.Emission and <=Inspection.Error;
    internal static string Label(this Inspection view)=>view switch {
        Inspection.Emission=>"Emissive surfaces",Inspection.Coverage=>"Probe coverage",
        Inspection.Direction=>"Incoming direction",Inspection.Visibility=>"Light visibility",
        Inspection.Error=>"Reference error ×4",Inspection.CursorShadow=>"Cursor visibility",
        Inspection.BounceDirection=>"Bounce direction",
        >=Inspection.Grid0 and <=Inspection.Grid3=>"Probe grid "+(view-Inspection.Grid0),
        >=Inspection.Interval0 and <=Inspection.Interval3=>"Cascade "+(view-Inspection.Interval0),
        Inspection.Occlusion=>"Ambient occlusion",Inspection.Mesh=>"Untextured mesh",
        Inspection.Bounce=>"Indirect light",Inspection.Send=>"Outgoing light",
        Inspection.Direct=>"Direct light",Inspection.Shadows=>"Sun shadows",
        Inspection.Reflections=>"Reflections",_=>view.ToString()};

    internal static bool Available(this Inspection view,bool gpu)=>gpu ||
        view is Inspection.RGB or Inspection.Original or Inspection.Normal or Inspection.Metal or Inspection.Roughness or Inspection.Mesh;

    internal static DisplayMode Surface(this Inspection view)=>view switch {
        Inspection.Original=>DisplayMode.Original,Inspection.Normal=>DisplayMode.SurfaceNormals,
        Inspection.Metal=>DisplayMode.Metalness,Inspection.Roughness=>DisplayMode.Roughness,
        Inspection.Occlusion=>DisplayMode.Occlusion,Inspection.Mesh=>DisplayMode.Mesh,_=>DisplayMode.Lit};
    internal static LightInspection Light(this Inspection view)=>view switch {
        >=Inspection.Emission=>(LightInspection)((int)LightInspection.Emission+(view-Inspection.Emission)),
        Inspection.Shadows=>LightInspection.Shadows,Inspection.Height=>LightInspection.Height,
        Inspection.Reflections=>LightInspection.Reflections,Inspection.Direct=>LightInspection.Direct,
        Inspection.Bounce=>LightInspection.Bounce,Inspection.Send=>LightInspection.Send,_=>LightInspection.Combined};
    internal static Inspection Current(DisplayMode surface,LightInspection light)=>surface switch {
        DisplayMode.Original=>Inspection.Original,DisplayMode.SurfaceNormals=>Inspection.Normal,
        DisplayMode.Metalness=>Inspection.Metal,DisplayMode.Roughness=>Inspection.Roughness,
        DisplayMode.Occlusion=>Inspection.Occlusion,DisplayMode.Mesh=>Inspection.Mesh,
        _=>light switch {
            >=LightInspection.Emission=>(Inspection)((int)Inspection.Emission+(light-LightInspection.Emission)),
            LightInspection.Direct=>Inspection.Direct,LightInspection.Bounce=>Inspection.Bounce,
            LightInspection.Send=>Inspection.Send,LightInspection.Height=>Inspection.Height,
            LightInspection.Shadows=>Inspection.Shadows,LightInspection.Reflections=>Inspection.Reflections,
            _=>Inspection.RGB}};
}

internal sealed record GraphicsDefaults
{
    public RenderSettings Rendering {get;init;}=new();
    // Only the explicit Save as Default command persists this session control.
    public int IndirectPercent {get;init;}=100;
    internal RenderSettings Effective=>Rendering with {IndirectPercent=IndirectPercent};
    public AirMode Air {get;init;}=AirMode.Shafts;
    public AirSource Source {get;init;}
    internal static GraphicsDefaults Capture(RenderSettings settings,ShadowDevice? gpu,GraphicsDefaults before)=>
        new(){IndirectPercent=settings.IndirectPercent,Rendering=settings with {Lab=new(),CompareRing=false,PreviewMinutes=null,SweepStart=null,Transition=null},
            Air=gpu?.Air??before.Air,Source=gpu?.AirScope??before.Source};

    internal void Apply(ShadowDevice? gpu)
    {
        RenderSettings.Current=Effective;
        if(gpu==null)return;
        gpu.Inspect=LightInspection.Combined;
        gpu.AirScope=Source;
        gpu.SetAir(Air);
        gpu.RepaintLighting();
    }
}

internal sealed record DeveloperSettings
{
    public int Version {get;init;}=1;
    public GraphicsDefaults Defaults {get;init;}=new();
    public Inspection[] Favorites {get;init;}={Inspection.RGB,Inspection.Normal,Inspection.Metal,Inspection.Roughness,Inspection.Occlusion};
    internal Inspection Next(Inspection current,bool gpu,bool menu=false,bool lab=false)
    {
        int index=Array.IndexOf(Favorites,current);
        for(int i=1;i<=Favorites.Length;i++)
        {
            var candidate=Favorites[(index+i)%Favorites.Length];
            if((lab || !candidate.StudyOnly()) && candidate.Available(gpu) && (!menu || candidate!=Inspection.Mesh))return candidate;
        }
        return Inspection.RGB;
    }

    static readonly JsonSerializerOptions format=new(){WriteIndented=true,
        Converters={new JsonStringEnumConverter(null,false)}};
    internal static DeveloperSettings Read(string path,DeveloperSettings fallback)
    {
        using var stream=File.Exists(path)?File.OpenRead(path):
            typeof(Scene).Assembly.GetManifestResourceStream("StardewPBR.GraphicsDefaults");
        if(stream==null)return fallback;
        var data=JsonSerializer.Deserialize<DeveloperSettings>(stream,format);
        if(data is not {Version:1,Defaults.Rendering:not null,Favorites:not null})
            throw new InvalidDataException("Unknown or incomplete developer settings.");
        return data with {Favorites=data.Favorites.Distinct().ToArray()};
    }
    // Read again at write time so starring a view never publishes a trial slider value.
    internal DeveloperSettings Save(string path,GraphicsDefaults? defaults=null,Inspection? toggle=null)
    {
        var latest=Read(path,this);
        if(toggle is { } view)
            latest=latest with {Favorites=latest.Favorites.Contains(view)?latest.Favorites.Where(v=>v!=view).ToArray():
                latest.Favorites.Append(view).ToArray()};
        if(defaults!=null)latest=latest with {Defaults=defaults};
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllText(temp,JsonSerializer.Serialize(latest,format)+"\n");
            File.Move(temp,path,true);
        }
        finally {if(File.Exists(temp))File.Delete(temp);}
        return latest;
    }
}
