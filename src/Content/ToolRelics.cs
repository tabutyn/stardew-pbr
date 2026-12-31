using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class ToolRelics
{
    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        switch(art)
        {
            case ForageForm.Arrowhead:Flint(false);break;
            case ForageForm.PrehistoricHandaxe:Flint(true);break;
            case ForageForm.ChewingStick:ChewingStick();break;
            case ForageForm.AncientSword:Sword();break;
            case ForageForm.RustySpoon:Spoon();break;
            case ForageForm.RustySpur:Radial(6,5.22f,4.41f,1.84f,.27f,.55f);break;
            case ForageForm.RustyCog:Radial(8,6.21f,4.44f,2.18f,.32f,.68f);break;
            case ForageForm.DriedStarfish:Radial(5,5.65f,4.63f,1.73f,0,.44f);break;
            case ForageForm.AncientSeed:
                PlantGeometry.Lobe(faces,At(8.0f,9.26f,.70f),new(1.04f,.93f,.70f));
                break;
            case ForageForm.PrehistoricTool:Tool();break;
            case ForageForm.Anchor:Anchor();break;
            case ForageForm.GlassShards:Glass();break;
            case ForageForm.BoneFlute:Flute();break;
        }
        PlantGeometry.Seat(faces);
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        void Tube(Vector3 a,Vector3 b,float width,float depth,float tip)
        {
            float length=Vector3.Distance(a,b);
            PickupVessel.Bottle(faces,a,b,width,depth,new(0,.77f),new(length*.13f,1),
                new(length*.81f,tip),new(length,tip*.76f));
        }

        void Flint(bool axe)
        {
            var center=At(axe?8.0f:7.85f,axe?10.37f:9.74f,0);
            Vector2[] edge=axe
                ?new[]{new Vector2(-4.08f,-.79f),new(-2.64f,-3.42f),new(.82f,-4.8f),new(3.03f,-2.13f),
                    new(4.01f,.13f),new(2.22f,1.88f),new(-.12f,2.80f),new(-3.04f,1.59f)}
                :new[]{new Vector2(-2.84f,.97f),new(-2.20f,-1.55f),new(-1.05f,-3.70f),new(1.08f,-2.17f),
                    new(2.58f,-.46f),new(1.79f,1.08f),new(1.11f,2.34f),new(-1.18f,2.39f)};
            Flakes(center,edge,axe?3.65f:2.73f);
        }

        void Flakes(Vector3 center,Vector2[] edge,float peak)
        {
            var ridge=center+new Vector3(-.31f,-.62f,peak);
            for(int i=0;i<edge.Length;i++)
            {
                int j=(i+1)%edge.Length;
                Vector3 a=center+new Vector3(edge[i],.25f+(i%3)*.19f);
                Vector3 b=center+new Vector3(edge[j],.25f+(j%3)*.19f);
                Vector3 c=center+new Vector3(edge[i]*.90f,0);
                Vector3 d=center+new Vector3(edge[j]*.90f,0);
                PickupVessel.Cap(faces,a,b,ridge);
                SpriteProfiles.Quad(faces,c,d,b,a);
                PickupVessel.Cap(faces,center,d,c);
            }
        }

        void ChewingStick()
        {
            var end=At(3.30f,12.66f,.99f);
            var fork=At(9.74f,7.64f,1.70f);
            Tube(end,fork,.99f,.96f,.76f);
            Tube(fork,At(12.94f,6.63f,1.73f),.71f,.67f,.72f);
            Tube(fork,At(9.79f,3.27f,2.79f),.71f,.66f,.70f);
            Tube(fork+new Vector3(-.21f,.61f,.18f),At(10.6f,9.57f,2.10f),.51f,.45f,.75f);
        }

        void Sword()
        {
            var knob=At(3.17f,12.94f,.86f);
            var guard=At(6.60f,9.78f,1.04f);
            var tip=At(13.50f,3.35f,1.78f);
            Tube(knob,guard,.86f,.86f,.83f);
            var across=Vector3.Normalize(Vector3.Cross(tip-guard,Vector3.UnitZ));
            Tube(guard-across*2.23f,guard+across*2.23f,.56f,.46f,.94f);

            var middle=Vector3.Lerp(guard,tip,.72f);
            var spine=Vector3.UnitZ*.52f;
            var nearL=guard-across*.94f;var nearR=guard+across*.94f;
            var farL=middle-across*.72f;var farR=middle+across*.72f;
            SpriteProfiles.Quad(faces,nearL,farL,middle+spine,guard+spine);
            SpriteProfiles.Quad(faces,guard+spine,middle+spine,farR,nearR);
            SpriteProfiles.Quad(faces,guard-spine,middle-spine,farL,nearL);
            SpriteProfiles.Quad(faces,nearR,farR,middle-spine,guard-spine);
            PickupVessel.Cap(faces,farL,tip,middle+spine);
            PickupVessel.Cap(faces,middle+spine,tip,farR);
            PickupVessel.Cap(faces,middle-spine,tip,farL);
            PickupVessel.Cap(faces,farR,tip,middle-spine);
        }

        void Spoon()
        {
            var bowl=At(4.40f,5.29f,0);
            PickupVessel.Turn(faces,bowl,2.14f,2.49f,18,false,new(0,.49f),new(.48f,.83f),new(1.03f,1),
                new(1.38f,.91f),new(1.37f,.67f),new(.67f,.43f));
            Tube(At(5.73f,7.14f,.96f),At(12.88f,13.41f,.66f),.63f,.53f,.74f);
        }

        void Radial(int points,float width,float depth,float z,float opening,float valley)
        {
            var foot=At(8.05f,10.95f,0);
            int count=points*4;
            Vector3 Rim(int i,float radius,float rise)
            {
                float a=Tau*i/count+.24f;
                return foot+new Vector3(radius*width*Cos(a),radius*depth*Sin(a),rise);
            }
            float Radius(int i)=>(i%4) switch {1 or 2=>1,_=>valley};
            for(int i=0;i<count;i++)
            {
                int j=i+1;
                var a=Rim(i,Radius(i)*.92f,0);var b=Rim(j,Radius(j)*.92f,0);
                var c=Rim(j,Radius(j),z*.66f);var d=Rim(i,Radius(i),z*.66f);
                var e=Rim(i,opening,z);var f=Rim(j,opening,z);
                SpriteProfiles.Quad(faces,a,b,c,d);
                if(opening<=0)
                {
                    PickupVessel.Cap(faces,d,c,e);
                    PickupVessel.Cap(faces,foot,b,a);
                    continue;
                }
                var g=Rim(i,opening,0);var h=Rim(j,opening,0);
                SpriteProfiles.Quad(faces,d,c,f,e);
                SpriteProfiles.Quad(faces,b,a,g,h);
                SpriteProfiles.Quad(faces,g,e,f,h);
            }
        }

        void Tool()
        {
            var heel=At(8.59f,13.52f,.91f);
            var grip=At(8.27f,8.74f,1.67f);
            var stirrup=At(6.72f,6.64f,2.19f);
            Tube(heel,grip,.92f,.89f,.90f);
            Tube(grip,stirrup,.91f,.87f,.79f);
            Flakes(At(6.17f,5.63f,.06f),
                new[]{new Vector2(-2.13f,-1.13f),new(-.47f,-2.17f),new(1.97f,-1.06f),new(2.43f,.61f),new(-.76f,1.72f)},2.82f);
        }

        void Anchor()
        {
            var foot=At(8.06f,12.04f,0);
            var neck=foot+new Vector3(0,-.23f,7.51f);
            PlantGeometry.Stem(faces,foot,neck,1.16f,.68f);
            var pair=foot+new Vector3(0,.01f,4.73f);
            Tube(pair-new Vector3(2.41f,0,0),pair+new Vector3(2.41f,0,0),.52f,.47f,.92f);
            for(int sign=-1;sign<=1;sign+=2)
            {
                var elbow=foot+new Vector3(sign*3.88f,.13f,1.12f);
                var end=foot+new Vector3(sign*5.43f,.69f,3.44f);
                Tube(foot+Vector3.UnitZ*.69f,elbow,.69f,.61f,.87f);
                Tube(elbow,end,.62f,.56f,.78f);
                PlantGeometry.Blade(faces,end-new Vector3(sign*.55f,-.22f,.66f),
                    end+new Vector3(-sign*1.21f,.2f,1.19f),.98f,.35f);
            }
            PickupVessel.Handle(faces,neck+Vector3.UnitZ*1.06f,1.43f,1.67f,.42f);
        }

        void Glass()
        {
            var edge=new[]{new Vector2(-1.38f,-.47f),new(.71f,-1.36f),new(1.49f,.43f),new(.18f,1.26f)};
            Flakes(At(5.55f,6.94f,0),edge,1.61f);
            Flakes(At(10.74f,6.91f,0),edge,1.93f);
            Flakes(At(7.54f,11.19f,0),edge,2.02f);
        }

        void Flute()
        {
            var end=At(3.0f,12.69f,1.01f);
            var tip=At(12.90f,3.25f,1.84f);
            float d=Vector3.Distance(tip,end);
            PickupVessel.Bottle(faces,end,tip,1.18f,1.01f,new(0,.87f),new(d*.08f,1),new(d*.55f,.88f),
                new(d*.90f,.71f),new(d,.74f),new(d,.49f),new(d-.80f,.41f));
        }
    }
}
