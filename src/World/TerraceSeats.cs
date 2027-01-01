namespace StardewPBR;

internal sealed partial class SpriteLandscape
{
    readonly HashSet<int> terraceEnds=new();

    // A narrow shelf can loop around a long cliff and reconnect with
    // the beach. Its region number then describes the beach, not the
    // shelf at the far end. Require two independently measured lower
    // walls and an uphill outlet before choosing a diagonal kit.
    void SeatTerraces(TerrainSpriteMap map)
    {
        for(int y=Height-4;y>0;y--)
        for(int x=0;x<Width;x++)
        {
            if(!Short(x,y))continue;
            int first=x;
            while(x+1<Width && Short(x+1,y))x++;
            int last=x;
            if(last==first)continue;
            bool west=Outlet(first-1,y),east=Outlet(last+1,y);
            if(west==east)continue;
            int dir=east?1:-1,low=east?first:last,exit=east?last+1:first-1;
            var baseTile=At(low,y+2);
            float start=baseTile.Mount+baseTile.Asset!.Bottom;
            int columns=last-first+1;
            float high=start+columns*CliffSpan.Pitch;
            var bearings=new List<int>();
            for(int u=first;u<=last;u++)
            {
                int row=y+3;
                while(row<Height && row<=y+6 && Dry(u,row))row++;
                if(row==y+3 || row>y+6 || At(u,row).Asset is not {StartsCourse:true,Front:true,Side:false} lip ||
                    !Native(u,row) || Math.Abs(At(u,row).Mount+lip.Top-high)>CliffSpan.Pitch)continue;
                int toe=row+1;
                while(toe<Height && At(u,toe).Asset is {Role:TerrainRole.Wall} && !Protected(u,toe))toe++;
                if(toe-row+1<CliffSpan.Min || At(u,toe).Asset is not {EndsCourse:true} foot ||
                    Math.Abs(At(u,toe).Mount+foot.Bottom+CliffSpan.Rise(toe-row+1)-At(u,row).Mount-lip.Top)>.01f)continue;
                bearings.Add(row*Width+u);
            }
            if(bearings.Count<2)continue;
            foreach(int i in bearings)
            {
                spans.Add(i);
                var crest=grid[i];
                float z=crest.Mount+crest.Asset!.Top;
                for(int j=i+Width;grid[j].Asset is {Role:TerrainRole.Wall} tile;j+=Width)
                {
                    z-=CliffSpan.Pitch;
                    var body=CliffSpan.ThroughKey(tile.Key) is { } key?SpriteTile.Get(key):tile;
                    Place(j,body,grid[j].Z,z-body.Top);
                }
            }
            // Both rails climb one pitch per column. The fixed face
            // between them is vertical in world space, even in a crop.
            for(int n=0;n<columns;n++)
            {
                int u=low+n*dir;
                float z=start+n*CliffSpan.Pitch;
                for(int j=0;j<3;j++)
                {
                    int i=(y+j)*Width+u;
                    var source=grid[i].Asset!.Key;
                    var key=j==1?DiagonalCourse.Part(DiagonalCourse.Stone,source,dir):
                        DiagonalCourse.Incline(j==0?DiagonalCourse.Cap:DiagonalCourse.Toe,source,dir);
                    Place(i,SpriteTile.Get(key),(int)z,j==2?z:z+CliffSpan.Rise(3-j));
                }
            }
            // At an open end the last middle stone reaches the paving
            // directly. It has no buried foot, unlike the preceding run.
            int end=y*Width+exit;
            float rail=high+CliffSpan.Rise(3);
            for(int j=end;j<=end+2*Width;j+=Width)
            {
                var tile=grid[j].Asset!;
                Place(j,tile,(int)(high-CliffSpan.Foot),rail-tile.Top);
                rail-=CliffSpan.Pitch;
            }
            terraceEnds.Add(end+2*Width);
            if(At(exit,y+4).Asset is {StartsCourse:true})spans.Add(end+4*Width);
            for(int u=exit+dir;At(u,y-1).Asset is {StartsCourse:true} && !Protected(u,y-1);u+=dir)
            {
                spans.Add((y-1)*Width+u);
                if(At(u,y-2).Asset is {StartsCourse:true} && !Protected(u,y-2))spans.Add((y-2)*Width+u);
            }
        }
        void Place(int i,SpriteTile tile,int seat,float z)
        {
            grid[i]=new(tile,0){Seat=seat,Infill=z-seat};
            spans.Add(i);
        }
        bool Protected(int x,int y)=>map.HasAssignment(x,y) || stairReturns.ContainsKey(y*Width+x) ||
            map.Tracks.Contains(x,y) || map.Tracks.Return(x,y)!=null;
        bool Dry(int x,int y)=>At(x,y).Asset==null && Surface(x,y)?.Kind!=ReliefKind.Flight && !Protected(x,y);
        bool Native(int x,int y)=>At(x,y).Asset is {Key.Family:"outdoorsTileSheet" or "outdoorsTileSheet2"} face &&
            !LowCourse.Is(face.Key) &&
            !Protected(x,y);
        bool Head(int x,int y)=>At(x,y).Asset is {Kind:ReliefKind.Face,StartsCourse:true,Side:false,Row:0} h &&
            h.Top-h.Bottom==CliffSpan.Pitch && h.Top==h.Maximum && Native(x,y) &&
            At(x,y+1).Asset is {Role:TerrainRole.Wall} && Native(x,y+1) && Native(x,y+2);
        bool Short(int x,int y)=>Head(x,y) && At(x,y+2).Asset is {EndsCourse:true,Side:false,Row:3} foot &&
            foot.Top==CliffSpan.Foot && foot.Bottom==0 && Dry(x,y+3);
        bool Outlet(int x,int y)=>Head(x,y) && At(x,y+2).Asset is {Role:TerrainRole.Wall} &&
            Dry(x,y+3) && At(x,y+4).Asset is {StartsCourse:true};
    }

