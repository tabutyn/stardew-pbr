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
                Twig();break;
            case ForageForm.ForkedTwig:
                ForkedTwig();break;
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
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true,
            physicalStencil:form is ForageForm.Twig or ForageForm.ForkedTwig or ForageForm.Wood or ForageForm.Hardwood or ForageForm.Clay or ForageForm.Sap,
            floatHeight:form==ForageForm.Sap?.85f:0);

        void Twig()
        {
            // Frame 294. The sawn end fills columns 0..5. The shaft
            // follows the light seam through (8,9) to the upper right.
            var toe=At(2.45f,13.35f,1.65f);
            var split=At(7.85f,8.48f,1.96f);
            var shoulder=At(12.5f,5.18f,1.64f);
            Round(toe,split,2.18f,2.36f,12);
            Round(split,shoulder,2.36f,1.96f,12);
            Round(shoulder,At(14.27f,2.48f,1.46f),1.96f,1.33f,10);
            var elbow=At(5.74f,5.01f,2.05f);
            Round(split,elbow,1.83f,1.59f,10);
            Round(elbow,At(2.33f,1.94f,1.97f),1.63f,1.01f,10);
            Round(elbow,At(6.85f,1.11f,2.42f),1.48f,.85f,10);
        }

        void ForkedTwig()
        {
            // Frame 295 has two distinct branches. The lower one leaves
            // the trunk at row ten, then bends down over a clear notch.
            var crown=At(2.23f,2.13f,1.68f);
            var upper=At(6.13f,5.83f,1.87f);
            var lower=At(8.98f,9.86f,1.86f);
            var end=At(13.76f,13.56f,1.74f);
            Round(crown,upper,2.13f,2.39f,12);
            Round(upper,lower,2.39f,2.03f,12);
            Round(lower,end,2.03f,2.26f,12);
            Round(upper,At(9.55f,1.04f,2.33f),1.56f,.94f,10);
            var elbow=At(6.23f,11.05f,1.25f);
            Round(lower,elbow,1.44f,1.13f,10);
            Round(elbow,At(4.08f,13.04f,.74f),1.13f,.79f,10);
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
                var branch=At(5.48f,3.55f,4.76f);
                Round(between,branch,1.91f,1.4f,12);
                Round(Vector3.Lerp(near,between,.6f),At(3.4f,10.6f,1.05f),1.15f,.65f,8);
            }
            else
                Round(between,At(9.46f,4.05f,4.25f),1.14f,.78f,12);
        }

        void Sap()
        {
            // One rounded amber drop with a short tapered neck.
            PickupVessel.Turn(faces,At(8,11,0),3.25f,2.86f,20,false,
                new(0,.29f),new(.48f,.65f),new(1.46f,.91f),new(2.5f,1),
                new(3.68f,.92f),new(5.1f,.64f),new(6.5f,.31f),new(7.55f,.07f));
        }

        void Clay()
        {
            // Five separate lobes, following the five highlights.
            void Ball(float x,float row,float r)=>PlantGeometry.Lobe(faces,At(x,row,r),new(r,r*.87f,r));
            Ball(3.8f,6.9f,2.6f);
            Ball(8.83f,5.7f,2.87f);
            Ball(2.53f,11.01f,2.1f);
            Ball(7.36f,11.27f,3.02f);
            Ball(11.91f,9.68f,2.23f);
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
