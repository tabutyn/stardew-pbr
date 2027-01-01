using System.Numerics;

namespace StardewPBR;

// The portrait is a shallow relief in the plane of the dialogue box. Each
// occupied source texel owns two triangles. Adjacent texels share corners.
// All filtering stops at the current expression's source rectangle.
internal sealed class PortraitMesh
{
    internal readonly int X,Y,Width,Height;
    internal readonly float[] Heights;
    internal readonly Vector3[] Normals;
    internal readonly int[] Indices;

    internal PortraitMesh(uint[] pixels,int stride,int x,int y,int width,int height)
    {
        (X,Y,Width,Height)=(x,y,width,height);
        int pitch=width+1;
        Heights=new float[pitch*(height+1)];
        Normals=new Vector3[Heights.Length];
        var indices=new List<int>(6*width*height);
        // Summed area of coverage and premultiplied luminance. The broad
        // scale rounds the silhouette. The finer scales pick up painted
        // features without cutting a trench at every dark outline.
        var integral=new Vector2[Heights.Length];
        for(int v=0;v<height;v++)
        {
            Vector2 sum=default;
            for(int u=0;u<width;u++)
            {
                int a=v*pitch+u;
                uint c=pixels[(y+v)*stride+x+u];
                if(c>>24>=88)
                {
                    sum+=new Vector2((c>>24)/255f,MenuRelief.Brightness(c));
                    indices.Add(a);indices.Add(a+1);indices.Add(a+pitch);
                    indices.Add(a+pitch);indices.Add(a+1);indices.Add(a+pitch+1);
                }
                integral[a+pitch+1]=sum+integral[a+1];
            }
        }
        Indices=indices.ToArray();
        float scale=Math.Min(width,height)/64f;
        int radius=Math.Max(1,(int)MathF.Round(scale));
        Vector2 Box(int u,int v,int r)
        {
            int l=Math.Max(0,u-r),t=Math.Max(0,v-r)*pitch;
            int b=Math.Min(height,v+r)*pitch,h=Math.Min(width,u+r);
            var p=integral[b+h]-integral[b+l]-integral[t+h]+integral[t+l];
            return new(p.X/(4*r*r),p.Y/Math.Max(.001f,p.X));
        }
        for(int v=0;v<=height;v++)
        for(int u=0;u<=width;u++)
        {
            // Blend support over several radii. One square filter creates
            // an artificial straight ridge above the frame's lower edge.
            float body=0;
            for(int r=3;r<=18;r++)body+=Box(u,v,radius*r).X;
            var mid=Box(u,v,radius*5);
            var fine=Box(u,v,radius);
            Heights[v*pitch+u]=scale*(body*.65f+3*mid.Y+.9f*(fine.Y-mid.Y));
        }
        // Sum the area-weighted face normals at each shared corner.
        for(int k=0;k<Indices.Length;k+=3)
        {
            int i=Indices[k],j=Indices[k+1],l=Indices[k+2];
            Vector3 Edge(int n)=>new(n%pitch-i%pitch,n/pitch-i/pitch,Heights[n]-Heights[i]);
            var normal=Vector3.Cross(Edge(j),Edge(l));
            Normals[i]+=normal;Normals[j]+=normal;Normals[l]+=normal;
        }
        for(int i=0;i<Normals.Length;i++)
            if(Normals[i].Z>0)Normals[i]=Vector3.Normalize(Normals[i]);
    }

    // The source UV already identifies the occupied cell. Interpolate its
    // triangle directly, so scaling the UI never coarsens the normal map.
    internal (Vector3 Normal,float Height) Sample(float u,float v)
    {
        u=Math.Clamp(u-X,0,Width);v=Math.Clamp(v-Y,0,Height);
        int x=Math.Min((int)u,Width-1),y=Math.Min((int)v,Height-1),pitch=Width+1;
        float s=u-x,t=v-y;
        int a=y*pitch+x,b=a+1,c=a+pitch;
        if(s+t>1){a=c+1;(b,c)=(c,b);s=1-s;t=1-t;}
        float r=1-s-t;
        var n=r*Normals[a]+s*Normals[b]+t*Normals[c];
        return n.Z>0?(Vector3.Normalize(n),r*Heights[a]+s*Heights[b]+t*Heights[c]):default;
    }
}
