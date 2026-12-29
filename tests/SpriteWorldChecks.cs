using System.Numerics;
using StardewPBR;

internal static class SpriteWorldChecks
{
    const string Rock="outdoorsTileSheet",Wood="outdoorsTileSheet2";

    static Frame Slice(TerrainSpriteMap map,int tx,int ty,int width,int height)
    {
        int w=width*16,h=height*16;
        return new Frame(w,h,new byte[w*h*3],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:new TileInfo[width*height],Area:new(tx*16,ty*16,w,h))
            {TerrainSprites=map,Reconstruction=Reconstruction.Game};
    }

    internal static void Run(Action<bool,string> check)
    {
        TerrainSpriteMap Make(uint ink)
        {
            var b=new TerrainSpriteMap.Builder(12,16,true);
            for(int x=0;x<12;x++)
            {
                for(int y=0;y<16;y++)b.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
                foreach(int y in new[]{3,10})
                {
                    if(y==10 && x is 4 or 5)continue;
                    for(int i=0;i<4;i++)
                        b.Add(x,y+i,new(Rock,i==0?"Front":"Buildings",467+25*i,TerrainRole.Ground),sample:(_,_)=>ink);
                }
            }
            for(int x=4;x<=5;x++)
            {
                b.Add(x,9,new(Wood,"Back",736+x-4,TerrainRole.Ground),1);
                for(int j=10;j<13;j++)b.Add(x,j,new(Rock,"Back",338,TerrainRole.Ground));
                b.Add(x,13,new(Wood,"Back",752+x-4,TerrainRole.Ground),1);
            }
            return b.Finish();
        }
        int rise=SpriteTile.Rise;
        var map=Make(0xffaa6677);
        var world=map.Landscape!;
        check(world.RegionCount==3 && world.At(0,0).Z==rise*2 && world.At(7,8).Z==rise && world.At(4,15).Z==0,
            "town assembly counts courses from layered sprite connections");
        var asset=world.At(0,3).Asset!;
        check(asset==world.At(8,10).Asset && asset!=SpriteTile.Get(new(Wood,467)) &&
            asset.Model==Make(0xff998877).Landscape!.At(6,10).Asset!.Model,
            "town cliff buffers survive season, layer, level and position changes with distinct atlas identities");
        var frame=Slice(map,0,0,12,16);
        var edited=frame with {ElevationEdits=new(new[]{new HeightPin(1,2,231)},new[]{new CliffEdge(3,3,true)})};
        var terrain=new Terrain(frame,frame.Tiles!);
        var alternate=new Terrain(edited,edited.Tiles!);
        check(ReferenceEquals(terrain,terrain.WithEdits(edited)) && !alternate.HasElevationEdits &&
            Enumerable.Range(0,frame.Owner.Length).All(i=>terrain.Height(i)==alternate.Height(i)),
            "saved strokes and height pins are annotations on sprite terrain");
        bool continuous=true,flat=true;
        for(int x=0;x<frame.Width;x++)
        for(int y=0;y<frame.Height;y++)
        {
            int i=y*frame.Width+x;
            if(y<48 || y>=224)flat&=terrain.Height(i)==(y<48?2*rise:0);
            if(y>0)continuous&=Math.Abs(terrain.Height(i)-terrain.Height(i-frame.Width))<=1.001f;
        }
        check(continuous && flat,"town every projected column joins both flat landings and both wall rails without gaps");
        var stair=world.Flights[0];
        float vertical=stair.Rise*Reconstruction.Game.ZScale;
        check(Math.Abs(stair.Bottom-stair.Top-stair.Rise-vertical)<.0001f &&
            stair.Profile(stair.Bottom)==0 && stair.Profile(stair.Top-32)==rise &&
            terrain.IsRamp(stair.Top*frame.Width+68),
            "town timber flight has physical 45 degree pitch, flat lower landing and eased upper approach");
        var window=Slice(map,2,4,7,10);
        var crop=new Terrain(window,window.Tiles!);
        check(Enumerable.Range(0,window.Owner.Length).All(i=>crop.Height(i)==terrain.Height(
            (i/window.Width+64)*frame.Width+i%window.Width+32)),"town moving a crop across both flights preserves every height");
        var scene=new Scene(frame);
        var assets=scene.World.Landscape.Value;
        check(assets.Count(m=>ReferenceEquals(m.Model,asset.Model))==22,
            "town renderer instances the same GPU rock instead of rebaking each column");
        check(terrain.Instances.Count(p=>p.Asset.Kind==ReliefKind.Flight)==8 &&
            assets.Where(m=>ReferenceEquals(m.Model,SpriteTile.Get(new(Rock,338)).Model)).Count()==6,
            "repeated timber tread frames use a shared inclined asset");
        check(terrain.Instances.Any(p=>p.Asset.Kind==ReliefKind.Floor) &&
            assets.Any(m=>ReferenceEquals(m.Model,SpriteTile.Get(new(Rock,175)).Model)),
            "dry Back tiles retain a reusable floor mesh");
        Projection(scene,check);
        RigidTerraces(check);
        Returns(check);
        WholeLibrary(check);
        TrailBend(check);
        RockJoins(check);
    }

