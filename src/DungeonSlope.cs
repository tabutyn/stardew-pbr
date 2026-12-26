namespace StardewPBR;

internal sealed partial class Terrain
{
    // Caves place walls on several adjacent atlas rows and columns. A
    // shared distance field fits the whole exposed face to its actual
    // floor, including corners and chambers surrounded by dark cutouts.
    void FitDungeonWalls(byte[] paint)
    {
        var steps=new byte[paint.Length];
        for(int i=0;i<paint.Length;i++)
            steps[i]=paint[i]==MineLobbyArt.Floor?(byte)0:(byte)51;
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(x>0)steps[i]=(byte)Math.Min(steps[i],steps[i-1]+1);
            if(y>0)steps[i]=(byte)Math.Min(steps[i],steps[i-w]+1);
        }
        for(int y=h-1;y>=0;y--)
        for(int x=w-1;x>=0;x--)
        {
            int i=y*w+x;
            if(x+1<w)steps[i]=(byte)Math.Min(steps[i],steps[i+1]+1);
            if(y+1<h)steps[i]=(byte)Math.Min(steps[i],steps[i+w]+1);
        }

        // Shared corner heights meet the same physical floor at every
        // contact. The slope keeps Y increasing even on near-vertical walls.
        float Corner(int x,int y)
        {
            int left=Math.Max(0,x-1),right=Math.Min(w-1,x);
            int top=Math.Max(0,y-1)*w,bottom=Math.Min(h-1,y)*w;
            int near=Math.Min(Math.Min(steps[top+left],steps[top+right]),
                Math.Min(steps[bottom+left],steps[bottom+right]));
            return MineLobbyArt.Rise(near,.88f);
        }
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(paint[i]!=MineLobbyArt.Rock)continue;
            var grade=new BankCell(Corner(x,y),Corner(x+1,y),Corner(x+1,y+1),Corner(x,y+1));
            gradedCourses[i]=grade;
            face[i]=16;
            elevation[i]=(short)MathF.Floor(grade.Center);
        }
    }
}
