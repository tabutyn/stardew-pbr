using System.Numerics;

namespace StardewPBR;

internal static class GrassTurnChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const int columns=16,rows=22,w=16*columns,h=16*rows;
        var tiles=new TileInfo[columns*rows];
        void Put(int x,int y,TileInfo tile)=>tiles[y*columns+x]=tile;
        for(int y=0;y<rows;y++)Put(0,y,new(false,Walkable:true));
        for(int x=1;x<columns;x++)
        {
            Put(x,0,new(false,Walkable:true));
            for(int y=17;y<rows;y++)Put(x,y,new(false,Walkable:true));
        }
        for(int x=2;x<=13;x++)
        {
            int edge=5+Math.Clamp(x-3,0,3);
            byte rim=x is >=3 and <=5?GrassTurn.Diagonal:x==6?GrassTurn.Corner:
                x is >=7 and <=9?GrassTurn.Lip:(byte)0;
            for(int y=0;y<=edge;y++)Put(x,y,new(false,Walkable:true,GrassRim:y==edge?rim:(byte)0));
            for(int y=edge+2;y<=11;y++)Put(x,y,new(false,Walkable:true));
            if(x is not (11 or 12))Put(x,17,new(false,CliffFoot:x==10?544:x==13?541:543));
        }
        for(int x=11;x<=12;x++)
        {
            Put(x,12,new(false,Walkable:true,Stair:x==11?736:737));
            for(int y=13;y<=15;y++)Put(x,y,new(false,Walkable:true,Stair:338));
            Put(x,16,new(false,Walkable:true,Stair:x==11?752:753));
        }
        var frame=new Frame(w,h,new byte[3*w*h],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:tiles);
        var scene=new Scene(frame);
        var land=scene.Terrain!;
        int slope=16*6+8,foot=8*16;
        check(land.Ramps.Count==1 && land.CrossGrade((foot-8)*w+slope) &&
              land.Height((foot-8)*w+slope) is >0 and <60 && land.Level(slope,foot+12)==60,
              "a diagonal grass border climbs to a native shelf without changing the stair flight");
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(96,200,30));
        var survey=new Survey(w,h,new(0,45),false,new uint[w*h],null,lens,Survey.Prepare(scene));
        survey.Draw(scene);
        check(Enumerable.Range(80,68).All(y=>Enumerable.Range(56,100).All(x=>
        {
            int i=y*w+x;
            if(!land.CrossGrade(i))return true;
            var cell=land.Corners(i);
            return cell.D+1>=cell.A-.0001f && cell.C+1>=cell.B-.0001f &&
                survey.SurfaceAt(x,y) is Vector3 p && Vector3.Distance(p,scene.Pick(x,y).Point)<.004f;
        })),"the grass grade projects to the same texels without back-facing folds");

        var shortTurn=(TileInfo[])tiles.Clone();
        shortTurn[8*columns+7]=shortTurn[8*columns+7] with {GrassRim=GrassTurn.End};
        for(int x=7;x<=9;x++)shortTurn[17*columns+x]=default;
        var turning=new Scene(frame with {Tiles=shortTurn});
        var returnGround=turning.Terrain!;
        int endRow=9*16,endX=7*16+8;
        check(returnGround.Ramps.Count==1 && returnGround.CrossGrade((endRow+4)*w+endX) &&
              returnGround.Height((endRow+4)*w+endX) is >0 and <60,
              "a short grass corner fades around its painted end while keeping nearby stairs");
        var cornerView=new Survey(w,h,new(0,45),false,new uint[w*h],null,lens,Survey.Prepare(turning));
        cornerView.Draw(turning);
        check(Enumerable.Range(60,148).All(y=>Enumerable.Range(40,132).All(x=>
            cornerView.SurfaceAt(x,y) is Vector3 p && Vector3.Distance(p,turning.Pick(x,y).Point)<.004f)),
            "the lower return and crest agree with the original projection");
        shortTurn[8*columns+7]=shortTurn[8*columns+7] with {GrassRim=0};
        check(!new Scene(frame with {Tiles=shortTurn}).Terrain!.CrossGrade((endRow+4)*w+endX),
              "a short grade requires the native end tile beside the corner");

        var incomplete=(TileInfo[])tiles.Clone();
        incomplete[8*columns+6]=incomplete[8*columns+6] with {GrassRim=0};
        var unmatched=new Scene(frame with {Tiles=incomplete}).Terrain!;
        check(!unmatched.CrossGrade((foot-8)*w+slope) && unmatched.Level(slope,foot-8)==0,
              "a disconnected paint strip leaves the native datum unchanged");
        var flat=tiles.Select(t=>t with {CliffFoot=0,Stair=0}).ToArray();
        var decoration=new Scene(frame with {Tiles=flat}).Terrain!;
        check(!decoration.CrossGrade((foot-8)*w+slope) && decoration.Level(slope,foot+12)==0,
              "the same grass art on one level does not create a new hill");
    }
}
