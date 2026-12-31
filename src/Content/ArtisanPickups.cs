using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;

namespace StardewPBR;

internal static class ArtisanPickups
{
    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        switch(art)
        {
            case ForageForm.Honey:Jar(7.95f,12.7f,5.70f,4.55f,6.75f,.78f,2.4f,true);break;
            case ForageForm.Mayo:Jar(7.45f,12.4f,4.14f,3.38f,6.7f,1.03f,2.75f,false);break;
            case ForageForm.DuckMayo:Jar(7.52f,12.1f,5.25f,4.48f,6.7f,.85f,2.64f,false);break;
            case ForageForm.VoidMayo:Jar(7.54f,12.15f,5.22f,3.91f,6.5f,.84f,2.85f,true);break;
            case ForageForm.DinosaurMayo:Jar(8.88f,12.1f,6.27f,4.76f,7.4f,.89f,2.73f,true);break;
            case ForageForm.Pickles:Jar(7.98f,12.18f,4.7f,3.74f,6.55f,1.03f,2.45f,true);break;
            case ForageForm.Jelly:Jar(7.97f,12.12f,4.63f,3.32f,6.53f,1.06f,2.40f,false);break;
            case ForageForm.AgedRoe:Jar(8.52f,12.38f,5.19f,4.02f,7.0f,1.04f,2.48f,false);break;
            case ForageForm.Caviar:Caviar();break;
            case ForageForm.Roe:Roe();break;
            case ForageForm.Cheese:Wedge();break;
            case ForageForm.GoatCheese:Wheel();break;
        }
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        void Turn(Vector3 foot,float w,float d,bool squared,params Ring[] rings)=>
            PickupVessel.Turn(faces,foot,w,d,20,squared,rings);

        void Jar(float x,float row,float w,float d,float body,float lid,float crown,bool square)
        {
            var foot=At(x,row,0);
            Turn(foot,w,d,square,new(0,.74f),new(.42f,.88f),new(1.43f,.98f),
                new(body*.61f,1),new(body*.86f,.94f),new(body,.79f),new(body+.36f,.77f));
            Turn(foot,w*lid,d*lid,square,new(body-.20f,.87f),new(body+.28f,1),
                new(body+crown*.62f,1),new(body+crown*.85f,.94f),
                new(body+crown,.76f),new(body+crown-.25f,.67f));
        }

        void Caviar()
        {
            // Open mouth and a shallow bed of roe below the near rim.
            var foot=At(7.95f,11.63f,0);
            Turn(foot,6.18f,4.55f,false,new(0,.70f),new(.58f,.89f),new(2.13f,1),
                new(6.13f,1),new(6.84f,.88f),new(7.64f,.86f),
                new(7.68f,.69f),new(6.97f,.65f),new(6.58f,.60f));
            foreach(var (x,y,z,r) in new (float,float,float,float)[]
            {
                (-2.25f,-1.48f,7.45f,1.22f),(.18f,-1.85f,7.55f,1.21f),
                (2.60f,-.51f,7.38f,1.13f),(-2.38f,.65f,6.91f,1.0f),
                (.16f,.73f,6.68f,1.19f),(1.54f,1.60f,6.7f,.88f)
            })
                PlantGeometry.Lobe(faces,foot+new Vector3(x,y,z),new(r,r*.81f,r*.85f));
        }

        void Roe()
        {
            // Pearls stay low with a second row sitting between the first.
            foreach(var (x,row,z,r) in new (float,float,float,float)[]
            {
                (3.8f,8.4f,1.47f,1.56f),(6.58f,10.5f,1.54f,1.63f),
                (8.81f,10.15f,1.58f,1.7f),(11.9f,9.1f,1.45f,1.52f),(7.2f,12.1f,1.18f,1.28f),
                (5.62f,5.98f,1.75f,1.73f),(9.14f,6.74f,2.31f,1.63f),(5.61f,9.15f,2.52f,1.16f),
                (11.36f,7.53f,2.13f,1.23f)
            })
                PlantGeometry.Lobe(faces,At(x,row,z),new(r,r*.72f,MathF.Min(z,r)));
        }

        void Wedge()
        {
            var foot=new[]{At(3.83f,14.67f,0),At(7.96f,5.85f,0),At(12.90f,7.1f,0)};
            var center=(foot[0]+foot[1]+foot[2])/3;
            var height=new[]{1.63f,3.93f,4.40f};
            Vector3 Edge(int i,float scale,float z)=>Vector3.Lerp(center,foot[i],scale)+Vector3.UnitZ*z;
            for(int i=0;i<3;i++)
            {
                int j=(i+1)%3;
                SpriteProfiles.Quad(faces,Edge(i,.93f,0),Edge(j,.93f,0),Edge(j,1,.52f),Edge(i,1,.52f));
                SpriteProfiles.Quad(faces,Edge(i,1,.52f),Edge(j,1,.52f),Edge(j,1,height[j]),Edge(i,1,height[i]));
                SpriteProfiles.Quad(faces,Edge(i,1,height[i]),Edge(j,1,height[j]),Edge(j,.87f,height[j]+.45f),Edge(i,.87f,height[i]+.45f));
            }
            PickupVessel.Cap(faces,Edge(0,.87f,height[0]+.45f),Edge(1,.87f,height[1]+.45f),Edge(2,.87f,height[2]+.45f));
            PickupVessel.Cap(faces,Edge(2,.93f,0),Edge(1,.93f,0),Edge(0,.93f,0));
        }

        void Wheel()=>Turn(At(8.67f,10.45f,0),6.67f,4.45f,false,new(0,.73f),new(.55f,.88f),
            new(1.67f,1),new(2.28f,.95f),new(3.20f,.78f,-.14f),new(3.87f,.51f,-.34f),new(4.08f,.32f,-.53f));
    }
}
