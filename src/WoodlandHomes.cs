using System.Numerics;

namespace StardewPBR;

internal static class WoodlandArt
{
    internal static bool Sheet(string name)=>name.Replace((char)92,'/')
        .EndsWith("_outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase);

    internal static bool Model(Design design)=>design is
        Design.MapRaccoonStump or Design.MapRaccoonHouse or Design.MapLeoTreehouse;

    internal static bool Tile(Design design,int x,int y,int index)
    {
        if((uint)x>=7 || y<0)return false;
        if(design is Design.MapRaccoonStump or Design.MapRaccoonHouse)
        {
            int start=design==Design.MapRaccoonHouse?247:240;
            return y<6 && (y>=3 || x is >=1 and <=5) && index==start+x+y*16;
        }
        if(design!=Design.MapLeoTreehouse)return false;
        return y switch
        {
            <=3=>index==112+x+16*y,
            4=>x>0 && index==112+x+16*y,
            5 or 6=>x is >=1 and <=4 && (x!=1 || y==5) &&
                index==112+x+16*y+(x==3?2:0),
            _=>false
        };
    }

    internal static Vector2 OrbitPaint(Proxy p,Vector3 point,Vector3 normal,float level,Vector2 uv)
    {
        float x=point.X-p.Art.X,z=point.Z-level,d=p.Front+level-point.Y;
        Vector2 At(float u,float v)=>new(p.Art.X+u,p.Art.Y+v);
        if(p.Art.Design==Design.MapLeoTreehouse && z>44 && normal.Y<.24f)
            return At(23+MathF.Abs(x+d)%60,20+MathF.Abs(d-z)%25);
        if(p.Art.Design!=Design.MapLeoTreehouse && normal.Z<.55f && normal.Y<.15f && z<40)
            return At(x<56?36+MathF.Abs(d)%6:76+MathF.Abs(d)%5,50+MathF.Abs(z)%23);
        return uv;
    }
}

internal sealed partial class Builder
{
    void MapRaccoonStump(bool house)
    {
        // Broad exposed heartwood lies over a trunk with flared roots.
        // The upper rings are shallow so the painted cut stays almost flat.
        Turn(56,28,29,16,22,(0,1.05f),(9,1.13f),(22,1.02f),(38,.96f),
            (44,.94f),(45,.89f));
        WoodlandRoot((42,27,12,29),(34,20,11,22),(23,12,8,13),(12,6,4,5),(5,4,.8f,.3f));
        WoodlandRoot((69,28,13,28),(80,20,11,22),(94,11,8,12),(104,6,4,5),(110,4,.8f,.3f));
        WoodlandRoot((43,32,12,26),(34,37,10,21),(24,43,7,12),(16,47,3,4),(12,48,.8f,.3f));
        WoodlandRoot((69,33,12,27),(81,39,9,19),(91,43,6,12),(99,46,3,5),(104,47,.8f,.3f));
        if(!house)return;
        // A short chimney is embedded in the cut surface; little steps
        // lift the approach slightly over the tree's lowest roots.
        Turn(76,37,4,4,10,(35,1),(50,1),(56,.82f),(62,.82f),(63,1));
        Box(49,65,1,11,0,3);
        Box(50,64,6,16,3,6);
    }

    void WoodlandRoot(params (float X,float D,float Radius,float Height)[] stations)
    {
        // Each root narrows and bends in plan as it descends to the ground.
        // Paired shoulder strips round the bark instead of extruding a ridge.
        var left=new Vector3[stations.Length];
        var right=new Vector3[stations.Length];
        var leftShoulder=new Vector3[stations.Length];
        var rightShoulder=new Vector3[stations.Length];
        var crown=new Vector3[stations.Length];
        for(int i=0;i<stations.Length;i++)
        {
            var (x,d,radius,height)=stations[i];
            var previous=stations[Math.Max(0,i-1)];
            var next=stations[Math.Min(stations.Length-1,i+1)];
            var lateral=Vector2.Normalize(new(next.D-previous.D,previous.X-next.X));
            Vector3 Across(float offset,float z)=>P(x+offset*lateral.X,d+offset*lateral.Y,z);
            left[i]=Across(-radius,0);
            right[i]=Across(radius,0);
            leftShoulder[i]=Across(-radius*.62f,height*.56f);
            rightShoulder[i]=Across(radius*.62f,height*.56f);
            crown[i]=Across(0,height);
            if(i==0)continue;
            int j=i-1;
            Quad(left[j],left[i],leftShoulder[i],leftShoulder[j],Vector3.UnitZ);
            Quad(leftShoulder[j],leftShoulder[i],crown[i],crown[j],Vector3.UnitZ);
            Quad(crown[j],crown[i],rightShoulder[i],rightShoulder[j],Vector3.UnitZ);
            Quad(rightShoulder[j],rightShoulder[i],right[i],right[j],Vector3.UnitZ);
            Quad(left[j],right[j],right[i],left[i],-Vector3.UnitZ);
        }
        Cap(0,crown[0]-crown[1]);
        Cap(stations.Length-1,crown[^1]-crown[^2]);

        void Cap(int i,Vector3 direction)
        {
            direction.Z=0;
            Tri(left[i],leftShoulder[i],crown[i],direction);
            Tri(left[i],crown[i],rightShoulder[i],direction);
            Tri(left[i],rightShoulder[i],right[i],direction);
        }
    }

    void MapLeoTreehouse()
    {
        Turn(54,24,16,12,16,(0,1),(11,1),(23,.87f),(39,.82f),(60,.88f));
        Roof(1,19,0,(25,2),(31,7),(42,24),(57,17));
        Roof(1,19,0,(54,18),(66,24),(77,9),(85,2));
        Turn(56,31,54,25,22,(38,.51f),(45,.75f),(57,1),(70,.92f),(81,.71f),(87,.27f));
        Turn(34,27,26,15,16,(37,.61f),(45,1),(57,.83f),(64,.25f));
        Turn(80,34,26,18,16,(42,.55f),(50,.92f),(65,1),(75,.32f));
    }
}