    static void RigidTerraces(Action<bool,string> check)
    {
        // A path goes around the end of the upper wall. One side of
        // the lower flight borders that path, the other the middle field.
        // Mirror the entire layout to exercise both orientations.
        foreach(bool mirror in new[]{false,true})
        {
            const int w=20,h=31;
            int X(int x)=>mirror?w-1-x:x;
            int rise=SpriteTile.Rise;
            var b=new TerrainSpriteMap.Builder(w,h,true);
            for(int x=0;x<w;x++)
            {
                for(int y=0;y<h;y++)b.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
                void Course(int y)
                {
                    for(int row=0;row<4;row++)
                        b.Add(X(x),y+row,new(Rock,"Buildings",467+25*row,TerrainRole.Ground));
                }
                if(x>=5)Course(3);
                if(x<4 || x>=8)Course(24);
            }
            for(int y=3;y<=27;y++)
            {
                b.Add(X(4),y,new(Rock,"Buildings",mirror?391:394,TerrainRole.Ground));
                if(y>=23)b.Add(X(7),y,new(Rock,"Buildings",mirror?394:391,TerrainRole.Ground));
            }
            for(int j=0;j<2;j++)
            {
                int x=Math.Min(X(5),X(6))+j;
                b.Add(x,23,new(Wood,"Back",736+j,TerrainRole.Ground),1);
                for(int k=24;k<=26;k++)b.Add(x,k,new(Rock,"Back",338,TerrainRole.Ground));
                b.Add(x,27,new(Wood,"Back",752+j,TerrainRole.Ground),1);
            }
            var map=b.Finish();
            var land=map.Landscape!;
            string side=mirror?"east":"west";
            check(land.Flights.Length==1 && land.RegionCount==3 && land.UnmetGrades==0 &&
                Enumerable.Range(0,4).All(r=>{
                    var a=land.At(X(3),24+r);
                    var b=land.At(X(8),24+r);
                    var c=land.At(X(8),3+r);
                    return a.Z==0 && b.Z==0 && c.Z==rise && a.Asset==b.Asset && b.Asset==c.Asset &&
                        a.Transition==null && b.Transition==null && c.Transition==null;
                }),$"{side} return leaves three matching courses rigid on two levels");
            check(Enumerable.Range(23,5).All(y=>new[]{4,7}.All(x=>{
                var p=land.At(X(x),y);
                return land.StairSide(X(x),y) && p.Z==0 && p.Asset!=null && p.Transition==null;
            })),$"{side} return fixes the entire left and right stair borders to the same datum");
            var frame=Slice(map,0,0,w,h);
            var scene=new Scene(frame);
            var terrain=scene.Terrain!;
            float H(int x,int v)=>terrain.Height(v*frame.Width+16*X(x)+8);
            bool smooth=true;
            for(int v=3*16;v<23*16;v++)
            {
                float z=H(3,v);
                smooth&=z<=H(3,v-1) && H(3,v-1)-z<1 && H(0,v)==z && H(4,v)==z;
                if(v>=7*16)smooth&=H(12,v)==rise;
            }
            check(smooth && H(3,2*16)==2*rise && H(3,22*16)==rise && H(3,12*16)>rise && H(3,12*16)<2*rise,
                $"{side} side edge changes height with its adjoining ground while the middle field stays flat");
            var part=land.At(X(4),12).Transition;
            check(part!=null && terrain.Instances.Any(i=>i.Part==part) &&
                scene.World.Landscape.Value.Any(i=>i.Model==part.Model) &&
                land.At(X(0),12).Transition==land.At(X(3),12).Transition,
                $"{side} flexed edge shares its model with the GPU and equal ground strips reuse their mesh");
            Projection(scene,check);
        }
    }