    // Where a diagonal narrows to two half pitches, the adjacent
    // paving tells us if this is a long cut or a staggered termination.
    // Measure from the common foot. A crossing can be missing its deck.
    bool SeatHalfPair(TerrainSpriteMap map,TerrainSprite?[] owners,ColumnRun east,ColumnRun west)
    {
        if(east.Half!=1 || west.Half!=2 || east.Landing is not {} floor || floor!=west.Landing ||
            west.Height<CliffSpan.Min || spans.Contains(east.Start+(east.Height-1)*Width) ||
            spans.Contains(west.Start+(west.Height-1)*Width))return false;
        int x=east.Start%Width,y=east.Start/Width,ledge=0;
        if(east.Height==west.Height)
        {
            int row=1;
            while(row<east.Height-1 && !(map.Abutment(x+1,y+row) && map.Abutment(x-2,y+row)))row++;
            if(row>=east.Height-1)return false;
            if(row>1 && At(x+1,y+row).Z==floor+16*(east.Height-row-2))ledge=row;
        }
        else if(east.Height+1!=west.Height || !map.Abutment(x-1,y+west.Height))return false;

        foreach(var c in new[]{west,east})
        for(int v=0;v<c.Height;v++)
        {
            int i=c.Start+v*Width,left=west.Height-v;
            var s=owners[i]!.Value;
            var source=new SpriteKey(s.Family,s.Id);
            bool leading=c.Half==1;
            SpriteKey key;
            int z=floor+Math.Max(0,(left-1)*16-8);
            if(ledge!=0 && v<=ledge)
            {
                int offset=v-ledge+(leading?1:0);
                if(offset<0)
                {
                    key=DiagonalCourse.Part(v==0 && !leading?DiagonalCourse.Cap:DiagonalCourse.Stone,source,-1);
                    if(leading)z-=16;
                }
                else
                {
                    key=DiagonalCourse.Pair(DiagonalCourse.Toe,source,
                        offset==0?DiagonalCourse.HighToe:DiagonalCourse.LowToe);
                    z=floor+16*(east.Height-ledge-2);
                }
            }
            else if(left==1 && leading)key=DiagonalCourse.Part(DiagonalCourse.Sill,source,-1);
            else if(ledge!=0 && leading)
            {
                key=DiagonalCourse.Pair(DiagonalCourse.Stone,source,DiagonalCourse.Straight);
                z=floor+(left-2)*16;
            }
            else if(left==1 || left==2 && leading)
            {
                key=DiagonalCourse.Pair(DiagonalCourse.Toe,source,left);
                z=floor;
            }
            else key=DiagonalCourse.Pair(v==0?DiagonalCourse.Cap:DiagonalCourse.Stone,source,c.Half);
            grid[i]=new(SpriteTile.Get(key),0){Seat=z,Connected=true};
            grades.Remove(i);approaches.Remove(i);spans.Add(i);
        }
        return true;
    }

