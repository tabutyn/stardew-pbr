using System.Numerics;

namespace StardewPBR;

internal enum GrassForm { None, Dense, Frond, Fork, Web }

internal static class GrassArt
{
    internal static GrassForm Frame(int width,int height,int x,int y)
    {
        if(width!=66 || height!=240 || x is not (0 or 15 or 30) || y<0 || y>=height || y%20!=0)
            return GrassForm.None;
        if(y==140)return GrassForm.Web;
        return x switch {0=>GrassForm.Dense,15=>GrassForm.Frond,_=>GrassForm.Fork};
    }

    internal static bool Solid(uint ink,GrassForm form)=>
        form==GrassForm.Web?ink>>24>=51:ink>>24>=128;

    internal static Structure Build(GrassForm form,int width,int height,int left,int top,byte[] mask,bool mirrored)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        switch(form)
        {
            case GrassForm.Dense:
                Blade(4.6f,17.45f,1.45f,5.65f,8.15f,.8f);
                Blade(5.9f,16.35f,3.65f,3.45f,10.8f,.68f);
                Blade(7.45f,17.05f,6.4f,1.4f,12.2f,.78f);
                Blade(8.15f,17.4f,8.75f,2.65f,11.3f,.88f);
                Blade(9.9f,16.75f,11.8f,3.6f,10.65f,.68f);
                Blade(10.45f,17.25f,13.05f,6.4f,8.0f,.81f);
                Leaf(At(7.85f,13.1f,4.05f),At(3.45f,10.05f,6.3f),.82f,.76f);
                Leaf(At(8.55f,12.75f,4.55f),At(12.15f,9.95f,6.0f),.85f,.65f);
                break;
            case GrassForm.Frond:
                Blade(5.3f,17.15f,1.75f,9.2f,5.25f,.86f);
                Blade(6.55f,17.35f,3.15f,5.35f,8.4f,.78f);
                Blade(7.85f,17.15f,8.0f,2.75f,11.6f,.82f);
                Blade(9.1f,16.7f,12.65f,2.4f,11.45f,.86f);
                var joint=At(8.5f,11.4f,5.6f);
                Leaf(joint,At(12.6f,7.2f,8.75f),.82f,.75f);
                Leaf(joint,At(12.75f,11.0f,5.15f),.71f,.58f);
                Leaf(At(6.0f,13.7f,3.1f),At(2.05f,12.25f,3.85f),.76f,.6f);
                break;
            case GrassForm.Fork:
                Blade(5.2f,17.15f,2.3f,8.35f,5.65f,.67f);
                Blade(6.7f,17.35f,4.4f,3.5f,10.1f,.72f);
                Blade(8.0f,17.55f,7.65f,3.05f,11.0f,.9f);
                Blade(9.55f,17.35f,11.0f,4.0f,9.95f,.7f);
                Leaf(At(7.3f,12.1f,4.4f),At(2.8f,10.2f,5.9f),.84f,.62f);
                Leaf(At(8.3f,11.65f,5.25f),At(12.9f,9.4f,6.55f),.92f,.85f);
                Leaf(At(8.45f,13.9f,3.5f),At(12.0f,13.55f,3.45f),.75f,.48f);
                break;
            default:
                Web();
                break;
        }
        if(mirrored)PlantGeometry.Mirror(faces,15-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,physicalStencil:form!=GrassForm.Web);

        void Blade(float x,float row,float tipX,float tipRow,float rise,float breadth)=>
            Leaf(At(x,row,.23f),At(tipX,tipRow,rise),breadth,1.25f);

        void Leaf(Vector3 start,Vector3 end,float breadth,float arch)=>
            PlantGeometry.Blade(faces,start,end,breadth,arch);

        // The cave row is spider silk near the floor. Keep its radial
        // supports narrow and leave the open cells between the strands.
        void Web()
        {
            var hub=At(7.45f,10.2f,.58f);
            var tips=new[]{
                At(2.15f,2.15f,.14f),At(6.35f,3.65f,.62f),At(12.5f,1.8f,.26f),
                At(13.05f,8.35f,.49f),At(13.8f,16.45f,.13f),At(8.0f,17.9f,.37f),
                At(1.25f,17.25f,.19f),At(1.8f,9.25f,.42f)
            };
            for(int i=0;i<tips.Length;i++)
            {
                var a=tips[i];
                var b=tips[(i+1)%tips.Length];
                Strand(hub,a,.26f);
                foreach(float fraction in new[]{.30f,.58f,.82f})
                    Strand(Vector3.Lerp(hub,a,fraction),Vector3.Lerp(hub,b,fraction),.2f);
            }
        }

        void Strand(Vector3 a,Vector3 b,float radius)
        {
            var offset=Vector3.Normalize(Vector3.Cross(b-a,Vector3.UnitZ))*radius;
            var z=Vector3.UnitZ*.09f;
            SpriteProfiles.Quad(faces,a+offset,b+offset,b-offset,a-offset);
            SpriteProfiles.Quad(faces,a-offset-z,b-offset-z,b+offset-z,a+offset-z);
        }
    }
}
