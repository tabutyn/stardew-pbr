using System.Numerics;

namespace StardewPBR;

// The art and tint use identical source texel coordinates. Hit testing
// recovers the plan position from that same texel's reconstructed height.
internal static class TerrainOverlay
{
    internal static (uint[] Art,uint[] Tint) Build(Scene scene)
    {
        var rgb=scene.Frame.Rgb;
        var art=new uint[scene.W*scene.H];
        var tint=new uint[art.Length];
        var calibration=scene.Frame.Reconstruction;
        for(int i=0;i<art.Length;i++)
        {
            int x=i%scene.W,y=i/scene.W,p=i*3;
            art[i]=0xff000000u|rgb[p]|((uint)rgb[p+1]<<8)|((uint)rgb[p+2]<<16);
            if(scene.Terrain?.OrbitBackdropAt(x,y)==true)continue;
            if(scene.Ground[i] || scene.Terrain?.IsFace(i)==true || scene.CliffFace(i))
                tint[i]=ElevationScale.Color(Height(scene,i)*calibration.ZScale);
        }
        return (art,tint);
    }

    internal static Vector3? Pick(Scene scene,int x,int y)
    {
        if((uint)x>=scene.W || (uint)y>=scene.H || scene.Terrain?.OrbitBackdropAt(x,y)==true)return null;
        float z=Height(scene,y*scene.W+x);
        return new(x+.5f,y+.5f+z,z);
    }

    static float Height(Scene scene,int i)=>scene.CliffFace(i) || scene.Terrain==null
        ?scene.Height[i]:scene.Terrain.Height(i);
}
