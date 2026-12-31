using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;

namespace StardewPBR;

internal sealed partial class MapBuildings
{
    // Work from native layer cells before queueing capture. A site owns only
    // the stamps it actually matched, even if another layer crosses its bounds.
    void TownDetailsAt(MapLayer[] layers,MapLayer? back,TileSheet town,IEnumerable<TileSheet> allSheets)
    {
        var street=back==null?layers:layers.Append(back).ToArray();
        var known=new HashSet<(TileSheet,int,int,int)>();
        void Read(TileSheet sheet,MapLayer[] source,bool outside,bool second)
        {
            int stride=sheet.SheetWidth;
            bool Has(int x,int y,int id)=>source.Any(l=>Matches(l,sheet,id,x,y));
            bool WinterTree(int x,int y)=>TownDetails.WinterDisplaySheet(sheet.ImageSource) &&
                TownDetails.WinterDisplay(x,y,Has);
            bool Tier(int x,int y)=>Has(x,y,1937) && Has(x,y,1961) &&
                Has(x,y+1,1937) && Has(x,y+1,1969) && Has(x,y+2,1961);
            var taken=new HashSet<(int,int,int)>();
            void Place(Design d,int x,int y,int w,int h,Func<int,int,int,bool> accept)
            {
                RegisterPart(new(d,x*16,y*16,(x+w)*16,(y+h)*16),source,sheet,accept);
            }
            foreach(var layer in source)
            for(int y=0;y<layer.LayerHeight;y++)
            for(int x=0;x<layer.LayerWidth;x++)
            {
                if(layer.Tiles[x,y] is not { } tile || tile.TileSheet!=sheet)continue;
                int id=tile.TileIndex;
                if(!known.Add((sheet,x,y,id)))continue;
                void Rect(Design d,int w,int h)
                {
                    if(!Has(x+w-1,y+h-1,id+w-1+(h-1)*stride))return;
                    Place(d,x,y,w,h,(u,v,k)=>k==id+u+v*stride);
                }
                void Run(Design d,Func<int,bool> part)
                {
                    if(taken.Contains((x,y,id)))return;
                    int Above(int row)
                    {
                        foreach(var l in source)
                            if((uint)row<l.LayerHeight && (uint)x<l.LayerWidth && l.Tiles[x,row] is { } cell &&
                                cell.TileSheet==sheet && part(cell.TileIndex))return cell.TileIndex;
                        return -1;
                    }
                    int start=y;
                    while(start>0 && Above(start-1)>=0 && !taken.Contains((x,start-1,Above(start-1))))start--;
                    int end=start;
                    while(end<start+30 && Above(end) is var k && k>=0 && taken.Add((x,end,k)))end++;
                    if(end>start)Place(d,x,start,1,end-start,(_,_,index)=>part(index));
                }
                if(second)
                {
                    switch(id)
                    {
                        case 169: Rect(Design.TownTimber,4,4);break;
                        case 215 or 216: Rect(Design.TownTimberPost,1,1);break;
                        case 221: Rect(Design.TownTimberBox,3,2);break;
                    }
                    continue;
                }
                if(outside)
                {
                    switch(id)
                    {
                        case 358 or 359 or 360:
                            Rect(id==358?Design.TownRailStart:id==360?Design.TownRailEnd:Design.TownRail,1,2);break;
                        case 409 when Has(x,y+1,434):Rect(Design.TownRailFoot,1,2);break;
                        case 409 when Has(x,y+1,384) && (Has(x-1,y+1,383) ||
                            Has(x+1,y+1,384) || Has(x+1,y+1,385)):
                            Place(Design.TownRailFoot,x,y,1,2,(_,v,k)=>k==(v==0?409:384));break;
                        case 110:Rect(Design.TownSeed,1,1);break;
                        case 386 or 411 or 436 or 361:
                            Run(Design.TownPost,k=>k is 361 or 386 or 411 or 436);break;
                        case 232: Rect(Design.TownPebble,1,1);break;
                        case 1098 or 1123 when street.Any(l=>Matches(l,town,1084,x,y)):
                            // A different sheet is drawn over the bench. Extend
                            // its coordinate system down to the table feet.
                            Place(Design.TownPicnicPot,x,y,1,2,(_,v,k)=>v==0 && k==id);break;
                        case 933: Rect(Design.TownCart,1,2);break;
                        case 1497: Rect(Design.TownBarrel,1,2);break;
                        case 1205 when Has(x,y-1,1181):
                            Place(Design.TownChest,x,y-1,1,2,(_,v,k)=>k==(v==0?1181:1205));break;
                        case 257 or 307 when x is >=61 and <=64 && y is 85 or 86:
                            Place(Design.TownFlowerCluster,x,y,1,2,(_,v,k)=>v==0 && k==id);break;
                        case 125 or 257 or 307: Rect(Design.TownBloom,1,1);break;
                        case 129 when Has(x,y-1,100):
                            Place(Design.TownStump,x,y-1,1,2,(_,v,k)=>k==(v==0?100:129));break;
                    }
                    continue;
                }
                switch(id)
                {
                    case 9: Rect(Design.TownMail,1,2);break;
                    case 22: Rect(Design.TownRightBench,1,3);break;
                    case 321: Rect(Design.TownMarker,1,1);break;
                    case 888 when WinterTree(x-1,y):
                        Place(Design.TownWinterDisplay,x-1,y,3,5,TownDetails.WinterDisplayTile);
                        break;
                    case 951 when !WinterTree(x,y-2): Rect(Design.TownPots,3,3);break;
                    case 1141: Rect(Design.TownChair,1,2);break;
                    case 1142: Rect(Design.TownTable,1,2);break;
                    case 1051 when Has(x+1,y+1,1084):Rect(Design.TownPicnic,3,3);break;
                    case 24:Rect(Design.TownTrough,1,1);break;
                    case 23 when Has(x,y+1,55):Rect(Design.TownPlantedBox,1,2);break;
                    case 887:Rect(Design.TownCap,1,1);break;
                    case 885 or 886 when (x is >=61 and <=64 && y is 85 or 86):
                        // Flowers are on a raised masonry bed. Keep their own
                        // atlas and extend the local origin below the soil.
                        Place(Design.TownFlowerCluster,x,y,1,2,(_,v,k)=>v==0 && k==id);break;
                    case 885 or 886:Rect(Design.TownLeaves,1,1);break;
                    case 289:Rect(Design.TownYardPot,1,1);break;
                    case 79 when Has(x,y,897) && Has(x,y+1,929):
                        Rect(Design.TownDogSign,1,2);break;
                    case 905 when Has(x,y+1,905) && !Has(x,y-1,905) &&
                        (Has(x-1,y,970) || Has(x+1,y,970)):
                        Run(Design.TownParapet,k=>k==905);break;
                    case 972 when Has(x+1,y,980) && Has(x+2,y,981):
                        Place(Design.TownCoping,x,y,3,1,(u,_,k)=>k==(u==0?972:979+u));break;
                    case 1046: Rect(Design.TownSpade,1,3);break;
                    case 1109: Rect(Design.TownBoard,1,1);break;
                    case 1179 when Has(x+3,y+1,1214):
                        Place(Design.TownDesk,x,y,4,4,(u,v,k)=>k==1179+u+v*32);break;
                    case 1066 when Has(x+1,y+1,1099):Rect(Design.TownBird,2,2);break;
                    case 47:Rect(Design.TownRound,1,1);break;
                    case 771 when Has(x,y+1,833):
                        Place(Design.MapTownFence,x,y,1,2,(_,v,k)=>k==(v==0?771:833));break;
                    case 789 when Has(x+3,y,791) && Has(x+2,y+2,855):
                        Place(Design.TownPlanter,x,y,4,3,(_,_,k)=>k is 789 or 790 or 791 or 821 or 822 or 823 or 824 or 853 or 854 or 855 or 885 or 886 or 887);
                        break;
                    case 290:
                        int n=1;
                        while(n<8 && Has(x+n,y,295))n++;
                        if(Has(x+n,y,291) && Has(x+n,y+1,323))
                            Place(Design.TownBench,x,y,n+1,2,(u,v,k)=>k==32*v+(u==0?290:u==n?291:295));
                        break;
                    case 8: Rect(Design.TownSideBench,1,3);break;
                    case 16: Rect(Design.TownSewer,2,2);break;
                    case 288: Rect(Design.TownGrave,1,2);break;
                    case 352: Rect(Design.TownGraveSide,1,2);break;
                    case 13: Rect(Design.TownKennel,1,2);break;
                    case 14 when Has(x-1,y,45) && Has(x-1,y-1,13):
                        Rect(Design.TownFeedBowl,1,1);break;
                    case 87 when Has(x,y-1,78) && Has(x+1,y,759):
                        Rect(Design.TownClayPot,1,1);break;
                    case 2010 when Has(x+2,y,2012) && Has(x+2,y+1,2044):
                        Rect(Design.TownBrokenFence,3,2);break;
                    case 15: Rect(Design.TownTire,1,1);break;
                    case 1047: Rect(Design.TownPickup,4,7);break;
                    case 56: Rect(Design.TownPot,1,2);break;
                    case 940 when Has(x+7,y,949) && Has(x,y+2,972) && Has(x+7,y+3,1013):
                        Place(Design.TownBridgeRail,x,y,8,1,(u,v,k)=>v==0 && TownDetails.BridgeRailTile(u,k));break;
                    case 972 when Has(x+7,y+1,1013):
                        Place(Design.TownBridge,x,y,8,2,TownDetails.BridgeTile);break;
                    case 62 when Has(x+1,y+2,127) && Has(x-3,y,158):
                        int pipe=Has(x-4,y,158)?4:3;
                        Place(Design.TownBoiler,x-pipe,y,pipe+2,3,(u,v,k)=>u<pipe?v==0 && k==158:k==62+u-pipe+32*v);break;
                    case 1937 when !Tier(x,y) && !Tier(x,y-1):
                        Rect(Design.TownPair,1,2);break;
                    case 1961 when Tier(x,y):
                        Place(Design.TownParcelTier,x,y,1,3,(_,row,k)=>row switch
                        {
                            0=>k is 1937 or 1961,1=>k is 1937 or 1969,2=>k==1961,_=>false
                        });break;
                    case 1961 when !Tier(x,y-2): Rect(Design.TownParcel,1,1);break;
                    case 1938: Rect(Design.TownParcelBin,1,2);break;
                    case 1959 when Has(x+1,y,1960) && Has(x,y-1,1927):
                        Place(Design.TownJoin,x,y-1,2,2,(u,v,k)=>k==1927+u+32*v);break;
                    case 1840 when Has(x+3,y+2,1907) && Has(x,y+3,1936) && Has(x+3,y+3,1936):
                        Place(Design.TownBillboard,x,y,4,5,(u,v,k)=>v switch {
                            3=>u is 0 or 3 && k==1936,4=>k==(u is 0 or 3?1968:1971),_=>k==1840+u+32*v});
                        break;
                    case 864 or 866:
                    {
                        if(taken.Contains((x,y,id)))break;
                        int start=y;
                        while(start>0 && Has(x,start-1,id))start--;
                        int end=TownFenceArt.ReturnEnd(x,start,layer.LayerHeight,id,Has);
                        int lo=start,hi=end;
                        if(start>=2 && TownFenceArt.JoinedEnd(id-64,x,start-2,Has))lo-=2;
                        if(end+1<layer.LayerHeight && TownFenceArt.JoinedEnd(id+32,x,end,Has))hi+=2;
                        bool overlap=hi>end && Has(x,end,id);
                        for(int j=start;j<end+(overlap?1:0);j++)taken.Add((x,j,id));
                        Place(id==864?Design.TownLeft:Design.TownRight,x,lo,1,hi-lo,(_,row,k)=>
                            overlap && lo+row==end && k==id ||
                            k==id+32*(lo+row<start?lo+row-start:lo+row<end?0:lo+row-end+1));
                        break;
                    }
                    case 772 when Has(x,y-1,802):
                        Place(Design.TownPanel,x,y-1,1,2,(_,v,k)=>k==(v==0?802:772));break;
                    case 740 or 772: Run(Design.TownRight,k=>k is 740 or 772);break;
                    case 804: Rect(Design.TownPanel,1,2);break;
                    case 868: Rect(Design.TownPanel,1,2);break;
                    case 739 when Has(x,y+1,929):Place(Design.TownPanel,x,y,1,2,(_,v,k)=>k==(v==0?739:929));break;
                    case 739 when Has(x,y+1,836):Place(Design.TownPanel,x,y,1,2,(_,v,k)=>k==(v==0?739:836));break;
                    case 739 when Has(x,y+1,833):
                        Place(Design.TownPanel,x,y,1,2,(_,v,k)=>k==(v==0?739:833));break;
                }
            }
        }
        Read(town,street,false,false);
        // The Community Center threshold belongs to Back, unlike the
        // siding and door. Guard the two stair frames by their native
        // upper doorway, so a reused stone tile cannot grow a stair.
        var buildingsLayer=layers.FirstOrDefault(layer=>layer.Id=="Buildings");
        if(back!=null && buildingsLayer!=null &&
            Matches(back,town,1573,52,20) && Matches(back,town,1574,53,20) &&
            Matches(buildingsLayer,town,1541,52,19) && Matches(buildingsLayer,town,1542,53,19))
            RegisterPart(new(Design.TownHallSteps,52*16,20*16,54*16,21*16),
                new[]{back},town,(x,y,index)=>y==0 && index==1573+x);
        foreach(var sheet in allSheets)
        {
            var family=ShoreCatalog.Family(sheet.ImageSource);
            if(sheet.SheetWidth==25 && family.Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))
            {
                Read(sheet,layers,true,false);
                // These little stamps replace a whole Back tile. Only the
                // tuft/flower ink may own geometry, never its turf backing.
                if(back!=null)
                for(int y=0;y<back.LayerHeight;y++)
                for(int x=0;x<back.LayerWidth;x++)
                    if(back.Tiles[x,y] is { } t && t.TileSheet==sheet && t.TileIndex is 304 or 257 or 307 or 110)
                        RegisterPart(new(t.TileIndex==110?Design.TownSeed:t.TileIndex==304?Design.TownTuft:Design.TownBloom,x*16,y*16,x*16+16,y*16+16),
                            new[]{back},sheet,(_,_,k)=>k==t.TileIndex);
            }
            if(sheet.SheetWidth==16 && family.Equals("outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase))
                Read(sheet,layers,false,true);
        }
    }
}
