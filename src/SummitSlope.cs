namespace StardewPBR;

internal sealed partial class Terrain
{
    readonly byte[]? summitPaint;

    void FitSummitEdges()
    {
        if(summitPaint==null)return;
        var distance=new byte[w*h];
        for(int i=0;i<distance.Length;i++)
            distance[i]=summitPaint[i]==SummitArt.Floor?(byte)0:(byte)15;
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(x>0)distance[i]=(byte)Math.Min(distance[i],distance[i-1]+1);
            if(y>0)distance[i]=(byte)Math.Min(distance[i],distance[i-w]+1);
        }
        for(int y=h-1;y>=0;y--)
        for(int x=w-1;x>=0;x--)
        {
            int i=y*w+x;
            if(x+1<w)distance[i]=(byte)Math.Min(distance[i],distance[i+1]+1);
            if(y+1<h)distance[i]=(byte)Math.Min(distance[i],distance[i+w]+1);
        }

        float Knot(int x,int y)
        {
            int left=Math.Max(0,x-1),right=Math.Min(w-1,x);
            int top=Math.Max(0,y-1)*w,bottom=Math.Min(h-1,y)*w;
            int near=Math.Min(Math.Min(distance[top+left],distance[top+right]),
                Math.Min(distance[bottom+left],distance[bottom+right]));
            return SummitArt.Rise(near);
        }
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(summitPaint[i]!=SummitArt.Rim)continue;
            var slope=new BankCell(Knot(x,y),Knot(x+1,y),Knot(x+1,y+1),Knot(x,y+1));
            gradedCourses[i]=slope;
            elevation[i]=(short)MathF.Floor(slope.Center);
            face[i]=16;
        }
    }
}
