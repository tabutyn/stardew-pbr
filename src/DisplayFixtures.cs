using System.Numerics;

namespace StardewPBR;

internal static class DisplayArt
{
    internal static bool Model(Design shape)=>shape is >=Design.SkeletonReplica and <=Design.TripodCamera;
    internal static bool Sloth(Design shape)=>shape is Design.SlothHead or Design.SlothRibs or Design.SlothTail;
}

internal sealed partial class Builder
{
    static (int Width,int Depth) DisplayShell(Design shape)=>shape switch {
        Design.SkeletonReplica or Design.RitualMask=> (16,9),
        Design.TripodCamera or Design.StandingGeode=> (16,12),_=> (16,11)
    };

    void DisplayFixture(Design shape)
    {
        switch(shape)
        {
            case Design.SkeletonReplica:HumanSkeleton();break;
            case Design.SlothHead or Design.SlothRibs or Design.SlothTail:SlothReplica(shape);break;
            case Design.StandingGeode:GeodeDisplay();break;
            case Design.RitualMask:MaskDisplay();break;
            case Design.TripodCamera:CameraTripod();break;
        }
    }

    void HumanSkeleton()
    {
        Turn(8,4.75f,7.2f,4.18f,20,(0,.72f),(1.06f,.98f),(2.2f,1),(3.22f,.88f));
        var hip=P(8,4.73f,10.25f);
        var neck=P(8,4.8f,19.9f);
        DisplayRod(P(8,5.5f,2.7f),hip,.69f,.88f);
        DisplayRod(hip,neck,.83f,.88f);
        for(int i=0;i<2;i++)
        {
            float sign=i==0?-1:1;
            var socket=P(8+sign*2.03f,4.7f,10.7f);
            var knee=P(8+sign*2.6f,4.08f,6.65f);
            var toe=P(8+sign*3.04f,3.15f,3.1f);
            DisplayRod(hip,socket,1.09f,1.06f);
            DisplayRod(socket,knee,.81f,.76f);
            DisplayRod(knee,toe,.72f,.65f);
            DisplayRod(toe,P(8+sign*3.34f,1.86f,3.18f),.68f,.56f);

            var shoulder=P(8+sign*3.68f,4.68f,18.1f);
            var elbow=P(8+sign*5.06f,4.9f,14.9f);
            DisplayRod(P(8,4.95f,17.95f),shoulder,.76f,.93f);
            DisplayRod(shoulder,elbow,.82f,.69f);
            DisplayRod(elbow,P(8+sign*5.52f,3.91f,11.28f),.66f,.65f);
            for(int rib=0;rib<4;rib++)
            {
                float level=12.55f+rib*1.36f,wide=2.45f+rib*.37f;
                var outer=P(8+sign*wide,4.81f,level);
                var front=P(8+sign*wide*.69f,3.22f,level-.36f);
                DisplayRod(P(8,5.62f,level+.33f),outer,.47f,.43f);
                DisplayRod(outer,front,.44f,.41f);
                DisplayRod(front,P(8,2.35f,level-.48f),.38f,.34f);
            }
        }
        Turn(8,4.7f,4.72f,3.31f,18,(18.65f,.57f),(20.12f,.79f),(22.3f,1),(24.5f,.93f),(25.78f,.55f));
        CornerBody(5.72f,10.28f,1.85f,5.65f,18.35f,20.56f,.65f,.7f,3);
    }

