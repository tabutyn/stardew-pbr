using System.Numerics;

namespace StardewPBR;

// Index the actual returns and upright panels of the complete room. A
// cropped capture can contain the foot of a cabinet but omit the header
// above it. Neither a camera change nor an occluder should move its seat.
internal sealed class RoomClearance
{
    readonly record struct Panel(int Back,int Front,float Foot,float Top,bool Rear,bool Bevel);
    readonly Dictionary<int,List<Panel>> columns=new();
    readonly Dictionary<RoomFixture,int> shifts=new();

    internal RoomClearance(IEnumerable<RoomPiece> pieces,IReadOnlyDictionary<RoomFixture,RoomFixture>? supports=null)
    {
        var fixtures=new Dictionary<RoomFixture,(int Right,int Foot)>();
        foreach(var piece in pieces)
        {
            if(piece.Fixture is { } key)
            {
                var bounds=fixtures.GetValueOrDefault(key);
                fixtures[key]=(Math.Max(bounds.Right,(piece.X+1)*16),Math.Max(bounds.Foot,(piece.Y+1)*16));
            }
            var shell=piece.Trim is { } trim?piece.Asset.Return(trim):
                piece.Standing?piece.Panel:null;
            if(shell==null || shell.WorldFaces.Length==0)continue;
            int level=piece.Level,origin=16*(piece.Y+1)+level-shell.RearDepth;
            bool rear=piece.Standing || piece.Trim?.Rear==true;
            bool corner=piece.Trim?.Timber!=null && RoomPerimeter.Bevel(piece.Asset.Key.Tile)!=0;
            for(int u=0;u<shell.Width;u++)
            {
                int x=piece.X*16+u;
                for(int r=0;r<shell.Depth;)
                {
                    float top=shell.Column(u,r);
                    if(top<=0){r++;continue;}
                    float baseZ=shell.Underside(u,r);
                    int start=r++;
                    while(r<shell.Depth && shell.Column(u,r)==top && shell.Underside(u,r)==baseZ)r++;
                    if(!columns.TryGetValue(x,out var spans))columns[x]=spans=new();
                    spans.Add(new(origin+start,origin+r,level+baseZ,level+top,rear,corner));
                }
            }
        }
        // Objects supported by other furniture do not reserve a second
        // place on the floor. Carry the full displacement of their parent,
        // including when the parent is outside the visible crop.
        if(supports!=null)
            foreach(var child in supports.Keys)fixtures.Remove(child);
        Arrange(fixtures);
        if(supports!=null)
            foreach(var (child,parent) in supports)
                if(shifts.TryGetValue(parent,out int move))shifts[child]=move;
    }

    // A row of loose objects can share the spare space at the back of
    // an aisle. Keep rigid dimensions and order, including across wide
    // pieces that span adjacent columns. Use complete map footprints so
    // an offscreen neighbor exerts the same constraint after a pan.
    sealed record Body(RoomFixture Site,int Back,int Front,int Right,bool Loose)
    {
        internal int Min=Loose?-16:0,Max=Loose?16:0;
        internal int Shift=>Math.Clamp(0,Min,Max);
        internal bool Overlaps(Body other)=>Site.Left<other.Right && Right>other.Site.Left;
    }

    void Arrange(Dictionary<RoomFixture,(int Right,int Foot)> fixtures)
    {
        if(!fixtures.Keys.Any(f=>Builder.Room(f.Model)?.Freestanding==true))return;
        var shapes=new Dictionary<Design,Structure>();
        var row=new List<Body>();
        foreach(var (site,(right,foot)) in fixtures.OrderBy(pair=>pair.Value.Foot))
        {
            if(Builder.Room(site.Model) is not {Freestanding:true} p)
            {
                row.Add(new(site,foot-16,foot,right,false));
                continue;
            }
            if(!shapes.TryGetValue(p.Id,out var shell))shapes[p.Id]=shell=Builder.Make(p.Id,p.Width,p.Height,p.Depth);
            var body=new Body(site,foot-p.Depth,foot,right,true);
            for(int u=0;u<p.Width;u++)
            {
                if(!columns.TryGetValue(site.Left+u,out var panels))continue;
                foreach(var wall in panels)
                {
                    if(wall.Front<=body.Back-16 || wall.Back>=foot+16)continue;
                    for(int v=0;v<p.Depth;v++)
                    {
                        if(shell.Column(u,v)<=0 || !shell.BlocksColumn(u,v,wall.Foot+.001f,wall.Top-.001f))continue;
                        if(wall.Front<=body.Back || wall.Rear && wall.Back<foot)
                            body.Min=Math.Max(body.Min,wall.Front-body.Back-v);
                        else body.Max=Math.Min(body.Max,wall.Back-body.Back-v-1);
                    }
                }
            }
            // The empty strip behind a narrow pot or chair belongs
            // to its source rectangle. Only the solid takes up space
            // in an aisle. Wall contacts above use the grid origin.
            body=body with {
                Back=foot+(int)MathF.Floor(shell.Center.Y-shell.Radius.Y),
                Front=foot+(int)MathF.Ceiling(shell.Center.Y+shell.Radius.Y)
            };
            row.Add(body);
        }

        // Bound the backmost legal position, then walk back from the
        // frontmost fixture and displace only the pieces in its way.
        for(int i=0;i<row.Count;i++)
        {
            var a=row[i];
            if(!a.Loose)continue;
            for(int j=0;j<i;j++)
            {
                var b=row[j];
                if(b.Front<=a.Back && b.Min<=b.Max && b.Overlaps(a))a.Min=Math.Max(a.Min,b.Front+b.Min-a.Back);
            }
        }
        for(int i=row.Count-1;i>=0;i--)
        {
            var a=row[i];
            if(!a.Loose)continue;
            for(int j=i+1;j<row.Count;j++)
            {
                var b=row[j];
                if(a.Front<=b.Back && a.Overlaps(b) && b.Min<=b.Max)
                    a.Max=Math.Min(a.Max,b.Back+b.Shift-a.Front);
            }
            if(a.Min<=a.Max && a.Shift!=0)shifts[a.Site]=a.Shift;
        }
    }

