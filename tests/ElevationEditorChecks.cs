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
        var (art,tint)=TerrainOverlay.Build(hard);
        check(art.Length==W*H && tint.Length==art.Length && art[index]==0xff795218 &&
            tint[index]==ElevationScale.Color(hard.Height[index]*z.ZScale),
            "the terrain overlay retains the original sprite RGB and registers its color to the same texel");
        int cliffRow=face[face.Length/2];
        var wall=TerrainOverlay.Pick(hard,x,cliffRow);
        check(wall is Vector3 hit && MathF.Abs(hit.Y-20*C)<.12f &&
            MathF.Abs(ArtCamera.Project(hit).Y-(cliffRow+.5f))<.001f &&
            TerrainOverlay.Pick(hard,-1,cliffRow)==null,
            "drawing over a painted cliff uses its world contact while keeping the game-view projection");

        Storage(check,frame,pinEdges);
    }

    static void Storage(Action<bool,string> check,Frame frame,ElevationEdits pinEdges)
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
