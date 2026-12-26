using System.Numerics;
using StardewPBR;

internal static class GeometryTests
{
    public static void Run(Action<bool,string> check)
    {
        bool valid=true, bounded=true, registered=true, solid=true;
        var eye=Vector3.Normalize(new Vector3(0,1,1));
        var down=Vector3.Normalize(new Vector3(0,1,-1));
        foreach(var design in Enum.GetValues<Design>().Where(d=>d!=Design.None))
        {
            int w=design<Design.Chest?96:16,h=design<Design.Chest?112:30;
            var model=Builder.Make(design,w,h,Designs.Depth(design,w,h,0));
            bool Inside(Vector3 p)=>p.X>=-.001f && p.X<=w+.001f && p.Y<=.001f &&
                p.Y>=-model.Depth-.001f && p.Z>=-.001f && p.Z-p.Y<=h+.001f;
            foreach(var f in model.Faces)
            {
                valid&=MathF.Abs(f.Normal.Length()-1)<.0001f &&
                    MathF.Abs(Vector3.Dot(f.Normal,f.B-f.A))<.001f;
                bounded&=Inside(f.A)&&Inside(f.B)&&Inside(f.C);
            }
            int pixels=0;
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)if(model.Hit(x,y,out float z,out var normal))
            {
                pixels++;
                var p=ArtCamera.Surface(x+.5f,y+.5f-h,z);
                var physical=new Vector2(p.X,MathF.Sqrt(2)*Vector3.Dot(p,down));
                registered&=Vector2.Distance(physical,new Vector2(x+.5f,y+.5f-h))<.0001f &&
                    Vector2.Distance(physical,ArtCamera.Project(p+eye*12))<.0001f &&
                    float.IsFinite(normal.Z) && z>=0;
            }
            var blockers=new byte[w*h];
            model.Stamp(1,0,h,0,w,h,blockers,new int[w*h]);
            solid&=pixels>0 && blockers.Any(b=>b>0) && model.Faces.Any(f=>f.Normal.Y<0);
        }
        check(valid,"all designs have finite unit normals perpendicular to their facets");
        check(bounded,"all fitted vertices stay inside the footprint and art projection");
        check(registered,"45-degree orthographic rays coincide with art pixels after aspect conversion");
        check(solid,"every design presents a visible surface, a rear face and a shadow volume");

        var barn=Builder.Make(Design.Barn,112,107,64);
        bool joined=true;
        foreach(var d in new[]{Design.House,Design.Cottage,Design.Manor,Design.Cabin,Design.Lodge,
            Design.Barn,Design.LargeBarn,Design.DeluxeBarn,Design.Coop,Design.BigCoop,Design.DeluxeCoop,
            Design.Shed,Design.BigShed})
        {
            var triangles=Builder.Make(d,100,150,50).Faces;
            // The two internal knots of a flat ridge must be supported
            // separately. A single triangular wall would leave open corners.
            foreach(var a in triangles.Where(f=>f.Normal.Z<-.1f)
                .SelectMany(f=>new[]{f.A,f.B,f.C}).Where(p=>p.Z>90 && p.Z<100))
                joined&=triangles.Any(f=>f.Normal.Z>.1f &&
                    new[]{f.A,f.B,f.C}.Any(b=>Math.Abs(a.X-b.X)<.001f && Math.Abs(a.Z-b.Z)<.001f));
        }
        check(joined,"gable walls follow the underside of every ridge and flat crown");
        check(barn.Faces.Where(f=>f.Normal.X>.01f && f.Normal.Z>.01f)
            .Select(f=>MathF.Round(f.Normal.Z,2)).Distinct().Count()>=2 &&
            barn.Faces.Any(f=>f.Normal.X<-.1f && f.Normal.Z>.1f),"gambrel has both pitches and opposite-facing slopes");
        var chest=Builder.Make(Design.Chest,16,22,10);
        check(chest.Faces.Count(f=>f.Normal.Y>.05f && f.Normal.Z>.05f)>=6,
            "rounded chest lid has continuous inclined sections");
        check(Builder.Make(Design.Solar,16,26,6).Faces.Any(f=>f.Normal.Z>.1f && f.Normal.Y>.1f),
            "solar panel has an inclined face");
        check(Designs.Building("houses",144)!=Designs.Building("houses",288) &&
            Designs.Building("houses")!=Designs.Building("houses",144) &&
            Designs.Building("big barn")!=Designs.Building("barn"),"building upgrades select distinct architecture");
        check(Designs.FootprintMatches(63.5f,112,112,.125f,60,7,4) &&
            !Designs.FootprintMatches(63.5f,64,96,.125f,60,7,4) &&
            !Designs.FootprintMatches(63.5f,112,112,1.3f,60,7,4),
            "unnamed painted artwork must agree with its actual building footprint");
        check(Designs.Craft(12)==Design.Drum && Designs.Craft(130)==Design.Chest &&
            Designs.Craft(299,"Keg")==Design.Drum && Designs.Craft(10,null,true)==Design.Chest &&
            Designs.Small("Sprinkler")==Design.Sprinkler && Designs.Small("Weeds")==Design.None,
            "atlas, object and chest selection keep small objects distinct");
        var pond=Builder.Make(Design.Pond,80,80,66);
        var basin=new byte[80*80];
        pond.Stamp(2,0,80,0,80,80,basin,new int[basin.Length]);
        check(!pond.Hit(40,40,out _,out _) && basin[40*80+40]==0 && basin[40*80+3]>0,
            "fish pond leaves an opening in the projection and shadow field");

