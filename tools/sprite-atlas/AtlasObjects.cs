using System.Text.Json;

namespace StardewPBR;

// Run in a private inspection build after the static world has published.
// The recorder only reads a Scene. No screenshot, location heuristics,
// external references or extra game camera are required.
internal static class AtlasObjects
{
    internal static void Export(string directory,Scene scene,string loc,string season)
    {
        var frame=scene.Frame;
        var area=frame.Area;
        var models=new Dictionary<IndexedModel,int>(ReferenceEqualityComparer.Instance);
        Directory.CreateDirectory(Path.Combine(directory,"data"));
        int Store(IndexedModel model)
        {
            if(models.TryGetValue(model,out int n))return n;
            n=models.Count+1;
            models.Add(model,n);
            using var writer=new BinaryWriter(File.Create(Path.Combine(directory,"data",n+".bin")));
            writer.Write(model.Vertices.Length);
            foreach(var v in model.Vertices){writer.Write(v.X);writer.Write(v.Y);writer.Write(v.Z);}
            foreach(int index in model.Indices)writer.Write(index);
            return n;
        }

        static byte[] Ink(int width,int height,Func<int,int,uint> sample)
        {
            var rgba=new byte[width*height*4];
            for(int y=0,i=0;y<height;y++)
            for(int x=0;x<width;x++)
            {
                uint p=sample(x,y);
                rgba[i++]=(byte)p;rgba[i++]=(byte)(p>>8);rgba[i++]=(byte)(p>>16);rgba[i++]=(byte)(p>>24);
            }
            return rgba;
        }

        var set=new List<object>();
        var sources=new List<object>();
        foreach(var instance in scene.World.Landscape.Value)
        {
            int owner=instance.Owner;
            if(!frame.World.Objects.TryGetValue(owner,out var body))continue;
            var proxy=scene.Proxies[owner];
            var meta=NoteSurface.Static(scene,owner,proxy.Form.ToString());
            var art=Ink(meta.Width,meta.Height,(u,v)=>{
                int x=meta.X-area.X+u,y=meta.Y-area.Y+v;
                if((uint)x>=frame.Width || (uint)y>=frame.Height)return 0;
                int i=y*frame.Width+x;
                if(frame.Owner[i]!=owner)return 0;
                return 0xff000000u|frame.Rgb[i*3]|(uint)frame.Rgb[i*3+1]<<8|(uint)frame.Rgb[i*3+2]<<16;
            });
            var source=body.Paint;
            int left=source.Left,top=source.Y-source.Height;
            sources.Add(new {id=owner,body.Key,body.TileX,body.TileY,body.Source,body.Parts,
                w=source.Width,h=source.Height,x=left+area.X,y=top+area.Y,
                art=Ink(source.Width,source.Height,(x,y)=>source.Pixel(left+x,top+y))});

            int caster=Store(instance.Model),shape=caster;
            // Orbit also draws transparent faces omitted by the shadow pass.
            if(proxy.Mesh is { } mesh && mesh.WorldFaces.Any(f=>!f.CastsShadow))
            {
                var all=new MeshBuilder();
                foreach(var face in mesh.WorldFaces)all.Face(face.A,face.B,face.C);
                shape=Store(all.Finish());
            }
            var t=instance.Offset;
            set.Add(new {source="Structure",owner,meta,art,shape,caster,offset=new[]{t.X,t.Y,t.Z},
                root=new[]{meta.X+meta.Width/2,meta.Y+meta.Height}});
        }
        void Save(string name,object payload)
        {
            using var output=File.Create(Path.Combine(directory,name+".json"));
            JsonSerializer.Serialize(output,payload);
        }
        Save("sourceAssets",sources);
        Save("scene0",new {loc,season,set});
    }
}
