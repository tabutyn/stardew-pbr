using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal readonly record struct Facet(Vector3 A, Vector3 B, Vector3 C, Vector3 Normal,bool CastsShadow=true);

// The 45-degree camera has right=(1,0,0), down=(0,1,-1)/sqrt(2).
// Stardew artwork uses sqrt(2) times as many vertical samples. Apply this
// aspect conversion once so a source pixel is also a comparison pixel.
internal static class ArtCamera
{
    public static Vector2 Project(Vector3 p) => new(p.X, p.Y-p.Z);
    public static Vector3 Surface(float x,float row,float z) => new(x,row+z,z);

    // Render an independent projection over the captured colors. Only flag
    // excess geometry against ground; another owner may hide a valid face.
    public static void Compare(Scene scene,uint[] pixels)
    {
        var frame=scene.Frame;
        var rgb=frame.Rgb;
        for(int i=0;i<pixels.Length;i++)
            pixels[i]=0xff000000u | (uint)(rgb[i*3] | rgb[i*3+1]<<8 | rgb[i*3+2]<<16);
        for(int id=0;id<scene.Proxies.Length;id++)
        {
            var proxy=scene.Proxies[id];
            if(proxy.Mesh is not Structure fitted)continue;
            var m=fitted.Comparison;
            var s=proxy.Art;
            for(int y=Math.Max(0,-s.Y);y<Math.Min(m.Height,frame.Height-s.Y);y++)
            for(int x=Math.Max(0,-s.X);x<Math.Min(m.Width,frame.Width-s.X);x++)
            {
                int i=(s.Y+y)*frame.Width+s.X+x;
                bool hit=m.Hit(x,y,out float z,out var n);
                if(frame.Owner[i]!=id)
                {
                    if(hit && scene.Ground[i])pixels[i]=0xff8552fc;
                    continue;
                }
                if(!hit){pixels[i]=0xff18bdff;continue;}
                bool Edge(int u,int v)=>!m.Hit(u,v,out float adjacent,out var other) ||
                    MathF.Abs(z-adjacent)>2 || Vector3.Dot(n,other)<.95f;
                if(Edge(x-1,y)||Edge(x,y-1)||x+1==m.Width||y+1==m.Height)
                    pixels[i]=0xfffff038;
                else
                {
                    float shade=Math.Clamp(.48f+.35f*n.Z+.2f*n.Y-.25f*n.X,.1f,1);
                    pixels[i]=0xff000000u | (uint)(.55f*rgb[i*3]+30*shade) |
                        (uint)(.55f*rgb[i*3+1]+95*shade)<<8 | (uint)(.55f*rgb[i*3+2]+112*shade)<<16;
                }
            }
        }
    }
}

// Closed solids in local source pixels. Ground placement uses y=0.
// The rear extends towards -Y. A canopy can also reach forward without
// moving its trunk. Identical models share geometry within one scene.
internal sealed class Structure
{
    public readonly Facet[] Faces;
    // Preserve the source mineral when the same mesh is used for a moving
    // item, a map capture, or a rotated material preview.
    internal Boulder Mineral { get; set; }
    // A fitted contact surface can carry painted lobes without turning
    // them into grooves through the authored solid behind the sprite.
    internal Facet[] WorldFaces=>worldFaces??Faces;
    // Inverse floor-plane transform back to the fitted fixture's source drawing.
    internal Vector4 FixtureUV { get; init; }
    internal void KeepPaint(Structure source)
    {
        if(source.Faces!=Faces)throw new ArgumentException("Mismatched fixture contacts");
        measuredSolid=source.Comparison;
        source.visible.CopyTo(visible,0);
        source.normals.CopyTo(normals,0);
    }
    readonly Facet[]? worldFaces;
    public readonly int Width, Height, Depth;
    public readonly Vector3 Center,Radius;
    readonly Vector3[] normals;
    readonly float[] visible;
    readonly float[] above;
    readonly float[]? underside;
    readonly ShadowGap[]? gaps;
    internal bool SeparateShadowParts=>gaps!=null;
    internal int RearDepth=>rearDepth;
    internal int ForwardDepth=>Depth-rearDepth;
    internal bool NativeContacts
    {
        get=>nativeContacts || measuredSolid!=null;
        init=>nativeContacts=value;
    }
    readonly bool nativeContacts;
    internal Structure Comparison=>measuredSolid??this;
    Structure? measuredSolid;
    internal void UsePaintedContacts()=>measuredSolid=this;
    readonly int rearDepth;

