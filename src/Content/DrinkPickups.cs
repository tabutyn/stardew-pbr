using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;

namespace StardewPBR;

internal static class DrinkPickups
{
    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        switch(art)
        {
            case ForageForm.Wine:Slanted(false);break;
            case ForageForm.Juice:Slanted(true);break;
            case ForageForm.Mead:Mead();break;
            case ForageForm.Beer:Mug(6.36f,12.12f,4.74f,3.52f,6.12f,5.3f,false,true);break;
            case ForageForm.PaleAle:Mug(6.28f,11.55f,3.21f,2.74f,6.9f,4.13f,true,false);break;
            case ForageForm.Coffee:Mug(8.94f,11.61f,4.40f,3.47f,5.48f,-4.65f,false,false);break;
            case ForageForm.Espresso:Mug(8.65f,11.08f,4.10f,3.21f,5.63f,-4.92f,true,false);break;
            case ForageForm.GreenTea:Mug(6.86f,10.83f,4.63f,3.62f,4.62f,5.12f,true,false);break;
            case ForageForm.MapleSyrup:Flask(7.42f,11.44f,5.50f,3.85f,5.82f,7.8f,.31f,false);break;
            case ForageForm.OakResin:Flask(7.73f,11.27f,4.43f,3.36f,5.75f,8.4f,.19f,false);break;
            case ForageForm.PineTar:Flask(7.9f,11.10f,5.1f,4.0f,4.95f,6.82f,.23f,true);break;
            case ForageForm.Oil:Flask(7.93f,11.88f,3.27f,2.81f,7.22f,9.92f,.53f,true);break;
            case ForageForm.Vinegar:Flask(7.74f,11.55f,4.7f,3.61f,6.0f,8.45f,.26f,true);break;
            case ForageForm.TruffleOil:Flask(7.68f,11.44f,3.41f,2.8f,6.32f,8.65f,.42f,true);break;
        }
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        void Turn(Vector3 foot,float w,float d,bool squared,params Ring[] rings)=>
            PickupVessel.Turn(faces,foot,w,d,20,squared,rings);

        void Flask(float x,float row,float w,float d,float shoulder,float neck,float neckScale,bool square)
        {
            var foot=At(x,row,0);
            Turn(foot,w,d,square,new(0,.74f),new(.48f,.88f),new(1.2f,1),new(shoulder*.63f,1),
                new(shoulder*.87f,.80f),new(shoulder,neckScale*1.25f),
                new(shoulder+.48f,neckScale),new(neck,neckScale));
            Turn(foot,w*neckScale,d*neckScale,false,new(neck-.32f,.87f),new(neck+.03f,1.15f),
                new(neck+.89f,1.11f),new(neck+1.10f,.86f));
        }

        void Mug(float x,float row,float w,float d,float lip,float handle,bool tapered,bool froth)
        {
            var foot=At(x,row,0);
            float baseScale=tapered?.53f:.72f;
            Turn(foot,w,d,false,new(0,baseScale),new(.41f,baseScale+.14f),new(1.24f,baseScale+.17f),
                new(lip-.60f,.96f),new(lip,1),new(lip+.14f,.80f),new(lip-.37f,.75f),new(lip-1.20f,.70f));
            PickupVessel.Handle(faces,foot+new Vector3(handle,.22f,lip*.52f),
                MathF.Min(2.75f,MathF.Abs(handle)*.55f),lip*.35f,.61f);
            if(!froth)return;
            PlantGeometry.Lobe(faces,foot+new Vector3(0,-.67f,lip-.30f),new(3.82f,2.75f,1.92f));
            PlantGeometry.Lobe(faces,foot+new Vector3(1.62f,1.34f,lip-.73f),new(2.80f,2.19f,1.58f));
            PlantGeometry.Lobe(faces,foot+new Vector3(-2.14f,2.04f,lip-1.25f),new(1.83f,1.45f,1.49f));
        }

        void Slanted(bool juice)
        {
            var bottom=At(4.13f,12.82f,2.05f);
            var neck=At(13.27f,3.1f,3.6f);
            float size=Vector3.Distance(bottom,neck);
            var axis=Vector3.Normalize(neck-bottom);
            // Wine has a longer, square-shouldered body. The juice bottle
            // rounds earlier into its neck, and both rest on the thick heel.
            float breadth=juice?2.87f:2.63f;
            float depth=(bottom.Z+1.02f*axis.Z)/(.995f*MathF.Sqrt(1-axis.Z*axis.Z));
            PickupVessel.Bottle(faces,bottom,neck,breadth,depth,
                new(0,.70f),new(.54f,.94f),new(1.02f,.995f),new(size*.30f,1),
                new(size*(juice?.56f:.64f),1),new(size*(juice?.68f:.74f),.76f),
                new(size*.78f,.43f),new(size*.91f,.36f),new(size*.93f,.46f),
                new(size,.45f),new(size+.21f,.37f));
        }

        void Mead()
        {
            var bottom=At(5.5f,12.45f,2.40f);
            var neck=At(13.86f,4.02f,4.02f);
            float size=Vector3.Distance(bottom,neck);
            var axis=Vector3.Normalize(neck-bottom);
            float depth=(bottom.Z+.67f*axis.Z)/(.96f*MathF.Sqrt(1-axis.Z*axis.Z));
            PickupVessel.Bottle(faces,bottom,neck,4.08f,depth,
                new(0,.69f),new(.67f,.96f),new(2.05f,1),new(size*.54f,.91f),
                new(size*.70f,.56f),new(size*.77f,.29f),new(size*.93f,.29f),
                new(size*.94f,.42f),new(size,.39f));
            PickupVessel.Handle(faces,At(4.6f,6.79f,4.66f),2.33f,1.71f,.75f);
        }
    }
}
