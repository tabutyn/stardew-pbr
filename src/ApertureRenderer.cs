using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace StardewPBR;

// Only the centre view runs the game, lighting and reflections. The sixteen
// off-axis views all sample that same texture through one shared depth mesh.
internal sealed class ApertureRenderer : IDisposable
{
    const ColorWriteChannels Rgb = ColorWriteChannels.Red | ColorWriteChannels.Green | ColorWriteChannels.Blue;
    // Stardew uses world alpha at dusk. Ignore it when reconstructing the
    // off-axis views and preserve it when writing the final RGB average.
    readonly BlendState opaque = new() { ColorWriteChannels = Rgb };
    readonly BlendState average = new()
    {
        ColorWriteChannels = Rgb,
        ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.InverseSourceAlpha
    };
    readonly BlendState add = new()
    {
        ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.One,
        AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.One
    };
    readonly VertexDeclaration layout = new(
        new VertexElement(0,VertexElementFormat.Vector3,VertexElementUsage.Position,0),
        new VertexElement(12,VertexElementFormat.Vector2,VertexElementUsage.TextureCoordinate,0),
        new VertexElement(20,VertexElementFormat.Color,VertexElementUsage.Color,0));
    readonly ApertureMap map;
    bool needsUpload;
    readonly GraphicsDevice device;
    readonly BasicEffect effect;
    readonly RenderTarget2D source, atlas, mean;
    readonly VertexPositionTexture[] screen, resolve;
    readonly VertexPositionTexture[] tiles = new VertexPositionTexture[CameraFocus.Views*6];
    readonly Matrix projection;
    readonly int width, height;
    DynamicVertexBuffer? vertices;
    IndexBuffer? indices;

    public ApertureRenderer(GraphicsDevice device, int width, int height)
    {
        this.device = device;
        this.width = width;
        this.height = height;
        map = new ApertureMap(width,height);
        effect = new BasicEffect(device) { TextureEnabled = true };
        projection = Matrix.CreateOrthographicOffCenter(0,width,height,0,0,-1);
        screen = new VertexPositionTexture[]
        {
            new(Vector3.Zero,Vector2.Zero), new(new(width,0,0),Vector2.UnitX),
            new(new(0,height,0),Vector2.UnitY), new(new(width,height,0),Vector2.One)
        };
        try
        {
            // A single atlas lets the GPU project all sixteen views against
            // one depth buffer without switching targets between cameras.
            int w=Math.Max(2,(width+2)/3),h=Math.Max(2,(height+2)/3);
            source = new RenderTarget2D(device,(width+1)/2,(height+1)/2);
            atlas = new RenderTarget2D(device,CameraFocus.Side*w,CameraFocus.Side*h,false,SurfaceFormat.Color,DepthFormat.Depth24);
            // Integrate a 2x2 neighbourhood inside each view at the same
            // time as the lens average. Point samples on a thin ring can
            // split a bright rail into two lines. Sampling halfway between
            // texels gives each camera a finite footprint in one lookup.
            mean = new RenderTarget2D(device,w-1,h-1,false,SurfaceFormat.HalfVector4,DepthFormat.None);
            var size = new Vector2(w,h);
            var half = new Vector2(.5f);
            resolve = new VertexPositionTexture[screen.Length];
            for (int i=0; i<screen.Length; i++)
            {
                // Undo the half-texel inset on the final upsample.
                var p = screen[i];
                resolve[i] = new(p.Position,(p.TextureCoordinate*size-half)/(size-Vector2.One));
            }
            int[] order={0,1,2,2,1,3};
            for (int i=0; i<tiles.Length; i++)
            {
                int tile=i/6;
                var p=screen[order[i%6]];
                var corner = new Vector2(tile%CameraFocus.Side,tile/CameraFocus.Side);
                var uv = (half+p.TextureCoordinate*(size-Vector2.One))/size;
                tiles[i]=new(p.Position,(uv+corner)/CameraFocus.Side);
            }
        }
        catch { Dispose(); throw; }
    }

    public bool Matches(RenderTarget2D world) =>
        world.GraphicsDevice == device && world.Width == width && world.Height == height
        && !source.IsContentLost && !atlas.IsContentLost && !mean.IsContentLost && !source.IsDisposed && !atlas.IsDisposed && !mean.IsDisposed;

    // Called on a CPU worker after the current pose has been rasterized.
    // Only Apply accesses MonoGame, after the worker has joined. Keep the
    // upload pending even when a menu/target change skips the world pass.
    internal void Prepare(Scene scene,Cutout[] actors,FocusView view,ActorCoverage coverage)
    {
        needsUpload|=map.Update(scene,actors,view,coverage);
    }

