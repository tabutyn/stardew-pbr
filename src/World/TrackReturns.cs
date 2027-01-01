namespace StardewPBR;

// A long shelf can border a track or pass over its end. Only a matched
// cap, upright, foot and continuing side can claim a return. The flat Back
// bed and the upper Buildings layer remain separate surfaces.
internal sealed partial class TrackBeds
{
    internal const byte Track=1,Shelter=2;
    internal const int Stages=4;
    internal const int Shelf=WalkLevels.Rise;
    internal const string East="shelfEast",West="shelfWest";
    readonly Dictionary<(int X,int Y),SpriteKey> returns=new();

    internal static bool Profile(SpriteKey key)=>key.Family is East or West;
    internal IEnumerable<KeyValuePair<(int X,int Y),SpriteKey>> Returns=>returns;
    internal SpriteKey? Return(int x,int y)=>returns.TryGetValue((x,y),out var key)?key:null;

    internal static TrackBeds Read(TerrainSpriteMap map)
    {
        var beds=Measure(map.Width,map.Height,(x,y)=>map.Tile(x,y,"Back",staticOnly:true));
        foreach(var run in beds.Runs)
        {
            Find(run.Left,-1);
            Find(run.End-1,1);
            void Find(int end,int direction)
            {
                // At a covered mouth the last sleeper may disappear under
                // the arch. Do not cross a blank or unrelated upright.
                for(int x=end;(uint)x<map.Width;x+=direction)
                {
                    int Wall(int row)=>map.ModelId(x,row,"Buildings",staticOnly:true);
                    ReliefKind Kind(int row)=>SpriteTile.Profile(new("outdoorsTileSheet",Wall(row))).Kind;
                    int cap=direction<0?294:291;
                    int upper=cap+25,lower=cap+50,foot=cap+75;
                    bool Middle(int id)=>id==upper || id==lower;
                    if(!Middle(Wall(run.Row)))
                    {
                        if(x!=end && (Kind(run.Row)!=ReliefKind.Face || Kind(run.Row+1)!=ReliefKind.Face))break;
                        continue;
                    }
                    int first=run.Row,last=run.Row;
                    while(first>=0 && Middle(Wall(first)))first--;
                    while(last<map.Height && Middle(Wall(last)))last++;
                    int side=direction<0?394:391;
                    bool Straight(int id)=>id==side || id==side+25;
                    if(first<0 || Wall(first)!=cap || Wall(last)!=foot ||
                        Wall(first+1)!=upper || Wall(last-1)!=lower || !Straight(Wall(last+1)))break;

                    // The exposed edge steps down to the bed before the
                    // first sleeper, or finishes at the foot of an arch.
                    int start=x==end?run.Row-Stages:last+1-Stages;
                    if(start<0 || last<run.Row+1 || start<first-1 || start>last)break;
                    int bottom=last+1;
                    while(bottom<map.Height && Straight(Wall(bottom)))bottom++;
                    // The phase of the first cap can be part way down
                    // the shelf. Never grow the roof onto the bare soil
                    // behind that cap or past its rear turning socket.
                    for(int y=first;y<bottom;y++)
                        beds.returns[(x,y)]=new(direction<0?West:East,Math.Clamp(y-start,-1,Stages));
                    break;
                }
            }
        }
        return beds;
    }
}

internal sealed partial class Terrain
{
    void PlaceTracks(Frame frame)
    {
        var map=frame.TerrainSprites;
        for(int j=0;j<tiles.Length;j++)
        {
            var t=tiles[j];
            if(t.TrackSupport is not (TrackBeds.Track or TrackBeds.Shelter))continue;
            int left=j%columns*16,top=j/columns*16;
            int tx=(left+frame.Area.X)/16,ty=(top+frame.Area.Y)/16;
            bool bed=t.TrackSupport==TrackBeds.Track;
            if(Instanced(left,top) && Landscape?.At(tx,ty).Asset is {Barrier:true})
            {
                if(bed)
                {
                    var bedAsset=map!.AssetFor(new("outdoorsTileSheet",map.Tile(tx,ty,"Back")));
                    Instances.Add(new(bedAsset,bedAsset.Body,new(left,top,0)));
                }
                continue;
            }
            var cover=map?.Tracks.Return(tx,ty);
            var roof=cover.HasValue?SpriteTile.Get(cover.Value):null;
            if(!bed && roof==null)continue;
            for(int y=top;y<Math.Min(h,top+16);y++)
            for(int x=left;x<Math.Min(w,left+16);x++)
            {
                int i=y*w+x;
                if(roof==null)SurveyLevel(x,y,0);
                else SetRockCourseCell(i,roof.Cell(x-left,y-top));
            }
            if(roof==null || left+16>w || top+16>h)continue;
            (instanced??=new bool[tiles.Length])[j]=true;
            Instances.Add(new(roof,roof.Body,new(left,top,0)));
            if(bed)
            {
                // Retain real track geometry under the elevated side,
                // with its own triangles for orbit and shadows.
                var ground=map!.AssetFor(new("outdoorsTileSheet",map.Tile(tx,ty,"Back")));
                Instances.Add(new(ground,ground.Body,new(left,top,0)));
            }
        }
    }

    void OpenTracks(Frame frame,int first,int end)
    {
        if(frame.TerrainSprites?.Tracks is not {Runs.Count:>0} tracks)return;
        for(int j=0;j<tiles.Length;j++)
        {
            if(tiles[j].TrackSupport!=TrackBeds.Track)continue;
            int left=j%columns*16,top=j/columns*16;
            if(tracks.Return((left+frame.Area.X)/16,(top+frame.Area.Y)/16)==null)continue;
            // A crop can start inside the tunnel. Sample the indexed roof
            // leading into it, including the portion north of the crop.
            int tx=(left+frame.Area.X)/16;
            // A measured return can carry its approach over the track.
            // Project the same terrain the camera sees, even when the
            // contributing soil lies outside the current capture.
            bool connected=Landscape?.Spans(tx,(top+frame.Area.Y)/16)==true;
            int rise=connected?(int)MathF.Ceiling(CliffSpan.Rise(CliffSpan.Max)):TrackBeds.Shelf;
            for(int row=Math.Max(top-rise,-frame.Area.Y);row<top+16;row++)
            {
                int globalY=frame.Area.Y+row;
                SpriteTile? asset=null;
                if(!connected)
                {
                    if(tracks.Return(tx,globalY/16) is not { } key)continue;
                    asset=SpriteTile.Get(key);
                }
                for(int x=Math.Max(first,left);x<Math.Min(end,left+16);x++)
                {
                    var cell=asset?.Cell(x-left,globalY%16)??Landscape!.Socket(tx*16+x-left,globalY);
                    float north=row+cell.Top,south=row+1+cell.Bottom;
                    int start=Math.Max(top,(int)MathF.Ceiling(north-.5f));
                    int stop=Math.Min(top+16,h);
                    for(int y=start;y<stop && y+.5f<south;y++)
                    {
                        int i=y*w+x;
                        float z=cell.Top+(cell.Bottom-cell.Top)*(y+.5f-north)/(south-north);
                        if(z<=0)continue;
                        floor[i]=(short)MathF.Floor(z);
                        cliffGaps[i]=new(0,z);
                    }
                }
            }
        }
    }
}
