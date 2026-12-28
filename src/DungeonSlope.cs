namespace StardewPBR;

internal sealed partial class Terrain
{
    // Caves place walls on several adjacent atlas rows and columns. A
    // shared distance field fits the whole exposed face to its actual
    // floor, including corners and chambers surrounded by dark cutouts.
    void FitDungeonWalls(byte[] paint,Frame frame)
    {
        var native=frame.World.EntryRoom;
        var reference=native?.Paint??paint;
        int width=native?.Width??w,height=native?.Height??h;
        int originX=native==null?0:frame.Area.X,originY=native==null?0:frame.Area.Y;
        var steps=new byte[reference.Length];
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            int i=y*width+x;
            steps[i]=reference[i]==MineLobbyArt.Floor?(byte)0:(byte)51;
            if(x>0)steps[i]=(byte)Math.Min(steps[i],steps[i-1]+1);
            if(y>0)steps[i]=(byte)Math.Min(steps[i],steps[i-width]+1);
        }
        for(int y=height-1;y>=0;y--)
        for(int x=width-1;x>=0;x--)
        {
            int i=y*width+x;
            if(x+1<width)steps[i]=(byte)Math.Min(steps[i],steps[i+1]+1);
            if(y+1<height)steps[i]=(byte)Math.Min(steps[i],steps[i+width]+1);
        }

        // Shared corner heights meet the same physical floor at every
        // contact. The slope keeps Y increasing even on near-vertical walls.
        float Corner(int x,int y)
        {
            x=Math.Clamp(x+originX,0,width);
            y=Math.Clamp(y+originY,0,height);
            int left=Math.Max(0,x-1),right=Math.Min(width-1,x);
            int top=Math.Max(0,y-1)*width,bottom=Math.Min(height-1,y)*width;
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
