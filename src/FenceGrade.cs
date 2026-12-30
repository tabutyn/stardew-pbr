namespace StardewPBR;

// Resolve supports before constructing either half of a rail. Heights
// translate along (0,1,1), preserving the original game projection.
internal readonly record struct FenceGrade(float Level,float Extension,float North,float South)
{
    internal static Dictionary<(int,int),FenceGrade> Solve(WorldGeometry world,Func<FenceCell,float> ground)
    {
        var result=new Dictionary<(int,int),FenceGrade>();
        var cells=world.Fences;
        static bool Log(FenceCell c)=>c.NativeWood && !c.Gate && c.ReturnLength==0;
        bool Next(FenceCell c,int dx,int dy,Links link,Links back,out FenceCell other)
        {
            other=default;
            return Log(c) && (c.Links&link)!=0 &&
                cells.TryGetValue((c.X+dx,c.Y+dy),out other) && Log(other) && (other.Links&back)!=0;
        }
        // A cross rail stays horizontal above the highest seat. Lengthen
        // the posts below it instead of floating the posts over the soil.
        foreach(var c in cells.Values)
        {
            if(Next(c,-16,0,Links.West,Links.East,out _))continue;
            var current=c;
            float level=ground(c);
            result.Add((c.X,c.Y),new(level,0,0,0));
            while(Next(current,16,0,Links.East,Links.West,out var east))
            {
                current=east;
                float z=ground(east);
                result.Add((east.X,east.Y),new(z,0,0,0));
                level=Math.Max(level,z);
            }
            for(int x=c.X;x<=current.X;x+=16)
                result[(x,c.Y)]=new(level,level-result[(x,c.Y)].Level,0,0);
        }
        // Resolve each north-south span once at its shared tile edge.
        // The actual post centers vary with the atlas frame.
        foreach(var c in cells.Values)
        {
            if(!Next(c,0,16,Links.South,Links.North,out var other))continue;
            var a=result[(c.X,c.Y)];var b=result[(other.X,other.Y)];
            float run=other.PostY-c.PostY,delta=b.Level-a.Level;
            if(run+delta<=0)continue; // A vertical drop cannot carry a projected rail.
            float seam=a.Level+delta*((c.Y+8-c.PostY)/run);
            result[(c.X,c.Y)]=a with {South=seam-a.Level};
            result[(other.X,other.Y)]=b with {North=seam-b.Level};
        }
        return result;
    }
}
