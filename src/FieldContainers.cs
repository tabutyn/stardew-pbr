using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    static bool AuthoredContainer(Design shape)=>ContainerShell(shape).Width>0;

    static (int Width,int Depth) ContainerShell(Design shape)=>shape switch {
        Design.GardenPlanter or Design.FlowerTub or Design.EmptyFlowerTub or Design.StorageBarrel=>(16,12),
        Design.DriedSunflowers=>(15,11), Design.ObsidianVase=>(15,10),
        Design.DecorativePitcher=>(16,10), Design.Bongo=>(11,9), _=>default
    };

    void ContainerGeometry(Design shape)
    {
        switch(shape)
        {
            case Design.GardenPlanter:
                Turn(8,5.9f,7.95f,5.85f,32,(0,.68f),(.85f,.72f),(6.45f,.97f),(7.3f,1));
                Box(1.65f,14.35f,1.05f,10.55f,6.95f,7.65f);
                Box(.25f,1.65f,.65f,11.55f,6.45f,8.7f);
                Box(14.35f,15.75f,.65f,11.55f,6.45f,8.7f);
                Box(1.65f,14.35f,0,1.3f,6.45f,8.7f);
                Box(1.65f,14.35f,10.55f,11.9f,6.45f,8.7f);
                break;
            case Design.FlowerTub:
            case Design.EmptyFlowerTub:
                CornerBody(.45f,15.55f,0,11.55f,0,3.1f,2.6f,1.45f,3);
                Turn(8,6,8,5.9f,24,(2.25f,.93f),(3.6f,.97f),(4.7f,1),
                    (7.75f,.96f),(9.8f,.88f),(9.8f,.68f),(8.2f,.59f));
                if(shape==Design.FlowerTub)
                {
                    FloralStem(7.25f,6.1f,8.1f,2.75f,7.6f,23.05f,2.65f);
                    FloralStem(8,6.15f,8.1f,9.35f,7.25f,23.25f,2.8f);
                    FloralStem(8.55f,5.5f,8.15f,12.55f,5.85f,18.35f,3.05f);
                    FloralStem(7.65f,5.05f,8.2f,5.2f,3.7f,15.6f,2.35f);
                    FloralStem(8.2f,5.15f,8.2f,10.2f,3.4f,19.3f,2.4f);
                    Turn(7.95f,5.95f,7.95f,4.85f,18,(8.4f,.79f),(11.75f,1),(15.75f,.77f));
                }
                break;
            case Design.DriedSunflowers:
                CornerBody(2.1f,12.9f,0,10,0,2.3f,2.25f,1.45f,3);
                Turn(7.5f,5.4f,6.25f,5.05f,20,(1.75f,.86f),(6.5f,1),
                    (10.5f,.92f),(12,.80f),(12,.62f),(10.9f,.55f));
                FloralStem(7.1f,5.2f,10.4f,4.05f,6.85f,23.05f,3.3f);
                FloralStem(7.6f,5.6f,10.4f,10.9f,5.1f,21.0f,3.45f);
                FloralStem(8.1f,5.5f,10.4f,11.3f,4.15f,14.85f,3.15f);
                Roof(3.6f,6.05f,13.1f,(.35f,16.5f),(3.4f,18.4f),(7.75f,15.85f));
                Roof(4.25f,6.8f,12.6f,(7.45f,15.75f),(11.7f,17.2f),(14.3f,14.3f));
                break;
            case Design.ObsidianVase:
                CornerBody(2.1f,12.9f,0,9.45f,0,2.8f,1.8f,1.1f,3,.94f);
                Turn(7.5f,5.0f,6.25f,4.7f,24,(2.25f,.96f),(4.2f,1),
                    (6.85f,.64f),(9.65f,.68f),(11.25f,.84f),(12.7f,.73f),
                    (14.0f,.79f),(16.0f,.94f),(17.65f,.91f),(17.65f,.59f),(14.5f,.54f));
                LoopHandle(4.8f,.72f,(3.6f,11.6f),(1.45f,10.85f),(.8f,9.55f),(1.15f,8.3f),(3.85f,7.9f));
                LoopHandle(4.8f,.72f,(11.4f,11.6f),(13.55f,10.85f),(14.2f,9.55f),(13.85f,8.3f),(11.15f,7.9f));
                break;
            case Design.DecorativePitcher:
                CornerBody(.2f,15.8f,0,9.8f,0,4.0f,1.05f,1.1f,1);
                Turn(8,4.9f,6.0f,4.55f,24,(3.2f,.82f),(5.1f,.97f),(8.25f,.9f),
                    (10.7f,.72f),(12.1f,.76f),(14.5f,.78f),(17.8f,.85f),(17.8f,1),(18.1f,1),(18.1f,.68f),(16.8f,.66f));
                LoopHandle(4.6f,.84f,(4.3f,13.1f),(1.7f,13.8f),(.91f,12.7f),(1.1f,10.85f),(2.65f,9.45f),(4.3f,9.7f));
                Roof(3.55f,6.55f,16.1f,(11.65f,18.1f),(15.65f,18.1f),(15.85f,16.6f));
                break;
            case Design.Bongo:
                CornerBody(2,9,0,8.5f,0,2.65f,1.75f,1.2f,3,.92f);
                Turn(5.5f,4.25f,5.45f,4.2f,24,(2.2f,.75f),(5.65f,.83f),
                    (9.35f,.75f),(11.8f,1),(13.05f,1),(15.35f,.91f),(15.35f,.77f),(14.95f,.76f));
                break;
            case Design.StorageBarrel:
                // Native 174 is a tank with a two-elbow pipe, despite
                // its registry name. Rows 1..10 sit above the tank.
                PipeTank(10.5f);
                Turn(8,5,2.63f,2.1f,20,(10,1),(18.85f,1),(19.8f,.6f));
                DisplayRod(P(7,5,19.32f),P(13.3f,5,19.32f),1.49f,1.49f,20);
                Turn(13.3f,5,2.65f,2,20,(19,1),(23,.94f),(23,.53f),(21.75f,.5f));
                break;
        }
    }

    // The two stock pipe tanks share the same fifteen-column
    // section and nine-row end cap. Only the body height differs.
    void PipeTank(float height)
    {
        CornerBody(0,16,0,9.5f,0,height,6.25f,4.7f,10);
    }

    void FloralStem(float x,float depth,float bottom,float bloomX,float bloomD,float top,float petal)
    {
        int first=faces.Count;
        Box(x-.36f,x+.36f,depth-.42f,depth+.42f,bottom,top);
        Vector3 Lean(Vector3 v)
        {
            float t=(v.Z-bottom)/(top-bottom);
            return v+P((bloomX-x)*t,(bloomD-depth)*t,0);
        }
        for(int i=first;i<faces.Count;i++)
        {
            var (a,b,c,normal)=faces[i];
            faces[i]=(Lean(a),Lean(b),Lean(c),normal);
        }
        first=faces.Count;
        Turn(bloomX,bloomD,petal,petal*.75f,12,(top-1.25f,.61f),(top-.3f,1),
            (top+.7f,.94f),(top+1.1f,.67f));
        var center=P(bloomX,bloomD,top);
        var rotation=Matrix4x4.CreateRotationX(-MathF.PI*.32f);
        Vector3 Tilt(Vector3 v)=>Vector3.Transform(v-center,rotation)+center;
        for(int i=first;i<faces.Count;i++)
        {
            var (a,b,c,normal)=faces[i];
            faces[i]=(Tilt(a),Tilt(b),Tilt(c),Vector3.TransformNormal(normal,rotation));
        }
    }

    void LoopHandle(float depth,float radius,params (float X,float Z)[] path)
    {
        const int sides=10;
        Vector3 At(int index,int step)
        {
            var before=path[Math.Max(0,index-1)];
            var after=path[Math.Min(path.Length-1,index+1)];
            var axis=Vector2.Normalize(new(after.X-before.X,after.Z-before.Z));
            float angle=step*MathF.Tau/sides;
            float offset=radius*MathF.Sin(angle);
            return P(path[index].X-axis.Y*offset,depth+radius*MathF.Cos(angle),path[index].Z+axis.X*offset);
        }
        int last=path.Length-1;
        var start=P(path[0].X,depth,path[0].Z);
        var end=P(path[last].X,depth,path[last].Z);
        var startNormal=start-P(path[1].X,depth,path[1].Z);
        var endNormal=end-P(path[last-1].X,depth,path[last-1].Z);
        for(int step=0;step<sides;step++)
        {
            for(int i=1;i<path.Length;i++)
            {
                var a=At(i-1,step);
                var b=At(i-1,step+1);
                var c=At(i,step+1);
                var d=At(i,step);
                var mid=P((path[i-1].X+path[i].X)*.5f,depth,(path[i-1].Z+path[i].Z)*.5f);
                Quad(a,b,c,d,(a+b+c+d)*.25f-mid);
            }
            Tri(start,At(0,step),At(0,step+1),startNormal);
            Tri(end,At(last,step),At(last,step+1),endNormal);
        }
    }
}