    static void Returns(Action<bool,string> check)
    {
        var b=new TerrainSpriteMap.Builder(8,9,true);
        for(int y=0;y<9;y++)
        for(int x=0;x<8;x++)
        {
            b.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
            if(y==3)b.Add(x,y,new(Rock,"Front",413,TerrainRole.Ground));
        }
        var map=b.Finish();
        var frame=Slice(map,0,0,8,9);
        var scene=new Scene(frame);
        var land=scene.Terrain!;
        int edge=54*frame.Width+12;
        check(land.Height(edge-frame.Width)==0 && land.Height(edge)==SpriteTile.Rise &&
            Survey.Prepare(scene).Ground.Any(p=>p.Unpainted && p.N==-Vector3.UnitY &&
                p.A.Y==p.C.Y && p.C.Z-p.A.Z==SpriteTile.Rise),
            "town rear crest drops sharply with a plumb backing and a closed foot");
        Projection(scene,check);
        var repeat=new TerrainSpriteMap.Builder(10,10,true);
        for(int x=0;x<10;x++)
        {
            for(int y=0;y<4;y++)repeat.Add(x,3+y,new(Rock,"Buildings",467+25*y,TerrainRole.Ground));
            repeat.Add(x,7,new(Rock,"Buildings",542,TerrainRole.Base));
        }
        check(repeat.Finish().Landscape!.At(0,0).Z==SpriteTile.Rise,
            "an extra toe cannot create a second level");
        var single=new TerrainSpriteMap.Builder(5,5,true);
        single.Add(2,2,new(Rock,"Front",542,TerrainRole.Base));
        var isolated=single.Finish().Landscape!;
        check(isolated.At(2,2)==default && isolated.At(2,0).Z==0 && isolated.RegionCount==1,
            "a lone decorative foot does not lift an entire column");
        var wet=Slice(map,0,0,2,2);
        var classes=new[]{new Sprite(Kind.Ground,0,0,32,32),new Sprite(Kind.Water,0,0,32,32)};
        wet=wet with {Sprites=classes,Tiles=Enumerable.Repeat(new TileInfo(Water:true),4).ToArray(),
            ShoreReference=Enumerable.Range(0,1024).Select(i=>i%32<12?WaterSurface.Bed.Land:WaterSurface.Bed.Lake).ToArray()};
        var dry=new Terrain(wet,wet.Tiles!);
        var rippled=new Terrain(wet with {Owner=Enumerable.Repeat(1,1024).ToArray(),TerrainReview=true},wet.Tiles!);
        check(dry.WaterPixels.Count==640 && dry.WaterPixels.SequenceEqual(rippled.WaterPixels) &&
            Enumerable.Range(0,1024).All(i=>dry.Height(i)==rippled.Height(i)),
            "town keeps the same exposed bed under temporary waves in play and review");
    }

    static void TrailBend(Action<bool,string> check)
    {
        var b=new TerrainSpriteMap.Builder(4,10,true,true);
        // The marked Forest bend and the Town turn share a rock but
        // have different art directly above and below it.
        int[][] columns={new[]{440,324,514,539},new[]{299,324,349,922}};
        for(int x=0;x<4;x++)
        {
            for(int y=0;y<10;y++)b.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
            for(int y=0;y<4;y++)b.Add(x,2+y,new(Rock,"Buildings",columns[x%2][y],TerrainRole.Wall));
        }
        var map=b.Finish();
        var frame=Slice(map,0,0,4,10);
        var scene=new Scene(frame);
        var asset=SpriteTile.Get(new(Rock,324));
        var pieces=scene.World.Landscape.Value.Where(m=>ReferenceEquals(m.Model,asset.Model)).ToArray();
        check(pieces.Length==4 && pieces.Select(p=>p.Offset.X).Distinct().Count()==4 &&
            pieces.All(p=>p.Offset.Y==48+p.Offset.Z) && asset.Panels.Length>2,
            "Forest and Town turns instance one sculpted 324 mesh with translation alone");
        bool same=true,core=true;
        foreach(var p in pieces)
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
        {
            int x=(int)p.Offset.X+u,y=48+v;
            var placed=map.Landscape!.At(x/16,3);
            var sample=scene.Terrain!.Height(y*frame.Width+x);
            same&=sample==p.Offset.Z+placed.Cell(u,v).Center;
            if(u>=SpriteTile.Inset && u<16-SpriteTile.Inset)
                core&=sample==p.Offset.Z+asset.Cell(u,v).Center;
        }
        check(same && core,"rock 324 keeps the same middle under either cap and samples each end from its installed connector");
        Projection(scene,check);

        bool shelf=true;
        for(int j=0;j<4;j++)
        {
            var left=SpriteTile.Get(new(Rock,294+25*j));
            var right=SpriteTile.Get(new(Rock,291+25*j));
            var east=SpriteTile.Get(new(Rock,469+25*j));
            var west=SpriteTile.Get(new(Rock,(j==0?445:466+25*j)));
            for(int v=0;v<16;v++)
            {
                for(int u=0;u<14;u++)
                    shelf&=left.Cell(u,v).Center==SpriteTile.Rise && right.Cell(u+2,v).Center==SpriteTile.Rise;
                shelf&=left.Cell(15,v).B==east.Cell(0,v).A && left.Cell(15,v).C==east.Cell(0,v).D &&
                    right.Cell(0,v).A==west.Cell(15,v).B && right.Cell(0,v).D==west.Cell(15,v).C;
            }
        }
        check(shelf,"both turf returns keep fourteen flat texels and meet the exposed rock exactly");

        // The toe at the end of a return can touch the next cap
        // directly. This must not add a storey to the grass beside it.
        var turns=new TerrainSpriteMap.Builder(6,13,true);
        for(int x=0;x<6;x++)
        for(int j=0;j<4;j++)
        {
            if(x<=2)turns.Add(x,2+j,new(Rock,"Buildings",x==2?291+25*j:467+25*j,TerrainRole.Wall));
            if(x>=2)turns.Add(x,7+j,new(Rock,"Buildings",467+25*j,TerrainRole.Wall));
        }
        turns.Add(2,6,new(Rock,"Buildings",441,TerrainRole.Crest));
        var join=turns.Finish().Landscape!;
        check(Enumerable.Range(2,4).All(y=>join.At(2,y).Z+SpriteTile.Rise==join.At(3,y).Z),
            "a second cap under a return cannot raise a strip of turf above its neighboring field");

        var river=new TerrainSpriteMap.Builder(4,12,true,true);
        for(int x=0;x<4;x++)
        for(int j=0;j<4;j++)river.Add(x,6+j,new(Rock,"Buildings",467+25*j,TerrainRole.Wall));
        var wet=Slice(river.Finish(),0,10,4,2);
        wet=wet with {Sprites=new[]{new Sprite(Kind.Water,0,0,64,32)},
            Tiles=Enumerable.Repeat(new TileInfo(Water:true),8).ToArray(),
            ShoreReference=Enumerable.Repeat(WaterSurface.Bed.Lake,2048).ToArray()};
        var water=new Terrain(wet,wet.Tiles!);
        check(water.WaterPixels.Count==2048 && water.WaterPixels.All(i=>
            water.Height(i)==Terrain.DefaultWater-SpriteTile.Rise && water.WaterLevel(i%64,i/64)==water.Height(i)),
            "the lower Forest basin keeps the entire water plane at its local depth");
    }