    readonly bool signedContacts;
    public Structure(Facet[] faces, int width, int height, int depth, bool raisedParts=false,int forwardDepth=0,Facet[]? physicalFaces=null,
        bool separateShadowParts=false,bool signedContacts=false)
    {
        this.signedContacts=signedContacts;
        (Faces, Width, Height, Depth) = (faces,width,height,depth+forwardDepth);
        rearDepth=depth;
        worldFaces=physicalFaces;
        normals = new Vector3[width*height];
        visible = new float[width*height];
        above = new float[width*Depth];
        if(raisedParts)
        {
            underside=new float[width*Depth];
            Array.Fill(underside,float.PositiveInfinity);
        }
        Array.Fill(visible, float.NegativeInfinity);
        var min=new Vector3(float.PositiveInfinity);
        var max=new Vector3(float.NegativeInfinity);
        var parts=separateShadowParts?new ShadowGaps(above.Length):null;
        foreach(var face in faces)
        {
            Raster(face,false);
            // The game angle can show a painted cap beyond its physical
            // wall, including a threshold with no solid faces at all.
            if(physicalFaces is not {Length:0})continue;
            min=Vector3.Min(min,Vector3.Min(face.A,Vector3.Min(face.B,face.C)));
            max=Vector3.Max(max,Vector3.Max(face.A,Vector3.Max(face.B,face.C)));
        }
        foreach(var face in WorldFaces)
        {
            min=Vector3.Min(min,Vector3.Min(face.A,Vector3.Min(face.B,face.C)));
            max=Vector3.Max(max,Vector3.Max(face.A,Vector3.Max(face.B,face.C)));
            if(face.CastsShadow && (face.Normal.Z>0 || ((underside!=null || parts!=null) && face.Normal.Z<0)))
                Raster(face,true,parts:parts);
        }
        gaps=parts?.Finish();
        if(faces.Length>0)
        {
            Center=(min+max)*.5f;
            Radius=(max-min)*.5f;
        }
    }

    // A vertical sheet has zero area in a top-down projection. Record its
    // intersection in the cell immediately behind the plane for CPU rays.
    // No thickness, lid or reverse triangles are added to the model.
    internal void StampUprightEdges()
    {
        foreach(var f in WorldFaces)
        {
            if(!f.CastsShadow)continue;
            int l=(int)MathF.Min(f.A.X,MathF.Min(f.B.X,f.C.X));
            int r=(int)MathF.Max(f.A.X,MathF.Max(f.B.X,f.C.X));
            float top=MathF.Max(f.A.Z,MathF.Max(f.B.Z,f.C.Z));
            float foot=MathF.Min(f.A.Z,MathF.Min(f.B.Z,f.C.Z));
            int row=rearDepth+(int)f.A.Y-1;
            for(int x=l;x<r;x++)
            {
                int i=row*Width+x;
                above[i]=MathF.Max(above[i],top);
                underside![i]=MathF.Min(underside[i],foot);
            }
        }
    }

