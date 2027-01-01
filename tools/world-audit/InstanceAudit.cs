using System.Numerics;
using StardewPBR;
using static StardewPBR.Terrain;

// Compare the final indexed rock draws with their source models. An alpha
// stencil may omit whole pairs of triangles, never move a vertex. Report
// neighbouring borders separately since a drop can be intentional.
static class InstanceAudit
{
    readonly record struct Edge(int X,int Y,bool South);
    readonly record struct Sample(string Source,float A,float B);

    // The painted rail bed can be visible even when a corner of an
    // overhead stone clips the train. Project each actual triangle onto
    // the cross section of the paired rows and check the clear rectangle.
    static bool InsideBore(Vector3 a,Vector3 b,Vector3 c)
    {
        const float pad=.001f,h=RailStationArt.PierHeight;
        if(Math.Min(a.Y,Math.Min(b.Y,c.Y))>=32-pad || Math.Max(a.Y,Math.Max(b.Y,c.Y))<=pad ||
            Math.Min(a.Z,Math.Min(b.Z,c.Z))>=h-pad || Math.Max(a.Z,Math.Max(b.Z,c.Z))<=pad)return false;
        bool Outside(Vector3 edge)
        {
            float y=edge.Z,z=-edge.Y;
            float Dot(Vector3 v)=>y*(v.Y-16)+z*(v.Z-h*.5f);
            float limit=Math.Abs(y)*(16-pad)+Math.Abs(z)*(h*.5f-pad);
            if(limit==0)return false;
            return Math.Min(Dot(a),Math.Min(Dot(b),Dot(c)))>=limit ||
                Math.Max(Dot(a),Math.Max(Dot(b),Dot(c)))<=-limit;
        }
        return !Outside(a-b) && !Outside(b-c) && !Outside(c-a);
    }