    internal void Fit(Frame frame,Proxy[] proxies)
    {
        foreach(var (site,id) in frame.World.RoomFixtures)
        {
            var p=proxies[id];
            if(p.Mesh is not { } mesh || mesh.WorldFaces.Length==0)continue;
            // Fixed dock equipment is carried by the timber rim.
            // The water below the back of the machine is not its seat.
            if(Builder.Room(site.Model)?.Origin is {Dock:true})p=p with {RoomShell=true};
            proxies[id]=shifts.TryGetValue(site,out int move)?
                Transform(p,mesh,1,1,0,move):Seat(p,mesh,p.Art.X+frame.Area.X,frame.Area.Y);
        }
    }

    Proxy Seat(Proxy p,Structure mesh,int left,int offset)
    {
        int level=p.Art.Level+p.Lift;
        float at=p.Front+offset+level;
        float back=mesh.Center.Y-mesh.Radius.Y,front=mesh.Center.Y+mesh.Radius.Y;
        float limit=back,stop=front;
        float leftEdge=mesh.Center.X-mesh.Radius.X,rightEdge=mesh.Center.X+mesh.Radius.X;
        float minX=leftEdge,maxX=rightEdge;
        for(int u=0;u<mesh.Width;u++)
        {
            if(!columns.TryGetValue(left+u,out var spans))continue;
            foreach(var wall in spans)
            {
                if(wall.Back>=at+front || wall.Front<=at+back)continue;
                int a=Math.Max(0,(int)(wall.Back-at)+mesh.RearDepth);
                int b=Math.Min(mesh.Depth,(int)(wall.Front-at)+mesh.RearDepth);
                for(int v=a;v<b;v++)
                {
                    if(mesh.Column(u,v)<=0 || !mesh.BlocksColumn(u,v,wall.Foot-level+.001f,wall.Top-level-.001f))continue;
                    // The diagonal at a corner can run through the end
                    // of a long counter. Set that end back instead of
                    // moving the entire work surface into the aisle.
                    if(wall.Bevel && mesh.Width>=3*16)
                    {
                        if(u<16){minX=Math.Max(minX,u+1);break;}
                        if(u>=mesh.Width-16){maxX=Math.Min(maxX,u);break;}
                    }
                    if(wall.Rear)limit=Math.Max(limit,wall.Front-at);
                    else stop=Math.Min(stop,wall.Back-at);
                    break;
                }
            }
        }
        if(limit==back && stop==front && minX==leftEdge && maxX==rightEdge)return p;

        // A loose object at the back of a work surface can slide
        // towards the room. Keep its footprint, rim and handle intact.
        if(Builder.Room(p.Art.Design)?.Tabletop==true)
        {
            int shift=limit>back?(int)MathF.Ceiling(limit-back):(int)MathF.Floor(stop-front);
            return Transform(p,mesh,1,1,0,shift);
        }

        // Preserve the toe wherever a return leaves enough depth for the
        // cabinet. A bevel across most of the footprint needs a rigid move
        // away from the corner. Never lift the feet to make space.
        float depth=front-back;
        if(depth<=0)return p;
        if(stop-limit<depth*.5f)
        {
            if(stop==front)stop=limit+depth;
            else if(limit==back)limit=stop-depth;
        }
        if(stop<=limit || maxX<=minX || rightEdge<=leftEdge)return p;
        float scale=(stop-limit)/depth;
        float across=(maxX-minX)/(rightEdge-leftEdge);
        return Transform(p,mesh,across,scale,minX-leftEdge*across,stop-front*scale);
    }

    static Proxy Transform(Proxy p,Structure mesh,float across,float scale,float x,float y)
    {
        float limit=(mesh.Center.Y-mesh.Radius.Y)*scale+y;
        float stop=(mesh.Center.Y+mesh.Radius.Y)*scale+y;
        Vector3 Point(Vector3 v)=>v with {X=x+v.X*across,Y=y+v.Y*scale};
        Vector3 Normal(Vector3 v)=>Vector3.Normalize(v with {X=v.X/across,Y=v.Y/scale});
        var faces=mesh.WorldFaces.Select(f=>new Facet(Point(f.A),Point(f.B),Point(f.C),
            Normal(f.Normal),f.CastsShadow)).ToArray();
        // A depth adjustment moves the physical shell only. Keep the
        // painted triangles, cutouts and native contact samples intact.
        var fitted=new Structure(mesh.Faces,mesh.Width,mesh.Height,Math.Max(1,(int)MathF.Ceiling(-limit)),
            raisedParts:true,forwardDepth:Math.Max(0,(int)MathF.Ceiling(stop)),physicalFaces:faces,
            separateShadowParts:mesh.SeparateShadowParts)
        {
            FixtureUV=new(1/across,1/scale,-x/across,-y/scale)
        };
        fitted.KeepPaint(mesh);
        return p with {Mesh=fitted,Depth=fitted.RearDepth};
    }
}
