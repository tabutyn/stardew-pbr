using StardewPBR;
using static StardewPBR.Terrain;

// Compare the final indexed rock draws with their source models. An alpha
// stencil may omit whole pairs of triangles, never move a vertex. Report
// neighbouring borders separately since a drop can be intentional.
static class InstanceAudit
{
    readonly record struct Edge(int X,int Y,bool South);
    readonly record struct Sample(string Source,float A,float B);

    internal static void Check(string path,Terrain terrain,TerrainSpriteMap map,int width,bool contacts)
    {
        var ends=new Dictionary<Edge,Sample>();
        var starts=new Dictionary<Edge,Sample>();
        int parts=0,count=0;
        foreach(var instance in terrain.Instances)
        {
            var (asset,part,offset)=instance;
            if(!asset.Barrier)continue;
            parts++;
            int left=(int)offset.X,top=(int)(offset.Y-offset.Z);
            string name=$"{left/16},{top/16} {instance.Source?.Source.Layer} {asset.Key.Family}#{asset.Key.Id}";
            // A tunnel roof spans several stamps. Validate the exact piece
            // selected by the whole native run, including the side and stage.
            if(instance.Source is { } layer
                ? layer.Source.Id!=asset.Key.Id || layer.Source.Family!=asset.Key.Family &&
                    DoubleCourse.Infill(new(layer.Source.Family,layer.Source.Id))!=asset.Key
                : map.Tracks.Return(left/16,top/16)!=asset.Key)
                throw new InvalidDataException($"Rock has no matching native source at {name}");
            var model=part.Model;
            if(model.Vertices!=asset.Model.Vertices || model.Indices.Length!=part.Panels.Length*6 ||
                !float.IsFinite(offset.Z) || left!=offset.X || top!=offset.Y-offset.Z)
                throw new InvalidDataException($"Altered rock instance {name}");
            int last=-1;
            for(int j=0;j<part.Panels.Length;j++)
            {
                var panel=part.Panels[j];
                int u=(int)panel.A.X,v=(int)MathF.Round(panel.A.Y-panel.A.Z),k=v*16+u;
                if((uint)u>=16 || (uint)v>=16 || k<=last || panel!=asset.Panels[k] ||
                    !model.Indices.AsSpan(6*j,6).SequenceEqual(asset.Model.Indices.AsSpan(6*k,6)))
                    throw new InvalidDataException($"Changed triangle pair {name} at {u},{v}");
                last=k;
                count++;
                int x=left+u,y=top+v;
                float a=panel.A.Z+offset.Z,b=panel.B.Z+offset.Z,c=panel.C.Z+offset.Z,d=panel.D.Z+offset.Z;
                if(Math.Abs(terrain.Height(y*width+x)-(a+c)*.5f)>.001f)
                    throw new InvalidDataException($"Published height differs from {name} at {x},{y}");
                if(!contacts)continue;
                if(u==0)starts.Add(new(x,y,false),new(name,a,d));
                if(u==15)ends.Add(new(x+1,y,false),new(name,b,c));
                if(v==0)starts.Add(new(x,y,true),new(name,a,b));
                if(v==15)ends.Add(new(x,y+1,true),new(name,d,c));
            }
        }
        if(!contacts || parts==0)return;
        int matched=0,open=0;
        var gaps=new Dictionary<(string From,string To,bool South),(float Max,Edge At)>();
        foreach(var (edge,p) in ends)
        {
            if(!starts.TryGetValue(edge,out var q))continue;
            float gap=Math.Max(Math.Abs(p.A-q.A),Math.Abs(p.B-q.B));
            if(gap<.001f){matched++;continue;}
            open++;
            var key=(p.Source,q.Source,edge.South);
            if(gap>gaps.GetValueOrDefault(key).Max)gaps[key]=(gap,edge);
        }
        foreach(var (pair,g) in gaps)
            Console.Error.WriteLine($"{path} contact {pair.From} -> {pair.To} {(pair.South?"S":"E")} at {g.At.X},{g.At.Y} gap {g.Max}");
        Console.Error.WriteLine($"{path} rocks {parts} panels {count} matched {matched} open {open} pairs {gaps.Count}");
    }
}
