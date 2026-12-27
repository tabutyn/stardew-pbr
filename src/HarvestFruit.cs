using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class HarvestFruit
{
    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        switch(art)
        {
            case ForageForm.Melon:Round(8.3f,11.61f,5.81f,4.52f,6.65f,7,2.1f);break;
            case ForageForm.Tomato:Round(7.49f,11.64f,5.37f,4.31f,5.94f,5,1.94f);break;
            case ForageForm.Blueberry:Round(7.67f,10.77f,4.58f,3.61f,4.58f,0,0);break;
            case ForageForm.Starfruit:Star();break;
            case ForageForm.Pumpkin:Pumpkin();break;
            case ForageForm.Cranberries:Berries(false);break;
            case ForageForm.Cherry:Berries(true);break;
            case ForageForm.Strawberry:Cone(8.07f,12.67f,5.29f,3.57f,6.37f,6,1.64f);break;
            case ForageForm.SweetGemBerry:Cone(7.91f,13.06f,3.54f,2.75f,7.03f,5,1.35f);break;
            case ForageForm.AncientFruit:Cone(7.99f,12.25f,4.8f,3.65f,7.45f,7,2.1f);break;
            case ForageForm.Apple:Split(7.45f,11.79f,5.14f,4.15f,6.27f,false);break;
            case ForageForm.Apricot:Round(8.45f,11.32f,2.14f,1.93f,2.96f,0,0);break;
            case ForageForm.Orange:Round(7.72f,11.95f,5.16f,4.78f,7.24f,2,1.57f);break;
            case ForageForm.Peach:Split(7.78f,11.76f,4.24f,3.57f,6.47f,true);break;
            case ForageForm.Pomegranate:Pomegranate();break;
            case ForageForm.Banana:Banana();break;
            case ForageForm.Pineapple:Pineapple();break;
            case ForageForm.Mango:Mango();break;
            case ForageForm.Powdermelon:Round(8.08f,11.60f,5.23f,4.22f,6.90f,4,2.75f);break;
        }
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        void Turn(Vector3 foot,float w,float d,params Ring[] rings)=>
            PickupVessel.Turn(faces,foot,w,d,22,false,rings);
        void Leaf(Vector3 start,Vector3 tip,float breadth,float arch)=>
            PlantGeometry.Blade(faces,start,tip,breadth,arch);
        void Stem(Vector3 start,Vector3 tip,float a,float b)=>
            PlantGeometry.Stem(faces,start,tip,a,b);

        void Round(float x,float row,float w,float d,float h,int leaves,float spread)
        {
            var foot=At(x,row,0);
            Turn(foot,w,d,new(0,.46f),new(h*.13f,.70f),new(h*.35f,.95f),new(h*.53f,1),
                new(h*.79f,.81f),new(h*.95f,.50f),new(h,.11f));
            Crown(foot+Vector3.UnitZ*h,leaves,spread);
        }

        void Cone(float x,float row,float w,float d,float h,int leaves,float spread)
        {
            var foot=At(x,row,0);
            Turn(foot,w,d,new(0,.20f),new(h*.21f,.48f),new(h*.43f,.79f),
                new(h*.68f,1),new(h*.86f,.91f),new(h*.96f,.67f),new(h,.29f));
            Crown(foot+Vector3.UnitZ*(h-.19f),leaves,spread);
        }

        void Crown(Vector3 start,int leaves,float spread)
        {
            if(leaves==0)return;
            Stem(start,start+new Vector3(-.41f,-.25f,1.05f),.42f,.18f);
            for(int i=0;i<leaves;i++)
            {
                float t=MathF.Tau*(i+.16f)/leaves;
                Leaf(start,start+new Vector3(Cos(t)*spread*1.6f,Sin(t)*spread,.72f+i%2*.52f),
                    spread*.51f,.52f);
            }
        }

        void Split(float x,float row,float w,float d,float h,bool peach)
        {
            var foot=At(x,row,0);
            // Two unequal lobes leave a shallow crease and hold the stem
            // lower than the shoulders of the fruit.
            PlantGeometry.Lobe(faces,foot+new Vector3(-w*.26f,-.41f,h*.46f),new(w*.74f,d*.94f,h*.46f));
            PlantGeometry.Lobe(faces,foot+new Vector3(w*.25f,.23f,h*.50f),new(w*.74f,d,h*.50f));
            var saddle=foot+new Vector3(-.27f,-.42f,h*.89f);
            Stem(saddle,saddle+new Vector3(-.63f,-.34f,peach?1.37f:1.61f),.45f,.22f);
            if(peach)Leaf(saddle,new Vector3(saddle.X+2.52f,saddle.Y+.14f,saddle.Z+1.55f),1.1f,.42f);
        }

        void Pomegranate()
        {
            var foot=At(7.96f,11.7f,0);
            Turn(foot,4.83f,3.94f,new(0,.56f),new(.41f,.73f),new(2.18f,.98f),new(3.80f,1),
                new(5.46f,.79f),new(6.65f,.49f),new(7.08f,.34f),new(7.12f,.20f),new(6.48f,.15f));
            for(int i=0;i<5;i++)
            {
                float angle=MathF.Tau*i/5;
                var r=new Vector3(Cos(angle),Sin(angle),0);
                Leaf(foot+r*.76f+Vector3.UnitZ*6.03f,foot+r*1.89f+Vector3.UnitZ*7.5f,.47f,.35f);
            }
        }

        void Berries(bool cherry)
        {
            var centers=cherry
                ?new (float X,float Row,float Z,float Radius)[]{(4.68f,11.92f,2.15f,2.60f),(10.7f,9.74f,2.51f,2.93f)}
                :new (float X,float Row,float Z,float Radius)[]{(4.35f,10.8f,1.81f,2.27f),(8.6f,11.98f,1.78f,2.27f),(10.53f,8.4f,1.98f,2.27f)};
            var joint=At(cherry?9.70f:8.62f,cherry?4.13f:6.32f,cherry?6.3f:3.72f);
            foreach(var (x,row,z,r) in centers)
            {
                var basePoint=At(x,row,z);
                PlantGeometry.Lobe(faces,basePoint,new(r,r*.84f,z));
                Stem(basePoint+Vector3.UnitZ*(z*.79f),joint,cherry?.38f:.31f,.25f);
            }
            Leaf(joint,joint+new Vector3(3.04f,.76f,1.52f),1.25f,.56f);
            if(!cherry)Leaf(joint,joint+new Vector3(-4.24f,-.59f,1.0f),.92f,.64f);
        }

        void Star()
        {
            var foot=At(7.8f,10.70f,0);
            const int edges=20;
            float center=5.51f*Cos(PI/5);
            Vector3 Rim(int i,float scale,float y)
            {
                float angle=MathF.Tau*i/edges;
                float r=(i%4) switch {0=>1,2=>.51f,_=>.71f};
                return foot+new Vector3(6.68f*r*scale*Sin(angle),y,center+5.51f*r*scale*Cos(angle));
            }
            for(int i=0;i<edges;i++)
            {
                var a=Rim(i,.68f,-3.81f);var b=Rim(i+1,.68f,-3.81f);
                var c=Rim(i+1,1,-2.34f);var d=Rim(i,1,-2.34f);
                var e=Rim(i,.98f,1.33f);var f=Rim(i+1,.98f,1.33f);
                var g=Rim(i,.83f,2.41f);var h=Rim(i+1,.83f,2.41f);
                SpriteProfiles.Quad(faces,a,b,c,d);
                SpriteProfiles.Quad(faces,d,c,f,e);
                SpriteProfiles.Quad(faces,e,f,h,g);
                PickupVessel.Cap(faces,foot+new Vector3(0,-3.81f,center),b,a);
                PickupVessel.Cap(faces,foot+new Vector3(0,2.41f,center),g,h);
            }
        }

        void Pumpkin()
        {
            var foot=At(7.98f,12.34f,0);
            var rings=new Ring[]{new(0,.66f),new(.82f,.87f),new(2.51f,1),new(4.68f,.98f),new(6.56f,.73f),new(7.36f,.32f)};
            const int sides=40;
            Vector3 Rim(int i,Ring ring)
            {
                float angle=MathF.Tau*i/sides;
                float radius=ring.Scale*(1+.074f*Cos(10*angle));
                return foot+new Vector3(Cos(angle)*6.37f*radius,Sin(angle)*4.77f*radius,ring.Z);
            }
            for(int i=0;i<sides;i++)
            {
                for(int j=0;j<rings.Length-1;j++)
                    SpriteProfiles.Quad(faces,Rim(i,rings[j]),Rim(i+1,rings[j]),
                        Rim(i+1,rings[j+1]),Rim(i,rings[j+1]));
                PickupVessel.Cap(faces,foot,Rim(i+1,rings[0]),Rim(i,rings[0]));
                PickupVessel.Cap(faces,foot+Vector3.UnitZ*rings[^1].Z,Rim(i,rings[^1]),Rim(i+1,rings[^1]));
            }
            Stem(foot+Vector3.UnitZ*7.04f,foot+new Vector3(-1.18f,-.61f,9.13f),.72f,.29f);
        }

        void Pineapple()
        {
            var foot=At(8.28f,13.12f,0);
            Turn(foot,4.14f,3.83f,new(0,.51f),new(.83f,.85f),new(2.41f,1),new(4.34f,.96f),
                new(5.97f,.78f),new(6.80f,.43f),new(7.05f,.23f));
            var crest=foot+Vector3.UnitZ*6.46f;
            for(int i=0;i<8;i++)
            {
                float angle=(i+.28f)*MathF.Tau/8;
                var end=crest+new Vector3(Cos(angle)*(3.9f+i%2),Sin(angle)*3.38f,2.88f+(i%3)*.72f);
                Leaf(crest,end,1.02f,.93f);
            }
            Leaf(crest,crest+new Vector3(-.37f,-.94f,6.27f),.78f,.32f);
        }

        void Mango()
        {
            var low=At(4.86f,12.57f,2.28f);
            var shoulder=At(10.30f,7.42f,3.52f);
            var axis=Vector3.Normalize(shoulder-low);
            float size=Vector3.Distance(low,shoulder),heel=.94f;
            float depth=(low.Z+heel*axis.Z)/MathF.Sqrt(1-axis.Z*axis.Z);
            PickupVessel.Bottle(faces,low,shoulder,4.56f,depth,new(0,.23f),new(heel*.62f,.83f),
                new(heel,1),new(size*.65f,.99f,.29f),new(size*.94f,.67f,.39f),new(size+.87f,.17f,.53f));
        }

        void Banana()
        {
            var spine=new[]{At(4.44f,13.34f,.77f),At(7.67f,12.16f,1.58f),At(10.86f,9.67f,2.17f),
                At(11.04f,6.57f,2.74f),At(8.91f,3.97f,3.18f),At(6.32f,3.10f,3.35f)};
            float[] radii={.77f,1.58f,1.8f,1.71f,1.37f,.39f};
            const int sides=10;
            Vector3 Rim(int i,int row)
            {
                var tangent=Vector3.Normalize(spine[Math.Min(row+1,spine.Length-1)]-spine[Math.Max(0,row-1)]);
                var across=Vector3.Normalize(Vector3.Cross(tangent,Vector3.UnitZ));
                var up=Vector3.Cross(tangent,across);
                float angle=MathF.Tau*i/sides;
                return spine[row]+radii[row]*(Cos(angle)*across+.89f*Sin(angle)*up);
            }
            for(int i=0;i<sides;i++)
            {
                for(int j=0;j<spine.Length-1;j++)
                    SpriteProfiles.Quad(faces,Rim(i,j),Rim(i+1,j),Rim(i+1,j+1),Rim(i,j+1));
                PickupVessel.Cap(faces,spine[0],Rim(i+1,0),Rim(i,0));
                PickupVessel.Cap(faces,spine[^1],Rim(i,spine.Length-1),Rim(i+1,spine.Length-1));
            }
            // The lowest part of the curve is the contact, not the stem.
            float bottom=faces.Min(f=>Min(f.A.Z,Min(f.B.Z,f.C.Z)));
            var settle=new Vector3(0,-bottom,-bottom);
            for(int i=0;i<faces.Count;i++)
            {
                var f=faces[i];
                faces[i]=f with {A=f.A+settle,B=f.B+settle,C=f.C+settle};
            }
        }
    }
}
