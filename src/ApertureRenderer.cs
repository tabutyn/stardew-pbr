using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace StardewPBR;

// Build a half-resolution pyramid, then blend each level back into the
// next larger one. Only a source-resolution map of blend weights crosses
// the bus. All world colour stays on the GPU.
internal sealed class ApertureRenderer : IDisposable
{
    // Stardew's dusk pass leaves a non-opaque alpha channel. Use only
    // RGB for the pyramid. Otherwise every weighted tap re-adds part
    // of the previous image and the corners blow out at sunset.
    const ColorWriteChannels Rgb = ColorWriteChannels.Red | ColorWriteChannels.Green | ColorWriteChannels.Blue;
    readonly BlendState sumRgb = new()
    {
        ColorWriteChannels = Rgb, ColorSourceBlend=Blend.One, ColorDestinationBlend=Blend.One
    };
    readonly BlendState maskAlpha = new() { ColorWriteChannels = ColorWriteChannels.Alpha };
    readonly BlendState mixRgb = new()
    {
        ColorWriteChannels = Rgb, ColorSourceBlend=Blend.SourceAlpha, ColorDestinationBlend=Blend.InverseSourceAlpha
    };
    readonly ApertureMap map;
    readonly Texture2D masks;
    readonly GraphicsDevice device;
    readonly BasicEffect effect;
    readonly List<RenderTarget2D> levels = new();
    readonly VertexPositionColorTexture[] strip = new VertexPositionColorTexture[4];
    readonly int width, height;

    public ApertureRenderer(GraphicsDevice device, int width, int height)
    {
        this.device = device;
        this.width = width;
        this.height = height;
        map = new ApertureMap(width, height);
        effect = new BasicEffect(device)
        {
            TextureEnabled = true, VertexColorEnabled = true,
            Projection = Matrix.CreateOrthographicOffCenter(0, 1, 1, 0, 0, -1)
        };
        try
        {
            // DesktopGL can sample Alpha8 as opaque red. Store actual RGBA
            // with the weight in A so every backend reads the same channel.
            masks = new Texture2D(device, map.Columns, map.Rows * map.Levels);
            for (int i = 0; i < map.Levels; i++)
            {
                int scale = 2 << i;
                levels.Add(new RenderTarget2D(device, (width + scale - 1) / scale,
                    (height + scale - 1) / scale, false, SurfaceFormat.Color,
                    DepthFormat.None, 0, RenderTargetUsage.PreserveContents));
            }
        }
        catch { Dispose(); throw; }
    }

    public bool Matches(RenderTarget2D world) =>
        world.GraphicsDevice == device && world.Width == width && world.Height == height
        && !levels[0].IsContentLost && !levels[0].IsDisposed;

    public void Apply(RenderTarget2D world, Scene scene, Cutout[] actors, FocusView view, float seconds)
    {
        var viewport = device.Viewport;
        var scissor = device.ScissorRectangle;
        var blend = device.BlendState;
        var sampler = device.SamplerStates[0];
        var raster = device.RasterizerState;
        var depth = device.DepthStencilState;
        var texture = device.Textures[0];
        try
        {
            if (map.Update(scene, actors, view, seconds)) masks.SetData(map.Mask);
            device.DepthStencilState = DepthStencilState.None;
            device.RasterizerState = RasterizerState.CullNone;
            device.SamplerStates[0] = SamplerState.LinearClamp;
            Texture2D source = world;
            foreach (var target in levels)
            {
                device.SetRenderTarget(target);
                device.BlendState = BlendState.Opaque;
                device.Clear(Color.Black);
                // Four bilinear taps cover a 4x4 source footprint. A single
                // center tap aliases fine stripes as the camera scrolls or
                // when odd viewport sizes shift the sampling grid.
                for (int tap = 0; tap < 4; tap++)
                {
                    device.BlendState = sumRgb;
                    var offset = new Vector2((tap % 2 == 0 ? -1f : 1f) / source.Width,
                        (tap < 2 ? -1f : 1f) / source.Height);
                    const float weight = .25f;
                    Draw(source, weight, offset, Vector2.One);
                }
                source = target;
            }

            // The current pyramid surface is still bound. Store the weight
            // in its spare alpha channel, then use that alpha to interpolate
            // RGB into the next level. Never overwrite the world's alpha.
            var span = new Vector2(width / 4f / map.Pitch / masks.Width, height / 4f / map.Pitch / masks.Height);
            for (int i = levels.Count - 1; i >= 0; --i)
            {
                device.BlendState = maskAlpha;
                var origin = new Vector2(map.OffsetX / masks.Width, (map.Rows * i + map.OffsetY) / masks.Height);
                Draw(masks, 1, origin, span);
                device.SetRenderTarget(i == 0 ? world : levels[i-1]);
                device.BlendState = mixRgb;
                Draw(levels[i], 1, Vector2.Zero, Vector2.One);
            }
        }
        finally
        {
            device.SetRenderTarget(world);
            device.Viewport = viewport;
            device.ScissorRectangle = scissor;
            device.Textures[0] = texture;
            device.SamplerStates[0] = sampler;
            device.BlendState = blend;
            device.RasterizerState = raster;
            device.DepthStencilState = depth;
        }
    }

    void Draw(Texture2D source, float weight, Vector2 offset, Vector2 span)
    {
        Color tint = Color.White * weight;
        strip[0] = new(new Vector3(0,0,0), tint, offset);
        strip[1] = new(new Vector3(1,0,0), tint, offset + new Vector2(span.X,0));
        strip[2] = new(new Vector3(0,1,0), tint, offset + new Vector2(0,span.Y));
        strip[3] = new(new Vector3(1,1,0), tint, offset + span);
        effect.Texture = source;
        effect.CurrentTechnique.Passes[0].Apply();
        device.DrawUserPrimitives(PrimitiveType.TriangleStrip, strip, 0, 2);
    }

    public void Dispose()
    {
        sumRgb.Dispose();
        masks?.Dispose();
        maskAlpha.Dispose();
        mixRgb.Dispose();
        effect.Dispose();
        foreach (var level in levels) level.Dispose();
    }
}
