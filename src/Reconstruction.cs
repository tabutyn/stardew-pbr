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

    // Screen span is horizontal run plus the stored rise for a south-
    // facing flight. For 60 degrees at the 30 degree art pitch, the
    // stored rise is three quarters of that span.
    internal float StairRise(float span)=>span*.75f;
}
