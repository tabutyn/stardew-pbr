using System.Runtime.CompilerServices;

namespace StardewPBR;

// Sources describe constraints. A layout name, sprite ID or diagnostic
// colour is never sufficient to identify the surface which won a pixel.
internal enum SurfaceInput : byte
{
    Datum, Course, Landing, Stone, Landmark, Crossing, Shore,
    // Keep attribution IDs stable in geometry fingerprints. 7 was the retired guide layer.
    Turf=8, Sprite, Opening, Closed
}

// Flights also distinguish the evidence for each proposed landing.
internal enum FlightSource : byte { None, Estimated, Fitted, Sprite }
internal readonly record struct FlightDecision(int Index,FlightSource Winner,string Kept,FlightSource Loser,string Rejected);

// Ascending priority for independent inputs. Each rule can refine its
// own proposal. Relative inputs (e.g. a walk on a course) read the support
// first. For complete patches the higher rule wins in either order.
internal enum SurfaceRule : byte
{
    Datum, Estimate, Course, Walk, Stone, Ridge, Return, Landmark, NativeWalk, Shore, Edge, Crossing,
    Flight, Structure, Lip, Tidal, Opening, Turf, Sprite, MountedBank, Bridge, Closed
}

internal sealed class WorldBuilder
{
    static SurfaceInput Input(SurfaceRule r)=>r switch
    {
        SurfaceRule.Datum=>SurfaceInput.Datum,
        SurfaceRule.Estimate or SurfaceRule.Course=>SurfaceInput.Course,
        SurfaceRule.Walk or SurfaceRule.NativeWalk or SurfaceRule.Flight=>SurfaceInput.Landing,
        SurfaceRule.Stone or SurfaceRule.Return or SurfaceRule.Lip=>SurfaceInput.Stone,
        SurfaceRule.Ridge or SurfaceRule.Landmark or SurfaceRule.Edge or SurfaceRule.Structure=>SurfaceInput.Landmark,
        SurfaceRule.Shore or SurfaceRule.Tidal or SurfaceRule.MountedBank=>SurfaceInput.Shore,
        SurfaceRule.Crossing or SurfaceRule.Bridge=>SurfaceInput.Crossing,
        SurfaceRule.Opening=>SurfaceInput.Opening,
        SurfaceRule.Turf=>SurfaceInput.Turf,
        SurfaceRule.Sprite=>SurfaceInput.Sprite,
        SurfaceRule.Closed=>SurfaceInput.Closed,
        _=>throw new ArgumentOutOfRangeException(nameof(r))
    };

    // The common case is a datum followed by one indexed sprite. Only
    // independent support layers allocate additional pages, released after
    // assembly. A page spans a short contiguous run of source samples.
    struct Value { internal short Level; internal byte Form; }
    // A run holds the analytic height of a projected cliff or a shelf.
    // A buried run may support a neighbour without ever becoming geometry.
    readonly record struct Run(int First,int Last,short Level,byte Form)
    {
        internal Value At(int y)=>new(){Level=(short)(Level+(Form==0?0:Last-y)),Form=Form};
    }
    List<Run>?[]? runs;

    internal void Estimate(int x,int first,int last,int level,byte form)
    {
        if(first>last)return;
        if(rule!=SurfaceRule.Course || width<=0 || (uint)x>=width || first<0 ||
            last>(field.Length-1-x)/width || form>5 && form!=9)
            throw new InvalidOperationException("Invalid support interval.");
        runs??=new List<Run>[width];
        (runs[x]??=new()).Add(new(first,last,(short)level,form));
    }

    Value Sample(int i)
    {
        if(runs!=null && selected[i]==SurfaceRule.Datum && runs[i%width] is { } column)
        {
            int row=i/width;
            for(int n=column.Count-1;n>=0;n--)
            {
                var span=column[n];
                if(row>=span.First && row<=span.Last)return span.At(row);
            }
        }
        return Read(i);
    }
    readonly record struct Patch(Terrain.BankCell Cell,string Input,FlightSource Flight);
    sealed class Plane
    {
        readonly Value[]?[] pages;
        internal readonly Dictionary<int,Patch> Details=new();
        internal Plane(int size)=>pages=new Value[(size+255)>>8][];
        internal ref Value At(int i)=>ref (pages[i>>8]??=new Value[256])[i&255];
    }

    readonly SurfaceRule[] selected;
    readonly Value[] field;
    readonly Dictionary<int,Patch> patches=new();
    Plane?[]? planes;
    readonly Action<FlightDecision>? report;
    SurfaceRule rule;
    internal SurfaceRule Rule
    {
        set
        {
            if(Published || value>=SurfaceRule.Closed)throw new InvalidOperationException("Cannot reopen published terrain.");
            rule=value;
        }
    }
    SurfaceInput Stage=>Input(rule);
    internal readonly LevelGrid Levels;
    internal readonly FormGrid Forms;

    internal WorldBuilder(int count,Action<FlightDecision>? report=null)
    {
        selected=new SurfaceRule[count];
        field=new Value[count];
        Levels=new(this);
        Forms=new(this);
        this.report=report;
    }

