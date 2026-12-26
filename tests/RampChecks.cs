using System.Numerics;

namespace StardewPBR;

internal static class RampChecks
{
    // Two or three walkable tiles, in the same order as the Hill-top
    // Farm Back and Buildings stacks. No game assets are needed.
    const int W=128,H=352,C=W/16,Left=48,Mid=64;
    const int End=172,Start=52;
    static Scene Make(int width=2,bool stacked=false,bool staggered=false,
        Action<TileInfo[]>? change=null)
    {
        var tiles=new TileInfo[C*H/16];
        void Add(int col,int row,int size,bool offset)
        {
            tiles[(row+1+(offset?1:0))*C+col-1]=new(false,CliffFoot:544);
            tiles[(row+1)*C+col+size]=new(false,CliffFoot:541);
            for(int c=0;c<size;c++)
            {
                int i=row*C+col+c;
                tiles[i]=new(false,Stair:c==0?752:c==size-1?753:768);
                tiles[i-C]=new(false,Stair:338);
                tiles[i-C*2]=new(false,Stair:339);
                tiles[i-C*3]=new(false,Stair:338);
                tiles[i-C*4]=new(false,Stair:c==0?736:c==size-1?737:769);
            }
        }
        Add(3,9,width,staggered);
        if(stacked)Add(2,18,3,false);
        change?.Invoke(tiles);
        int[] owners=new int[W*H];
        owners[103*W+50]=1;
        var sprites=new[]{new Sprite(Kind.Ground,0,0,W,H),new Sprite(Kind.Grass,50,103,1,10)};
        return new Scene(new Frame(W,H,new byte[3*W*H],owners,sprites,Array.Empty<Vector2>(),null,tiles));
    }

