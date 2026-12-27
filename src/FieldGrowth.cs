using System.Numerics;

namespace StardewPBR;

internal static class FieldGrowth
{
    internal static Structure GroundFruit(int width,int height,byte[] ink,Func<byte[],Structure> foliage)
    {
        // Measure the painted fruit body in the lower part of the native
        // pose. The leaves above the stem remain separate closed surfaces.
        int left=width,right=0;
        for(int y=height/2;y<height;y++)
        for(int x=0;x<width;x++)
        {
            if(ink[y*width+x]==0)continue;
            left=Math.Min(left,x);
            right=Math.Max(right,x+1);
        }
        if(right-left<4)return foliage(ink);

        float rx=(right-left)*.465f,ry=rx*.73f,rz=rx*.71f;
        float rise=MathF.Sqrt(ry*ry+rz*rz);
        var center=new Vector3((left+right)*.5f,rz-rise,rz);
        var leaves=(byte[])ink.Clone();
        for(int y=0;y<height;y++)
        for(int x=left;x<right;x++)
        {
            float u=(x+.5f-center.X)/rx,v=(y+.5f-height+rise)/rise;
            if(u*u+v*v<=1)leaves[y*width+x]=0;
        }

        var stem=foliage(leaves);
        var faces=new List<Facet>(stem.Faces);
        const int sides=24,rings=10;
        Vector3 Point(int ring,int side)
        {
            float phi=ring*MathF.PI/rings,theta=side*MathF.Tau/sides;
            float r=MathF.Sin(phi);
            return center+new Vector3(rx*r*MathF.Cos(theta),ry*r*MathF.Sin(theta),-rz*MathF.Cos(phi));
        }
        for(int ring=0;ring<rings;ring++)
        for(int side=0;side<sides;side++)
            SpriteProfiles.Quad(faces,Point(ring,side),Point(ring,side+1),
                Point(ring+1,side+1),Point(ring+1,side));

        int forward=(int)MathF.Ceiling(MathF.Max(0,center.Y+ry));
        var template=new Structure(faces.ToArray(),width,height,height,true,forward);
        return SpriteSkin.Shape(template,ink,false,preserveSolid:true,measuredContacts:true);
    }
}
