using System.Numerics;
using Finish=StardewPBR.GroundRelief.Finish;

namespace StardewPBR;

internal static class GroundReliefChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var ink=Enumerable.Repeat(0xffffcc88u,256).ToArray();
        for(int y=4;y<12;y++)for(int x=4;x<12;x++)ink[16*y+x]=0xffffffff;
        var snow=new byte[33*33];
        GroundTiers.Snow(snow,32,32,(_,_)=>ink);
        var skins=new SpriteTile.GroundSkins(snow,32,32);
        var skin=skins.Fit(0,0);
        check(skin!=null && skin==skins.Fit(16,16) && skin.Cell(8,8).Center>skin.Cell(1,1).Center &&
              skin.Cell(8,8).Center<.5f,"matching winter drifts reuse a shallow mesh");
        var white=Enumerable.Repeat(0xffffffffu,256).ToArray();
        var darkInk=Enumerable.Repeat(0xff408020u,256).ToArray();
        Array.Clear(snow);
        GroundTiers.Snow(snow,32,32,(_,_)=>darkInk);
        check(snow.All(v=>v==0),"a winter palette cannot raise unpainted soil or dark foliage");
        GroundTiers.Snow(snow,32,32,(_,_)=>white);
        check(snow.All(v=>v==6),"unbroken snow has no trenches at any horizontal, vertical or four-way seam");
        Array.Clear(snow);
        uint[]? Paint(int x,int y)=>x<0?null:x==0 && y==0?darkInk:white;
        GroundTiers.Snow(snow,32,32,Paint);
        skins=new(snow,32,32);
        var corner=skins.Fit(0,0)!.Cell(15,15).C;
        check(corner>0 && corner<.375f && corner==skins.Fit(16,0)!.Cell(0,15).D &&
              corner==skins.Fit(0,16)!.Cell(15,0).B && corner==skins.Fit(16,16)!.Cell(0,0).A &&
              snow[24*33]==0 && snow[24*33+1]==6,"four snow meshes share one mixed vertex and seat at a real material boundary");
        var snowCrop=new byte[17*17];
        GroundTiers.Snow(snowCrop,16,16,(x,y)=>Paint(x+1,y+1));
        check(Enumerable.Range(0,snowCrop.Length).All(i=>snowCrop[i]==snow[(16+i/17)*33+16+i%17]),
            "the winter capture halo preserves corner and edge heights after panning");
        const int w=96,h=64;
        var camera=Reconstruction.Game;
        check(GroundRelief.Classify("Maps/fall_outdoorsTileSheet",175,null)==Finish.Turf &&
            GroundRelief.Classify("Maps/winter_outdoorsTileSheet",175,"Grass")==Finish.Snow &&
            GroundRelief.Classify("Maps/summer_beach.xnb",24,null)==Finish.Sand &&
            GroundRelief.Classify("Maps/island_tilesheet_1",39,null)==Finish.Sand &&
            GroundRelief.Classify("Maps/local",1,"Stone")==Finish.Stone &&
            GroundRelief.Classify("Maps/local",175,null)==Finish.Other,
            "outdoor material hints follow seasonal sheets, island sand and native tile types");

        Frame Ground(int origin)
        {
            var tiles=new TileInfo[w*h/256];
            var ink=new uint[w*h];
            var rgb=new byte[w*h*3];
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                int u=x+origin,i=y*w+x;
                var finish=u switch { <32=>Finish.Turf,<64=>Finish.Sand,<80=>Finish.Soil,<96=>Finish.Stone,_=>Finish.Boards };
                tiles[(y/16)*(w/16)+x/16]=new(false,GroundFinish:finish);
                uint c=finish switch
                {
                    Finish.Turf=>u==14?0xff17461e:0xff30953b,
                    Finish.Sand=>u==44 && y==25?0xff6092ac:0xff7acbe5,
                    Finish.Soil=>0xff2682be,
                    _=>y==35?0xff343434:0xff999999
                };
                ink[i]=c;
                rgb[3*i]=(byte)c;rgb[3*i+1]=(byte)(c>>8);rgb[3*i+2]=(byte)(c>>16);
            }
            return new Frame(w,h,rgb,new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
                Array.Empty<Vector2>(),Tiles:tiles,Area:new(origin,48,w,h),Underlay:ink){Reconstruction=camera};
        }

        var frame=Ground(0);
        var scene=new Scene(frame);
        var crop=new Scene(Ground(16));
        Vector3 N(int x,int y)=>camera.Normal(scene.Normal[y*w+x]);
        var blade=Enumerable.Range(1,h-2);
        check(blade.Average(y=>N(13,y).X)>.23f && blade.Average(y=>N(15,y).X)<-.17f &&
            N(43,25).X>.12f && N(45,25).X<-.12f &&
            N(82,34).Y>.25f && N(82,36).Y<-.25f && N(82,38)==Vector3.UnitZ &&
            crop.Normal[34*w+84].Y>.25f && crop.Normal[36*w+84].Y<-.25f,
            "a blade, a single sand mark, paving and board joints light from opposite sides");
        int sand=0,soil=0;
        bool anchored=true;
        for(int y=1;y<h-1;y++)
        for(int x=17;x<w-1;x++)
        {
            anchored&=scene.Normal[y*w+x]==crop.Normal[y*w+x-16];
            if(x is >=48 and <64 && N(x,y).Z<.9998f)sand++;
            if(x is >=64 and <80 && N(x,y).Z<.9998f)soil++;
        }
        check(anchored && sand>800 && soil>800 && N(54,20)!=N(38,20),
            "sparse sand and soil catch raking light without repeating on tile boundaries or shifting with a crop");
        var dark=new Scene(frame with {Rgb=new byte[frame.Rgb.Length]});
        check(scene.Normal.SequenceEqual(dark.Normal) &&
            scene.Normal.All(n=>MathF.Abs(n.Length()-1)<.0001f && camera.Normal(n).Z>.866f) &&
            scene.SurfaceNormal.All(n=>n==Vector3.UnitZ) && scene.Height.All(z=>z==0) &&
            scene.Blockers.All(v=>v==0) && scene.Pick(13,27).Point==new Vector3(13.5f,27.5f,0),
            "ground detail follows the static underlay, stays shallow and leaves depth, contacts and blockers flat");

        var owners=(int[])frame.Owner.Clone();
        var paint=(uint[])frame.Underlay!.Clone();
        for(int y=10;y<20;y++)
        for(int x=84;x<90;x++)
        {
            owners[y*w+x]=1;
            paint[y*w+x]=0xff000000;
        }
        var post=new Scene(frame with {Owner=owners,Underlay=paint,
            Sprites=new[]{frame.Sprites[0],new Sprite(Kind.Prop,84,10,6,10)}});
        check(Enumerable.Range(10,10).All(y=>post.Normal[y*w+83]==Vector3.UnitZ &&
            post.Normal[y*w+90]==Vector3.UnitZ) &&
            post.PaintedNormal(new(85.5f,12.5f,0),Vector3.UnitZ,-1)==Vector3.UnitZ,
            "a dark object does not emboss its silhouette into the path or the floor behind it");

        var p=scene.Pick(13,27).Point;
        float Light(int side,bool normals)
        {
            var options=Options.Default with {Normals=normals,Shadows=false};
            var source=new OrbitLight(scene,default,p+new Vector3(side*20,0,15),null,options);
            return source.Exposure(p,Vector3.UnitZ,-1).X;
        }
        check(Light(1,true)>Light(-1,true)+.15f && Light(1,false)==Light(-1,false) &&
            scene.PaintedNormal(p+new Vector3(0,3,3),Vector3.UnitZ,-1)==Vector3.UnitZ &&
            scene.PaintedNormal(p,Vector3.UnitY,-1)==Vector3.UnitY,
            "lamp incidence uses terrain normals only at the matching surface and respects the normal switch");

        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(48,32,0));
        var pixels=new uint[w*h];
        var mesh=Survey.Prepare(scene);
        var mode=DisplayMode.SurfaceNormals;
        uint Pack(Vector3 v)=>0xff000000u|(uint)v.X|((uint)v.Y<<8)|((uint)v.Z<<16);
        var view=new Survey(w,h,new Orbit(32,48),true,pixels,lens:lens,mesh:mesh,calibration:camera,channel:mode);
        view.Draw(scene);
        int matched=0,mismatch=0;
        for(int i=0;i<pixels.Length;i++)
        {
            if(view.SurfaceAt(i%w,i/w) is not Vector3 hit)continue;
            int x=(int)MathF.Floor(hit.X),y=(int)MathF.Floor(hit.Y-hit.Z);
            if((uint)x>=w || (uint)y>=h)continue;
            if(pixels[i]==Pack(scene.Review(y*w+x,mode)) && pixels[i]==Pack(Scene.EncodeNormal(N(x,y))))matched++;
            else mismatch++;
        }
        check(matched>3000 && mismatch==0,"rotated ground normals and gameplay read the same world texels");
        var original=new Survey(w,h,new Orbit(0,camera.Pitch),false,pixels,lens:lens,mesh:mesh,
            calibration:camera,channel:DisplayMode.Original);
        original.Draw(scene,null,new OrbitLight(scene,default,p+Vector3.UnitZ*24));
        check(pixels.SequenceEqual(frame.Underlay!),"Original keeps every outdoor paint sample without relief or lighting");
    }
}