    internal sealed class LevelGrid
    {
        readonly WorldBuilder world;
        internal LevelGrid(WorldBuilder world)=>this.world=world;
        internal int Length=>world.field.Length;
        internal short this[int i]
        {
            get=>world.Published?world.field[i].Level:world.Sample(i).Level;
            set {if(world.Accept(i))world.Edit(i).Level=value;}
        }
    }
    internal sealed class FormGrid
    {
        readonly WorldBuilder world;
        internal FormGrid(WorldBuilder world)=>this.world=world;
        internal int Length=>world.field.Length;
        internal byte this[int i]
        {
            get=>world.Published?world.field[i].Form:world.Sample(i).Form;
            set
            {
                if(!world.Accept(i))return;
                ref var cell=ref world.Edit(i);
                if(HasGeometry(cell.Form))world.Details(i).Remove(i);
                cell.Form=value;
            }
        }
    }

    static bool Primary(SurfaceRule source)=>source is SurfaceRule.Datum or SurfaceRule.Estimate or SurfaceRule.Sprite or SurfaceRule.MountedBank;
    ref Value Read(int i)
    {
        if(planes==null || Primary(selected[i]))return ref field[i];
        return ref planes[(int)selected[i]]!.At(i);
    }
    Dictionary<int,Patch> Details(int i)=>planes==null || Primary(selected[i])?
        patches:planes[(int)selected[i]]!.Details;

    // A relative update (for instance a landing which reads a course
    // height) starts with a snapshot. Absolute patches supply all fields.
    ref Value Edit(int i,bool inherit=true)
    {
        var was=selected[i];
        if(was==rule)return ref Read(i);
        if(!Primary(rule))
        {
            planes??=new Plane[(int)SurfaceRule.Closed];
            planes[(int)rule]??=new Plane(field.Length);
        }
        if(inherit)
        {
            Value value=Sample(i);
            Patch prior=HasGeometry(value.Form)?Details(i)[i]:default;
            selected[i]=rule;
            Read(i)=value;
            if(HasGeometry(value.Form))Details(i)[i]=prior;
        }
        else selected[i]=rule;
        return ref Read(i);
    }

    int[]? nativeEnd;
    int width;
    bool[]? covered,interior;
    internal void ProtectColumns(int[] owned,int stride,bool[]? tiles=null,bool[]? inside=null)
    {
        if(Published || stride<=0 || owned.Length!=(stride+15)/16)
            throw new InvalidOperationException("Invalid terrain plan.");
        nativeEnd=owned;
        width=stride;
        covered=tiles;
        interior=inside;
    }
    internal bool NativeAt(int x,int y)=>nativeEnd!=null && y<nativeEnd[x/16];

    int TileAt(int i)=>(i/width/16)*((width+15)/16)+i%width/16;
    internal bool Protected(int i)=>rule<selected[i] ||
        (rule is SurfaceRule.Crossing or SurfaceRule.Edge && covered?[TileAt(i)]==true) ||
        (rule is SurfaceRule.Landmark or SurfaceRule.Stone or SurfaceRule.Ridge or SurfaceRule.Return &&
            interior?[TileAt(i)]==true) ||
        (nativeEnd!=null && Stage is SurfaceInput.Course or SurfaceInput.Landing or SurfaceInput.Landmark or SurfaceInput.Stone &&
        NativeAt(i%width,i/width));

    internal Action<int,SurfaceInput,SurfaceInput,bool>? Trace;
    internal Action<int,SurfaceRule>? Commit;
    bool Accept(int i)
    {
        if(Published)throw new InvalidOperationException("Published terrain is read only.");
        bool accept=!Protected(i);
        if(Trace!=null && (Source(i)!=Stage || !accept))Trace(i,Source(i),Stage,accept);
        return accept;
    }

    // Vertical placement of a wet tile is independent of its profile.
    // The shape stays local to the bank. Shore() adds the same offset to
    // its corners while Level() needs the translated whole-pixel datum.
    internal void MountBed(int i,short offset)
    {
        if(rule!=SurfaceRule.Sprite || selected[i]>=SurfaceRule.MountedBank)
            throw new InvalidOperationException("Expected one placement per water sample.");
        if(Input(selected[i])!=SurfaceInput.Shore)
        {
            Levels[i]+=offset;
            return;
        }
        var value=Read(i);
        if(HasGeometry(value.Form))patches[i]=Details(i)[i];
        value.Level+=offset;
        field[i]=value;
        selected[i]=SurfaceRule.MountedBank;
    }
    internal bool Mounted(int i)=>selected[i]==SurfaceRule.MountedBank;

    internal void Clear(int i)
    {
        if(!Accept(i))return;
        Edit(i).Form=0;
        Details(i).Remove(i);
    }

