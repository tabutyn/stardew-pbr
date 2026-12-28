using System.Numerics;
using StardewPBR;

internal static class FarmGroundChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const int w=96,h=64;
        uint Ink(int id,int u,int v)=>id switch
        {
            175=>0xff00b830,329 or 380 or 351=>0xff106620,
            777 when u<6+v/3=>0xff00b830,777=>0xff106620,_=>0xff4466bb
        };
        byte[] Field(int left,int width)
        {
            int stride=width/16+2;
            var ids=Enumerable.Range(0,stride*(h/16+2)).Select(i=>(i%stride-1+left) switch
                {<2=>587,2=>175,3=>777,_=>351}).ToArray();
            return GroundTiers.Fit(width,h,ids,Ink)!;
        }
        var field=Field(0,w);
        var tiles=new TileInfo[w*h/256];
        var frame=new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles)
            {Reconstruction=Reconstruction.Game,TurfHeights=field};
        var scene=new Scene(frame);
        var terrain=scene.Terrain!;
        var offset=new Scene(frame with {Area=new(160,80,w,h)});
        check(GroundSprite.At(offset,240.5f,100.5f+scene.Height[20*w+80],scene.Height[20*w+80]) &&
            !GroundSprite.At(offset,240.5f,130.5f,30) && !GroundSprite.At(offset,140,101,1),
            "ground notes respect the displayed window and reject an actor in front of the grass");
        int i=20*w;
        check(scene.Height[i+12]==0 && scene.Height[i+38]==1 && scene.Height[i+80]==2 &&
            terrain.FloorAt(i+80)==2 && scene.FootSupport(80,20)==2 &&
            terrain.WithEdits(frame).Height(i+80)==2,
            "dirt, light grass and dark grass seat feet and shadow floors once at zero, one and two pixels");
        check(Enumerable.Range(28,8).All(x=>terrain.Height(i+x+1)>=terrain.Height(i+x) &&
            terrain.Height(i+x+1)-terrain.Height(i+x)<=.5f) && terrain.Height(i+31) is >0 and <1 &&
            scene.SurfaceNormal[i+31].X<0 && !terrain.IsFace(i+31) &&
            terrain.Height(17*w+56)>terrain.Height(30*w+56),
            "the turf bevel follows a curved painted boundary and keeps its upward ground normals");
        var crop=Field(2,32);
        check(Enumerable.Range(0,crop.Length).All(j=>crop[j]==field[j/33*(w+1)+32+j%33]),
            "the cropped grass halo matches every vertex on both sides of the capture");
        var water=(TileInfo[])tiles.Clone();
        water[10]=new(true);
        var wet=new Terrain(frame with {Tiles=water},water);
        var original=new Terrain(frame with {Tiles=water,TurfHeights=null},water);
        check(wet.Height(i+74)==original.Height(i+74) && wet.Height(i+83)>0 &&
            Enumerable.Range(0,h-1).All(y=>wet.Height(y*w+74)-wet.Height((y+1)*w+74)<=.5f ||
                y is 15 or 31),
            "a protected water tile is unchanged and the grass rolls onto its dry rim");
        var indoor=new Terrain(frame with {Indoors=true},tiles);
        check(indoor.Height(i+80)==0 && GroundTiers.Fit(w,h,
            Enumerable.Repeat(587,48).ToArray(),Ink)==null,
            "interiors and a dirt-only map do not acquire turf");

        var overlay=GroundTiers.Fit(w,h,Enumerable.Repeat(351,48).ToArray(),Ink,new(){(18,175)});
        check(overlay![24*(w+1)+24]==16 && overlay[24*(w+1)+8]==32 &&
            GroundTiers.GrassOverlay(326) && !GroundTiers.GrassOverlay(129),
            "an upper ground layer can lighten turf while painted roots remain separate");

        var cut=new TerrainLineBuilder();
        cut.Wall(new (int,int)[]{(8,8),(60,8)},new (int,int)[]{(8,56),(60,56)});
        cut.Edge((8,8),(8,56));
        cut.Edge((60,8),(60,56));
        var clean=cut.Finish();
        var arm=clean.Stencils.First(s=>s.Line==CliffLine.Single && s.AX==8 && s.AY==30);
        var doubled=clean with {Stencils=clean.Stencils.Append(arm with {BY=33}).ToArray()};
        var network=new CliffNetwork(doubled);
        check(network.Faces().Count()==1 && network.Drawing.Stencils.Length==doubled.Stencils.Length,
            "a short duplicated side chord cannot split an entire wall or rewrite the draft");

        var farm=new Frame(w,h,frame.Rgb,frame.Owner,frame.Sprites,Array.Empty<Vector2>(),
            Tiles:tiles,Area:new(48,944,w,h),FarmCliffs:true)
            {Reconstruction=Reconstruction.Game,NativeFarmCourses=true,Profiles=new SpriteProfiles(w,h)};
        farm.Profiles.FarmForeground.Add((0,32));
        var rear=new Scene(farm);
        check(rear.Terrain!.FarmBack(39*w+8) && rear.Height[46*w+8]>=50 &&
            rear.FootSupport(8,47)==0 && rear.Terrain.FloorAt(46*w+8)==0 &&
            rear.FootSupport(8,52)>=50,
            "the south Farm lip hides low feet while its own turf stays high");
        var rearMesh=Survey.Prepare(rear);
        check(rearMesh.Ground.Any(p=>p.A.Z==0 && p.D.Z==0 && Math.Abs(p.A.Y-p.D.Y)>40),
            "the walkable floor continues behind the raised foreground grass in model preview");
        var side=farm with {Area=new(592,0,w,h),Profiles=new SpriteProfiles(w,h)};
        side.Profiles.FarmSides.Add((32,32,false));
        var ledge=new Terrain(side,tiles);
        check(ledge.Height(39*w+42)>50 && ledge.IsFace(39*w+44) && ledge.Height(39*w+44) is >15 and <40 &&
            ledge.Height(39*w+47)==0,"the dark band of the Farm side rock descends beside the level grass");

        uint Stone(int id,int u,int v)=>0xff445577;
        uint Tuft(int id,int u,int v)=>id is 446 or 447 or 448 && v is >=5 and <10 && u is >4 and <12?
            0xff228819:Stone(id,u,v);
        var sprigs=new CliffProfile(new(446,447,448,542),Stone,spring:Tuft);
        check(new[]{7,23,39}.All(row=>sprigs.Relief(8,row)>sprigs.Relief(2,row)+1.5f) &&
            sprigs.Columns[8]?.Lip==sprigs.Columns[2]?.Lip,
            "three layers of grass project out of the stone without raising the cliff crest");
        var shrine=new TileInfo[w*160/256];
        for(int part=0;part<3;part++)
        {
            var profile=new CliffProfile(new(part==1?468:467,1906+part,1931+part,1956+part),Stone);
            shrine[7*6+1+part]=new(false,CliffFoot:1956+part,Cliff:profile);
        }
        var altar=new Terrain(new Frame(w,160,new byte[w*160*3],new int[w*160],
            new[]{new Sprite(Kind.Ground,0,0,w,160)},Array.Empty<Vector2>(),Tiles:shrine,
            Area:new(96,0,w,160),FarmCliffs:true){Profiles=new SpriteProfiles(w,160),
            Reconstruction=Reconstruction.Game,NativeFarmCourses=true},shrine);
        check(altar.Height(112*w+36)==11 && altar.Height(115*w+40)==11 &&
            altar.Height(123*w+40)<6 && altar.Height(101*w+40)>19,
            "the shrine has a continuous projecting ledge, upright tablet and grounded front across the tile seams");

        var stump=Builder.Make(Design.MapFarmStump,16,32,14);
        check(stump.WorldFaces.Length>100 && stump.Hit(9,11,out _,out var n) && n.Z>.9f &&
            stump.Hit(8,25,out _,out _),"a single round sawn stump includes the cut top and roots across both tiles");
    }
}
