using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal static class DropGeometry
{
    // A loose stack can be drawn either from its item or from an atlas
    // frame. The two twig tiles and breakable supply boxes are scenery.
    internal static bool Collectible(ForageForm form)=>form is not
        (ForageForm.None or ForageForm.Twig or ForageForm.ForkedTwig or
         ForageForm.IceCrate or ForageForm.LatchedCrate or ForageForm.BoardedCrate);
    internal static bool Collectible(string id)=>Collectible(ForageArt.Item(id));
    // Tidal and wild forage are attached to their native tile until picked.
    // Both review exhibits and regular spawned items follow this rule.
    internal static bool LooseStack(ForageForm form)=>form>ForageForm.ForkedTwig && Collectible(form);
    internal const int Clearance=3;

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
        readonly ChipForm chip;
        readonly Structure?[] profile=new Structure?[2];

        internal Art(uint[] pixels,ForageForm form,ChipForm chip=default)
        {
            this.pixels=pixels;
            this.form=form;
            this.chip=chip;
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
                profile[hand]=chip==ChipForm.None?ForageArt.Build(form,16,16,0,0,full,flip):
                    ResourceChip.Build(chip,full);
            }

            // Scale the original physical form uniformly. Its former
            // projected bottom is row 16. Re-seat the cropped frame at
            // the last painted row before stenciling game-angle contacts.
            var shift=new Vector3(phaseX-left,phaseY+16*scale-bottom,0);
            Vector3 At(Vector3 p)=>p*scale+shift;
            var faces=profile[hand]!.WorldFaces.Select(f=>f with {A=At(f.A),B=At(f.B),C=At(f.C)}).ToList();
            // Several authored icons already have a small painted lift.
            // Measure clearance from their actual low point, once per pose.
            if(chip==ChipForm.None)PlantGeometry.Seat(faces);
            var mesh=PlantGeometry.Stencil(faces,width,height,mask,.125f,separateShadowParts:true);
            if(form==ForageForm.CopperOre)mesh.Mineral=Boulder.OreCopper;
            if(chip!=ChipForm.None && !mesh.NativeContacts)
                mesh=SampleTinyChip(mesh,width,height,mask);
            var material=chip==ChipForm.None?ForageArt.Surface(form):ResourceChip.Surface(chip);
            var sprite=new Sprite(Kind.Prop,left,top,width,height);
            return new PropShape(art,new Proxy(sprite,material,bottom,mesh.Depth,mesh),
                foliage:material==Form.Shrub,ownPaint:true);
        }

        // A chip smaller than a source texel can leave no triangle at the
        // raster center even when its point-sampled art is visible. Seed
        // the painted contact from its shallow crown and keep the original
        // physical facets for all oblique viewing and light rays.
        static Structure SampleTinyChip(Structure physical,int w,int h,byte[] mask)
        {
            int first=Array.IndexOf(mask,(byte)1);
            int x=first%w,y=first/w-h;
            float z=Math.Clamp((physical.Center.Z+physical.Radius.Z)*.55f,.10f,-y-.5f);
            var seed=new List<Facet>(2);
            SpriteProfiles.Quad(seed,ArtCamera.Surface(x,y,z),ArtCamera.Surface(x+1,y,z),
                ArtCamera.Surface(x+1,y+1,z),ArtCamera.Surface(x,y+1,z));
            var guide=new Structure(seed.ToArray(),w,h,physical.RearDepth,true,physical.ForwardDepth,
                physical.WorldFaces,separateShadowParts:true);
            return SpriteSkin.Shape(guide,mask,false,preserveSolid:true,measuredContacts:true,minimumHeight:.125f);
        }
    }
}
