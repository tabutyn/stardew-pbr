using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal enum TeaForm { None, Shoot, Young, Mature, Flush, Dormant }

internal static class TeaBush
{
    internal static TeaForm Frame(int x,int y,int width,int height)
    {
        if(width!=16 || height!=32 || x<0 || x>=128 || x%16!=0 || y is not (256 or 288))return TeaForm.None;
        if(y==288 && x>=64)return TeaForm.Dormant;
        return (x/16%4) switch {0=>TeaForm.Shoot,1=>TeaForm.Young,2=>TeaForm.Mature,_=>TeaForm.Flush};
    }

    internal static PropShape? Fit(TeaForm form,ReadOnlySpan<uint> pixels,bool mirror)
    {
        if(form==TeaForm.None || pixels.Length!=16*32)return null;
        int left=16,right=0,top=32,bottom=0;
        for(int y=0;y<32;y++)
        for(int x=0;x<16;x++)
        {
            if(pixels[y*16+(mirror?15-x:x)]>>24<128)continue;
            left=Math.Min(left,x);
            right=Math.Max(right,x+1);
            top=Math.Min(top,y);
            bottom=Math.Max(bottom,y+1);
        }
        if(right-left<2 || bottom-top<3)return null;
        int w=right-left,h=bottom-top;
        var art=new Cutout(left+w/2,bottom,w,h);
        var mask=new byte[w*h];
        for(int y=top;y<bottom;y++)
        for(int x=left;x<right;x++)
        {
            uint rgba=pixels[y*16+(mirror?15-x:x)];
            if(rgba>>24<128)continue;
            mask[(y-top)*w+x-left]=1;
            art.Paint(x,y,rgba);
        }
        var model=Build(form,w,h,mask,mirror);
        return new(art,new Proxy(new Sprite(Kind.Plant,left,top,w,h),Form.Shrub,bottom,model.Depth,model));
    }

    internal static Structure Build(TeaForm form,int width,int height,byte[] mask,bool mirrored)
    {
        // Locate the bark at the real bottom of each painted growth frame.
        int first=width,last=0;
        for(int y=height-1;y>=Math.Max(0,height-3) && last==0;y--)
        for(int x=0;x<width;x++)
        {
            if(mask[y*width+x]==0)continue;
            first=Math.Min(first,x);
            last=Math.Max(last,x+1);
        }
        float rootX=last>first?(first+last)*.5f:width*.5f;
        var faces=new List<Facet>();
        var root=new Vector3(rootX,-1.8f,0);
        var fork=At(.5f,.70f,.24f);
        Stem(root,fork,.11f*width,.087f*width);

        if(form==TeaForm.Dormant)
        {
            // Snow follows two thin forks. Leave the open middle between
            // the branches, including when looking down from above.
            var left=At(.21f,.46f,.42f);
            var right=At(.72f,.40f,.46f);
            Stem(fork,left,.087f*width,.069f*width);
            Stem(fork,right,.088f*width,.063f*width);
            Stem(left,At(.09f,.28f,.56f),.071f*width,.045f*width);
            Stem(right,At(.86f,.22f,.64f),.065f*width,.042f*width);
            Stem(right,At(.61f,.12f,.72f),.063f*width,.036f*width);
        }
        else
        {
            float leafWidth=form==TeaForm.Shoot?.23f:.28f;
            var left=At(.28f,.49f,.40f);
            var right=At(.71f,.43f,.44f);
            Stem(fork,left,.077f*width,.044f*width);
            Stem(fork,right,.075f*width,.043f*width);
            Leaves(left,leafWidth,.18f,.17f);
            Leaves(right,leafWidth,.18f,.18f);
            Leaves(At(.52f,.32f,.55f),.27f,.17f,.19f);
            if(form is TeaForm.Mature or TeaForm.Flush)
            {
                // The crown is built around the woody stem, with a lower
                // front spray and rear foliage visible in rotated views.
                Leaves(At(.47f,.60f,.35f),.29f,.23f,.16f);
                Leaves(At(.60f,.44f,.26f),.25f,.16f,.16f);
            }
            if(form==TeaForm.Flush)
            {
                var tip=At(.51f,.16f,.72f);
                Stem(At(.52f,.37f,.56f),tip,.052f*width,.032f*width);
                Leaves(tip,.19f,.11f,.12f);
            }
        }

        int back=Math.Max(1,(int)Ceiling(-faces.Min(f=>Min(f.A.Y,Min(f.B.Y,f.C.Y)))));
        int front=Math.Max(0,(int)Ceiling(faces.Max(f=>Max(f.A.Y,Max(f.B.Y,f.C.Y)))));
        return SpriteSkin.Shape(new Structure(faces.ToArray(),width,height,back,true,front),mask,false,
            preserveSolid:true,measuredContacts:true);

        Vector3 At(float x,float row,float z)=>
            ArtCamera.Surface((mirrored?1-x:x)*width,(row-1)*height,z*height);

        void Stem(Vector3 start,Vector3 end,float baseRadius,float tipRadius)
        {
            const int sides=10;
            Vector3 Point(Vector3 center,float radius,int i)
            {
                float angle=i*Tau/sides;
                return center+new Vector3(Cos(angle)*radius,Sin(angle)*radius,0);
            }
            for(int i=0;i<sides;i++)
            {
                var a=Point(start,baseRadius,i);
                var b=Point(start,baseRadius,i+1);
                var c=Point(end,tipRadius,i+1);
                var d=Point(end,tipRadius,i);
                SpriteProfiles.Quad(faces,a,b,c,d);
                faces.Add(new(start,b,a,-Vector3.UnitZ));
                faces.Add(new(end,d,c,Vector3.UnitZ));
            }
        }

        void Leaves(Vector3 center,float x,float y,float z)
        {
            const int rings=5,sides=10;
            var radii=new Vector3(x*width,y*width,z*height);
            Vector3 Point(int ring,int side)
            {
                float phi=ring*PI/rings,theta=side*Tau/sides;
                return center+radii*new Vector3(Sin(phi)*Cos(theta),Sin(phi)*Sin(theta),-Cos(phi));
            }
            for(int ring=0;ring<rings;ring++)
            for(int i=0;i<sides;i++)
                SpriteProfiles.Quad(faces,Point(ring,i),Point(ring,i+1),Point(ring+1,i+1),Point(ring+1,i));
        }
    }
}
