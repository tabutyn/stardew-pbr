using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    // All carriages use a 128-pixel side elevation. Each has its own
    // roof and running gear, at a consistent height on the track.
    int RailBody(Design design)
    {
        Box(2,126,3,24,5,14);
        if(design==Design.TrainEngine)
        {
            Box(7,52,4,17,13,44);
            Roof(2,17,43,(4,44),(8,47),(48,47),(54,45));
            Boiler(43,120,13,25,9,11);
            Turn(99,13,5,4,16,(34,.8f),(41,.6f),(46,1),(47,1));
            Box(113,120,10,17,33,43);
            foreach(int x in new[]{17,54,76,99})RailWheel(x,7.5f);
            foreach(int x in new[]{111,119})RailWheel(x,4);
        }
        else if(design==Design.TrainPassenger)
        {
            Box(2,126,4,23,12,36);
            Roof(2,24,36,(0,36),(4,40),(123,40),(128,36));
            foreach(int x in new[]{17,47,78,111})RailWheel(x,5);
        }
        else
        {
            Box(2,126,5,22,12,35);
            // The deck sits between the separate top rails. It receives
            // light even when the near rail puts the side in shadow.
            Box(2,126,3,6,35,40);
            Box(2,126,22,24,35,40);
            Box(0,4,3,24,34,40);
            Box(124,128,3,24,34,40);
            foreach(int x in new[]{19,42,86,110})RailWheel(x,5);
        }
        return 25;
    }

    void RailWheel(int x,float radius)
    {
        Wheel(x,0,5,radius);
        Wheel(x,20,25,radius);
    }

    void Boiler(float start,float end,float depth,float z,float radiusY,float radiusZ)
    {
        const int sides=16;
        Vector3 At(float x,int i,float size)
        {
            float angle=i*(MathF.Tau/sides);
            return new(x,-depth+radiusY*MathF.Cos(angle)*size,z+radiusZ*MathF.Sin(angle)*size);
        }
        for(int i=0;i<sides;i++)
        {
            var a=At(start,i,1);var b=At(start,i+1,1);
            var c=At(end-4,i+1,1);var d=At(end-4,i,1);
            var e=At(end,i+1,.72f);var f=At(end,i,.72f);
            var outside=(a+b)*.5f-new Vector3(start,-depth,z);
            Quad(a,b,c,d,outside);
            Quad(d,c,e,f,outside+Vector3.UnitX);
            Tri(new(start,-depth,z),a,b,-Vector3.UnitX);
            Tri(new(end,-depth,z),e,f,Vector3.UnitX);
        }
    }
}
