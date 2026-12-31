using System.IO.Compression;
using System.Numerics;

namespace StardewPBR;

// Assets are in local architecture units. The native footprint and projected
// size are applied by the existing placement path. Neither occlusion nor
// location enters the key. A closed animal door changes the solid.
internal readonly record struct BuildingKey(Design Design,int Height,bool Closed)
{
    internal static BuildingKey For(Design design,int height,bool closed)=>new(design,
        design is Design.Barn or Design.LargeBarn or Design.DeluxeBarn?height:0,
        closed && Builder.AnimalDoor(design).Width>0);

    internal static IEnumerable<BuildingKey> All()
    {
        foreach(var design in Enum.GetValues<Design>().Where(BuildingModels.Supports))
        {
            bool barn=For(design,1,false).Height!=0;
            for(int h=barn?96:0;h<=(barn?144:0);h+=16)
            {
                yield return new(design,h,false);
                if(Builder.AnimalDoor(design).Width>0)yield return new(design,h,true);
            }
        }
    }
}

internal sealed partial class Builder
{
    internal const int BuildingVersion=1;
    static readonly Lazy<Dictionary<BuildingKey,Facet[]>> buildingAssets=new(ReadBuildings);

    // Authoring path for the offline baker and the parity test. Normal
    // stores the outward reference until placement calculates the final
    // normal in scaled coordinates.
    internal static Facet[] AuthorBuilding(BuildingKey key)
    {
        var b=new Builder();
        b.Architecture(key.Design,key.Height,key.Closed);
        return b.faces.Select((f,i)=>new Facet(f.A,f.B,f.C,f.Out,
            b.transparentFaces?.Contains(i)!=true)).ToArray();
    }

    static Dictionary<BuildingKey,Facet[]> ReadBuildings()
    {
        using var stream=typeof(Builder).Assembly.GetManifestResourceStream("StardewPBR.BuildingModels")
            ??throw new InvalidDataException("Missing building model archive.");
        using var reader=new BinaryReader(new GZipStream(stream,CompressionMode.Decompress));
        if(reader.ReadInt32()!=BuildingVersion)throw new InvalidDataException("Unsupported building models.");
        var data=new Dictionary<BuildingKey,Facet[]>();
        Vector3 Point()=>new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
        int count=reader.ReadInt32();
        for(int i=0;i<count;i++)
        {
            var key=new BuildingKey(Enum.Parse<Design>(reader.ReadString()),reader.ReadInt32(),reader.ReadBoolean());
            var vertices=new Vector3[reader.ReadInt32()];
            for(int j=0;j<vertices.Length;j++)vertices[j]=Point();
            Vector3 At()=>vertices[reader.ReadInt32()];
            var faces=new Facet[reader.ReadInt32()];
            for(int j=0;j<faces.Length;j++)faces[j]=new(At(),At(),At(),Point(),reader.ReadBoolean());
            data.Add(key,faces);
        }
        return data;
    }

    internal static ReadOnlySpan<Facet> BuildingAsset(BuildingKey key)=>buildingAssets.Value.GetValueOrDefault(key);

    void PlaceBuilding(Design shape,int height,bool closed)
    {
        var model=BuildingAsset(BuildingKey.For(shape,height,closed));
        // Custom content can supply a barn with a different frame height.
        if(model.IsEmpty){Architecture(shape,height,closed);return;}
        foreach(var f in model)
        {
            if(!f.CastsShadow)(transparentFaces??=new()).Add(faces.Count);
            Tri(f.A,f.B,f.C,f.Normal);
        }
    }
}
