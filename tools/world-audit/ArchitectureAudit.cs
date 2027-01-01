using System.Text.Json;
using StardewPBR;

// Repeat the whole-map placement with a different crop. Keep eight
// whole tiles of context on interior edges. Count each point once in
// the quadrant test and once per incident view for camera comparisons.
static class ArchitectureAudit
{
    // Keep the native sprite stream and survey capabilities. Hide location
    // identifiers only at the boundary where map rules become terrain.
    internal static bool Identity(string path,int w,int h,Terrain named,Terrain anonymous)
    {
        int heights=0,support=0,faces=0,water=0,changed=0;
        float maxDelta=0;
        string? first=null;
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            float dz=Math.Abs(named.Height(i)-anonymous.Height(i));
            float foot=Math.Abs(named.Support(x,y+1)-anonymous.Support(x,y+1));
            bool face=named.IsFace(i)!=anonymous.IsFace(i),wet=named.OpenWater(i)!=anonymous.OpenWater(i);
            if(dz<=.001f && foot<=.001f && !face && !wet)continue;
            changed++;
            first??=$"{x},{y}";
            if(dz>.001f)heights++;
            if(foot>.001f)support++;
            if(face)faces++;
            if(wet)water++;
            maxDelta=Math.Max(maxDelta,Math.Max(dz,foot));
        }
        Console.Error.WriteLine(JsonSerializer.Serialize(new {path,
            identity=new {samples=w*h,changed,heights,support,faces,water,maxDelta,first}}));
        return changed==0;
    }

    // Put each board and adjoining wet tile directly on all four
    // capture edges. A normal overlap check skips the camera margins.
    internal static void Crossings(string path,int w,int h,Terrain full,Func<MapWindow,Terrain> build)
    {
        var tiles=new HashSet<(int X,int Y)>();
        for(int y=0;y<h;y+=16)
        for(int x=0;x<w;x+=16)
        {
            if(!full.Tile(x,y).TimberDeck)continue;
            Add(x,y);Add(x-16,y);Add(x+16,y);Add(x,y-16);Add(x,y+16);
        }
        void Add(int x,int y)
        {
            if((uint)x<w && (uint)y<h && full.Tile(x,y).Water)tiles.Add((x,y));
        }
        if(tiles.Count==0)return;
        float worst=0;
        foreach(var (u,v) in tiles)
        {
            var crop=build(new(u,v,16,16));
            var source=full.CoastAt(u,v);
            var test=crop.CoastAt(0,0);
            for(int y=0;y<16;y++)
            for(int x=0;x<16;x++)
            {
                int i=(v+y)*w+u+x,j=y*16+x;
                var a=source?.Sample(x,y)??default;
                var b=test?.Sample(x,y)??default;
                worst=Math.Max(worst,Math.Abs(full.Height(i)-crop.Height(j)));
                worst=Math.Max(worst,Math.Max(Math.Abs(a.A-b.A),Math.Abs(a.B-b.B)));
                worst=Math.Max(worst,Math.Max(Math.Abs(a.C-b.C),Math.Abs(a.D-b.D)));
                if(!(worst<=.001f) || (source==null)!=(test==null) ||
                    full.Plank(i)!=crop.Plank(j) || full.OpenWater(i)!=crop.OpenWater(j))
                    throw new InvalidDataException($"Timber or water changed in a single-tile crop at {u+x},{v+y} (maximum {worst})");
            }
        }
        Console.Error.WriteLine(JsonSerializer.Serialize(new{path,crossings=tiles.Count,texels=tiles.Count*256,worst}));
    }

    readonly record struct Sample(float Height,float Support,byte Flags,byte View)
    {
        internal static Sample Read(Terrain t,int width,int x,int y,byte view)
        {
            int i=y*width+x;
            byte flags=(byte)((t.IsFace(i)?1:0)|(t.IsRamp(i)?2:0)|(t.OpenWater(i)?4:0));
            return new(t.Height(i),t.Support(x,y+1),flags,view);
        }

        internal float Difference(Sample other)=>Math.Max(Math.Abs(Height-other.Height),Math.Abs(Support-other.Support));
    }

    // The field solver operates on nominal levels. Verify every actual
    // landing on a rejected link against the final surface, after grading,
    // layer selection and the independent terrain ownership pass.
    internal static IEnumerable<object> Landings(SpriteLandscape? land,Terrain terrain,int width)
    {
        if(land==null)yield break;
        foreach(var (link,high,low) in land.LandingPorts())
        {
            var upper=Gap(terrain,width,high,out int u);
            var lower=Gap(terrain,width,low,out int v);
            yield return new {link,high.X,high.Y,top=land.At(high.X,high.Y).Asset?.Key.Id,
                bottom=land.At(low.X,low.Y).Asset?.Key.Id,assembledUpper=high.Gap(land),
                assembledLower=low.Gap(land),upper,lower,
                highContact=upper>.01f?Contact(high,u):null,lowContact=lower>.01f?Contact(low,v):null};
        }

        // Preserve the two writers at the largest discontinuity. Reading a
        // tile centre misses partial cutouts and thin caps at the border.
        object Contact(SpriteLandscape.Port port,int worstSample)
        {
            var (x,y)=port.Vertex(worstSample);
            int dx=port.Dx,dy=port.Dy;
            object Owner(int x,int y)
            {
                int i=y*width+x;
                return new {x,y,source=terrain.SourceAt(i).ToString(),writer=terrain.ContributorAt(i)};
            }
            return new {rock=Owner(x-Math.Max(dx,0),y-Math.Max(dy,0)),
                ground=Owner(x+Math.Min(dx,0),y+Math.Min(dy,0))};
        }

    }

    internal static float Gap(Terrain terrain,int width,SpriteLandscape.Port port,out int worstSample)
    {
        worstSample=0;
        float gap=0;
        for(int k=0;k<16;k++)
        {
            float previous=gap;
            var (x,y)=port.Vertex(k);
            int i=y*width+x;
            if(port.Dx!=0)
            {
                var a=terrain.GroundEdge(i-1,x,y,.5f);
                var b=terrain.GroundEdge(i,x,y,-.5f);
                gap=Math.Max(gap,Math.Max(Math.Abs(a.Top.Z-b.Top.Z),Math.Abs(a.Bottom.Z-b.Bottom.Z)));
            }
            else for(int u=0;u<=1;u++)
                gap=Math.Max(gap,Math.Abs(terrain.GroundEdge(i-width,x+u,y-1,u-.5f).Bottom.Z-
                    terrain.GroundEdge(i,x+u,y,u-.5f).Top.Z));
            if(gap>previous)worstSample=k;
        }
        return gap;
    }

    // Scan all four sides independently of the level graph. A constant
    // height field and an accepted rise can lose contacts at publication too.
    internal static void Joins(string path,Terrain terrain,int width)
    {
        if(terrain.Landscape is not { } land)return;
        var lost=new List<object>();
        int joined=0;
        for(int y=0;y<land.Height;y++)
        for(int x=0;x<land.Width;x++)
        {
            if(land.At(x,y).Asset?.Barrier!=true)continue;
            Check(1,0);Check(-1,0);Check(0,1);Check(0,-1);

            void Check(int dx,int dy)
            {
                int u=x+dx,v=y+dy;
                if((uint)u>=land.Width || (uint)v>=land.Height || land.At(u,v).Asset!=null)return;
                var port=new SpriteLandscape.Port(x,y,dx,dy);
                if(port.Gap(land)>.01f)return;
                joined++;
                float gap=Gap(terrain,width,port,out int sample);
                if(gap<=.01f)return;
                var (a,b)=port.Vertex(sample);
                int i=b*width+a-Math.Max(0,dx)-Math.Max(0,dy)*width;
                int j=i+dx+width*dy;
                lost.Add(new{x,y,u,v,gap,rock=terrain.ContributorAt(i),floor=terrain.ContributorAt(j)});
            }
        }
        Console.Error.WriteLine(JsonSerializer.Serialize(new{path,joined,lost,dry=terrain.DrySteps().Count()}));
    }

    internal static void Check(string path,int w,int h,TerrainSpriteMap sprites,Terrain full,
        Func<MapWindow,Terrain> build)
    {
        int views=0,height=0,support=0,form=0,changes=0,owner=0,instance=0,water=0,large=0;
        int comparedPixels=0,rocks=0,stairs=0,layered=0,visible=0;
        float peak=0,foot=0;
        object? example=null;
        var reasons=new Dictionary<string,int>();
        var impact=new Dictionary<string,int>();
        var profiles=new Dictionary<string,int>();
        var fallback=new Dictionary<string,int>();
        var log=new Dictionary<string,int>();
        var cells=new HashSet<int>();
        var removed=new List<object>();
        foreach(var (x,y,stamp) in sprites.Stamps())
        {
            if(stamp.Role==TerrainRole.Ground || !sprites.Asset(stamp).Barrier)continue;
            int key=y*(w/16)+x;
            if(!cells.Add(key))continue;
            if(full.Landscape?.At(x,y).Asset is {Barrier:true})visible++;
            else
            {
                string why=full.Landscape==null?"no structural layout":"missing owner";
                removed.Add(new{x,y,stamp.Family,stamp.Id,stamp.Layer,why});
            }
        }
        foreach(var p in full.PublishedRocks())
        {
            if(p.Draw!=null)continue;
            int same=0,matched=0;
            var land=full.Landscape!;
            var piece=land.Layers(p.X,p.Y)?.Parts.Single(a=>a.Layer==p.Layer);
            var panels=(piece?.Mesh??p.Layer.Tile.Body).Panels;
            var place=land.At(p.X,p.Y);
            float dz=piece?.Z+place.Infill??place.Mount;
            int px=p.X*16,py=p.Y*16;
            foreach(var panel in panels)
            {
                int x=px+(int)panel.A.X,y=py+(int)MathF.Round(panel.A.Y-panel.A.Z);
                int i=y*w+x;
                if(full.SourceAt(i)==SurfaceInput.Sprite)same++;
                var a=full.GroundEdge(i,x,y,-.5f);
                var b=full.GroundEdge(i,x+1,y,.5f);
                bool Fits(System.Numerics.Vector3 v,System.Numerics.Vector3 pt)=>
                    Math.Abs(v.Z+dz-pt.Z)<.001f && Math.Abs(v.Y+py+dz-pt.Y)<.001f;
                if(Fits(panel.A,a.Top) && Fits(panel.B,b.Top) &&
                    Fits(panel.C,b.Bottom) && Fits(panel.D,a.Bottom))matched++;
            }
            string reason=p.Exclusion+" "+(same==panels.Length?"all sprite":same>0?"mixed":"no sprite");
            var profile=p.Exclusion+" "+(matched==panels.Length?"all":matched==0?"none":"some");
            profiles[profile]=profiles.GetValueOrDefault(profile)+1;
            fallback[reason]=fallback.GetValueOrDefault(reason)+1;
        }
        // These are the game's actual capture dimensions. Compare points
        // inside the refresh margins at five camera centers on large maps.
        var windows=new List<MapWindow>();
        Sample[]? first=null;
        foreach(var (cx,cy) in new[]{(0,0),(w,0),(0,h),(w,h),(w/2,h/2)})
        {
            var area=MapWindow.Around(w,h,cx,cy);
            if(area.Width==w && area.Height==h || windows.Contains(area))continue;
            windows.Add(area);
            first??=new Sample[w*h];
            var crop=build(area);
            bool Mixed(Terrain t,int width,int height)
            {
                if(!sprites.Mixed)return false;
                for(int y=0;y<height;y+=16)
                for(int x=0;x<width;x+=16)
                    if(Terrain.SiteOwned(t.Tile(x,y)))return true;
                return false;
            }
            int bad=0,compared=0,moved=0,membershipChanges=0,shared=0,disagree=0;
            float worst=0;
            object? pair=null;
            object? at=null;
            float max=0;
            for(int y=area.Y>0?128:0;y<area.Height-(area.Y+area.Height<h?128:0);y++)
            for(int x=area.X>0?128:0;x<area.Width-(area.X+area.Width<w?128:0);x++)
            {
                int u=x+area.X,v=y+area.Y,i=v*w+u,j=y*area.Width+x;
                compared++;
                var current=Sample.Read(crop,area.Width,x,y,(byte)windows.Count);
                var previous=first[i];
                if(previous.View==0)first[i]=current;
                else
                {
                    shared++;
                    float delta=current.Difference(previous);
                    if(delta>.001f || previous.Flags!=current.Flags)
                    {
                        disagree++;
                        if(pair==null || delta>worst)
                        {
                            worst=delta;
                            pair=new{u,v,origin=windows[previous.View-1],previous,current};
                        }
                    }
                }
                var reference=Sample.Read(full,w,u,v,0);
                float diff=reference.Difference(current);
                if(full.Instanced(u,v)!=crop.Instanced(x,y))membershipChanges++;
                if(diff<=.001f && reference.Flags==current.Flags)continue;
                bad++;
                if(Math.Abs(reference.Support-current.Support)>.001f)moved++;
                if(at==null || diff>max)
                {
                    max=diff;
                    at=new{u,v,reference,current,from=full.ContributorAt(i),to=crop.ContributorAt(j)};
                }
            }
            Console.Error.WriteLine(JsonSerializer.Serialize(new{path,area,compared,bad,moved,membershipChanges,max,at,shared,disagree,worst,pair,
                fullComposite=Mixed(full,w,h),localComposite=Mixed(crop,area.Width,area.Height)}));
        }
        int midX=w/32*16,midY=h/32*16;
        foreach(int top in new[]{0,midY}.Distinct())
        foreach(int left in new[]{0,midX}.Distinct())
        {
            int right=left==0&&midX!=0?midX:w,bottom=top==0&&midY!=0?midY:h;
            int x0=Math.Max(0,left-128),y0=Math.Max(0,top-128);
            int cw=Math.Min(w,right+128)-x0,ch=Math.Min(h,bottom+128)-y0;
            bool differs=cw!=w||ch!=h;
            var crop=differs?build(new(x0,y0,cw,ch)):full;
            if(differs)views++;
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
            {
                int i=y*w+x,j=(y-y0)*cw+x-x0;
                bool wall=full.IsFace(i),flight=full.IsRamp(i),indexed=full.Instanced(x,y);
                if(wall)rocks++;
                if(flight)stairs++;
                if(indexed)layered++;
                if(wall && !indexed)
                {
                    string k=full.ContributorAt(i);
                    log[k]=log.GetValueOrDefault(k)+1;
                }
                if(!differs)continue;
                comparedPixels++;
                float dz=Math.Abs(full.Height(i)-crop.Height(j));
                float dzFoot=Math.Abs(full.Support(x,y+1)-crop.Support(x-x0,y+1-y0));
                bool kind=wall!=crop.IsFace(j)||flight!=crop.IsRamp(j);
                bool wet=full.OpenWater(i)!=crop.OpenWater(j);
                bool swap=full.SourceAt(i)!=crop.SourceAt(j);
                bool mesh=indexed!=crop.Instanced(x-x0,y-y0);
                if(mesh)instance++;
                if(swap)owner++;
                if(dz>.001f)height++;
                if(dzFoot>.001f)support++;
                if(kind)form++;
                if(wet)water++;
                if(dz<=.001f && dzFoot<=.001f && !kind && !wet)continue;
                changes++;
                if(Math.Max(dz,dzFoot)>=1)large++;
                if(example==null || Math.Max(dz,dzFoot)>Math.Max(peak,foot))
                    example=new{x,y,x0,y0,cw,ch,fullZ=full.Height(i),cropZ=crop.Height(j),
                        fullFoot=full.Support(x,y+1),cropFoot=crop.Support(x-x0,y+1-y0),
                        source=full.ContributorAt(i),target=crop.ContributorAt(j),wall,indexed};
                peak=Math.Max(peak,dz);foot=Math.Max(foot,dzFoot);
                string reason=full.ContributorAt(i)+" -> "+crop.ContributorAt(j);
                reasons[reason]=reasons.GetValueOrDefault(reason)+1;
                string sector=indexed?"indexed":wall?"face":flight?"stairs":full.Visible(i)?"water":"other";
                impact[sector]=impact.GetValueOrDefault(sector)+1;
            }
        }
        Console.Error.WriteLine(JsonSerializer.Serialize(new{path,layout=sprites.Layout.ToString(),pixels=w*h,
            links=full.Landscape?.LinkCount,rejected=full.Landscape?.Rejected,
            landings=Landings(full.Landscape,full,w),drySteps=full.DrySteps().Count(),
            rawSteps=full.DrySteps(includeSupported:true).Count(),views,compared=comparedPixels,stamps=cells.Count,visible,height,support,form,changes,owner,instance,water,large,
            peak,foot,example,reasons,impact,rocks,stairs,layered,log,fallback,profiles,removed}));
    }
}
