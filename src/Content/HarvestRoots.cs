using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;

namespace StardewPBR;

internal static class HarvestRoots
{
    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        switch(art)
        {
            case ForageForm.Parsnip:Root(8,15.5f,3.86f,3.86f,8.55f,0,5.82f);break;
            case ForageForm.Radish:Root(8.0f,11.7f,2.72f,2.10f,4.38f,.2f,3.15f);break;
            case ForageForm.Beet:Root(8.03f,12.7f,3.59f,2.82f,5.22f,-.21f,4.81f);break;
            case ForageForm.Carrot:Carrot();break;
            case ForageForm.Potato:
                Bulb(7.20f,11.09f,2.12f,new(4.62f,3.63f,2.12f));
                Bulb(4.88f,8.81f,1.88f,new(2.60f,2.99f,1.88f));
                break;
            case ForageForm.Yam:Root(8.13f,11.5f,3.92f,3.07f,6.05f,.59f,0);break;
            case ForageForm.Taro:Diagonal(4.20f,13.05f,3.10f,12.23f,5.36f,4.09f,3.64f,wideTip:true);break;
            case ForageForm.Garlic:Garlic();break;
            case ForageForm.Cauliflower:Cabbage(false);break;
            case ForageForm.RedCabbage:Cabbage(true);break;
            case ForageForm.Kale:Fan(7.8f,11.6f,0,6.1f,4.3f,1.32f,7);break;
            case ForageForm.Artichoke:Artichoke();break;
            case ForageForm.Broccoli:Broccoli();break;
            case ForageForm.Corn:Corn();break;
            case ForageForm.Eggplant:Diagonal(4.51f,12.18f,2.48f,12.0f,4.97f,4.42f,3.30f);break;
            case ForageForm.SummerSquash:Squash();break;
            case ForageForm.HotPepper:Pepper();break;
            case ForageForm.Rhubarb:Rhubarb();break;
            case ForageForm.Wheat:Sheaf(false);break;
            case ForageForm.Amaranth:Sheaf(true);break;
            case ForageForm.UnmilledRice:Rice();break;
            case ForageForm.Hops:Hops();break;
        }
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        bool cutLeaves=art is ForageForm.Parsnip or ForageForm.Kale or ForageForm.Wheat or ForageForm.Amaranth or ForageForm.Rhubarb;
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true,
            physicalStencil:cutLeaves);

        void Bulb(float x,float row,float z,Vector3 size)=>PlantGeometry.Lobe(faces,At(x,row,z),size);
        void Stem(Vector3 lo,Vector3 hi,float a,float b)=>PlantGeometry.Stem(faces,lo,hi,a,b);
        void Blade(Vector3 lo,Vector3 hi,float wide,float arch)=>PlantGeometry.Blade(faces,lo,hi,wide,arch);
        void Turn(Vector3 foot,float w,float d,params Ring[] rings)=>PickupVessel.Turn(faces,foot,w,d,18,false,rings);

        void Root(float x,float row,float w,float d,float size,float lean,float tops)
        {
            var foot=At(x,row,0);
            Turn(foot,w,d,new(0,.19f),new(size*.14f,.45f),new(size*.46f,.92f),
                new(size*.65f,1),new(size*.84f,.77f,lean*.4f),new(size,.29f,lean));
            if(tops<=0)return;
            var crown=foot+new Vector3(lean,0,size-.12f);
            Stem(crown,crown+new Vector3(0,0,tops*.76f),.50f,.24f);
            Blade(crown,crown+new Vector3(-4.13f,-1.22f,tops*.63f),1.55f,1.17f);
            Blade(crown,crown+new Vector3(3.98f,.56f,tops*.60f),1.53f,1.05f);
            Blade(crown,crown+new Vector3(-1.64f,-1.24f,tops),1.08f,.94f);
        }

        void Diagonal(float x,float row,float z,float x2,float row2,float rise,float wide,bool wideTip=false)
        {
            var heel=At(x,row,z);
            var neck=At(x2,row2,rise);
            var axis=Vector3.Normalize(neck-heel);
            float size=Vector3.Distance(heel,neck), k=size*.29f;
            float d=(heel.Z+k*axis.Z)/MathF.Sqrt(1-axis.Z*axis.Z);
            PickupVessel.Bottle(faces,heel,neck,wide,d,new(0,wideTip?.67f:.32f),new(k*.50f,.80f),new(k,1),
                new(size*.56f,.88f),new(size*.76f,.67f),new(size*.94f,wideTip?.60f:.38f),new(size,.34f));
            if(!wideTip)
                Stem(neck,new Vector3(neck.X+.62f,neck.Y+.54f,neck.Z+.48f),.69f,.24f);
        }

        void Carrot()
        {
            var heel=At(4.05f,13.35f,0);
            var neck=At(8.72f,6.72f,4.09f);
            float run=Vector3.Distance(heel,neck);
            var axis=Vector3.Normalize(neck-heel);
            float d=run*.72f*axis.Z/MathF.Sqrt(1-axis.Z*axis.Z);
            // A pointed root rests on its long belly and its fine tip.
            PickupVessel.Bottle(faces,heel,neck,2.8f,d,new(0,.005f),new(run*.23f,.30f),
                new(run*.52f,.68f),new(run*.72f,1),new(run*.91f,.87f),new(run,.55f));
            var leaf=neck+new Vector3(.52f,0,.21f);
            Blade(leaf,leaf+new Vector3(3.76f,-1.4f,2.5f),.97f,.85f);
            Blade(leaf,leaf+new Vector3(1.35f,1.18f,4.23f),.89f,.63f);
            Blade(leaf,leaf+new Vector3(-2.4f,-1.3f,3.45f),.95f,.67f);
        }

        void Squash()
        {
            var heel=At(4.32f,12.14f,2.76f);
            var neck=At(13.8f,4.91f,4.89f);
            var axis=Vector3.Normalize(neck-heel);
            float size=Vector3.Distance(heel,neck),belly=size*.29f;
            float depth=(heel.Z+belly*axis.Z)/MathF.Sqrt(1-axis.Z*axis.Z);
            PickupVessel.Bottle(faces,heel,neck,3.44f,depth,new(0,.53f),new(belly*.61f,.94f,.58f),
                new(belly,1,.71f),new(size*.56f,.84f,.65f),new(size*.81f,.67f,.24f),
                new(size*.94f,.54f,-.23f),new(size,.25f,-.51f));
        }

        void Garlic()
        {
            var foot=At(7.58f,11.54f,0);
            foreach(var (dx,dy,r) in new (float,float,float)[]{(-2.22f,-.6f,2.21f),(.18f,1.42f,2.55f),
                (2.17f,-.35f,2.33f),(-.17f,-1.79f,2.46f)})
                PlantGeometry.Lobe(faces,foot+new Vector3(dx,dy,r),new(r,r*.91f,r));
            var neck=foot+new Vector3(-.36f,-.30f,4.11f);
            Stem(neck,neck+new Vector3(-.75f,-.21f,2.02f),.91f,.38f);
        }

        void Fan(float x,float row,float z,float spread,float depth,float arch,int count)
        {
            var foot=At(x,row,z);
            for(int i=0;i<count;i++)
            {
                float angle=(i+.20f)*MathF.Tau/count;
                var tip=foot+new Vector3(MathF.Cos(angle)*spread,MathF.Sin(angle)*depth,1.01f+i%3*.67f);
                Blade(foot+Vector3.UnitZ*.23f,tip,1.65f,arch);
            }
        }

        void Cabbage(bool red)
        {
            var foot=At(7.8f,10.82f,0);
            Turn(foot,red?5.38f:4.65f,red?4.49f:3.42f,new(0,.64f),new(.62f,.83f),new(2.31f,1),
                new(3.96f,.86f),new(5.41f,.62f),new(5.9f,.33f));
            if(red)
            {
                Fan(7.94f,11.25f,.48f,5.31f,3.42f,1.33f,6);
                return;
            }
            Fan(7.66f,11.05f,.44f,5.46f,4.42f,1.13f,6);
            foreach(var (x,y,z) in new (float,float,float)[]{(-1.5f,-1.5f,4.57f),(1.6f,-1.52f,4.75f),(-1.50f,1.43f,4.70f),(1.75f,1.37f,4.67f),(.14f,-.06f,5.82f)})
                PlantGeometry.Lobe(faces,foot+new Vector3(x,y,z),new(2.20f,1.96f,1.57f));
        }

        void Artichoke()
        {
            var foot=At(8.3f,12.09f,0);
            Turn(foot,4.0f,3.25f,new(0,.37f),new(1.44f,.88f),new(3.55f,1),new(5.3f,.78f),
                new(7.12f,.42f),new(7.96f,.09f));
            for(int layer=0;layer<3;layer++)
            for(int i=0;i<6-layer;i++)
            {
                float angle=(i+layer*.52f)*MathF.Tau/(6-layer);
                var dir=new Vector3(MathF.Cos(angle),MathF.Sin(angle)*.84f,0);
                float band=3.68f-layer*.72f;
                var root=foot+dir*(band*.83f)+new Vector3(0,0,.77f+layer*2.04f);
                var tip=foot+dir*band+new Vector3(0,0,3.54f+layer*1.88f);
                Blade(root,tip,1.24f-layer*.19f,.42f);
            }
        }

        void Broccoli()
        {
            var foot=At(8.05f,12.89f,0);
            var shoulder=foot+new Vector3(.39f,-.24f,5.22f);
            Stem(foot,shoulder,1.39f,.75f);
            foreach(var (x,y,z,r) in new (float,float,float,float)[]{(-3.40f,-1.24f,6.2f,2.18f),(.35f,-1.91f,7.55f,2.55f),
                (3.07f,-.65f,6.16f,2.28f),(-.12f,1.51f,6.05f,2.33f)})
            {
                var cap=foot+new Vector3(x,y,z);
                Stem(Vector3.Lerp(foot,shoulder,.7f),cap,.64f,.48f);
                PlantGeometry.Lobe(faces,cap,new(r,r*.83f,r*.73f));
            }
        }

        void Corn()
        {
            Diagonal(5.39f,13.21f,2.66f,11.35f,3.42f,5.1f,2.61f,wideTip:true);
            var foot=At(4.97f,13.28f,.29f);
            Blade(foot,At(3.18f,6.88f,2.78f),1.76f,1.17f);
            Blade(foot,At(13.35f,7.32f,4.13f),1.72f,1.31f);
        }

        void Pepper()
        {
            var tail=At(3.49f,13.36f,.79f);
            var elbow=At(8.45f,10.68f,1.43f);
            var shoulder=At(12.69f,6.66f,2.61f);
            PlantGeometry.Lobe(faces,tail,new(2.03f,1.31f,.79f));
            PlantGeometry.Lobe(faces,elbow,new(2.97f,1.93f,1.36f));
            PlantGeometry.Lobe(faces,shoulder,new(2.24f,2.14f,2.15f));
            Stem(shoulder+Vector3.UnitZ*1.06f,At(12.49f,3.12f,3.89f),.65f,.37f);
        }

        void Rhubarb()
        {
            var foot=At(7.23f,13.68f,0);
            var neck=At(8.62f,7.6f,5.3f);
            var branch=At(7.12f,5.89f,5.7f);
            Stem(foot,neck,1.39f,.86f);
            Stem(At(6.20f,13.50f,0),branch,1.17f,.51f);
            Blade(neck,At(3.50f,5.96f,4.9f),2.36f,1.21f);
            Blade(neck,At(12.44f,4.38f,5.4f),2.11f,1.16f);
            Blade(branch,At(6.30f,1.49f,6.76f),2.04f,.87f);
        }

        void Sheaf(bool amaranth)
        {
            var foot=At(amaranth?5.03f:7.85f,13.9f,0);
            var tie=foot+new Vector3(amaranth?1.95f:.09f,-1.02f,3.82f);
            for(int i=0;i<5;i++)
            {
                float dx=i-2;
                var tip=tie+new Vector3(dx*1.35f+(amaranth?2.2f:0),dx*.57f,4.77f-.29f*MathF.Abs(dx));
                Stem(foot+new Vector3(dx*.72f,dx*.37f,0),tie+new Vector3(dx*.30f,0,0),.46f,.36f);
                Stem(tie+new Vector3(dx*.30f,0,0),tip,.40f,.25f);
                PlantGeometry.Lobe(faces,tip,new(1.12f,1.04f,amaranth?1.48f:1.20f));
            }
            Turn(tie-Vector3.UnitZ*.19f,1.61f,1.24f,new(0,.91f),new(.52f,1),new(1.03f,.85f));
        }

        void Rice()
        {
            foreach(var (x,row,z) in new (float,float,float)[]{(3.1f,11.65f,.83f),(6.02f,6.19f,.98f),
                (8.24f,10.42f,.86f),(9.90f,5.35f,.97f),(11.35f,9.12f,1.00f),(13.08f,7.11f,.97f)})
                Bulb(x,row,z,new(1.25f,1.81f,z));
        }

        void Hops()
        {
            var foot=At(7.75f,12.07f,0);
            Turn(foot,4.98f,3.64f,new(0,.45f),new(.87f,.67f),new(2.47f,.91f),new(4.6f,1),
                new(6.13f,.75f),new(6.78f,.47f));
            for(int i=0;i<8;i++)
            {
                float angle=i*MathF.Tau/8;
                Vector3 radial=new(MathF.Cos(angle)*4.10f,MathF.Sin(angle)*3.16f,0);
                Blade(foot+radial*.64f+Vector3.UnitZ*1.04f,foot+radial+Vector3.UnitZ*(4.47f+.84f*(i%2)),1.25f,.49f);
            }
        }
    }
}
