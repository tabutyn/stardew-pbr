using System.Numerics;

namespace StardewPBR;

internal static class ArchitecturalReliefChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const int w=80,h=112,front=48;
        var world=new WorldGeometry();
        var sprites=new List<Sprite>{new(Kind.Ground,0,0,w,h)};
        for(int dy=1;dy>=0;dy--)
        for(int dx=1;dx<=4;dx++)
        {
            int col=dx%4;
            world.RoomParts[sprites.Count]=new(RoomSprite.Get(new("walls_and_floors",16,dy*16)),col,1+dy,"Back",new(8,16,72,48));
            sprites.Add(new(Kind.Prop,8+col*16,16+dy*16,16,16,Design:Design.RoomWall,Level:(1-dy)*16));
        }
        var owners=new int[w*h];
        var rgb=new byte[w*h*3];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(y>=16 && y<front && x>=8 && x<72)owners[i]=(y<32?4:0)+((x-8)/16+3)%4+1;
            // The plank seam continues across wall and floor. A separate
            // horizontal joint checks the change of tangent at the foot.
            rgb[i*3]=(byte)(x==32 || y==28 || y==80?40:165);
            rgb[i*3+1]=30;
            rgb[i*3+2]=24;
        }
        var frame=new Frame(w,h,rgb,owners,sprites.ToArray(),Array.Empty<Vector2>())
            {World=world,Indoors=true,Reconstruction=Reconstruction.Game};
        var room=new Scene(frame);
        var flat=new Scene(frame with {Rgb=new byte[rgb.Length]});
        var camera=frame.Reconstruction;
        Vector3 N(int x,int y)=>camera.Normal(room.Normal[y*w+x]);
        check(N(31,36).X>.18f && N(33,36).X<-.18f && N(31,68).X>.18f && N(33,68).X<-.18f,
            "one-pixel red board joints have opposing bevels on the wall and floor");
        check(N(40,27).Z<-.18f && N(40,29).Z>.18f && N(40,79).Y>.18f && N(40,81).Y<-.18f,
            "horizontal sprite grooves tilt along the wall vertically and along the boards in plan");
        check(Enumerable.Range(0,owners.Length).All(i=>Vector3.Dot(camera.Normal(room.Normal[i]),
              camera.Normal(room.SurfaceNormal[i]))>=.866f) && N(40,36)==Vector3.UnitY,
            "architectural normals stay within thirty degrees and uniform paint stays flat");
        check(room.SurfaceNormal.SequenceEqual(flat.SurfaceNormal) && room.Height.SequenceEqual(flat.Height) &&
            room.Blockers.SequenceEqual(flat.Blockers) && room.Pick(31,36)==flat.Pick(31,36) &&
            room.LanternTarget(room.Pick(31,36))==flat.LanternTarget(flat.Pick(31,36)),
            "painted grooves never move cursor contacts, heights or shadow casters");
        Vector3 p=room.Pick(31,36).Point;
        check(room.PaintedNormal(p,Vector3.UnitY,1)==room.Normal[36*w+31] &&
            room.PaintedNormal(p,-Vector3.UnitY,1)==-Vector3.UnitY &&
            room.PaintedNormal(p-new Vector3(0,4,4),Vector3.UnitY,1)==Vector3.UnitY &&
            room.PaintedNormal(new(31.5f,36.5f,0),Vector3.UnitZ,-1)==Vector3.UnitZ &&
            room.PaintedNormal(p,Vector3.UnitY,-3)==Vector3.UnitY,
            "backs, deeper layers, covered floors and passing actors cannot borrow the wall normal");
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(40,48,0));
        var pixels=new uint[w*h];
        var mesh=Survey.Prepare(room);
        var mode=DisplayMode.SurfaceNormals;
        var native=new Survey(w,h,new Orbit(0,camera.Pitch),true,pixels,lens:lens,mesh:mesh,calibration:camera,channel:mode);
        native.Draw(room);
        uint Pack(Vector3 v)=>0xff000000u|(uint)v.X|((uint)v.Y<<8)|((uint)v.Z<<16);
        check(new[]{36*w+31,36*w+33,68*w+31,68*w+33}.All(i=>pixels[i]==Pack(room.Review(i,mode)) &&
            pixels[i]==Pack(Scene.EncodeNormal(camera.Normal(room.Normal[i])))),
            "normal inspection at game pitch matches the lighting map on both surfaces");
        var original=new Survey(w,h,new Orbit(0,camera.Pitch),false,pixels,lens:lens,mesh:mesh,
            calibration:camera,channel:DisplayMode.Original);
        original.Draw(room,null,new OrbitLight(room,Sky.Interior,p+Vector3.UnitY*20));
        check(new[]{36*w+31,36*w+33,68*w+31,68*w+33}.All(i=>pixels[i]==OrbitArt.Rgb(frame,i)),
            "Original shows the actual sprite with no directional tint baked in from its normals");
        var view=new Survey(w,h,new Orbit(28,35),true,pixels,lens:lens,mesh:mesh,calibration:camera,channel:mode);
        view.Draw(room);
        int painted=0;
        for(int i=0;i<pixels.Length;i++)
        {
            if(view.SurfaceAt(i%w,i/w) is not Vector3 pos)continue;
            int x=(int)MathF.Floor(pos.X),y=(int)MathF.Floor(pos.Y-pos.Z);
            if(x is not (31 or 33) || y is <19 or >44 || MathF.Abs(pos.Y-front)>.001f)continue;
            if(pixels[i]==Pack(room.Review(y*w+x,mode)))painted++;
        }
        check(painted>20,"rotating the lens keeps painted normals in world space at the same texels");
        float Light(int side,bool detail)
        {
            var o=Options.Default with {Normals=detail,Shadows=false};
            var source=new OrbitLight(room,default,p+new Vector3(side*20,12,0),null,o);
            return source.Exposure(p,Vector3.UnitY,1).X;
        }
        check(Light(1,true)>Light(-1,true)+.15f && Light(1,false)==Light(-1,false),
            "a moving point light picks out the painted joint only when the normal map is enabled");
        var changed=(byte[])rgb.Clone();
        for(int y=16;y<front;y++)changed[(y*w+7)*3]=255;
        var outside=new Scene(frame with {Rgb=changed});
        check(Enumerable.Range(16,32).All(y=>room.Normal[y*w+8]==outside.Normal[y*w+8]),
            "pixels outside the wall sprite cannot emboss its outer edge");
    }
}
