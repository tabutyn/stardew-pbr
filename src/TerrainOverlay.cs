using System.Numerics;

namespace StardewPBR;

internal readonly record struct TerrainHeightRange(float Min,float Max)
{
    internal int Shade(float height)=>Max>Min
        ?(int)MathF.Round(255*Math.Clamp((height-Min)/(Max-Min),0,1)):128;

    internal static uint Gray(int shade)=>0xff000000u|(uint)shade*0x00010101u;
}

internal readonly record struct CliffFaceColumn(float Crest,float Toe,float CrestZ,float ToeZ)
{
    internal float Rise=>CrestZ-ToeZ;

    internal static CliffFaceColumn? Between(float planY,float? crest,float? toe,float zScale)
    {
        if(crest is not float top || toe is not float bottom || !(bottom-top>=2))return null;
        return new(top,bottom,(planY-top)*zScale,(planY-bottom)*zScale);
    }
}

// Both views use identical source texel coordinates. Hit testing recovers
// the plan position from that same texel's reconstructed height.
internal static class TerrainOverlay
{
    internal static (uint[] Art,uint[] Gray,TerrainHeightRange Range) Build(Scene scene,Terrain? solved=null,uint[]? previousArt=null,bool tintSprites=true)
    {
        var rgb=scene.Frame.Rgb;
        var art=previousArt??new uint[scene.W*scene.H];
        var gray=new uint[art.Length];
        for(int i=0;previousArt==null && i<art.Length;i++)
        {
            // The capture keeps map paint from before the foreground
            // draws. This exposes the texture underneath foliage and debris.
            if(scene.Frame.Underlay is { } layers)
            {
                art[i]=layers[i]==0?0:layers[i]|0xff000000u;
                continue;
            }
            if(!scene.Ground[i] && !scene.CliffFace(i))continue;
            int p=i*3;
            art[i]=0xff000000u|rgb[p]|((uint)rgb[p+1]<<8)|((uint)rgb[p+2]<<16);
        }
        var range=DrawHeight(scene,gray,visibleSurfaces:false,solved);
        if(tintSprites && scene.Frame.TerrainSprites is { } sprites)
            Overlay(sprites,scene.Frame.Area,scene.W,scene.H,art,gray);
        return (art,gray,range);
    }

    // Preserve the solved height as the dominant value. Restrict stone
    // colour to the opaque part of a tile, including a broken toe and chips.
    internal static uint Tint(TerrainRole role,int shade,uint ink)
    {
        int luma=ink==0?128:((int)(ink&255)+2*(int)(ink>>8&255)+(int)(ink>>16&255))/4;
        if(role==TerrainRole.Ground)
            return TerrainHeightRange.Gray(Math.Clamp(17+shade*220/255+(luma-96)/8,0,255));
        int light=Math.Clamp(147+shade*109/255+(luma-72)*2/5,122,255);
        int dark=Math.Max(0,light*2/5-22);
        var (r,g,b)=role switch {
            TerrainRole.Crest=>(light,light*82/100,dark),
            TerrainRole.Base=>(dark,light*93/100,light),
            _=>(light*82/100,dark,light)
        };
        return 0xff000000u|(uint)r|((uint)g<<8)|((uint)b<<16);
    }

    static void Overlay(TerrainSpriteMap sprites,MapWindow area,int width,int height,uint[] art,uint[] gray)
    {
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            int i=y*width+x;
            if(gray[i]==0)continue;
            var sprite=sprites.At(area.X+x,area.Y+y,out uint ink);
            var role=sprite?.Role??TerrainRole.Ground;
            gray[i]=Tint(role,(byte)gray[i],ink!=0?ink:art[i]);
        }
    }

    internal static TerrainHeightRange DrawHeight(Scene scene,Span<uint> gray,bool visibleSurfaces,Terrain? solved=null)
    {
        var height=new float[gray.Length];
        float scale=scene.Frame.Reconstruction.ZScale;
        var terrain=solved??scene.Terrain;
        float low=float.PositiveInfinity,high=float.NegativeInfinity;
        for(int i=0;i<height.Length;i++)
        {
            int x=i%scene.W,y=i/scene.W;
            float z=terrain?.OrbitBackdropAt(x,y)==true?float.NaN:
                (visibleSurfaces?scene.Height[i]:
                 scene.Water is { } water && float.IsFinite(water.Bed.Height(i)) && terrain?.Visible(i)==true
                     ?water.Bed.Height(i):Height(scene,terrain,i))*scale;
            height[i]=z;
            if(!float.IsFinite(z))continue;
            low=Math.Min(low,z);
            high=Math.Max(high,z);
        }
        var range=float.IsFinite(low)?new TerrainHeightRange(low,high):default;
        for(int i=0;i<height.Length;i++)
            gray[i]=float.IsFinite(height[i])?TerrainHeightRange.Gray(range.Shade(height[i])):0;
        return range;
    }

    internal static Vector3? Pick(Scene scene,int x,int y)=>Pick(scene,x,y,null);

    internal static Vector3? Pick(Scene scene,int x,int y,Terrain? solved)
    {
        var terrain=solved??scene.Terrain;
        if((uint)x>=scene.W || (uint)y>=scene.H || terrain?.OrbitBackdropAt(x,y)==true)return null;
        float z=Height(scene,terrain,y*scene.W+x);
        return new(x+.5f,y+.5f+z,z);
    }

    static float Height(Scene scene,Terrain? terrain,int i)
    {
        if(terrain==null)return scene.CliffFace(i) || scene.Ground[i]?scene.Height[i]:0;
        if(terrain.Landscape!=null || terrain.Edited(i))return terrain.Height(i);
        if(terrain==scene.Terrain || scene.Terrain?.Edited(i)!=true)
            return scene.CliffFace(i) || scene.Frame.TerrainReview &&
                scene.Frame.Sprites[scene.Frame.Owner[i]].Kind==Kind.Ledge?scene.Height[i]:terrain.Height(i);
        if(terrain.IsFace(i))return terrain.Height(i);
        var proxy=scene.Proxies[scene.Frame.Owner[i]];
        if(!scene.Frame.SeparateFarmCliffs || proxy.Form is not (Form.Cliff or Form.Plateau))return terrain.Height(i);
        return proxy.Intersect(i%scene.W+.5f,i/scene.W+.5f).Z+scene.Support(proxy);
    }
}