    void Upload()
    {
        if (vertices == null || vertices.VertexCount < map.Count)
        {
            vertices?.Dispose();
            indices?.Dispose();
            int capacity = map.Vertices.Length;
            vertices = new DynamicVertexBuffer(device,layout,capacity,BufferUsage.WriteOnly);
            var data = new int[capacity / 4 * 6];
            for (int i=0,j=0; i<capacity; i+=4)
            {
                data[j++]=i; data[j++]=i+1; data[j++]=i+2;
                data[j++]=i+2; data[j++]=i+1; data[j++]=i+3;
            }
            indices = new IndexBuffer(device,IndexElementSize.ThirtyTwoBits,data.Length,BufferUsage.WriteOnly);
            indices.SetData(data);
        }
        vertices.SetData(map.Vertices,0,map.Count,SetDataOptions.Discard);
    }

    public void Apply(RenderTarget2D world, Scene scene, Cutout[] actors, FocusView view, bool square = false, float strength = 1,
        ActorCoverage? coverage = null)
    {
        needsUpload|=map.Update(scene,actors,view,coverage);
        Apply(world,scene.Frame.Reconstruction,square,strength);
    }

    internal void ApplyPlane(RenderTarget2D world,float focus)
    {
        needsUpload|=map.UpdatePlane(focus);
        Apply(world,Reconstruction.Game,false,1);
    }

    internal void ApplyMenu(RenderTarget2D screen,MenuRelief menu,float focus,float strength)
    {
        needsUpload|=map.UpdateMenu(menu,focus);
        if(map.Range>48)Apply(screen,default,false,.8f*strength);
    }

    void Apply(RenderTarget2D world,Reconstruction reconstruction,bool square,float strength)
    {
        var viewport = device.Viewport;
        var scissor = device.ScissorRectangle;
        var blend = device.BlendState;
        var sampler = device.SamplerStates[0];
        var raster = device.RasterizerState;
        var depth = device.DepthStencilState;
        var texture = device.Textures[0];
        var oldIndices = device.Indices;
        try
        {
            if (needsUpload)
            {
                Upload();
                needsUpload=false;
            }
            device.RasterizerState = RasterizerState.CullNone;
            var ortho = Matrix.CreateOrthographicOffCenter(0,width,height,0,-map.Range-1,map.Range+1);
            // Downsample live RGB once and give the view samples a
            // clean alpha channel before applying the lens weights.
            device.SetRenderTarget(source);
            device.BlendState = BlendState.Opaque;
            device.Clear(Color.Black);
            Combine(world,1,opaque);
            device.SetRenderTarget(atlas);
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.Default;
            device.Clear(Color.Transparent);
            effect.VertexColorEnabled = true;
            effect.Alpha = 1;
            device.SetVertexBuffer(vertices);
            device.Indices = indices;
            effect.Texture = source;
            int w=atlas.Width/CameraFocus.Side,h=atlas.Height/CameraFocus.Side;
            for (int i=0; i<CameraFocus.Views; i++)
            {
                var slope = CameraFocus.Slope(i,square,reconstruction);
                var shear = Matrix.Identity;
                shear.M31 = slope.X;
                shear.M32 = slope.Y;
                device.Viewport = new Viewport(i%CameraFocus.Side*w,i/CameraFocus.Side*h,w,h);
                effect.Projection = shear * ortho;
                effect.CurrentTechnique.Passes[0].Apply();
                device.DrawIndexedPrimitives(PrimitiveType.TriangleList,0,0,map.Count/2);
            }
            // Average corresponding samples from all sixteen tiles in one
            // draw. Keep premultiplied coverage so a defocused silhouette
            // can partially obscure the sharp image on the focal plane.
            device.SetRenderTarget(mean);
            device.Clear(Color.Transparent);
            Combine(atlas,1f / CameraFocus.Views,add);
            device.SetRenderTarget(world);
            Combine(mean,strength,average);
        }
        finally
        {
            device.SetRenderTarget(world);
            device.Viewport = viewport;
            device.ScissorRectangle = scissor;
            device.SetVertexBuffer(null);
            device.Indices = oldIndices;
            device.Textures[0] = texture;
            device.SamplerStates[0] = sampler;
            device.BlendState = blend;
            device.RasterizerState = raster;
            device.DepthStencilState = depth;
            effect.Texture = null;
        }
    }

    void Combine(Texture2D source, float weight, BlendState blend)
    {
        device.DepthStencilState = DepthStencilState.None;
        device.SamplerStates[0] = SamplerState.LinearClamp;
        device.BlendState = blend;
        effect.VertexColorEnabled = false;
        effect.Texture = source;
        effect.Projection = projection;
        effect.Alpha = weight;
        effect.CurrentTechnique.Passes[0].Apply();
        if (source == atlas)
            device.DrawUserPrimitives(PrimitiveType.TriangleList,tiles,0,CameraFocus.Views*2);
        else device.DrawUserPrimitives(PrimitiveType.TriangleStrip,source==mean ? resolve : screen,0,2);
    }

    public void Dispose()
    {
        effect.Dispose();
        vertices?.Dispose();
        indices?.Dispose();
        layout.Dispose();
        source?.Dispose();
        add.Dispose();
        opaque.Dispose();
        average.Dispose();
        atlas?.Dispose();
        mean?.Dispose();
    }
}
