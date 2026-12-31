using System.Numerics;

namespace StardewPBR;

internal static class DesertArt
{
    internal readonly record struct Part(Design Model,int Width,int Rows,int First)
    {
        public bool Match(int x,int y,int tile) =>
            (uint)x<Width && (uint)y<Rows && tile==First+x+16*y;
    }

    internal static Part? FromFoot(int tile)=>tile switch
    {
        147=>new(Design.MapCactusLow,1,2,131),
        148=>new(Design.MapCactusTall,1,3,116),
        207=>new(Design.MapDesertPillar,1,4,159),
        219=>new(Design.MapDesertRibHigh,1,3,187),
        37=>new(Design.MapDesertRibLow,1,3,5),
        19=>new(Design.MapDesertSkull,2,2,3),
        45=>new(Design.MapDesertBench,2,2,29),
        220=>new(Design.MapDesertStop,1,3,188),
        115=>new(Design.MapCactusFlower,1,1,115),
        _=>null
    };

    internal static bool CavernTile(int x,int y,int index)=>
        (uint)x<3 && (uint)y<4 && (x!=1 || y==0) && index==221+x+y*16;

    internal static bool IsModel(Design design) => design is
        Design.MapCactusLow or Design.MapCactusTall or Design.MapDesertPillar or
        Design.MapDesertRibHigh or Design.MapDesertRibLow or Design.MapDesertSkull or
        Design.MapDesertBench or Design.MapDesertStop or Design.MapDesertPalm or Design.MapCactusFlower or Design.MapDesertCavern;

    internal static bool SolidInk(byte r,byte g,byte b,byte a) =>
        a>=128 && !(a==167 && r==60 && g==20 && b==33);
}

internal sealed partial class Builder
{
    void MapDesertCavern()
    {
        // The two carved cheeks extend into the cliff. The lintel spans
        // the mouth without filling the tunnel or the painted threshold.
        Roof(1,29,0,(0,28),(4,38),(9,44),(13,37),(15,24));
        Roof(1,29,0,(33,24),(35,37),(39,44),(44,38),(48,28));
        Eaves(1,25,10,(5,37),(12,44),(19,49),(29,49),(36,44),(43,37));
        Box(3,14,0,22,0,4);
        Box(34,45,0,22,0,4);
    }

    void MapDesertCactus(bool tall)
    {
        float x=tall?6:9;
        float height=tall?37:24;
        Turn(x,5,4.4f,4.1f,10,(0,.77f),(2,1),(height-3,1),
            (height-.8f,.81f),(height,.43f));
        // The blue-green lobe grows out of the side of the stem and
        // turns upward. It is not a mirrored plank in world space.
        float direction=tall?1:-1;
        float at=height*.49f;
        CurvedStem(new(x, -5, at),new(x+direction*4,-5,at+1),
            new(x+direction*6,-5,at+5),new(x+direction*6,-5,at+9),2.7f,1.4f);
    }

    void MapCactusFlower()
    {
        Turn(8,6,7,6,12,(0,.63f),(2,.91f),(5,1),(8,.79f),(9,.53f));
        Turn(8,6,4,3,10,(8,.7f),(10,1),(11,.65f));
    }

    void MapDesertPalm()
    {
        Turn(24,8,5.7f,5.5f,10,(0,.91f),(4,1),(9,.74f),(12,.88f),
            (17,.65f),(20,.73f),(26,.53f),(30,.63f),(36,.46f),
            (42,.53f),(48,.52f),(53,.72f));
        const int leaves=9;
        var center=P(24,15,53);
        for(int i=0;i<leaves;i++)
        {
            float angle=MathF.Tau*i/leaves;
            var ray=new Vector3(MathF.Cos(angle),MathF.Sin(angle),0);
            var side=new Vector3(-ray.Y,ray.X,0);
            float length=18+(i%3)*2;
            var shoulder=center+ray*(length*.45f)+Vector3.UnitZ*(5+i%2);
            var tip=center+ray*length-Vector3.UnitZ*(8+(i%4)*2);
            var baseWidth=side*1.6f;
            var span=side*(3.7f+(i%3)*.45f);
            var a=center-baseWidth;var b=center+baseWidth;var c=shoulder+span;var d=shoulder-span;
            Vector3 Bound(Vector3 p)=>new(Math.Clamp(p.X,0,48),MathF.Min(0,p.Y),p.Z);
            a=Bound(a);b=Bound(b);c=Bound(c);d=Bound(d);tip=Bound(tip);
            var drop=Vector3.UnitZ*1.15f;
            Quad(a,b,c,d,Vector3.UnitZ);Tri(d,c,tip,Vector3.UnitZ);
            Quad(a-drop,b-drop,c-drop,d-drop,-Vector3.UnitZ);
            Tri(d-drop,c-drop,tip-drop,-Vector3.UnitZ);
            Quad(a,d,d-drop,a-drop,-side);Quad(d,tip,tip-drop,d-drop,-side);
            Quad(b,c,c-drop,b-drop,side);Quad(c,tip,tip-drop,c-drop,side);
        }
    }

