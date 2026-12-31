using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class FieldSupplies
{
    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        switch(art)
        {
            case ForageForm.Acorn:Acorn();break;
            case ForageForm.MapleSeed:Maple();break;
            case ForageForm.PineCone:Cone();break;
            case ForageForm.MahoganySeed:Mahogany();break;
            case ForageForm.MossySeed:Sprouted(false);break;
            case ForageForm.MysticTreeSeed:Sprouted(true);break;
            case ForageForm.MixedSeeds:Mixed(false);break;
            case ForageForm.MixedFlowerSeeds:Mixed(true);break;
            case ForageForm.Fiber:Bundle(false);break;
            case ForageForm.Hay:Bundle(true);break;
            case ForageForm.Moss:Moss();break;
            case ForageForm.TeaSapling:Starter(true);break;
            case ForageForm.GrassStarter:Starter(false);break;
            case ForageForm.Fertilizer:Carton(8.02f,14.13f,6.51f,2.92f,9.14f);break;
            case ForageForm.RetainingSoil:Carton(8.44f,14.33f,7.06f,3.55f,8.86f);break;
            case ForageForm.GrowthTonic:Carton(8.11f,14.11f,6.59f,3.46f,9.58f);break;
        }
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        bool stencil=art is ForageForm.Acorn or ForageForm.MixedSeeds or ForageForm.MixedFlowerSeeds or ForageForm.Fiber or
            ForageForm.Hay or ForageForm.GrassStarter or ForageForm.TeaSapling;
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true,physicalStencil:stencil,
            floatHeight:art==ForageForm.Fiber?.8f:0);

        void Turn(Vector3 foot,float w,float d,params Ring[] rings)=>
            PickupVessel.Turn(faces,foot,w,d,20,false,rings);
        void Bulb(float x,float row,float z,Vector3 radii)=>PlantGeometry.Lobe(faces,At(x,row,z),radii);
        void Blade(Vector3 lo,Vector3 hi,float w,float arch)=>PlantGeometry.Blade(faces,lo,hi,w,arch);
        void Stem(Vector3 lo,Vector3 hi,float a,float b)=>PlantGeometry.Stem(faces,lo,hi,a,b);

        void Acorn()
        {
            var foot=At(8.42f,14.42f,0);
            Turn(foot,3.77f,3.15f,new(0,.22f),new(.65f,.55f),new(2.25f,.88f),new(4.91f,1),
                new(6.15f,.73f),new(6.58f,.38f));
            Turn(foot,5.51f,4.28f,new(5.2f,.79f),new(6.2f,1),new(7.89f,.97f),
                new(9.46f,.74f),new(10.2f,.35f));
            Stem(foot+new Vector3(0,0,10),foot+new Vector3(-.22f,.19f,11.72f),.45f,.24f);
        }

        void Maple()
        {
            Bulb(3.61f,10.88f,1.2f,new(2.14f,1.46f,1.2f));
            var root=At(4.98f,10.55f,.74f);
            var tip=At(13.46f,3.68f,1.69f);
            Blade(root,tip,2.41f,.96f);
            Stem(root,Vector3.Lerp(root,tip,.60f)+Vector3.UnitZ*.64f,.38f,.23f);
        }

        void Cone()
        {
            var foot=At(8.12f,13.34f,0);
            Turn(foot,4.72f,3.61f,new(0,.35f),new(1.56f,.66f),new(2.98f,.88f),new(5.36f,1),
                new(6.91f,.88f),new(8.33f,.63f),new(9.19f,.26f));
            for(int layer=0;layer<4;layer++)
            {
                int count=layer==3?6:8;
                for(int i=0;i<count;i++)
                {
                    float a=Tau*(i+.5f*(layer%2))/count;
                    float r=layer is 0 or 3?3.04f:3.88f;
                    var radial=new Vector3(Cos(a),Sin(a)*.78f,0);
                    var root=foot+radial*(r-.65f)+Vector3.UnitZ*(1.3f+layer*1.77f);
                    var tip=foot+radial*(r+.5f)+Vector3.UnitZ*(2.92f+layer*1.73f);
                    Blade(root,tip,.88f,.42f);
                }
            }
        }

        void Mahogany()
        {
            Bulb(6.94f,10.92f,1.68f,new(3.77f,2.50f,1.68f));
            Bulb(9.82f,7.33f,2.36f,new(2.91f,2.30f,2.11f));
            var seam=At(4.79f,10.10f,2.71f);
            Blade(seam,At(11.74f,3.83f,3.66f),1.51f,.69f);
        }

        void Sprouted(bool mystic)
        {
            if(mystic)
            {
                var foot=At(6.36f,12.47f,0);
                Turn(foot,3.24f,2.68f,new(0,.62f),new(.51f,.84f),new(1.27f,1),new(3.12f,.77f),
                    new(4.61f,.41f,.74f),new(5.05f,.28f,1.14f));
                var fork=foot+new Vector3(1.42f,-.34f,4.78f);
                LeafPair(fork,At(5.82f,5.11f,5.51f),At(12.84f,3.15f,6.75f));
                return;
            }
            var seed=At(7.81f,12.32f,0);
            Turn(seed,2.89f,2.56f,new(0,.62f),new(.89f,.94f),new(2.30f,1),new(3.82f,.68f),new(4.44f,.31f));
            var crown=seed+new Vector3(-.31f,-.27f,3.91f);
            LeafPair(crown,At(3.39f,7.92f,5.04f),At(12.32f,7.11f,5.67f));
            Stem(crown,At(6.88f,2.3f,8.51f),.72f,.32f);
            Blade(At(6.52f,4.87f,5.97f),At(5.32f,2.02f,7.65f),.94f,.57f);
        }

        void LeafPair(Vector3 crown,Vector3 leftTip,Vector3 rightTip)
        {
            Blade(crown,leftTip,1.27f,.65f);
            Blade(crown,rightTip,1.46f,.73f);
        }

        void Mixed(bool flowers)
        {
            var grains=flowers
                ?new (float X,float Row,float R)[]{(3.04f,7.0f,1.37f),(5.83f,3.86f,1.38f),(10.48f,5.64f,1.33f),
                    (13.17f,8.32f,1.30f),(8.54f,10.83f,1.52f),(4.90f,11.43f,1.29f),(11.21f,12.56f,1.08f)}
                :new (float X,float Row,float R)[]{(3.17f,6.70f,1.41f),(7.64f,6.11f,1.55f),(11.78f,5.62f,1.63f),
                    (11.22f,10.82f,1.75f),(4.77f,11.71f,1.73f),(8.62f,13.05f,.93f)};
            foreach(var (x,row,r) in grains)
                Bulb(x,row,r*.63f,new(r,r*.83f,r*.63f));
        }

        void Moss()
        {
            Bulb(8.08f,10.62f,2.10f,new(5.43f,4.21f,2.10f));
            Bulb(5.22f,8.01f,2.42f,new(3.01f,2.31f,2.12f));
            Bulb(9.82f,6.89f,3.16f,new(3.10f,2.73f,2.14f));
            Bulb(9.43f,11.40f,1.71f,new(3.86f,2.62f,1.71f));
        }

        void Bundle(bool hay)
        {
            if(!hay)
            {
                // A sheaf lies flat. Cross the tied stems in plan, leaving
                // the painted gaps open between their fanned ends.
                for(int n=0;n<7;n++)
                {
                    float t=n/6f;
                    var a=At(1.4f+12*t,1.35f+MathF.Abs(3-n)*.55f,.44f);
                    var b=At(13.91f-12*t,14.8f-MathF.Abs(3-n)*.27f,.48f);
                    var tie=At(7.25f+t*1.8f,8.22f,1.4f);
                    Stem(a,tie,.60f,.84f);
                    Stem(tie,b,.85f,.64f);
                }
                Stem(At(.8f,6,.45f),At(14.8f,10.6f,.5f),.8f,.83f);
                Stem(At(.85f,9.6f,.45f),At(14.3f,7.2f,.49f),.68f,.83f);
                return;
            }
            var middle=At(7.78f,8.63f,1.12f);
            for(int i=0;i<9;i++)
            {
                float a=Tau*(i+.13f)/9;
                var dir=new Vector3(Cos(a),Sin(a)*.72f,0);
                const float reach=6.97f;
                Blade(middle-dir*(2.1f+i%3)+Vector3.UnitZ*((i%3)*.29f),
                    middle+dir*(reach-((i%3)*.54f))+Vector3.UnitZ*(.38f+i%3*.4f),.57f,.78f);
            }
            Bulb(8.04f,9.11f,.74f,new(2.85f,2.11f,.74f));
        }

        void Starter(bool tea)
        {
            var foot=At(7.98f,13.56f,0);
            Turn(foot,tea?3.41f:4.76f,tea?2.54f:3.30f,new(0,.61f),new(.46f,.94f),new(1.47f,1),new(1.92f,.67f));
            if(tea)
            {
                var crown=foot+new Vector3(-.29f,-.28f,8.11f);
                Stem(foot+Vector3.UnitZ*1.32f,crown,.82f,.24f);
                for(int i=0;i<6;i++)
                {
                    float z=2.92f+i*.84f,angle=i*2.2f;
                    var root=foot+Vector3.UnitZ*z;
                    Blade(root,root+new Vector3(3.80f*Cos(angle),2.81f*Sin(angle),2.83f),1.18f,.62f);
                }
                return;
            }
            for(int i=0;i<9;i++)
            {
                float a=Tau*i/9;
                var dir=new Vector3(Cos(a),Sin(a)*.79f,0);
                var root=foot+dir*(1.13f+i%2*.77f)+Vector3.UnitZ*1.27f;
                Blade(root,foot+dir*(3.8f+i%3*.87f)+Vector3.UnitZ*(5.12f+i%4*1.43f),.71f,.92f);
            }
        }

        void Carton(float x,float row,float w,float d,float z)
        {
            var foot=At(x,row,0);
            Vector3 Corner(int i,float scale,float top,float capSlide)
            {
                float u=i is 0 or 3?-w:w;
                float v=i<2?-d:d;
                return foot+new Vector3(u*scale,v*scale+capSlide,top);
            }
            for(int i=0;i<4;i++)
            {
                int j=(i+1)%4;
                SpriteProfiles.Quad(faces,Corner(i,.90f,0,0),Corner(j,.90f,0,0),
                    Corner(j,1,.52f,0),Corner(i,1,.52f,0));
                SpriteProfiles.Quad(faces,Corner(i,1,.52f,0),Corner(j,1,.52f,0),
                    Corner(j,1,z-.56f,0),Corner(i,1,z-.56f,0));
                SpriteProfiles.Quad(faces,Corner(i,1,z-.56f,0),Corner(j,1,z-.56f,0),
                    Corner(j,.92f,z,-.21f),Corner(i,.92f,z,-.21f));
            }
            SpriteProfiles.Quad(faces,Corner(0,.92f,z,-.21f),Corner(1,.92f,z,-.21f),
                Corner(2,.92f,z,-.21f),Corner(3,.92f,z,-.21f));
            SpriteProfiles.Quad(faces,Corner(3,.90f,0,0),Corner(2,.90f,0,0),
                Corner(1,.90f,0,0),Corner(0,.90f,0,0));
        }
    }
}