    void SlothReplica(Design shape)
    {
        // Adjacent stock sections share the same tray, spine depth and
        // endpoint heights, so the bones connect at the edge of each tile.
        CornerBody(.12f,15.88f,.35f,10.65f,0,2.2f,.25f,.45f,2);
        Box(.26f,15.74f,.5f,10.5f,2.18f,5.85f);
        Box(.22f,15.78f,.42f,10.6f,5.6f,7.1f);
        const float spine=6.85f;
        switch(shape)
        {
            case Design.SlothHead:
                DisplayRod(P(16,spine,21.1f),P(14.62f,spine,21.1f),1.02f,1.05f);
                DisplayRod(P(14.62f,spine,21.1f),P(10.05f,spine,20.95f),1.05f,1.13f);
                DisplayRod(P(10.05f,spine,20.95f),P(7.95f,6.01f,15.55f),1.1f,.9f);
                DisplayRod(P(7.95f,6.01f,15.55f),P(5.6f,4.7f,14.4f),.91f,.74f);
                Turn(4.4f,4.64f,4.15f,2.78f,14,(10.9f,.58f),(12.3f,.91f),(14.8f,1),(16.2f,.64f));
                DisplayRod(P(1.35f,3.52f,11.88f),P(6.6f,4.32f,11.95f),.83f,1.12f);
                DisplayRod(P(11.45f,6.28f,18.33f),P(9.15f,3.6f,11.65f),.9f,.72f);
                DisplayRod(P(9.15f,3.6f,11.65f),P(4.99f,3.9f,7.05f),.72f,.65f);
                DisplayRod(P(14.3f,8.3f,17.85f),P(12.5f,6.45f,7.1f),.83f,.69f);
                break;
            case Design.SlothRibs:
                DisplayRod(P(0,spine,21.1f),P(1.36f,spine,21.1f),1.02f,1.05f);
                DisplayRod(P(1.36f,spine,21.1f),P(7.45f,spine+.1f,20.75f),1.05f,1.11f);
                DisplayRod(P(7.45f,spine+.1f,20.75f),P(14.75f,spine,18.5f),1.08f,1.01f);
                DisplayRod(P(14.75f,spine,18.5f),P(16,spine,18.5f),1.01f,.96f);
                Turn(8.7f,6.04f,2.6f,1.76f,12,(6.9f,.98f),(7.65f,.73f),(7.65f,.3f));
                DisplayRod(P(8.7f,6.04f,7.2f),P(8.7f,6.04f,19.8f),.53f,.57f);
                for(int i=0;i<6;i++)SlothRib(1.0f+i*2.5f,spine,20.5f-i*.49f,5.75f-i*.35f);
                break;
            default:
                DisplayRod(P(0,spine,18.5f),P(1.35f,spine,18.5f),.96f,1.03f);
                DisplayRod(P(1.35f,spine,18.5f),P(5.1f,6.65f,16.65f),1.03f,1.15f);
                DisplayRod(P(5.1f,6.65f,16.65f),P(9.65f,6.0f,15.2f),1.06f,1.05f);
                DisplayRod(P(9.65f,6.0f,15.2f),P(13.68f,6.05f,13.15f),.94f,.46f);
                for(int i=0;i<2;i++)
                {
                    float offset=i*2.2f;
                    DisplayRod(P(6.4f+offset,6.35f+i*.68f,15.75f),
                        P(3.55f+offset,3.8f+i*.92f,11.25f),1.16f,.92f);
                    DisplayRod(P(3.55f+offset,3.8f+i*.92f,11.25f),
                        P(6.75f+offset,2.27f+i*.89f,7.05f),.91f,.65f);
                }
                break;
        }
    }

    void SlothRib(float x,float depth,float height,float fall)
    {
        Vector3 At(float t)=>P(x+.95f*t,depth-3.45f*MathF.Sin(t*MathF.PI*.78f),height-fall*t*t);
        var a=At(0);
        for(int i=1;i<=5;i++)
        {
            var b=At(i/5f);
            DisplayRod(a,b,.54f-i*.031f,.5f-i*.037f);
            a=b;
        }
    }

