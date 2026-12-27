namespace StardewPBR;

internal static class GrassTurn
{
    internal const byte Diagonal=1,Corner=2,Lip=3,End=4;
    internal static byte Mark(int id)=>id switch {389=>Diagonal,390=>Corner,413 or 414=>Lip,438=>End,_=>0};
}

internal sealed partial class Terrain
{
    // The triangular grass tiles and their rounded end mark a single
    // approach. Fit the painted edge only where it bridges two solved
    // levels on dry ground, and leave decorative copies on one level.
    void BuildGrassTurns(SpriteProfiles? art)
    {
        int rows=tiles.Length/columns,stride=w+1;
        TileInfo At(int x,int y)=>tiles[y*columns+x];
        bool Dry(int x,int y)=>(uint)x<w && (uint)y<h && face[y*w+x]==0 &&
            Tile(x,y) is {Water:false,Deck:false,SurfaceZ:null,Material:null or Kind.Ground or Kind.Paving,
                Stair:0,CliffFoot:0,Side:0,TaperFoot:0};
        for(int row=1;row<rows-2;row++)
        for(int col=1;col<columns-2;col++)
        {
            if(At(col,row).GrassRim!=GrassTurn.Diagonal || At(col-1,row-1).GrassRim==GrassTurn.Diagonal)continue;
            int length=1;
            while(row+length<rows-2 && col+length<columns-2 &&
                At(col+length,row+length).GrassRim==GrassTurn.Diagonal)length++;
            int corner=col+length,cap=row+length;
            if(length<2 || corner+1>=columns || cap>=rows-2 || At(corner,cap).GrassRim!=GrassTurn.Corner)
                continue;
            bool closed=At(corner+1,cap).GrassRim==GrassTurn.End;
            if(!closed && (corner+2>=columns || At(corner+1,cap).GrassRim!=GrassTurn.Lip ||
                At(corner+2,cap).GrassRim!=GrassTurn.Lip))continue;
            int top=row*16;
            int low=Level(col*16+8,top-1),high=Level(col*16+8,top+24),rise=high-low;
            if(rise is not (MapGeometry.Lift or WalkLevels.Rise) && rise!=terraceRise)continue;
            bool Connects(int x,int y)
            {
                int u=x*16+8,v=y*16;
                return At(x,y).Walkable && Dry(u,v+1) && Dry(u,v+24) &&
                    Level(u,v+1)==low && Level(u,v+24)==high;
            }
            if(!Enumerable.Range(0,length+1).All(n=>Connects(col+n,row+n)))continue;
            int stop=corner+1;
            while(stop<columns && At(stop,cap).GrassRim==GrassTurn.Lip && Connects(stop,cap))stop++;
            if(closed)
            {
                // The end tile is on the lower side of this short return.
                int x=(corner+1)*16+8,y=cap*16;
                if(!At(corner+1,cap).Walkable || !Dry(x,y+1) || !Dry(x,y+24) ||
                    Level(x,y+1)!=low || Level(x,y+24)!=low)continue;
            }
            else if(stop-corner<3)continue;

            int left=col*16,right=Math.Min(w,stop*16),floorRow=cap*16+16;
            int reach=rise*2;
            // Lower ground wraps around an end tile. Carry the same
            // falloff around that tip instead of clipping it at the cap.
            int limit=floorRow+(closed?reach:0);
            var infill=new HashSet<int>();
            int Rim(int x)
            {
                int tile=x/16-col;
                int tileRow=row+Math.Min(tile,length);
                int nominal=tileRow*16+(tile<length?x%16:6);
                return Math.Clamp(art?.GrassEdge(x,tileRow,nominal)??nominal,nominal-3,nominal+4);
            }
            for(int x=left;x<right;x++)
            {
                int tileRow=row+Math.Min(x/16-col,length);
                int edge=(Rim(Math.Max(left,x-1))+2*Rim(x)+Rim(Math.Min(right-1,x+1))+2)/4;
                for(int y=Math.Max(edge,tileRow*16);y<(tileRow+1)*16;y++)
                    if(Dry(x,y) && Level(x,y)==low)infill.Add(y*w+x);
            }
            bool High(int x,int y)=>Dry(x,y) && (Level(x,y)==high || infill.Contains(y*w+x));
            bool Low(int x,int y)=>Dry(x,y) && y>=top-reach && y<limit &&
                Level(x,y)==low && !infill.Contains(y*w+x);
            var seeds=new HashSet<int>();
            void Seed(int x,int y)=>seeds.Add(y*stride+x);
            for(int y=top;y<floorRow+1;y++)
            for(int x=left;x<right;x++)
            {
                if(!High(x,y))continue;
                if(Low(x,y-1)){Seed(x,y);Seed(x+1,y);}
                if(Low(x-1,y)){Seed(x,y);Seed(x,y+1);}
                if(Low(x+1,y)){Seed(x+1,y);Seed(x+1,y+1);}
                if(Low(x,y+1)){Seed(x,y+1);Seed(x+1,y+1);}
            }
            if(seeds.Count==0)continue;
            var grades=new Dictionary<int,BankCell>();
            GroundGrades.Fit(w,h,reach,low,rise,seeds,Low,grades);
            foreach(int i in infill)elevation[i]=(short)high;
            foreach(var (i,cell) in grades)
            {
                crossGrades.Add(i,cell);
                face[i]=15;
                elevation[i]=(short)MathF.Floor(cell.Center);
            }
        }
    }
}
