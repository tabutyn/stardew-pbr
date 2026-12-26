using System.Numerics;

namespace StardewPBR;

internal static class RanchArt
{
    // Relative to the AnimalShop entrance. Large stretches reuse a
    // centre wall tile, so a single atlas offset cannot recover the site.
    internal static bool Matches(Design design,int x,int y,int tile) => design switch
    {
        Design.MapRanchSilo=>x is >=-9 and <=-7 && y is >=-8 and <=-1 &&
            tile is >=22 and <=24 or >=47 and <=49 or >=72 and <=74 or >=97 and <=99 or >=153 and <=155,
        Design.MapRanchWing=>x is >=-5 and <=2 && y is >=-6 and <=0 &&
            (tile is >=172 and <=174 or >=195 and <=199 or >=222 and <=224 or >=247 and <=249 or
                267 or >=270 and <=274 or 292 or 149 or 124 or 1300 or 1301 ||
             x is >=-4 and <=-2 && tile is 1909 or 1910 or 1911 or >=1934 and <=1936 or >=1959 and <=1961),
        Design.MapRanchStable=>x is >=3 and <=12 && y is >=-8 and <=0 &&
            tile is >=172 and <=174 or >=195 and <=199 or >=222 and <=224 or >=247 and <=249 or
                267 or >=270 and <=274 or 292 or 120 or 121 or 136 or 137 or 145 or 146 or 170 or 171 or 122 or 147,
        _=>false
    };

    // The roof spans a water-marked Back tile under the continuous
    // retaining cliff. Match both stone flanks and the intact roof stack
    // before using the exposed rock as the terrain surface.
    internal const int CliffFootX=87,CliffFootY=12;
    internal static bool CoveredCliffFoot(Func<int,int,int> ground,
        Func<int,int,int> rock,Func<int,int,int> roof)
    {
        const int x=CliffFootX,y=CliffFootY;
        return ground(x,y)==1229 &&
            (rock(x,y-3),rock(x,y-2),rock(x,y-1),rock(x,y))==(467,492,517,542) &&
            rock(x-1,y)==543 && rock(x+1,y)==543 &&
            (roof(x,y-3),roof(x,y-2),roof(x,y-1),roof(x,y))==(1910,1935,1960,198);
    }

    // The lower rows of the two painted arches are the floor of each
    // bay. Keep their original shadows on the floor while the columns
    // and the walls at the back of the recess remain solid.
    internal static bool BayFloor(int x,int rowFromFoot) =>
        (x is >=51 and <77 or >=83 and <109) && rowFromFoot is >=1 and <=22;


    internal static bool Model(Design design)=>
        design is Design.MapRanchSilo or Design.MapRanchWing or Design.MapRanchStable;

    // Hidden faces continue paint from the matching material. In
    // particular an inside jamb must pick up the shaded bay, not the
    // brightly painted window beside it.
    internal static Vector2 Wrap(Proxy proxy,Vector3 point,Vector3 normal,float level,Vector2 projected)
    {
        var sprite=proxy.Art;
        float x=point.X-sprite.X,z=point.Z-level,d=proxy.Front+level-point.Y;
        if(sprite.Design==Design.MapRanchSilo)
        {
            if(normal.Y+normal.Z>=.1f || normal.Z>.75f)return projected;
            float u=.22f*sprite.Width+MathF.Abs(x-d)*.61f%(.54f*sprite.Width);
            return new(sprite.X+u,sprite.Y+Math.Clamp(sprite.Height-z-8,7,sprite.Height-12));
        }
        bool stable=sprite.Design==Design.MapRanchStable;
        if(stable && MathF.Abs(normal.X)>.95f && x is >49 and <111 &&
            z<43 && d<24)
            return new(sprite.X+(x<80?61:93),sprite.Y+sprite.Height-Math.Clamp(24+z*.36f,24,43));
        if(MathF.Abs(normal.Z)<.02f && (normal.Y<-.98f || MathF.Abs(normal.X)>.98f))
        {
            float run=MathF.Abs(normal.Y)>.98f?x:d;
            float u=stable?9+MathF.Abs(run)%7:7+MathF.Abs(run)%8;
            float row=Math.Clamp(sprite.Height-z-2,stable?66:50,sprite.Height-11);
            return new(sprite.X+u,sprite.Y+row);
        }
        if(normal.Y+normal.Z<=.08f && normal.Y<0 && normal.Z>.18f)
        {
            float u=8+MathF.Abs(x-8)%(stable?105:106);
            float row=(stable?10:15)+MathF.Abs(d-(stable?53:31))*1.45f;
            return new(sprite.X+u,sprite.Y+MathF.Min(row,stable?52:44));
        }
        return projected;
    }

}

internal sealed partial class Builder
{
    void MapRanchSilo()
    {
        // Round brickwork meets a separate, inset dome and a flared sill.
        Turn(24,15,24,15,24,(0,.96f),(3,1),(8,1),(89,1),(96,.98f),
            (104,.93f),(111,.77f),(116,.59f),(118,.30f));
    }

    void MapRanchWing()
    {
        Across(1,128,0,(5,49),(8,51),(32,60),(48,44));
        Across(0,128,44,(1,52),(4,55),(31,67),(48,45));
        // Masonry ends above the edge of the roof, with a narrower cap.
        Turn(41,19,10,7,10,(50,1),(65,.78f),(74,.51f),(78,.55f),(81,.44f));
        Box(122,125,0,6,61,91);
        Box(119,128,0,7,60,69);
    }

    void MapRanchStable()
    {
        Across(0,160,65,(4,74),(7,78),(54,91),(76,69));
        Box(3,157,22,73,0,67);
        Box(3,7,5,24,0,68);Box(153,157,5,24,0,68);
        Box(3,51,0,24,0,72);Box(109,157,0,24,0,72);
        Box(77,83,0,24,0,72);
        Bay(51,77);
        Bay(83,109);
        Box(128,141,19,29,67,104);
        Box(126,144,18,30,101,105);
    }

    // Only the material above each arch is extruded toward its rear.
    // The dirt beneath starts at ground and continues inward to the stable.
    void Bay(float left,float right)
    {
        const float ceiling=73;
        int first=faces.Count;
        var span=right-left;
        Roof(0,24,0,(left,ceiling-34),(left+span*.08f,ceiling-39),
            (left+span*.27f,ceiling-43),(left+span*.73f,ceiling-43),
            (left+span*.92f,ceiling-39),(right,ceiling-34));
        static Vector3 Point(Vector3 p)=>new(p.X,p.Y,ceiling-p.Z);
        for(int i=first;i<faces.Count;i++)
        {
            var (a,b,c,n)=faces[i];
            faces[i]=(Point(a),Point(b),Point(c),new(n.X,n.Y,-n.Z));
        }
    }
}
