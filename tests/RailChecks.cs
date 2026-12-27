using StardewPBR;

internal static class RailChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var engine=Builder.Transport(Design.TrainEngine,128,64);
        check(engine.Hit(17,6,out float cabin,out _) &&
              engine.Hit(71,26,out float boiler,out var round) &&
              cabin>boiler && round.Z>.1f,
            "a locomotive cab rises above a round boiler");
        var passenger=Builder.Transport(Design.TrainPassenger,128,64);
        check(passenger.Hit(51,24,out _,out _) && !passenger.Hit(62,63,out _,out _) &&
              passenger.Hit(17,63,out _,out _),
            "a passenger carriage leaves separation between its tires");

        const int w=219,h=94;
        var art=new Cutout(64,64,128,64);
        var prop=PropShape.FromArt(art,Design.TrainEngine,engine);
        bool identical=true;
        foreach(var (left,top,sx,sy,edge) in new (int,int,float,float,float)[]{
            (16,21,.8f,.35f,.018f),(-18,25,-1.1f,.42f,.02f),(98,79,.6f,.7f,0),
            (6,-5,.31f,-.5f,.012f),(37,20,0,0,.02f),(18,16,0,-1,.013f)})
        {
            var spans=new float[w*h];var columns=new float[w*h];
            prop.Project(spans,w,h,left,top,sx,sy,edge);
            ColumnProjection(engine,columns,w,h,left,top,sx,sy,edge);
            identical&=spans.SequenceEqual(columns);
        }
        check(identical,"grouped train shadow runs match the occupied mesh intervals, including clipped edges");
    }

    static void ColumnProjection(Structure mesh,float[] mask,int w,int h,int left,int top,float sx,float sy,float softness)
    {
        for(int y=0;y<mesh.Depth;y++)
        for(int x=0;x<mesh.Width;x++)
        {
            float z=mesh.Column(x,y);
            if(z<=0)continue;
            var gap=mesh.ColumnGap(x,y);
            float low=mesh.Underside(x,y);
            for(int i=0;i<gap.Count;i++)
            {
                var opening=gap.At(i);
                Interval(low,opening.Bottom);
                low=opening.Top;
            }
            Interval(low,z);
            void Interval(float bottom,float topZ)
            {
                int steps=(int)MathF.Ceiling((topZ-bottom)*Math.Max(Math.Abs(sx),Math.Abs(sy)));
                for(int j=0;j<=steps;j++)
                {
                    float height=j==0?bottom:bottom+(topZ-bottom)*j/steps;
                    int u=left+x+(int)MathF.Round(height*sx);
                    int v=top+y+(int)MathF.Round(height*sy);
                    if((uint)u>=w || (uint)v>=h)continue;
                    int i=v*w+u;
                    mask[i]=Math.Max(mask[i],.96f-.16f*height/z);
                    float edge=Math.Min(.38f,softness*height);
                    if(edge<=.01f)continue;
                    if(u>0)mask[i-1]=Math.Max(mask[i-1],edge);
                    if(u+1<w)mask[i+1]=Math.Max(mask[i+1],edge);
                    if(v>0)mask[i-w]=Math.Max(mask[i-w],edge);
                    if(v+1<h)mask[i+w]=Math.Max(mask[i+w],edge);
                }
            }
        }
    }
}
