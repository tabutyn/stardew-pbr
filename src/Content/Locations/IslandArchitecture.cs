using System.Numerics;

namespace StardewPBR;

internal static class IslandArt
{
    // The trader overlay replaces the foot tiles of an existing rock course.
    internal static int TraderCliffFoot(int x,int y,int tile)=>
        y==71 && x is >=33 and <=39 && tile==2040+x?542+(x&1):0;

    internal static bool Matches(Design model,int x,int y,int tile) => model switch
    {
        Design.MapWreck=>(uint)x<18 && (uint)y<10 && tile==32*(47+y)+x,
        Design.MapIslandRuins=>(uint)x<7 && (uint)y<8 && tile==32*(32+y)+x,
        Design.MapIslandCabin=>(uint)x<7 && (uint)y<9 && tile==32*(31+y)+7+x,
        Design.MapIslandTent=>(uint)x<6 && (uint)y<5 && (x,y) switch
        {
            (>=1 and <=3,0)=>tile==1134+x,
            (>=4,0)=>tile==1232+x,
            (>=1 and <=3,1)=>tile==1166+x,
            (>=4,1)=>tile==1264+x,
            (_,2)=>tile==1198+x,
            (3,3)=>tile==1204,
            (_,3)=>tile==1230+x,
            (not 3,4)=>tile==1262+x,
            _=>false
        },
        _=>false
    };

    // The shadow and pale foam are painted in the same atlas as the
    // dry timber. Neither represents a side of the hull.
    internal static bool WreckInk(byte r,byte g,byte b,byte a) =>
        a>=128 && !(a<255 && (r==g && g==b || r<g && g<b));

    internal static bool CabinInk(Design model,int y,byte r,byte g,byte b) =>
        y<(model==Design.MapIslandCabin?121:105) || r>=g || g<=b;

    // These native tiles include the cliff, grass and sand painted around
    // the canvas. Use the cloth swatches and attached lamp, signs and post.
    internal static bool TentCanvas(int x,int y,uint color)
    {
        uint ink=color&0xffffff;
        return ink is 0x131916 or 0x222d27 or 0x2e4437 or 0x3d634c or 0x4f7f7a or 0x5299aa ||
            (y is >=43 and <78 && x is >=22 and <82 ||
             y is >=47 and <78 && x<6) &&
            ink is 0x123451 or 0x164863 or 0x1f6589 or 0x247cae or 0x2a93c6 or
                   0x0b2033 or 0x61b2e4 or 0x1f93cd or 0x28f8ff or 0x28b4ff or 0xb6ffff;
    }

    internal static bool IsCabin(Design design) =>
        design is Design.MapIslandRuins or Design.MapIslandCabin;

    internal static bool IsSheet(string asset) =>
        asset.Equals("Maps/island_tilesheet_1",StringComparison.OrdinalIgnoreCase) ||
        asset.Equals(@"Maps\island_tilesheet_1",StringComparison.OrdinalIgnoreCase);

    internal static Vector2 CabinRoof(Proxy proxy,Vector3 point,float level)
    {
        var art=proxy.Art;
        float x=point.X-art.X,d=proxy.Front+level-point.Y,z=point.Z-level;
        float u=art.Width*.09f+MathF.Abs(x+d*.33f)%(art.Width*.82f);
        float row=Math.Clamp(art.Height*.48f-(z-52)*1.18f,art.Height*.07f,art.Height*.50f);
        return new(art.X+u,art.Y+row);
    }

    // In an orbit, hidden sides continue the baked planks and never
    // repeat the painted waterline or silhouettes from the background.
    internal static Vector2 WreckPaint(Proxy proxy,Vector3 point,float level)
    {
        var art=proxy.Art;
        float d=proxy.Front+level-point.Y,x=point.X-art.X,z=point.Z-level;
        if(x is >=171 and <=215 || z>62)return ArtCamera.Project(point);
        float u=x<171?39+MathF.Abs(d+x*.52f)%58:239+MathF.Abs(d+x*.22f)%20;
        float row=x<171?81+MathF.Abs(z*.61f+d*.43f)%52:120+MathF.Abs(z+d)%22;
        return new(art.X+u*art.Width/287,art.Y+row*art.Height/150);
    }
}

