using System.Numerics;

namespace StardewPBR;

// Index the actual returns and upright panels of the complete room. A
// cropped capture can contain the foot of a cabinet but omit the header
// above it. Neither a camera change nor an occluder should move its seat.
internal sealed class RoomClearance
{
    readonly record struct Panel(int Back,int Front,float Foot,float Top,bool Rear,bool Bevel);
    readonly Dictionary<int,List<Panel>> columns=new();

    internal RoomClearance(IEnumerable<RoomPiece> pieces)
    {
        foreach(var piece in pieces)
        {
            var shell=piece.Trim is { } trim?piece.Asset.Return(trim):
                piece.Standing?piece.Asset.Upright:null;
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
    }

    internal void Fit(Frame frame,Proxy[] proxies)
    {
        foreach(int id in frame.World.RoomFixtures.Values)
        {
            var p=proxies[id];
            if(p.Mesh is not { } mesh || mesh.WorldFaces.Length==0)continue;
            proxies[id]=Seat(p,mesh,p.Art.X+frame.Area.X,frame.Area.Y);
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
        Vector3 Point(Vector3 v)=>v with {X=minX+(v.X-leftEdge)*across,Y=stop+(v.Y-front)*scale};
        Vector3 Normal(Vector3 v)=>Vector3.Normalize(v with {X=v.X/across,Y=v.Y/scale});
        var faces=mesh.WorldFaces.Select(f=>new Facet(Point(f.A),Point(f.B),Point(f.C),
            Normal(f.Normal),f.CastsShadow)).ToArray();
        // A depth adjustment moves the physical shell only. Keep the
        // painted triangles, cutouts and native contact samples intact.
        var fitted=new Structure(mesh.Faces,mesh.Width,mesh.Height,Math.Max(1,(int)MathF.Ceiling(-limit)),
            raisedParts:true,forwardDepth:Math.Max(0,(int)MathF.Ceiling(stop)),physicalFaces:faces,
            separateShadowParts:mesh.SeparateShadowParts)
        {
            FixtureUV=new(1/across,1/scale,leftEdge-minX/across,front-stop/scale)
        };
        fitted.KeepPaint(mesh);
        return p with {Mesh=fitted,Depth=fitted.RearDepth};
    }
}
