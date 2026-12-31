using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;

namespace StardewPBR;

internal static class SeedPacketArt
{
    internal static Structure Build(ForageForm form,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        switch(form)
        {
            case ForageForm.SeedEnvelope:Envelope(false);break;
            case ForageForm.SmallSeedEnvelope:Envelope(true);break;
            case ForageForm.TrellisStarter:
                Bag(10.72f,12.92f,4.38f,2.86f,6.20f);
                Stave(3.17f,13.69f,-1.90f,.70f,11.72f);
                break;
            case ForageForm.RiceShoot:Shoot(false);break;
            case ForageForm.TaroTuber:Shoot(true);break;
            case ForageForm.CoffeeBean:Coffee();break;
            case ForageForm.SunflowerSeeds:Sunflower();break;
            case ForageForm.AncientSeedPacket:Ancient();break;
            case ForageForm.RareSeedBag:Bag(8.13f,12.66f,5.43f,4.15f,8.15f);break;
            case ForageForm.FiberSeedBag:Bag(7.96f,12.81f,5.04f,3.65f,8.10f);break;
            case ForageForm.BurlapSeedBag:Bag(7.98f,12.46f,5.15f,4.38f,8.67f);break;
            case ForageForm.QiBean:Qi();break;
        }
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        bool separateGrains=form is ForageForm.SunflowerSeeds or ForageForm.RiceShoot or ForageForm.TaroTuber;
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true,
            physicalStencil:separateGrains);

        void Turn(Vector3 foot,float w,float d,params Ring[] rings)=>
            PickupVessel.Turn(faces,foot,w,d,20,false,rings);
        void Bulb(float x,float row,float z,Vector3 size)=>PlantGeometry.Lobe(faces,At(x,row,z),size);

        void Envelope(bool small)
        {
            // Axis-aligned paper panels and folded seams. The crop icon
            // remains ink on the front rather than a raised feature.
            float shoulder=small?4.3f:4.93f;
            float topZ=small?8.05f:9.12f;
            var foot=At(small?7.85f:8.03f,small?12.56f:13.10f,0);
            Vector3 Corner(int i,float z,float breadth,float depth,float lean)
            {
                float u=i is 0 or 3?-breadth:breadth;
                float v=(i<2?-depth:depth)+lean;
                return foot+new Vector3(u,v,z);
            }
            for(int i=0;i<4;i++)
            {
                int j=(i+1)%4;
                var a=Corner(i,0,shoulder*.83f,.79f,.07f);
                var b=Corner(j,0,shoulder*.83f,.79f,.07f);
                var c=Corner(j,.65f,shoulder,1.39f,0);
                var d=Corner(i,.65f,shoulder,1.39f,0);
                var e=Corner(j,topZ-.69f,shoulder,1.03f,-.41f);
                var f=Corner(i,topZ-.69f,shoulder,1.03f,-.41f);
                var g=Corner(j,topZ,shoulder*.88f,.57f,-.44f);
                var h=Corner(i,topZ,shoulder*.88f,.57f,-.44f);
                SpriteProfiles.Quad(faces,a,b,c,d);
                SpriteProfiles.Quad(faces,d,c,e,f);
                SpriteProfiles.Quad(faces,f,e,g,h);
            }
            SpriteProfiles.Quad(faces,Corner(0,topZ,shoulder*.88f,.57f,-.44f),
                Corner(1,topZ,shoulder*.88f,.57f,-.44f),Corner(2,topZ,shoulder*.88f,.57f,-.44f),
                Corner(3,topZ,shoulder*.88f,.57f,-.44f));
            SpriteProfiles.Quad(faces,Corner(3,0,shoulder*.83f,.79f,.07f),
                Corner(2,0,shoulder*.83f,.79f,.07f),Corner(1,0,shoulder*.83f,.79f,.07f),
                Corner(0,0,shoulder*.83f,.79f,.07f));
        }