    internal static void Run(Action<bool,string> check)
    {
        var scene=Make();
        var t=scene.Terrain!;
        check(t.Ramps.Count==1 && t.Ramps[0]==new GroundRamp(48,80,Start,End,60,0,End,End),
              "stair art and paired rocks connect the landings");
        check(Enumerable.Range(Left,32).All(x=>t.Height(51*W+x)==60 && t.Height(172*W+x)==0 &&
              t.Height(30*W+x)==t.Height(30*W+47) && t.Height(30*W+x)==t.Height(30*W+80)),
              "no low strip behind either half of the stairway");
        var normal=Vector3.Normalize(Vector3.UnitY+Vector3.UnitZ);
        check(Enumerable.Range(Start,120).All(y=>{
            var hit=scene.Pick(Mid,y);
            return hit.Point.Z==(End-y-.5f)*.5f && hit.Point.Y+hit.Point.Z==End &&
                hit.Screen.Y==y+.5f && hit.Form==Form.Plane && hit.Normal==normal &&
                hit.Light==hit.Point+normal*12 && scene.Ground[y*W+Mid];
        }),"45 degree floor has a continuous world grade, normal, lamp and inverse projection");
        check(t.Support(Mid,Start)==60 && t.Support(Mid,End)==0 &&
              t.Support(Mid,End-1)==.5f && t.Support(Mid,End-2)==1,
              "feet meet each landing exactly without a half-step pop");
        check(scene.Pick(50,103).Form==Form.Cutout && scene.Pick(50,103).Point.Z==39 &&
              t.IsRamp(103*W+50),"a foreground tuft stands on the ramp without cutting its floor");
        var actor=new Cutout(Mid,112,16,32);
        actor.Paint(Mid,111);actor.Paint(Mid,100);
        var hit=scene.Pick(Mid,111,new[]{actor});
        check(hit.Owner<0 && hit.Point.Z==30.5f && hit.Point.Y==142 &&
              scene.Pick(Mid,100,new[]{actor}).Point.Y==142,"actor and boots rise with the ground");
        check(Enumerable.Range(112,60).All(y=>t.FloorAt(y*W+Mid)==171-y) &&
              t.FloorAt(111*W+Mid)==60 && t.FloorAt(172*W+Mid)==0,
              "shadow rays encounter a continuous floor in world space");
        var sun=new Sunlight(scene);
        var sky=Sky.At(765,1140,1200,0,0);
        check(sun.Visibility(142*W+Mid,sky with {Direction=Vector3.Normalize(new Vector3(0,-1,.25f))})==0 &&
              sun.Visibility(142*W+Mid,sky with {Direction=Vector3.Normalize(new Vector3(0,1,.25f))})==1,
              "ramp blocks low uphill light and admits downhill light");
        check(scene.Review(111*W+Mid,DisplayMode.Geometry)!=scene.Review(180*W+Mid,DisplayMode.Geometry) &&
              scene.Review(111*W+Mid,DisplayMode.SurfaceNormals)==Scene.EncodeNormal(normal),
              "F6 distinguishes inclined ground from a level path");
        var player=new Cutout(Mid+1,113,16,32){IsFarmer=true,AnchorX=Mid};
        for(int y=81;y<113;y++)player.Paint(Mid,y,0xff76d0fb);
        var actors=new[]{player};
        check(!FocusView.TryTrack(scene,Array.Empty<Cutout>(),0,0,512,704,out _) &&
              !FocusView.TryTrack(scene,new[]{actor},0,0,512,704,out _) &&
              !FocusView.TryTrack(scene,actors,300,0,512,704,out _),
              "no startup blur until the local farmer is on screen");
        check(FocusView.TryTrack(scene,actors,0,0,512,704,out var view) &&
              view.Subject==new Vector3(Mid,142.5f,43.5f),
              "a fractional stair contact sets the farmer focus distance");
        check(Enumerable.Range(81,32).All(y=>{
            var hit=scene.Pick(Mid,y,actors);
            return hit.Owner<0 && hit.Point.Y==view.Subject.Y && hit.Point.Z>scene.Height[y*W+Mid];
        }),"the farmer stands above the sloped ground from head to boots");
        var mask=new ApertureMap(512,704);
        mask.Update(scene,actors,view,0);
        bool Sharp(int x,int y)=>Enumerable.Range(0,mask.Levels).All(i=>
            mask.Mask[(i*mask.Rows+y+1)*mask.Columns+x+1]==0);
        check(Enumerable.Range(81,32).All(y=>Sharp(Mid,y) && Sharp(Mid-1,y) && Sharp(Mid+1,y))
              && !Sharp(Mid,3) && !Sharp(Mid,170),
              "the whole farmer stays sharp on the first frame while nearer and farther ground blur");
        check(!mask.Update(scene,actors,view,1f/60),"a stationary farmer reuses the mask");
        var eye=CameraFocus.At(64,88,704,view.Subject,29.5f);
        Vector3 shift=new(0,120,120);
        var raised=CameraFocus.At(64,88,704,view.Subject+shift,149.5f);
        check(raised.Distance==eye.Distance && raised.Eye==eye.Eye+shift,
              "climbing to an upper terrace preserves lens distance");
        check(Enumerable.Range(185,35).Select(y=>scene.Review(y*W+Mid,DisplayMode.Geometry)).Distinct().Count()==1,
              "flat geometry stays free of repeating grid bars");
        check(scene.Review(105*W+Mid,DisplayMode.Geometry,actors)==OrbitArt.Tint(0xff76d0fb,Vector3.UnitY) &&
              scene.Review(105*W+Mid,DisplayMode.Geometry).X<180,
              "F6 separates the farmer from the ramp");
        var wide=Make(3).Terrain!;
        check(wide.Ramps.Single().Right==96 && wide.Support(84,112)==30,
              "wider staircase includes its middle strip and right lane");
        var stacked=Make(stacked:true).Terrain!;
        check(stacked.Ramps.Count==2 && stacked.Support(Mid,Start)==120 &&
              stacked.Support(Mid,112)==90 && stacked.Support(Mid,End)==60 &&
              stacked.Support(Mid,196)==60,"lower ramp's plateau supports a second ramp");
        check(Make(staggered:true).Terrain!.Ramps.Single().LeftFoot==188,
              "staggered cliff ends retain different lengths");
        foreach(var (name,tile) in new (string,TileInfo)[]{
            ("water",new(true,Stair:338)),("bridge",new(false,Deck:true,Stair:338)),
            ("height hint",new(false,SurfaceZ:9,Stair:338)),("missing tread",new(false))})
            check(Make(change:grid=>grid[8*C+3]=tile).Terrain!.Ramps.Count==0,
                  $"stair inference respects {name}");
        check(Make(change:grid=>grid[10*C+2]=default).Terrain!.Ramps.Count==0,
              "one isolated cliff cannot lift a neighboring path");
        check(Terrain.CliffStack(365,340,315) && Terrain.CliffStack(370,345,320) &&
              !Terrain.CliffStack(365,339,315),"outdoor rock variants keep the adjoining plateau intact");
        // A ground strip with high terraces on both sides and flat
        // land in front exposes open side and rear edges when rotated.
        var ledge=Make(change:grid=>{
            for(int row=0;row<5;row++)
            for(int col=2;col<6;col++)grid[row*C+col]=new(false,SurfaceZ:42);
        });
        foreach(int yaw in new[]{-70,-35,35,70})
        {
            var survey=new Survey(W,H,new Orbit(yaw,42),false,new uint[W*H]);
            survey.Draw(ledge);
            bool closed=true;
            for(int y=42;y<150;y++)
            for(int x=24;x<W-24;x++)
            {
                var p=survey.Project(new Vector3(x,y,0));
                if(survey.SurfaceAt((int)p.X,(int)p.Y)==null)closed=false;
            }
            check(closed,$"rotated terrace sides and rear have no interior holes at yaw {yaw}");
        }
        foreach(int yaw in new[]{-12,0,12})
        {
            var survey=new Survey(W,H,new Orbit(yaw,42),true,new uint[W*H]);
            survey.Draw(scene);
            var center=survey.Project(new Vector3(Mid,142,30));
            var pick=survey.SurfaceAt((int)center.X,(int)center.Y);
            check(pick is Vector3 p && Math.Abs(p.Y+p.Z-End)<.01f && Math.Abs(p.Z-30)<4,
                  $"inspector depth intersects sloped floor at yaw {yaw}");
        }
    }
}
