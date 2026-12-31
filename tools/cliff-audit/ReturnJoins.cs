using StardewPBR;

// Compare the shared *upper shelf* only. The exposed stone, transparent
// fringe and low floor are allowed to turn down independently.
internal static class ReturnJoins
{
    const float Tolerance=.01f;

    internal static object Measure(string name,string season,TerrainSpriteMap sprites,Terrain terrain,out bool passed)
    {
        if(!terrain.Published)throw new InvalidDataException("Expected final terrain.");
        int width=sprites.Width*16;
        var gaps=new List<object>();
        int joins=0,columns=0,detached=0,introduced=0;
        // Regression fixtures only. The algorithm below discovers the pairs
        // from the installed art. A missing pair cannot pass by omission.
        var expected=new HashSet<(int X,int Y,int From,int To)>();
        if(name=="Maps/Railroad")
        {
            expected.Add((0,45,344,369));
            expected.Add((0,46,369,394));
            expected.Add((69,45,341,366));
            expected.Add((69,46,366,391));
        }
        if(sprites.Landscape is { } landscape)
        for(int y=0;y+1<sprites.Height;y++)
        for(int x=0;x<sprites.Width;x++)
        {
            int from=sprites.Wall(x,y),to=sprites.Wall(x,y+1);
            if(from<0 || to<0)continue;
            var side=SpriteTile.Get(new("outdoorsTileSheet",from));
            if(!side.Side)continue;
            var tail=SpriteTile.Get(new("outdoorsTileSheet",to));
            bool continues=side.ShelfDirection<0?tail.Kind==ReliefKind.WestHigh:tail.Kind==ReliefKind.EastHigh;
            if(tail.ShelfDirection!=side.ShelfDirection && !(side.Toe && continues))continue;

            int row=y*16+15,checkedColumns=0;
            float worst=0;
            object? evidence=null;
            for(int u=0;u<16;u++)
            {
                var a=side.Cell(u,15);var b=tail.Cell(u,0);
                if(!High(a.D) || !High(a.C) || !High(b.A) || !High(b.B))continue;
                int col=x*16+u,i=row*width+col;
                var north=landscape.Socket(col,row);
                var south=landscape.Socket(col,row+1);
                bool broken=false,newSplit=false;
                for(int j=0;j<=1;j++)
                {
                    float before=j==0?north.D-south.A:north.C-south.B;
                    float upper=terrain.GroundEdge(i,col+j,row,j-.5f).Bottom.Z;
                    float lower=terrain.GroundEdge(i+width,col+j,row+1,j-.5f).Top.Z;
                    float gap=Math.Abs(upper-lower);
                    if(!float.IsFinite(before) || !float.IsFinite(gap))
                        throw new InvalidDataException($"Invalid shelf at {name} {x},{y} column {u}.");
                    if(gap<=Tolerance)continue;
                    broken=true;
                    newSplit|=Math.Abs(before)<=Tolerance;
                    if(gap<=worst)continue;
                    worst=gap;
                    evidence=new{x,y,from,to,column=u,end=j,socketGap=Math.Abs(before),upper,lower,
                        northOwner=terrain.ContributorAt(i),southOwner=terrain.ContributorAt(i+width),
                        northStructural=terrain.StructuralContact(col,row),
                        southStructural=terrain.StructuralContact(col,row+1)};
                }
                checkedColumns++;
                if(broken)detached++;
                if(newSplit)introduced++;
            }
            if(checkedColumns==0)continue;
            columns+=checkedColumns;
            joins++;
            if(evidence!=null)gaps.Add(evidence);
            else expected.Remove((x,y,from,to));
        }
        passed=expected.Count==0;
        return new{name,season,joins,columns,detached,introduced,gaps,
            failed=expected.OrderBy(p=>p.X).ThenBy(p=>p.Y).Select(p=>$"{p.X},{p.Y} {p.From}/{p.To}")};
    }

    static bool High(float z)=>Math.Abs(z-SpriteTile.Rise)<=Tolerance;
}
