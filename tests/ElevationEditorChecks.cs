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

        JoinedElevations(check);
        DoorAndStrokeContacts(check);
        StandardFarmDrawing(check);
        BackwoodsDrawing(check);
        ForestDrawing(check);
        GroveLandings(check);
        BaseJunctions(check);
        ProjectedGuides(check);
        ContourCourses(check);
        TerrainCanvas(check);
        EraseAndNudge(check);
        ContinuousBase(check);
        UnifiedCrests(check);
        PixelStencil(check);
        FacetedWalls(check);
        CliffRetracing(check);
        ReturnStrokes(check);
        StraightStrokes(check);
        BentStrokes(check);
        PixelEdgeStrokes(check);
        PaintedBaseGuides(check);
        CliffToolRole(check);
        RedrawnJunction(check);
        SurveySeeds(check);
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
        int? crest=CliffContours.SnapRow(Painted,83,CliffLine.Crest);
        int? toe=CliffContours.SnapRow(Painted,114,CliffLine.Toe);
        check(crest==80 && toe==116 && CliffContours.SnapRow(Painted,90,CliffLine.Crest)==null,
            "sprite snap finds only the chosen front edge and ignores distant paint");
        int? hiddenCrest=CliffContours.SnapRow(y=>y is >=80 and <=83,82,CliffLine.Crest);
        check(hiddenCrest==80,"a short exposed strip is enough to snap a crest with the base hidden");

        var plan=new CliffEdge(18,29,true);
        var fromTop=CliffFront.Trace(plan,CliffLine.Crest,82,hiddenCrest);
        var fromToe=CliffFront.Trace(plan with {Y=27},CliffLine.Toe,119,null);
        var crestOnly=ElevationEdits.Empty.WithCliffStroke(new[]{plan},36,
            new Dictionary<CliffEdge,CliffFront>{{plan,fromTop}});
        var legacyGuess=fromTop with {Toe=116,ToeSnap=true};
        check(fromTop.Toe==null && fromTop.Rise==null && fromTop.CrestSnap &&
            legacyGuess.ToeGuide==null && legacyGuess.Rise==null,
            "a crest stroke stores only the crest and an old guessed base cannot change the wall rise");
        var previousToe=ElevationEdits.Empty.WithCliffStroke(new[]{fromToe.Edge},0,
            new Dictionary<CliffEdge,CliffFront>{{fromToe.Edge,fromToe}});
        var independentEdges=previousToe.WithCliffStroke(new[]{plan},36,
            new Dictionary<CliffEdge,CliffFront>{{plan,fromTop}});
        check(independentEdges.Fronts.Length==2 && independentEdges.Fronts.All(front=>front.Rise==null),
            "drawing a crest beside an existing base does not join the two");
        var matched=crestOnly.WithCliffStroke(new[]{fromToe.Edge},0,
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
        var rim=CliffEdge.Trace((9,plan.Y),(32,plan.Y)).ToArray();
        var rimGuides=rim.Select(edge=>fromTop with {Edge=edge}).ToArray();
        var openFront=new ElevationEdits(Array.Empty<HeightPin>(),rim){Fronts=rimGuides};
        var draftLayout=CliffLayout.Fit(openFront,z.ZScale);
        check(draftLayout.Edits.Fronts.Length==rim.Length && draftLayout.OpenEnds.Count==2 &&
              new Scene(frame with {ElevationEdits=openFront}).Terrain!.AuthoredWalls.Count==0,
            "an unfinished front retains every editable guide without cutting a wall");
        var pairedRim=openFront with {
            Fronts=rim.Select(edge=>new CliffFront(edge with {Y=20},80,120,true,true)).ToArray(),
            Edges=rim.Select(edge=>edge with {Y=20}).ToArray()};
        var fittedRim=new Scene(frame with {ElevationEdits=pairedRim});
        var seated=fittedRim.Terrain!.AuthoredWalls.Where(wall=>
            wall.A.X>=72 && wall.A.X<76 && wall.Normal.Y>0).ToArray();
        check(seated.Length==4 && seated.All(wall=>MathF.Abs(wall.A.Y-wall.A.Z-80)<.001f &&
            wall.A.Z==40 && wall.D.Z==0 && MathF.Abs(wall.D.Y-wall.D.Z-120)<.001f),
            "a measured open cliff fits its painted crest and toe on the native floor without a rear guide");
        var raster=fittedRim.Terrain!;
        int painted=Enumerable.Range(60,80).FirstOrDefault(y=>raster.Edited(y*W+74),-1);
        var owned=new Vector3(74.5f,painted+300.5f,300);
        check(painted>=0 && raster.ReplacesInferredCliff(owned),
            "an authored wall owns the painted rock even when the old proxy reconstructed another plan depth");
        int untouched=Enumerable.Range(0,W*H).FirstOrDefault(i=>!raster.Edited(i),-1);
        var independent=new Vector3(untouched%W+.5f,untouched/W+1024.5f,1024);
        check(untouched>=0 && !raster.ReplacesInferredCliff(independent),
            "an unclaimed texel outside the solved footprint keeps its native geometry");
        var (_,seatedGray,seatedRange)=TerrainOverlay.Build(fittedRim);
        check(seatedRange.Max>=39*z.ZScale && seatedGray[74*W+74]!=seatedGray[128*W+74],
            "the raised ground and lower floor produce separate continuous surfaces in the height view");
        var standaloneEdits=WithReturn(openFront);
        var standalone=new Scene(frame with {ElevationEdits=standaloneEdits});
        var rebuiltCrest=standalone.Terrain!.AuthoredWalls
            .Where(wall=>wall.Normal.Y>.5f && wall.A.X>=plan.X*C && wall.A.X<plan.Next.X*C).ToArray();
        check(rebuiltCrest.Length==C && rebuiltCrest.All(wall=>wall.A.Z==36 && wall.B.Z==36 &&
                wall.C.Z==0 && wall.D.Z==0 && wall.A.Y-wall.A.Z==fromTop.CrestGuide),
            "rebuilding a crest-only wall uses the drawn top and leaves the native lower ground at its height");

        ElevationEdits WithReturn(ElevationEdits edits)
        {
            var first=edits.Edges[0];
            var last=edits.Edges[^1].Next;
            int rear=first.Y-9;
            var sides=CliffEdge.Trace((first.X,first.Y),(first.X,rear))
                .Concat(CliffEdge.Trace((first.X,rear),(last.X,rear)))
                .Concat(CliffEdge.Trace((last.X,rear),last));
            float height=edits.Fronts[0].TargetHeight is float target?target/z.ZScale:
                first.Y*C-edits.Fronts[0].CrestGuide!.Value;
            return edits.WithCliffStroke(sides.ToArray(),height,single:true);
        }

        var obscured=(bool[])locked.Clone();
        obscured[plan.Y*Cells+plan.X]=true;
        var cropped=new ElevationField(0,0,Cells,Cells,native,obscured,crestOnly,z.ZScale,_=>null,
            paintedCrest:_=>36);
        check(cropped.Changed(plan.X,plan.Y-1) && !cropped.Changed(plan.X,plan.Y) &&
            cropped.Sample(plan.X,plan.Y-1,.5f,.5f)==36,
            "the upper shelf still saves its height when the lower shelf is outside the drawable terrain");

        var legacyLine=rimGuides.Select(front=>front with {Edge=front.Edge with {Y=20}}).ToArray();
        var legacyEdges=legacyLine.Select(front=>front.Edge).ToArray();
        var savedLine=new ElevationEdits(Array.Empty<HeightPin>(),legacyEdges){Fronts=legacyLine};
        var selectedLine=savedLine.RetargetCrests(legacyEdges.ToHashSet(),16);
        var projected=CliffLayout.Fit(selectedLine,z.ZScale).Edits;
        check(projected.Fronts.All(front=>front.Edge.Y==27 && front.CrestGuide==80 &&
                front.TargetHeight==16 && front.ToeGuide==null) &&
            projected.Edges.All(edge=>edge.Y==27) && savedLine.Edges.All(edge=>edge.Y==20),
            "a saved flat crest moves in plan to meet the selected height without moving its projected line");

        var fixedCrest=projected.Fronts.Single(front=>front.Edge.X==plan.X).Edge;
        var coveredBase=(bool[])locked.Clone();
        coveredBase[fixedCrest.Y*Cells+fixedCrest.X]=true;
        var onlyUpper=new ElevationField(0,0,Cells,Cells,native,coveredBase,projected,z.ZScale,
            _=>null,selectedCrest:_=>16/z.ZScale);
        check(Math.Abs(onlyUpper.Sample(fixedCrest.X,fixedCrest.Y-1,.5f,.5f)*z.ZScale-16)<.001f &&
            !onlyUpper.Changed(fixedCrest.X,fixedCrest.Y),
            "a selected crest raises the upper shelf when the lower cell has no editable surface");

        var stock=new Scene(frame);
        var nativeGuides=selectedLine with {NativeGuides=selectedLine.Edges};
        var surveyed=new Scene(frame with {ElevationEdits=nativeGuides});
        var selectedSet=new HashSet<CliffEdge>{legacyEdges[0]};
        var reshaped=nativeGuides.RetargetCrests(selectedSet,20);
        var nudgedNative=nativeGuides.Nudge(selectedSet,CliffLine.Crest,-1);
        check(surveyed.Height.SequenceEqual(stock.Height) && surveyed.Blockers.SequenceEqual(stock.Blockers) &&
            reshaped.Authored().Edges.SequenceEqual(selectedSet) && nudgedNative.Authored().Edges.SequenceEqual(selectedSet),
            "native survey guides preserve the initial model and only a touched crest edits the terrain");
        var closedLine=WithReturn(selectedLine);
        var revised=frame with {ElevationEdits=closedLine};
        var resolvedTerrain=stock.Terrain!.WithEdits(revised);
        var preview=new Scene(revised,resolvedTerrain,stock);
        var later=new Scene(revised);
        var targetWalls=later.Terrain!.AuthoredWalls
            .Where(wall=>wall.Normal.Y>.5f && wall.A.X is >=72 and <76).ToArray();
        check(targetWalls.Length==4 && targetWalls.All(wall=>
                MathF.Abs(wall.A.Y-wall.A.Z-80)<.01f && MathF.Abs(wall.A.Z*z.ZScale-16)<.001f &&
                wall.C.Z==0 && wall.D.Z==0),
            "a selected fractional height puts the model crest on the drawn line and preserves the lower floor");

        var nudgedLine=closedLine.Nudge(legacyEdges.ToHashSet(),CliffLine.Crest,-2);
        var nudgedTerrain=stock.Terrain.WithEdits(frame with {ElevationEdits=WithReturn(nudgedLine)});
        var nudgedWalls=nudgedTerrain.AuthoredWalls
            .Where(wall=>wall.Normal.Y>.5f && wall.A.X is >=72 and <76).ToArray();
        check(nudgedWalls.Length==4 && nudgedWalls.All(wall=>
                MathF.Abs(wall.A.Y-wall.A.Z-78)<.01f && MathF.Abs(wall.A.Z*z.ZScale-16)<.001f &&
                wall.C.Z==0 && wall.D.Z==0),
            "nudging a crest updates its projected line and keeps the selected height and lower floor");
        var smallEdit=closedLine.WithStencil(new[]{
            new GuideStencil(legacyEdges.Single(e=>e.X==18),CliffLine.Crest,72,80,73,77),
            new GuideStencil(legacyEdges.Single(e=>e.X==18),CliffLine.Crest,73,77,76,80)});
        var pointWalls=stock.Terrain.WithEdits(frame with {ElevationEdits=smallEdit}).AuthoredWalls;
        check(pointWalls.Any(wall=>wall.Normal.Y>.5f && wall.A.X==73 &&
              MathF.Abs(wall.A.Y-wall.A.Z-77)<.01f && MathF.Abs(wall.A.Z*z.ZScale-16)<.001f),
            "a crest point between the grid corner and midpoint moves the rebuilt wall at its own source pixel");

        var crestHit=TerrainOverlay.Pick(stock,74,81,resolvedTerrain);
        var surfaceHit=preview.Pick(74,81).Point;
        var worldY=(int)MathF.Floor(80+16/z.ZScale)-1;
        var lens=new OrbitLens(W,H,Vector3.Zero,Vector2.Zero,1);
        var survey=new Survey(W,H,new(0,90),false,new uint[W*H],lens:lens,
            calibration:z,elevationMap:true);
        survey.Draw(preview);
        var upperHit=survey.SurfaceAt(74,worldY);
        check(crestHit==surfaceHit && crestHit is {Z:>25} &&
            upperHit is Vector3 raised && Math.Abs(raised.Z*z.ZScale-16)<.75f &&
            survey.SurfaceAt(74,worldY+8) is { Z:0 } &&
            preview.Terrain!.AuthoredRise(74,81) is float drop && Math.Abs(drop*z.ZScale-16)<.001f,
            "the elevation overlay and orbit pick the same raised shelf and native lower floor");
        check(stock.Height.All(height=>height==0) && preview.Height.SequenceEqual(later.Height) &&
            preview.SurfaceNormal.SequenceEqual(later.SurfaceNormal) && preview.Blockers.SequenceEqual(later.Blockers) &&
            preview.Terrain!.AuthoredWalls.SequenceEqual(later.Terrain.AuthoredWalls),
            "a cached live preview and a full rebuild produce the same height, walls, normals and shadow blockers");

        var scene=new Scene(frame with {ElevationEdits=new(new[]{new HeightPin(17,18,16)},Array.Empty<CliffEdge>())});
        bool NoFaces(Terrain map)=>Enumerable.Range(0,W*H).All(i=>!map.IsFace(i));
        check(scene.Terrain!.HasElevationEdits && NoFaces(scene.Terrain) &&
            Enumerable.Range(0,W*H).Any(i=>scene.Terrain.Edited(i) && scene.Height[i]>12),
            "a pin rebuilds ground shading without synthesizing a cliff");
        // The open underside of a crown must survive an inferred shelf
        // in either draw order at a cell replaced by the terrain editor.
        int px=17*C+1,py=18*C+1,shadeIndex=py*W+px;
        foreach(bool first in new[]{true,false})
        {
            var shelf=Proxy.Fit(new Sprite(Kind.Ledge,px,py-32,1,1));
            var tops=new byte[W*H];var owners=new int[W*H];
            var air=new Dictionary<int,(int Owner,float Bottom)>();
            var gaps=new Dictionary<int,(int Owner,ShadowGap Gap)>();
            void StampShelf()=>shelf.Rasterize(1,W,H,tops,owners,0,air,gaps,scene.Terrain);
            if(first)StampShelf();
            Structure.StampColumn(shadeIndex,2,196,156,default,tops,owners,air,gaps);
            if(!first)StampShelf();
            check(scene.Terrain!.EditedWorld(px+.5f,py+.5f) && tops[shadeIndex]==196 &&
                air.TryGetValue(shadeIndex,out var bottom) && bottom==(2,156) && !gaps.ContainsKey(shadeIndex),
                $"an edited shelf leaves the air below the crown clear, shelf first = {first}");
            shelf.Rasterize(1,W,H,tops,owners,0,air,gaps);
            check(tops[shadeIndex]==196 && owners[shadeIndex]==2 && !air.ContainsKey(shadeIndex) &&
                gaps.TryGetValue(shadeIndex,out var opening) && opening.Gap.Bottom==32,
                $"an unedited shelf still casts under the same crown, shelf first = {first}");
        }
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

        Joins(check,frame,native,locked);
        NudgeAndArt(check,frame);
        GuidedTracing(check);
        Storage(check,frame,pinEdges,single);
    }

    static void BaseJunctions(Action<bool,string> check)
    {
        static TerrainGuideInk Ink(ElevationEdits d)=>new(CliffLayout.Fit(d),
            (e,z)=>(new(e.X*4,e.Y*4-(z??0)),new(e.Next.X*4,e.Next.Y*4-(z??0))),_=>default);
        var upper=new CliffEdge(11,12,false);
        var edge=new CliffEdge(36,12,false);
        var foot=new CliffEdge(12,24,true);
        var door=new CliffEdge(21,24,false);
        var back=new CliffEdge(0,7,true);
        var left=new CliffEdge(0,20,false);
        var right=new CliffEdge(6,20,false);
        var lower=new CliffEdge(0,30,true);
        var spans=new List<GuideStencil>();
        void Path(CliffEdge owner,CliffLine role,params Vector2[] points)
        {
            for(int i=1;i<points.Length;i++)
            {
                var a=points[i-1];
                int n=(int)MathF.Ceiling(Vector2.Distance(a,points[i]));
                for(int k=1;k<=n;k++)
                {
                    var b=Vector2.Lerp(points[i-1],points[i],(float)k/n);
                    var s=GuideStencil.At(new(owner,role),a,b);
                    if(s.A!=s.B)spans.Add(s);
                    a=b;
                }
            }
        }
        Path(upper,CliffLine.Single,new(44,152),new(44,48),new(144,48));
        Path(edge,CliffLine.Single,new(144,48),new(144,96));
        Path(door,CliffLine.Single,new(84,96),new(84,68),new(100,68),new(100,96));
        Path(back,CliffLine.Single,new(0,28),new(12,28),new(13,29),new(24,29),new(24,80),new(0,80));
        Path(left,CliffLine.Single,new(0,80),new(0,120));
        Path(right,CliffLine.Single,new(24,80),new(24,120));
        Path(lower,CliffLine.Toe,new(0,120),new(24,120));
        var sides=new[]{upper,edge,door,back,left,right};
        var draft=new ElevationEdits(Array.Empty<HeightPin>(),sides.Append(lower).ToArray()){
            SingleEdges=sides,CrestEdges=new[]{upper,back},Stencils=spans.ToArray(),
            Fronts=new[]{new CliffFront(lower,null,120,false,true)}
        };
        foreach(bool reverse in new[]{false,true})
        {
            var line=Enumerable.Range(45,100).Select(x=>new Vector2(x,96)).ToArray();
            if(reverse)Array.Reverse(line);
            var fresh=CrestSketch.TraceBase(draft,line,0,1,Ink(draft),(_,_)=>false,false);
            var graph=new CliffNetwork(CliffNetwork.CommitLinks(draft,fresh));
            check(graph.Dots.Contains(new(44,96)) && graph.Faces().Count()==2 &&
                draft.Stencils.All(s=>graph.Drawing.Stencils.Contains(s)),
                $"a Base ending one pixel from the middle of a Crest connects without breaking either arm (reverse {reverse})");
            var parallel=Enumerable.Range(60,42).Select(x=>new Vector2(x,50)).ToArray();
            if(reverse)Array.Reverse(parallel);
            var nearby=CrestSketch.TraceBase(draft,parallel,0,1,Ink(draft),(_,_)=>false,false);
            check(!new CliffNetwork(nearby).Dots.Any(p=>p.X>=60 && p.X<=101 && p.Y==48),
                $"a nearby parallel Base stays separate from the Crest (reverse {reverse})");
        }

        Path(foot,CliffLine.Toe,new(44,97),new(44,96),new(144,96));
        Path(foot,CliffLine.Toe,new(52,96),new(53,95),new(54,96));
        Path(foot,CliffLine.Toe,new(56,96),new(55,96));
        var old=draft with {Edges=draft.Edges.Append(foot).ToArray(),Stencils=spans.ToArray(),
            Fronts=draft.Fronts.Append(new CliffFront(foot,null,96,false,true)).ToArray()};
        var repaired=new CliffNetwork(old);
        var contacts=repaired.Dots.Where(p=>p.X>=44 && p.X<80 && p.Y>80).ToArray();
        check(contacts.SequenceEqual(new[]{new Vector2(44,96)}) && repaired.Faces().Count()==2 &&
            repaired.Drawing.Stencils.Count(s=>s.Edge==foot && s.A!=s.B)==100 &&
            old.Stencils.Length==spans.Count && BaseContacts.Resolve(repaired.Drawing).SameGeometry(repaired.Drawing),
            "repeated Base ink, a small fork and an overshoot resolve to one stable contact without changing the saved drawing");
        var cross=ElevationEdits.Empty with {Stencils=new[]{
            new GuideStencil(upper,CliffLine.Crest,43,95,44,96),
            new GuideStencil(upper,CliffLine.Crest,44,96,44,97),
            new GuideStencil(foot,CliffLine.Toe,45,94,44,95),
            new GuideStencil(foot,CliffLine.Toe,44,95,43,96)}};
        check(new CliffNetwork(cross).Dots.SequenceEqual(new[]{new Vector2(44,96)}),
            "opposite diagonals meeting between pixels resolve to one exact Crest junction");

        var sided=cross with {Stencils=cross.Stencils.Append(new GuideStencil(edge,CliffLine.Single,43,96,43,98)).ToArray()};
        check(BaseContacts.Resolve(sided).SameGeometry(sided),
            "a Base already attached to an Edge remains anchored even beside a diagonal Crest");

        const int w=160,h=160;
        var frame=new Frame(w,h,new byte[w*h*3],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:new TileInfo[w*h/256],Area:new(0,0,w,h),FarmCliffs:true)
            {TerrainOnly=true,Reconstruction=Reconstruction.Game};
        var changed=frame with {ElevationEdits=old};
        var preview=new Scene(frame).Terrain!.WithEdits(changed);
        var built=new Scene(changed);
        float Z(int x,int y)=>preview.Height(y*w+x);
        check(Enumerable.Range(0,152).All(y=>Enumerable.Range(24,20).All(x=>Z(x,y)==48)) &&
            Enumerable.Range(0,48).All(y=>Enumerable.Range(44,100).All(x=>Z(x,y)==48)),
            "the strip beyond a course ending at a continuing gold Crest shares the entire cave shelf level");
        check(Z(2,27)==48 && Z(2,28)==88 && Z(20,28)==48 && Z(20,29)==88 &&
            Enumerable.Range(29,51).All(y=>Enumerable.Range(0,24).All(x=>Z(x,y)==88)) && Z(10,120)==48,
            "the upper shelf steps sharply at every back Crest pixel and returns to the host shelf at its Base");
        check(Enumerable.Range(48,48).All(y=>Enumerable.Range(44,100).All(x=>
            Z(x,y)==(x>=84 && x<100 && y>=68?0:95.5f-y))) &&
            Enumerable.Range(0,w*h).All(i=>preview.Height(i)==built.Height[i]),
            "a repaired Base supports a monotonic cave face and flat cutout with identical preview and rebuilt heights");
    }

    static void StandardFarmDrawing(Action<bool,string> check)
    {
        string root=Path.Combine(Path.GetTempPath(),"pbr-farm-"+Guid.NewGuid().ToString("N"));
        var farm=new TerrainMapKey("maps/farm");
        var files=new ElevationFiles(root);
        var d=StandardFarmLines.Initial.Value;
        var ink=new TerrainGuideInk(CliffLayout.Fit(d,Reconstruction.Game.ZScale),
            (e,z)=>(new(e.X*4,e.Y*4-(z??0)),new(e.Next.X*4,e.Next.Y*4-(z??0))),_=>default);
        var faces=ink.Connections.Faces().ToArray();
        check(faces.Length==6 && faces.All(f=>CliffBand.Measure(f)!=null) &&
            faces.Sum(f=>f.Openings.Length)==1 && ink.Connections.Dots.Count==26,
            "the Standard Farm drawing has six closed faces, a doorway and connected lower returns");
        check(ink.Segments.All(s=>s.Exact) && ink.Segments.Length==d.Stencils.Length &&
            ink.Segments.Select(s=>GuideStencil.At(s.Part,s.A,s.B)).ToHashSet().SetEquals(d.Stencils) &&
            ink.Segments.Select(s=>s.A.X<s.B.X || s.A.X==s.B.X && s.A.Y<s.B.Y?(s.A,s.B):(s.B,s.A))
                .Distinct().Count()==d.Stencils.Length,
            "each initial farm stroke displays once without extra grid edges");

        const int w=384,h=160,origin=480;
        var tiles=Enumerable.Repeat(new TileInfo(false,NativeWalk:7),w*h/256).ToArray();
        tiles[8*w/16+1]=new(false,SurfaceZ:13);
        var frame=new Frame(w,h,new byte[w*h*3],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:tiles,Area:new(origin,0,w,h),FarmCliffs:true)
            {Reconstruction=Reconstruction.Game,TerrainOnly=true};
        var original=new Scene(frame);
        var changed=frame with {ElevationEdits=d};
        var preview=original.Terrain!.WithEdits(changed);
        var built=new Scene(changed);
        var terrain=built.Terrain!;
        var bands=faces.Select(f=>CliffBand.Measure(f)!).ToArray();
        var left=bands.Single(b=>b.Right is >620 and <660);
        var right=bands.Single(b=>b.Left is >660 and <710);
        bool Flat(int x,int y)
        {
            int u=x-origin,i=y*w+u;
            return preview.Height(i)==0 && terrain.Height(i)==0 && !terrain.IsFace(i) &&
                terrain.Support(u,y+1)==0 && built.Height[i]==0 && TerrainOverlay.Pick(original,u,y,preview)?.Z==0;
        }
        check(original.Terrain.Height(656-origin)==7 &&
            Enumerable.Range(0,Math.Min(left.South,right.South)).All(y=>
                Enumerable.Range(left.End(y),right.Start(y)-left.End(y)).All(x=>Flat(x,y))) &&
            terrain.Height(620-origin)>40 && terrain.Height(696-origin)>40,
            "the north path stays at Base from the map boundary through both bends without lowering either shelf");
        var lamp=new Lighting(built,false);
        bool clear=true,lip=false;
        for(int y=0;y<95;y++)
        for(int x=left.End(y);x<right.Start(y);x++)
        {
            int i=y*w+x-origin;
            if(terrain.FloorAt(i)>8)
            {
                lip=true;
                clear&=!terrain.BlocksFloor(i,2) && terrain.BlocksFloor(i,terrain.FloorAt(i)-.5f);
            }
            clear&=lamp.Visibility(0,x-origin,y,0,new Vector3(656-x,0,24),0)==1;
        }
        check(lip && clear && terrain.BlocksFloor(85*w+620-origin,2),
            "both jagged rims leave the trail clear for the light but keep the ledge overhead and the solid shelf behind it");
        check(Enumerable.Range(530,310).All(x=>{
                var band=x<left.Right?left:right;
                return x>=left.Right && x<right.Left ||
                    Enumerable.Range(band.BaseRow(x),16).All(y=>Flat(x,y));
            }) && Flat(552,103) && terrain.Height(103*w+533-origin)>0 && terrain.Height(103*w+580-origin)>0,
            "the entire dry strip below the irregular Bases and the doorway agree in preview, picks, supports and rebuild");
        check(terrain.Height(132*w+500-origin)==13 && terrain.Height(156*w+590-origin)==7,
            "farm leveling preserves explicit surfaces and stops outside the foot of the rock");
        Terrain Crop(int x,int y)
        {
            const int width=32,height=64;
            var crop=new Frame(width,height,new byte[3*width*height],new int[width*height],
                new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<Vector2>(),
                Tiles:Enumerable.Repeat(new TileInfo(false,NativeWalk:7),width*height/256).ToArray(),
                Area:new(x,y,width,height),FarmCliffs:true)
                {TerrainOnly=true,Reconstruction=Reconstruction.Game,ElevationEdits=d};
            return new Scene(crop).Terrain!;
        }
        var pass=Crop(640,0);
        var apron=Crop(720,128);
        check(Enumerable.Range(0,32*64).All(i=>pass.Height(i)==0) && apron.Height(0)==0 && apron.Height(32*24)==7,
            "the path and dry foot stay flat in windows that exclude the actual rock faces");
        var back=Crop(1200,864);
        check(Enumerable.Range(0,(887-864)*32).All(i=>back.Height(i)==7) && back.Height(60*32)>40,
            "the southeast face rises behind its lip without crossing the separate rear Crest");

        // Reuse the farm's drawing but close a short upper return at
        // the map border, just as a hand-drawn rear Crest would.
        var rear=d.Stencils.First(s=>s.A==new Vector2(29,535));
        var closed=d with {Stencils=d.Stencils.Append(GuideStencil.At(rear.Part,new(0,535),rear.A)).ToArray()};
        Frame Window(int x,int y,int width,int height,ElevationEdits drawing)=>new(width,height,
            new byte[3*width*height],new int[width*height],new[]{new Sprite(Kind.Ground,0,0,width,height)},
            Array.Empty<Vector2>(),Tiles:new TileInfo[width*height/256],Area:new(x,y,width,height),FarmCliffs:true)
            {Reconstruction=Reconstruction.Game,TerrainOnly=true,ElevationEdits=drawing};
        var west=Window(0,320,144,352,closed);
        var scene=new Scene(west with {ElevationEdits=null});
        var live=scene.Terrain!.WithEdits(west);
        var rebuilt=new Scene(west);
        float Z(int x,int y)=>live.Height((y-320)*144+x);
        float shelf=terrain.Height(620-origin);
        check(shelf>40 && Enumerable.Range(320,352).All(y=>Z(35,y)==shelf) &&
            Enumerable.Range(358,106).All(y=>Enumerable.Range(32,73).All(x=>Z(x,y)==shelf)) &&
            Z(105,358)==0 && Z(105,359)==shelf &&
            Z(80,357)==0 && Z(80,358)==shelf && Z(110,512)==0 &&
            Enumerable.Range(0,144*352).All(i=>live.Height(i)==rebuilt.Height[i]),
            "the west shelf follows the turned Crest across the whole interior and matches the distant cave in live and rebuilt views");
        check(Z(8,534)==shelf && Z(8,535)>shelf+40 && Z(8,535)==Z(8,559) && Z(8,620)==shelf &&
            !live.SharedEdit((534-320)*144+8,(535-320)*144+8) &&
            TerrainOverlay.Pick(scene,8,535-320,live)?.Z==Z(8,535),
            "a closed upper shelf measures from its surrounding plateau and retains the sharp rear step in the mesh and picks");
        check(Z(107,481)==0 && Z(107,482)>0 &&
            Enumerable.Range(50,57).All(x=>Enumerable.Range(466,110).All(y=>Z(x,y)>=Z(x,y+1))),
            "the west diagonal descends continuously from the common level to the foot");
        var sw=new Scene(Window(0,960,640,80,closed)).Terrain!;
        check(Enumerable.Range(0,80).All(y=>Enumerable.Range(0,44).All(x=>sw.Height(y*640+x)==shelf)) &&
            Enumerable.Range(50,578).All(x=>Enumerable.Range(0,80).All(y=>sw.Height(y*640+x)==(y<23?0:shelf))),
            "the southwest bend fills to both map borders even when the measuring face is outside the crop");
        var south=Window(672,864,608,176,closed);
        var se=new Scene(south).Terrain!;
        float East(int x,int y)=>se.Height((y-864)*608+x-672);
        float high=East(1232,916);
        check(high>40 && Enumerable.Range(690,407).All(x=>East(x,982)==0 && East(x,983)==high && East(x,1039)==high) &&
            Enumerable.Range(1112,50).All(x=>East(x,934)==0 && East(x,935)==high && East(x,1039)==high) &&
            Enumerable.Range(1175,105).All(x=>East(x,886)==0 && East(x,887)==high && East(x,940)==high) &&
            East(1279,1039)==high && East(1220,1039)==0 && East(676,1039)==high,
            "every southeast step starts at its traced row and the recess stays low to the south border");
        var broken=closed with {Stencils=closed.Stencils.Where(s=>s.AY!=983 || s.AX is <800 or >820).ToArray()};
        var cut=new Scene(Window(752,960,112,80,broken)).Terrain!;
        check(cut.Height(48*112+56)==0 && se.Height((1008-864)*608+808-672)==high,
            "opening the outer Crest releases the distant shelf without treating the camera window as a boundary");

        try
        {
            var initial=files.Read(farm,"test","Farm","fall");
            check(!Directory.Exists(root) && initial.SameDrawing(ElevationFiles.Seed(farm,"fall")),
                "the editor opens the same seasonal Farm survey as play without writing a save");
            var savedDrawing=files.Update(farm,"test","Farm",initial,d,"fall");
            var loaded=new ElevationFiles(root).Read(farm,"another","Farm","winter");
            check(loaded.SameDrawing(savedDrawing) && loaded.Stencils.Length==d.Stencils.Length,
                "a saved Farm drawing survives a change of season and profile");
            files.Update(farm,"test","Farm",loaded,ElevationEdits.Empty,"winter");
            check(!new ElevationFiles(root).Read(farm,"test","Farm","winter").HasEdits,
                "a deliberately erased farm does not regain the starting drawing on reload");
        }
        finally {if(Directory.Exists(root))Directory.Delete(root,true);}
    }

    static void DoorAndStrokeContacts(Action<bool,string> check)
    {
        static TerrainGuideInk Ink(ElevationEdits d)=>new(CliffLayout.Fit(d,Reconstruction.Game.ZScale),
            (e,z)=>(new(e.X*4,e.Y*4-(z??0)),new(e.Next.X*4,e.Next.Y*4-(z??0))),_=>default);
        static ElevationEdits Draw(ElevationEdits d,CliffLine line,params Vector2[] corners)
        {
            var points=CliffStroke.Fit(corners,(_,_)=>false,line,new(Vector2.Zero,new(128,128)));
            var ink=Ink(d);
            var next=line==CliffLine.Toe?CrestSketch.TraceBase(d,points,0,Reconstruction.Game.ZScale,ink,(_,_)=>false,false):
                CrestSketch.DrawStencil(d,points,line==CliffLine.Crest?48:0,ink,d.Edges.ToHashSet(),line);
            return CliffNetwork.CommitLinks(d,next);
        }
        var crest=Draw(ElevationEdits.Empty,CliffLine.Crest,new(12,32),new(112,32));
        var toe=Draw(crest,CliffLine.Toe,new(12,80),new(52,80));
        var feet=Draw(toe,CliffLine.Toe,new(72,80),new(112,80));
        var arch=new Vector2[]{new(52,79),new(52,48),new(72,48),new(72,79)};
        var wall=Draw(feet,CliffLine.Single,arch);
        var reverse=Draw(feet,CliffLine.Single,arch.Reverse().ToArray());
        var continuous=Draw(crest,CliffLine.Toe,new(12,80),new(112,80));
        var above=Draw(continuous,CliffLine.Single,arch);
        check(new[]{wall,reverse,above}.All(d=>Ink(d).Connections.Faces().SingleOrDefault()?.Openings.Length==1),
            "an Edge around a doorway works in either direction with a split or continuous Base");

        const int w=128,h=128;
        var frame=new Frame(w,h,new byte[w*h*3],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:new TileInfo[w*h/256]){Reconstruction=Reconstruction.Game};
        var native=new Scene(frame);
        var aligned=native.Terrain!.WithEdits(frame with {ElevationEdits=continuous});
        check(Enumerable.Range(0,w*h).All(i=>aligned.Height(i)==
            (i%w<12 || i%w>=112 || i/w>=80?0:Math.Min(48,79.5f-i/w))),
            "aligned open Crest and Base end exactly on their drawn columns even before the sides are drawn");
        var changed=frame with {ElevationEdits=wall};
        var preview=native.Terrain!.WithEdits(changed);
        var built=new Scene(changed);
        var land=built.Terrain!;
        float Z(int x,int y)=>land.Height(y*w+x);
        check(Enumerable.Range(48,32).All(y=>Enumerable.Range(52,20).All(x=>
                Z(x,y)==0 && !land.IsFace(y*w+x) && land.Support(x,y+1)==0)) &&
            land.AuthoredRise(61,63)==null && land.UnderCliffLip(79*w+61,12) &&
            !built.Blocks(79*w+61,12,-1) && !land.UnderCliffLip(79*w+61,34),
            "the whole doorway stays at floor height with a solid lintel and open light path below");
        check(Enumerable.Range(0,w).All(x=>Enumerable.Range(0,h).All(y=>{
            float expected=x<12 || x>=112 || y>=80 || x>=52 && x<72 && y>=48?0:Math.Min(48,79.5f-y);
            return Z(x,y)==expected && preview.Height(y*w+x)==expected && built.Height[y*w+x]==expected;
        })),"every height stops at the drawn lip, base, doorway and lateral limits in preview and rebuild");
        check(TerrainOverlay.Build(native,preview).Gray.SequenceEqual(TerrainOverlay.Build(built).Gray) &&
            TerrainOverlay.Pick(native,60,50,preview)?.Z==0 && TerrainOverlay.Pick(native,60,47,preview)?.Z==32.5f &&
            Survey.Prepare(built).Ground.Any(p=>p.N.Z<-.9f && p.A.X==60 && p.A.Z==32),
            "height shading, picking and the underside of the orbit mesh follow the same doorway");

        var side=Draw(crest,CliffLine.Single,new(60,68),new(60,36),new(62,33),new(64,32));
        var ink=Ink(side);
        var dot=ink.Connections.Dots.SingleOrDefault(p=>p.Y==32);
        var detached=ink.Erase(side,dot,dot,2,1,detachEdge:true);
        bool Whole(ElevationEdits d)
        {
            var art=Ink(d);
            var spans=art.Segments.Where(s=>art.Line(s.Part)==CliffLine.Crest && s.A!=s.B).ToArray();
            return spans.Length==100 && spans.All(s=>s.A.Y==32 && s.B.Y==32) &&
                spans.SelectMany(s=>new[]{s.A,s.B}).GroupBy(p=>p).Count(g=>g.Count()==1)==2;
        }
        check(dot.Y==32 && Whole(side) && Whole(detached) && !Ink(detached).Connections.Dots.Contains(dot),
            "a near-parallel last step and detaching the Edge leave both Crest arms unbroken");

        var partial=Draw(ElevationEdits.Empty,CliffLine.Crest,new(12,32),new(46,32));
        partial=Draw(partial,CliffLine.Crest,new(55,32),new(112,32));
        var joined=Draw(partial,CliffLine.Crest,new(48,33),new(53,33));
        var tips=Ink(joined).Segments.Where(s=>s.A!=s.B).SelectMany(s=>new[]{s.A,s.B})
            .GroupBy(p=>p).Where(g=>g.Count()!=2).Select(g=>g.Key).ToHashSet();
        check(tips.SetEquals(new Vector2[]{new(12,32),new(112,32)}),
            "drawing across a small gap connects both ends without leaving a fork");

        var crumb=new CliffEdge(15,18,true);
        var isolated=ElevationEdits.Empty.WithCliffStroke(new[]{crumb},0,
            new Dictionary<CliffEdge,CliffFront>{{crumb,CliffFront.Trace(crumb,CliffLine.Toe,74,null)}})
            .WithStencil(new[]{new GuideStencil(crumb,CliffLine.Toe,60,74,62,74)});
        var fresh=Draw(isolated,CliffLine.Toe,new(24,80),new(92,80));
        check(!fresh.Fronts.Any(f=>f.Edge==crumb) && Ink(fresh).Segments.Where(s=>s.A!=s.B)
            .All(s=>s.A.Y==80 && s.B.Y==80),"a Base redraw clears a stranded two-pixel fragment in its path");
    }

    static void JoinedElevations(Action<bool,string> check)
    {
        // Vertical crest, T at a corner, a level lip, then a falling
        // crest and a single shared tip on the ground. Stop just short
        // of the three contacts as a hand-drawn stroke often does.
        var strokes=new[]{
            Enumerable.Range(0,33).Select(y=>new Vector2(24,y)).Concat(
                Enumerable.Range(25,71).Select(x=>new Vector2(x,Math.Max(32,x-40)))).ToArray(),
            Enumerable.Range(25,70).Select(x=>new Vector2(x,56)).ToArray(),
            Enumerable.Range(33,23).Select(y=>new Vector2(24,y)).ToArray()
        };
        static TerrainGuideInk Ink(ElevationEdits d)=>new(CliffLayout.Fit(d),(e,z)=>
            (new(e.X*4,e.Y*4-(z??0)),new(e.Next.X*4,e.Next.Y*4-(z??0))),_=>default);
        var all=new List<ElevationEdits>();
        foreach(string order in new[]{"012","021","102","120","201","210"})
        foreach(bool reverse in new[]{false,true})
        {
            var draft=ElevationEdits.Empty;
            foreach(char tool in order)
            {
                var line=(CliffLine)(tool-'0');
                var points=strokes[(int)line];
                if(reverse)points=points.Reverse().ToArray();
                var ink=Ink(draft);
                var after=line==CliffLine.Toe?CrestSketch.TraceBase(draft,points,0,1,ink,(_,_)=>false,false):
                    CrestSketch.DrawStencil(draft,points,line==CliffLine.Crest?24:0,ink,draft.Edges.ToHashSet(),line);
                draft=CliffNetwork.CommitLinks(draft,after);
            }
            all.Add(draft);
        }
        check(all.All(d=>{
            var graph=Ink(d).Connections;
            return graph.Dots.Count==3 && graph.Dots.Contains(new(24,32)) && graph.Links.Count==0 &&
                graph.Faces().Count()==1;
        }),"all six crest, base and side drawing orders in either direction store three actual joins, including the T");
        var original=all[0];
        var stencils=original.Stencils.ToArray();
        var broken=Ink(original).Erase(original,new(24,32),new(24,32),2,1);
        check(!Ink(broken).Connections.Dots.Contains(new(24,32)) && !Ink(broken).Connections.Faces().Any(),
            "erasing a joined corner removes its dot and opens the outline");
        var root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        var key=new TerrainMapKey("test/connected");
        try
        {
            var store=new ElevationFiles(root);
            store.Update(key,"test","test",ElevationEdits.Empty,original);
            var saved=store.Read(key,"test","test");
            check(Ink(saved).Connections.Dots.ToHashSet().SetEquals(Ink(original).Connections.Dots) &&
                Ink(saved).Connections.Faces().Count()==1,"save and reopen keeps the same three line contacts");
        }
        finally
        {
            if(Directory.Exists(root))Directory.Delete(root,true);
        }

        const int w=128,h=128;
        var frame=new Frame(w,h,new byte[w*h*3],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:new TileInfo[w*h/256]){Reconstruction=Reconstruction.Game};
        var source=new Scene(frame);
        var changed=frame with {ElevationEdits=original};
        var preview=source.Terrain!.WithEdits(changed);
        var scene=new Scene(changed);
        var terrain=scene.Terrain!;
        float Z(int x,int y)=>terrain.Height(y*w+x);
        check(Enumerable.Range(0,32).All(y=>Z(24,y)==24 && Z(23,y)==0) &&
            Z(42,0)==24 && Z(62,31)==24 && Z(42,56)==0 && terrain.Support(42,25)==24,
            "the vertical crest carries one level across the whole upper shelf while the base seats at zero");
        check(Enumerable.Range(32,23).All(y=>Z(25,y)>Z(25,y+1)) &&
            Enumerable.Range(73,22).All(x=>Z(x,30)>Z(x+1,30)) && Z(95,30)==0,
            "the edge descends strictly and the converging end reaches the common ground level");
        var heights=TerrainOverlay.Build(source,preview).Gray;
        check(preview.HasElevationEdits && terrain.AuthoredWalls.SequenceEqual(preview.AuthoredWalls) &&
            terrain.AuthoredRise(44,45)==24 && Z(44,45)==10.5f && scene.Height[45*w+44]==10.5f &&
            heights.SequenceEqual(TerrainOverlay.Build(scene).Gray) &&
            TerrainOverlay.Pick(source,44,45,preview)?.Z==10.5f && original.Stencils.SequenceEqual(stencils),
            "connected wall height is shared by the live preview, picked height, mesh and rebuilt lighting surface");
        var lens=new OrbitLens(w,h,Vector3.Zero,Vector2.Zero,1);
        var mesh=Survey.Prepare(scene);
        var view=new Survey(w,h,new(0,90),false,new uint[w*h],lens:lens,mesh:mesh,
            calibration:frame.Reconstruction,elevationMap:true);
        view.Draw(scene);
        check(view.SurfaceAt(44,48) is { } shelf && Math.Abs(shelf.Z-24)<.01f &&
            view.SurfaceAt(44,62) is {Z:0} && view.SurfaceAt(22,48) is {Z:0} &&
            mesh.Ground.Any(p=>p.N.X<-.9f && p.A.X==24 && p.A.Z!=p.B.Z),
            "the orbit mesh has a closed side, an elevated shelf, and lower ground in front of the joined face");
        var protectedTiles=(TileInfo[])frame.Tiles!.Clone();
        protectedTiles[2*w/16+3]=new TileInfo(Water:true);
        var wet=source.Terrain.WithEdits(changed);
        var pond=new Scene(changed with {Tiles=protectedTiles});
        check(!pond.Terrain!.Edited(40*w+50) && wet.Edited(40*w+50),
            "a measured wall cannot take ownership of water");
    }

    static void FacetedWalls(Action<bool,string> check)
    {
        const int span=128;
        // A broad plane, sustained diagonal bend and second flat. Each
        // boundary has independent, one-source-pixel chips.
        int Top(int x)=>24+Math.Clamp(x-48,0,32);
        Vector2[] Rim(int offset,int wave)=>Enumerable.Range(0,span+1)
            .Select(x=>new Vector2(x,Top(x)+offset+(x%wave==2?1:0))).ToArray();
        var a=Rim(0,5);
        var b=Rim(48,7);
        var band=CliffBand.Measure(new(a,b,new[]{a[0],b[0]},new[]{a[^1],b[^1]},
            new[]{a[0]},new[]{a[^1]},new(),Array.Empty<Vector2[]>()))!;
        band.SetRise(48);
        bool exact=true,flat=true,diagonal=true;
        for(int x=0;x<=span;x++)
        {
            int top=(int)a[x].Y,toe=(int)b[x].Y;
            exact&=band.Z(x,top)==48 && band.Z(x,toe)==0 &&
                Enumerable.Range(top,toe-top).All(y=>band.Z(x,y)>band.Z(x,y+1));
            if(x==span)continue;
            for(int y=top+10;y<toe-10;y++)
            {
                float delta=band.Z(x+1,y)-band.Z(x,y);
                if(x is >=7 and <38 or >=90 and <121)flat&=Math.Abs(delta)<.06f;
                if(x is >=56 and <72)diagonal&=delta is >.8f and <1.2f;
            }
        }
        check(exact,"subdivided faces meet both hand-drawn rims without changing the height or reversing a column");
        check(flat && diagonal,"single-pixel steps stop at the bevel and broad panels retain the deliberate diagonal bend");
    }

    static void ContourCourses(Action<bool,string> check)
    {
        const int cell=ElevationEdits.Cell,size=64;
        var fronts=Enumerable.Range(10,12).Select((x,i)=>
        {
            float crest=i<6?64-i*2:54+(i-5)*4;
            float toe=i<6?crest+24:78;
            return new CliffFront(new(x,20+(i%2)*2,true),crest,toe,true,true,TargetHeight:48);
        }).ToArray();
        var ink=fronts.SelectMany(front=>new[]{
            new GuideStencil(front.Edge,CliffLine.Crest,front.Edge.X*cell,(int)front.Crest!.Value,
                front.Edge.Next.X*cell,(int)front.Crest.Value),
            new GuideStencil(front.Edge,CliffLine.Toe,front.Edge.X*cell,(int)front.Toe!.Value,
                front.Edge.Next.X*cell,(int)front.Toe.Value)
        }).ToArray();
        var draft=new ElevationEdits(Array.Empty<HeightPin>(),fronts.Select(f=>f.Edge).ToArray()){
            Fronts=fronts,Stencils=ink
        };
        var layout=CliffLayout.Fit(draft,Reconstruction.Game.ZScale);
        var floor=fronts.ToDictionary(f=>f.Edge,f=>f.Edge.X==13?72f:0f);
        var course=layout.FitLevels(floor);
        check(fronts.Take(6).All(front=>course[front.Edge]==new CliffLayout.Levels(24,0)),
            "parallel crest and base traces keep a level crest despite different drag heights and stray floor samples");
        check(fronts.Skip(6).Select(f=>course[f.Edge].Crest).SequenceEqual(new float[]{20,16,12,8,4,0}),
            "a converging crest and base taper continuously to their shared ground height");

        var solved=CliffLayout.Fit(draft,Reconstruction.Game.ZScale,course:course);
        var fitted=solved.Geometry.Fronts.ToDictionary(f=>f.Edge,f=>course[solved.Source(f.Edge)]);
        var field=new ElevationField(0,0,size,size,new float[size*size],new bool[size*size],
            solved.Geometry,1,_=>null,returns:solved.Returns,openFaces:solved.OpenMeasuredFaces,courses:fitted);
        check(solved.Geometry.Fronts.Length==fronts.Length &&
            fitted.All(pair=>field.Sample(pair.Key.X,pair.Key.Y-1,.5f,1)==pair.Value.Crest &&
                field.Sample(pair.Key.X,pair.Key.Y,.5f,0)==pair.Value.Base) &&
            draft.Stencils.SequenceEqual(ink) && draft.Fronts.SequenceEqual(fronts),
            "rebuilding uses the guided heights on both sides of the wall while preserving the draft");
    }

    static void TerrainCanvas(Action<bool,string> check)
    {
        var canvas=new TerrainStrokeBounds(Vector2.Zero,new(100,100));
        check(canvas.Clip(new(20,10),new(20,-5),out _,out var exit) && exit==new Vector2(20,0) &&
            !canvas.Clip(new(20,-5),new(80,-5),out _,out _) &&
            canvas.Clip(new(80,-5),new(80,10),out var enter,out _) && enter==new Vector2(80,0),
            "leaving and re-entering at the top clips each leg without dragging ink along the margin");
        check(CliffContours.SnapStroke((x,y)=>x>=12 || (x,y)==(9,4),new(9,4),Vector2.UnitY,CliffLine.Crest)==new Vector2(12,4) &&
            CliffContours.SnapStroke((x,y)=>y>=20 && y<40,new(9,37),Vector2.UnitX,CliffLine.Toe)==new Vector2(9,40),
            "automatic tracing follows the painted boundary without shifting the pointer along the stroke");
        var crest=new CliffEdge(8,11,false);
        var debris=new CliffEdge(9,11,false);
        var junction=new CliffEdge(8,12,true);
        var draft=new ElevationEdits(Array.Empty<HeightPin>(),new[]{crest,debris,junction}){
            CrestEdges=new[]{crest},SingleEdges=new[]{debris,junction},
            CliffGuideHeights=new float?[]{24,24,24},
            Stencils=new[]{new GuideStencil(crest,CliffLine.Single,32,20,32,34),
                new GuideStencil(debris,CliffLine.Single,34,24,35,26),
                new GuideStencil(debris,CliffLine.Single,35,26,34,28),
                new GuideStencil(junction,CliffLine.Single,32,30,42,30)}
        };
        var layout=CliffLayout.Fit(draft);
        var ink=new TerrainGuideInk(layout,(edge,z)=>
            (new(edge.X*4,edge.Y*4-(z??0)),new(edge.Next.X*4,edge.Next.Y*4-(z??0))),_=>default);
        var redrawn=CrestSketch.DrawStencil(draft,new[]{new Vector2(32,20),new Vector2(32,34)},24,
            ink,draft.Edges.ToHashSet(),CliffLine.Crest);
        check(!redrawn.Edges.Contains(debris) && redrawn.Edges.Contains(junction) &&
            redrawn.Stencils.Any(span=>span.Edge==junction && span.AX==32 && span.BX==42),
            "redrawing a crest removes the covered Edge elbow and keeps a transverse junction");
    }

    static void Joins(Action<bool,string> check,Frame frame,float[] native,bool[] locked)
    {
        const int left=10,join=18,right=24,front=26,rear=19,cell=ElevationEdits.Cell;
        var west=CliffEdge.Trace((left,front),(join,front)).ToArray();
        var east=CliffEdge.Trace((join,front+4),(right,front+4)).ToArray();
        var side=CliffEdge.Trace((left,rear+1),(left,front))
            .Concat(CliffEdge.Trace((left,rear),(right,rear)))
            .Concat(CliffEdge.Trace((right,rear),(right,front+4))).ToArray();
        var strokes=west.Concat(east).Concat(side).ToArray();
        var guides=west.Concat(east).Select(e=>new CliffFront(e,80,116,true,true)).ToArray();
        var authored=new ElevationEdits(Array.Empty<HeightPin>(),strokes){
            Fronts=guides,SingleEdges=side,CliffGuideHeights=strokes.Select(e=>(float?)(e.Y==front+4?40:24)).ToArray()
        };
        var fitted=CliffLayout.Fit(authored);
        var frontEdges=fitted.Edits.Fronts.Select(f=>f.Edge).ToArray();
        check(frontEdges.SequenceEqual(CliffEdge.Trace((left,front),(right,front))) &&
            fitted.NextGuide(west[^1],true)?.Edge==new CliffEdge(join,front,true) &&
            authored.Fronts[^1].Edge.Y==front+4,
            "touching painted courses align to one plan and share their seam without changing the draft");

        var rearEdge=new CliffEdge(left+5,rear,true);
        check(fitted.Returns.TryGetValue(rearEdge,out var rearWall) && rearWall.RaisedPositive &&
            fitted.Returns.ContainsKey(new(left,rear,false)),
            "the authored back carries the interior height after closing a one-cell gap");

        float? At(CliffEdge edge,bool crest)
        {
            var mark=fitted.Edits.Fronts.FirstOrDefault(f=>f.Edge==edge);
            return edge.Y*cell-(crest?mark.CrestGuide:mark.ToeGuide);
        }
        var field=new ElevationField(0,0,40,40,native,locked,fitted.Edits,frame.Reconstruction.ZScale,
            e=>At(e,true)-At(e,false),e=>At(e,false),e=>At(e,true),fitted.Returns);
        check(field.Sample(left+5,rear,.5f,0)==24 && field.Sample(left+5,rear-1,.5f,1)==-12 &&
            field.Sample(join-1,front-1,1,1)==field.Sample(join,front-1,0,1),
            "the fitted rear drops at the drawn edge and both sides of the front seam agree");

        var scene=new Scene(frame with {ElevationEdits=authored});
        var walls=scene.Terrain!.AuthoredWalls;
        check(walls.Count(w=>w.A.X>=left*cell && w.A.X<right*cell && w.Normal.Y>0 && w.A.Y==front*cell)==(right-left)*cell &&
            walls.All(w=>w.Normal.Y<=0 || w.A.Y!=((front+4)*cell)) &&
            walls.Any(w=>w.Normal.Y<0 && w.A.Y==rear*cell && w.C.Y==rear*cell),
            "orbit builds one continuous front and a vertical rear at the fitted lines");

        var other=new CliffEdge(join,front+3,true);
        var separated=CliffLayout.Fit(new ElevationEdits(Array.Empty<HeightPin>(),new[]{west[^1],other}){
            Fronts=new[]{guides[west.Length-1],new CliffFront(other,47,62,true,true)}
        });
        check(separated.Edits.Edges.Contains(other) && separated.NextGuide(west[^1],true)==null,
            "neighboring cliffs with different sprite contours retain their own levels");

        // The right stroke was drawn at the same sprite endpoint even
        // though it picked a different native depth from the front.
        var offPlan=CliffEdge.Trace((right,front-3),(right,front+2)).ToArray();
        var open=new ElevationEdits(Array.Empty<HeightPin>(),west.Concat(east).Concat(offPlan).ToArray()){
            Fronts=guides,SingleEdges=offPlan,
            CliffGuideHeights=west.Concat(east).Select(e=>(float?)24)
                .Concat(offPlan.Select(e=>(float?)12)).ToArray()
        };
        var joined=CliffLayout.Fit(open);
        var rightWall=new CliffEdge(right,front+1,false);
        float? Guide(CliffEdge e,bool crest)
        {
            var f=joined.Edits.Fronts.FirstOrDefault(f=>f.Edge==e);
            return e.Y*cell-(crest?f.CrestGuide:f.ToeGuide);
        }
        var raised=new ElevationField(0,0,40,40,native,locked,joined.Edits,frame.Reconstruction.ZScale,
            e=>Guide(e,true)-Guide(e,false),e=>Guide(e,false),e=>Guide(e,true),joined.Returns);
        check(joined.Returns.TryGetValue(rightWall,out var rightSide) && rightSide.RaisedPositive &&
            raised.Sample(right+2,front+1,.5f,.5f)==24 && raised.Sample(right-1,front+1,1,.5f)==-12,
            "the right edge attaches at the painted crest and extends level ground onto its raised side");

        var old=guides[0];
        var offset=old.Edge with {Y=old.Edge.Y+2};
        var redraw=CliffFront.Trace(offset,CliffLine.Toe,118,null);
        var updated=authored.WithCliffStroke(new[]{offset},-10,new Dictionary<CliffEdge,CliffFront>{{offset,redraw}});
        check(updated.Fronts.Length==guides.Length && updated.Fronts.Single(f=>f.Edge==old.Edge).Toe==118,
            "redrawing a nearby base updates the existing course");
    }

    static void NudgeAndArt(Action<bool,string> check,Frame frame)
    {
        var edge=new CliffEdge(18,26,true);
        var front=new CliffFront(edge,80,116,true,true,CrestSnap:true,ToeSnap:true);
        var traced=new ElevationEdits(Array.Empty<HeightPin>(),new[]{edge}){Fronts=new[]{front}};
        var selected=new HashSet<CliffEdge>{edge};
        var nudge=traced.Nudge(selected,CliffLine.Crest,2);
        var adjusted=nudge.Fronts[0];
        check(adjusted.Crest==80 && adjusted.CrestGuide==82 && adjusted.ToeGuide==116 &&
            adjusted.GuidedRow(CliffLine.Crest,79)==81 && front.CrestNudge==0,
            "a nudge persists as an offset after sprite snapping without moving the base or rewriting the original guide");
        var redrawn=adjusted.Add(CliffFront.Trace(edge,CliffLine.Toe,118,117));
        check(redrawn.CrestGuide==82 && redrawn.CrestNudge==2 && redrawn.ToeGuide==117 &&
              adjusted.Nudge(CliffLine.Crest,32).Nudge(CliffLine.Crest,32).CrestNudge==32 &&
              (front with {Toe=86}).Nudge(CliffLine.Toe,-8).ToeGuide==82,
            "redrawing the opposite guide keeps the nudge and adjustments cannot cross the paired contour");

        var guides=Enumerable.Range(10,11).Select(x=>front with {Edge=edge with {X=x}}).ToArray();
        var brushStroke=traced with {Edges=guides.Select(guide=>guide.Edge).ToArray(),Fronts=guides};
        var brushed=brushStroke.Nudge(new HashSet<CliffEdge>{guides[5].Edge},CliffLine.Crest,-10,
            CliffLayout.Fit(brushStroke));
        check(brushed.Fronts.Select(g=>g.CrestNudge).SequenceEqual(new[]{0,-1,-4,-6,-9,-10,-9,-6,-4,-1,0}) &&
            brushed.Fronts.All(g=>g.ToeGuide==116 && g.Crest==80) && guides.All(g=>g.CrestNudge==0),
            "dragging one handle blends the correction into the neighboring sprite course");

        var serialized=System.Text.Json.JsonSerializer.Serialize(adjusted);
        check(System.Text.Json.JsonSerializer.Deserialize<CliffFront>(serialized)==adjusted &&
              !System.Text.Json.JsonSerializer.Serialize(front).Contains("Nudge",StringComparison.Ordinal),
            "manual offsets round-trip while older untouched cliff strokes keep their existing shape");

        var cover=new[]{Kind.Tree,Kind.Canopy,Kind.Bush,Kind.Grass,Kind.Twig,Kind.FallenLog,Kind.Rock,Kind.Brush};
        var sprites=frame.Sprites.Concat(cover.Select((kind,i)=>new Sprite(kind,i+10,15,1,12))).ToArray();
        var owner=new int[frame.Owner.Length];
        var rgb=new byte[frame.Rgb.Length];
        var below=new uint[owner.Length];
        for(int i=0;i<cover.Length;i++)
        {
            int j=20*frame.Width+10+i;
            owner[j]=i+1;rgb[j*3]=255;
            if(i<cover.Length-1)below[j]=0xff377f90;
        }
        var scene=new Scene(frame with {Owner=owner,Rgb=rgb,Sprites=sprites,Underlay=below});
        var (art,gray,_)=TerrainOverlay.Build(scene);
        int first=20*frame.Width+10;
        check(art.AsSpan(first,cover.Length-1).ToArray().All(p=>p==0xff377f90) &&
              art[first+cover.Length-1]==0 && gray.AsSpan(first,cover.Length).ToArray().Distinct().Count()==1,
            "terrain art and height both remove foreground foliage and debris while revealing real underlying paint");
    }

    static void GuidedTracing(Action<bool,string> check)
    {
        bool Stone(int x,int y)=>x is >=16 and <64 && x is not (>=32 and <36) &&
            (y>=30+x/16 && y<56+x/16 || y==24);
        var rough=Enumerable.Range(5,10).ToDictionary(x=>x,x=>42f);
        var course=CliffTracing.Fit(rough,CliffLine.Crest,Stone,true);
        check(course.Where(c=>c.Fitted).All(c=>c.Row==30+(c.Column*4+2)/16) &&
            course.Count(c=>c.Fitted)>=8 && course.Single(c=>c.Column==8).Row is >=31 and <=33,
            "a rough front guide follows the connected sprite outline through a missing column and rejects stray weed paint");
        check(CliffTracing.Fit(rough,CliffLine.Toe,Stone,false).All(c=>c.Row==42 && !c.Fitted),
            "the manual trace uses the cursor without pulling the guide toward a sprite");
        var path=new List<(int X,int Y)>();
        foreach(var point in new[]{(2,3),(5,3),(5,5),(4,5),(4,3),(1,3)})
            CliffTracing.ExtendPath(path,point);
        check(path.SequenceEqual(new[]{(2,3),(1,3)}),
            "reversing a side stroke removes its own loop and preserves order across a gap");

        var head=new CliffEdge(12,15,true);
        var extra=new CliffEdge(12,15,false);
        var ring=new[]{new CliffEdge(13,15,false),new CliffEdge(12,16,true),extra};
        var tips=ring.Concat(new[]{head,new CliffEdge(11,15,true),new CliffEdge(13,15,true),
            new CliffEdge(13,14,false)}).ToHashSet();
        CliffTracing.Trim(tips,e=>e.AlongX && e.Y==15?3:0);
        check(tips.Contains(head) && !tips.Contains(new(13,14,false)) && !ring.Append(head).All(tips.Contains),
            "derived cliff topology keeps the front through a junction and rejects a square and its spur");

        var closed=Loop(4).Concat(Loop(10)).ToHashSet();
        var linked=closed.Concat(CliffEdge.Trace((7,6),(10,6))).Concat(CliffEdge.Trace((4,6),(1,6)));
        check(CliffTracing.ClosedOutlines(linked).SetEquals(closed),
            "closed cliff outlines reject both hanging whiskers and a loose bridge between two plateaus");
        static IEnumerable<CliffEdge> Loop(int x)=>CliffEdge.Trace((x,6),(x+3,6))
            .Concat(CliffEdge.Trace((x+3,6),(x+3,9))).Concat(CliffEdge.Trace((x+3,9),(x,9)))
            .Concat(CliffEdge.Trace((x,9),(x,6)));

        var square=ring.Append(head).ToArray();
        var legacy=CliffLayout.Fit(new ElevationEdits(Array.Empty<HeightPin>(),square){SingleEdges=square});
        check(legacy.Edits.Edges.Length==3,"a side-only draft cannot produce a closed one-cell ring");

        var oldSide=CliffEdge.Trace((5,7),(5,10)).ToArray();
        var sideDraft=new ElevationEdits(Array.Empty<HeightPin>(),oldSide){SingleEdges=oldSide};
        var moved=sideDraft.MoveSides(new HashSet<CliffEdge>{oldSide[1]},1,0);
        check(moved.SingleEdges.Contains(new(6,8,false)) && moved.SingleEdges.Contains(new(5,8,true)) &&
            moved.SingleEdges.Contains(new(5,9,true)) && !moved.SingleEdges.Contains(oldSide[1]),
            "dragging an authored side piece moves its cut and reconnects both ends");

        bool Wall(int x,int y)=>x>=20 && x<52 && y>=30 && y<62;
        float? Shelf(int x,int y)=>x is >=5 and <13 && y is >=10 and <16?20:0;
        var existing=new CliffEdge(8,15,true);
        var manual=new CliffFront(existing,29,null,true,false);
        var draft=new ElevationEdits(Array.Empty<HeightPin>(),new[]{existing}){Fronts=new[]{manual}};
        var view=new MapRegion(12,20,48,48);
        var seeded=CliffTracing.Initialize(draft,view,Wall,(_,_)=>0,Shelf);
        check(seeded.Fronts.Length==8 && seeded.Fronts.Contains(manual) && seeded.Fronts.Count(f=>f.Rise==32)==7 &&
            !seeded.Fronts.Any(f=>f.Edge.X<5 || f.Edge.X>12),
            "initialize fits all reliable fronts in the view and preserves the user's crest");
        var retraced=CliffFront.Trace(existing with {Y=existing.Y+4},CliffLine.Crest,30,30,24);
        var revised=draft.WithCliffStroke(new[]{retraced.Edge},24,
            new Dictionary<CliffEdge,CliffFront>{{retraced.Edge,retraced}});
        check(revised.Fronts.Length==1 && revised.Edges.Single()==existing &&
            revised.Fronts[0].CrestGuide==30 && revised.Fronts[0].TargetHeight==24,
            "retracing one painted crest revises its course instead of starting a second cliff at another depth");
        var perimeter=CliffTracing.Initialize(ElevationEdits.Empty,view,Wall,(_,_)=>2,Shelf);
        check(perimeter.Fronts.Length==8 && perimeter.SingleEdges.Length>4 &&
            perimeter.SingleEdges.Any(e=>e.AlongX && e.Y==10),
            "initialize follows the native height steps to add side and back edges around the paired front");
        var autoLayout=CliffLayout.Fit(perimeter);
        var applied=autoLayout.Geometry.Edges;
        check(autoLayout.Geometry.Fronts.Length==8 && applied.Length>8 &&
            applied.SelectMany(e=>new[]{(e.X,e.Y),e.Next}).GroupBy(p=>p).All(p=>p.Count()>=2),
            "native survey finds a complete front and its returns without including stray side pieces");

        var erased=perimeter.Edges.First();
        var unsurveyed=ElevationEdits.Empty with {ErasedJoins=new[]{erased}};
        var surveyed=CliffTracing.Survey(unsurveyed,view,Wall,(_,_)=>2,Shelf);
        check(surveyed.Fronts.Length>0 && surveyed.SingleEdges.Length>0 &&
            !surveyed.Edges.Contains(erased) && surveyed.ErasedJoins.Single()==erased &&
            surveyed.NativeGuides.Length==surveyed.Edges.Length && !surveyed.Authored().HasEdits,
            "scanning an unsurveyed capture fills native guides without restoring an erased edge or changing the terrain");

        var crestOnly=CliffTracing.Survey(ElevationEdits.Empty,new MapRegion(12,16,48,32),
            Wall,(_,y)=>62-y,Shelf);
        check(crestOnly.Fronts.Length==8 && crestOnly.Fronts.All(f=>f.CrestGuide==30 && f.ToeGuide==null &&
            f.Edge.Y==16) && !crestOnly.Authored().HasEdits,
            "a survey clipped below the wall seats its visible crest on the native depth and leaves the base open");

        var toeOnly=CliffTracing.Survey(ElevationEdits.Empty,new MapRegion(12,42,48,42),Wall,(_,_)=>2,Shelf);
        check(toeOnly.Fronts.Length==8 && toeOnly.Fronts.All(f=>f.ToeGuide==62 && f.CrestGuide==null &&
            f.Edge.Y==16) && !toeOnly.Authored().HasEdits,
            "a survey clipped above the wall keeps the measured base without creating a crest at the crop boundary");

        var inside=CliffTracing.Survey(ElevationEdits.Empty,new MapRegion(12,38,48,14),Wall,(_,_)=>2,Shelf);
        check(inside.Fronts.Length==0 && !inside.Authored().HasEdits,
            "a wall section with both ends cropped adds no invented front guides");

        var sideOnly=CliffTracing.Survey(ElevationEdits.Empty,new MapRegion(12,20,48,48),
            (x,y)=>x is 39 or 40 && y is >=30 and <58,(_,_)=>0,(x,_)=>x>=10?20:0);
        check(sideOnly.Fronts.Length==0 && sideOnly.SingleEdges.Length==7 &&
            sideOnly.SingleEdges.All(e=>!e.AlongX && e.X==10) &&
            CliffLayout.Fit(sideOnly).Edits.SingleEdges.Length==7 && !sideOnly.Authored().HasEdits,
            "a standalone native side course stays editable when its crest and base are outside the capture");
    }

    static void GroveLandings(Action<bool,string> check)
    {
        const int w=624,h=464,left=544,top=400;
        var tiles=new TileInfo[w*h/256];
        for(int j=0;j<tiles.Length;j++)
        {
            int x=(left/16)+j%(w/16),y=(top/16)+j/(w/16);
            bool east=SecretGrove.CoversEast(x,y);
            tiles[j]=new(false,GroveTerrace:SecretGrove.Covers(x,y) || east,GroveEastShelf:east);
        }
        var frame=new Frame(w,h,Array.Empty<byte>(),new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,Area:new(left,top,w,h))
            {Reconstruction=Reconstruction.Game};
        var terrain=new Terrain(frame,tiles);
        int At(int x,int y)=>(y-top)*w+x-left;
        bool Level(int x,int y,int z)=>terrain.Height(At(x,y))==z;
        check(Enumerable.Range(610,129).All(x=>Level(x,542,108) && Level(x,673,54)) &&
            Level(650,445,162) && Level(680,848,0),
            "Secret Grove's upper court and both grass landings each have a single level");
        var first=terrain.Edges(At(684,SecretGrove.HighTop));
        var last=terrain.Edges(At(619,SecretGrove.LowTop));
        check(MathF.Abs(first.Top-151.2f)<.001f && MathF.Abs(last.Top-43.2f)<.001f &&
            MathF.Abs(terrain.Corners(At(684,SecretGrove.HighTop-1)).Bottom-first.Top)<.001f &&
            Level(665,459,162) && Level(648,741,54) && Level(686,538,108) && Level(620,831,0),
            "both Secret Grove stair heads meet their bowls while the shoulders keep flat crowns");
        var eastHead=terrain.Edges(At(1056,SecretGrove.EastTop));
        check(MathF.Abs(eastHead.Top-97.2f)<.001f &&
            MathF.Abs(terrain.Corners(At(1056,SecretGrove.EastTop-1)).Bottom-eastHead.Top)<.001f &&
            Level(1039,620,108) && Level(1073,620,108) && Level(1056,706,54) &&
            Level(912,590,108) && Level(912,720,54) && Level(912,820,0),
            "the east Grove staircase seats below the two level cheeks and joins the lower terrace");
        var guides=ElevationFiles.Seed(new("maps/island_secret"),"spring");
        check(guides.Stairs.Count(s=>s.Top)==3 && guides.Stairs.Count(s=>!s.Top)==3 &&
            !guides.Authored().HasEdits,"the native grove survey labels all three flights without activating terrain edits");
    }

    static void ForestDrawing(Action<bool,string> check)
    {
        var key=TerrainMapKey.From("Maps/Forest","Forest");
        var landings=new[]{new StairGuide(true,76,480,116,480),new StairGuide(false,76,544,116,544),
            new StairGuide(true,1564,1513,1604,1513),new StairGuide(false,1564,1584,1604,1584)};
        foreach(string season in new[]{"spring","summer","fall","winter"})
        {
            var survey=ElevationFiles.Seed(key,season);
            var network=new CliffNetwork(survey);
            var faces=network.Faces().ToArray();
            check(faces.Length==26 && faces.Count(ForestLines.Tall)==4 && faces.All(f=>CliffBand.Measure(f)!=null) &&
                faces.Sum(f=>f.Openings.Length)==1 && network.Links.Count==0 && !survey.Authored().HasEdits,
                $"{season} Forest connects 26 faces, the doorway and both banks without automatic gap repairs");
            check(survey.Stairs.ToHashSet().SetEquals(landings) && landings.All(s=>
                    s.Latch(survey.Stencils)==s && survey.Stencils.Any(p=>p.A==s.A || p.B==s.A) &&
                    survey.Stencils.Any(p=>p.A==s.B || p.B==s.B)) &&
                !survey.Stencils.Any(s=>s.AX>76 && s.AX<116 && s.AY>=480 && s.AY<=544 ||
                    s.AX>1564 && s.AX<1604 && s.AY>=1513 && s.AY<=1584),
                $"{season} Forest labels both ends of each native staircase and keeps the steps clear");
            check(survey.Stencils.Select(s=>s.A.X<s.B.X || s.A.X==s.B.X && s.A.Y<s.B.Y?(s.A,s.B):(s.B,s.A))
                .Distinct().Count()==survey.Stencils.Length && faces.Count(f=>f.Crest[0].X==754 && f.Crest[^1].X==1148)==2,
                $"{season} Forest uses each shared side once and keeps the two river crossings separate");
        }

        var drawing=ElevationFiles.Seed(key,"fall");
        Frame Crop(int top,bool native=true)
        {
            const int w=64,h=256;
            var tiles=new TileInfo[w*h/256];
            tiles[(1648-top)/16*4+3]=new(true);
            var coast=new ShoreTile?[tiles.Length];
            coast[(1648-top)/16*4]=new ShoreTile(Dry.N,-8,null);
            return new(w,h,new byte[w*h*3],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
                Array.Empty<Vector2>(),Tiles:tiles,Area:new(448,top,w,h))
                {ElevationEdits=drawing,World=new(){ForestBluffs=native,Coast=coast}};
        }
        var frame=Crop(1488);
        var whole=new Terrain(frame,frame.Tiles!);
        var partial=Crop(1552);
        var view=new Terrain(partial,partial.Tiles!);
        var unmarked=new Terrain(frame with {ElevationEdits=ElevationEdits.Empty},frame.Tiles!);
        var preview=unmarked.WithEdits(frame);
        float Read(int y)=>whole.Height((y-1488)*64+32);
        check(Read(1601)==0 && Read(1660) is >-70 and <-50 && Read(1725)==-120 &&
            Enumerable.Range(1602,121).All(y=>Read(y-1)>=Read(y) && Read(y-1)-Read(y)<=1) &&
            whole.Height((1650-1488)*64+50)==unmarked.Height((1650-1488)*64+50),
            "a missing Forest rock stack descends from the measured lip to its base without covering water");
        check(whole.CoastAt(3,1648-1488)!=null && Enumerable.Range(0,16).All(u=>Enumerable.Range(0,16).All(v=>
            whole.Height((1648-1488+v)*64+u)==unmarked.Height((1648-1488+v)*64+u))),
            "the entire fitted shoreline stays intact even where the high bank overlaps dry samples");
        check(Enumerable.Range(1584,150).All(y=>Read(y)==view.Height((y-1552)*64+32) &&
            Read(y)==preview.Height((y-1488)*64+32)) && !new Terrain(Crop(1488,false),frame.Tiles!).HasElevationEdits &&
            !ElevationFiles.Seed(new("maps/forest-icefestival"),"fall").Stairs.Any(),
            "Forest bluffs agree across camera crops and live previews and stay out of other layouts");

        const int step=54;
        Frame Sample(int x,int y,int width,int height,ElevationEdits e)
        {
            var cells=new TileInfo[width*height/256];
            return new(width,height,Array.Empty<byte>(),new int[width*height],new[]{new Sprite(Kind.Ground,0,0,width,height)},
                Array.Empty<Vector2>(),Tiles:cells,Area:new(x,y,width,height))
                {ElevationEdits=e,World=new(){ForestBluffs=true},Reconstruction=Reconstruction.Game};
        }
        Func<int,int,float> Heights(Frame f)
        {
            var t=new Terrain(f,f.Tiles!);
            return (x,y)=>t.Height((y-f.Area.Y)*f.Width+x-f.Area.X);
        }
        // Sample dry paths on either side of both bridges. The north,
        // island and south bank are independent of the local capture.
        var paths=Heights(Sample(288,128,1248,1472,drawing));
        check(new[]{(600,200),(960,780),(1104,1104),(780,1200),(1216,1290),(504,1400),(1472,1440)}
            .All(p=>paths(p.Item1,p.Item2)==0) &&
            Enumerable.Range(1280,320).All(y=>paths(480,y)==0 && paths(1280,y)==0),
            "Forest paths, island and both approaches to the south rim stay at level three without hidden grades");
        var north=Heights(Sample(1152,0,768,368,drawing));
        check(Enumerable.Range(1184,736).All(x=>north(x,8)==step) && north(1500,128)==0 &&
            north(1800,204) is >18 and <36 && north(1900,308) is >24 and <46,
            "the five ranch turns share one north shelf right through their returns");
        var east=Heights(Sample(1488,896,432,608,drawing));
        check(east(1560,1000)==step && east(1896,960)==2*step && east(1760,1110)==step &&
            east(1890,1344)==step && east(1900,1480)==0 && east(1740,1300)==0,
            "the connected eastern terraces meet at a common landing through every turn");
        check(east(1624,1112)>0 && east(1624,1140)==0 && east(1624,1170)==0 &&
            east(1608,1140)>0 && east(1640,1140)>0,
            "the cabin sill stays flat inside the door under the raised lintel");

        var west=Heights(Sample(0,320,288,1056,drawing));
        check(west(100,400)==step && west(96,479) is >43 and <44 && west(96,510) is >19 and <28 &&
            west(96,544)==0 && west(20,800)==2*step && west(140,900)==step &&
            west(172,1040)==0 && west(20,1210)==0 && west(20,1368)==-2*step,
            "western steps, raised spur and lower stone shelf have flat connected landings");

        check(Terrain.BridgeLanding(488,-1,779) && Terrain.BridgeLanding(227,782,-1) &&
            !Terrain.BridgeLanding(488,782,-1) && !Terrain.BridgeLanding(227,-1,779),
            "Town timber bridge seats both dry approaches only against matching end planks");
        check(Terrain.BridgeLanding(585,-1,779) && Terrain.BridgeLanding(589,-1,779) &&
            Terrain.BridgeLanding(178,782,-1) && Terrain.BridgeLanding(589,782,-1) &&
            !Terrain.BridgeLanding(589,-1,-1) && !Terrain.BridgeLanding(1274,-1,779),
            "both Forest bridges start and end on level dirt without claiming the river");
        var apron=Sample(1472,1504,144,208,drawing);
        for(int row=100;row<=103;row++)
            apron.Tiles![(row-94)*9+2]=new(false,DrainLip:true);
        var outlet=new Terrain(apron,apron.Tiles!);
        int Channel(int u,int row)=>(row-1504)*144+32+u;
        check(Enumerable.Range(1,14).All(u=>Enumerable.Range(1600,51).All(row=>
            outlet.Height(Channel(u,row))==-step && outlet.FloorAt(Channel(u,row-step))==-step)) &&
            outlet.Support(40,1648-1504)==-step && outlet.Height(Channel(8,1651))< -step &&
            outlet.Height(Channel(8,1680))==-2*step && outlet.Height(Channel(18,1648))< -step,
            "the standable Forest drain stays on the stair landing through the lip above the lower stream");

        var restored=ElevationFiles.RestoredForest("fall");
        var cleanPlate=new SewerGrate(0,0,(_,_,_)=>0u);
        var cleanInk=new CliffReliefField(1,1,(_,_)=>default,new());
        Frame Clean(int top,int height,ElevationEdits edits)=>Sample(1488,top,128,height,edits) with
        {
            Profiles=new SpriteProfiles(128,height){SewerCliff=new(cleanPlate,cleanInk,restored)}
        };
        var clean=Clean(1600,144,drawing);
        var cleanTerrain=new Terrain(clean,clean.Tiles!);
        int CleanAt(int x,int y)=>(y-1600)*128+x-1488;
        float CleanHeight(int y)=>cleanTerrain.Height(CleanAt(1524,y));
        check(CleanHeight(1648)==-step && cleanTerrain.IsFace(CleanAt(1524,1664)) &&
            !cleanTerrain.IsFace(CleanAt(1524,1697)) && CleanHeight(1697) is >-108 and <-98 &&
            CleanHeight(1732)==-2*step &&
            Enumerable.Range(1649,84).All(y=>CleanHeight(y-1)-CleanHeight(y) is >=0 and <=1.001f),
            "the restored apron keeps its native lip and a plumb rock face above the graded soil toe");

        var lowWindow=Clean(1696,48,drawing);
        var lowTerrain=new Terrain(lowWindow,lowWindow.Tiles!);
        check(Enumerable.Range(1696,48).All(y=>Enumerable.Range(1488,128).All(x=>
            cleanTerrain.Height(CleanAt(x,y))==lowTerrain.Height((y-1696)*128+x-1488))),
            "the restored toe grade survives a crop that contains only the lower ground");
        var authored=Heights(Clean(1600,144,drawing with {NativeGuides=Array.Empty<CliffEdge>()}));
        check(authored(1524,1640)<-step && !restored.Authored().HasEdits,
            "an existing hand-drawn Forest survey keeps its own apron edge after restoration");

        // Retrace the continuous front across both forks of the river.
        // The upper course no longer has its own pair of side strokes.
        var connected=drawing with {Stencils=drawing.Stencils.Where(s=>!(s.Line==CliffLine.Single &&
            s.AX==s.BX && s.AX is 754 or 1148 && Math.Min(s.AY,s.BY)>=1602 && Math.Max(s.AY,s.BY)<=1660)).ToArray()};
        check(connected.Stencils.Length<drawing.Stencils.Length,"the Forest replay really removes the shared river sides");
        var south=Sample(112,1424,1808,384,connected);
        var heights=Heights(south);
        check(heights(480,1599)==0 && heights(480,1662) is >-64 and <-44 && heights(480,1725)==-2*step &&
            heights(1280,1598)==0 && heights(1280,1660) is >-64 and <-44 && heights(1280,1725)==-2*step,
            "both long southern bluffs descend from level three to one across the full front after a redraw");
        check(heights(850,1580)==0 && heights(850,1614) is >-44 and <-12 && heights(850,1680)==-step &&
            heights(850,1744) is >-94 and <-66 && heights(850,1772)==-2*step,
            "the two southern river walls meet the intermediate shelf without a hole");
        check(heights(1584,1512) is >-11 and <-10 && heights(1584,1550) is >-44 and <-12 && heights(1584,1592)==-step &&
            heights(1584,1640) is >-98 and <-60 && heights(1584,1680)==-2*step && heights(1870,1590)>-2*step,
            "the sewer flight descends to the apron above the second drop");
        var stairWindow=Sample(1504,1424,192,192,drawing);
        var stair=new Terrain(stairWindow,stairWindow.Tiles!);
        int StairAt(int x,int y)=>(y-1424)*192+x-1504;
        var landing=stair.Corners(StairAt(1582,1512));
        int cheek=StairAt(1563,1512);
        int rear=StairAt(1561,1488);
        check(landing.C==landing.D && Math.Abs(landing.C+step*.2f)<.001f &&
            landing.C==stair.Edges(StairAt(1582,1513)).Top &&
            !stair.HasCorners(cheek) && stair.Height(cheek)==0 &&
            stair.HasCorners(rear) && stair.Corners(rear).Bottom<0 && stair.StairShoulderBack(StairAt(1561,1489)) &&
            stair.Height(StairAt(1582,1455))==0,
            "the Forest approach dips to a level first board while its cheek and rear cut stay upright");
        var clippedStairs=Sample(1504,1488,192,192,drawing);
        var clipped=new Terrain(clippedStairs,clippedStairs.Tiles!);
        int clippedRear=1561-1504;
        check(clipped.StairShoulderBack(clippedRear+192) &&
            clipped.FloorAt(clippedRear)==stair.FloorAt(StairAt(1561,1488)) &&
            clipped.FloorAt(clippedRear)<0,
            "the rear stair shadow floor retains its signed depth when the bowl crosses the top of the capture");
        var river=Sample(832,1536,96,256,connected);
        var floor=new Terrain(river with {ElevationEdits=ElevationEdits.Empty},river.Tiles!).WithEdits(river);
        check(Enumerable.Range(1536,256).All(y=>heights(850,y)==floor.Height((y-1536)*96+18)),
            "Forest walls and the dry landing agree between a live partial preview and a full capture");
        var wet=river with {Tiles=Enumerable.Repeat(new TileInfo(true),river.Tiles!.Length).ToArray(),
            Sprites=new[]{new Sprite(Kind.Water,0,0,river.Width,river.Height)}};
        var crossing=new Terrain(wet,wet.Tiles!);
        int Pixel(int y)=>(y-1536)*96+32;
        check(crossing.IsFace(Pixel(1610)) && !crossing.Visible(Pixel(1610)) &&
            crossing.IsFace(Pixel(1740)) && !crossing.Visible(Pixel(1740)) &&
            crossing.Visible(Pixel(1680)) && crossing.Height(Pixel(1680))==-step-8 &&
            crossing.Height(Pixel(1550))==-8 && crossing.Height(Pixel(1780))==-2*step-8,
            "each Forest rock crossing masks its submerged tile only inside the wall");
        check(crossing.FloorAt(Pixel(1585))==-8 &&
            crossing.FloorAt(Pixel(1587)) is >-step and <0 &&
            crossing.FloorAt(Pixel(1680-step-8))==-step-8 &&
            Enumerable.Range(1714-step-8,8).All(y=>crossing.FloorAt(Pixel(y))==-step-8) &&
            crossing.FloorAt(Pixel(1661)) is >-2*step and <-step &&
            crossing.FloorAt(Pixel(1780-2*step-8))==-2*step-8,
            "the signed shadow floor follows both submerged crossings and the lower water planes");

        var shore=new ShoreTile(Dry.N,Terrain.DefaultWater,null);
        var meshes=new ShoreTile?[wet.Tiles!.Length];
        meshes[(1664-1536)/16*6+2]=shore;
        var coastFrame=wet with {World=new(){ForestBluffs=true,Coast=meshes}};
        var original=new Terrain(coastFrame with {ElevationEdits=ElevationEdits.Empty},wet.Tiles!);
        var lowered=original.WithEdits(coastFrame);
        check(ReferenceEquals(lowered.CoastAt(32,128),shore) && lowered.ShoreLevel(32,128)==-step &&
            original.ShoreLevel(32,128)==0 && Enumerable.Range(0,16).All(v=>Enumerable.Range(0,16).All(u=>
                Math.Abs(lowered.Height(Pixel(1664+v)+u)+step-original.Height(Pixel(1664+v)+u))<.0001f)),
            "live Forest changes move the entire shoreline with its shelf without mutating the shared mesh");
        var gap=drawing with {Stencils=drawing.Stencils.Where(s=>!(s.Line==CliffLine.Toe &&
            Math.Min(s.AX,s.BX)<34 && s.AY is >=536 and <=544)).ToArray()};
        var ledge=Heights(Sample(0,368,160,208,gap));
        check(gap.Stencils.Length<drawing.Stencils.Length && ledge(48,436)==step &&
            ledge(48,510) is >10 and <46 && ledge(48,548)==0,
            "a short Base ending beside the western stair return keeps the shelf sealed");
    }

    static void BackwoodsDrawing(Action<bool,string> check)
    {
        var key=TerrainMapKey.From("Maps/Backwoods","Backwoods");
        foreach(string season in new[]{"spring","summer","fall","winter"})
        {
            var survey=ElevationFiles.Seed(key,season);
            var ink=new TerrainGuideInk(CliffLayout.Fit(survey,Reconstruction.Game.ZScale),
                (e,z)=>(new(e.X*4,e.Y*4-(z??0)),new(e.Next.X*4,e.Next.Y*4-(z??0))),_=>default);
            var faces=ink.Connections.Faces().ToArray();
            check(faces.Length==5 && faces.All(face=>CliffBand.Measure(face)!=null) &&
                !survey.Authored().HasEdits && ink.Connections.Links.Count==0,
                $"{season} Backwoods has five complete cliff faces with explicit connections and native elevations");
            check(ink.Segments.All(s=>s.Exact) && ink.Segments.Length==survey.Stencils.Length &&
                ink.Segments.Select(s=>s.A.X<s.B.X || s.A.X==s.B.X && s.A.Y<s.B.Y?(s.A,s.B):(s.B,s.A))
                .Distinct().Count()==survey.Stencils.Length &&
                !ink.Segments.Any(s=>s.A.X>204 && s.A.X<260 && s.A.Y>=505 && s.A.Y<=592) &&
                !ink.Segments.Any(s=>s.A.X>580 && s.A.Y>600 && s.Part.Line==CliffLine.Toe),
                $"{season} Backwoods shows every measured stroke once and keeps treads and the hidden foot clear");
            check(survey.Stairs.Length==2 && survey.Stairs.All(s=>s.AX==BackwoodsTrail.Left &&
                s.BX==BackwoodsTrail.Right && s.AY==s.BY && s.AY==(s.Top?BackwoodsTrail.Top:BackwoodsTrail.Bottom)),
                $"{season} Backwoods labels align with the actual top and foot of the timber stairs");
        }

        var source=ElevationFiles.Seed(key,"fall");
        var mark=StairGuide.Across(true,new(260,507),new(204,506),true)!.Value;
        var next=source.MarkStair(mark);
        check(next.Stairs.Length==2 && next.Stairs.Contains(new(true,204,507,260,507)) &&
            source.SameCliffs(next) && !source.SameGeometry(next) && !source.SameDrawing(next) &&
            next.MarkStair(mark).SameDrawing(next) && !StairGuide.Across(true,new(99,4),new(99,4),false).HasValue,
            "redrawing a stair top backwards replaces just that label without altering the cliff or creating a dot");
        var diagonal=StairGuide.Across(false,new(71,23),new(51,12),false)!.Value;
        check(diagonal.A==new Vector2(51,12) && diagonal.B==new Vector2(71,23) &&
            TerrainGuideInk.Touches(new(61,10),new(61,28),1,diagonal.A,diagonal.B),
            "free diagonal stair labels follow the drag and accept a swept eraser");

        string root=Path.Combine(Path.GetTempPath(),"pbr-steps-"+Guid.NewGuid().ToString("N"));
        try
        {
            var files=new ElevationFiles(root);
            var changed=files.Update(key,"1","Backwoods",source,next,"fall");
            var saved=files.Read(key,"2","Backwoods","winter");
            check(saved.SameDrawing(changed) && saved.Stairs.Contains(mark),
                "the same edited stair landing reopens in a different season");
            var joined=files.Update(key,"2","Backwoods",source,source.MarkStair(diagonal),"fall");
            var undo=files.Update(key,"1","Backwoods",changed,source,"fall");
            check(joined.Stairs.Length==3 && joined.Stairs.Contains(mark) && undo.Stairs.Contains(diagonal) &&
                !undo.Stairs.Contains(mark) && undo.Stairs.Contains(source.Stairs.Single(s=>s.Top)),
                "undo of a stair redraw preserves another editor's independent landing");
            files.Update(key,"1","Backwoods",undo,ElevationEdits.Empty,"fall");
            check(files.Read(key,"2","Backwoods","spring").SameDrawing(ElevationEdits.Empty),
                "a completely cleared Backwoods drawing stays empty including its stair labels");
        }
        finally {if(Directory.Exists(root))Directory.Delete(root,true);}
    }

    static void SurveySeeds(Action<bool,string> check)
    {
        var map=TerrainMapKey.From("Maps/Backwoods","Backwoods");
        var island=TerrainMapKey.From("Maps/Island_N","IslandNorth");
        var summit=ElevationFiles.Seed(TerrainMapKey.From("Maps/Summit","Summit"));
        var rim=CliffLayout.Fit(summit);
        check(summit.SingleEdges.Length>0 && summit.Fronts.Length==0 &&
            summit.SingleEdges.ToHashSet().SetEquals(rim.Edits.SingleEdges) && !summit.Authored().HasEdits,
            "a surveyed rim keeps its full silhouette despite grid simplification and adds no imaginary base");

        var cave=ElevationFiles.Seed(TerrainMapKey.From("Maps/FarmCave","FarmCave"));
        var caveLayout=CliffLayout.Fit(cave);
        var caveInk=new TerrainGuideInk(caveLayout,(edge,z)=>(
            new Vector2(edge.X*4,edge.Y*4-(z??0)),new Vector2(edge.Next.X*4,edge.Next.Y*4-(z??0))),_=>default);
        var caveSides=caveInk.Segments.Where(line=>line.Part.Line==CliffLine.Single && line.Exact)
            .Select(line=>line.Part).ToHashSet();
        check(caveSides.Count>0 && cave.SingleEdges.All(edge=>caveSides.Contains(new(edge,CliffLine.Single))) &&
            !cave.Authored().HasEdits,
            "exact cave side guides remain visible through plan connectors and leave native heights unchanged");
        var seed=ElevationFiles.Seed(map);
        var other=ElevationFiles.Seed(island);
        check(seed.Fronts.Length>0 && seed.SingleEdges.Length>0 && seed.Stencils.Length>0 &&
            seed.NativeGuides.Length==seed.Edges.Length && !seed.Authored().HasEdits &&
            other.Edges.Length>0 && !seed.SameGeometry(other),
            "bundled guides are map-specific surveyed crests, bases and edges over the native surface");

        string path=Path.Combine(Path.GetTempPath(),"pbr-survey-"+Guid.NewGuid().ToString("N"));
        var files=new ElevationFiles(path);
        try
        {
            var first=files.Read(map,"1","Backwoods");
            check(first.SameGeometry(seed) && !Directory.Exists(path),
                "reading the initial map survey does not create or rewrite a draft");

            var front=first.Fronts.First(mark=>mark.CrestDrawn);
            var sample=first.Stencils.First(piece=>piece.Edge==front.Edge);
            var shifted=front.Edge with {Y=front.Edge.Y+30};
            var own=new ElevationEdits(new[]{new HeightPin(5,14,16)},new[]{shifted}){
                SingleEdges=new[]{shifted},Stencils=new[]{sample with {Edge=shifted,Line=CliffLine.Single}}};
            var erased=seed.Edges.Last();
            own=own with {ErasedJoins=new[]{erased}};
            var combined=own.AddSurvey(first);
            check(combined.Edges[0]==shifted && !combined.Edges.Contains(front.Edge) &&
                !combined.Edges.Contains(erased) && combined.Pins.SequenceEqual(own.Pins) &&
                combined.Stencils[0]==own.Stencils[0] && combined.ErasedJoins.SequenceEqual(own.ErasedJoins) &&
                combined.Fronts.Length>0 && combined.AddSurvey(first).SameGeometry(combined),
                "survey preview preserves a hand trace across a different plan cell, pins and erased joins");

            var moved=first.RetargetCrests(new HashSet<CliffEdge>{front.Edge},40);
            var saved=files.Update(map,"1","Backwoods",first,moved);
            var opened=files.Read(map,"2","Backwoods");
            check(opened.SameGeometry(saved) && opened.Authored().Edges.SequenceEqual(new[]{front.Edge}) &&
                opened.Fronts.Single(mark=>mark.Edge==front.Edge).TargetHeight==40,
                "a surveyed crest becomes a durable height correction when the user retargets it");

            files.Update(map,"2","Backwoods",opened,ElevationEdits.Empty);
            check(!files.Read(map,"1","Backwoods").HasEdits &&
                files.Read(island,"1","IslandNorth").SameGeometry(other),
                "removing guides stays saved and does not affect other map surveys");
        }
        finally {if(Directory.Exists(path))Directory.Delete(path,true);}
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
                restarted.Read(hilltop,"2","Farm").SameGeometry(ElevationFiles.Seed(hilltop)) &&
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

            var crestOnly=guides.Fronts.Single() with {Toe=null,ToeDrawn=false,ToeSnap=false};
            installed.Update(nextSection,"1","StardewPBR_ReviewYard_2",ElevationEdits.Empty,
                new ElevationEdits(Array.Empty<HeightPin>(),new[]{crestOnly.Edge}){Fronts=new[]{crestOnly}});
            var savedCrest=restarted.Read(nextSection,"2","StardewPBR_ReviewYard_2").Fronts.Single();
            check(savedCrest==crestOnly && savedCrest.ToeGuide==null && savedCrest.Rise==null,
                "a saved crest reloads with no base across installations and saves");
            var previous=restarted.Read(nextSection,"2","StardewPBR_ReviewYard_2");
            var dressed=previous.RetargetCrests(new HashSet<CliffEdge>{savedCrest.Edge},16);
            installed.Update(nextSection,"1","StardewPBR_ReviewYard_2",previous,dressed);
            var recovered=restarted.Read(nextSection,"2","StardewPBR_ReviewYard_2").Fronts.Single();
            var undoneCrest=restarted.Update(nextSection,"2","StardewPBR_ReviewYard_2",dressed,previous).Fronts.Single();
            check(recovered.TargetHeight==16 && recovered.CrestGuide==savedCrest.CrestGuide && undoneCrest==savedCrest,
                "the target height survives reopening and undo restores the original painted crest");

            var importedGuide=installed.Update(nextSection,"1","StardewPBR_ReviewYard_2",previous,
                previous with {NativeGuides=previous.Edges});
            var reviewed=importedGuide.RetargetCrests(new HashSet<CliffEdge>{savedCrest.Edge},18);
            installed.Update(nextSection,"1","StardewPBR_ReviewYard_2",importedGuide,reviewed);
            var reopened=restarted.Read(nextSection,"2","StardewPBR_ReviewYard_2");
            var restoredGuide=restarted.Update(nextSection,"2","StardewPBR_ReviewYard_2",reopened,importedGuide);
            check(reopened.NativeGuides.Length==0 && reopened.Fronts.Single().TargetHeight==18 &&
                restoredGuide.NativeGuides.SequenceEqual(previous.Edges) && !restoredGuide.Authored().HasEdits,
                "reopening preserves an activated native guide and undo restores its native status");

            var crestSide=new CliffEdge(4,5,false);
            var tracedSide=restoredGuide.JoinCrest(new Dictionary<CliffEdge,float>{{crestSide,20}});
            installed.Update(nextSection,"1","StardewPBR_ReviewYard_2",restoredGuide,tracedSide);
            var reloadedSide=restarted.Read(nextSection,"2","StardewPBR_ReviewYard_2");
            check(reloadedSide.CrestEdges.SequenceEqual(new[]{crestSide}) &&
                reloadedSide.GuideHeight(Array.IndexOf(reloadedSide.Edges,crestSide))==20 &&
                reloadedSide.Fronts.SequenceEqual(restoredGuide.Fronts),
                "a unified side crest survives reload alongside existing saved front and base profiles");

            var pixel=new GuideStencil(crestSide,CliffLine.Single,15,19,15,20);
            var retouched=reloadedSide.WithStencil(new[]{pixel});
            installed.Update(nextSection,"1","StardewPBR_ReviewYard_2",reloadedSide,retouched);
            var reloadedInk=restarted.Read(nextSection,"2","StardewPBR_ReviewYard_2");
            var undoneInk=restarted.Update(nextSection,"2","StardewPBR_ReviewYard_2",reloadedInk,reloadedSide);
            check(reloadedInk.Stencils.SequenceEqual(new[]{pixel}) && undoneInk.Stencils.Length==0 &&
                undoneInk.Edges.SequenceEqual(reloadedSide.Edges),
                "pixel traces compare by value across saves and undo removes ink without removing its cut");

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

    static void ProjectedGuides(Action<bool,string> check)
    {
        var first=new CliffEdge(4,15,true);
        var next=new CliffEdge(5,16,true);
        var duplicate=new CliffEdge(4,17,true);
        var sideA=new CliffEdge(8,14,true);
        var sideB=new CliffEdge(9,14,false);
        var level=new ElevationEdits(new[]{new HeightPin(5,15,32)},new[]{first,next,duplicate,sideA,sideB}) {
            Fronts=new[]{new CliffFront(first,20,47,true,true,TargetHeight:24),
                new CliffFront(next,26,51,true,true,TargetHeight:24),
                new CliffFront(duplicate,20.75f,47.25f,true,true,TargetHeight:24)},
            SingleEdges=new[]{sideA,sideB},NativeGuides=new[]{duplicate}
        };
        var fit=CliffLayout.Fit(level);
        static (Vector2,Vector2) Project(CliffEdge edge,float? _)=>
            (new(edge.X*4,edge.Y*4),new(edge.Next.X*4,edge.Next.Y*4));
        var ink=new TerrainGuideInk(fit,Project,pin=>new(pin.X*4,46));
        var crest=ink.Segments.Where(path=>path.Part.Line==CliffLine.Crest).ToArray();
        var a=crest.Where(path=>path.Part.Edge==first).Last();
        var b=crest.Where(path=>path.Part.Edge==next).First();
        check(crest.Length==4 && a.B==b.A && a.B.Y==23 && a.A.Y==20 &&
            fit.Coincident(first).SequenceEqual(new[]{duplicate}),
            "an angled crest joins across plan rows and draws one guide over a duplicate");
        var afterRestoration=CliffLayout.Fit(level with {NativeGuides=new[]{duplicate,next}});
        var restoredInk=new TerrainGuideInk(afterRestoration,Project,pin=>new(pin.X*4,46),
            point=>point.X>=16 && point.Y<=28);
        check(restoredInk.Segments.Any(path=>path.Part==new TerrainGuidePart(first,CliffLine.Crest)) &&
            restoredInk.Segments.Any(path=>path.Part==new TerrainGuidePart(next,CliffLine.Toe)) &&
            restoredInk.Segments.All(path=>path.Part!=new TerrainGuidePart(next,CliffLine.Crest)),
            "a restored stair hides only the covered starter crest and keeps the adjacent authored crest and native base");
        check(ink.Segments.Any(path=>path.Part.Line==CliffLine.Single &&
            path.A.X!=path.B.X && path.A.Y!=path.B.Y),
            "projected side guide corners can follow a diagonal");

        var cursor=new Vector2(18,47);
        var hits=ink.Segments.Where(path=>TerrainGuideInk.Touches(cursor,cursor,1,path.A,path.B))
            .Select(path=>path.Part).ToHashSet();
        foreach(var hit in hits.ToArray())
            foreach(var alias in fit.Coincident(hit.Edge))hits.Add(hit with {Edge=alias});
        var erased=level.EraseInk(hits,new HashSet<(int,int)>());
        check(hits.Contains(new(first,CliffLine.Toe)) && !hits.Contains(new(first,CliffLine.Crest)) &&
            !erased.Fronts.Single(f=>f.Edge==first).ToeDrawn &&
            !erased.Fronts.Single(f=>f.Edge==duplicate).ToeDrawn &&
            erased.Fronts.All(front=>front.CrestDrawn) && erased.Pins.Length==1,
            "the circular eraser touches the visible toe and its duplicate without deleting the crest");

        check(TerrainGuideInk.Touches(new(0,20),new(40,20),1,new(11,11),new(11,32)) &&
            !TerrainGuideInk.Touches(new(0,20),new(40,20),1,new(11,22),new(15,22)) &&
            TerrainGuideInk.Touches(new(3,3),new(3,3),4,new(6,5),new(6,5)),
            "a swept brush catches crossed guides and pins while ignoring nearby untouched marks");

        var rough=new Dictionary<int,float>{{4,18.5f},{5,21.5f}};
        bool Stone(int x,int y)=>y>=8 && y<15;
        var direct=CliffTracing.Fit(rough,CliffLine.Crest,Stone,false);
        var local=CliffTracing.Fit(rough,CliffLine.Crest,Stone,true,radius:CliffContours.SnapRadius);
        check(direct.Select(p=>p.Row).SequenceEqual(rough.Values) &&
            local.Select(p=>p.Row).SequenceEqual(rough.Values),
            "a north cliff stroke follows the pointer and optional snapping misses a distant course");
    }

    static void EraseAndNudge(Action<bool,string> check)
    {
        var neighbors=new[]{new CliffEdge(1,20,true),new CliffEdge(2,20,true),
            new CliffEdge(4,20,true),new CliffEdge(5,20,true)};
        var gap=new CliffEdge(3,20,true);
        var front=new CliffEdge(30,15,true);
        var draft=new ElevationEdits(Array.Empty<HeightPin>(),neighbors.Append(front).ToArray()){
            Fronts=new[]{new CliffFront(front,40,64,true,true)},SingleEdges=neighbors
        };
        var initial=Ink(draft);
        var spot=new Vector2(14,80);
        var erased=initial.Erase(draft,spot,spot,.25f,.25f);
        check(initial.Segments.Any(path=>path.Part.Edge==gap) && erased.ErasedJoins.Contains(gap) &&
            erased.Edges.SequenceEqual(draft.Edges) &&
            Ink(erased).Segments.All(path=>path.Part.Edge!=gap),
            "erasing an inferred cliff join keeps the gap open through a rebuild");
        var drawn=draft with {Edges=draft.Edges.Append(gap).ToArray(),SingleEdges=neighbors.Append(gap).ToArray()};
        var after=Ink(drawn).Erase(drawn,spot,spot,.25f,.25f);
        check(!after.Edges.Contains(gap) && !CliffLayout.Fit(after).Edits.Edges.Contains(gap) &&
            CliffLayout.Fit(after.JoinCrest(new Dictionary<CliffEdge,float>{{gap,0}})).Edits.Edges.Contains(gap),
            "a removed single section stays erased until the user draws it back");

        var edge=new CliffEdge(10,16,false);
        var key=new TerrainGuidePart(edge,CliffLine.Single);
        var line=ElevationEdits.Empty.JoinCrest(new Dictionary<CliffEdge,float>{{edge,24}})
            .WithStencil(new[]{GuideStencil.At(key,new(40,20),new(40,64))});
        var ink=Ink(line);
        var editable=line.Edges.ToHashSet();
        var point=new Vector2(40,40);
        var grabbed=ink.PickPoint(point,2,editable)!.Value;
        var split=ink.RefitPoint(grabbed,point,editable)!.Value.Pieces;
        check(grabbed.InsertOn.HasValue && split.Length==2 &&
            split[0].A==new Vector2(40,20) && split[0].B==point &&
            split[1].A==point && split[1].B==new Vector2(40,64),
            "clicking the middle of a long guide subdivides it at the grab without shifting the line");
        var shift=ink.RefitPoint(grabbed,new(44,40),editable)!.Value;
        var shifted=shift.Pieces.Where(piece=>piece.A!=piece.B).ToArray();
        check(shift.Point.Point==new Vector2(44,40) && shifted.Length>4 &&
            shifted.All(piece=>piece.AY<piece.BY) &&
            shifted.Any(piece=>piece.A==new Vector2(40,20) && piece.BX==40 && piece.BY<40) &&
            shifted.Any(piece=>piece.B==new Vector2(40,64) && piece.AX==40 && piece.AY>40),
            "sideways Nudge refits a smooth ordered section while the ends of a long edge stay fixed");
        var slid=ink.RefitPoint(grabbed,new(44,48),editable)!.Value;
        check(slid.Point.Point==new Vector2(44,48) && slid.Pieces.Where(piece=>piece.A!=piece.B)
            .All(piece=>piece.AY<piece.BY),
            "sliding a handle past its old neighbors extends the local refit without folding the guide");

        var local=line.WithStencil(shifted);
        var clipped=Ink(local).Erase(local,new(44,40),new(44,40),.25f,.25f);
        check(clipped.Edges.SequenceEqual(line.Edges) && clipped.Stencils.ToHashSet().SetEquals(shifted
            .Where(piece=>!TerrainGuideInk.Touches(new(44,40),new(44,40),.25f,piece.A,piece.B))),
            "the eraser clears the covered spans and keeps the unhit parts of a subdivided guide");

        var dir=Path.Combine(Path.GetTempPath(),"pbr-erased-join-"+Guid.NewGuid().ToString("N"));
        try
        {
            var map=TerrainMapKey.From("Maps/TerrainEditorFixture","Farm");
            var store=new ElevationFiles(dir);
            var saved=store.Update(map,"play","Farm",ElevationEdits.Empty,draft);
            var clean=Ink(saved).Erase(saved,spot,spot,.25f,.25f);
            store.Update(map,"play","Farm",saved,clean);
            var reopened=new ElevationFiles(dir).Read(map,"play","Farm");
            var undone=store.Update(map,"play","Farm",reopened,saved);
            check(reopened.ErasedJoins.SequenceEqual(new[]{gap}) && Ink(reopened).Segments.All(path=>path.Part.Edge!=gap) &&
                undone.ErasedJoins.Length==0 && Ink(undone).Segments.Any(path=>path.Part.Edge==gap),
                "saved erased joins persist on reopen and undo restores the prior fitted guide");
        }
        finally {Directory.Delete(dir,true);}

        static TerrainGuideInk Ink(ElevationEdits edits)=>new(CliffLayout.Fit(edits),(edge,_)=>(
            new(edge.X*4,edge.Y*4),new(edge.Next.X*4,edge.Next.Y*4)),_=>default);
    }

    static void ContinuousBase(Action<bool,string> check)
    {
        var left=new CliffEdge(10,16,true);
        var right=new CliffEdge(11,17,true);
        var old=ElevationEdits.Empty.JoinCrest(new Dictionary<CliffEdge,float>{{left,24},{right,24}})
            .WithStencil(new[]{
                new GuideStencil(left,CliffLine.Single,40,40,42,41),new GuideStencil(left,CliffLine.Single,42,41,44,44),
                new GuideStencil(right,CliffLine.Single,44,44,46,46),new GuideStencil(right,CliffLine.Single,46,46,48,48)
            });
        var targets=new HashSet<CliffEdge>();
        var measured=new Dictionary<CliffEdge,CliffFront>{
            {left,CliffFront.Trace(left,CliffLine.Toe,65,null)},
            {right,CliffFront.Trace(right,CliffLine.Toe,72,null)}
        };
        var paired=old.WithCliffStroke(measured.Keys,24,measured,editedFronts:targets);
        var path=new Vector2[]{new(40,65),new(42,65),new(42,69),new(42,72),new(44,72),new(46,72),new(48,72)};
        var traced=CrestSketch.DrawBase(paired,path,Ink(old),CliffLayout.Fit(paired),targets);
        var ink=Ink(traced);
        var top=ink.Segments.Where(span=>span.Part.Line==CliffLine.Crest).Select(span=>(span.A,span.B));
        var bottom=ink.Segments.Where(span=>span.Part.Line==CliffLine.Toe).Select(span=>(span.A,span.B));
        check(targets.SetEquals(measured.Keys) && top.ToHashSet().SetEquals(old.Stencils.Select(span=>(span.A,span.B))),
            "adding a base keeps the original crest ink exactly at its drawn coordinates");
        check(bottom.ToHashSet().SetEquals(path.Zip(path.Skip(1))),
            "the base keeps every segment through a vertical turn and joins adjoining sections");

        var alias=new CliffEdge(10,17,true);
        var overlap=new ElevationEdits(Array.Empty<HeightPin>(),new[]{left,alias}){
            Fronts=new[]{new CliffFront(left,40,65,true,true),new CliffFront(alias,41,66,true,true)}
        };
        var overlapLayout=CliffLayout.Fit(overlap);
        var aliasPath=new Vector2[]{new(40,65),new(42,67),new(42,70),new(44,70)};
        var aliasDraft=CrestSketch.DrawBase(overlap,aliasPath,Ink(overlap),overlapLayout,new HashSet<CliffEdge>{alias});
        check(Ink(aliasDraft).Segments.Where(span=>span.Part.Line==CliffLine.Toe)
            .Select(span=>(span.A,span.B)).ToHashSet().SetEquals(aliasPath.Zip(aliasPath.Skip(1))),
            "a base drawn on a fitted duplicate is saved on the visible section without losing any spans");

        var dir=Path.Combine(Path.GetTempPath(),"pbr-legacy-crest-ink-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=new ElevationFiles(dir);
            var map=TerrainMapKey.From("Maps/TerrainEditorFixture","Farm");
            store.Update(map,"play","Farm",ElevationEdits.Empty,paired with {Stencils=old.Stencils});
            var migrated=store.Read(map,"play","Farm");
            check(Ink(migrated).Segments.Where(span=>span.Part.Line==CliffLine.Crest)
                .Select(span=>(span.A,span.B)).ToHashSet().SetEquals(old.Stencils.Select(span=>(span.A,span.B))),
                "older paired cliffs recover exact crest points stored under the side role");
        }
        finally {Directory.Delete(dir,true);}

        static TerrainGuideInk Ink(ElevationEdits edits)=>new(CliffLayout.Fit(edits),(edge,z)=>(
            new(edge.X*4,edge.Y*4-(z??0)),new(edge.Next.X*4,edge.Next.Y*4-(z??0))),_=>default);
    }

    static void UnifiedCrests(Action<bool,string> check)
    {
        const int cell=ElevationEdits.Cell;
        var left=new CliffEdge(10,16,true);
        var right=new CliffEdge(14,16,true);
        var draft=new ElevationEdits(Array.Empty<HeightPin>(),new[]{left,right}) {
            Fronts=new[]{new CliffFront(left,40,64,true,true,TargetHeight:24),
                new CliffFront(right,40,64,true,true,TargetHeight:24)}
        };
        var layout=CliffLayout.Fit(draft);
        var ink=new TerrainGuideInk(layout,Project,_=>default);
        var stroke=CrestSketch.Trace(new Vector2[]{new(42,40),new(46,40),new(50,40),new(54,40),new(58,40)},
            8,ink,layout.Edits.Edges.ToHashSet());
        var joined=draft.JoinCrest(stroke);
        check(stroke.Count==3 && stroke.Keys.All(edge=>edge.Y==16 && edge.AlongX) &&
            stroke.Values.All(value=>value==24) && CliffLayout.Fit(joined).OpenEnds.Count==2 &&
            joined.Fronts.SequenceEqual(draft.Fronts),
            "a single crest stroke stitches two saved fronts at their height and preserves both bases");
        var empty=new TerrainGuideInk(CliffLayout.Fit(ElevationEdits.Empty),Project,_=>default);
        var loop=CrestSketch.Trace(new Vector2[]{new(48,32),new(64,32),new(64,48),new(48,48),new(48,32)},
            16,empty,new HashSet<CliffEdge>());
        var plateau=CliffLayout.Fit(ElevationEdits.Empty.JoinCrest(loop));
        var direction=CrestSketch.Orient(plateau.Geometry);
        var back=new CliffEdge(13,12,true);var front=new CliffEdge(13,16,true);
        var leftSide=new CliffEdge(12,13,false);var rightSide=new CliffEdge(16,13,false);
        const int size=24;
        var field=new ElevationField(0,0,size,size,new float[size*size],new bool[size*size],
            plateau.Geometry,1,_=>null,perimeterCrests:direction.ToDictionary(pair=>pair.Key,pair=>(pair.Value,16f)));
        check(loop.Count==16 && plateau.OpenEnds.Count==0 && direction.Count==16 && direction[back] &&
            !direction[front] && direction[leftSide] && !direction[rightSide] &&
            field.Sample(12,13,0,.5f)==16 && field.Sample(11,13,1,.5f)==0 &&
            field.Sample(13,12,.5f,0)==16 && field.Sample(13,11,.5f,1)==0,
            "the same crest tool defines front, side and rear height cuts around one plateau");
        var mixed=plateau.Geometry with {CrestEdges=new[]{front}};
        var levels=CrestSketch.PerimeterLevels(mixed);
        check(levels.Count==16 && levels[leftSide]==(true,16f) && levels[rightSide]==(false,16f) &&
            levels[back]==(true,16f),"closing a crest with Edge strokes carries its height around the four sides");
        var edited=joined.EraseInk(new HashSet<TerrainGuidePart>{new(stroke.Keys.First(),CliffLine.Single)},
            new HashSet<(int,int)>());
        check(edited.CrestEdges.Length==2 && edited.Fronts.SequenceEqual(draft.Fronts),
            "erasing a joined perimeter crest keeps the separate saved base data");

        static (Vector2 A,Vector2 B) Project(CliffEdge edge,float? hint)=>
            (new(edge.X*cell,edge.Y*cell-(hint??0)),new(edge.Next.X*cell,edge.Next.Y*cell-(hint??0)));
    }

    static void BentStrokes(Action<bool,string> check)
    {
        var map=new TerrainStrokeBounds(Vector2.Zero,new(160,128));
        // A wall going down from the top border, across a shelf, up to
        // a plateau, and down again. The broad tile mask has square steps
        // where the color transition on the art is diagonal.
        static int Lip(int x)=>x<52?48:x<76?100-x:x<92?24:Math.Min(60,x-68);
        static bool Mask(int x,int y)=>x>=16 && y>=Lip(x/16*16)/16*16;
        static uint Paint(int x,int y)=>x>=18 && y>=Lip(x)?0xff402030:0xffd09050;
        var input=new List<Vector2>();
        for(int y=0;y<=47;y++)
        {
            input.Add(new(18+(y/8)%2,y));
            if(y%4==2)input.Add(new(17,y));
        }
        input.AddRange(new Vector2[]{new(20,46),new(19,49),new(22,48)});
        for(int x=23;x<=128;x++)input.Add(new(x,Lip(x)+(x%3-1)));
        var counts=new List<int>();
        foreach(var path in new[]{input,input.AsEnumerable().Reverse().ToList()})
        {
            int draws=0;
            IReadOnlyList<Vector2> fitted=Array.Empty<Vector2>();
            var result=CrestSketch.DrawGesture(ElevationEdits.Empty,path,(draft,raw)=>
            {
                draws++;
                fitted=CliffContours.FitStroke(raw,Mask,CliffLine.Crest,map,Paint);
                return Draw(draft,fitted);
            });
            counts.Add(draws);
            var chain=path==input?fitted.ToArray():fitted.Reverse().ToArray();
            check(chain.Length>140 && chain.Distinct().Count()==chain.Length &&
                chain.Zip(chain.Skip(1)).All(pair=>{
                    var step=pair.Second-pair.First;
                    return step.LengthSquared()<=2 && (pair.First.X<22?step.Y>=0:step.X>=0);
                }),"one connected crest follows the corner and both slopes "+(path==input?"forward":"in reverse"));
            check(chain.Where(p=>p.X is >56 and <73 or >96 and <124).All(p=>Math.Abs(p.Y-Lip((int)p.X))<=1),
                "a stepped rock mask cannot pull an entire slope off the painted boundary "+(path==input?"forward":"in reverse"));
            var again=Draw(result,fitted.Reverse().ToArray());
            var ink=Ink(again).Segments.Where(s=>s.A!=s.B).ToArray();
            check(ink.Length==chain.Length-1 && chain.Zip(chain.Skip(1)).All(pair=>ink.Any(s=>
                s.A==pair.First && s.B==pair.Second || s.B==pair.First && s.A==pair.Second)),
                "retracing a bent cliff in reverse leaves exactly one copy of each link "+(path==input?"forward":"in reverse"));
        }
        check(counts.All(n=>n==1),"a short jog near a turn cannot split the drag into separately saved strokes");

        // Old ink can leave the brush radius and come right back. Discard
        // the intervening detour, but keep the independent parallel line.
        var old=new CliffEdge(8,12,true);
        var other=new CliffEdge(8,16,true);
        var damaged=ElevationEdits.Empty.JoinCrest(new Dictionary<CliffEdge,float>{{old,0},{other,0}})
            .WithStencil(new[]{
                new GuideStencil(old,CliffLine.Single,32,48,34,48),
                new GuideStencil(old,CliffLine.Single,34,48,34,53),
                new GuideStencil(old,CliffLine.Single,34,53,36,53),
                new GuideStencil(old,CliffLine.Single,36,53,36,48),
                new GuideStencil(old,CliffLine.Single,36,48,40,48),
                new GuideStencil(other,CliffLine.Single,32,64,40,64)
            });
        var healed=Draw(damaged,Enumerable.Range(32,9).Select(x=>new Vector2(x,48)).ToArray());
        var spans=Ink(healed).Segments.Where(s=>s.A!=s.B).ToArray();
        check(spans.Length==9 && spans.Count(s=>s.A.Y==48 && s.B.Y==48)==8 &&
            spans.Count(s=>s.Part.Edge==other)==1,
            "a retrace removes the arc between contacts even when it briefly leaves the brush radius");

        static TerrainGuideInk Ink(ElevationEdits d)=>new(CliffLayout.Fit(d),(e,z)=>
            (new(e.X*4,e.Y*4-(z??0)),new(e.Next.X*4,e.Next.Y*4-(z??0))),_=>default);
        static ElevationEdits Draw(ElevationEdits d,IReadOnlyList<Vector2> line)=>
            CrestSketch.DrawStencil(d,line,0,Ink(d),d.Edges.ToHashSet(),CliffLine.Crest);
    }

    static void StraightStrokes(Action<bool,string> check)
    {
        var map=new TerrainStrokeBounds(Vector2.Zero,new(96,96));
        // A vertical drag sampled at high zoom. Some frames move only
        // sideways, others cross several rows, ending at the map boundary.
        var raw=new List<Vector2>();
        int breaks=0;
        for(int y=56;y>=0;y--)
        {
            int x=48+(y/6)%2;
            Add(new(x,y));
            if(y%3==0)Add(new(x+1,y));
        }
        void Add(Vector2 point)=>raw.Add(point);
        CrestSketch.DrawGesture(ElevationEdits.Empty,raw,(draft,_)=>{breaks++;return draft;});
        check(breaks==1 && raw[0].Y==56 && raw[^1].Y==0,
            "one slow upward drag with sideways pointer jitter remains a single edit");

        static bool Rock(int x,int y)=>x>=48+(y/5)%2;
        var fitted=CliffContours.FitStroke(raw,Rock,CliffLine.Crest,map);
        var down=CliffContours.FitStroke(raw.AsEnumerable().Reverse().ToArray(),Rock,CliffLine.Single,map);
        check(fitted.Count==57 && fitted.Select((p,i)=>p==new Vector2(48+(56-i)/5%2,56-i)).All(ok=>ok) &&
            down.SequenceEqual(fitted.Reverse()),
            "crest and edge track the same rock pixels once per row in either direction through row zero");
        static bool BrokenRock(int x,int y)=>y is >12 and <36 && x>=52;
        var interrupted=CliffContours.FitStroke(raw,BrokenRock,CliffLine.Crest,map);
        check(interrupted[32].X==52 && interrupted.Zip(interrupted.Skip(1)).All(pair=>
            Math.Abs(pair.First.X-pair.Second.X)<=1) && interrupted.SequenceEqual(
                CliffContours.FitStroke(raw.AsEnumerable().Reverse().ToArray(),BrokenRock,CliffLine.Crest,map).Reverse()),
            "a missing band of cliff pixels cannot create a sideways jump or direction-dependent fit");
        var right=CliffContours.FitStroke(raw.Select(p=>new Vector2(56-p.Y,p.X)).ToArray(),
            (x,y)=>y<48+(x/5)%2,CliffLine.Toe,map);
        check(right.Count==57 && right.Select((p,i)=>p==new Vector2(i,48+i/5%2)).All(ok=>ok),
            "ground follows the base horizontally without folding back when the cursor pauses");
        var turn=new Vector2[]{new(40,40),new(42,40),new(44,40),new(44,42),new(44,44)};
        var angle=CliffContours.FitStroke(turn,(_,_)=>false,CliffLine.Crest,map);
        check(angle.Count==9 && angle.Where((_,i)=>i%2==0).SequenceEqual(turn),
            "a deliberate right angle stays free to turn when there is no rock to snap to");

        var cuts=Enumerable.Range(0,14).Select(row=>new CliffEdge(12,row,false)).ToArray();
        var initial=ElevationEdits.Empty.JoinCrest(cuts.ToDictionary(e=>e,_=>0f))
            .WithStencil(cuts.Select(e=>new GuideStencil(e,CliffLine.Single,48,e.Y*4,48,
                e.Y is >=4 and <=9?e.Y*4:e.Y*4+4)));
        var middle=Draw(initial,Enumerable.Range(21,11).Select(y=>new Vector2(48,y)).Reverse().ToArray());
        check(middle.Edges.SequenceEqual(initial.Edges) &&
            middle.Stencils.Count(p=>p.AY>20 && p.AY<=31 && p.BY==p.AY-1)==10,
            "drawing entirely inside a masked gap reuses hidden cuts and restores every covered row");

        var side=new CliffEdge(12,14,false);
        var arm=new GuideStencil(side,CliffLine.Single,48,56,47,57);
        var joined=initial.JoinCrest(new Dictionary<CliffEdge,float>{{side,0}},crest:false)
            .WithStencil(new[]{arm,new GuideStencil(side,CliffLine.Single,47,57,47,60)});
        var repaired=Draw(joined,new[]{new Vector2(47,58),new Vector2(47,57)}.Concat(fitted).ToArray());
        var visible=Ink(repaired).Segments.Where(p=>p.A!=p.B).ToArray();
        var crest=visible.Where(p=>p.Part.Edge!=side).ToArray();
        var links=crest.SelectMany(p=>new[]{p.A,p.B}).ToLookup(p=>p);
        check(crest.Length==56 && crest.All(p=>p.A.Y-p.B.Y==1) &&
            links.Count(g=>g.Count()==1)==2 && links.All(g=>g.Count()<=2) &&
            links[new(48,56)].Count()==1 && visible.Any(p=>p.A==arm.A && p.B==arm.B),
            "a redraw through a broken crest trims the overshoot at the existing side junction and keeps both arms");

        static TerrainGuideInk Ink(ElevationEdits d)=>new(CliffLayout.Fit(d),(e,z)=>
            (new(e.X*4,e.Y*4-(z??0)),new(e.Next.X*4,e.Next.Y*4-(z??0))),_=>default);
        static ElevationEdits Draw(ElevationEdits d,IReadOnlyList<Vector2> line)=>
            CrestSketch.DrawStencil(d,line,0,Ink(d),d.Edges.ToHashSet(),CliffLine.Crest);
    }

    static void PixelEdgeStrokes(Action<bool,string> check)
    {
        var blank=ElevationEdits.Empty;
        var ink=new TerrainGuideInk(CliffLayout.Fit(blank),(e,z)=>
            (new(e.X*4,e.Y*4-(z??0)),new(e.Next.X*4,e.Next.Y*4-(z??0))),_=>default);
        Vector2[] drag={new(24,24),new(34,30),new(34,36)};
        static bool Rock(int x,int y)=>x>=34 || y>=24+(x-24)*6/10;
        var fitted=CliffContours.FitStroke(drag,Rock,CliffLine.Single,new(new(0,0),new(72,72)));
        foreach(bool snap in new[]{false,true})
        {
            var outline=CrestSketch.DrawStencil(blank,snap?fitted:drag,0,ink,new HashSet<CliffEdge>(),
                CliffLine.Single,snap?Rock:null);
            var visible=outline.Stencils.Where(s=>s.A!=s.B).ToArray();
            check(visible.Length>3 && visible.All(Axis) &&
                visible.Zip(visible.Skip(1)).All(pair=>pair.First.B==pair.Second.A),
                "new manual and snapped Edge strokes form one connected line of horizontal and vertical pixels");
        }

        var key=new CliffEdge(10,10,true);
        var corner=new GuideStencil(key,CliffLine.Single,40,40,41,41);
        static bool RockCorner(int x,int y)=>x==39 && y==40 || x==40 && y==41;
        var steps=corner.PixelSteps(RockCorner).ToArray();
        var reverse=(corner with {AX=41,AY=41,BX=40,BY=40}).PixelSteps(RockCorner).ToArray();
        check(steps[0].B==new Vector2(40,41) &&
            steps.Select(s=>s.A).Append(corner.B).SequenceEqual(reverse.Select(s=>s.B).Prepend(corner.B).Reverse()),
            "either stroke direction takes the pixel corner along the painted rock boundary");

        var crest=Cut(11,CliffLine.Crest);
        var toe=Cut(13,CliffLine.Toe);
        var previous=blank.WithStencil(new[]{corner,crest,toe});
        var painted=Cut(12,CliffLine.Single);
        var changed=previous.WithStencil(new[]{painted}).StepNewEdges(previous);
        check(changed.Stencils.Contains(corner) && changed.Stencils.Contains(crest) && changed.Stencils.Contains(toe) &&
            changed.Stencils.Where(s=>s.Edge==painted.Edge).All(Axis),
            "editing an Edge leaves older diagonal guides and Crest and Base guides intact");

        var east=new CliffEdge(11,12,true);
        var west=new CliffEdge(10,12,true);
        var start=blank.JoinCrest(new Dictionary<CliffEdge,float>{{west,0}},crest:false)
            .WithStencil(new[]{new GuideStencil(west,CliffLine.Single,40,50,44,50)});
        var end=start.JoinCrest(new Dictionary<CliffEdge,float>{{east,0}},crest:false)
            .WithStencil(new[]{new GuideStencil(east,CliffLine.Single,45,51,49,51)});
        var joined=CliffNetwork.CommitLinks(start,end).StepNewEdges(start);
        check(joined.Stencils.Length==4 && joined.Stencils.All(Axis) && new CliffNetwork(joined).Links.Count==0,
            "a saved automatic Edge join stays connected without a diagonal bridge");

        static GuideStencil Cut(int x,CliffLine role)=>new(new(x,10,true),role,x*4,40,x*4+4,42);
        static bool Axis(GuideStencil s)=>s.AX==s.BX || s.AY==s.BY;
    }

    static void ReturnStrokes(Action<bool,string> check)
    {
        var guides=Enumerable.Range(10,6).Select(x=>new CliffEdge(x,19,true)).ToArray();
        var baseDraft=new ElevationEdits(Array.Empty<HeightPin>(),guides){
            Fronts=guides.Select(edge=>new CliffFront(edge,48,76,true,true)).ToArray()
        };
        var forward=Enumerable.Range(40,21).Select(x=>new Vector2(x,76));
        var backwards=Enumerable.Range(40,21).Reverse().Select(x=>new Vector2(x,79));
        var baseStroke=Replay(baseDraft,forward.Concat(backwards),Base);
        var toe=Ink(baseStroke).Segments.Where(span=>span.Part.Line==CliffLine.Toe &&
            span.A!=span.B && span.A.X>41 && span.A.X<59 && span.B.X>41 && span.B.X<59).ToArray();
        check(toe.Length>8 && toe.All(span=>span.A.Y==79 && span.B.Y==79),
            "one ground stroke that reverses direction replaces its outward pass with a single base");

        var edgeForward=Enumerable.Range(44,21).Select(y=>new Vector2(80,y));
        var edgeReverse=Enumerable.Range(44,21).Reverse().Select(y=>new Vector2(83,y));
        var side=Replay(ElevationEdits.Empty,edgeForward.Concat(edgeReverse),Crest);
        var edgeInk=Ink(side).Segments.Where(span=>span.A!=span.B &&
            Math.Min(span.A.Y,span.B.Y)>45 && Math.Max(span.A.Y,span.B.Y)<63).ToArray();
        check(side.CrestEdges.Length==0 && side.Fronts.Length==0 &&
            edgeInk.Length>8 && edgeInk.All(span=>span.A.X==83 && span.B.X==83),
            "side edges use the same return-pass cleanup as a ground guide");

        ElevationEdits Base(ElevationEdits state,IReadOnlyList<Vector2> points)=>
            CrestSketch.DrawBase(state,points,Ink(state),CliffLayout.Fit(state),guides.ToHashSet());
        static ElevationEdits Crest(ElevationEdits state,IReadOnlyList<Vector2> points)=>
            CrestSketch.DrawStencil(state,points,16,Ink(state),CliffLayout.Fit(state).Edits.Edges.ToHashSet(),CliffLine.Single);
        static ElevationEdits Replay(ElevationEdits state,IEnumerable<Vector2> input,
            Func<ElevationEdits,IReadOnlyList<Vector2>,ElevationEdits> draw)
        {
            return CrestSketch.DrawGesture(state,input.ToList(),draw);
        }
        static TerrainGuideInk Ink(ElevationEdits state)=>new(CliffLayout.Fit(state),(edge,z)=>(
            new(edge.X*4,edge.Y*4-(z??0)),new(edge.Next.X*4,edge.Next.Y*4-(z??0))),_=>default);
    }

    static void PaintedBaseGuides(Action<bool,string> check)
    {
        static int Toe(int x)=>x is >=14 and <=20?36:34;
        static bool TerracedRock(int x,int y)=>y is >=25 && y<Toe(x);
        var rough=Enumerable.Range(10,17).Select(x=>new Vector2(x,x is 10 or 26?34:37)).ToArray();
        var fitted=CliffContours.FitToe(rough,TerracedRock);
        check(fitted[0]==rough[0] && fitted[^1]==rough[^1] &&
            fitted.Skip(3).Take(11).All(point=>point.Y==Toe((int)point.X)),
            "a base nudge follows nearby native pixel steps while the ends remain fixed");
        var vertical=Enumerable.Range(34,11).Select(y=>new Vector2(y is 34 or 44?22:24,y)).ToArray();
        var sidePixels=CliffContours.FitToe(vertical,(x,y)=>x is >=15 and <22);
        check(sidePixels.All(point=>point.X==22),
            "a base nudge also follows a steep toe with rock on its side");

        var left=new CliffEdge(4,10,true);
        var right=new CliffEdge(6,10,true);
        var separate=new CliffEdge(7,12,true);
        var draft=new ElevationEdits(Array.Empty<HeightPin>(),new[]{left,right,separate}){
            Fronts=new[]{new CliffFront(left,30,40,true,true),new CliffFront(right,30,40,true,true),
                new CliffFront(separate,37,46,true,true)},
            Stencils=new[]{new GuideStencil(left,CliffLine.Toe,16,40,20,40),
                new GuideStencil(right,CliffLine.Toe,26,40,32,40),
                new GuideStencil(separate,CliffLine.Toe,29,46,35,46)}
        };
        var layout=CliffLayout.Fit(draft);
        var ink=new TerrainGuideInk(layout,(edge,z)=>
            (new(edge.X*4,edge.Y*4-(z??0)),new(edge.Next.X*4,edge.Next.Y*4-(z??0))),_=>default);
        static bool StraightRock(int x,int y)=>y is >=27 and <40;
        var drawn=new Vector2[]{new(16,40),new(18,40),new(20,40)};
        var extended=ink.ExtendBase(drawn,StraightRock);
        check(extended[^1]==new Vector2(26,40) && extended.All(point=>point.Y==40) &&
            ink.ExtendBase(drawn.Reverse().ToArray(),StraightRock)[0]==new Vector2(26,40) &&
            ink.ExtendBase(drawn,(_,_)=>false).SequenceEqual(drawn),
            "a leftward or rightward base stroke extends to the next tip only where the rock boundary continues");

        var shared=draft.WithStencil(new[]{
            new GuideStencil(right,CliffLine.Toe,26,40,32,40),
            new GuideStencil(right,CliffLine.Toe,26,40,54,38)});
        var sharedInk=new TerrainGuideInk(CliffLayout.Fit(shared),(edge,z)=>
            (new(edge.X*4,edge.Y*4-(z??0)),new(edge.Next.X*4,edge.Next.Y*4-(z??0))),_=>default);
        check(sharedInk.ExtendBase(drawn,StraightRock).SequenceEqual(drawn),
            "a nearby junction stays unavailable to the base brush even when both connected spans extend beyond the gap");


        var editable=draft.Edges.ToHashSet();
        var selected=ink.PickPoint(new(20,40),.5f,editable)!.Value;
        var move=ink.RefitPoint(selected,new(23,42),editable,StraightRock)!.Value;
        var refitted=draft.WithStencil(move.Pieces);
        var toe=refitted.Stencils.Where(piece=>piece.Line==CliffLine.Toe && piece.Edge!=separate && piece.A!=piece.B).ToArray();
        var degrees=toe.SelectMany(piece=>new[]{piece.A,piece.B}).ToLookup(point=>point);
        var tips=degrees.Where(group=>group.Count()==1).Select(group=>group.Key).ToHashSet();
        check(tips.SetEquals(new[]{new Vector2(16,40),new Vector2(32,40)}) &&
            degrees.All(group=>group.Count()<=2) && toe.All(piece=>piece.AY==40 && piece.BY==40) &&
            refitted.Stencils.Where(piece=>piece.Edge==separate).SequenceEqual(draft.Stencils.Where(piece=>piece.Edge==separate)),
            "moving a base endpoint welds the nearby continuation and keeps a separate toe untouched");
    }

    static void RedrawnJunction(Action<bool,string> check)
    {
        var pen=new TerrainLineBuilder();
        pen.Rim((20,40),(44,40),(68,40));
        pen.Edge((44,40),(44,44),(44,48),(44,52),(44,60));
        var draft=pen.Finish();
        var layout=CliffLayout.Fit(draft);
        var ink=new TerrainGuideInk(layout,(_,_)=>default,_=>default);
        var stroke=Enumerable.Range(32,25).Select(x=>new Vector2(x,45)).ToArray();
        foreach(var path in new[]{stroke,stroke.Reverse().ToArray()})
        {
            var answer=CrestSketch.DrawStencil(draft,path,0,ink,layout.Edits.Edges.ToHashSet(),CliffLine.Crest);
            var network=new CliffNetwork(answer);
            CheckJoin(answer,network);
        }

        var other=new TerrainLineBuilder();
        other.Rim((20,40),(44,40),(68,40));
        other.Edge((44,40),(44,36),(44,32),(44,20));
        var north=other.Finish();
        var oldLayout=CliffLayout.Fit(north);
        var input=new TerrainGuideInk(oldLayout,(_,_)=>default,_=>default);
        var moved=CrestSketch.DrawStencil(north,stroke,0,input,oldLayout.Edits.Edges.ToHashSet(),CliffLine.Crest);
        var side=moved.Stencils.Where(s=>s.Line==CliffLine.Single && !moved.CrestEdges.Contains(s.Edge))
            .SelectMany(s=>new[]{s.A,s.B}).ToArray();
        check(new CliffNetwork(moved).Dots.Contains(new(44,45)) && side.Contains(new(44,20)) &&
            side.Any(p=>p.X==44 && p.Y is >40 and <45),
            "moving a shared endpoint away from its side blends the nearby side vertices and leaves its far end fixed");

        void CheckJoin(ElevationEdits answer,CliffNetwork network)
        {
            var knot=new Vector2(44,45);
            var edges=answer.Stencils.Where(s=>s.Line==CliffLine.Single && !answer.CrestEdges.Contains(s.Edge)).ToArray();
            check(network.Dots.Contains(knot) && !network.Dots.Contains(new(44,40)) &&
                edges.Any(s=>s.A!=s.B && (s.A==knot || s.B==knot)) &&
                edges.Where(s=>s.A!=s.B).All(s=>s.AY>=45 && s.BY>=45) &&
                edges.Any(s=>s.A==new Vector2(44,60) || s.B==new Vector2(44,60)) &&
                !edges.SequenceEqual(draft.Stencils.Where(s=>s.Line==CliffLine.Single && !draft.CrestEdges.Contains(s.Edge))),
                "a wider crest redraw carries the joined edge and blends its nearby vertices while preserving the far end");
        }
    }

    static void CliffToolRole(Action<bool,string> check)
    {
        var first=new CliffEdge(12,24,false);
        var next=new CliffEdge(12,25,false);
        var tail=new CliffEdge(12,26,false);
        var wall=new CliffEdge(20,30,true);
        var baseInk=new GuideStencil(wall,CliffLine.Toe,80,113,84,113);
        var draft=new ElevationEdits(Array.Empty<HeightPin>(),new[]{wall}){
            Fronts=new[]{new CliffFront(wall,84,113,true,true)}
        }.JoinCrest(new Dictionary<CliffEdge,float>{{first,16},{next,16},{tail,16}},crest:false)
            .WithStencil(new[]{new GuideStencil(first,CliffLine.Single,48,80,48,84),
                new GuideStencil(next,CliffLine.Single,48,84,48,88),
                new GuideStencil(tail,CliffLine.Single,48,88,48,92),baseInk});

        var drawn=Draw(draft,CliffLine.Crest,80,87);
        check(drawn.CrestEdges.ToHashSet().SetEquals(new[]{first,next}) &&
            drawn.Edges.SequenceEqual(draft.Edges) && drawn.CliffGuideHeights!.SequenceEqual(draft.CliffGuideHeights!) &&
            drawn.Fronts.SequenceEqual(draft.Fronts) &&
            drawn.Stencils.Where(piece=>piece.Line==CliffLine.Toe).SequenceEqual(new[]{baseInk}),
            "a Crest retrace changes the covered Edge sections into crests without creating or retyping a base");

        var edged=Draw(drawn,CliffLine.Single,80,83);
        check(edged.CrestEdges.SequenceEqual(new[]{next}) && edged.Stencils.Contains(baseInk),
            "an Edge retrace retypes its own section and keeps the untouched crest and base");

        var folder=Path.Combine(Path.GetTempPath(),"pbr-cliff-tool-role-"+Guid.NewGuid().ToString("N"));
        try
        {
            var map=TerrainMapKey.From("Maps/TerrainEditorFixture","Farm");
            var store=new ElevationFiles(folder);
            var initial=store.Update(map,"test","Farm",ElevationEdits.Empty,draft);
            store.Update(map,"test","Farm",initial,drawn);
            var read=store.Read(map,"test","Farm");
            check(read.CrestEdges.ToHashSet().SetEquals(new[]{first,next}) &&
                read.Stencils.Where(piece=>piece.Line==CliffLine.Toe).SequenceEqual(new[]{baseInk}),
                "saved crest retypes survive reopening with the separate base unchanged");
        }
        finally {Directory.Delete(folder,true);}

        static ElevationEdits Draw(ElevationEdits state,CliffLine tool,int first,int last)
        {
            var layout=CliffLayout.Fit(state);
            var ink=new TerrainGuideInk(layout,(edge,z)=>(
                new(edge.X*4,edge.Y*4-(z??0)),new(edge.Next.X*4,edge.Next.Y*4-(z??0))),_=>default);
            return CrestSketch.DrawStencil(state,Enumerable.Range(first,last-first+1).Select(y=>new Vector2(48,y)).ToArray(),
                16,ink,layout.Edits.Edges.ToHashSet(),tool);
        }
    }

    static void CliffRetracing(Action<bool,string> check)
    {
        var stencils=new List<GuideStencil>();
        var cuts=new Dictionary<CliffEdge,float>();
        AddCourse(11,45,24,56);
        AddCourse(12,47,32,48);
        AddCourse(14,54,24,56);
        var draft=ElevationEdits.Empty.JoinCrest(cuts).WithStencil(stencils);
        var gesture=Enumerable.Range(30,21).Select(y=>new Vector2(46,y)).ToArray();
        var drawn=Retouch(draft,gesture);
        var after=Ink(drawn);
        var middle=Core(after);
        check(middle.Length==10 && middle.All(path=>path.A.X==46 && path.B.X==46) &&
            drawn.Edges.SequenceEqual(draft.Edges),
            "retracing a vertical course replaces parallel ink owned by different grid edges without adding a cut");
        var unchanged=stencils.Where(piece=>piece.Edge.X==14);
        check(drawn.Stencils.Where(piece=>piece.Edge.X==14).SequenceEqual(unchanged),
            "retracing leaves a separate neighboring cliff outside the stroke untouched");

        var reversed=gesture.Reverse().Skip(1).Select(point=>new Vector2(45,point.Y)).Prepend(gesture[^1]).ToArray();
        var redrawn=Retouch(drawn,reversed);
        var ink=Ink(redrawn);
        var active=ink.Segments.Where(path=>path.A!=path.B && path.Part.Edge.X!=14).ToArray();
        var links=active.SelectMany(path=>new[]{path.A,path.B}).GroupBy(point=>point).ToArray();
        check(Core(ink).Length==10 && Core(ink).All(path=>path.A.X==45 && path.B.X==45) &&
            links.Count(group=>group.Count()==1)==2 && links.All(group=>group.Count()<=2) &&
            redrawn.Edges.SequenceEqual(draft.Edges),
            "reversing a retrace leaves a single joined crest with both outside ends still attached");

        var partedA=new CliffEdge(10,16,true);
        var partedB=new CliffEdge(12,16,true);
        var parted=ElevationEdits.Empty.JoinCrest(new Dictionary<CliffEdge,float>{{partedA,24},{partedB,24}})
            .WithStencil(new[]{new GuideStencil(partedA,CliffLine.Single,40,40,44,40),
                new GuideStencil(partedB,CliffLine.Single,44,40,48,40)});
        var welded=Retouch(parted,Enumerable.Range(41,7).Select(x=>new Vector2(x,40)).ToArray());
        check(welded.Edges.Contains(new CliffEdge(11,16,true)) && CliffLayout.Fit(welded).OpenEnds.Count==2,
            "retracing adjoining ink also welds nearby open ends in the terrain graph");

        var bendA=new CliffEdge(10,16,true);
        var bendB=new CliffEdge(11,16,false);
        var bendC=new CliffEdge(11,17,false);
        var flap=new CliffEdge(12,16,false);
        var corner=ElevationEdits.Empty.JoinCrest(new Dictionary<CliffEdge,float>{
            {bendA,24},{bendB,24},{bendC,24},{flap,24}}).WithStencil(new[]{
                new GuideStencil(bendA,CliffLine.Single,40,40,44,40),
                new GuideStencil(bendB,CliffLine.Single,44,40,44,44),
                new GuideStencil(bendC,CliffLine.Single,44,44,44,48),
                new GuideStencil(flap,CliffLine.Single,45,40,45,44)
            });
        var rounded=Retouch(corner,new Vector2[]{new(41,40),new(42,40),new(43,41),new(44,42),new(44,43),
            new(44,44),new(44,45)});
        var bend=Ink(rounded).Segments.Where(path=>path.A!=path.B).ToArray();
        var ends=bend.SelectMany(path=>new[]{path.A,path.B}).GroupBy(point=>point)
            .Where(group=>group.Count()==1).Select(group=>group.Key).ToHashSet();
        check(ends.SetEquals(new[]{new Vector2(40,40),new Vector2(44,48)}) && bend.All(path=>path.Part.Edge!=flap),
            "tracing around a corner welds its horizontal and vertical neighbors and clears the redundant edge");

        check(CrestSketch.DoublesBack(gesture,new Vector2(47,49)) &&
            !CrestSketch.DoublesBack(gesture,new Vector2(48,50)) &&
            !CrestSketch.DoublesBack(gesture,new Vector2(51,48)),
            "a close backwards pass can replace ink within the same gesture while a corner continues drawing");

        var front=new CliffEdge(10,16,true);
        var line=new ElevationEdits(Array.Empty<HeightPin>(),new[]{front}) {
            Fronts=new[]{new CliffFront(front,40,64,true,true,TargetHeight:24)},
            Stencils=new[]{new GuideStencil(front,CliffLine.Crest,40,40,44,40),
                new GuideStencil(front,CliffLine.Toe,40,64,44,64)}
        };
        var meet=CrestSketch.DrawStencil(line,new Vector2[]{new(42,50),new(42,44),new(42,41)},
            24,Ink(line),line.Edges.ToHashSet(),CliffLine.Single);
        var meeting=Ink(meet);
        var point=new Vector2(42,40);
        var lip=meeting.Segments.Where(path=>meeting.Line(path.Part)==CliffLine.Crest).ToArray();
        check(lip.Length==2 && lip.Count(path=>path.A==point || path.B==point)==2 &&
            meeting.Segments.Any(path=>meeting.Line(path.Part)==CliffLine.Single && (path.A==point || path.B==point)) &&
            meet.Fronts.Single()==line.Fronts.Single(),
            "a side meets the middle of a crest at one junction without altering its two arms or height");

        var pass=new Vector2[]{new(40,62),new(41,62),new(42,62),new(43,62),new(44,62)};
        var base1=CrestSketch.TraceBase(line,pass,0,1,Ink(line),(_,_)=>false,false);
        var base2=CrestSketch.TraceBase(base1,pass.Reverse().ToArray(),0,1,Ink(base1),(_,_)=>false,false);
        var repairedBase=Ink(base2).Segments.Where(path=>path.Part.Line==CliffLine.Toe && path.A!=path.B).ToArray();
        check(base2.Edges.SequenceEqual(line.Edges) && base2.Fronts.Single().ToeGuide==62 &&
            repairedBase.Length==4 && repairedBase.All(path=>path.A.Y==62 && path.B.Y==62) &&
            repairedBase.SelectMany(path=>new[]{path.A,path.B}).GroupBy(p=>p).Count(g=>g.Count()==1)==2,
            "redrawing an entire base and retracing in reverse leaves a single course with no extra column");

        var leg=new List<Vector2>();
        var oneDrag=line;
        foreach(var position in pass.Concat(pass.Reverse().Skip(1).Select(p=>p-Vector2.UnitY)))
            leg.Add(position);
        var completed=CrestSketch.DrawGesture(oneDrag,leg,DrawBaseLeg);
        var reversal=Ink(completed).Segments.Where(path=>path.Part.Line==CliffLine.Toe && path.A!=path.B).ToArray();
        var joints=reversal.SelectMany(path=>new[]{path.A,path.B}).GroupBy(point=>point).ToArray();
        check(joints.Count(group=>group.Count()==1)==2 && joints.All(group=>group.Count()<=2),
            "reversing direction within one base gesture replaces the section without a loose branch");

        static ElevationEdits DrawBaseLeg(ElevationEdits before,IReadOnlyList<Vector2> points)=>
            CrestSketch.TraceBase(before,points,0,1,Ink(before),(_,_)=>false,false);

        var surveyed=line with {NativeGuides=line.Edges};
        var retraced=CrestSketch.DrawStencil(surveyed,
            Enumerable.Range(40,5).Select(x=>new Vector2(x,38)).ToArray(),24,
            Ink(surveyed),surveyed.Edges.ToHashSet(),CliffLine.Crest);
        const int w=96,h=96;
        var frame=new Frame(w,h,new byte[3*w*h],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),
            Tiles:new TileInfo[w*h/256]){ElevationEdits=retraced};
        var scene=new Scene(frame);
        var rise=scene.Terrain!.AuthoredRise(41,48);
        check(retraced.NativeGuides.Length==0 && retraced.Fronts.Single().CrestGuide==38 &&
            rise is >24 && TerrainOverlay.Pick(scene,41,48)?.Z>0,
            "redrawing a surveyed crest updates its height field and gray view with the original base still in place");

        TerrainGuideSegment[] Core(TerrainGuideInk guide)=>guide.Segments.Where(path=>path.A!=path.B &&
            path.Part.Edge.X!=14 && Math.Min(path.A.Y,path.B.Y)>=35 && Math.Max(path.A.Y,path.B.Y)<=45).ToArray();
        static TerrainGuideInk Ink(ElevationEdits state)=>new(CliffLayout.Fit(state),(edge,z)=>
            (new(edge.X*4,edge.Y*4-(z??0)),new(edge.Next.X*4,edge.Next.Y*4-(z??0))),_=>default);
        static ElevationEdits Retouch(ElevationEdits state,Vector2[] path)=>CrestSketch.DrawStencil(state,path,24,
            Ink(state),CliffLayout.Fit(state).Edits.Edges.ToHashSet(),CliffLine.Crest);

        void AddCourse(int column,int x,int from,int to)
        {
            for(int y=from;y<to;y+=4)
            {
                var edge=new CliffEdge(column,(y+24)/4,false);
                cuts.Add(edge,24);
                stencils.Add(new(edge,CliffLine.Single,x,y,x,y+4));
            }
        }
    }

    static void PixelStencil(Action<bool,string> check)
    {
        var left=new CliffEdge(10,16,true);
        var right=new CliffEdge(14,16,true);
        var before=new ElevationEdits(Array.Empty<HeightPin>(),new[]{left,right}) {
            Fronts=new[]{new CliffFront(left,40,64,true,true,TargetHeight:24),
                new CliffFront(right,40,64,true,true,TargetHeight:24)}
        };
        var first=CliffLayout.Fit(before);
        var firstInk=new TerrainGuideInk(first,Project,_=>default);
        var path=Enumerable.Range(40,21).Select(x=>new Vector2(x,41)).ToArray();
        var joined=CrestSketch.DrawStencil(before,path,24,firstInk,first.Edits.Edges.ToHashSet(),CliffLine.Crest);
        var joinedLayout=CliffLayout.Fit(joined);
        var ink=new TerrainGuideInk(joinedLayout,Project,_=>default);
        var retraced=CrestSketch.DrawStencil(joined,path,24,ink,joinedLayout.Edits.Edges.ToHashSet(),CliffLine.Crest);
        var exact=ink.Segments.Where(piece=>piece.Exact).ToArray();
        check(joinedLayout.OpenEnds.Count==2 && joined.Edges.Length==5 &&
            retraced.Edges.SequenceEqual(joined.Edges) &&
            exact.All(piece=>piece.A.Y==41 && piece.B.Y==41) &&
            exact.Any(piece=>piece.Part.Edge==left) && exact.Any(piece=>piece.Part.Edge==right),
            "pixel retracing welds both crest ends and overwrites the existing ink without adding duplicate cuts");

        var emptyInk=new TerrainGuideInk(CliffLayout.Fit(ElevationEdits.Empty),Project,_=>default);
        var edge=CrestSketch.DrawStencil(ElevationEdits.Empty,new Vector2[]{new(18,20),new(18,21),new(18,22)},
            0,emptyInk,new HashSet<CliffEdge>(),CliffLine.Crest);
        var pieces=edge.Stencils.Where(piece=>piece.A!=piece.B).ToArray();
        var moved=edge.WithStencil(pieces.Select(piece=>piece.Move(1,-1)));
        check(edge.CrestEdges.Length>0 && edge.SingleEdges.Length>0 && pieces.Length==2 &&
            moved.Stencils.Where(piece=>piece.A!=piece.B).All(piece=>piece.AX==19 && piece.BX==19) &&
            moved.Edges.SequenceEqual(edge.Edges),
            "the same cliff tool records a vertical line and preserves its editable source pixels");

        var diagonal=Enumerable.Range(0,17).Select(i=>new Vector2(64+i,30+i)).ToArray();
        var slope=CrestSketch.DrawStencil(ElevationEdits.Empty,diagonal,24,emptyInk,new HashSet<CliffEdge>(),
            CliffLine.Crest);
        var slopeLayout=CliffLayout.Fit(slope);
        var slopeInk=new TerrainGuideInk(slopeLayout,Project,_=>default);
        var visible=slopeInk.Segments.Where(piece=>piece.A!=piece.B).ToArray();
        check(diagonal.Zip(diagonal.Skip(1)).All(pair=>visible.Any(piece=>piece.A==pair.First && piece.B==pair.Second)) &&
            slopeLayout.OpenEnds.Count==2,
            "a diagonal stroke stays continuous in both the visible outline and the terrain graph");

        var partial=CrestSketch.DrawStencil(before,new Vector2[]{new(41,41),new(42,41),new(43,41)},24,
            firstInk,first.Edits.Edges.ToHashSet(),CliffLine.Crest);
        var retouch=partial.Stencils.Where(piece=>piece.Edge==left).ToArray();
        check(retouch.Any(piece=>piece.A==new Vector2(40,40) && piece.B==new Vector2(41,41)) &&
            retouch.Any(piece=>piece.A==new Vector2(43,41) && piece.B==new Vector2(44,40)),
            "retouching the center of a cliff guide leaves both neighboring ends attached");

        var next=new CliffEdge(11,16,true);
        var shortGap=ElevationEdits.Empty.JoinCrest(new Dictionary<CliffEdge,float>{{left,24},{next,24}})
            .WithStencil(new[]{new GuideStencil(left,CliffLine.Single,40,40,41,40),
                new GuideStencil(next,CliffLine.Single,43,40,45,40)});
        var gapLayout=CliffLayout.Fit(shortGap);
        var gapInk=new TerrainGuideInk(gapLayout,Project,_=>default);
        var bridge=Enumerable.Range(40,6).Select(x=>new Vector2(x,40)).ToArray();
        var filled=CrestSketch.DrawStencil(shortGap,bridge,24,gapInk,gapLayout.Edits.Edges.ToHashSet(),CliffLine.Crest);
        check(filled.Edges.SequenceEqual(shortGap.Edges) &&
            bridge.Zip(bridge.Skip(1)).All(pair=>filled.Stencils.Any(piece=>piece.A==pair.First && piece.B==pair.Second)),
            "a visible gap at a shared terrain vertex fills without adding a duplicate terrain edge");

        var corner=new CliffEdge(11,16,false);
        var connected=before.JoinCrest(new Dictionary<CliffEdge,float>{{corner,24}});
        var connectedLayout=CliffLayout.Fit(connected);
        var cornerInk=new TerrainGuideInk(connectedLayout,Project,_=>default);
        var editable=connected.Edges.ToHashSet();
        var selected=cornerInk.PickPoint(new(44,40),2,editable);
        var joint=new Vector2(45,38);
        var refit=cornerInk.RefitPoint(selected!.Value,joint,editable)!.Value;
        var nudged=connected.WithStencil(refit.Pieces);
        var afterInk=new TerrainGuideInk(CliffLayout.Fit(nudged),Project,_=>default);
        check(refit.Pieces.Count(path=>path.A==refit.Point.Point || path.B==refit.Point.Point)==2 &&
            afterInk.Segments.Where(path=>path.Part.Line==CliffLine.Toe)
                .SequenceEqual(cornerInk.Segments.Where(path=>path.Part.Line==CliffLine.Toe)) &&
            nudged.Edges.SequenceEqual(connected.Edges),
            "refitting a shared corner keeps its two continuous spans and the separate base in place");

        var inserted=cornerInk.PickPoint(new(41,40),2,editable);
        var split=cornerInk.RefitPoint(inserted!.Value,inserted.Value.Point,editable)!.Value;
        check(inserted.Value.InsertOn.HasValue && split.Pieces.Length==3 &&
            split.Pieces.Any(piece=>piece.A==new Vector2(40,40) && piece.B==inserted.Value.Point) &&
            split.Pieces.Any(piece=>piece.A==inserted.Value.Point && piece.B==new Vector2(42,40)),
            "an interior grab can subdivide the guide in place before the next live refit");
        var splitInk=new TerrainGuideInk(CliffLayout.Fit(connected.WithStencil(split.Pieces)),Project,_=>default);
        var shiftedAgain=splitInk.RefitPoint(split.Point,split.Point.Point+Vector2.UnitY,editable);
        check(shiftedAgain.HasValue && shiftedAgain.Value.Pieces.Count(piece=>piece.A==shiftedAgain.Value.Point.Point ||
            piece.B==shiftedAgain.Value.Point.Point)==2,
            "the selected handle remains attached to the current fitted contour for a second edit");

        var crestPart=new TerrainGuidePart(left,CliffLine.Crest);
        var remotePiece=GuideStencil.At(crestPart,new Vector2(40,116),new Vector2(44,116));
        var extended=connected.WithStencil(new[]{
            GuideStencil.At(crestPart,new Vector2(40,40),new Vector2(44,40)),remotePiece});
        var extendedInk=new TerrainGuideInk(CliffLayout.Fit(extended),Project,_=>default);
        var center=extendedInk.PickPoint(new(42,40),2,editable)!.Value;
        var subdivision=extendedInk.RefitPoint(center,center.Point,editable)!.Value;
        var localDrag=extendedInk.RefitPoint(center,new(42,38),editable)!.Value;
        check(center.InsertOn.HasValue && subdivision.Pieces.Contains(remotePiece) &&
            localDrag.Pieces.Contains(remotePiece) &&
            localDrag.Pieces.Count(piece=>piece.A==localDrag.Point.Point || piece.B==localDrag.Point.Point)==2,
            "local contour nudge and subdivision retain distant exact ink from the same guide");

        var overlapping=connected.WithStencil(new[]{GuideStencil.At(new(right,CliffLine.Crest),
            new Vector2(44,40),new Vector2(58,40))});
        var overlappingInk=new TerrainGuideInk(CliffLayout.Fit(overlapping),Project,_=>default);
        check(overlappingInk.RefitPoint(selected.Value,joint,editable)!.Value.Pieces.All(piece=>piece.Edge!=right),
            "another cliff at the same screen point stays fixed unless it shares the terrain joint");

        var removed=joined.EraseInk(new HashSet<TerrainGuidePart>{new(left,CliffLine.Crest)},new HashSet<(int,int)>());
        check(removed.Fronts.Any(front=>front.Edge==left && !front.CrestDrawn && front.ToeDrawn) &&
            !removed.Stencils.Any(piece=>piece.Part==new TerrainGuidePart(left,CliffLine.Crest)) &&
            !CliffLayout.Fit(removed).Geometry.Edges.Contains(left),
            "erasing a crest clears its ink and keeps the surviving base out of the terrain cuts");

        static (Vector2 A,Vector2 B) Project(CliffEdge e,float? z)=>
            (new(e.X*4,e.Y*4-(z??0)),new(e.Next.X*4,e.Next.Y*4-(z??0)));
    }
}
