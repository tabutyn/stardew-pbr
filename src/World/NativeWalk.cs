namespace StardewPBR;

internal sealed partial class Terrain
{
    void FitNativeStairApproaches(Frame frame)
    {
        if(!frame.Reconstruction.Calibrated || !tiles.Any(tile=>tile.NativeStair!=null))return;
        var area=frame.Area;
        foreach(var site in tiles.Select(tile=>tile.NativeStair).OfType<WalkLevels.NativeStair>().Distinct())
        {
            var stair=site.Ramp;
            var ramp=stair with {
                Left=stair.Left-area.X,Right=stair.Right-area.X,
                Top=stair.Top-area.Y,Bottom=stair.Bottom-area.Y,
                Ease=GroundRamp.ApproachEase(stair.Bottom-stair.Top,stair.High-stair.Low,frame.Reconstruction)
            };
            var landing=new StairLanding(ramp.Shelf,ramp.High,site.Radius);
            int first=Math.Max(0,ramp.Top-site.Radius-(int)MathF.Ceiling(ramp.Shelf-ramp.High));
            for(int y=first;y<Math.Min(h,ramp.Bottom);y++)
            for(int x=Math.Max(0,ramp.Left);x<Math.Min(w,ramp.Right);x++)
            {
                int i=y*w+x;
                var tile=Tile(x,y);
                if(tile.NativeStair!=site || !HilltopDry(tile) || Bank(i) || CoastAt(x,y)!=null)continue;
                if(y>=ramp.Top)
                {
                    ClearSurfaceDetail(i);
                    SetIncline(i,ramp.Z(y),ramp.Z(y+1));
                }
                else if(!IsFace(i) && (tile.NativeWalk==ramp.Shelf || tile.NativeGrade.HasValue))
                {
                    SurveyCell(x,y,landing.Strip(y-ramp.Top),false);
                }
            }
            if(ramp.Left<0 || ramp.Right>w || ramp.Top<0 || ramp.Bottom>=h)continue;
            int existing=Ramps.FindIndex(other=>other.Left==ramp.Left && other.Right==ramp.Right &&
                Math.Abs(other.Top-ramp.Top)<=16 && other.Bottom==ramp.Bottom);
            if(existing<0)Ramps.Add(ramp);
            else Ramps[existing]=ramp;
        }
    }

    // The complete map supplies both landings, even when only part of
    // the treads or a grass shelf fits in the current capture.
    void FitNativeWalk(Frame frame)
    {
        var area=frame.Area;
        var islandStair=IslandSouthSteps.Flight(frame.Reconstruction);
        for(int i=0;i<tiles.Length;i++)
        {
            var tile=tiles[i];
            if(tile.NativeWalk==null && tile.NativeGrade==null)continue;
            int left=i%columns*16,top=i/columns*16;
            int right=Math.Min(w,left+16),bottom=Math.Min(h,top+16);
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
            {
                int index=y*w+x;
                if(tile.NativeGrade is WalkLevels.Grade grade)
                {
                    if(grade.Shape==WalkLevels.GradeShape.IslandSouth && !IslandSouthSteps.Covers(area.X+x,area.Y+y))continue;
                    if(grade.Shape==WalkLevels.GradeShape.FarmPassageCheek &&
                        (face[index]!=0 && !CutGround(index) || elevation[index]!=0 ||
                         !FourCornersPassages.Cheek(area.X+x)))continue;
                    float step=(grade.Bottom-grade.Top)/16f;
                    float z=grade.Top+(y-top)*step;
                    float next=z+step;
                    if(grade.Shape==WalkLevels.GradeShape.FarmPassageCheek && frame.Reconstruction.Calibrated)
                        (z,next)=FourCornersPassages.CheekHeights(area.X+x,area.Y+y,frame.Reconstruction);
                    else if(grade.Shape==WalkLevels.GradeShape.IslandSouth && frame.Reconstruction.Calibrated)
                    {
                        z=islandStair.Z(area.Y+y);
                        next=islandStair.Z(area.Y+y+1);
                    }
                    else if(grade.Shape==WalkLevels.GradeShape.WizardTower)
                    {
                        z=WizardRoomArt.StairHeight(area.Y+y);
                        next=WizardRoomArt.StairHeight(area.Y+y+1);
                    }
                    SetIncline(index,z,next);
                }
                else if(tile.NativeWalk is short level)
                {
                    if(tile.NativeFlat && CrossGrade(index))SurveyLevel(x,y,level);
                    else if(face[index]==0)elevation[index]=level;
                }
            }
        }
    }
}