internal sealed partial class Builder
{
    internal const int TentFooting=16;
    const int TentDepth=54;

    // Support the tall canvas on the left and tuck the right-hand flap
    // around the adjoining rock face. The walkable floor is under it.
    internal static Structure IslandTent(int width,int height)
    {
        var faces=new List<Facet>();
        const float canvasHeight=80;
        float scale=height/(canvasHeight+TentFooting);
        var columns=new[]{0f,.21f,.41f,.58f,73/96f,79/96f,1f};
        var rows=new[]{0f,.24f,.40f,.43f,.64f,.85f,1f};
        var depths=new[]{25f,20f,16f,15f,14f,9f,0f};
        Vector3 Canvas(int col,int row,bool rear)
        {
            float u=columns[col],v=rows[row];
            float side=MathF.Abs(u-.58f)*8*(1-v);
            float y=v*canvasHeight;
            float z=Math.Max(0,canvasHeight-y-depths[row]-side);
            float rock=Math.Min(60,92-y)+.9f;
            float wrap=Math.Clamp((u*96-73)/6,0,1);
            z+=(Math.Max(z,rock)-z)*wrap;
            return ArtCamera.Surface(u*width,y*scale-height,Math.Max(0,z-(rear?3:0))*scale);
        }
        for(int row=0;row+1<rows.Length;row++)
        for(int col=0;col+1<columns.Length;col++)
        {
            SpriteProfiles.Quad(faces,Canvas(col,row,false),Canvas(col+1,row,false),
                Canvas(col+1,row+1,false),Canvas(col,row+1,false));
            SpriteProfiles.Quad(faces,Canvas(col,row,true),Canvas(col,row+1,true),
                Canvas(col+1,row+1,true),Canvas(col+1,row,true));
        }
        return new(faces.ToArray(),width,height,(int)MathF.Ceiling(TentDepth*scale),true);
    }

    // Projected source coordinates use the original dry-ink rectangle.
    // Both hull fragments sit at the same waterline, but their shells
    // have independent keels, rising edges and open holds.
    static Vector3 WreckPoint(float x,float row,float z)=>ArtCamera.Surface(x,row-152,z);

    internal static Structure Wreck(int width,int height)
    {
        var b=new Builder();
        b.BuildWreck();
        var scale=new Vector3(width/287f,height/150f,height/150f);
        var facets=new List<Facet>(b.faces.Count);
        Vector3 Fit(Vector3 p)
        {
            // Degenerate ends of a half-sunk rib terminate at the
            // waterline. A hanging rope cannot extend below that cut.
            float y=Math.Clamp(p.Y,-81,0);
            return new Vector3(Math.Clamp(p.X,0,287),y,Math.Clamp(p.Z,0,150+y))*scale;
        }
        foreach(var (a,c,d,outside) in b.faces)
        {
            var left=Fit(a);var middle=Fit(c);var right=Fit(d);
            var cross=Vector3.Cross(middle-left,right-left);
            if(cross.LengthSquared()<1e-8f)continue;
            var n=Vector3.Normalize(cross);
            facets.Add(new(left,middle,right,Vector3.Dot(n,outside)<0?-n:n));
        }
        return new(facets.ToArray(),width,height,(int)MathF.Ceiling(81*scale.Y),true);
    }

    readonly record struct WreckSection(float X,float NearRow,float NearZ,float FarRow,float FarZ,float KeelRow)
    {
        internal Vector3 Near=>WreckPoint(X,NearRow,NearZ);
        // Lower the far gunwale along the art camera ray. The tilted
        // hull rolls toward the water on that side, but the rail keeps
        // its original projected row.
        internal Vector3 Far=>WreckPoint(X,FarRow,FarZ*.68f);
        internal Vector3 Bilge=>new(X,(Near.Y+Far.Y)*.47f,3);
        internal Vector3 Keel=>WreckPoint(X,KeelRow,.25f);
    }

