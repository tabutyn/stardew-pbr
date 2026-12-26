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
        SpriteSkin.Fit(frame,shaped);
        var fitted=shaped[0].Mesh!;
        check(Enumerable.Range(0,fw*fh).All(i=>
            fitted.Hit(i%fw,i/fw,out _,out _)==Painted(i%fw,i/fw)),
            "furniture preserves painted openings through the game camera");
        var rear=fitted.BackSamples();
        check(fitted.Hit(17,8,out float near,out _) && near>rear[8*fw+17] &&
              fitted.Hit(5,31,out float foot,out _) && foot<1,
            "fitted furniture retains table depth and the support point at the floor");

        var pixels=Enumerable.Range(0,fw*fh).Select(i=>art.Pixel(i%fw,i/fw)).ToArray();
        var prop=FurnitureShape.Make(Design.FurnitureTable,18,0,fw,fh,false,pixels)!;
        var a=prop.Place(10,52);
        var b=prop.Place(52,12);
        var left=prop.At(a);
        check(ReferenceEquals(left.Mesh,prop.At(b).Mesh) && a.X+42==b.X && a.Y-40==b.Y &&
            a.Covers(15,83) && b.Covers(57,43),
            "identical tables share shape data while keeping independent world placements");
        check(left.Art.BaseY==52+fh && prop.At(b).Art.BaseY==12+fh,
            "shared furniture keeps its placement anchor in world coordinates");
        bool Matches(Cutout placed,bool flip)
        {
            for(int i=0;i<pixels.Length;i++)
            {
                int x=i%fw,y=i/fw;
                bool lit=Painted(flip?fw-1-x:x,y);
                var model=placed.Prop!.At(placed);
                if(placed.Covers(10+x,52+y)!=lit ||
                    model.Mesh!.Hit(10+x-model.Art.X,52+y-model.Art.Y,out _,out _)!=lit)return false;
            }
            return true;
        }
        check(Matches(a,false) && Matches(FurnitureShape.Make(Design.FurnitureTable,18,3,fw,fh,true,pixels)!
            .Place(10,52),true),"turning a live piece preserves mirrored holes in the original game art");
        var m=left.Mesh!;
        int raised=Enumerable.Range(0,m.Width*m.Depth).First(i=>m.Underside(i%m.Width,i/m.Width)>4);
        int u=raised%m.Width,v=raised/m.Width;
        float z=(m.Column(u,v)+m.Underside(u,v))/2;
        check(prop.Blocks(new(u+.5f,v-m.Depth+.5f,z),new(.25f,0,0)) &&
            !prop.Blocks(new(u+.5f,v-m.Depth+.5f,1),new(.25f,0,0)),
            "a horizontal light ray clears the space under a moving table");
        check(FurnitureShape.Make(Design.FurnitureSeat,16,0,8,8,false,new uint[64])==null &&
            FurnitureShape.Make(Design.FurnitureSeat,16,0,18,32,false,pixels)==null,
            "empty or incomplete furniture frames stay on the fallback path");
    }
}