    void GeodeDisplay()
    {
        CornerBody(.2f,15.8f,.25f,11.7f,0,4.95f,.75f,.75f,2);
        var rim=new (float X,float Z)[]{
            (1.0f,4.65f),(14.85f,4.65f),(15.1f,9.0f),(14.7f,17.9f),
            (13.55f,21.85f),(10.95f,23.15f),(6.6f,21.8f),(4.25f,15.05f),(2.4f,10.4f)};
        var center=P(9.4f,8.4f,13.0f);
        var outer=new Vector3[rim.Length];
        var back=new Vector3[rim.Length];
        var inner=new Vector3[rim.Length];
        for(int i=0;i<rim.Length;i++)
        {
            var (x,z)=rim[i];
            outer[i]=P(x,i%2==0?1.13f:.69f,z);
            back[i]=P(8.8f+(x-8.8f)*.84f,10.7f,4.4f+(z-4.4f)*.86f);
            inner[i]=Vector3.Lerp(outer[i],center,.25f);
        }
        for(int i=0;i<rim.Length;i++)
        {
            int j=(i+1)%rim.Length;
            var radial=(outer[i]+outer[j])*.5f-center;
            Quad(outer[i],back[i],back[j],outer[j],radial);
            Quad(outer[i],outer[j],inner[j],inner[i],Vector3.UnitY);
            Tri(inner[i],inner[j],center,Vector3.UnitY);
            Tri(back[i],back[j],P(8.8f,11.42f,12.4f),-Vector3.UnitY);
        }
        DisplayRod(P(8.6f,7.2f,8.65f),P(7.8f,4.65f,12.2f),1.54f,.26f,6);
        DisplayRod(P(10.95f,7.05f,12.95f),P(10.55f,3.98f,16.96f),1.63f,.23f,6);
        DisplayRod(P(10.75f,8.46f,16.75f),P(11.37f,5.15f,20.0f),1.27f,.25f,6);
        DisplayRod(P(12.25f,6.66f,9.9f),P(13.22f,4.0f,13.2f),1.26f,.26f,6);
    }

    void MaskDisplay()
    {
        Turn(8,4.4f,3.65f,3.0f,16,(0,.72f),(1.1f,1),(2.3f,.77f));
        DisplayRod(P(8,5.05f,1.3f),P(8,5.38f,16.6f),1.04f,.88f);
        Turn(8,3.39f,6.95f,2.43f,18,(5.85f,.38f),(7.8f,.67f),(11.1f,.94f),
            (16.9f,1),(20.8f,.88f),(22.2f,.66f));
        Turn(8,1.48f,2.65f,1.17f,14,(10.55f,.72f),(13.2f,.89f),(15.75f,1),(17.15f,.65f));
        Sweep(3.7f,(3.4f,20.7f,1.24f,1.04f),(2.31f,23.65f,.79f,.78f),(1.53f,24.05f,.24f,.46f));
        Sweep(3.7f,(12.6f,20.7f,1.24f,1.04f),(13.69f,23.65f,.79f,.78f),(14.47f,24.05f,.24f,.46f));
    }

    void CameraTripod()
    {
        var hub=P(8.1f,6.02f,13.25f);
        foreach(var (x,depth) in new[]{(1.62f,1.65f),(14.38f,2.1f),(8.05f,10.65f)})
        {
            var toe=P(x,depth,.66f);
            var collar=Vector3.Lerp(toe,hub,.34f);
            DisplayRod(P(x,depth,0),toe,.85f,.88f);
            DisplayRod(toe,collar,.75f,.61f);
            DisplayRod(collar,hub,.71f,1.02f);
        }
        Turn(8.1f,6.02f,2.65f,2.1f,16,(12.7f,.79f),(13.65f,1),(14.2f,.76f));
        CornerBody(.65f,15.35f,2.05f,9.77f,14.0f,21.8f,1.24f,1.22f,3);
        CornerBody(4.05f,11.95f,4.05f,8.11f,21.55f,23.25f,.76f,.78f,2);
        DisplayRod(P(8,2.6f,18.0f),P(8,.77f,18.0f),2.5f,2.05f,14);
        Box(10.35f,12.55f,2.0f,2.88f,19.2f,20.12f);
    }

    void DisplayRod(Vector3 start,Vector3 finish,float a,float b,int sides=10)
    {
        var axis=Vector3.Normalize(finish-start);
        var across=Vector3.Normalize(Vector3.Cross(axis,MathF.Abs(axis.Z)<.9f?Vector3.UnitZ:Vector3.UnitX));
        var up=Vector3.Cross(axis,across);
        Vector3 At(Vector3 p,float radius,int i)
        {
            float x=i*MathF.Tau/sides;
            return p+radius*(across*MathF.Cos(x)+up*MathF.Sin(x));
        }
        for(int i=0;i<sides;i++)
        {
            var p=At(start,a,i);var q=At(start,a,i+1);
            var r=At(finish,b,i+1);var s=At(finish,b,i);
            Quad(p,q,r,s,(p+q+r+s)*.25f-(start+finish)*.5f);
            Tri(start,q,p,-axis);
            Tri(finish,s,r,axis);
        }
    }
}
