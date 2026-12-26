namespace StardewPBR;

internal sealed partial class Terrain
{
    void FitTunnelWalls(MapWindow area)
    {
        if(!tiles.Any(t=>t.TunnelSide!=0))return;
        // Every brick course shares one longitudinal section, including
        // the sloping cap above the north wall. The asphalt stays level.
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            byte side=Tile(x,y).TunnelSide;
            if(side==0)continue;
            float a=TunnelArt.Height(side,y+area.Y),b=TunnelArt.Height(side,y+1+area.Y);
            int i=y*w+x;
            var course=new BankCell(a,a,b,b);
            gradedCourses[i]=course;
            elevation[i]=(short)MathF.Floor(course.Center);
            face[i]=16;
        }
    }
}
