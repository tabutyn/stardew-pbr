using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal static class PetterMotion
{
    internal const int Phases=256;
    const int Left=-6,Bottom=16,Width=30,Height=35;
    static readonly Vector2 pivot=new(8.5f,-4);
    static readonly Vector2 sourcePivot=new(7.5f,15.5f);
    static readonly Vector3 axle=new(8.5f,13,17);

    internal static int Phase(float seconds)
    {
        float angle=-1.5f*seconds;
        float turn=angle/Tau;
        return (int)Round((turn-Floor(turn))*Phases)%Phases;
    }

    internal static PropShape? Fit(ReadOnlySpan<uint> texture,int phase)
    {
        if(texture.Length!=16*32 || (uint)phase>=Phases)return null;
        var orientation=Matrix3x2.CreateRotation(phase*Tau/Phases);
        float cos=orientation.M11,sin=orientation.M12;
        var art=new Cutout(Left+Width/2,Bottom,Width,Height);
        var mask=new byte[Width*Height];
        for(int y=0;y<Height;y++)
        for(int x=0;x<Width;x++)
        {
            var d=new Vector2(Left+x+.5f,Bottom-Height+y+.5f)-pivot;
            int u=(int)Floor(sourcePivot.X+d.X*cos+d.Y*sin);
            int v=(int)Floor(sourcePivot.Y-d.X*sin+d.Y*cos);
            if((uint)u>=16 || (uint)v>=32)continue;
            uint ink=texture[v*16+u];
            if(ink>>24<128)continue;
            mask[y*Width+x]=1;
            art.Paint(Left+x,Bottom-Height+y,ink);
        }
        if(art.Top==0)return null;

        // The double-ended arm rotates around the depth axis. Its hub is
        // fixed in the native projection and sits in front of the housing.
        var faces=new List<Facet>();
        PlantGeometry.Stem(faces,new(-.4f,0,-7.25f),new(.3f,0,8.2f),1.05f,1.15f);
        PlantGeometry.Lobe(faces,Vector3.Zero,new(2.15f,1.5f,1.9f));
        PlantGeometry.Lobe(faces,new(-.78f,0,8.2f),new(2.62f,1.28f,3.0f));
        PlantGeometry.Lobe(faces,new(.46f,0,-8.15f),new(2.65f,1.23f,3.1f));
        Vector3 Rotate(Vector3 p)=>new(p.X*cos+p.Z*sin,p.Y,-p.X*sin+p.Z*cos);
        var center=axle-new Vector3(Left,Bottom,0);
        var world=faces.Select(f=>new Facet(center+Rotate(f.A),center+Rotate(f.B),center+Rotate(f.C),
            Rotate(f.Normal))).ToArray();
        var physical=new Structure(world,Width,Height,5,true);
        var mesh=SpriteSkin.Shape(physical,mask,false,preserveSolid:true,measuredContacts:true);
        var sprite=new Sprite(Kind.Prop,Left,Bottom-Height,Width,Height);
        return new PropShape(art,new Proxy(sprite,Form.Box,Bottom,mesh.Depth,mesh),ownPaint:true);
    }
}
