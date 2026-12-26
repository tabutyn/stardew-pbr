namespace StardewPBR;

internal sealed partial class Terrain
{
    // Find the grassy landing between the two side borders of a rear
    // flight. The dirt outlet reconnects to ground beyond the grass, so
    // the landing is local to this approach, even on one walkable map.
    void BuildRearApproaches()
    {
        int rows=tiles.Length/columns;
        for(int row=1;row<rows;row++)
        for(int col=1;col<columns-2;col++)
        {
            int entry=row*columns+col;
            int length=WalkLevels.RearLength(tiles,columns,entry);
            if(length<4 || row+length+6>=rows || WalkLevels.RearLength(tiles,columns,entry-1)==length)continue;
            int last=col;
            while(last+1<columns-1 && WalkLevels.RearLength(tiles,columns,row*columns+last+1)==length)
                last++;
            if(last==col || IsRamp(row*16*w+col*16))continue;
            TileInfo At(int x,int y)=>tiles[y*columns+x];
            if(Enumerable.Range(row,length).Count(y=>At(col-1,y).Side==-1 && At(last+1,y).Side==1)<length-1)
                continue;
            int landing=row+length;
            int boundaryRow=landing+2;
            int left=col-1,right=last+1;
            while(left>Math.Max(0,col-5) && At(left,boundaryRow).Side!=1)left--;
            while(right<Math.Min(columns-1,last+5) && At(right,boundaryRow).Side!=-1)right++;
            if(At(left,boundaryRow).Side!=1 || At(right,boundaryRow).Side!=-1)continue;
            // Find the outlet where the exposed side strip ends. Keep
            // the descent long enough for a forward world-space grade.
            int end=boundaryRow+1;
            while(end<rows-2 && end<landing+9 && At(left,end).Side==1)end++;
            if(end-landing<6 || end>=landing+9)continue;
            bool Dry(int x,int y)=>At(x,y) is {Water:false,Deck:false,SurfaceZ:null,Material:null};
            if(!Enumerable.Range(col,last-col+1).All(x=>At(x,end).Walkable && Dry(x,end)))continue;
            int baseHeight=Level(col*16,row*16-1);
            if(Level(col*16,end*16)!=baseHeight)continue;
            if(!Enumerable.Range(row,end-row).All(y=>
                Enumerable.Range(left+1,right-left-1).All(x=>Dry(x,y))))continue;
            float Rise(int y)
            {
                if(y<landing*16)return (y-row*16)*WalkLevels.Rise/(length*16f);
                int fallStart=(landing+1)*16;
                return y<fallStart?WalkLevels.Rise:(end*16-y)*WalkLevels.Rise/(end*16f-fallStart);
            }
            int x0=(left+1)*16,x1=right*16;
            float Z(int x,int y)
            {
                // The stone shoulders meet the stair at the same level.
                // Ease the terrain to its side edges before the next
                // painted wall, keeping height continuous at the outlet.
                float side=Math.Clamp(Math.Min(x-x0,x1-x)/12f,0,1);
                return baseHeight+Rise(y)*side;
            }
            for(int y=row*16;y<Math.Min(h,end*16);y++)
            for(int x=x0;x<Math.Min(w,x1);x++)
            {
                int i=y*w+x;
                if(face[i]!=0)continue;
                var cell=new BankCell(Z(x,y),Z(x+1,y),Z(x+1,y+1),Z(x,y+1));
                crossGrades[i]=cell;
                face[i]=15;
                elevation[i]=(short)MathF.Floor(cell.Center);
            }

        }
    }

    readonly Dictionary<int,BankCell> crossGrades=new();
    internal bool CrossGrade(int i)=>face[i]==15 || OutletGrade(i);
    internal bool HasCorners(int i)=>Bank(i)||CrossGrade(i)||GradedCourse(i);
    internal BankCell Corners(int i)=>CrossGrade(i)?crossGrades[i]:GradedCourse(i)?gradedCourses[i]:Shore(i);
}