    // Rasterize the same triangles through the art camera for contacts
    // and through a top-down camera for the shadow height field.
    void Raster(Facet face,bool overhead,float[]? rear=null,ShadowGaps? parts=null)
    {
        Vector2 Project(Vector3 p) => overhead ? new(p.X,p.Y+rearDepth) :
            ArtCamera.Project(p)+new Vector2(0,Height);
        var a=Project(face.A);var b=Project(face.B);var c=Project(face.C);
        var lo=Vector2.Min(a,Vector2.Min(b,c));var hi=Vector2.Max(a,Vector2.Max(b,c));
        b-=a;c-=a;
        float det=b.X*c.Y-b.Y*c.X;
        if(Abs(det)<.00001f)return;
        bool Boundary(Vector2 edge)
        {
            if(det<0)edge=-edge;
            return edge.Y>.00001f || Abs(edge.Y)<=.00001f && edge.X<0;
        }
        // Assign shared edges to one triangle. Otherwise the two triangles
        // of a top face can count twice at a half-pixel crossing.
        bool includeU=parts!=null && Boundary(-c),includeV=parts!=null && Boundary(b),
            includeW=parts!=null && Boundary(c-b);
        int l=Math.Max(0,(int)Floor(lo.X)),r=Math.Min(Width,(int)Ceiling(hi.X));
        int top=Math.Max(0,(int)Floor(lo.Y)),end=Math.Min(overhead?Depth:Height,(int)Ceiling(hi.Y));
        for(int y=top;y<end;y++)
        for(int x=l;x<r;x++)
        {
            float dx=x+.5f-a.X,dy=y+.5f-a.Y;
            float u=(dx*c.Y-dy*c.X)/det,v=(dy*b.X-dx*b.Y)/det;
            if(u<-.00001f||v<-.00001f||u+v>1.00001f)continue;
            float z=face.A.Z+u*(face.B.Z-face.A.Z)+v*(face.C.Z-face.A.Z);
            if(overhead || !signedContacts)z=Max(0,z);
            int i=y*Width+x;
            if(rear!=null)rear[i]=Min(rear[i],z);
            else if(overhead)
            {
                if(face.Normal.Z>0)above[i]=Max(above[i],z);
                else if(underside!=null)underside[i]=Min(underside[i],z);
                if(parts!=null && (u>.00001f || includeU) && (v>.00001f || includeV) &&
                    (1-u-v>.00001f || includeW))
                    parts.Add(i,z,face.Normal.Z>0);
            }
            else if(z>visible[i])
            {
                visible[i]=z;
                normals[i]=face.Normal;
            }
        }
    }

    internal float Column(int x,int y)=>(uint)x<Width && (uint)y<Depth?above[y*Width+x]:0;

    internal float Underside(int x,int y)
    {
        if(underside==null || (uint)x>=Width || (uint)y>=Depth)return 0;
        int i=y*Width+x;
        float bottom=underside[i];
        // At a silhouette edge both sides of a raised face can hit
        // the same texel centre at exactly the same height. That is a
        // measured lower surface. Only a missing underside falls back
        // to the floor, otherwise a leaf casts a solid column below it.
        return bottom<=above[i]?bottom:0;
    }

    internal ShadowGap ColumnGap(int x,int y)=>
        gaps==null || (uint)x>=Width || (uint)y>=Depth?default:gaps[y*Width+x];

    // The thresholds are rasterized from WorldFaces. Moving models use the
    // same occupied intervals as Scene.Blocks uses for stationary models.
    internal bool BlocksColumn(int x,int y,float low,float high)
    {
        float top=Column(x,y);
        if(top<=0 || low>=top || high<Underside(x,y))return false;
        var gap=ColumnGap(x,y);
        return !gap.Find(low,high).Exists;
    }

    internal float[] BackSamples()
    {
        var samples=new float[Width*Height];
        Array.Fill(samples,float.PositiveInfinity);
        foreach(var facet in Faces)Raster(facet,false,samples);
        return samples;
    }

    // Keep the measured contact and normal for native art that already
    // intersects the physical feature. Only the silhouette corrections
    // use the fitted contact surface. A caller can also retain a painted
    // pixel's shallow clearance when the original geometry hits the floor.
    internal void CopyPaintedContacts(Structure original,byte[] mask,float minimumHeight=0,RootFoot? roots=null)
    {
        measuredSolid=original;
        for(int i=0;i<mask.Length;i++)
        {
            if(mask[i]==0 || !float.IsFinite(original.visible[i]))continue;
            if(roots!=null && (roots.Weight(i%Width,i/Width)<1 ||
                roots.Weight(i%Width+1,i/Width+1)<1))continue;
            if(original.visible[i]<Math.Min(minimumHeight,Height-i/Width-.5f) && float.IsFinite(visible[i]))continue;
            visible[i]=original.visible[i];
            normals[i]=original.normals[i];
        }
    }

