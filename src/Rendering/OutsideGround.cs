using System.Numerics;

namespace StardewPBR;

// The entry tile registers the interior and the Farm in art pixels.
// The house roof casts into the yard only. Putting it in the indoor
// depth pass would close the cutaway and darken both sides of a window.
internal sealed record OutsideGround(int Width,int Height,Vector4 Transform,Vector4[] Pixels)
{
    internal ModelInstance[] Casters {get;init;}=Array.Empty<ModelInstance>();
    internal Vector4[]? Scenery {get;init;}
    // Room and exterior footprints need not have the same depth.
    // Register the intersections at the two actual foundation edges.
    internal Vector2 Walls {get;init;}
    readonly object gate=new();
    SunPatch? cache;
    Reconstruction lastScale;

    internal sealed record SunPatch(OutsideGround Ground,Vector3 Direction,Vector4[] Texels)
    {
        // Alpha in the ground texture is solar visibility, never metalness.
        // The view may contain trees over the soil. Use the same incident
        // energy and diffuse response for each, before the display transform.
        internal Vector3 Radiance(int i,Sky sky,Vector4 pigment)=>
            SurfaceRadiometry.Bounce(pigment with {W=0},sky.WindowSky+sky.WindowGround*Texels[i].W);

        // The camera looks north through the rear wall. Keep the view
        // aligned across windows and move the sightline with orbit yaw.
        internal Vector3? View(Vector3 point,Vector3 eye,Sky sky,float center)
        {
            if(MathF.Abs(eye.Y)<=.05f || Ground.Scenery is not { } art)return null;
            var t=Ground.Transform;
            float wall=Ground.Walls==default?point.Y+t.Y:eye.Y>0?Ground.Walls.X:Ground.Walls.Y;
            // Look out from just inside the sill. The bottom of the pane
            // frames the near yard and the upper rows reach the tree line.
            float limit=eye.Y>0?wall:1/t.W-wall;
            float reach=Math.Clamp((point.Z-19)*Math.Min(8,limit/26),0,Math.Max(0,limit-2));
            float lateral=(point.X-center)/16-eye.X/Math.Abs(eye.Y);
            int x=(int)MathF.Floor((point.X+t.X+reach*lateral)*t.Z*Ground.Width);
            int y=(int)MathF.Floor((wall-MathF.CopySign(reach,eye.Y))*t.W*Ground.Height);
            if((uint)x>=Ground.Width || (uint)y>=Ground.Height)return null;
            int i=y*Ground.Width+x;
            if(art[i].W<.1f)return null;
            return 255*SurfaceRadiometry.Camera(Radiance(i,sky,art[i]),0);
        }
    }

    internal SunPatch Illuminate(Sky sky,Reconstruction scale,bool shadows)
    {
        var dir=!shadows || sky.WindowGround==default || Casters.Length==0?default:sky.Direction;
        lock(gate)
        {
            // Sub-degree solar motion shares a snapshot. Never mutate a
            // buffer while another camera might still be presenting it.
            if(cache!=null && scale==lastScale && Vector3.DistanceSquared(cache.Direction,dir)<.0001f)return cache;
            lastScale=scale;
            DepthField? shadow=null;
            if(dir!=default)
            {
                shadow=DepthField.Sun(scale,Casters,dir);
                shadow.Software(Casters);
            }
            var samples=new Vector4[Pixels.Length];
            for(int i=0;i<samples.Length;i++)
            {
                float x=(i%Width+.5f)/(Width*Transform.Z);
                float y=(i/Width+.5f)/(Height*Transform.W);
                var c=Pixels[i];
                var rgb=new Vector3(c.X,c.Y,c.Z)+new Vector3(.4f*(1-c.W));
                samples[i]=new(rgb,shadow?.Blocks(new(x,y,0))==true?0:1);
            }
            return cache=new(this,dir,samples);
        }
    }
}
