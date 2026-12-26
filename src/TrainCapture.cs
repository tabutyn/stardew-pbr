using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace StardewPBR;

// The game submits a body, running gear and several overlays for each
// carriage. Reassemble those layers into the current pose as it moves.
internal sealed class TrainCapture
{
    const int Width=128,Height=64;
    readonly List<Capture.Quad> carriages=new();
    readonly Dictionary<Design,Structure> templates=new();
    readonly Dictionary<(Design Model,int Silhouette),(byte[] Mask,Structure Mesh)> meshes=new();
    readonly record struct ArtKey(Capture.Quad Relative);
    readonly List<ArtKey> layers=new();
    readonly Dictionary<(Design Model,int Layers),List<(ArtKey[] Key,PropShape Shape)>> painted=new();

    internal static bool Atlas(string name) =>
        name.Equals("LooseSprites/Cursors",StringComparison.OrdinalIgnoreCase) ||
        name.Equals(@"LooseSprites\Cursors",StringComparison.OrdinalIgnoreCase);

    internal static bool Source(Vector2 uv,Vector2 span)
    {
        var low=Vector2.Min(uv,uv+span);
        var high=Vector2.Max(uv,uv+span);
        return low.X>=191.99f && high.X<=704.01f &&
               low.Y>=511.99f && high.Y<=640.01f;
    }

    static Design Model(Capture.Quad quad)
    {
        if(!Atlas(quad.Texture.Name??"") ||
           Math.Abs(quad.Right.X-Width)>.01f || Math.Abs(quad.Down.Y-57)>.01f ||
           Math.Abs(quad.Right.Y)>.01f || Math.Abs(quad.Down.X)>.01f ||
           Math.Abs(quad.Uv.Y-512)>.01f)return Design.None;
        return (int)MathF.Round(quad.Uv.X) switch {
            192 or 320=>Design.TrainFreight,448=>Design.TrainPassenger,576=>Design.TrainEngine,
            _=>Design.None
        };
    }

    internal void Collect(List<Capture.Quad> draws,Func<Texture2D,Color[]> pixels,List<Cutout> output)
    {
        carriages.Clear();
        foreach(var q in draws)
        {
            var model=Model(q);
            if(model!=Design.None && !carriages.Exists(prior=>prior.Origin==q.Origin))
                carriages.Add(q);
        }
        foreach(var body in carriages)
        {
            var model=Model(body);
            int left=(int)MathF.Round(body.Origin.X),top=(int)MathF.Round(body.Origin.Y);
            var root=new Vector2(left,top);
            layers.Clear();
            var hash=new HashCode();
            foreach(var q in draws)
            {
                if(q.Texture!=body.Texture || !Source(q.Uv,q.Span))continue;
                var origin=q.Origin-root;
                var low=origin+Vector2.Min(Vector2.Zero,q.Right)+Vector2.Min(Vector2.Zero,q.Down);
                var high=origin+Vector2.Max(Vector2.Zero,q.Right)+Vector2.Max(Vector2.Zero,q.Down);
                if(low.X>=Width || high.X<=0 || low.Y>=Height || high.Y<=0)continue;
                var part=new ArtKey(q with {Origin=origin});
                layers.Add(part);
                hash.Add(part);
            }
            var key=(model,hash.ToHashCode());
            PropShape? prop=null;
            if(painted.TryGetValue(key,out var known))
                foreach(var (signature,shape) in known)
                    if(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(layers).SequenceEqual(signature))
                    {prop=shape;break;}
            if(prop==null)
            {
                var art=new Cutout(Width/2,Height,Width,Height);
                var atlas=pixels(body.Texture);
                foreach(var part in layers)Paint(art,part.Relative,atlas);
                if(art.Top==0)continue;
                prop=PropShape.FromArt(art,model,Mesh(model,art));
                if(painted.Count<96)
                {
                    if(known==null)painted[key]=known=new();
                    known.Add((layers.ToArray(),prop));
                }
            }
            output.Add(prop.Place(left,top));
        }
    }

    Structure Mesh(Design model,Cutout art)
    {
        if(!templates.TryGetValue(model,out var basis))
            templates[model]=basis=Builder.Transport(model,Width,Height);
        var mask=new byte[Width*Height];
        var hash=new HashCode();
        foreach(var (left,right,row) in art.Rows())
        {
            Array.Fill(mask,(byte)1,(Height-row-1)*Width+left,right-left);
            hash.Add((left,right,row));
        }
        var key=(model,hash.ToHashCode());
        if(meshes.TryGetValue(key,out var existing) && mask.AsSpan().SequenceEqual(existing.Mask))
            return existing.Mesh;
        // Normally each carriage has a stable silhouette despite paint
        // and motion. An animated variant cannot grow this cache forever.
        if(meshes.Count>=24)
            return meshes.FirstOrDefault(entry=>entry.Key.Model==model).Value.Mesh??basis;
        var mesh=SpriteSkin.Shape(basis,mask,true);
        meshes[key]=(mask,mesh);
        return mesh;
    }

    static void Paint(Cutout art,Capture.Quad q,Color[] pixels)
    {
        if(pixels.Length==0)return;
        var a=q.Origin;
        var r=q.Right;var d=q.Down;
        float determinant=r.X*d.Y-r.Y*d.X;
        if(Math.Abs(determinant)<.001f)return;
        var lo=a+Vector2.Min(Vector2.Zero,r)+Vector2.Min(Vector2.Zero,d);
        var hi=a+Vector2.Max(Vector2.Zero,r)+Vector2.Max(Vector2.Zero,d);
        int l=Math.Max(0,(int)MathF.Floor(lo.X)),right=Math.Min(Width,(int)MathF.Ceiling(hi.X));
        int t=Math.Max(0,(int)MathF.Floor(lo.Y)),bottom=Math.Min(Height,(int)MathF.Ceiling(hi.Y));
        var tint=q.Tint;
        for(int y=t;y<bottom;y++)
        for(int x=l;x<right;x++)
        {
            float dx=x+.5f-a.X,dy=y+.5f-a.Y;
            float u=(dx*d.Y-dy*d.X)/determinant,v=(dy*r.X-dx*r.Y)/determinant;
            if(u<0 || u>=1 || v<0 || v>=1)continue;
            int tx=(int)(q.Uv.X+u*q.Span.X),ty=(int)(q.Uv.Y+v*q.Span.Y);
            if((uint)tx>=q.Texture.Width || (uint)ty>=q.Texture.Height)continue;
            var c=pixels[ty*q.Texture.Width+tx];
            if(c.A<128)continue;
            uint ink=new Color(c.R*tint.R/255,c.G*tint.G/255,c.B*tint.B/255).PackedValue;
            art.Paint(x,y,TransportArt.Over(ink,art.Pixel(x,y),c.A));
        }
    }
}
