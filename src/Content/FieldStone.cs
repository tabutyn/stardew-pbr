using System.Numerics;

namespace StardewPBR;

internal static class FieldStone
{
    internal static Boulder Crystal(string? id)=>id switch {
        "(O)319"=>Boulder.TallCrystal, "(O)320"=>Boulder.LowCrystal, "(O)321"=>Boulder.CrystalGroup,
        _=>Boulder.None
    };

    internal static Boulder Match(int index,int span)=>(index,span) switch {
        (319,16)=>Boulder.TallCrystal, (320,16)=>Boulder.LowCrystal, (321,16)=>Boulder.CrystalGroup,
        (622,32)=>Boulder.Meteorite, (672,32)=>Boulder.FarmHeap,
        (752 or 756,32)=>Boulder.RoundClump, (754 or 758,32)=>Boulder.ClusterClump,
        _=>Boulder.None
    };

    internal static bool Polished(Boulder form,uint rgba)
    {
        if(form==Boulder.None || rgba>>24==0)return false;
        int r=(byte)rgba,g=(byte)(rgba>>8),b=(byte)(rgba>>16);
        return form switch {
            Boulder.TallCrystal or Boulder.LowCrystal or Boulder.CrystalGroup=>true,
            Boulder.OreRuby=>r>g*2 && b>=g && r>98,
            Boulder.OreTopaz=>r>150 && g>=80 && g>b+54,
            Boulder.OreEmerald=>g>r+29 && g>b+12,
            Boulder.OreAquamarine or Boulder.OreDiamond=>b>r+38 && g>r+16,
            Boulder.OreCopper=>r>g+16 && r>b+32 && r>=115,
            Boulder.OreIron=>g>=175 && b>=r,
            Boulder.OreMussel=>b>r+18 && g>r,
            Boulder.Meteorite=>r>g+64 && b>g+64 && r>=118,
            _=>false
        };
    }

    internal static bool Fits(Boulder form)=>form is Boulder.Meteorite or Boulder.TallCrystal or Boulder.LowCrystal or
        Boulder.CrystalGroup or Boulder.OreDiamond or Boulder.OreRuby or Boulder.OreTopaz or
        Boulder.OreEmerald or Boulder.OreAquamarine or Boulder.OreMussel or Boulder.OreIron or
        Boulder.OreRidge or Boulder.OreSpur or Boulder.OreIcePoint or Boulder.OreIceSplit or
        Boulder.OreDebris or Boulder.OreLow or Boulder.OreGemShell or Boulder.OreBroken;

    // Tip positions in the original, uncropped sheet. Each painted peak
    // bulges towards the eye while its back stays seated in the host rock.
    static (int X,int Row,float Radius,float Lift)[] Tips(Boulder form)=>form switch {
        Boulder.OreDiamond=>new[]{(4,3,2.7f,2.6f),(14,3,2.6f,2.8f),(9,9,3f,3.4f)},
        Boulder.OreRuby=>new[]{(3,4,2.4f,1.9f),(14,5,2f,2.2f),(8,8,2.6f,2.3f)},
        Boulder.OreTopaz=>new[]{(1,4,3.7f,2.9f),(6,2,2f,3.1f),(14,3,3.5f,3.2f),(9,9,2.2f,3.2f)},
        Boulder.OreEmerald=>new[]{(3,3,3.2f,3.6f),(12,3,3.6f,2.7f),(4,10,2.2f,2.1f)},
        Boulder.OreAquamarine=>new[]{(2,4,2.5f,2.4f),(8,3,2.9f,2.9f),(14,5,2.6f,2.4f),
            (6,9,2f,1.75f),(12,12,1.8f,1.7f)},
        Boulder.OreIron=>new[]{(3,3,2.4f,2.1f),(12,3,2.6f,2.7f),(8,6,2.2f,2f),
            (4,9,1.9f,1.85f),(13,10,2f,1.8f)},
        Boulder.LowCrystal=>new[]{(1,10,2.6f,2.25f),(8,2,4f,3.55f),(15,8,2.5f,2.65f)},
        Boulder.CrystalGroup=>new[]{(1,7,2.4f,2.5f),(8,1,4f,2.8f),(14,9,2.7f,2.3f)},
        Boulder.Meteorite=>new[]{(2,1,4f,3.6f),(16,1,4f,3.8f),(30,4,4.2f,3.5f),
            (21,9,3f,3f),(5,18,3f,2.8f),(24,18,3.1f,2.7f),(12,22,3f,2.65f)},
        _=>Array.Empty<(int,int,float,float)>()
    };

