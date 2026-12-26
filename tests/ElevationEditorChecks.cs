using System.Numerics;

namespace StardewPBR;

internal static class ElevationEditorChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const int W=160,H=160,Cells=40,C=ElevationEdits.Cell;
        var z=Reconstruction.Game;
        var cut=CliffEdge.Trace((9,20),(32,20)).ToArray();
        var native=new float[Cells*Cells];
        var locked=new bool[native.Length];

        var smooth=new ElevationField(0,0,Cells,Cells,native,locked,
            new(new[]{new HeightPin(17,18,16)},Array.Empty<CliffEdge>()),z.ZScale,_=>null);
        check(MathF.Abs(smooth.Sample(17,18,.5f,.5f)*z.ZScale-16)<.001f &&
            smooth.Sample(17,18,.5f,1)==smooth.Sample(17,19,.5f,0) &&
            smooth.Sample(17,18,1,.5f)==smooth.Sample(18,18,0,.5f),
            "height pins keep their physical height and share smooth uncut boundaries");
        var cliff=new ElevationField(0,0,Cells,Cells,native,locked,
            new(Array.Empty<HeightPin>(),cut),z.ZScale,_=>36);
        check(MathF.Abs(cliff.Sample(20,19,.5f,1)-cliff.Sample(20,20,.5f,0)-36)<.001f &&
            cliff.Sample(20,19,.5f,0)==cliff.Sample(20,18,.5f,1),
            "only a marked hard edge separates the two height fields and the painted rise sets the wall height");
        var offset=new ElevationField(0,0,Cells,Cells,native,locked,
            new(new[]{new HeightPin(20,20,8),new HeightPin(20,19,12)},cut),z.ZScale,_=>36);
        check(MathF.Abs(offset.Sample(20,20,.5f,.5f)*z.ZScale-8)<.001f &&
            MathF.Abs(offset.Sample(20,19,.5f,.5f)-offset.Sample(20,20,.5f,.5f)-36)<.001f,
            "a painted cliff keeps its measured drop when conflicting pins change its datum");
        check(CliffEdge.Trace((2,6),(8,1)).ToHashSet().SetEquals(CliffEdge.Trace((8,1),(2,6))),
            "diagonal strokes form the same connected edges in either drawing direction");

        const float guideHeight=24;
        var start=CliffEdge.StrokeVertex(112,64,guideHeight,null);
        var next=CliffEdge.StrokeVertex(88,66.2f,guideHeight,start);
        var end=CliffEdge.StrokeVertex(64,64.8f,guideHeight,next);
        var straight=CliffEdge.Trace(start,next).Concat(CliffEdge.Trace(next,end)).ToArray();
        check(straight.Length==12 && straight.All(edge=>edge.AlongX && edge.Y==22),
            "a leftward cliff stroke stays in one row despite pointing near a grid boundary");
        var diagonal=CliffEdge.StrokeVertex(60,60,guideHeight,end);
        check(diagonal.Y==21 && diagonal.X==15,
            "a deliberate change in drag direction still changes the cliff line");
        var guides=ElevationEdits.Empty.WithCliffStroke(straight,guideHeight);
        var trimmed=guides.Erase((x,y)=>x==16 && y==22);
        check(trimmed.Edges.Length==11 && Enumerable.Range(0,trimmed.Edges.Length)
                .All(i=>trimmed.GuideHeight(i)==guideHeight && trimmed.Edges[i].Y*ElevationEdits.Cell-guideHeight==64),
            "erasing one segment keeps the remaining guides aligned to the original art row");

        bool Painted(int y)=>(y>=80 && y<116 && y!=94) || y==77;
        var crest=CliffContours.Find(Painted,83,CliffLine.Crest);
        var toe=CliffContours.Find(Painted,114,CliffLine.Toe);
        check(crest==new CliffContours.Course(80,116) && toe==crest &&
            CliffContours.Find(Painted,90,CliffLine.Crest)==null,
            "sprite snap finds the front crest and toe through small paint gaps and ignores distant contours");

        var plan=new CliffEdge(18,29,true);
        var fromTop=new CliffFront(plan,80,116,true,false,true,true);
        var fromToe=new CliffFront(plan with {Y=27},80,119,false,true,true,true);
        var matched=ElevationEdits.Empty.WithCliffStroke(new[]{plan},36,
            new Dictionary<CliffEdge,CliffFront>{{plan,fromTop}});
        matched=matched.WithCliffStroke(new[]{fromToe.Edge},0,
            new Dictionary<CliffEdge,CliffFront>{{fromToe.Edge,fromToe}});
        var paired=matched.Fronts.Single();
        check(matched.Edges.SequenceEqual(new[]{plan}) && paired.Crest==80 && paired.Toe==119 && paired.Rise==39 &&
            paired.CrestDrawn && paired.ToeDrawn,
            "crest and toe strokes update one plan edge and use the difference in painted rows");
        var single=matched.WithCliffStroke(new[]{new CliffEdge(17,29,false)},0,single:true);
        check(single.Fronts.Length==1 && single.SingleEdges.SequenceEqual(new[]{new CliffEdge(17,29,false)}),
            "side and back guides create a single boundary without a second front line");
        var measured=new ElevationField(0,0,Cells,Cells,native,locked,matched,z.ZScale,
            edge=>edge==plan?paired.Rise:null,edge=>edge==plan?plan.Y*C-paired.Toe:null);
        check(MathF.Abs(measured.Sample(plan.X,plan.Y-1,.5f,.5f)-36)<.001f &&
            MathF.Abs(measured.Sample(plan.X,plan.Y,.5f,.5f)+3)<.001f,
            "the measured front sets both the physical toe and crest from its projected rows");

        var frame=new Frame(W,H,new byte[3*W*H],new int[W*H],
            new[]{new Sprite(Kind.Ground,0,0,W,H)},Array.Empty<Vector2>(),
            Tiles:new TileInfo[W/16*(H/16)]){Reconstruction=z,Area=new(0,0,W,H)};
        var scene=new Scene(frame with {ElevationEdits=new(new[]{new HeightPin(17,18,16)},Array.Empty<CliffEdge>())});
        bool NoFaces(Terrain map)=>Enumerable.Range(0,W*H).All(i=>!map.IsFace(i));
        check(scene.Terrain!.HasElevationEdits && NoFaces(scene.Terrain) &&
            Enumerable.Range(0,W*H).Any(i=>scene.Terrain.Edited(i) && scene.Height[i]>12),
            "a pin rebuilds ground shading without synthesizing a cliff");
        var pinEdges=new ElevationEdits(new[]{new HeightPin(20,19,18),new HeightPin(20,20,0)},cut);
        var hard=new Scene(frame with {ElevationEdits=pinEdges});
        int x=20*C+2;
        var face=Enumerable.Range(0,H).Where(y=>hard.Terrain!.IsFace(y*W+x)).ToArray();
        check(face.Length>1 && face.All(y=>MathF.Abs(hard.Pick(x,y).Point.Y-20*C)<.12f) &&
            hard.Terrain!.AuthoredWalls.Count>0,
            "an authored drop projects as a vertical face and registers in cursor picking");
        check(Enumerable.Range(0,H).All(y=>!hard.Terrain!.IsFace(y*W+4)),
            "a cliff stroke does not erect a wall beyond its endpoints");

        int artX=2,artY=8,index=artY*W+artX;
        frame.Rgb[index*3]=24;
        frame.Rgb[index*3+1]=82;
        frame.Rgb[index*3+2]=121;
        var (art,gray,range)=TerrainOverlay.Build(hard);
        check(art.Length==W*H && gray.Length==art.Length && art[index]==0xff795218 &&
            gray[index]==TerrainHeightRange.Gray(range.Shade(hard.Height[index]*z.ZScale)),
            "the elevation view samples the same texel as the sprite and encodes height without its RGB");
        check(range.Max>range.Min && gray.Contains(0xff000000) && gray.Contains(0xffffffff) &&
            gray.All(p=>(p&255)==((p>>8)&255) && (p&255)==((p>>16)&255)),
            "nonflat elevation spans black to white over the captured area with no color channels");
        var f9=new uint[W*H];
        new Lighting(hard).Render(f9,0,0,Layer.Height,Options.Default);
        check(f9.Contains(0xff000000) && f9.Contains(0xffffffff),
            "the F9 height layer uses the full range of its visible surfaces");
        var (_,flatGray,flatRange)=TerrainOverlay.Build(new Scene(frame));
        check(flatRange.Min==flatRange.Max && flatGray.All(p=>p==0xff808080),
            "a flat captured area has a uniform middle gray");

        var column=CliffFaceColumn.Between(100,66,94,z.ZScale);
        check(column is { } visibleFace && visibleFace.Crest==66 && visibleFace.Toe==94 &&
            MathF.Abs(visibleFace.Rise-28*z.ZScale)<.001f &&
            new TerrainHeightRange(0,32).Shade(visibleFace.CrestZ)>new TerrainHeightRange(0,32).Shade(visibleFace.ToeZ) &&
            CliffFaceColumn.Between(100,66,null,z.ZScale)==null &&
            CliffFaceColumn.Between(100,94,66,z.ZScale)==null,
            "cliff shading follows the paired edges and physical rise without shading gaps or crossed guides");
        int cliffRow=face[face.Length/2];
        var wall=TerrainOverlay.Pick(hard,x,cliffRow);
        check(wall is Vector3 hit && MathF.Abs(hit.Y-20*C)<.12f &&
            MathF.Abs(ArtCamera.Project(hit).Y-(cliffRow+.5f))<.001f &&
            TerrainOverlay.Pick(hard,-1,cliffRow)==null,
            "drawing over a painted cliff uses its world contact while keeping the game-view projection");

        Storage(check,frame,pinEdges,single);
    }

    static void Storage(Action<bool,string> check,Frame frame,ElevationEdits pinEdges,ElevationEdits guides)
    {
        string root=Path.Combine(Path.GetTempPath(),"pbr-edits-"+Guid.NewGuid().ToString("N"));
        try
        {
            string oldBuild=Path.Combine(root,"StardewPBRLauncher","builds",new string('a',40),"Mods","StardewPBR");
            string newBuild=Path.Combine(root,"StardewPBRLauncher","builds",new string('b',40),"Mods","StardewPBR");
            string dataPath=Path.Combine(root,"profile"),notesFile=Path.Combine(root,"repo","world-notes.json");
            var shared=ElevationFiles.StorageDirectory(null,notesFile,dataPath);
            check(shared==Path.Combine(root,"repo","terrain-edits") &&
                ElevationFiles.StorageDirectory(null,"world-notes.json",dataPath)==
                    Path.Combine(dataPath,"StardewPBR","terrain-edits") &&
                ElevationFiles.StorageDirectory("my-world","world-notes.json",dataPath)==
                    Path.Combine(dataPath,"StardewPBR","my-world"),
                "terrain files have a stable location outside versioned mod installs");

            string legacy=Path.Combine(oldBuild,"terrain-edits","1");
            Directory.CreateDirectory(legacy);
            File.WriteAllText(Path.Combine(legacy,"Farm.json"),System.Text.Json.JsonSerializer.Serialize(pinEdges));
            var map=TerrainMapKey.From(@"Maps\Farm","Farm");
            var hilltop=TerrainMapKey.From("Maps/Farm_Mining","Farm");
            var installed=new ElevationFiles(shared,ElevationFiles.LegacyInstallations(newBuild));
            var imported=installed.Read(map,"1","Farm");
            check(imported.Pins.ToHashSet().SetEquals(pinEdges.Pins) && imported.Edges.ToHashSet().SetEquals(pinEdges.Edges) &&
                File.Exists(Path.Combine(shared,map.FileName)) && File.Exists(Path.Combine(legacy,"Farm.json")),
                "an earlier launcher's edits are imported into the shared model and the source remains intact");

            var restarted=new ElevationFiles(shared);
            var loaded=restarted.Read(TerrainMapKey.From("maps/farm","Farm"),"2","Farm");
            check(loaded.Pins.SequenceEqual(imported.Pins) && loaded.Edges.SequenceEqual(imported.Edges) &&
                !restarted.Read(hilltop,"2","Farm").HasEdits &&
                TerrainMapKey.From("Maps/Shed","Shed","shed-a")!=TerrainMapKey.From("Maps/Shed","Shed","shed-b"),
                "a fresh installation and another save get the same model while layout variants stay separate");

            var first=new Scene(frame with {ElevationEdits=imported});
            var rebuilt=new Scene(frame with {ElevationEdits=loaded});
            check(first.Height.SequenceEqual(rebuilt.Height) && first.Terrain!.AuthoredWalls.Count>0 &&
                first.Terrain.AuthoredWalls.SequenceEqual(rebuilt.Terrain!.AuthoredWalls) &&
                first.Terrain.Support(82,80)==rebuilt.Terrain.Support(82,80),
                "rebuilding a map from disk reproduces corrected surfaces, physical walls and support heights");

            var addedPin=new HeightPin(22,22,24);
            var otherPin=new HeightPin(23,22,12);
            var otherCut=new CliffEdge(15,14,false);
            var stroke=loaded with {Pins=loaded.Pins.Append(addedPin).ToArray()};
            var otherStroke=new ElevationEdits(loaded.Pins.Append(otherPin).ToArray(),loaded.Edges.Append(otherCut).ToArray());
            installed.Update(map,"1","Farm",loaded,stroke);
            var combined=restarted.Update(map,"2","Farm",loaded,otherStroke);
            var undone=installed.Update(map,"1","Farm",stroke,loaded);
            check(combined.Pins.Contains(addedPin) && combined.Pins.Contains(otherPin) &&
                !undone.Pins.Contains(addedPin) && undone.Pins.Contains(otherPin) && undone.Edges.Contains(otherCut),
                "concurrent strokes and undo preserve other contributors' pins and edges");

            bool conflict=false;
            try
            {
                var rival=loaded with {Pins=loaded.Pins.Append(otherPin with {Height=20}).ToArray()};
                installed.Update(map,"1","Farm",loaded,rival);
            }
            catch(InvalidOperationException){conflict=true;}
            check(conflict && restarted.Read(map,"2","Farm").Pins.Contains(otherPin),
                "a stale change to the same pin leaves the saved correction intact");
            installed.Update(map,"1","Farm",undone,ElevationEdits.Empty);
            check(!installed.Read(map,"1","Farm").HasEdits,
                "erasing the shared model does not reimport the legacy strokes");

            var guideMap=TerrainMapKey.From("Mods/BallRoller.StardewPBR/ReviewYard/1","StardewPBR_ReviewYard_1");
            var nextSection=TerrainMapKey.From("Mods/BallRoller.StardewPBR/ReviewYard/2","StardewPBR_ReviewYard_2");
            var saved=installed.Update(guideMap,"1","Farm",ElevationEdits.Empty,guides);
            var restored=restarted.Read(guideMap,"2","Farm");
            check(restored.Fronts.SequenceEqual(saved.Fronts) && restored.SingleEdges.SequenceEqual(saved.SingleEdges) &&
                restored.CliffGuideHeights!.SequenceEqual(saved.CliffGuideHeights!) &&
                !restarted.Read(nextSection,"2","StardewPBR_ReviewYard_2").HasEdits,
                "both front lines, single edges and their guides survive reopening the shared map model");
            var originalFront=restored.Fronts.Single();
            var change=originalFront with {Toe=originalFront.Toe+4,ToeDrawn=true};
            var next=restored.WithCliffStroke(new[]{change.Edge},28,
                new Dictionary<CliffEdge,CliffFront>{{change.Edge,change}});
            var edited=installed.Update(guideMap,"1","Farm",restored,next);
            var independent=restarted.Update(guideMap,"2","Farm",restored,
                restored with {Pins=new[]{new HeightPin(23,14,12)}});
            var undoneGuide=installed.Update(guideMap,"1","Farm",edited,restored);
            check(independent.Fronts.Single().Toe==change.Toe && undoneGuide.Fronts.Single()==originalFront &&
                undoneGuide.Pins.Length==1,
                "front profile updates and undo survive concurrent changes elsewhere in the shared model");

            var source=new MapRegion(12,24,32,16);
            var surfaceEdits=new MapSurfaceEdits(new[]{new CliffCourse(source,0,32)},
                new[]{new RaisedShelf(source,32)},new[]{source},new[]{source},
                new[]{new RecessedBackdrop(source,44)});
            var model=new {Version=1,Map=map.Value,Pins=Array.Empty<HeightPin>(),Edges=Array.Empty<CliffEdge>(),
                Surfaces=surfaceEdits};
            File.WriteAllText(Path.Combine(shared,map.FileName),System.Text.Json.JsonSerializer.Serialize(model));
            var editsBefore=installed.Read(map,"1","Farm");
            var withPin=installed.Update(map,"1","Farm",editsBefore,pinEdges);
            var surfaces=restarted.Read(map,"2","Farm").Surfaces;
            check(surfaces!=null && surfaces.Cliffs.SequenceEqual(surfaceEdits.Cliffs) &&
                surfaces.Shelves.SequenceEqual(surfaceEdits.Shelves) &&
                surfaces.LowGround.SequenceEqual(surfaceEdits.LowGround) &&
                surfaces.PondBanks.SequenceEqual(surfaceEdits.PondBanks) &&
                surfaces.Backdrops.SequenceEqual(surfaceEdits.Backdrops) && withPin.HasEdits &&
                restarted.Read(hilltop,"2","Farm").Surfaces==null,
                "editing height pins preserves the layout's saved cliffs, terrain, banks and backdrops");

            string future=Path.Combine(shared,hilltop.FileName);
            const string unsupported="{\"Version\":2,\"Map\":\"maps/farm_mining\",\"Pins\":[],\"Edges\":[]}";
            File.WriteAllText(future,unsupported);
            bool refused=false;
            try {installed.Update(hilltop,"1","Farm",ElevationEdits.Empty,pinEdges);}
            catch(InvalidDataException){refused=true;}
            check(refused && File.ReadAllText(future)==unsupported,
                "an unsupported terrain file remains intact when an older editor tries to save");
        }
        finally {Directory.Delete(root,true);}
    }
}