    public bool Hit(int x,int y,out float z,out Vector3 normal)
    {
        z=0;normal=default;
        if((uint)x>=Width || (uint)y>=Height)return false;
        int i=y*Width+x;
        if(!float.IsFinite(visible[i]))return false;
        z=visible[i];normal=normals[i];return true;
    }

    public void Stamp(int id,int left,int front,float lift,int w,int h,byte[] heights,int[] owners,
        Dictionary<int,(int Owner,float Bottom)>? overhangs=null,
        Dictionary<int,(int Owner,ShadowGap Gap)>? openings=null)
    {
        // Round only the footprint cell. Keep the ramp's fractional elevation
        // for the top of the shadow column, as for the visible surface.
        int y0=front+(int)Floor(lift+.5f)-rearDepth;
        for(int y=Math.Max(0,-y0);y<Math.Min(Depth,h-y0);y++)
        for(int x=Math.Max(0,-left);x<Math.Min(Width,w-left);x++)
        {
            int column=y*Width+x;
            float local=above[column];
            if(local<=0)continue;
            int i=(y+y0)*w+left+x;
            float z=local+lift;
            if(z<=0)continue;
            float baseZ=underside?[column] is float baseHeight && float.IsFinite(baseHeight) && baseHeight>0
                ?baseHeight+lift:float.NegativeInfinity;
            var gapsHere=gaps?[column]??default;
            StampColumn(i,id,z,baseZ,gapsHere.Exists?gapsHere.Lift(lift):default,heights,owners,overhangs,openings);
        }
    }

    // Two overlapping crowns must not turn the shared footprint into a
    // column reaching the ground. Intersect their open heights, keeping
    // the clearance below the lowest solid and any gaps above it.
    internal static void StampColumn(int i,int id,float top,float bottom,ShadowGap gap,byte[] heights,int[] owners,
        Dictionary<int,(int Owner,float Bottom)>? overhangs,
        Dictionary<int,(int Owner,ShadowGap Gap)>? openings)
    {
        byte previous=heights[i],next=(byte)Math.Clamp((int)Ceiling(top),1,255);
        int owner=previous!=0 && next<=previous?owners[i]:id;
        float lower=bottom;
        if(previous!=0)
        {
            float oldBottom=overhangs!=null && overhangs.TryGetValue(i,out var old) && old.Owner==owners[i]
                ?old.Bottom:float.NegativeInfinity;
            lower=Min(lower,oldBottom);
            var oldGap=openings!=null && openings.TryGetValue(i,out var inside) && inside.Owner==owners[i]
                ?inside.Gap:default;
            if(openings!=null && (oldGap.Exists || gap.Exists || oldBottom>top || bottom>previous))
            {
                // Below, above and between the two solids. Overlapping
                // intervals always stay sorted, including compound meshes.
                var combined=new List<ShadowGap>();
                ShadowGap At(float low,float high,ShadowGap middle,int k)=>k==0
                    ?new(float.NegativeInfinity,low):k<=middle.Count?middle.At(k-1):new(high,float.PositiveInfinity);
                int a=0,b=0;
                while(a<=oldGap.Count+1 && b<=gap.Count+1)
                {
                    var oldAir=At(oldBottom,previous,oldGap,a);
                    var newAir=At(bottom,top,gap,b);
                    float from=Max(oldAir.Bottom,newAir.Bottom),to=Min(oldAir.Top,newAir.Top);
                    if(float.IsFinite(from) && float.IsFinite(to) && to>from)combined.Add(new(from,to));
                    if(oldAir.Top<=newAir.Top)a++;
                    if(newAir.Top<=oldAir.Top)b++;
                }
                gap=combined.Count==0?default:combined[0] with
                    {Higher=combined.Count>1?combined.GetRange(1,combined.Count-1).ToArray():null};
            }
            else gap=default;
        }
        if(overhangs!=null)
        {
            if(float.IsFinite(lower))overhangs[i]=(owner,lower);
            else if(previous!=0)overhangs.Remove(i);
        }
        if(openings!=null)
        {
            if(gap.Exists)openings[i]=(owner,gap);
            else if(previous!=0)openings.Remove(i);
        }
        if(owner!=id)return;
        heights[i]=Math.Max(previous,next);
        owners[i]=id;
    }
}

