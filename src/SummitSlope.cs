namespace StardewPBR;

internal sealed partial class Terrain
{
    readonly byte[]? summitPaint;

    void FitSummitEdges(byte[]? collar)
    {
        if(summitPaint==null)return;
        int padding=collar==null?0:SummitArt.RimSearch;
        int stride=w+2*padding,rows=h+2*padding;
        var distance=new byte[stride*rows];
        for(int y=0;y<rows;y++)
        for(int x=0;x<stride;x++)
        {
            int i=y*stride+x,localX=x-padding,localY=y-padding;
            byte paint=(uint)localX<w && (uint)localY<h?summitPaint[localY*w+localX]:collar![i];
            distance[i]=paint==SummitArt.Floor?(byte)0:(byte)15;
            if(x>0)distance[i]=(byte)Math.Min(distance[i],distance[i-1]+1);
            if(y>0)distance[i]=(byte)Math.Min(distance[i],distance[i-stride]+1);
        }
        for(int y=rows-1;y>=0;y--)
        for(int x=stride-1;x>=0;x--)
        {
            int i=y*stride+x;
            if(x+1<stride)distance[i]=(byte)Math.Min(distance[i],distance[i+1]+1);
            if(y+1<rows)distance[i]=(byte)Math.Min(distance[i],distance[i+stride]+1);
        }

        float Knot(int x,int y)
        {
            x+=padding;
            y+=padding;
            int left=Math.Max(0,x-1),right=Math.Min(stride-1,x);
            int top=Math.Max(0,y-1)*stride,bottom=Math.Min(rows-1,y)*stride;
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
