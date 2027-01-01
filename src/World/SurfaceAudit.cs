namespace StardewPBR;

// Only run on demand. The Atlas and the batch audit inspect the same
// published geometry. A step on dry land is a lead, not a proven hole.
internal sealed partial class Terrain
{
    internal readonly record struct Finding(int x,int y,string issue,float size);
    // Matching endpoints alone can conceal a folded interior. For a
    // projected row of dry ground the physical run is 1 + zSouth - zNorth.
    // A vertical face has zero run. A negative run reverses the triangles.
    internal float GroundFold(int tx,int ty)
    {
        if(Landscape==null || Landscape.At(tx,ty).Asset!=null ||
            Landscape.Surface(tx,ty)?.Kind==ReliefKind.Flight)return 0;
        int left=tx*16-layerX,top=ty*16-layerY;
        if(left<0 || top<0 || left+16>w || top+16>h || Tile(left,top).Water)return 0;
        float worst=0;
        for(int y=top;y<top+16;y++)
        for(int x=left;x<left+16;x++)
        {
            int i=y*w+x;
            if(!HasCorners(i) || Bank(i) || OpenWater(i) || Plank(i) || StructuralContact(x,y))continue;
            var c=Corners(i);
            worst=Math.Max(worst,Math.Max(c.A-c.D,c.B-c.C)-1);
        }
        return worst;
    }

    // A bend can place two parallel vertical courses one stone apart.
    // Both ends of every offset texel must bear on an actual side face.
    bool JoinedSide(int x,int y,SpriteLandscape.Placement left,SpriteLandscape.Placement right)
    {
        bool Joined(int v,float a,float b)
        {
            float l=left.Mount+a,r=right.Mount+b;
            return SupportedEnd(new(x,y+v+l,l),new(x,y+v+r,r));
        }
        for(int k=0;k<16;k++)
        {
            var a=left.Cell(15,k);
            var b=right.Cell(0,k);
            if(!Joined(k,a.B,b.A) || !Joined(k+1,a.C,b.D))return false;
        }
        return true;
    }

    // A course can meet the correct regional level and still detach
    // from a sloped field at its crest. Inspect the actual exposed
    // segments, including both ends of the last triangle on the ground.
    float CrestSeparation(int tx,int ty,SpriteLandscape land,SpriteLandscape.Placement p)
    {
        if(ty==0 || p.Asset is not {StartsCourse:true,Front:true} tile ||
            land.At(tx,ty-1).Asset!=null || land.Surface(tx,ty-1)?.Kind!=ReliefKind.Floor ||
            land.StairSide(tx,ty) || Tile(tx*16,ty*16-1).Water)return 0;
        int y=ty*16;
        float worst=0,crest=p.Mount+tile.Maximum;
        for(int x=tx*16;x<tx*16+16;x++)
        {
            int i=y*w+x;
            if(!Instanced(x,y) || Reserved(x,y) || Reserved(x,y-1) || IsRamp(i-w))continue;
            var a=GroundEdge(i,x,y,-.5f).Top;
            var b=GroundEdge(i,x+1,y,.5f).Top;
            if(a.Z!=crest || b.Z!=crest)continue;
            var c=GroundEdge(i-w,x,y-1,-.5f).Bottom;
            var d=GroundEdge(i-w,x+1,y-1,.5f).Bottom;
            worst=Math.Max(worst,Math.Max(Math.Abs(c.Z-crest),Math.Abs(d.Z-crest)));
        }
        return worst;
    }

    // Repeated wall frames can share the right regional elevation and
    // still start the same course twice. Measure the exposed horizontal
    // seam in the final mesh, excluding the ends of independent ledges.
    float WallSeparation(int tx,int ty,SpriteLandscape land,SpriteLandscape.Placement p)
    {
        if(ty+1>=land.Height || p.Asset is not {Kind:ReliefKind.Face,Side:false,EndsCourse:false} ||
            land.At(tx,ty+1).Asset is not {Kind:ReliefKind.Face,Side:false,StartsCourse:false})return 0;
        int y=ty*16+16;
        // An arch cutout can expose the approach below the lintel.
        // The backing is a different surface with its own elevation.
        var upper=land.Layers(tx,ty);
        var lower=land.Layers(tx,ty+1);
        static bool Rock(SpriteLandscape.LayerTile? layer,int i)=>
            layer==null || layer.Covered(i) && layer.At(i).Layer.Tile.Barrier;
        float worst=0;
        for(int x=tx*16;x<tx*16+16;x++)
        {
            int i=y*w+x;
            if(!Rock(upper,240+(x&15)) || !Rock(lower,x&15) ||
                !Instanced(x,y) || !Instanced(x,y-1) || Reserved(x,y) || Reserved(x,y-1))continue;
            var a=GroundEdge(i-w,x,y-1,-.5f).Bottom;
            var b=GroundEdge(i-w,x+1,y-1,.5f).Bottom;
            var c=GroundEdge(i,x,y,-.5f).Top;
            var d=GroundEdge(i,x+1,y,.5f).Top;
            worst=Math.Max(worst,Math.Min(Math.Abs(a.Z-c.Z),Math.Abs(b.Z-d.Z)));
        }
        return worst;
    }

