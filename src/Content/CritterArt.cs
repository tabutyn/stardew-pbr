using System.Numerics;

namespace StardewPBR;

internal static class CritterArt
{
    internal enum Body { Bird, Mammal, Squirrel, SquirrelClimb, Frog, Crab, Butterfly }
    internal readonly record struct Frame(int X,int Y,int Width,int Height);
    internal readonly record struct Pose(Frame Art,Vector2 Center,int FootX,int FootY,ActorProfile Profile);

    internal static Pose At(Body body,Frame frame,Vector2 position,float drawOffset)
    {
        var (dx,dy,footY,profile)=body switch
        {
            Body.Mammal=>(0f,-16f,0f,ActorProfile.Rounded),
            Body.SquirrelClimb=>(24f,0f,14f,ActorProfile.Rounded),
            Body.Squirrel=>(0f,0f,14f,ActorProfile.Rounded),
            Body.Frog=>(8f,3f,11f,ActorProfile.Rounded),
            Body.Crab=>(9f,4f,13f,ActorProfile.Armored),
            Body.Butterfly=>(-8f,-24f,0f,ActorProfile.Insect),
            _=>(0f,-16f,0f,ActorProfile.Winged)
        };
        return new(frame,position+new Vector2(dx,dy+drawOffset),(int)MathF.Round(position.X+dx),
            (int)MathF.Round(position.Y+footY),profile);
    }

    internal static bool ParrotAtlas(string? name)=>name!=null &&
        (name.Equals("LooseSprites/parrots",StringComparison.OrdinalIgnoreCase) ||
         name.Equals(@"LooseSprites\parrots",StringComparison.OrdinalIgnoreCase));

    internal static Pose Parrot(Frame frame,Vector2 draw,Vector2 shadow)=>
        new(frame,draw+new Vector2(frame.Width*.5f-12,frame.Height*.5f-20),
            (int)MathF.Round(shadow.X),(int)MathF.Round(shadow.Y),ActorProfile.Winged);

    internal static bool AtlasFrame(Vector2 uv,Vector2 span,out Frame frame)
    {
        const float inset=.006f;
        var origin=Vector2.Min(uv,uv+span);
        var size=Vector2.Abs(span);
        int x=(int)MathF.Round(origin.X),y=(int)MathF.Round(origin.Y);
        int w=(int)MathF.Round(size.X),h=(int)MathF.Round(size.Y);
        frame=new(x,y,w,h);
        return x>=0 && y>=0 && w is >=8 and <=64 && h is >=8 and <=64 &&
            MathF.Abs(origin.X-x)<=inset && MathF.Abs(origin.Y-y)<=inset &&
            MathF.Abs(size.X-w)<=inset && MathF.Abs(size.Y-h)<=inset;
    }

    // The frame resolves species sharing the same texture. The native
    // draw centre distinguishes adjacent animals in the same animation.
    internal static float Match(Pose pose,Frame frame,Vector2 center)
    {
        if(pose.Art!=frame)return float.PositiveInfinity;
        float distance=Vector2.DistanceSquared(pose.Center,center);
        return distance<=1?distance:float.PositiveInfinity;
    }
}
