using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal static class GroundMaterials
{
    internal static bool Timber(ForageForm form)=>form is ForageForm.Twig or ForageForm.ForkedTwig or
        ForageForm.Driftwood or ForageForm.Wood or ForageForm.Hardwood;

    internal static Structure Build(ForageForm form,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);

        switch(form)
        {
            case ForageForm.Twig:
            case ForageForm.ForkedTwig:
                Twig();break;
            case ForageForm.Driftwood:
                Driftwood();break;
            case ForageForm.Wood:
                Wood(false);break;
            case ForageForm.Hardwood:
                Wood(true);break;
            case ForageForm.Sap:
                Sap();break;
            case ForageForm.Clay:
                Clay();break;
        }
        if(mirror^(form==ForageForm.ForkedTwig))PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true,
            physicalStencil:form is ForageForm.Twig or ForageForm.ForkedTwig or ForageForm.Clay or ForageForm.Sap,
            floatHeight:form==ForageForm.Sap?.85f:0);

        void Twig()
        {
            var toe=At(3.3f,13.6f,.84f);
            var split=At(8.4f,8.05f,1.25f);
            Round(toe,split,1.06f,1.25f,8);
            Round(split,At(13.65f,3.85f,1.36f),1.35f,.85f,8);
            var elbow=At(5.5f,5.55f,1.75f);
            Round(split,elbow,1.20f,.81f,8);
            Round(elbow,At(3.8f,2.9f,2.34f),.83f,.43f,8);
            Round(elbow,At(6.9f,2.15f,2.4f),.69f,.35f,8);
        }

        void Driftwood()
        {
            var ankle=At(5.95f,13.5f,.61f);
            var fork=At(8.3f,5.55f,1.62f);
            var crotch=At(8.1f,7.2f,1.82f);
            Round(ankle,crotch,.82f,1.19f,9);
            Round(crotch,fork,1.16f,1.14f,9);
            Round(fork,At(12.7f,3.6f,2.2f),1.17f,.62f,9);
            var smaller=At(7.55f,4.85f,1.79f);
            Round(fork,smaller,1.15f,.74f,9);
            Round(smaller,At(5.1f,1.65f,2.1f),.76f,.35f,9);
            Round(crotch,At(8,8.5f,2.85f),.62f,.31f,8);
        }

        void Wood(bool hardwood)
        {
            var near=hardwood?At(4.8f,13.05f,1.55f):At(7.15f,11.1f,1.16f);
            var far=hardwood?At(11.8f,5.05f,2.44f):At(11.9f,4.65f,1.86f);
            var between=Vector3.Lerp(near,far,.64f);
            Round(near,between,hardwood?2.05f:1.5f,hardwood?2.58f:1.83f,12);
            Round(between,far,hardwood?2.57f:1.8f,hardwood?2.34f:1.33f,12);
            if(hardwood)
            {
                var branch=At(7.32f,3.92f,2.56f);
                Round(between,branch,1.6f,1.18f,10);
                Round(Vector3.Lerp(near,between,.6f),At(3.4f,10.6f,1.05f),1.15f,.65f,8);
            }
            else
                Round(between,At(8.6f,4.55f,1.38f),.97f,.52f,8);
        }

        void Sap()
        {
            var center=At(8.14f,9.2f,2.10f);
            PlantGeometry.Lobe(faces,center,new(3.13f,2.55f,2.10f));
            PlantGeometry.Lobe(faces,At(8.1f,7.6f,3.48f),new(2.14f,1.75f,1.96f));
            Round(At(8.1f,8.25f,3.15f),At(7.55f,5.45f,5.07f),1.89f,.57f,10);
        }

        void Clay()
        {
            var a=At(6.6f,10.6f,1.75f);
            var b=At(9.2f,7.1f,2.4f);
            PlantGeometry.Lobe(faces,a,new(4.25f,3.2f,1.75f));
            PlantGeometry.Lobe(faces,b,new(4.18f,3.62f,2.4f));
            PlantGeometry.Lobe(faces,At(11.86f,10.02f,1.36f),new(2.63f,2.34f,1.4f));
            PlantGeometry.Lobe(faces,At(4.0f,6.95f,1.29f),new(2.89f,2.4f,1.3f));
        }

        void Round(Vector3 a,Vector3 b,float radiusA,float radiusB,int sides)
        {
            var axis=Vector3.Normalize(b-a);
            var sideways=Vector3.Normalize(Vector3.Cross(Vector3.UnitZ,axis));
            var up=Vector3.Cross(axis,sideways);
            // Shorter vertical radii seat branches on their bark.
            Vector3 Ring(Vector3 p,float r,int i)
            {
                float angle=i*Tau/sides;
                var q=p+r*(sideways*Cos(angle)+up*.83f*Sin(angle));
                q.Z=Max(0,q.Z);
                return q;
            }
            for(int i=0;i<sides;i++)
            {
                var u=Ring(a,radiusA,i);var v=Ring(a,radiusA,i+1);
                var p=Ring(b,radiusB,i);var q=Ring(b,radiusB,i+1);
                SpriteProfiles.Quad(faces,u,v,q,p);
                faces.Add(new(a,v,u,-axis));
                faces.Add(new(b,p,q,axis));
            }
        }
    }
}