    void BuildWreck()
    {
        OpenHold(
            new(21,128,18,75,36,131), new(28,141,9,68,47,147),
            new(49,138,13,62,55,149), new(67,129,20,57,60,150),
            new(98,119,28,53,66,151), new(116,111,33,51,66,150),
            new(139,123,23,70,56,148), new(158,132,15,96,31,145),
            new(168,136,11,118,19,144));
        OpenHold(
            new(215,144,6,143,6,149), new(231,145,5,130,13,151),
            new(249,147,4,114,26,151), new(256,149,2,112,28,151),
            new(271,149,2,121,23,151), new(282,149,2,132,15,151),
            new(286,149,2,144,5,150));

        Beam(WreckPoint(110,114,30),WreckPoint(253,25,93),10,2.8f);
        Beam(WreckPoint(210,6,109),WreckPoint(260,66,71),2.2f,4.8f);
        Beam(WreckPoint(257,113,26),WreckPoint(265,84,44),3.3f,.8f);
        Beam(WreckPoint(2,130,13),WreckPoint(39,109,26),5,5);

        Vector3 Cord(float t,float along)
        {
            float sag=4*t*(1-t);
            return WreckPoint(156+84*t+along*.32f,78-29*t+39*sag+along,53+27*t-28*sag-along*.52f);
        }
        for(int i=0;i<10;i++)
        {
            float a=i/10f,b=(i+1)/10f;
            Beam(Cord(a,0),Cord(b,0),1,1);
            Beam(Cord(a,14),Cord(b,14),.9f,.9f);
            if(i!=0)Beam(Cord(a,0),Cord(a,14),.8f,.8f);
        }
        foreach(float t in new[]{.25f,.43f,.64f})
            Beam(Cord(t,14),Cord(t,t==.43f?41:28),1,.62f);
    }

    void OpenHold(params WreckSection[] sections)
    {
        var baseNormal=Vector3.UnitZ;
        Vector3 Inner(Vector3 edge,Vector3 keel)=>Vector3.Lerp(edge,keel,.095f)+baseNormal*1.2f;
        for(int i=1;i<sections.Length;i++)
        {
            var a=sections[i-1];var b=sections[i];
            var nearA=Inner(a.Near,a.Keel);var nearB=Inner(b.Near,b.Keel);
            var farA=Inner(a.Far,a.Keel);var farB=Inner(b.Far,b.Keel);
            var bottomA=a.Bilge+baseNormal*2;var bottomB=b.Bilge+baseNormal*2;
            var nearCurveA=Vector3.Lerp(a.Near,a.Keel,.57f);
            var nearCurveB=Vector3.Lerp(b.Near,b.Keel,.57f);
            var farCurveA=Vector3.Lerp(a.Far,a.Bilge,.61f)-Vector3.UnitY*4;
            var farCurveB=Vector3.Lerp(b.Far,b.Bilge,.61f)-Vector3.UnitY*4;
            Quad(a.Near,b.Near,nearCurveB,nearCurveA,Vector3.UnitY);
            Quad(nearCurveA,nearCurveB,b.Keel,a.Keel,Vector3.UnitY);
            Quad(a.Far,b.Far,farCurveB,farCurveA,-Vector3.UnitY);
            Quad(farCurveA,farCurveB,b.Keel,a.Keel,-Vector3.UnitY);
            Quad(nearA,nearB,bottomB,bottomA,-Vector3.UnitY+baseNormal);
            Quad(farA,farB,bottomB,bottomA,Vector3.UnitY+baseNormal);
            Quad(a.Near,b.Near,nearB,nearA,baseNormal);
            Quad(a.Far,b.Far,farB,farA,baseNormal);
            if(i==1)
            {
                Quad(a.Near,nearA,bottomA,a.Keel,-Vector3.UnitX);
                Quad(a.Far,farA,bottomA,a.Keel,-Vector3.UnitX);
            }
            if(i==sections.Length-1)
            {
                Quad(b.Near,nearB,bottomB,b.Keel,Vector3.UnitX);
                Quad(b.Far,farB,bottomB,b.Keel,Vector3.UnitX);
            }
        }
    }

