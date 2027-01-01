using StardewPBR;

// Start from the native layer stack rather than the result of assembly.
// A source that vanished before publication must still fail this check.
static class SourceAudit
{
    internal static void Check(string path,Terrain terrain,TerrainSpriteMap map,bool verbose)
    {
        if(terrain.Landscape is not { } land)return;
        var draws=terrain.Instances.Where(d=>d.Source.HasValue)
            .ToLookup(d=>((int)d.Offset.X/16,(int)MathF.Round(d.Offset.Y-d.Offset.Z)/16));
        var natives=map.Stamps().Where(s=>map.Asset(s.Sprite).Barrier).GroupBy(s=>(s.X,s.Y));
        int total=0,visible=0,excluded=0,covered=0,missing=0,clipped=0;
        int links=0,broken=0,open=0,compared=0,exposedEdges=0;
        var fixtures=map.FixtureMasks();
        var actual=new TerrainSprite?[256];
        var claimed=new bool[256];
        foreach(var cell in natives)
        {
            var (x,y)=cell.Key;
            var site=land.At(x,y);
            if(site.Asset==null || land.Source(x,y)?.Source!=cell.First().Sprite)
                throw new InvalidDataException($"Lost structural owner at {x},{y} {cell.First().Sprite}");
            if(site.Asset is {Front:false,Boundary:{ } edge} && site.Asset.Key==map.Asset(cell.First().Sprite).Key)
            {
                CheckPort(x+1,y,edge.East,false);
                CheckPort(x,y+1,edge.LowerPort,true);
            }
            void CheckPort(int u,int v,int port,bool south)
            {
                var adjacent=land.At(u,v);
                if(port<0 || adjacent.Asset is not {Front:false,Boundary:{ } next} ||
                    (south?next.North:next.West)!=port ||
                    land.Source(u,v) is not { } part || adjacent.Asset.Key!=map.Asset(part.Source).Key)return;
                links++;
                float gap=south?SpriteLandscape.VerticalGap(site,adjacent):SpriteLandscape.HorizontalGap(site,adjacent);
                if(gap>=.001f)
                {
                    broken++;
                    Console.Error.WriteLine($"{path} crest {x},{y} #{site.Asset.Key.Id} -> {u},{v} #{adjacent.Asset.Key.Id} gap {gap}");
                }
                if(!terrain.Instanced(x*16,y*16) || !terrain.Instanced(u*16,v*16))return;
                compared++;
                float diff=0;int sample=-1;
                int width=map.Width*16;
                for(int j=0;j<16;j++)
                {
                    int a=u*16+(south?j:0),b=v*16+(south?0:j),index=a+b*width;
                    int before=index-(south?width:1);
                    float delta;
                    if(south)
                    {
                        float End(int side)
                        {
                            float offset=side-.5f;
                            var p=terrain.GroundEdge(before,a+side,b-1,offset);
                            var q=terrain.GroundEdge(index,a+side,b,offset);
                            return Math.Abs(p.Bottom.Z-q.Top.Z);
                        }
                        delta=Math.Max(End(0),End(1));
                    }
                    else
                    {
                        var p=terrain.GroundEdge(before,a,b,.5f);
                        var q=terrain.GroundEdge(index,a,b,-.5f);
                        delta=Math.Max(Math.Abs(p.Top.Z-q.Top.Z),Math.Abs(p.Bottom.Z-q.Bottom.Z));
                    }
                    // A cut can expose a stair, another rock, or an open
                    // interval. A segment shared by the two original rims
                    // must remain joined in the final surface as well.
                    if(land.Source(x,y)!.Value.Solid(south?240+j:16*j+15) &&
                        part.Solid(south?j:16*j))
                    {
                        exposedEdges++;
                        if(delta>=.001f)throw new InvalidDataException($"Exposed crest seam at {a},{b} gap {delta}");
                    }
                    if(delta>diff){diff=delta;sample=index;}
                }
                if(diff<.001f)return;
                string Owner(int pixel)
                {
                    int xx=pixel%width,yy=pixel/width;
                    return land.DescribePixel(xx,yy);
                }
                open++;
                if(verbose)Console.Error.WriteLine($"{path} port {x},{y} #{site.Asset.Key.Id} -> {u},{v} #{adjacent.Asset.Key.Id} gap {diff} | {Owner(sample-(south?width:1))} -> {Owner(sample)}");
            }
            var split=land.Layers(x,y);
            // Test a detached crossing independently of the wall. The
            // backing must still be present under every opaque board.
            var plank=map.Timber(x,y);
            var boards=plank.HasValue?new bool[256]:null;
            Array.Clear(actual);
            Array.Clear(claimed);
            foreach(var draw in draws[cell.Key])
            foreach(var panel in draw.Part.Panels)
            {
                // The ground optimizer can publish one quad for several
                // cells. Measure its area in the native projection.
                int y0=(int)MathF.Round(panel.A.Y-panel.A.Z);
                int y1=(int)MathF.Round(panel.C.Y-panel.C.Z);
                for(int row=y0;row<y1;row++)
                for(int u=(int)panel.A.X;u<(int)panel.C.X;u++)
                {
                    int k=u+16*row;
                    if(plank is { } timber && draw.Source?.Source==timber.Source)
                    {
                        if(boards![k] || !timber.Solid(k) || split==null || !split.Covered(k) ||
                            split.At(k).Layer.Source!=timber.Source)
                            throw new InvalidDataException($"Invalid deck at {x},{y} pixel {k}");
                        boards[k]=true;
                        continue;
                    }
                    if(actual[k]!=null)throw new InvalidDataException($"Overlapping terrain at {x},{y} pixel {k}");
                    actual[k]=draw.Source!.Value.Source;
                }
            }
            if(plank is { } wood && boards!.Any(b=>b))
                for(int k=0;k<256;k++)
                    if(boards![k]!=wood.Solid(k))
                        throw new InvalidDataException($"Missing deck at {x},{y} pixel {k}");
            // A wet stamp may keep just the exposed triangles. Verify
            // omissions against the published receiver at that exact pixel,
            // independently of the draw list and the tile-wide water flag.
            bool WetCut(int k)
            {
                int i=(y*16+k/16)*map.Width*16+x*16+k%16;
                return actual[k]==null && (terrain.OpenWater(i) || terrain.Bank(i) || terrain.Plank(i) ||
                    terrain.SourceAt(i)==SurfaceInput.Waterfall);
            }
            // Check both sides of the split. Brick is built as an independent
            // fixture and must have no rock panel, even on a buried layer.
            if(fixtures.TryGetValue(y*map.Width+x,out var fixture))
            for(int i=0;i<256;i++)
            {
                if(!fixture[i])continue;
                if(split==null || split.Covered(i) || actual[i]!=null)
                    throw new InvalidDataException($"Terrain inside a fixture at {x},{y} pixel {i}");
                claimed[i]=true;
            }
            foreach(var (_,_,source) in cell)
            {
                total++;
                int expected=0,absent=0,wrong=0,wet=0;
                for(int i=0;i<256;i++)
                {
                    if(claimed[i] || map.Pixel(source.Layer,x*16+i%16,y*16+i/16,source.Family) is uint color && color>>24<128)continue;
                    claimed[i]=true;
                    if(boards?[i]!=true && (split==null?land.Source(x,y)?.Source!=source:!split.Covered(i) || split.At(i).Layer.Source!=source))
                        throw new InvalidDataException($"Lost source before publication at {x},{y} pixel {i} {source}");
                    expected++;
                    if(WetCut(i))wet++;
                    else if(actual[i]==null)absent++;
                    else if(actual[i]!=source)wrong++;
                }
                if(expected==0){covered++;continue;}
                if(wet==expected){excluded++;continue;}
                if(absent+wrong==0){visible++;clipped+=wet;continue;}
                if(terrain.Exclusion(x*16,y*16) is {} reason && absent==expected)
                {
                    excluded++;
                    if(verbose)Console.Error.WriteLine($"{path} excluded {x},{y} {source.Layer} #{source.Id} {reason}");
                    continue;
                }
                missing++;
                Console.Error.WriteLine($"{path} source {x},{y} {source.Layer} {source.Family}#{source.Id} expected {expected} absent {absent} wrong {wrong}");
            }
            if(!terrain.Instanced(x*16,y*16))continue;
            for(int i=0;i<256;i++)
            {
                if(claimed[i])continue;
                if(actual[i] is { } layer && map.Asset(layer).Barrier)
                    throw new InvalidDataException($"Rock covers a transparent pixel at {x},{y} pixel {i} {layer}");
                if(split!=null && split.Covered(i) && actual[i]!=split.At(i).Layer.Source && !WetCut(i))
                    throw new InvalidDataException($"Lost backing at {x},{y} pixel {i}");
            }
        }
        if(verbose && total>0)Console.Error.WriteLine($"{path} stamps {total} exposed {visible} masked {covered} excluded {excluded} issues {missing} links {links} broken {broken} compared {compared} open {open} exposedSegments {exposedEdges} wetCuts {clipped}");
        if(broken>0)throw new InvalidDataException($"Broken crest connections: {broken}");
        if(missing>0)throw new InvalidDataException($"Unaccounted terrain sources: {missing}");
    }
}
