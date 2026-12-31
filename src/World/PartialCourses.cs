namespace StardewPBR;

internal sealed partial class Terrain
{
    // A recognized double stamp records both the cap and the toe of an
    // eight-tile stack. Recover its rigid body even if no layout survived
    // capture. Infill is neither a third floor nor a second independent wall.
    void PlacePartialCourses(Frame frame)
    {
        if(!tiles.Any(t=>t.Cliff?.Art.Tall==true))return;
        for(int j=0;j<tiles.Length;j++)
        {
            if(tiles[j].Cliff?.Art is not {Tall:true,Known:true} art)continue;
            int col=j%columns,foot=j/columns+1,head=foot-DoubleCourse.Rows;
            int x=col*16;
            bool Clear(int row)
            {
                var t=tiles[row*columns+col];
                if(HasElevationEdits)
                    for(int y=row*16;y<Math.Min(row*16+16,h);y++)
                    for(int px=x;px<Math.Min(x+16,w);px++)
                        if(Edited(y*w+px))return false;
                return HilltopDry(t) && !t.Molten && !t.CliffOpening && t.NativeGrade==null &&
                    t.Stair==0 && !t.StairCrown && !SiteOwned(t) && (row==foot-1 || t.Cliff==null);
            }
            int row=Math.Max(head,0);
            for(;row<foot && Clear(row);row++){}
            if(row!=foot)continue;
            int? Anchor(int r)
            {
                if((uint)(r*columns+col)>=tiles.Length)return null;
                var t=tiles[r*columns+col];
                return t.NativeWalk??t.SurfaceZ;
            }
            int drop=2*SpriteTile.Rise;
            int? upper=Anchor(head-1),lower=Anchor(foot);
            if(upper.HasValue && lower.HasValue && upper-lower!=drop)continue;
            int high=upper??(lower+drop)??Level(x,Math.Max(0,head*16-1));
            int low=high-drop;
            float port=low;
            // Reduced data has the cap and toe pair but can lack the
            // central paint. Reuse its known upper stone in the infill role.
            var keys=new SpriteKey[DoubleCourse.Rows];
            for(int k=0;k<keys.Length;k++)
                keys[k]=new("outdoorsTileSheet",k switch {0=>art.Crest,6=>art.Lower,7=>art.Foot,_=>art.Upper});
            if(!DoubleCourse.Select(keys))continue;
            for(int ty=foot-1;ty>=Math.Max(0,head);ty--)
            {
                var asset=SpriteTile.Get(keys[ty-head]);
                float mount=port-asset.Bottom;
                for(int v=0;v<16 && ty*16+v<h;v++)
                for(int u=0;u<16 && x+u<w;u++)
                {
                    var c=asset.Cell(u,v);
                    SetRockCourseCell((ty*16+v)*w+x+u,new(c.A+mount,c.B+mount,c.C+mount,c.D+mount));
                }
                if(x+16<=w && ty*16+16<=h)
                {
                    (instanced??=new bool[tiles.Length])[ty*columns+col]=true;
                    Instances.Add(new(asset,asset.Body,new(x,ty*16+mount,mount)));
                }
                port=mount+asset.Top;
            }
            // Continue a landing only as far as the next obstruction.
            void Seat(int start,int direction,int z)
            {
                for(int ty=start;ty>=0 && ty*16<h && Clear(ty);ty+=direction)
                for(int py=ty*16;py<Math.Min(h,ty*16+16);py++)
                for(int px=x;px<Math.Min(w,x+16);px++)
                    if(!IsFace(py*w+px) && !IsRamp(py*w+px))SurveyLevel(px,py,z);
            }
            Seat(head-1,-1,high);
            Seat(foot,1,low);
        }
    }
}
