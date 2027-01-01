using System.Numerics;

namespace StardewPBR;

internal static class TerrainSpriteChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const string sheet="outdoorsTileSheet";
        const uint stone=0xff554433;
        TerrainSprite Stamp(int id,string layer="Buildings")=>
            new(sheet,layer,id,TerrainSprite.Classify("Town",sheet,25,layer,0,0,id));
        var floors=new TerrainSpriteMap.Builder(4,1,TerrainLayout.Outdoor);
        floors.Add(0,0,Stamp(39),sample:(_,_)=>stone);
        floors.Add(1,0,Stamp(39),animated:true,sample:(_,_)=>stone);
        floors.Add(2,0,Stamp(175,"Back"),sample:(_,_)=>stone);
        floors.Add(2,0,Stamp(39),sample:(_,_)=>stone);
        floors.Add(3,0,Stamp(254),sample:(u,v)=>u+v==0?0u:stone);
        var soil=floors.Finish();
        check(soil.OpaqueFloor(0,0)?.Source.Id==39 &&
            Enumerable.Range(1,3).All(x=>soil.OpaqueFloor(x,0)==null) &&
            TerrainSpriteMap.NeedsInk("Buildings",false,false) &&
            !TerrainSpriteMap.NeedsInk("Buildings",false,true),
            "only a complete static ground stamp can stand in for missing Back art");
        var builder=new TerrainSpriteMap.Builder(6,6);
        var art=new uint[256];
        Array.Fill(art,stone);
        art[0]=0;
        builder.Add(1,4,Stamp(175,"Back"));
        int[] run={467,492,517,542};
        for(int i=0;i<run.Length;i++)
        {
            builder.Add(1,i+1,Stamp(run[i]),sample:(x,y)=>art[y*16+x]);
            builder.Add(2,i+1,Stamp(run[i]),i==2?1:0);
        }
        builder.Add(1,4,new("furniture","Front",542,TerrainRole.Ground),2);
        builder.Add(3,4,Stamp(542));
        builder.Add(4,4,Stamp(492),animated:true);
        builder.Add(5,1,Stamp(493));
        for(int i=1;i<=3;i++)builder.Add(5,i+1,Stamp(run[i]));
        for(int i=0;i<4;i++)builder.Add(0,i,new("mine","Buildings",7+16*i,TerrainRole.Wall),3);
        var map=builder.Finish();
        builder.Add(1,4,Stamp(391));
        Array.Clear(art);
        check(map.OutdoorFoot(1,4)==542 && map.Wall(1,4)==542 && map.Outdoor(1,4) is { } stack &&
            CliffArt.Match(542,stack.Above)==new CliffArt(467,492,517,542),
            "the level solver and mesh builder read the same detached stack after a map changes");
        check(map.OutdoorFoot(2,4)==0 && map.OutdoorFoot(3,4)==0 &&
            map.Tile(4,4,"Buildings")==492 && map.Wall(4,4)==-1 && map.OutdoorFoot(0,3)==null,
            "foreign sheets, lone feet and animated trim cannot complete a static cliff");
        check(map.At(16,64,out _) is {Id:175,Role:TerrainRole.Ground} &&
            map.At(17,64,out var pixel) is {Id:542,Role:TerrainRole.Base} && pixel==stone &&
            map.At(16,96,out _)==null && map.At(-1,0,out _)==null,
            "the stencil respects transparent holes and ignores foreground props without sampling live pixels");
        check(map.At(17,16,out _)?.Role==TerrainRole.Crest && map.At(17,32,out _)?.Role==TerrainRole.Wall &&
            Stamp(493).Role==TerrainRole.Wall && map.At(80,16,out _)?.Role==TerrainRole.Crest,
            "a mixed course labels its cap from the matched profile even when the same sprite also forms a wall");
        check(map.At(0,0,out _)?.Role==TerrainRole.Crest && map.At(0,32,out _)?.Role==TerrainRole.Wall &&
            map.At(0,48,out _)?.Role==TerrainRole.Base && TerrainSprite.Room(0,0,112)==TerrainRole.Crest &&
            TerrainSprite.Room(4,0,112)==TerrainRole.Wall && TerrainSprite.Room(6,0,112)==TerrainRole.Base,
            "subterranean faces and registered room spans distinguish cap, upright and base");
        check(TerrainSprite.Classify("Town","other",25,"Buildings",0,0,542)==TerrainRole.Ground &&
            TerrainSprite.Classify("Town",sheet,16,"Buildings",0,0,542)==TerrainRole.Ground &&
            Stamp(391).Role==TerrainRole.Crest && Stamp(542,"Back").Role==TerrainRole.Ground,
            "the layer and sheet qualify frame numbers before they can identify the stone");
        check(TerrainSprite.Classify("Forest",sheet,25,"Back",1,1,542,TerrainLayout.Forest)==TerrainRole.Base &&
            TerrainSprite.Classify("Town",sheet,25,"Back",1,1,369,TerrainLayout.Town)==TerrainRole.Crest,
            "assembled maps sample structural alpha before reading the layer stack, including Back");
        var scene=new Scene(new Frame(16,16,new byte[768],new int[256],new[]{new Sprite(Kind.Ground,0,0,16,16)},
            Array.Empty<Vector2>(),Area:new(16,64,16,16)){TerrainSprites=map,Reconstruction=Reconstruction.Game});
        scene.Height[0]=-2;
        scene.Height[1]=2;
        var gray=new uint[256];
        var range=TerrainOverlay.DrawHeight(scene,gray,visibleSurfaces:true);
        check(range.Min==-2*Reconstruction.Game.ZScale && range.Max==2*Reconstruction.Game.ZScale,
            "the height view measures the published surface range at the active reconstruction scale");
        check(gray[0]==0xff000000 && gray[1]==0xffffffff && gray[2]==0xff808080,
            "the height view stays grayscale across terrain sprite roles and covers the entire range");
        River(check);
    }

    static void River(Action<bool,string> check)
    {
        var frames=Enumerable.Repeat(-1,5*27).ToArray();
        void Set(int x,int y,params int[] ids)
        {
            foreach(int id in ids)frames[(y++)*5+x-83]=id;
        }
        int Wall(int x,int y)=>frames[y*5+x-83];
        Set(87,0,444,469,494,519,544);
        Set(86,1,294,319,344,369,394,444,469,494,519,544);
        Set(85,7,294,319,344,369,419,394,419,444,469,494,519,544);
        Set(84,15,295,447,518,543);
        Set(83,15,294,319,344,369,369,419,394,419,394,419,394,419);
        const uint grass=0xff20cf20,stone=0xff474447;
        uint Ink(int id,int x,int y)=>id switch {
            394 or 419=>x<9?grass:x>=15?0u:stone,
            469 or 494 or 519 or 544 when x>=13=>0u,
            _=>stone
        };
        // Replay the three connected bends through native layers, including
        // a non-zero capture origin. No fixture injects a prebuilt hillside.
        foreach(var layout in new[]{TerrainLayout.Town,TerrainLayout.Outdoor})
        {
            var builder=new TerrainSpriteMap.Builder(7,29,layout);
            for(int y=0;y<27;y++)
            for(int x=0;x<5;x++)
            {
                int id=Wall(x+83,y);
                builder.Add(x+1,y+1,new("outdoorsTileSheet","Back",175,TerrainRole.Ground));
                if(id>=0)builder.Add(x+1,y+1,new("outdoorsTileSheet","Buildings",id,TerrainRole.Wall),
                    sample:(u,v)=>Ink(id,u,v));
            }
            var map=builder.Finish();
            Scene Window(int start,int rows)
            {
                const int width=80;
                var tiles=new TileInfo[5*rows];
                int h=rows*16;
                return new(new Frame(width,h,new byte[width*h*3],new int[width*h],
                    new[]{new Sprite(Kind.Ground,0,0,width,h)},Array.Empty<Vector2>(),
                    Tiles:tiles,Area:new(16,start*16,width,h)){TerrainSprites=map,Reconstruction=Reconstruction.Game});
            }
            var full=Window(1,27);
            var slice=Window(8,12);
            var land=full.Terrain!;
            check(land.Instances.Any(t=>t.Asset.Barrier) && full.Blockers.Any(z=>z>0),
                $"{layout} native river courses supply geometry and shadow support");
            check(Enumerable.Range(0,80*12*16).All(i=>slice.Height[i]==full.Height[i+7*16*80]),
                $"{layout} cropped river placement uses full-map seats");
            foreach(var (x,y) in new[]{(4,1),(3,7),(2,15),(1,16)})
            {
                int i=(y*16+8)*80+x*16+6;
                check(land.IsFace(i) && land.SourceAt(i)==SurfaceInput.Sprite &&
                    Math.Abs(land.Height(i)-map.Landscape!.Socket(x*16+22,y*16+24).Center)<.001f,
                    $"{layout} river bend at {x},{y} keeps its rigid wall");
            }
        }
    }
}
