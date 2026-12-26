using System.Numerics;
using StardewPBR;

internal static class IslandBridgeChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var span=new SuspensionSpan(16,64,96,16);
        check(span.Matches("loosesprites/suspensionbridge",16,32,96,32,0,0) &&
              span.Matches("loosesprites/suspensionbridge",48,65,16,16,32,32) &&
              !span.Matches("loosesprites/suspensionbridge",49,65,16,16,32,32) &&
              !span.Matches("maps/spring_town",16,32,96,32,0,0),
            "native rope and board passes share one stable bridge anchor");
        var grade=new SuspensionGrade(span,32,16);
        check(grade.Deck(16)==32 && grade.Deck(64)==24 && grade.Deck(112)==16 && grade.Foundation==13,
            "bridge walking elevation is continuous between the two approaches");

        var flat=Builder.Transport(Design.IslandSuspension,96,48);
        var fitted=grade.Fit(flat);
        bool same=true,sloped=false;
        for(int y=0;y<48;y++)
        for(int x=0;x<96;x++)
        {
            bool hit=flat.Hit(x,y,out float a,out var n);
            bool raised=fitted.Hit(x,y,out float b,out var other);
            same&=hit==raised && (!hit || Math.Abs((b-a)-(grade.Deck(16+x+.5f)-16))<.0002f);
            sloped|=hit && raised && n.Z>.999f && other.X>.1f;
        }
        check(same && sloped,"the bridge grade changes the roof normals while keeping exact game-camera registration");

        const int w=144,h=112;
        var tiles=new TileInfo[w/16*(h/16)];
        for(int y=0;y<h/16;y++)
        {
            tiles[y*(w/16)]=new(false,SurfaceZ:32);
            tiles[y*(w/16)+7]=new(false,SurfaceZ:16);
        }
        // Just before the west foot, the game layers rope over a high
        // corner of the landing even when the bank is nearer in 3D.
        tiles[3*(w/16)+1]=new(false,SurfaceZ:64);
        var owner=new int[w*h];
        var sprites=new[]{new Sprite(Kind.Ground,0,0,w,h),
            new Sprite(Kind.Transport,span.Left,span.ArtTop,span.Width,span.ArtHeight,Design:Design.IslandSuspension)};
        for(int y=span.ArtTop;y<span.Bottom;y++)
        for(int x=span.Left;x<span.Right;x++)
            if(flat.Hit(x-span.Left,y-span.ArtTop,out _,out _))owner[y*w+x]=1;
        var frame=new Frame(w,h,new byte[w*h*3],owner,sprites,Array.Empty<Vector2>(),Tiles:tiles)
            {Suspensions=new[]{span}};
        var scene=new Scene(frame);
        float deck=scene.Terrain!.Support(62,71);
        var plank=scene.Pick(62,72);
        check(plank.Owner==1 && Math.Abs(deck-plank.Point.Z)<.001f &&
              scene.Terrain.FloorAt(72*w+62)==0,
            "the same lifted board drives camera hits and walking while the ground underneath remains low");
        var camera=new Survey(w,h,new(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new(64,64,0)),Survey.Prepare(scene));
        camera.Draw(scene);
        var covered=Enumerable.Range(48,16).SelectMany(y=>Enumerable.Range(16,16).Select(x=>(x,y)))
            .Where(p=>owner[p.y*w+p.x]==1 && scene.Pick(p.x,p.y).Point.Z<64).ToArray();
        check(covered.Length>0 && covered.All(p=>camera.SurfaceAt(p.x,p.y) is Vector3 point &&
            Vector3.Distance(point,scene.Pick(p.x,p.y).Point)<.003f),
            "the authored rope coverage wins over the bank when viewed from the game camera");
        int i=(int)(72+plank.Point.Z+.5f)*w+62;
        check(scene.Blocks(i,plank.Point.Z-.3f,-999) && !scene.Blocks(i,8,-999),
            "the suspension deck stops light at the boards and leaves clearance underneath");
    }
}
