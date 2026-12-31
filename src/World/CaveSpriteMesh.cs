namespace StardewPBR;

// A tile owns 16x16 quads in the same projected grid as Terrain. The
// common rails are fixed in local coordinates, independent of the room,
// the view and the identity (or silhouette) of any sprite below this one.
internal sealed class CaveSpriteMesh
{
    const int Pitch=17;
    const float Top=MineLobbyArt.WallTop;
    readonly float[] vertices,mass;
    internal CaveCourses.Stamp Stamp {get;}
    internal Rail Shape {get;}
    internal int Course {get;}

    internal int Index {get;}
    internal CaveLantern.Mount? Lantern {get;}
    internal enum Rail { Straight, Rising, Falling, Ceiling, Elevator }

    internal CaveSpriteMesh(CaveCourses.Stamp tile,Rail rail,int row,bool last)
    {
        Stamp=tile;
        Shape=rail;
        Course=row;
        vertices=new float[Pitch*Pitch];
        mass=new float[Pitch*Pitch];
        Index=tile.Index;
        Lantern=CaveLantern.Socket(tile);
        bool ceiling=rail==Rail.Ceiling;
        if(ceiling)Array.Fill(vertices,Top);
        // The two handed wedge sprites advance exactly one tile across
        // their width. The other half of each turn uses ordinary rails.
        for(int x=0;!ceiling && x<=16;x++)
        {
            int phase=rail switch { Rail.Rising=>16-x,Rail.Falling=>x,_=>0 };
            // The elevator occupies the last fourteen units of the
            // 64-pixel stack. Give it an inset lintel instead of carving
            // a hole through the neighbouring tiles after assembly.
            float Height(int y)=>rail==Rail.Elevator?Math.Clamp((50-16*row-y)*.98f,0,Top):
                Math.Clamp((58.5f+phase-16*row-y)*.9f,0,Top);
            float start=Height(0);
            int tip=rail==Rail.Elevator?2:last?tile.Foot[Math.Min(x,15)]:16;
            for(int y=0;y<=16;y++)
                vertices[y*Pitch+x]=last
                    ?Math.Max(start-.98f*y,start*Math.Max(0,tip-y)/Math.Max(1,tip))
                    :Height(y);
        }
        if(tile.Tone==null || rail==Rail.Elevator)return;
        // Extract this tile's own rock lobes, excluding the flame and the
        // detached wood/metal silhouettes. Never borrow an adjacent tile.
        var stone=new CliffReliefField(16,16,(x,y)=>{
            bool beam=tile.Index is 4 or 5 or 6 or 20 or 21 or 22 or 36 or 37 or 38 or 50 or 51 or 52 or 53 or 54;
            if(beam && DungeonArt.Ink(Design.MapDungeonTimber,(tile.Index%16)*16+x,(tile.Index/16)*16+y))
                return (0u,false);
            if(Lantern is { } mount && mount.Painted(x,y))return (0u,false);
            byte tone=tile.Tone[16*y+x];
            return (tone==0 || tone>=185?0u:0xff000000u|tone*0x10101u,false);
        },new());
        // Ceiling joins stay at full height. Carve shallow hollows between
        // the lit crowns inside the tile without moving its outer rail.
        var lobes=CaveBoulders.Lobes(ceiling?Enumerable.Repeat(Top*.5f,vertices.Length).ToArray():vertices,stone,16,16);
        for(int x=1;x<16;x++)
        {
            for(int y=1;y<16;y++)
            {
                int i=Pitch*y+x;
                float blend=Math.Min(1,Math.Min(Math.Min(x,16-x),Math.Min(y,16-y))*.5f);
                if(ceiling)
                {
                    mass[i]=blend*Math.Clamp(lobes[i]*.65f,-.6f,1);
                    vertices[i]=Top-blend*.55f*Math.Clamp(1-lobes[i],0,1);
                    continue;
                }
                mass[i]=lobes[i]*blend*CaveBoulders.Fade(vertices[i]);
                vertices[i]=Math.Clamp(vertices[i]+Math.Clamp(mass[i],-.8f,1.6f),0,Top);
            }
            if(ceiling)continue;
            // Constrain only the interior. Changing the pressure at the
            // foot cannot pull the joint or any higher row down with it.
            for(int y=15;y>0;y--)
            {
                int i=Pitch*y+x;
                float minimum=vertices[x]-.985f*y;
                vertices[i]=Math.Max(minimum,Math.Min(vertices[i],vertices[i+Pitch]+.985f));
            }
        }
    }

    // Two layers sharing one stone have a common physical socket. An
    // overprinted fragment contributes its own rock normals, without
    // tearing holes through the backing at every transparent texel.
    internal CaveSpriteMesh(CaveSpriteMesh support,CaveSpriteMesh overlay)
    {
        Stamp=overlay.Stamp;
        Shape=support.Shape;
        Course=support.Course;
        Index=overlay.Index;
        Lantern=overlay.Lantern;
        vertices=support.vertices;
        mass=overlay.mass;
    }

    internal Terrain.BankCell Cell(int x,int y)
    {
        int i=(y&15)*Pitch+(x&15);
        return new(vertices[i],vertices[i+1],vertices[i+Pitch+1],vertices[i+Pitch]);
    }

    internal void Detail(int x,int y,float[] field,int i,int stride)
    {
        int j=(y&15)*Pitch+(x&15);
        field[i]=mass[j];field[i+1]=mass[j+1];
        field[i+stride]=mass[j+Pitch];field[i+stride+1]=mass[j+Pitch+1];
    }
}
