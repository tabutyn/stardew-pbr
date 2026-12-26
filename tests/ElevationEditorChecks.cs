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

        string root=Path.Combine(Path.GetTempPath(),"pbr-edits-"+Guid.NewGuid().ToString("N"));
        try
        {
            var file=new ElevationFiles(root);
            file.Write("1","Farm",pinEdges);
            var loaded=file.Read("1","Farm");
            check(loaded.Pins.SequenceEqual(pinEdges.Pins) && loaded.Edges.SequenceEqual(pinEdges.Edges) &&
                !file.Read("2","Farm").HasEdits && !file.Read("1","Forest").HasEdits,
                "terrain edits round-trip and remain scoped to the active save and location");
            file.Write("1","Farm",guides);
            var savedGuides=file.Read("1","Farm");
            check(loaded.GuideHeight(0)==null && savedGuides.Edges.SequenceEqual(guides.Edges) &&
                savedGuides.CliffGuideHeights!.SequenceEqual(guides.CliffGuideHeights!),
                "saved cliffs retain their projection guide and older stroke files remain valid");
            file.Write("1","Farm",ElevationEdits.Empty);
            check(!file.Read("1","Farm").HasEdits,"reversing an edit clears the persisted marks");
        }
        finally {Directory.Delete(root,true);}
    }
}