    void Beam(Vector3 a,Vector3 b,float startRadius,float endRadius)
    {
        const int sides=6;
        var axis=Vector3.Normalize(b-a);
        var across=Vector3.Normalize(Vector3.Cross(axis,MathF.Abs(axis.Y)<.9f?Vector3.UnitY:Vector3.UnitX));
        var other=Vector3.Cross(axis,across);
        Vector3 Ring(int i)
        {
            float angle=MathF.Tau*i/sides;
            return across*MathF.Cos(angle)+other*MathF.Sin(angle);
        }
        for(int i=0;i<sides;i++)
        {
            var u=Ring(i);var v=Ring(i+1);
            var c=a+u*startRadius;var d=a+v*startRadius;
            var e=b+v*endRadius;var f=b+u*endRadius;
            Quad(c,d,e,f,u+v);
            Tri(a,c,d,-axis);
            Tri(b,f,e,axis);
        }
    }

    void MapIslandRuins()
    {
        // Split planks at the rear still stand. The sunken roof boards
        // pitch into the left end rather than building a new ridge.
        Box(2,111,13,51,0,43);
        Box(0,112,11,49,42,49);
        Box(0,109,54,59,0,50);
        foreach(var (left,right,reach,height) in new[]{
            (1,20,52,69),(20,32,51,60),(32,48,49,68),
            (48,72,47,58),(72,97,47,65),(97,112,39,58)})
            Across(left,right,43,(13,46),(reach,height),(59,47));
        Box(2,10,1,14,0,42);Box(102,110,1,14,0,42);
        Box(34,74,0,14,0,7);
    }

    void MapIslandCabin()
    {
        Box(5,107,8,65,13,65);
        Box(0,112,3,68,10,15);
        Box(2,8,5,12,0,11);Box(104,110,5,12,0,11);
        Box(7,12,58,66,0,11);Box(100,105,58,66,0,11);
        Box(31,81,0,5,0,6);
        Box(31,81,5,12,0,10);

        // Roll the thick thatch down into eaves on both edges. The
        // side profiles taper the straw at the corners of the ridge.
        var sides=new[]{(X:0f,Swell:.77f),(X:4f,Swell:.91f),(X:13f,Swell:1f),
            (X:99f,Swell:1f),(X:108f,Swell:.91f),(X:112f,Swell:.77f)};
        var roof=new[]{(D:0f,Z:65f),(D:3f,Z:72f),(D:12f,Z:82f),(D:28f,Z:93f),
            (D:50f,Z:94f),(D:65f,Z:83f),(D:73f,Z:67f)};
        Vector3 Edge(int x,int y)
        {
            var side=sides[x];
            return P(side.X,roof[y].D,63+(roof[y].Z-63)*side.Swell);
        }
        var thickness=Vector3.UnitZ*6;
        for(int x=1;x<sides.Length;x++)
        for(int y=1;y<roof.Length;y++)
        {
            var a=Edge(x-1,y-1);var b=Edge(x,y-1);var c=Edge(x,y);var d=Edge(x-1,y);
            Quad(a,b,c,d,Vector3.UnitZ);
            Quad(a-thickness,b-thickness,c-thickness,d-thickness,-Vector3.UnitZ);
            if(y==1)Quad(a,b,b-thickness,a-thickness,Vector3.UnitY);
            if(y==roof.Length-1)Quad(d,c,c-thickness,d-thickness,-Vector3.UnitY);
            if(x==1)Quad(a,d,d-thickness,a-thickness,-Vector3.UnitX);
            if(x==sides.Length-1)Quad(b,c,c-thickness,b-thickness,Vector3.UnitX);
        }
    }

}
