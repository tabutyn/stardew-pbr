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

// The projected field is shared by play, picking, orbit and shadows.
// Keep one corner record per pixel, even when a later contributor changes
// a rock into a floor. Raster and datum writes record the actual source.
internal enum FlightSource : byte { None, Estimated, Fitted, Sprite }
internal readonly record struct FlightDecision(int Index,FlightSource Winner,string Kept,FlightSource Loser,string Rejected);

internal sealed class WorldBuilder
{
    SurfaceInput stage;
    internal SurfaceInput Stage
    {
        get=>stage;
        set
        {
            if(Published)throw new InvalidOperationException("Cannot reopen published terrain.");
            stage=value;
        }
    }
    readonly SurfaceInput[] origins;
    readonly short[] levels;
    readonly byte[] forms;
    internal readonly Grid<short> Levels;
    internal readonly Grid<byte> Forms;
    readonly Dictionary<int,Patch> patches;
    readonly record struct Patch(Terrain.BankCell Cell,string Input,FlightSource Flight);
    readonly Action<FlightDecision>? report;

    internal WorldBuilder(int count,Action<FlightDecision>? report=null)
    {
        this.report=report;
        origins=new SurfaceInput[count];
        Levels=new(this,levels=new short[count]);
        Forms=new(this,forms=new byte[count]);
        patches=new();
    }

    internal sealed class Grid<T>
    {
        readonly WorldBuilder world;
        readonly T[] values;
        internal Grid(WorldBuilder world,T[] values)=>(this.world,this.values)=(world,values);
        internal int Length=>values.Length;
        internal T this[int i]
        {
            get=>values[i];
            set
            {
                if(!world.Accept(i))return;
                world.origins[i]=world.Stage;
                // Direct assignments are simple (non-fractional) forms.
                // A row or panel is always installed atomically by Place.
                if(ReferenceEquals(this,world.Forms) && HasGeometry(world.Forms[i]))
                    world.patches.Remove(i);
                values[i]=value;
            }
        }
    }

    bool[]? native;
    int width;
    internal void ProtectColumns(bool[] owned,int stride)=>(native,width)=(owned,stride);
    internal bool NativeColumn(int x)=>native?[x/16]==true;

    // Ground, faces and landings may be proposed in any order. An indexed
    // surface owns the dry column. Openings, water and decks have separate
    // support, so they never enter this competition.
    internal bool Protected(int i)=>(Stage is SurfaceInput.Course or SurfaceInput.Landing or
        SurfaceInput.Landmark or SurfaceInput.Stone) &&
        (origins[i]==SurfaceInput.Sprite || native!=null && NativeColumn(i%width));

    internal Action<int,SurfaceInput,SurfaceInput,bool>? Trace;
    bool Accept(int i)
    {
        if(Published)throw new InvalidOperationException("Published terrain is read only.");
        bool accept=!Protected(i);
        if(Trace!=null && (origins[i]!=Stage || !accept))Trace(i,origins[i],Stage,accept);
        return accept;
    }

    internal void Clear(int i)
    {
        if(!Accept(i))return;
        origins[i]=Stage;
        patches.Remove(i);
    }

    // Overlapping stair proposals also rank their source within a stage.
    // A sprite may supply a flat landing with no fractional patch.
    internal bool Place(int i,Terrain.BankCell cell,byte form,string input,FlightSource flight=FlightSource.None)
    {
        if(Published)throw new InvalidOperationException("Published terrain is read only.");
        if(Stage==SurfaceInput.Sprite)flight=FlightSource.Sprite;
        if(flight!=FlightSource.None)
        {
            Patch prior=HasGeometry(Forms[i])?patches[i]:default;
            var previous=origins[i]==SurfaceInput.Sprite?FlightSource.Sprite:prior.Flight;
            if(previous!=FlightSource.None && previous!=flight)
            {
                bool keep=previous>flight;
                if(report!=null)
                {
                    string name=prior.Input??origins[i].ToString();
                    report(keep?new(i,previous,name,flight,input):new(i,flight,input,previous,name));
                }
                if(keep)return false;
            }
        }
        if(!Accept(i))return false;
        origins[i]=Stage;
        if(HasGeometry(Forms[i]) && !HasGeometry(form))patches.Remove(i);
        forms[i]=form;
        levels[i]=(short)MathF.Floor(cell.Center);
        if(HasGeometry(form))patches[i]=new(cell,input,flight);
        return true;
    }

    static bool HasGeometry(byte form)=>form is 6 or 8 or 10 or 12 or 14 or 15 or 16 or 17;
    internal Terrain.BankCell Cell(int i)=>patches[i].Cell;
    internal SurfaceInput Source(int i)=>origins[i];
    internal string Contributor(int i)=>HasGeometry(Forms[i])?patches[i].Input:origins[i].ToString();
    internal bool Published=>stage==SurfaceInput.Closed;
    internal void Publish()
    {
        native=null;
        Trace=null;
        Stage=SurfaceInput.Closed;
    }
}

internal sealed partial class Terrain
{
    WorldBuilder world;
    internal bool Published=>world.Published;
    internal SurfaceInput SourceAt(int i)=>world.Source(i);
    internal string ContributorAt(int i)=>world.Contributor(i);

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

    // A map survey can specify contacts and boundaries. It has no access
    // to the output grids, material normals or shadow representation.
    internal readonly struct SurveyWriter
    {
        readonly Terrain land;
        readonly string name;
        internal SurveyWriter(Terrain land,string name)=>(this.land,this.name)=(land,name);
        internal TileInfo Tile(int x,int y)=>land.Tile(x,y);
        internal bool Any(Func<TileInfo,bool> match)=>land.tiles.Any(match);
        internal void Level(int x,int y,int z)=>land.SurveyLevel(x,y,z);
        internal void Grade(int x,int y,BankCell cell)=>land.SurveyCell(x,y,cell,false,name);
        internal void Incline(int i,float a,float b)=>land.SetStrip(i,a,b,6,name);
        internal void Wall(int i,BankCell corners)=>land.SetRockCourseCell(i,corners,name);
        internal void Wall(int i,RockSection left,RockSection right,int row,float datum=0)
        {
            var cell=RockSection.Join(left,right,row);
            Wall(i,new BankCell(cell.A+datum,cell.B+datum,cell.C+datum,cell.D+datum));
        }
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