    static void RockJoins(Action<bool,string> check)
    {
        // The exact neighbouring frames of the two native occurrences.
        TerrainSpriteMap Build(bool forest,Func<int,int,uint>? foliage=null,bool animated=false,string layer="Front")
        {
            var b=new TerrainSpriteMap.Builder(3,9,true);
            int[][] layout=forest?
                new[]{new[]{445,491,516,541},new[]{440,324,514,539},new[]{0,464,489,514,541}}:
                new[]{new[]{493,518,543},new[]{299,324,349,922},new[]{0,446,492,517,541}};
            for(int x=0;x<3;x++)
            for(int y=0;y<9;y++)
            {
                b.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
                if(y>=2 && y-2<layout[x].Length && layout[x][y-2]!=0)
                    b.Add(x,y,new(Rock,"Buildings",layout[x][y-2],TerrainRole.Wall));
                if(x==0 && y==3 && foliage!=null)
                    b.Add(x,y,new("town",layer,880,TerrainRole.Ground),sheet:1,animated:animated,sample:foliage);
            }
            return b.Finish();
        }
        var town=Build(false);
        var forest=Build(true);
        var t=town.Landscape!.At(1,3);
        var f=forest.Landscape!.At(1,3);
        check(t.Asset==f.Asset && t.Asset!.Key==new SpriteKey(Rock,324) && t.West!=null && f.West==null &&
            t.East!=null && t.East==f.East && t.West==Build(false).Landscape!.At(1,3).West,
            "different neighbours share the same 324 body and equal sockets reuse a single connector");
        foreach(var map in new[]{town,forest})
        {
            var land=map.Landscape!;
            var center=land.At(1,3);
            bool fit=true;
            foreach(int level in new[]{-2,0,2})
            {
                var rock=center with {Level=level};
                fit&=SpriteLandscape.HorizontalGap(land.At(0,3) with {Level=level},rock)==0 &&
                    SpriteLandscape.HorizontalGap(rock,land.At(2,3) with {Level=level})==0;
            }
            fit&=Enumerable.Range(0,16).All(u=>
                land.At(1,2).Cell(u,15).Bottom==center.Cell(u,0).Top &&
                land.At(1,4).Cell(u,0).Top==center.Cell(u,15).Bottom);
            check(fit,$"{(map==town?"Town":"Forest")} 324 plugs into both neighbours at three levels without opening the head or foot");
            var frame=Slice(map,0,0,3,9);
            var scene=new Scene(frame);
            var models=scene.World.Landscape.Value;
            check(models.Any(p=>p.Model==center.Asset!.Model) && models.Any(p=>p.Model==center.East!.Model) &&
                models.Any(p=>p.Model==(center.West??center.Asset!.West)!.Model),
                $"{(map==town?"Town":"Forest")} shadow casters include the body and both plugs");
            Projection(scene,check);
        }
        var tree=Build(false,(_,_)=>0xffffffff);
        var covered=tree.Landscape!;
        var underneath=covered.At(1,3);
        check(underneath.Asset==t.Asset && underneath.West==null && underneath.East==t.East &&
            covered.HiddenSteps>0 && !covered.Conflicts.ToArray().Any(c=>c.X==0 && c.Y==3 && !c.South) &&
            SpriteLandscape.HorizontalGap(covered.At(0,3),underneath)==15.5f,
            "Town Front 880 can cover a mismatched 518 without distorting the west side of 324 or excusing its east side");
        check(Enumerable.Range(0,27).All(i=>covered.At(i%3,i/3).Z==town.Landscape!.At(i%3,i/3).Z) &&
            new Scene(Slice(tree,0,0,3,9)).World.Landscape.Value.Any(p=>p.Model==t.Asset!.West!.Model),
            "covered joints retain original caster triangles and cannot change a field level");
        check(Build(false,(x,y)=>x==15 && y==7?0u:0xffffffff).Landscape!.At(1,3).West==t.West &&
            Build(false,(_,_)=>0xfeffffff).Landscape!.At(1,3).West==t.West &&
            Build(false,(_,_)=>0xffffffff,true).Landscape!.At(1,3).West==t.West &&
            Build(false,(_,_)=>0xffffffff,layer:"Buildings2").Landscape!.At(1,3).West==t.West,
            "a one-pixel opening, translucent paint, animated trees and non-foreground art keep the exposed constraint");
        var bad=new TerrainSpriteMap.Builder(2,3,true);
        bad.Add(0,1,new(Rock,"Buildings",324,TerrainRole.Wall));
        bad.Add(1,1,new(Rock,"Buildings",542,TerrainRole.Base));
        var broken=bad.Finish().Landscape!;
        check(broken.Conflicts.ToArray().Any(c=>c.X==0 && c.Y==1 && !c.South && c.Gap>16) &&
            broken.At(0,1).East==null,"a mismatched rock and foot are flagged before the camera fills the cut");
        bad.Add(1,1,new("town","AlwaysFront",1,TerrainRole.Ground),1,sample:(x,y)=>y==14?0u:0xffffffff);
        var exposed=bad.Finish().Landscape!;
        var one=exposed.Conflicts.ToArray().Single(c=>c.X==0 && c.Y==1 && !c.South);
        var p=exposed.At(0,1);
        var q=exposed.At(1,1);
        check(one.Covered==0xbfff && one.Gap==Math.Max(Math.Abs(p.Cell(15,14).B+p.Z-q.Cell(0,14).A-q.Z),
            Math.Abs(p.Cell(15,14).C+p.Z-q.Cell(0,14).D-q.Z)),
            "both ends of the only exposed pixel determine the reported gap");
        bad.Add(0,1,new("town","Front",2,TerrainRole.Ground),1,sample:(_,y)=>y==14?0xffffffff:0u);
        check(bad.Finish().Landscape!.Conflicts.Length==0,"two static foreground layers can cover complementary parts of a joint");
        var shoulder=new TerrainSpriteMap.Builder(2,1,true);
        shoulder.Add(0,0,new(Rock,"Buildings",371,TerrainRole.Base));
        shoulder.Add(1,0,new(Rock,"Buildings",349,TerrainRole.Wall));
        var bare=shoulder.Finish().Landscape!;
        shoulder.Add(0,0,new("town","Front",10,TerrainRole.Ground),1,sample:(_,y)=>y<8?0xffffffff:0u);
        var partlyHidden=shoulder.Finish().Landscape!;
        check(bare.Conflicts.Length==1 && bare.Conflicts[0].Gap>16 &&
            partlyHidden.At(0,0).East!=null && partlyHidden.Conflicts.Length==0,
            "a hidden offset larger than one course cannot veto the fit along the exposed half");
        var stack=new TerrainSpriteMap.Builder(1,2,true);
        stack.Add(0,0,new(Rock,"Front",542,TerrainRole.Wall),sample:(_,_)=>0xffffffff);
        stack.Add(0,1,new(Rock,"Buildings",324,TerrainRole.Wall));
        check(stack.Finish().Landscape!.Conflicts.ToArray().Any(c=>c.South),"a structural Front tile cannot hide its own mismatched foot");
        stack.Add(0,1,new("town","Front",1,TerrainRole.Ground),1,sample:(_,y)=>y==0?0xffffffff:0u);
        check(stack.Finish().Landscape!.HiddenSteps==1,"a fully painted north edge exempts only its horizontal border");
    }