    internal static void Check(string path,Terrain terrain,TerrainSpriteMap map,int width,bool contacts)
    {
        var ends=new Dictionary<Edge,Sample>();
        var starts=new Dictionary<Edge,Sample>();
        int parts=0,count=0;
        int expected=0,drawn=0,wallCount=0,wallDraws=0,original=0;
        var reasons=new Dictionary<string,int>();
        foreach(var p in terrain.PublishedRocks())
        {
            expected++;
            var native=map.Asset(p.Layer.Source);
            if(native is {Role:TerrainRole.Wall,Kind:ReliefKind.Face})
            {
                wallCount++;
                if(p.Draw is { } draw)
                {
                    wallDraws++;
                    if(draw.Asset==native)original++;
                    if(draw.Asset.Maximum<=draw.Asset.Minimum)
                        throw new InvalidDataException($"Flat wall at {p.X},{p.Y} #{native.Key.Id}");
                }
            }
            if(p.Draw!=null){drawn++;continue;}
            var why=p.Exclusion??"unexplained";
            reasons[why]=reasons.GetValueOrDefault(why)+1;
            if(p.Exclusion==null)
                Console.Error.WriteLine($"{path} missing {p.X},{p.Y} {p.Layer.Source.Layer} #{p.Layer.Source.Id} {terrain.ContributorAt(p.Y*16*width+p.X*16)}");
        }
        if(contacts && wallCount>0)
            Console.Error.WriteLine($"{path} walls {wallDraws}/{wallCount} original {original} variants {wallDraws-original}");
        if(contacts && expected>0)Console.Error.WriteLine($"{path} structural {drawn}/{expected} "+
            string.Join(", ",reasons.Select(r=>$"{r.Key}={r.Value}")));
        if(reasons.ContainsKey("unexplained"))throw new InvalidDataException("Unexplained missing structural mesh");
        // Record the independent physical floor drawn over a wall. Only
        // a published, opaque triangle pair in front can win that pixel.
        var floors=new Dictionary<int,float>();
        foreach(var instance in terrain.Instances)
        {
            if(instance.Asset.Barrier || instance.Source is not {Source.Layer:"Buildings"} floor)continue;
            int x=(int)instance.Offset.X,y=(int)(instance.Offset.Y-instance.Offset.Z);
            if(terrain.Landscape?.Layers(x/16,y/16) is not { } layers)continue;
            foreach(var face in instance.Part.Panels)
            {
                // Adjacent coplanar pixels share a quad. Interpolate
                // the emitted triangles, including pixels inside the quad.
                int l=face.Pixel%16,t=face.Pixel/16,r=(int)face.C.X,b=(int)MathF.Round(face.C.Y-face.C.Z);
                for(int v=t;v<b;v++)
                for(int u=l;u<r;u++)
                {
                    int k=v*16+u;
                    if(!layers.Covered(k) || layers.At(k).Layer!=floor || !floor.Solid(k))continue;
                    float a=(u-l+.5f)/(r-l),d=(v-t+.5f)/(b-t);
                    float z=face.A.Z*(1-Math.Max(a,d))+face.C.Z*Math.Min(a,d)+
                        face.B.Z*Math.Max(a-d,0)+face.D.Z*Math.Max(d-a,0);
                    floors[(y+v)*width+x+u]=instance.Offset.Z+z;
                }
            }
        }
        foreach(var instance in terrain.Instances)
        {
            var (asset,part,offset)=instance;
            if(!asset.Barrier)continue;
            parts++;
            int left=(int)offset.X,top=(int)(offset.Y-offset.Z);
            string name=$"{left/16},{top/16} {instance.Source?.Source.Layer} {asset.Key.Family}#{asset.Key.Id}";
            // A tunnel roof spans several stamps. Validate the exact piece
            // selected by the whole native run, including the side and stage.
            bool valid;
            if(instance.Source is { } layer)
            {
                var key=map.Asset(layer.Source).Key;
                var seat=terrain.Landscape?.At(left/16,top/16);
                valid=key==asset.Key ||
                    seat is { } p && p.Asset==asset &&
                    (p.Infill!=0 && asset.Role==TerrainRole.Wall && asset.Top-asset.Bottom==16 ||
                    p.Connected && asset.Key.Family==SpriteTile.TallRim && asset.Maximum==2*SpriteTile.Rise &&
                    asset.Boundary is {Rear:false,North:>=0,South:>=0}) &&
                    map.Asset(layer.Source) is {Front:true,Role:TerrainRole.Wall} &&
                    !map.Assigned(layer.Source) && map.TerrainStack(left/16,top/16,terrain.Landscape!.Source(left/16,top/16)?.Source)
                        .Skip(1).Any(s=>s.Source==layer.Source) || DoubleCourse.Infill(key)==asset.Key ||
                    DiagonalCourse.Model(asset.Key) && DiagonalCourse.Original(asset.Key)==key ||
                    map.Tracks.Return(left/16,top/16)==asset.Key ||
                    CliffSpan.ThroughKey(key)==asset.Key ||
                    asset.Key.Family==CliffSpan.Shoulder && seat?.Asset==asset &&
                    key==new SpriteKey("outdoorsTileSheet",asset.Key.Id) &&
                    map.Asset(layer.Source).StartsCourse && !map.Assigned(layer.Source) ||
                    asset.Key==CliffSpan.BaseKey(key) && seat?.Asset==asset &&
                    map.Asset(layer.Source).EndsCourse && !map.Assigned(layer.Source) ||
                    asset.Key.Family==SpriteTile.Sweep && CliffBoundary.CanSweep(key) &&
                    asset.Key==SpriteTile.Across(key,(int)asset.Maximum) && seat?.Asset==asset &&
                    !map.Assigned(layer.Source) ||
                    SpriteTile.Rim(key) && SpriteTile.RimSource(asset.Key)==key && !map.Assigned(layer.Source) &&
                    (seat?.Asset==asset ||
                     seat is {Asset.Front:true} upper && asset.Boundary is {Rear:true} &&
                     offset.Z+asset.Maximum==upper.Mount &&
                     map.TerrainStack(left/16,top/16,terrain.Landscape!.Source(left/16,top/16)?.Source)
                        .Skip(1).Any(s=>s.Source==layer.Source)) &&
                    asset.Maximum==(asset.Key.Family==CliffSpan.Rim?
                        CliffSpan.Rise(asset.Key.Id/4096):2*SpriteTile.Rise) ||
                    seat?.Asset is { } rim && LowCourse.Rim(rim.Key) && SpriteTile.Rim(key) &&
                    asset.Key==CliffSpan.RimKey(2,key.Id) && !map.Assigned(layer.Source) &&
                    map.TerrainStack(left/16,top/16,terrain.Landscape!.Source(left/16,top/16)?.Source)
                        .Skip(1).Any(s=>s.Source==layer.Source) ||
                    asset.Key.Family==LowCourse.Cap && LowCourse.Original(asset.Key)==key &&
                    seat?.Asset==asset && !map.Assigned(layer.Source) && map.ShortFoot(left/16,top/16+1,key.Id) ||
                    (CliffSpan.Alternate(asset.Key) && key.Family=="outdoorsTileSheet" &&
                        key.Id==asset.Key.Id && terrain.Landscape?.At(left/16,top/16).Asset==asset) ||
                    map.Asset(layer.Source) is {Side:true,EndsCourse:true} toe && !map.Assigned(layer.Source) &&
                    asset.Kind==(toe.ShelfDirection<0?ReliefKind.WestHigh:ReliefKind.EastHigh) &&
                    terrain.Landscape?.Spans(left/16,top/16)==true && seat?.Asset==asset &&
                    asset==terrain.Landscape.At(left/16,top/16+1).Asset &&
                    terrain.Landscape.At(left/16,top/16-1).Asset?.Kind==asset.Kind ||
                    (CliffSpan.Corner(asset.Key) || CliffSpan.End(asset.Key) || DiagonalCourse.Pad(asset.Key)) &&
                    terrain.Landscape?.Spans(left/16,top/16)==true &&
                    terrain.Landscape.At(left/16,top/16).Asset==asset &&
                    map.TerrainStack(left/16,top/16,terrain.Landscape.Source(left/16,top/16)?.Source).Any(s=>s.Source==layer.Source);
            }
            else valid=map.Tracks.Return(left/16,top/16)==asset.Key ||
                terrain.Tile(left,top).Section is { } address && TerrainCatalog.SectionAsset(address)==asset;
            if(!valid)throw new InvalidDataException($"Rock has no matching native source at {name}");
            var model=part.Model;
            if(model.Vertices!=asset.Model.Vertices || model.Indices.Length!=part.Panels.Length*6 ||
                !float.IsFinite(offset.Z) || left!=offset.X || top!=offset.Y-offset.Z)
                throw new InvalidDataException($"Altered rock instance {name}");
            foreach(var track in map.Tracks.Runs)
            {
                if(left<track.Left*16 || left>=track.End*16)continue;
                var origin=offset-new Vector3(0,track.Row*16,0);
                foreach(var face in part.Panels)
                    if(InsideBore(origin+face.A,origin+face.B,origin+face.C) ||
                        InsideBore(origin+face.A,origin+face.C,origin+face.D))
                        throw new InvalidDataException($"Rock crosses rail clearance at {name}, {origin+face.A}");
            }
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
                float visible=(a+c)*.5f;
                if(floors.TryGetValue(y*width+x,out float overlay))visible=Math.Max(visible,overlay);
                if(Math.Abs(terrain.Height(y*width+x)-visible)>.001f)
                    throw new InvalidDataException($"Published height differs from {name} at {x},{y}, got {terrain.Height(y*width+x)} from {terrain.ContributorAt(y*width+x)} expected {visible}");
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
