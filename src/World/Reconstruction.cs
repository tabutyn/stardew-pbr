using System.Numerics;

namespace StardewPBR;

// Capture and persisted notes use sprite coordinates (X, Y-Z). Keep the
// horizontal map grid and convert its Z unit to physical space at the
// camera, lighting and measurement boundaries.
internal readonly record struct Reconstruction(bool Calibrated)
{
    internal static Reconstruction Game=>new(true);
    internal float Pitch=>Calibrated?30:45;
    internal float ZScale=>Calibrated?.57735026919f:1;
    internal float ScreenStretch=>Calibrated?2:1.41421356237f;
    internal Vector3 Physical(Vector3 p)=>new(p.X,p.Y,p.Z*ZScale);
    internal Vector3 Stored(Vector3 p)=>new(p.X,p.Y,p.Z/ZScale);
    internal Vector3 Normal(Vector3 n)=>Calibrated && n!=Vector3.Zero
        ?Vector3.Normalize(new Vector3(n.X,n.Y,n.Z/ZScale)):n;
    internal float ProjectedRadius=>Calibrated?2:1.415f;
    internal Vector3 Eye=>Calibrated?new(0,.86602540378f,.5f):new(0,.70710678118f,.70710678118f);

    // A south-facing flight projects to run + stored rise. At 45°
    // the horizontal run equals the physical (scaled) rise.
    internal float StairRise(float span)=>span/(1+ZScale);

    // The native rock course spans about 60 rows from turf to soil.
    // Use one datum for a whole storey, not one per painted boulder.
    internal int CliffRise=>(int)MathF.Round(WalkLevels.Rise/
        (1+ZScale/MathF.Tan(80*MathF.PI/180)));

    // The sprite camera doubles screen Y to preserve the native artwork.
    // Ease that correction away when inspecting physical side profiles.
    internal float PreviewStretch(float yawCos,float pitchCos)
    {
        if(!Calibrated)return ScreenStretch;
        float align=MathF.Max(0,yawCos)*MathF.Min(1,pitchCos/Eye.Y);
        return 1+(ScreenStretch-1)*align*align;
    }
}