    void MapDesertPillar()
    {
        Turn(8,8,5.3f,5.4f,12,(0,.99f),(3,1),(5,.74f),(33,.67f),(35,1),(38,.97f),
            (39,.51f),(43,.50f),(44,.95f),(46,.89f),(47,.52f),(54,.40f));
        Turn(8,8,5.5f,5.5f,14,(53,.27f),(54,.65f),(56,.92f),(59,1),(62,.87f),
            (64,.55f),(65,.18f));
    }

    void MapDesertRib(bool tall)
    {
        float height=tall?39:26;
        CurvedStem(new(5,-3,0),new(8,-4,height*.24f),
            new(10,-7,height*.62f),new(7,-9,height),3.6f,.48f);
    }

    void CurvedStem(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float baseRadius,float tipRadius)
    {
        var points=new[]{a,b,c,d};
        const int sides=10;
        Vector3 Vertex(int level,int side)
        {
            var tangent=Vector3.Normalize(points[Math.Min(level+1,3)]-points[Math.Max(0,level-1)]);
            var along=Vector3.Normalize(Vector3.Cross(tangent,Vector3.UnitY));
            var across=Vector3.Cross(tangent,along);
            float angle=MathF.Tau*side/sides;
            float radius=baseRadius+(tipRadius-baseRadius)*(level/3f);
            var v=points[level]+radius*(MathF.Cos(angle)*along+MathF.Sin(angle)*across);
            return new(v.X,MathF.Min(0,v.Y),MathF.Max(0,v.Z));
        }
        for(int i=0;i<sides;i++)
        {
            for(int level=1;level<4;level++)
            {
                var p=Vertex(level-1,i);var q=Vertex(level-1,i+1);
                var r=Vertex(level,i+1);var s=Vertex(level,i);
                Quad(p,q,r,s,(p+q)*.5f-points[level-1]);
            }
            Tri(a,Vertex(0,i),Vertex(0,i+1),a-b);
            Tri(d,Vertex(3,i+1),Vertex(3,i),d-c);
        }
    }

    void MapDesertSkull()
    {
        // A jaw has two narrow sidebones below the cranium, with an
        // opening between their teeth. Rebuild both sides before fitting
        // the bone silhouette seen from the game camera.
        Turn(10.5f,9.2f,9.1f,8.6f,16,(4,.64f),(8,.92f),(13,1),(17,.87f),(20,.53f));
        Roof(3,12,8,(12,14),(17,17),(25,16),(30,10));
        Roof(1,5,0,(4,4),(15,5),(23,4),(28,3));
        Roof(11,15,0,(6,4),(16,5),(25,4),(28,3));
        foreach(int x in new[]{18,21,24,27})
        {
            Box(x,x+1.3f,3,5,6,10);
            Box(x,x+1.1f,11,13,6,10);
        }
    }

    void MapDesertBench()
    {
        Box(0,32,0,12,8,10.5f);
        Box(0,32,10,13,17,21);
        Box(0,32,10,13,12,15);
        Box(2,5,1,4,0,10);Box(27,30,1,4,0,10);
        Box(2,5,10,13,0,21);Box(27,30,10,13,0,21);
    }

    void MapDesertStop()
    {
        Turn(8,3,2.3f,2.4f,8,(0,.91f),(2,1),(7,.56f),(31,.56f));
        Roof(1,5,24,(3,37),(5,39),(11,39),(13,37));
    }
}