    static void WholeLibrary(Action<bool,string> check)
    {
        var paints=new[]{"spring","summer","fall","winter"};
        check(paints.Select(s=>SpriteTile.Get(new(ShoreCatalog.Family("Maps/"+s+"_outdoorsTileSheet"),467)).Model)
            .Distinct().Count()==1,"Town all seasonal sheet names resolve to one structural mesh");
        int assets=0;
        bool indexed=true,monotone=true;
        foreach(var (family,limit) in new[]{(Rock,1636),(Wood,791)})
        for(int id=0;id<limit;id++)
        {
            var model=SpriteTile.Get(new(family,id));
            if(!model.Barrier)continue;
            assets++;
            var coverage=new int[256];
            foreach(var part in new[]{model.West,model.Body,model.East})
            {
                if(part==null)continue;
                var mesh=part.Model;
                int index=0;
                foreach(var p in part.Panels)
                {
                    foreach(var v in new[]{p.A,p.B,p.C,p.A,p.C,p.D})
                        indexed&=v==mesh.Vertices[mesh.Indices[index++]];
                    for(int y=(int)MathF.Round(p.A.Y-p.A.Z);y<(int)MathF.Round(p.C.Y-p.C.Z);y++)
                    for(int x=(int)p.A.X;x<(int)p.C.X;x++)
                        coverage[y*16+x]++;
                    monotone&=p.D.Y>=p.A.Y-.0001f && p.C.Y>=p.B.Y-.0001f;
                }
                indexed&=index==mesh.Indices.Length;
            }
            indexed&=coverage.All(n=>n==1);
        }
        check(assets>80 && indexed,"every Town rock panel projects onto its complete sprite exactly once and matches the GPU indices");
        check(monotone,"no Town sprite triangle folds back along the ground plane");
        bool joined=true;
        foreach(var stack in new[]{new[]{467,492,517,542},new[]{342,367,392,417,442},
            new[]{368,393,418,443},new[]{440,465,490,515,540},new[]{464,489,514,539},
            new[]{440,324,514,539},new[]{299,324,349,922}})
        for(int x=0;x<16;x++)
        {
            float last=SpriteTile.Rise;
            foreach(int id in stack)
            for(int y=0;y<16;y++)
            {
                var cell=SpriteTile.Get(new(Rock,id)).Cell(x,y);
                joined&=MathF.Abs(cell.Top-last)<.0001f;
                last=cell.Bottom;
            }
            joined&=last==0;
        }
        check(joined,"straight and diagonal Town rocks share sockets from level crest to level base");
    }

