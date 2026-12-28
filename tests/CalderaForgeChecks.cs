using System.Numerics;

namespace StardewPBR;

internal static class CalderaForgeChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(CalderaArt.BuddyBottom(0)==48 && CalderaArt.BuddyBottom(4)==44 &&
            CalderaArt.BuddyBottom(-4)==52 &&
            MathF.Abs(CalderaArt.BuddyBob(500*MathF.PI*.5f,0)-4)<.001f,
            "caldera swimming animation bounds change independently of the native waterline");

        check(CalderaArt.Sheet(@"Maps\Mines\volcano_caldera") &&
            !CalderaArt.Sheet("Maps/Mines/volcano_dungeon") &&
            CalderaArt.Tile(0,1,144) && CalderaArt.Tile(7,4,178) &&
            CalderaArt.Tile(4,0,115) && !CalderaArt.Tile(4,4,175) &&
            !CalderaArt.Tile(3,3,-1),
            "forge paint is anchored to its own stonework and excludes neighboring lava");
        check(new[]{152,161,170,179}.All(index=>CalderaArt.Tile(3,1,index)) &&
            new[]{108,109,110,117}.All(index=>CalderaArt.Tile(4,1,index)) &&
            new[]{123,124,156}.All(index=>CalderaArt.Tile(3,2,index)) &&
            new[]{133,134,157}.All(index=>CalderaArt.Tile(4,2,index)) && !CalderaArt.Tile(4,2,118),
            "every native heat frame uses the same forge volume");
        check(CalderaArt.MoltenTile("Maps/Mines/volcano_dungeon",0,20) &&
            CalderaArt.MoltenTile("Maps/Mines/volcano_dungeon",2,22) &&
            CalderaArt.MoltenTile("Maps/Mines/volcano_caldera",7,7) &&
            !CalderaArt.MoltenTile("Maps/Mines/volcano_caldera",0,16) &&
            !CalderaArt.MoltenTile("Maps/Mines/volcano_dungeon",3,20),
            "animated molten quads and their painted margins are distinct from forge supports");
        const int w=128,h=80;
        check(CalderaArt.LavaFloor("Maps/Mines/volcano_dungeon",320,16) &&
            CalderaArt.LavaFloor("Maps/Mines/volcano_dungeon",370,16) &&
            !CalderaArt.LavaFloor("Maps/Mines/volcano_dungeon",4,16) &&
            !CalderaArt.LavaFloor("Maps/Mines/volcano_dungeon",323,16) &&
            !CalderaArt.LavaFloor("Maps/Mines/volcano_dungeon",320,9) &&
            CalderaArt.CoolingRim("Maps/Mines/volcano_caldera",49) &&
            !CalderaArt.CoolingRim("Maps/Mines/volcano_caldera",28) &&
            ShoreFit.Classify("volcano_caldera",0xff1a37e9)==ShoreFit.Contact.Water &&
            ShoreFit.Classify("volcano_caldera",0xff38588a)==ShoreFit.Contact.Bank &&
            ShoreFit.Classify("volcano_caldera",0)==ShoreFit.Contact.Water,
            "Caldera lava uses the native animated sheet and clear cooling margins while solid rock keeps the bank");
        check(CalderaCrown.Native((x,y)=>(x,y) switch
              {(22,11)=>111,(23,11)=>112,(19,14)=>135,(26,14)=>142,(23,15)=>22,_=>-1}) &&
              !CalderaCrown.Native((_,_)=>22) &&
              CalderaCrown.Tile(22,11,111) && !CalderaCrown.Tile(22,19,115) && !CalderaCrown.Tile(22,17,50) &&
              CalderaCrown.Rise(352,256)==0 && CalderaCrown.Rise(464,256)==0 && CalderaCrown.Rise(352,240)>13 &&
              CalderaCrown.Rise(480,240)>CalderaCrown.Rise(352,240) &&
              Enumerable.Range(161,127).All(y=>CalderaCrown.Rise(352,y-1)-CalderaCrown.Rise(352,y)<1),
            "the carved Caldera rim follows one steep face and returns without folding into lava");
        var mesh=Builder.Make(Design.MapCalderaForge,w,h,57);
        float Z(int x,int row)=>mesh.Hit(x,row,out float z,out _)?z:-1;
        check(Z(64,73)>=0 && Z(64,73)<8 && Z(64,33)>12 &&
            Enumerable.Range(0,48).Max(y=>Z(40,y))>25 && Enumerable.Range(0,48).Max(y=>Z(88,y))>25,
            "the work apron remains below the rear furnace and twin stacks");
        var air=Enumerable.Range(0,w).Where(x=>x<36 || x>92).SelectMany(x=>
            Enumerable.Range(0,mesh.Depth).Where(y=>mesh.Underside(x,y)>3 && mesh.Column(x,y)-mesh.Underside(x,y)>2)
                .Select(y=>(x,y))).ToArray();
        check(air.Any(p=>p.x<36) && air.Any(p=>p.x>92) &&
            mesh.Faces.Any(f=>MathF.Abs(f.Normal.X)>.5f && MathF.Abs(f.Normal.Z)>.3f),
            "the pipe elbows have round normals and leave room for light below both ends");
        var mask=new byte[w*h];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
            if(mesh.Hit(x,y,out _,out _) && !(x is >=62 and <68 && y is >=30 and <35))
                mask[y*w+x]=1;
        var skin=SpriteSkin.Shape(mesh,mask,false);
        check(!skin.Hit(64,32,out _,out _) &&
            Enumerable.Range(0,w*h).All(i=>skin.Hit(i%w,i/w,out _,out _)==(mask[i]!=0)),
            "painted openings remain clear while the forge turns away from the art camera");
    }
}
