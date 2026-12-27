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

    internal static bool Authored(Boulder model)=>model>=Boulder.Meteorite;

    internal static Structure Build(Boulder model,int width,int height,int left,int top,byte[] ink,bool mirrored)
    {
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
        return SpriteSkin.Shape(physical,ink,false,preserveSolid:true,measuredContacts:true);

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