        var measure=new Sections.Measure();
        for(int y=0;y<24;y++)
        for(int x=y<12?1:4;x<(y<12?15:12);x++)measure.Observe(x-8,y-6);
        var profile=measure.Finish(-8,-6,16,24);
        var stem=new Sprite(Kind.Prop,4,6,16,24,30,0,Design.Figure,profile);
        var props=Proxy.Build(new[]{stem,stem with{X=25},stem with{Sections=default}});
        check(profile.L(0)==4 && profile.L(7)==1 && profile.R(7)==15 &&
            props[0].Mesh!.Hit(2,8,out _,out _) && !props[0].Mesh!.Hit(2,21,out _,out _),
            "measured shoulders are wider than the base at a clipped origin");
        check(ReferenceEquals(props[0].Mesh,props[1].Mesh) && !ReferenceEquals(props[0].Mesh,props[2].Mesh),
            "a scene shares identical solids without conflating different profiles");
        check(new Sections.Measure().Finish(0,0,16,24)==default && measure.Finish(0,0,500,24)==default,
            "empty or oversized measurements use the parametric fallback");

        const int width=96,height=96,n=width*height;
        var sprite=new Sprite(Kind.Shed,16,8,64,66,74,30,Design.Shed);
        var proxy=Proxy.Build(new[]{sprite})[0];
        var owner=new int[n];
        for(int y=0;y<66;y++)
        for(int x=0;x<64;x++)
            if(proxy.Mesh!.Hit(x,y,out _,out _))owner[(y+8)*width+x+16]=1;
        var frame=new Frame(width,height,Enumerable.Repeat((byte)90,n*3).ToArray(),owner,
            new[]{new Sprite(Kind.Ground,0,0,width,height),sprite},Array.Empty<Vector2>());
        var scene=new Scene(frame);
        var contact=scene.Pick(39,23);
        var direct=proxy.Intersect(39.5f,23.5f);
        check(contact.Owner==1 && contact.Point.Z==direct.Z && contact.Normal==direct.Normal &&
            contact.Screen==new Vector2(39.5f,23.5f),"contact, lighting and inspector share the same roof");
        var side=new uint[n];
        var camera=new Survey(width,height,new Orbit(90,45),false,side);
        camera.Draw(scene);
        check(Enumerable.Range(0,n).Any(i=>camera.SurfaceAt(i%width,i/width)?.Z>20),
            "edge-on inspector retains the building volume");
        var lifted=Proxy.Build(new[]{sprite with{X=-10,Y=-8,BaseY=58}},(_,_)=>12)[0];
        var field=new byte[n];var ids=new int[n];
        lifted.Rasterize(1,width,height,field,ids);
        check(ids[66*width+16]==1 && field[66*width+16]>12 && field[36*width+16]==0 &&
            lifted.Intersect(13.5f,7.5f)==direct,"cropped raised foundation moves shadow columns with the roof");
        int miss=8*width+16,excess=60*width+35,hidden=60*width+36;
        var changed=(int[])owner.Clone();
        changed[miss]=1;changed[excess]=0;changed[hidden]=2;
        var diff=new Scene(frame with{Owner=changed,Sprites=frame.Sprites.Append(new Sprite(Kind.Farmer,36,60,1,1)).ToArray()});
        var renderer=new Lighting(diff);
        var colors=new uint[n];
        renderer.Render(colors,0,0,Layer.Compare,default);
        check(colors[miss]==0xff18bdff && colors[excess]==0xff8552fc &&
            colors[hidden]==0xff5a5a5a && colors.Contains(0xfffff038u),
            "comparison marks missed art and exposed excess, respecting foreground owners");
        renderer.Render(colors,0,0,Layer.Original,default);
        check(colors.All(v=>v==0xff5a5a5a),"switching to Original restores exact source colors");
    }
}