    static int ProjectionErrors(Scene scene)
    {
        int w=scene.Frame.Width,h=scene.Frame.Height;
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(w/2,h/2,0));
        var survey=new Survey(w,h,new(0,scene.Frame.Reconstruction.Pitch),false,new uint[w*h],null,lens,Survey.Prepare(scene),calibration:scene.Frame.Reconstruction);
        survey.Draw(scene);
        int misses=0;
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
            if(survey.SurfaceAt(x,y) is not { } hit || Vector3.Distance(hit,scene.Pick(x,y).Point)>.002f)misses++;
        return misses;
    }

    static void Projection(Scene scene,Action<bool,string> check)
    {
        int misses=ProjectionErrors(scene);
        check(misses==0,$"sprite art projection agrees with picks ({misses} mismatches in {scene.W*scene.H})");
    }

    // Developer-only replay. Input is a local xTile dump with layer, tile
    // column, row, sheet, frame, sheet width and animation flag per line.
    internal static void SurveyMap(string path,Action<bool,string> check,bool forest)
    {
        string name=forest?"Forest":"Town";
        var b=new TerrainSpriteMap.Builder(forest?120:130,forest?120:110,true,forest);
        int count=0;
        foreach(string line in File.ReadLines(Path.Combine(path,"tiles.txt")))
        {
            var f=line.Split(' ');
            if(f[0]=="Paths")continue;
            int x=int.Parse(f[1]),y=int.Parse(f[2]),id=int.Parse(f[4]);
            string family=ShoreCatalog.Family(f[3]);
            b.Add(x,y,new(family,f[0],id,TerrainSprite.Classify(name,family,int.Parse(f[5]),f[0],x,y,id)),animated:f[6]=="1");
            count++;
        }
        var map=b.Finish();
        var land=map.Landscape!;
        var report=land.Inventory.ToArray();
        Console.WriteLine(string.Join(" ",report.GroupBy(r=>r.Function).Select(g=>$"{g.Key}={g.Sum(r=>r.Count)}")));
        Console.WriteLine($"{land.RegionCount} fields, {land.Flights.Length} flights");
        File.WriteAllLines(Path.Combine(path,"usage.tsv"),report.Select(r=>$"{r.Sprite.Family}\t{r.Sprite.Id}\t{r.Sprite.Layer}\t{r.Sprite.Role}\t{r.Function}\t{r.Count}"));
        File.WriteAllLines(Path.Combine(path,"seats.tsv"),Enumerable.Range(0,land.Width*land.Height).Select(i=> {
            int x=i%land.Width,y=i/land.Width;
            var p=land.At(x,y);
            return $"{x}\t{y}\t{p.Asset?.Key.Family}\t{p.Asset?.Key.Id}\t{p.Z}";
        }));
        check(report.All(r=>r.Function!="unassigned") && report.Sum(r=>r.Count)==count,"all terrain layers accounted for");
        int countPixels=0,bad=0,overlap=0,errors=0;
        const int size=22;
        var heights=new float[land.Width*land.Height*256];
        var touched=new bool[heights.Length];
        for(int ty=0;ty<land.Height;ty+=size)
        for(int tx=0;tx<land.Width;tx+=size)
        {
            int x0=Math.Max(0,tx-1),y0=Math.Max(0,ty-1);
            var frame=Slice(map,x0,y0,Math.Min(land.Width,tx+size)-x0,Math.Min(land.Height,ty+size)-y0);
            var scene=new Scene(frame);
            bad+=ProjectionErrors(scene);
            int w=frame.Width;
            for(int i=0;i<frame.Owner.Length;i++)
            {
                int dest=(y0*16+i/w)*land.Width*16+x0*16+i%w;
                float z=scene.Terrain!.Height(i);
                if(touched[dest])
                {
                    overlap++;
                    if(heights[dest]!=z)errors++;
                }
                else countPixels++;
                heights[dest]=z;
                touched[dest]=true;
            }
        }
        File.WriteAllBytes(Path.Combine(path,"world.raw"),heights.Select(z=>(byte)Math.Clamp((forest?123:32)+z,0,255)).ToArray());
        check(countPixels==heights.Length && bad==0,$"{name} full projection, {bad} mismatches across {countPixels} distinct samples");
        check(overlap>0 && errors==0,$"{name} {errors} height disagreements at {overlap} overlapping crop samples");
        int rise=SpriteTile.Rise;
        if(forest)
        {
            check(land.Flights.Length==2 && land.At(74,2).Asset==SpriteTile.Get(new(Rock,324)),
                "Forest pairs the west and sewer stairs and locates the marked 324");
            check(land.At(111,0).Z==rise && land.At(1,25).Z==rise && land.At(9,56).Z==rise &&
                land.At(1,51).Z==2*rise && land.At(100,63).Z==rise && land.At(117,60).Z==2*rise &&
                land.At(55,105).Z==-rise && land.At(96,100).Z==-rise && land.At(0,119).Z==-2*rise &&
                land.At(42,70).Z==0 && heights.All(z=>float.IsFinite(z)),
                "Forest five levels include both high headlands, level island and the two low shelves");
        }
        else
        {
            check(heights.All(z=>z>=0 && float.IsFinite(z)),"Town dry fields have no invalid or subgrade pixels");
            check(land.At(0,0).Z==2*rise && land.At(67,0).Z==rise && land.At(88,0).Z==0 &&
                land.At(92,0).Z==rise && land.At(0,59).Z==rise &&
                land.At(129,71).Z==rise && land.At(125,98).Z==rise,
                "Town seven terrace anchors retain the river path, west entrance and raised east shelves");
            check(land.Flights.Length==4,"Town pairs both stone and both timber flights");
        }
        int locked=0,flexed=0;
        bool anchored=true;
        foreach(var stair in land.Flights)
            foreach(int x in new[]{stair.X/16-1,stair.X/16+2})
            {
                int countSide=0;
                for(int y=stair.Top/16-1;y<=stair.Bottom/16+1;y++)
                {
                    var p=land.At(x,y);
                    if(!land.StairSide(x,y))continue;
                    anchored&=p.Asset!=null && p.Z==stair.Low && p.Transition==null;
                    countSide++;
                }
                anchored&=countSide>=5;
                locked+=countSide;
            }
        for(int y=0;y<land.Height;y++)
        for(int x=0;x<land.Width;x++)
            if(land.At(x,y) is {Transition:not null,Asset:not null})flexed++;
        check(anchored && land.UnmetGrades==0,
            $"{name} locks {locked} tiles on both sides of every staircase, {flexed} flexible edges, {land.UnmetGrades} unresolved grade constraints");
        if(!forest)
        {
            check(Enumerable.Range(0,4).All(r=>{
                var a=land.At(3,49+r);
                var b=land.At(23,44+r);
                var c=land.At(12,5+r);
                return a.Z==0 && b.Z==0 && c.Z==rise && a.Asset==b.Asset && b.Asset==c.Asset;
            }),"Town west entrance, east stair wall and rear cliff share the same four rigid rocks and one rise");
            float Z(int x,int v)=>heights[v*land.Width*16+16*x+8];
            check(Z(0,14*16)==2*rise && Z(0,43*16)==rise &&
                Enumerable.Range(15*16,28*16).All(v=>Z(0,v)<=Z(0,v-1) &&
                    Z(0,v-1)-Z(0,v)<1 && Z(0,v)==Z(3,v) && Z(24,v)==rise),
                "Town west return descends continuously to the west entrance while the central terrace stays level");
        }
        int returns=0,steps=0;
        for(int y=0;y<land.Height;y++)
        for(int x=0;x<land.Width;x++)
        {
            var p=land.At(x,y);
            if(p.Asset is not {Side:true} side)continue;
            int field=x+side.ShelfDirection;
            if((uint)field>=land.Width || land.At(field,y).Asset!=null)continue;
            returns++;
            int edge=16*x+(side.ShelfDirection==1?15:0);
            for(int row=y*16;row<y*16+16;row++)
            {
                int i=row*land.Width*16+edge;
                if(heights[i]!=heights[i+side.ShelfDirection])steps++;
            }
        }
        check(returns>0 && steps==0,$"{name} {steps} turf height discontinuities at {returns} side contacts");
        int previous=0,closed=0;
        bool fits=true;
        for(int y=0;y<land.Height;y++)
        for(int x=0;x<land.Width;x++)
        {
            var a=land.At(x,y);
            if(a.Asset?.Contacts is not { } sockets)continue;
            var right=land.At(x+1,y);
            var below=land.At(x,y+1);
            if(right.Asset?.Contacts is { } other)
            {
                float before=sockets.East.Gap(other.West,right.Z-a.Z);
                float after=SpriteLandscape.HorizontalGap(a,right);
                if(before>0)previous++;
                if(before>0 && after==0)closed++;
                fits&=after<=before;
            }
            if(below.Asset?.Contacts is { } foot)
            {
                float before=sockets.South.Gap(foot.North,below.Z-a.Z);
                if(before>0)previous++;
                float after=0;
                for(int u=0;u<16;u++)
                {
                    var p=a.Cell(u,15);
                    var q=below.Cell(u,0);
                    after=Math.Max(after,Math.Max(Math.Abs(p.D+a.Z-q.A-below.Z),Math.Abs(p.C+a.Z-q.B-below.Z)));
                }
                if(before>0 && after==0)closed++;
                fits&=after<=before;
            }
            if(a.West==null && a.East==null)continue;
            for(int u=0;u<16;u++)
            for(int v=0;v<16;v++)
            {
                var cell=a.Cell(u,v);
                fits&=cell.A-cell.D<=1 && cell.B-cell.C<=1;
                if(u==0)continue;
                var left=a.Cell(u-1,v);
                fits&=left.B==cell.A && left.C==cell.D;
            }
        }
        check(fits && closed>0 && previous-closed==land.Conflicts.Length,
            $"{name} closed {closed} of {previous} stepped rock borders with {land.Connections} end pieces, no wider joint or fold");
        File.WriteAllLines(Path.Combine(path,"joints.tsv"),land.Conflicts.ToArray().Select(c=>{
            var a=land.At(c.X,c.Y);
            var b=land.At(c.X+(c.South?0:1),c.Y+(c.South?1:0));
            return $"{c.X}\t{c.Y}\t{(c.South?"S":"E")}\t{a.Asset!.Key.Family}\t{a.Asset.Key.Id}\t{a.Z}\t{b.Asset!.Key.Family}\t{b.Asset.Key.Id}\t{b.Z}\t{c.Gap}";
        }));
        int mx=forest?74:59,my=forest?2:49;
        var bend=land.At(mx,my);
        float Gap(int x)
        {
            var a=land.At(x,my);
            var b=land.At(x+1,my);
            float gap=0;
            for(int v=0;v<16;v++)
            {
                var p=a.Cell(15,v);
                var q=b.Cell(0,v);
                gap=Math.Max(gap,Math.Max(Math.Abs(p.B+a.Z-q.A-b.Z),Math.Abs(p.C+a.Z-q.D-b.Z)));
            }
            return gap;
        }
        float west=Gap(mx-1),east=Gap(mx);
        check(bend.Asset!.Key==new SpriteKey(Rock,324) && west==0 && east==0 &&
            !land.Conflicts.ToArray().Any(c=>c.X==mx && c.Y==my || c.South && c.X==mx && c.Y==my-1),
            $"{name} 324 maximum border steps west {west}, east {east} across all 17 vertices per side");
        foreach(var f in land.Flights)
        {
            var pitch=Reconstruction.Game.ZScale*f.Rise;
            bool fit=Math.Abs(f.Bottom-f.Top-f.Rise-pitch)<.001f;
            for(int x=f.X;x<f.X+32;x++)
            {
                int i=f.Bottom*land.Width*16+x;
                fit&=heights[i]==f.Low;
                for(int y=f.Top;y<f.Bottom;y++)
                {
                    float z=heights[y*land.Width*16+x];
                    fit&=Math.Abs(z-(f.Profile(y)+f.Profile(y+1))*.5f)<.001f;
                }
            }
            check(fit,$"{name} flight at {f.X},{f.Top} reaches its lower landing at physical 45 degrees");
        }
    }
}