    internal bool Place(int i,Terrain.BankCell cell,byte form,string input,FlightSource flight=FlightSource.None)
    {
        if(Published)throw new InvalidOperationException("Published terrain is read only.");
        if(rule==SurfaceRule.Sprite)flight=FlightSource.Sprite;
        if(flight!=FlightSource.None)
        {
            Patch prior=HasGeometry(Forms[i])?Details(i)[i]:default;
            var previous=selected[i]==SurfaceRule.Sprite?FlightSource.Sprite:prior.Flight;
            if(previous!=FlightSource.None && previous!=flight)
            {
                bool keep=previous>flight;
                if(report!=null)
                {
                    string name=prior.Input??Source(i).ToString();
                    report(keep?new(i,previous,name,flight,input):new(i,flight,input,previous,name));
                }
                if(keep)return false;
            }
        }
        if(!Accept(i))return false;
        ref var value=ref Edit(i,false);
        if(HasGeometry(value.Form) && !HasGeometry(form))Details(i).Remove(i);
        value.Form=form;
        value.Level=(short)MathF.Floor(cell.Center);
        if(HasGeometry(form))Details(i)[i]=new(cell,input,flight);
        return true;
    }

    static bool HasGeometry(byte form)=>form is 6 or 8 or 10 or 12 or 14 or 15 or 16 or 17;
    internal Terrain.BankCell Cell(int i)=>Details(i)[i].Cell;
    internal SurfaceInput Source(int i)=>Input(selected[i]);
    internal string Contributor(int i)=>HasGeometry(Forms[i])?Details(i)[i].Input:Source(i).ToString();
    internal bool Published=>rule==SurfaceRule.Closed;
    internal void Publish()
    {
        if(Published)throw new InvalidOperationException("Already published.");
        if(runs!=null)
        {
            // Regions without an indexed top or a more specific support
            // are the only places where the estimated course is exposed.
            for(int x=0;x<width;x++)
            {
                if(runs[x] is not { } column)continue;
                for(int n=column.Count-1;n>=0;n--)
                {
                    var span=column[n];
                    for(int y=span.First;y<=span.Last;y++)
                    {
                        int i=y*width+x;
                        if(selected[i]!=SurfaceRule.Datum)continue;
                        field[i]=span.At(y);
                        selected[i]=SurfaceRule.Estimate;
                    }
                }
            }
            runs=null;
        }
        // Only the selected channel may enter the frame. No source can
        // write into a different channel's corner or level buffer.
        if(planes!=null || Commit!=null)
        {
            for(int i=0;i<field.Length;i++)
            {
                if(!Primary(selected[i]))
                {
                    field[i]=Read(i);
                    if(HasGeometry(field[i].Form))patches[i]=Details(i)[i];
                }
                Commit?.Invoke(i,selected[i]);
            }
            planes=null;
        }
        Commit=null;
        nativeEnd=null;covered=interior=null;
        Trace=null;
        rule=SurfaceRule.Closed;
    }
}

internal sealed partial class Terrain
{
    WorldBuilder world;
    internal bool Published=>world.Published;
    internal SurfaceInput SourceAt(int i)=>world.Source(i);
    internal string ContributorAt(int i)=>world.Contributor(i);
    internal bool MountedBank(int i)=>world.Mounted(i);

    // Shape classification and all four Z constraints enter together.
    // The A-C diagonal is the one used by the orbit triangles.
    void Constrain(int i,BankCell cell,bool wall,bool outlet=false,[CallerMemberName]string input="")
    {
        SetPatch(i,cell,outlet?(byte)17:wall?(byte)16:(byte)15,input);
    }

    void SetBank(int i,BankCell cell,[CallerMemberName]string input="")=>SetPatch(i,cell,14,input);

    void SetStrip(int i,float a,float b,byte form,[CallerMemberName]string input="",FlightSource flight=FlightSource.None)=>
        SetPatch(i,new BankCell(a,a,b,b),form,input,flight);

    void SetPatch(int i,BankCell cell,byte form,string input,FlightSource flight=FlightSource.None)
    {
        if(world.Place(i,cell,form,input,flight))ForgetEdges(i);
    }

    void ClearSurfaceDetail(int i)
    {
        if(world.Protected(i))return;
        ForgetEdges(i);
        world.Clear(i);
    }

    void ForgetEdges(int i)
    {
        // Do not let a superseded ledge reappear in the grass pass.
        rockCaps.Remove(i);
        crossSlope.Remove(i);
    }

    void SurveyLevel(int x,int y,int height,[CallerMemberName]string input="")=>
        SetPatch(y*w+x,new(height,height,height,height),0,input);

    void SurveyCell(int x,int y,BankCell cell,bool wall,[CallerMemberName]string input="")=>
        PlaceSurface(y*w+x,cell,wall,input);

    void SetRockCourseCell(int i,BankCell cell,[CallerMemberName]string input="")=>
        PlaceSurface(i,cell,true,input);

    void PlaceSurface(int i,BankCell cell,bool wall,string input)
    {
        if(cell.A==cell.B && cell.A==cell.C && cell.A==cell.D && cell.A==MathF.Floor(cell.A))
        {
            SetPatch(i,cell,0,input);
        }
        else Constrain(i,cell,wall,input:input);
    }
}
