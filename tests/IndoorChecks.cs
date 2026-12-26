using System.Numerics;

namespace StardewPBR;

internal static class IndoorChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var spans=IndoorWall.Join(new[]{
            new IndoorWall.Column("back",2,1,5),new IndoorWall.Column("back",3,1,5),
            new IndoorWall.Column("back",5,1,5),new IndoorWall.Column("side",4,1,5),
            new IndoorWall.Column("back",6,2,5)
        });
        check(spans[("back",2,1)]==spans[("back",3,1)] &&
            spans[("back",2,1)]==new IndoorWall.Span(32,16,64,80) &&
            spans[("back",5,1)]!=spans[("back",3,1)] &&
            spans[("side",4,1)]!=spans[("back",5,1)] &&
            spans[("back",6,2)].Top==32,
            "wall columns join only across continuous native regions");
        var longWall=IndoorWall.Join(Enumerable.Range(0,35).Select(x=>new IndoorWall.Column("back",x,0,3)));
        check(longWall[("back",0,0)].Right==256 && longWall[("back",16,0)].Left==256 &&
            longWall[("back",34,0)].Right==560,"long walls remain bounded in shared spans");
        var wall=IndoorWall.Build(64,48);
        check(wall.Hit(20,10,out float z,out var n) && MathF.Abs(z-37.5f)<.01f &&
            n==Vector3.UnitY && MathF.Abs(wall.Column(20,0)-47.5f)<.01f,
            "the wallpaper is one continuous front plane with a narrow top cap");
        check(!IndoorWall.Unpainted(Vector3.UnitY) && IndoorWall.Unpainted(-Vector3.UnitY) &&
            IndoorWall.Unpainted(Vector3.UnitX) && IndoorWall.Unpainted(Vector3.UnitZ),
            "unseen wall surfaces use neutral gray");
        var high=TabletopPlacement.At(400,320,false,16,8,12);
        var low=TabletopPlacement.At(400,320,true,16,8,12);
        check(high==new TabletopPlacement.Placement(76,51,79) &&
            low==new TabletopPlacement.Placement(76,64,92),
            "table items use the native high and low draw offsets");
        var art=new Cutout(8,16,16,16);
        art.Paint(8,15);
        var raised=new Cutout(art,high.Left,high.Top,null){AnchorY=high.AnchorY};
        var floor=new Cutout(art,high.Left,high.Top,null);
        check(raised.LocalHeight(high.Left+8,high.Top+15)-
            floor.LocalHeight(high.Left+8,high.Top+15)==12,
            "a tabletop item casts from its raised contact plane");
    }
}
