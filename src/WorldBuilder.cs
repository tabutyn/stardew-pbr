using System.Runtime.CompilerServices;

namespace StardewPBR;

// Sources describe constraints. A layout name, sprite ID or diagnostic
// colour is never sufficient to identify the surface which won a pixel.
internal enum SurfaceInput : byte
{
    Datum, Course, Landing, Stone, Landmark, Crossing, Shore, Editor, Turf, Sprite, Opening, Closed
}

// The projected field is shared by play, picking, orbit and shadows.
// Keep one corner record per pixel, even when a later contributor changes
// a rock into a floor. Raster and datum writes record the actual source.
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
    internal readonly Grid<short> Levels;
    internal readonly Grid<byte> Forms;
    readonly Dictionary<int,Patch> patches;
    readonly record struct Patch(Terrain.BankCell Cell,string Input);

    internal WorldBuilder(int count)
    {
        origins=new SurfaceInput[count];
        Levels=new(this,new short[count]);
        Forms=new(this,new byte[count]);
        patches=new();
    }

    internal WorldBuilder(WorldBuilder previous)
    {
        origins=(SurfaceInput[])previous.origins.Clone();
        Levels=new(this,(short[])previous.Levels.Values.Clone());
        Forms=new(this,(byte[])previous.Forms.Values.Clone());
        patches=new(previous.patches);
        Stage=SurfaceInput.Editor;
    }

    internal sealed class Grid<T>
    {
        readonly WorldBuilder world;
        internal readonly T[] Values;
        internal Grid(WorldBuilder world,T[] values)=>(this.world,Values)=(world,values);
        internal int Length=>Values.Length;
        internal T this[int i]
        {
            get=>Values[i];
            set
            {
                world.Touch(i);
                Values[i]=value;
            }
        }
    }

    void Touch(int i)
    {
        if(Stage==SurfaceInput.Closed)throw new InvalidOperationException("Published terrain is read only.");
        origins[i]=Stage;
    }

    internal void Clear(int i)
    {
        Touch(i);
        patches.Remove(i);
    }

    internal void Place(int i,Terrain.BankCell cell,byte form,string input)
    {
        Touch(i);
        Forms.Values[i]=form;
        Levels.Values[i]=(short)MathF.Floor(cell.Center);
        patches[i]=new(cell,input);
    }

    internal Terrain.BankCell Cell(int i)=>patches[i].Cell;
    internal SurfaceInput Source(int i)=>origins[i];
    internal string Contributor(int i)=>Forms[i] is 15 or 16 or 17?patches[i].Input:origins[i].ToString();
    internal bool Published=>stage==SurfaceInput.Closed;
    internal void Publish()=>Stage=SurfaceInput.Closed;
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
        ClearSurfaceDetail(i);
        world.Place(i,cell,outlet?(byte)17:wall?(byte)16:(byte)15,input);
    }

    void ClearSurfaceDetail(int i)
    {
        // Do not let a superseded ledge reappear in the grass pass.
        rockCaps.Remove(i);
        returnDetail.Remove(i);
        crossSlope.Remove(i);
        world.Clear(i);
        traced.Remove(i);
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
        internal void Incline(int i,float a,float b)
        {
            land.ClearSurfaceDetail(i);
            land.SetIncline(i,a,b);
        }
        internal void Wall(int i,BankCell corners)=>land.SetRockCourseCell(i,corners,name);
        internal void Wall(int i,RockSection left,RockSection right,int row,float datum=0)
        {
            var cell=RockSection.Join(left,right,row);
            Wall(i,new BankCell(cell.A+datum,cell.B+datum,cell.C+datum,cell.D+datum));
        }
    }

    void SurveyLevel(int x,int y,int height)
    {
        int i=y*w+x;
        ClearSurfaceDetail(i);
        elevation[i]=(short)height;
        face[i]=0;
    }

    void SurveyCell(int x,int y,BankCell cell,bool wall,[CallerMemberName]string input="")=>
        PlaceSurface(y*w+x,cell,wall,input);

    void SetRockCourseCell(int i,BankCell cell,[CallerMemberName]string input="")=>
        PlaceSurface(i,cell,true,input);

    void PlaceSurface(int i,BankCell cell,bool wall,string input)
    {
        if(cell.A==cell.B && cell.A==cell.C && cell.A==cell.D && cell.A==MathF.Floor(cell.A))
        {
            ClearSurfaceDetail(i);
            face[i]=0;
            elevation[i]=(short)cell.A;
        }
        else Constrain(i,cell,wall,input:input);
    }
}
