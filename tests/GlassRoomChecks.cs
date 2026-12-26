namespace StardewPBR;

internal static class GlassRoomChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Wall(int x,int y)=>(x,y) switch{(2,1)=>1979,(16,4)=>1979,(9,7)=>2009,(10,7)=>1977,_=>-1};
        int Front(int x,int y)=>(x,y) switch{(9,6)=>2014,(18,4)=>2077,_=>-1};
        check(GlassRoomArt.Native(20,24,Wall,Front) &&
            GlassRoomArt.Native(20,24,(x,y)=>(x,y) switch{(9,7)=>2046,(10,7)=>2047,_=>Wall(x,y)},Front) &&
            !GlassRoomArt.Native(20,24,Wall,(_,_)=>-1) && !GlassRoomArt.Pane(2014) && GlassRoomArt.Basin(2014),
            "greenhouse framing requires both painted panes and the native water basin");
        var frame=Builder.Make(Design.MapGlassRear,256,128,5);
        var heights=new byte[256*5];
        var openings=new Dictionary<int,(int Owner,ShadowGap Gap)>();
        frame.Stamp(3,0,5,0,256,5,heights,new int[heights.Length],openings:openings);
        check(heights[2*256+23]>90 && !openings.ContainsKey(2*256+23) &&
            openings.TryGetValue(2*256+30,out var pane) && pane.Owner==3 &&
            pane.Gap.Contains(20) && pane.Gap.Contains(75) && !pane.Gap.Contains(95),
            "the mullion blocks lighting while the glazed bay passes light between the sill and roof rail");
        var matte=new bool[50*50];
        GlassRoomArt.KeepBackdrop(matte,50,50,32,96);
        check(matte[15*50+20] && !matte[16*50+20],
            "glazed rear paint never fills the walkable front or the empty floor beyond the wall");
        var bed=Builder.Make(Design.MapGlassPlanter,32,32,15);
        check(bed.Column(16,6)>bed.Column(16,0) && bed.Column(0,6)==0,
            "greenhouse planter has raised foliage and narrower soil inside its container");
    }
}