    internal IEnumerable<Finding> Surfaces(TerrainSpriteMap map)
    {
        // This pass checks complete layouts. Overlap audits handle cropped inputs.
        if(Landscape is not { } land || layerX!=0 || layerY!=0 ||
            w!=land.Width*16 || h!=land.Height*16)yield break;
        foreach(var step in DrySteps())
            yield return new(step.X,step.Y,step.South?"South step":"East step",step.Step);
        for(int y=0;y<land.Height;y++)
        for(int x=0;x<land.Width;x++)
        {
            var p=land.At(x,y);
            if(WallSeparation(x,y,land,p) is >.01f and var seam)
                yield return new(x,y,"Wall separation",seam);
            if(CrestSeparation(x,y,land,p) is >.01f and var opening)
                yield return new(x,y,"Crest separation",opening);
            if(p.Asset==null && GroundFold(x,y) is >.001f and var fold)
                yield return new(x,y,"Folded ground",fold);
            if(p.Asset!=null && DiagonalCourse.Model(p.Asset.Key))
            {
                if(land.At(x+1,y) is {Asset:{} e} east && DiagonalCourse.Model(e.Key) &&
                    SpriteLandscape.HorizontalGap(p,east) is >.01f and var dx && !JoinedSide(16*x+16,16*y,p,east))
                    yield return new(x,y,"Diagonal east",dx);
                if(land.At(x,y+1) is {Asset:{} d} south && DiagonalCourse.Model(d.Key) &&
                    SpriteLandscape.VerticalGap(p,south) is >.01f and var dy)
                    yield return new(x,y,"Diagonal south",dy);
            }
            if(p.Asset?.Boundary is not { } native)continue;
            var source=land.Source(x,y)?.Source;
            if(source is { } s && map.Asset(s).Boundary is {Rear:true} && !native.Rear)
                yield return new(x,y,"Lost turn",0);
            if(p.Asset.Maximum>p.Asset.Minimum && land.ReturnAt(x,y)==null && !HasReturn(x,y))
                yield return new(x,y,Exclusion(x*16,y*16) is { } reason?"Return on "+reason:"Open return",
                    p.Asset.Maximum-p.Asset.Minimum);
            if(native.East>=0 && land.At(x+1,y) is {Asset.Boundary:{ } right} b && right.West==native.East)
            {
                float gap=SpriteLandscape.HorizontalGap(p,b);
                if(gap>.01f)yield return new(x,y,"Rim mismatch",gap);
            }
        }
        // A rejected regional constraint may still meet after grading.
        // Report the actual contact, distinguishing single endpoints
        // from a disagreement that spans the width of a texel.
        foreach(var (_,high,low) in land.LandingPorts())
        foreach(var edge in new[]{high,low})
        {
            float gap=edge.Gap(land);
            if(gap<=.01f)continue;
            bool interval=false;
            for(int k=0;k<16 && !interval;k++)
            {
                var a=edge.Edge(land,k,false);
                var b=edge.Edge(land,k,true);
                interval=MathF.Abs(a.A-b.A)>.01f && MathF.Abs(a.B-b.B)>.01f;
            }
            yield return new(edge.X,edge.Y,interval?"Landing edge":"Landing corner",gap);
        }
        foreach(var (x,y,s) in map.Stamps())
        {
            if(map.Assigned(s))continue;
            if(SurfaceArt.Boulder(s.Family,s.Id) && s.Role!=TerrainRole.Ground)
                yield return new(x,y,"Prop as wall",s.Id);
        }
        foreach(var (x,y,_) in map.Finishes())
        {
            if(Exclusion(x*16,y*16)!=null)continue;
            int lost=0;
            for(int i=0;i<256;i++)
            {
                if(map.Finish(x,y,i) is not { } top)continue;
                int px=16*x+i%16,py=16*y+i/16;
                if(StructuralContact(px,py) || OpenWater(py*w+px) || IsRamp(py*w+px) || CutGround(py*w+px))continue;
                if(LayerAt(px,py,out var visible))
                {
                    if(visible.Source.Family!=top.Source.Family || visible.Source.Id!=top.Source.Id)lost++;
                }
                else if(map.Tile(x,y,"Back",top.Source.Family)!=top.Source.Id)lost++;
            }
            if(lost!=0)yield return new(x,y,"Buried turf",lost);
        }
    }
}