    readonly Dictionary<int,(SpriteLayer Art,int Z,float Slope)> deck=new();

    void SeatTimber(TerrainSpriteMap map)
    {
        for(int y=1;y<Height-1;y++)
        for(int x=1;x<Width-1;x++)
        {
            if(!Wall(x) || !Landing(x-1))continue;
            int end=x;
            while(end<Width && Wall(end))end++;
            if(!Landing(end))continue;
            var p=At(x,y);
            float left=p.Mount+p.Cell(0,0).A;
            float rail=left;
            bool continuous=true;
            for(int u=x;u<end;u++)
            {
                p=At(u,y);
                if(p.Mount+p.Cell(0,0).A!=rail)continuous=false;
                rail=p.Mount+p.Cell(15,0).B;
            }
            if(!continuous)continue;
            // The paving occludes a placeholder stone on some sheets.
            // Follow the adjacent wall up from the exposed rear edge
            // of the pad. A missing board leaves both supports intact.
            foreach(int dx in new[]{-1,1})
            {
                int side=dx<0?x-1:end;
                float bearing=dx<0?left:rail;
                int lip=(y+1)*Width+side;
                if(At(side,y+1).Asset is {StartsCourse:true} turn && !map.HasAssignment(side,y+1))
                {
                    spans.Add(lip);
                    // A turning grass cap alongside a bridge has a
                    // horizontal upper port underneath the paving.
                    if(grid[lip].Mount+turn.Maximum==bearing && turn.Key.Family=="outdoorsTileSheet" && turn.Key.Id==(dx<0?444:441) &&
                        !stairReturns.ContainsKey(lip) && !map.Tracks.Contains(side,y+1))
                    {
                        var cap=SpriteTile.Get(DiagonalCourse.Part(DiagonalCourse.Cap,turn.Key,dx));
                        grid[lip]=new(cap,0){Seat=(int)bearing,Connected=true};
                    }
                }
                if(At(side,y-1).Asset is not {Role:TerrainRole.Wall})continue;
                for(int u=side;(uint)u<Width && At(u,y).Asset==null;u+=dx)
                {
                    int row=y-1;
                    var column=new List<SpriteTile>();
                    while(row>=0 && At(u,row).Asset is {Front:true,Side:false} stone &&
                        stone.Key.Family is "outdoorsTileSheet" or "outdoorsTileSheet2" &&
                        !map.HasAssignment(u,row) && !stairReturns.ContainsKey(row*Width+u) &&
                        !map.Tracks.Contains(u,row) && map.Tracks.Return(u,row)==null)
                    {
                        var part=stone.Top-stone.Bottom==16?stone:
                            CliffSpan.ThroughKey(stone.Key) is { } key?SpriteTile.Get(key):null;
                        if(part==null)break;
                        column.Add(part);
                        if(stone.StartsCourse)break;
                        row--;
                    }
                    if(column.Count<2 || !column[^1].StartsCourse || row<0 || At(u,row-1).Asset!=null)break;
                    for(int j=0;j<column.Count;j++)
                    {
                        int i=(y-1-j)*Width+u;
                        var tile=column[j];
                        grid[i]=new(tile,0){Seat=(int)(bearing+16*j-tile.Bottom)};
                        spans.Add(i);
                        if(j==0)terraceEnds.Add(i);
                    }
                }
            }
            // The plank is a single plane between the two supports.
            // Following the inclination of each rock would kink its center.
            float slope=(rail-left)/((end-x)*16);
            bool complete=true;
            for(int u=x;u<end;u++)
            {
                float z=left+(u-x)*16*slope;
                if(z!=MathF.Round(z) || map.Timber(u,y)==null ||
                    At(u,y).Mount+At(u,y).Cell(0,0).A>z)complete=false;
            }
            if(!complete)continue;
            for(int u=x;u<end;u++)
                deck[y*Width+u]=(map.Timber(u,y)!.Value,(int)(left+(u-x)*16*slope),slope);
            bool Wall(int u)=>At(u,y).Asset is {Key.Family:DiagonalCourse.Stone or DiagonalCourse.Toe} &&
                !map.HasAssignment(u,y);
            bool Landing(int u)=>At(u,y).Asset==null && map.Abutment(u,y);
        }
    }
}
