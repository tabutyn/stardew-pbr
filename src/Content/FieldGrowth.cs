using System.Numerics;
using static StardewPBR.PlantGeometry;
using CropForm=StardewPBR.SpriteProfiles.CropForm;

namespace StardewPBR;

internal static class FieldGrowth
{
    // A radian/64 shifts the top by less than half a source pixel.
    // Keep finite pose keys so frames can be shared across a whole field.
    internal const int Pad=10;
    internal static int Sway(float angle)=>(int)MathF.Round(Math.Clamp(angle,-.375f,.375f)*64);

    // The two arms make the painted bounds asymmetric. Track the seven
    // pixel stem at x=8.5 in the untrimmed frame, including the walk sway
    // about (8,24) and the final horizontal flip in PropShape.CropPose.
    internal readonly record struct CactusAxis(float Center,float Slope)
    {
        internal static CactusAxis From(SpriteProfiles.Stamp stamp,Sprite s)
        {
            float angle=stamp.CropSway/64f,slope=MathF.Tan(angle);
            float cx=stamp.Left+stamp.W*.5f+(stamp.Mirrored?-.5f:.5f)/MathF.Cos(angle);
            float pivot=stamp.Top+stamp.H*.5f+8;
            return new(cx-s.X+(pivot-s.Y)*slope,slope);
        }

        // Intersect the art ray with a vertical cylinder and its spherical
        // cap. Both sides share the original cutout, so the flower, spines
        // and arms keep their own thin relief outside the round core.
        internal (float Front,float Back) Section(int x,int y,int height,float edge)
        {
            const float r=3.5f;
            float u=x-(Center-y*Slope);
            float half=MathF.Sqrt(MathF.Max(0,r*r-u*u));
            float middle=height-y-r;
            // The flower extends beyond the green crown on the ripe frame.
            float shoulder=MathF.Min(height,23)-r-MathF.Sqrt(2)*r;
            float above=middle-shoulder;
            float near=half,far=-half;
            if(above > -half)
            {
                // t is measured from the stem axis along Y. The same step
                // advances Z, so the cap satisfies t² + (above+t)² = half².
                float root=MathF.Sqrt(MathF.Max(0,2*half*half-above*above));
                near=(root-above)*.5f;
                if(above>half)far=(-root-above)*.5f;
            }
            float center=middle+(near+far)*.5f;
            float depth=MathF.Max((near-far)*.5f,MathF.Min(1.35f,.38f+.42f*edge));
            return (MathF.Max(0,center+depth),MathF.Max(0,center-depth));
        }
    }

    internal static bool Sculpted(CropForm form)=>form is CropForm.Curd or CropForm.Broccoli
        or CropForm.Melon or CropForm.Pumpkin or CropForm.Powdermelon or CropForm.Squash or CropForm.GrapeFrame;

    // Coordinates are measured in the opaque bounds of the mature frame.
    // Build the round parts first, then trim the complete shadow caster to
    // the same alpha holes as the native camera, including mirrored crops.
    internal static Structure Build(int w,int h,byte[] ink,CropForm form,bool flip,Func<CropForm,Structure> foliage)
    {
        if(w<4 || h<6)return foliage(CropForm.Upright);
        float x=w*.5f;
        var faces=new List<Facet>();
        void Crown(Vector3 root,float spread,float rise)
        {
            for(int i=0;i<7;i++)
            {
                float a=i*MathF.Tau/7;
                Blade(faces,root,root+new Vector3(spread*MathF.Cos(a),spread*.7f*MathF.Sin(a),rise),
                    spread*.32f,spread*.17f);
            }
        }
        switch(form)
        {
            case CropForm.GrapeFrame:
                faces.AddRange(foliage(form).Faces);
                Stem(faces,new(x,-2,0),new(x,-2,h-2),1.25f,2);
                break;
            case CropForm.Curd:
                Crown(new(x,-5,.3f),x*.95f,3.1f);
                Lobe(faces,new(x,-3.5f,h*.34f),new(w*.226f,3,2.9f));
                break;
            case CropForm.Broccoli:
                Stem(faces,new(x,-1,0),new(x,-1,h*.66f),1,1.45f);
                Lobe(faces,new(x,-1,h*.65f),new(w*.43f,4.2f,h*.28f));
                Crown(new(x,-1,h*.36f),x*.92f,2);
                break;
            case CropForm.Squash:
                Stem(faces,new(x,-1,0),new(x,-1,h*.65f),1,1.35f);
                Crown(new(x,-1,h*.47f),x*.92f,3.2f);
                Lobe(faces,new(x-2,1.4f,h*.51f),new(3,2.4f,2.6f));
                Stem(faces,new(x-2,1.4f,h*.51f),new(x+4,1.2f,h*.76f),2.45f,1.1f);
                Blade(faces,new(x,1,h*.51f),new(x-3,5,5),2.5f,1.2f);
                Blade(faces,new(x,1,h*.51f),new(x+6,4,7),2.2f,1.4f);
                break;
            default:
                bool pumpkin=form==CropForm.Pumpkin;
                float rz=pumpkin?w*.398f:form==CropForm.Melon?w*.46f:w*.34f;
                float ry=pumpkin?w*.33f:w*.30f;
                float depth=rz-MathF.Sqrt(ry*ry+rz*rz);
                Lobe(faces,new(x,depth,rz),new(x*.99f,ry,rz));
                if(pumpkin)
                {
                    Stem(faces,new(x,depth,rz*1.8f),new(x-2,depth,rz*2+2.5f),1.35f,.85f);
                    Blade(faces,new(x,depth,rz*1.96f),new(x+6,depth+.6f,rz*2+2),2,1);
                }
                else Crown(new(x,depth,rz*1.89f),x*.82f,MathF.Max(1,h+depth-2*rz-2));
                break;
        }
        if(flip && form!=CropForm.GrapeFrame)Mirror(faces,w);
        int rear=(int)MathF.Ceiling(-faces.Min(f=>f.A.Y))+1,front=(int)MathF.Ceiling(faces.Max(f=>f.A.Y))+1;
        return SpriteSkin.Shape(new Structure(faces.ToArray(),w,h,rear,true,front),ink,false,
            measuredContacts:true,forwardPaint:front,compactRuns:true,contour:SeatBottom);

        (float,float) SeatBottom(int u,int v,float near,float far)
        {
            float contact=Math.Clamp((h-v)*.5f,0,1);
            return (near*contact,far*contact);
        }
    }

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
