using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal static class DropGeometry
{
    internal readonly record struct Projection(int Left,int Top,float PhaseX,float PhaseY,float Scale,int Rise,bool Flip);

    internal static Projection Project(float x,float y,int restY,float scale,bool menu,bool flip,
        int viewportX,int viewportY,int originX,int originY)
    {
        // GameLocation.drawDebris snaps after subtracting the viewport.
        // Item instances go through drawInMenu, which centers the frame.
        (int Pixel,float Phase) Axis(float p,int viewport)
        {
            int snapped=viewport+(int)(p+(menu?32:0)-viewport);
            float relative=(snapped&3)*.25f+(menu?8-8*scale:0);
            int pixel=(int)Floor(relative);
            return ((snapped>>2)+pixel,relative-pixel);
        }
        var (col,phaseX)=Axis(x,viewportX);
        var (row,phaseY)=Axis(y,viewportY);
        return new(col-originX,row-originY,phaseX,phaseY,scale,Math.Max(0,(int)Round((restY-y)*.25f)),flip);
    }

    internal sealed class Art
    {
        readonly uint[] pixels;
        readonly ForageForm form;
        readonly Structure?[] profile=new Structure?[2];

        internal Art(uint[] pixels,ForageForm form)
        {
            this.pixels=pixels;
            this.form=form;
        }

        bool Solid(uint color)=>ForageArt.Solid(form,(byte)(color>>24));

        internal PropShape? Fit(float scale,float phaseX,float phaseY,bool flip)
        {
            // Native quality steps are tenths and the snapped screen
            // phase is a quarter texel. Twentieths preserve exact point
            // sample boundaries when the whole camera scrolls.
            const int unit=20;
            int step=(int)Round(scale*unit),startX=(int)Round(phaseX*unit),startY=(int)Round(phaseY*unit);
            int w=(16*step+startX+unit-1)/unit,h=(16*step+startY+unit-1)/unit;
            var image=new uint[w*h];
            int left=w,right=0,top=h,bottom=0;
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                int col=x*unit+unit/2-startX,row=y*unit+unit/2-startY;
                if(col<0 || row<0)continue;
                int u=col/step,v=row/step;
                if(u>=16 || v>=16)continue;
                uint color=pixels[v*16+(flip?15-u:u)];
                if(!Solid(color))continue;
                image[y*w+x]=color;
                left=Math.Min(left,x);right=Math.Max(right,x+1);
                top=Math.Min(top,y);bottom=Math.Max(bottom,y+1);
            }
            if(left>=right)return null;

            int width=right-left,height=bottom-top;
            var art=new Cutout(left+width/2,bottom,width,height);
            var mask=new byte[width*height];
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
            {
                uint ink=image[y*w+x];
                if(ink==0)continue;
                art.Paint(x,y,ink);
                mask[(y-top)*width+x-left]=1;
            }

            int hand=flip?1:0;
            if(profile[hand]==null)
            {
                var full=new byte[256];
                for(int y=0;y<16;y++)
                for(int x=0;x<16;x++)
                    if(Solid(pixels[y*16+(flip?15-x:x)]))full[y*16+x]=1;
                profile[hand]=ForageArt.Build(form,16,16,0,0,full,flip);
            }

            // Scale the original physical form uniformly. Its former
            // projected bottom is row 16. Re-seat the cropped frame at
            // the last painted row before stenciling game-angle contacts.
            var shift=new Vector3(phaseX-left,phaseY+16*scale-bottom,0);
            Vector3 At(Vector3 p)=>p*scale+shift;
            var faces=profile[hand]!.WorldFaces.Select(f=>f with {A=At(f.A),B=At(f.B),C=At(f.C)}).ToList();
            var mesh=PlantGeometry.Stencil(faces,width,height,mask,.125f,separateShadowParts:true);
            var material=ForageArt.Surface(form);
            var sprite=new Sprite(Kind.Prop,left,top,width,height);
            return new PropShape(art,new Proxy(sprite,material,bottom,mesh.Depth,mesh),
                foliage:material==Form.Shrub,ownPaint:true);
        }
    }
}