// Architecture uses source pixels. Generic shapes use percentages on each axis.
// All components are modelled in 3D before fitting their projected extent.
// In particular a chimney is narrowed in world space, not painted on a roof.
internal sealed partial class Builder
{
    readonly List<(Vector3 A,Vector3 B,Vector3 C,Vector3 Out)> faces=new();
    HashSet<int>? transparentFaces;
    void Tri(Vector3 a,Vector3 b,Vector3 c,Vector3 outside)=>faces.Add((a,b,c,outside));
    void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outside)
    {
        Tri(a,b,c,outside);Tri(c,d,a,outside);
    }
    static Vector3 P(float x,float d,float z)=>new(x,-d,z);
    void Box(float l,float r,float front,float back,float bottom,float top) =>
        Roof(front,back,bottom,(l,top),(r,top));

    // Extrude a piecewise roof section from the front gable to the back.
    // Slopes, eaves, soffits and the end walls participate in every view.
    void Roof(float front,float back,float bottom,params (float X,float Z)[] profile) =>
        Extrude(front,back,bottom,0,profile);

    // A thin roof follows both sides of the ridge. Filling its gable
    // would seal off the recessed wall, loft windows and projecting trim.
    void Eaves(float front,float back,float thickness,params (float X,float Z)[] profile) =>
        Extrude(front,back,0,thickness,profile);

    // Carry every change of pitch into the wall below it. Interpolate
    // the two inset corners so the gable meets the soffit along its span.
    void Gable(float wallFront,float wallBack,float floor,float inset,float roofFront,
        float roofBack,float thickness,params (float X,float Z)[] outer)
    {
        var wall=outer.Select(v=>(v.X,Z:v.Z-thickness)).ToArray();
        (float X,float Z) Inset(int i,int toward)
        {
            var a=wall[i];var b=wall[toward];
            float t=inset/Abs(b.X-a.X);
            return (a.X+(b.X-a.X)*t,a.Z+(b.Z-a.Z)*t);
        }
        wall[0]=Inset(0,1);
        wall[^1]=Inset(wall.Length-1,wall.Length-2);
        Roof(wallFront,wallBack,floor,wall);
        Eaves(roofFront,roofBack,thickness,outer);
    }

    void Extrude(float front,float back,float bottom,float thickness,(float X,float Z)[] profile,Func<float,float>? frontAt=null,
        Func<float,float>? backAt=null,(float X,float Z)[]? underside=null,
        Func<float,float>? rearRise=null)
    {
        for(int i=1;i<profile.Length;i++)
        {
            var (l,low)=profile[i-1];var (r,high)=profile[i];
            float leftFront=frontAt?.Invoke(l)??front,rightFront=frontAt?.Invoke(r)??front;
            var a=P(l,leftFront,low);var b=P(r,rightFront,high);
            float leftBack=backAt?.Invoke(l)??back,rightBack=backAt?.Invoke(r)??back;
            float leftRise=rearRise?.Invoke(l)??0,rightRise=rearRise?.Invoke(r)??0;
            var c=P(r,rightBack,high+rightRise);var d=P(l,leftBack,low+leftRise);
            float z0=underside?[i-1].Z??(thickness>0?low-thickness:bottom);
            float z1=underside?[i].Z??(thickness>0?high-thickness:bottom);
            var e=P(l,leftFront,z0);var f=P(r,rightFront,z1);
            var g=P(r,rightBack,z1+rightRise);var h=P(l,leftBack,z0+leftRise);
            Quad(a,b,c,d,Vector3.UnitZ);Quad(e,f,g,h,-Vector3.UnitZ);
            Quad(e,f,b,a,Vector3.UnitY);Quad(h,g,c,d,-Vector3.UnitY);
            if(i==1)Quad(e,a,d,h,-Vector3.UnitX);
            if(i==profile.Length-1)Quad(f,b,c,g,Vector3.UnitX);
        }
    }

    // Front-to-back section extruded across X, for arched lids,
    // lean-to roofs and tilted plates. Reflect the axes and normals together.
    void Across(float l,float r,float bottom,params (float D,float Z)[] section)
    {
        int start=faces.Count;
        Roof(l,r,bottom,section);
        static Vector3 Swap(Vector3 v)=>new(-v.Y,-v.X,v.Z);
        for(int i=start;i<faces.Count;i++)
        {
            var (a,b,c,n)=faces[i];
            faces[i]=(Swap(a),Swap(b),Swap(c),Swap(n));
        }
    }

    // Rings also describe tapered bases, shoulders and narrow necks.
    void Turn(float cx,float cd,float rx,float rd,int count,params (float Z,float Radius)[] rings)=>
        TurnRings(cx,cd,rx,rd,count,true,rings);

    void TurnRings(float cx,float cd,float rx,float rd,int count,bool capTop,params (float Z,float Radius)[] rings)
    {
        for(int i=0;i<count;i++)
        {
            Vector3 At(int j,int k)
            {
                float angle=2*PI*j/count;
                var (z,r)=rings[k];
                return P(cx+rx*r*Cos(angle),cd+rd*r*Sin(angle),z);
            }
            for(int k=1;k<rings.Length;k++)
            {
                var a=At(i,k-1);var b=At(i+1,k-1);
                var c=At(i+1,k);var d=At(i,k);
                var outward=(a+b+c+d)*.25f-P(cx,cd,(a.Z+c.Z)*.5f);
                if(a.Z==c.Z)outward=(rings[k].Radius<rings[k-1].Radius?1:-1)*Vector3.UnitZ;
                else if(rings[k].Z<rings[k-1].Z)outward=-outward;
                Quad(a,b,c,d,outward);
            }
            int last=rings.Length-1;
            Tri(P(cx,cd,rings[0].Z),At(i,0),At(i+1,0),-Vector3.UnitZ);
            if(capTop)Tri(P(cx,cd,rings[last].Z),At(i,last),At(i+1,last),Vector3.UnitZ);
        }
    }

    internal static Structure Make(Design shape,int width,int height,int depth,Sections sections=default,int turn=0,bool closedDoor=false)
    {
        if(IndoorWall.Model(shape))throw new InvalidOperationException("Wall placements require a source sprite");
        if(shape==Design.MapWreck)return Wreck(width,height);
        if(GorgeBridge.Model(shape))return GorgeDeck(width,height,shape==Design.MapGorgeWest);
        if(shape==Design.MapIslandTent)return IslandTent(width,height);
        if(TransportArt.IsModel(shape))return Transport(shape,width,height);
        var b=new Builder{streetWidth=width};
        var shell=Shell(shape);
        if(FarmKitchen.Model(shape))
            shell.Depth=Math.Max(shell.Depth,depth);
        // The two end tiles and at least one feed tile form a complete
        // bay. Scale that minimum profile as a unit for smaller previews.
        int feedWidth=Math.Max(48,width);
        if(AnimalRoomArt.Trough(shape))b.MapAnimalTrough(feedWidth,shape==Design.MapAnimalAutoTrough);
        else if(FurnitureModel(shape))b.FurnitureGeometry(shape,turn);
        else if(WizardRoomArt.Model(shape))b.Box(0,100,0,100,0,100);
        else if(NativeStorage.Model(shape))b.StorageCase(shape,turn);
        else if(BuildingModels.Supports(shape))b.PlaceBuilding(shape,height,closedDoor);
        else if(FarmKitchen.Model(shape))b.KitchenCase(shape,shell.Depth,height);
        else if(shell.Width>0)b.Architecture(shape,height,closedDoor);
        else if(sections!=default && Sections.Useful(shape))
        {
            b.Loft(sections,width,height,depth);
            if(shape==Design.Scarecrow)
            {
                b.Box(43,57,37,63,0,65);
                b.Box(3,97,53,74,51,60);
                b.Turn(50,50,47,47,12,(81,1),(84,1),(85,.7f),(93,.55f));
            }
        }
        else b.Build(shape);
        // Find the largest vertical scale for which every projected vertex
        // is within the sprite. Keep depth fixed while fitting the height.
        float zScale=float.PositiveInfinity;
        bool nativeWidth=shape==Design.TownBench && width>=32 || shape==Design.TownBoiler && width is 80 or 96;
        float dx=nativeWidth?1:AnimalRoomArt.Trough(shape)?width/(float)feedWidth:width/(shell.Width>0?(float)shell.Width:100f);
        float dy=depth/(shell.Depth>0?(float)shell.Depth:100f);
        foreach(var (a,c,d,_) in b.faces){Fit(a);Fit(c);Fit(d);}
        void Fit(Vector3 p)
        {
            if(p.Z>0)zScale=Min(zScale,(height+p.Y*dy)/p.Z);
        }
        // Detached roof ornaments and foreground bushes can extend the
        // painted bounds. Keep these measured shells under their real eaves.
        if(SharedFitting(shape) || FarmKitchen.Model(shape) || TownStreet.Fixture(shape) || shape is Design.MapTownFountain or Design.MapMarketVan or Design.MapCommunityHall or Design.MapMayorHouse or Design.MapMuseum or Design.MapClinicShops or Design.MapMarket || shape is Design.FurnitureTubeTV or Design.MapFarmStump or Design.MapFarmFlowers or Design.MapTrailBox || MeasuredCraftable(shape) || FarmObeliskModel(shape) || PetBowlModel(shape) || shape is Design.Silo or Design.House or Design.Shed or Design.BigShed or Design.Coop or Design.BigCoop or Design.DeluxeCoop or Design.Mill or Design.Stable or Design.Hutch or Design.StoneCabin or Design.GoldClock or Design.Hut or Design.ShippingBin or Design.Pond or Design.Barn or Design.LargeBarn or Design.DeluxeBarn or Design.MapWizardTower or Design.MapCarpenter || FieldOfficeArt.Model(shape) || RailStationArt.Model(shape) || MuseumArt.Model(shape) || ShopRoomArt.Model(shape) || SaloonArt.Model(shape) || AnimalRoomArt.Model(shape) || TradesRoomArt.Model(shape) || (GlassRoomArt.Model(shape) || HutchHardware.Model(shape)) || ScienceRoomArt.Model(shape) || CenterRoomArt.Model(shape) || MazeArt.Model(shape) || IceFestivalArt.Model(shape) || FlowerFestivalArt.Model(shape))zScale=Min(1,zScale);
        // The native fish shop includes two clear rows above its ridge.
        if(shape==Design.MapFishShop && width==160 && height==160 && depth==62)zScale=1;
        // The Town house dimensions include the exact painted roofline.
        if(shape==Design.MapPamHouse && width==128 && height==144 && depth==61)zScale=1;
        if(shape==Design.MapHaleyHouse && width is 127 or 128 && height==159 && depth==80)zScale=Min(1,zScale);
        // The native Stable cuts the upper right roof edge at row zero.
        // Preserve its measured pitch up to the crop and the seated props below.
        if(shape==Design.Stable && width==64 && height==96 && depth==32)zScale=1;
        // The measured stone bowl rim reaches the top edge. Its own
        // curve already fits the canvas, so retain the exact water Z.
        if(shape==Design.MapMineHatch)zScale=1;
        if(shape is Design.MapDungeonTimber or Design.MapDungeonBell)zScale=Min(1,zScale);
        if(BeachPierArt.Model(shape))zScale=Min(1,zScale);
        if(PetBowlModel(shape) && width==PetBowlSize && height==PetBowlSize)zScale=1;
        // The chimney does not change the height of the existing stump.
        if(shape is Design.MapRaccoonStump or Design.MapRaccoonHouse)zScale=Min(.87f,zScale);
        int rise=FixedTableRise(shape);
        if(rise>0 && height>rise)
        {
            // The normalized tabletop is at 57. Trim its rear overhang
            // to the painted frame without changing its support height.
            zScale=rise/57f;
            dy=Min(dy,(height-rise)/100f);
        }
        var scale=new Vector3(dx,dy,zScale);
        var triangles=new List<Facet>(b.faces.Count);
        for(int i=0;i<b.faces.Count;i++)
        {
            var (a,c,d,outside)=b.faces[i];
            var cross=Vector3.Cross((c-a)*scale,(d-a)*scale);
            if(cross.LengthSquared()<1e-10f)continue;
            var n=Vector3.Normalize(cross);
            if(Vector3.Dot(n,outside)<0)n=-n;
            triangles.Add(new(a*scale,c*scale,d*scale,n,CastsShadow:shape is not (Design.MapTownSlide or Design.MapTownSwings) && b.transparentFaces?.Contains(i)!=true));
        }
        // Lift both axes along the viewing ray so the four nozzle
        // contacts stay on the original paint while light passes below.
        if(shape is Design.QualitySprinkler or Design.IridiumSprinkler)
        {
            var lift=new Vector3(0,2,2);
            for(int i=0;i<triangles.Count;i++)
            {
                var f=triangles[i];
                triangles[i]=f with {A=f.A+lift,B=f.B+lift,C=f.C+lift};
            }
        }
        if(shape==Design.Pond)PondWater(triangles,scale);
        if(shape==Design.Well)WellPailWater(triangles,scale);
        if(shape==Design.Stable)StablePailWater(triangles,scale);
        int forwardDepth=shape switch {
            Design.MapDungeonTimber=>5,
            Design.MapDungeonBell=>10,
            Design.Sprinkler or Design.EnrichedSprinkler or Design.NozzleSprinkler=>1,
            Design.QualitySprinkler or Design.IridiumSprinkler=>2,
            Design.MapGlassEdging=>BorderRise, Design.Mill=>2, Design.MapHutchBars=>2, Design.MapHutchLamp=>6,
            Design.Pond=>1, Design.DeluxeCoop or Design.MapMuseum=>3, Design.MiniFridge when turn>0=>5, _=>0
        };
        return new(triangles.ToArray(),width,height,depth,RaisedParts(shape) || TownStreet.Fixture(shape) || TownStreet.Building(shape),
            forwardDepth:forwardDepth,signedContacts:shape==Design.MapMineHatch,
            separateShadowParts:Room(shape)?.Raised==true || shape==Design.MapFishShop || FarmKitchen.Model(shape) || shape is Design.Smoker or Design.CookoutFire || TownStreet.Fixture(shape) || TownStreet.Building(shape) || shape==Design.MapMarketVan || HutchHardware.Model(shape) || GlassRoomArt.Model(shape) || MeasuredCraftable(shape) || PetBowlModel(shape) || shape is Design.Shed or Design.Coop or Design.BigCoop or Design.DeluxeCoop or Design.Mailbox or Design.Well or Design.Mill or Design.Stable or Design.Hutch or Design.ShippingBin or Design.GoldClock or Design.Hut or Design.MapDungeonTimber or Design.MapDungeonBell or Design.MapDungeonLadder or Design.MapSewerGrate or Design.MapGuildShelf or Design.MapFieldTable or Design.MapFieldDesk or Design.MapRailWestArch or Design.MapRailEastArch or Design.MapStationCanopy or Design.MapStationChair
            or Design.MapClinicCurtain or Design.MapClinicCurtainSide
            or Design.MapScienceTable or Design.MapScienceSeat
            or Design.MapGlassRear or Design.MapGlassLeft or Design.MapGlassRight or Design.MapGlassShelf
            or Design.MapPamHouse or Design.MapTheater or Design.MapLimousine or Design.MapTradeForge or Design.MapTradeAnvil or Design.MapTradeTable or Design.MapTradeTank
            or Design.MapIceDome or Design.MapIceMerchant or Design.MapIceStand
            or Design.MapFlowerStall or Design.MapFlowerBanquet or Design.MapFlowerPicnic
            or Design.MapAnimalTrough or Design.MapAnimalAutoTrough or Design.MapAnimalBasin or Design.MapAnimalPen
            or Design.MapClinicBed or Design.RoomShortAisle or Design.RoomLongAisle or Design.RoomLowAisle or Design.RoomSingleAisle or Design.MapShopShelf or Design.MapClinicSeat or Design.MapCenterHearth or Design.MapCenterTank
            or Design.MapCenterBoiler or Design.MapCenterPipe or Design.MapCenterFloorPipe or Design.StoneFireplace);
    }
}
