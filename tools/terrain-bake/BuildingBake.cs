using System.IO.Compression;
using System.Numerics;
using StardewPBR;

internal static class BuildingBake
{
    internal static void Write(string path)
    {
        using var output=new MemoryStream();
        var keys=BuildingKey.All().ToArray();
        using(var file=new BinaryWriter(new GZipStream(output,CompressionLevel.SmallestSize,true)))
        {
            file.Write(Builder.BuildingVersion);
            file.Write(keys.Length);
            void Point(Vector3 p)
            {
                if(!float.IsFinite(p.LengthSquared()))throw new InvalidDataException("Non-finite point");
                file.Write(p.X);file.Write(p.Y);file.Write(p.Z);
            }
            foreach(var key in keys)
            {
                var faces=Builder.AuthorBuilding(key);
                if(faces.Length==0)throw new InvalidDataException(key.ToString());
                var points=faces.SelectMany(f=>new[]{f.A,f.B,f.C}).Distinct().ToArray();
                var ids=points.Select((v,i)=>(v,i)).ToDictionary(p=>p.v,p=>p.i);
                file.Write(key.Design.ToString());file.Write(key.Height);file.Write(key.Closed);
                file.Write(points.Length);
                foreach(var v in points)Point(v);
                file.Write(faces.Length);
                foreach(var f in faces)
                {
                    file.Write(ids[f.A]);file.Write(ids[f.B]);file.Write(ids[f.C]);
                    Point(f.Normal);file.Write(f.CastsShadow);
                }
            }
        }
        File.WriteAllBytes(path,output.ToArray());
        Console.WriteLine($"Baked {keys.Length} building frames and door states");
    }
}