    internal static Structure Fit(Structure rock,Boulder form,int left,int top,byte[] ink)
    {
        var tips=Tips(form);
        float scale=form is Boulder.OreRidge or Boulder.OreIcePoint?.55f:1;
        return SpriteSkin.Shape(rock,ink,false,minimumHeight:.16f,compactRuns:true,
            forwardPaint:tips.Length>0?4:0,contour:Relief);

        (float,float) Relief(int x,int y,float z,float rear)
        {
            float rise=0;
            foreach(var tip in tips)
            {
                float dx=Math.Abs(x+left-tip.X),dy=Math.Abs(y+top-tip.Row);
                float d=Math.Max(dx,dy)+.42f*Math.Min(dx,dy);
                rise=Math.Max(rise,tip.Lift*(1-d/tip.Radius));
            }
            float peak=rock.Center.Z+rock.Radius.Z;
            float front=scale*Math.Min(peak,Math.Min(z,rock.Height-y))+rise;
            return (front,Math.Min(scale*rear,Math.Max(0,front-.22f)));
        }
    }

    internal static bool Authored(Boulder model)=>model>=Boulder.Meteorite;

    internal static Structure Build(Boulder model,int width,int height,int left,int top,byte[] ink,bool mirrored)
    {
        // Reflect the final triangles, including their diagonals. Rebuilding
        // a mirrored stencil with the same diagonal changes shadow heights.
        if(mirrored && Fits(model))
        {
            var mask=(byte[])ink.Clone();
            for(int y=0;y<height;y++)Array.Reverse(mask,y*width,width);
            var shape=Build(model,width,height,(model==Boulder.Meteorite?32:16)-left-width,top,mask,false);
            var reflected=shape.Faces.ToList();
            PlantGeometry.Mirror(reflected,width);
            return new Structure(reflected.ToArray(),width,height,shape.RearDepth,true,shape.ForwardDepth,
                separateShadowParts:true){NativeContacts=true};
        }
        if(OreGeometry.Model(model))return OreGeometry.Build(model,width,height,left,top,ink,mirrored);
        var faces=new List<Facet>();
        int span=model>=Boulder.TallCrystal?16:32;
        float X(float x)=>(mirrored?span-x:x)-left;
        switch(model)
        {
            case Boulder.TallCrystal:
                Rings(ArtCamera.Surface(X(7.3f),11.8f-top-height,0),6.4f,4.7f,6,
                    (0,.96f),(1.65f,1),(7.8f,1),(10.5f,.32f),(11.2f,.065f));
                break;
            case Boulder.LowCrystal:
                Stone(7.9f,13.2f,7.1f,3.65f,5.2f);
                Crystal(8.25f,11.65f,4.95f,3.4f,.8f,9.0f);
                Crystal(2.8f,13.0f,2.35f,2.3f,0,3.8f);
                Crystal(13.3f,13.1f,2.5f,2.2f,0,4.15f);
                break;
            case Boulder.CrystalGroup:
                Stone(7.9f,13.2f,7.8f,3.65f,4.2f);
                Crystal(8.1f,11.2f,4.7f,3.5f,.7f,10.6f);
                Crystal(2.9f,12.95f,2.8f,2.65f,0,5.25f);
                Crystal(13.15f,13.0f,2.65f,2.55f,0,5.15f);
                break;
            case Boulder.Meteorite:
                Stone(16,22.65f,14.9f,9.6f,16.3f);
                Spur(7.0f,8.0f,10,2.25f,2.1f,1.4f,14.9f);
                Spur(16,8.0f,13.4f,2.6f,16.5f,1.1f,19);
                Spur(25.2f,10.8f,10.5f,2.3f,30.3f,3.8f,13.5f);
                Spur(21.25f,12.85f,13.4f,2.65f,22.25f,10.7f,16.9f);
                Spur(5.2f,20.3f,6.5f,2.0f,2.8f,17.2f,9.9f);
                Spur(23.5f,22.5f,7.5f,2.15f,24.0f,19.75f,9.7f);
                Spur(11,25.8f,5.1f,2.15f,10.45f,23.5f,8.8f);
                break;
            case Boulder.FarmHeap:
                Stone(16,23.0f,15.35f,8.7f,10.6f);
                Stone(6.1f,14.2f,5.85f,4.4f,9.3f);
                Stone(16.1f,12.65f,7.35f,4.75f,11.15f);
                Stone(24.7f,14.95f,6.75f,4.55f,11.6f);
                Stone(27.2f,20.75f,4.7f,5.55f,10.2f);
                Stone(13.4f,19.7f,6.3f,5.85f,12.1f);
                Stone(7.35f,25.5f,6.55f,5.25f,9.65f);
                Stone(22.2f,26.1f,8.55f,5.45f,11.3f);
                break;
            case Boulder.RoundClump:
                Stone(15.8f,22.1f,15.5f,9.85f,11.65f);
                Stone(10.9f,16.5f,10.1f,6.35f,13.45f);
                Stone(23.6f,18.3f,8.3f,5.75f,12.15f);
                Stone(12.4f,24.05f,10.35f,6.65f,10.3f);
                Stone(22.7f,26.45f,8.15f,5.55f,9.8f);
                break;
            case Boulder.ClusterClump:
                Stone(16.1f,23.0f,15.65f,8.9f,9.65f);
                Stone(10.15f,18.2f,9.4f,6.95f,16.4f);
                Stone(23.1f,16.0f,8.6f,6.1f,14.6f);
                Stone(25.9f,23.75f,6.05f,6.15f,9.7f);
                Stone(14.0f,26.15f,9.55f,5.75f,12.0f);
                Stone(5.35f,25.1f,5.15f,5.75f,8.3f);
                break;
        }
        int behind=(int)MathF.Ceiling(-faces.Min(f=>MathF.Min(f.A.Y,MathF.Min(f.B.Y,f.C.Y))));
        int ahead=(int)MathF.Ceiling(MathF.Max(0,faces.Max(f=>MathF.Max(f.A.Y,MathF.Max(f.B.Y,f.C.Y)))));
        var physical=new Structure(faces.ToArray(),width,height,behind,true,ahead,separateShadowParts:true);
        return Fits(model)?Fit(physical,model,left,top,ink):
            SpriteSkin.Shape(physical,ink,false,preserveSolid:true,measuredContacts:true);

        // Each rounded boulder has a low broad foot, curved shoulders
        // and a smaller crown rather than a slab between bright lobes.
        void Stone(float x,float row,float rx,float ry,float h)
        {
            Rings(ArtCamera.Surface(X(x),row-top-height,0),rx,ry,12,
                (0,.71f),(h*.17f,.96f),(h*.43f,1),(h*.73f,.87f),(h*.95f,.59f),(h,.34f));
        }

        // Prisms have broad flat side faces and a short pointed crown.
        // The side shares an aligned ring along its full height.
        void Crystal(float x,float row,float rx,float ry,float z,float h)
        {
            Rings(ArtCamera.Surface(X(x),row-top-height,z),rx,ry,6,
                (0,.73f),(h*.21f,1),(h*.72f,1),(h*.96f,.37f),(h,.06f));
        }

        void Spur(float x,float row,float z,float radius,float tipX,float tipRow,float tipZ)
        {
            var root=ArtCamera.Surface(X(x),row-top-height,z);
            var tip=ArtCamera.Surface(X(tipX),tipRow-top-height,tipZ);
            var axis=Vector3.Normalize(tip-root);
            var side=Vector3.Normalize(Vector3.Cross(Vector3.UnitZ,axis));
            Prism(root,side,Vector3.Cross(axis,side),axis,radius,radius,6,
                (0,.84f),(Vector3.Distance(root,tip)*.58f,1),(Vector3.Distance(root,tip),.21f));
        }

        void Rings(Vector3 center,float rx,float ry,int count,params (float Z,float Radius)[] rings)=>
            Prism(center,Vector3.UnitX,Vector3.UnitY,Vector3.UnitZ,rx,ry,count,rings);

        void Prism(Vector3 center,Vector3 u,Vector3 v,Vector3 axis,float rx,float ry,int count,
            params (float Z,float Radius)[] rings)
        {
            Vector3 Point(int ring,int side)
            {
                var (z,r)=rings[ring];
                float a=side*MathF.Tau/count;
                return center+u*(rx*r*MathF.Cos(a))+v*(ry*r*MathF.Sin(a))+axis*z;
            }
            int last=rings.Length-1;
            for(int side=0;side<count;side++)
            {
                SpriteProfiles.Quad(faces,center,Point(0,side+1),Point(0,side),center);
                for(int ring=1;ring<rings.Length;ring++)
                    SpriteProfiles.Quad(faces,Point(ring-1,side),Point(ring-1,side+1),
                        Point(ring,side+1),Point(ring,side));
                var cap=center+axis*rings[last].Z;
                SpriteProfiles.Quad(faces,cap,Point(last,side),Point(last,side+1),cap);
            }
        }
    }
}
