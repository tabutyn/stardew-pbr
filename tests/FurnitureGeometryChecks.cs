namespace StardewPBR;

internal static class FurnitureGeometryChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const int w=48,h=44,d=24;
        var variants=Proxy.Build(new[]{
            new Sprite(Kind.Box,0,0,w,h,Depth:d,Design:Design.FurnitureSeat),
            new Sprite(Kind.Box,0,0,w,h,Depth:d,Design:Design.FurnitureSeat,Turn:1),
            new Sprite(Kind.Box,0,0,w,h,Depth:d,Design:Design.FurnitureSeat,Turn:2)
        });
        var (front,side,back)=(variants[0].Mesh!,variants[1].Mesh!,variants[2].Mesh!);
        check(front.Column(20,3)>front.Column(20,18) &&
              back.Column(20,21)>back.Column(20,3) &&
              side.Column(8,12)>side.Column(38,12),
            "turning a placed chair moves the backrest without sharing the old mesh");
        var table=Builder.Make(Design.FurnitureTable,64,40,22);
        var heights=new byte[128*96];
        var owner=new int[heights.Length];
        var openings=new Dictionary<int,(int Owner,float Bottom)>();
        table.Stamp(1,32,64,0,128,96,heights,owner,openings);
        check(openings.ContainsKey(55*128+64) && !openings.ContainsKey(45*128+39) &&
              heights[45*128+39]>0,
            "a tabletop leaves clearance underneath and its leg reaches the floor");

        const int fw=32,fh=32;
        bool Painted(int x,int y)=>y is >=3 and <=15 && x is >=2 and <=29 && (x!=6 || y!=8) ||
            y>15 && (x is >=4 and <=7 or >=24 and <=27);
        var art=new Cutout(fw/2,fh,fw,fh);
        for(int y=0;y<fh;y++)
        for(int x=0;x<fw;x++)
            if(Painted(x,y))art.Paint(x,y,0xff405179);
        var sprite=new Sprite(Kind.Furniture,0,0,fw,fh,Depth:18,Design:Design.FurnitureTable);
        var shaped=Proxy.Build(new[]{sprite});
        var frame=new Frame(fw,fh,new byte[3*fw*fh],new int[fw*fh],new[]{sprite},
            Array.Empty<System.Numerics.Vector2>());
        frame.World.Paint.Add(0,art);
        FurnitureSkin.Fit(frame,shaped);
        var fitted=shaped[0].Mesh!;
        check(Enumerable.Range(0,fw*fh).All(i=>
            fitted.Hit(i%fw,i/fw,out _,out _)==Painted(i%fw,i/fw)),
            "furniture preserves painted openings through the game camera");
        var rear=fitted.BackSamples();
        check(fitted.Hit(17,8,out float near,out _) && near>rear[8*fw+17] &&
              fitted.Hit(5,31,out float foot,out _) && foot<1,
            "fitted furniture retains table depth and the support point at the floor");
    }
}