        void Bag(float x,float row,float wide,float depth,float z)
        {
            var foot=At(x,row,0);
            Turn(foot,wide,depth,new(0,.68f),new(.48f,.88f),new(1.44f,.98f),
                new(z*.43f,1),new(z*.61f,.80f),new(z*.76f,.44f),new(z*.86f,.31f),
                new(z*.89f,.45f),new(z,.47f),new(z+.44f,.35f));
            var tie=foot+Vector3.UnitZ*(z*.84f);
            PlantGeometry.Lobe(faces,tie+new Vector3(.92f,.54f,.11f),new(.72f,.62f,.54f));
        }

        void Stave(float x,float row,float yLean,float half,float height)
        {
            var foot=At(x,row,0);
            Vector3 Point(int i,bool top)=>foot+new Vector3(i is 0 or 3?-half:half,
                (i<2?-half:half)+(top?yLean:0),top?height:0);
            for(int i=0;i<4;i++)
            {
                int j=(i+1)%4;
                SpriteProfiles.Quad(faces,Point(i,false),Point(j,false),Point(j,true),Point(i,true));
            }
            SpriteProfiles.Quad(faces,Point(0,true),Point(1,true),Point(2,true),Point(3,true));
            SpriteProfiles.Quad(faces,Point(3,false),Point(2,false),Point(1,false),Point(0,false));
        }

        void Shoot(bool taro)
        {
            var foot=At(taro?7.9f:7.40f,12.29f,0);
            Turn(foot,taro?2.94f:1.88f,taro?2.64f:1.43f,new(0,.36f),new(.49f,.75f),
                new(1.81f,1),new(3.20f,.85f),new(4.04f,.37f));
            var stem=foot+Vector3.UnitZ*3.44f;
            PlantGeometry.Stem(faces,stem,At(7.61f,5.89f,6.14f),.57f,.25f);
            PlantGeometry.Blade(faces,stem,At(taro?4.8f:3.97f,4.18f,5.86f),taro?1.48f:1.11f,.75f);
            PlantGeometry.Blade(faces,stem,At(taro?10.1f:11.08f,3.86f,6.38f),taro?1.43f:1.15f,.64f);
        }

        void Coffee()
        {
            Bulb(6.92f,10.85f,1.84f,new(3.82f,2.69f,1.84f));
            Bulb(9.03f,8.57f,2.21f,new(3.58f,3.10f,1.99f));
            var crown=At(9.97f,4.76f,2.84f);
            PlantGeometry.Blade(faces,At(5.27f,11.08f,1.82f),crown,1.52f,.83f);
        }

        void Sunflower()
        {
            var seeds=new (float X,float Row,float R)[]{(2.43f,12.82f,1.35f),(8.41f,10.78f,1.51f),(10.30f,5.02f,1.40f)};
            foreach(var (x,row,r) in seeds)Bulb(x,row,r*.70f,new(r,r*1.22f,r*.70f));
        }

        void Ancient()
        {
            var foot=At(7.69f,12.70f,0);
            Turn(foot,5.17f,4.13f,new(0,.73f),new(.52f,.88f),new(2.21f,1),
                new(5.40f,.96f),new(6.89f,.79f),new(8.42f,.56f),new(9.14f,.40f));
            Turn(foot,3.7f,2.83f,new(8.53f,.87f),new(8.96f,1),new(9.58f,.92f),new(9.86f,.68f));
        }

        void Qi()
        {
            Bulb(10.5f,12.22f,2.16f,new(3.66f,2.86f,2.16f));
            Bulb(6.25f,10.04f,1.87f,new(2.83f,2.42f,1.87f));
            Bulb(4.65f,7.82f,2.21f,new(1.79f,1.83f,1.81f));
            var hook=At(5.76f,3.36f,4.34f);
            PlantGeometry.Stem(faces,At(5.05f,7.7f,2.57f),hook,1.19f,.41f);
        }
    }
}
