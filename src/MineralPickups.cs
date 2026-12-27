using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal static class MineralPickups
{
    readonly record struct Band(float Height,float Radius,float Lean=0);

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 Point(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        Vector3 Ground(float x,float row)=>Point(x,row,0);
        switch(art)
        {
            case ForageForm.Emerald:
                Crown(Ground(7.95f,10.1f),4.7f,2.9f,8,.29f,0,
                    new(0,.34f),new(1.7f,.72f),new(2.9f,1),new(4.55f,.68f),new(4.85f,.50f));
                break;
            case ForageForm.Aquamarine:
                Crown(Ground(8.18f,10.6f),5.45f,4.0f,10,.24f,.1f,
                    new(0,.49f),new(1.65f,.83f),new(3.5f,1),new(5.15f,.86f),new(6.05f,.55f));
                break;
            case ForageForm.Ruby:
                Crown(Ground(7.95f,10.15f),4.15f,3.28f,8,.29f,.08f,
                    new(0,.48f),new(1.72f,.78f),new(4.35f,1),new(6.25f,.77f),new(7.15f,.51f,-.31f));
                break;
            case ForageForm.Amethyst:
                Crown(Ground(6.25f,10.95f),4.85f,3.48f,8,.20f,.1f,
                    new(0,.55f),new(2.5f,1),new(4.5f,.8f),new(5.45f,.50f,-.35f));
                Crown(Ground(10.15f,8.8f),4.68f,3.92f,7,.52f,.13f,
                    new(0,.46f),new(2.35f,.86f),new(3.92f,1),new(5.9f,.60f),new(6.35f,.34f));
                break;
            case ForageForm.Topaz:
                Crown(Ground(8.05f,11.6f),5.35f,4.23f,10,.24f,.11f,
                    new(0,.55f),new(1.22f,.91f),new(2.7f,1),new(4.0f,.70f),new(4.55f,.45f));
                break;
            case ForageForm.Jade:
                Crown(Ground(8.38f,11.24f),4.0f,3.25f,14,.12f,.13f,
                    new(0,.49f),new(1.22f,.83f),new(3.92f,1),new(5.9f,.68f,-.28f),
                    new(7.27f,.43f,-.53f),new(7.82f,.16f,-.67f));
                break;
            case ForageForm.Diamond:
                Crown(Ground(7.94f,10.9f),6.0f,4.35f,8,.39f,0,
                    new(0,.18f),new(1.9f,.55f),new(3.8f,1),new(4.65f,.94f),
                    new(6.2f,.59f),new(6.46f,.41f));
                break;
            case ForageForm.PrismaticShard:
                Crown(Ground(7.9f,10.75f),6.8f,4.85f,10,.32f,.08f,
                    new(0,.43f),new(1.75f,.69f),new(4.4f,1),new(6.15f,.96f),
                    new(8.02f,.60f,.38f),new(8.3f,.32f,.48f));
                break;
            case ForageForm.Quartz:
            case ForageForm.FireQuartz:
                Quartz(art==ForageForm.FireQuartz);
                break;
            case ForageForm.FrozenTear:
                Crown(Ground(7.4f,11.23f),3.3f,2.53f,14,.21f,.06f,
                    new(0,.37f),new(1.42f,.94f),new(3.38f,1),new(4.6f,.7f,-.16f),
                    new(6.7f,.33f,-.42f),new(7.75f,.07f,-.52f));
                break;
            case ForageForm.EarthCrystal:
                Crown(Ground(8.0f,11.3f),4.77f,3.11f,7,.06f,.14f,
                    new(0,.3f),new(1.45f,.63f),new(2.9f,1),new(4.9f,.70f),new(5.72f,.30f,-.23f));
                break;
            case ForageForm.Geode:
                Crown(Ground(8.52f,11.4f),4.8f,3.25f,13,.07f,.15f,
                    new(0,.48f),new(1.47f,.83f),new(3.37f,1),new(4.08f,.93f),
                    new(4.52f,.99f),new(6.27f,.78f,-.2f),new(7.65f,.49f,-.45f),new(8.12f,.16f,-.68f));
                break;
            case ForageForm.FrozenGeode:
                Crown(Ground(8.04f,11.8f),4.97f,3.65f,7,.24f,.08f,
                    new(0,.74f),new(1.17f,.98f),new(2.33f,1),new(4.31f,.79f),
                    new(6.02f,.58f,-.31f),new(8.43f,.28f,-.52f),new(9.22f,.08f,-.47f));
                break;
            case ForageForm.MagmaGeode:
                Crown(Ground(8.9f,11.75f),4.55f,3.55f,11,.17f,.19f,
                    new(0,.53f),new(1.62f,.87f),new(3.26f,1),new(4.15f,.93f),
                    new(4.67f,.99f),new(6.5f,.83f,-.25f),new(7.95f,.44f,-.33f),new(8.2f,.16f,-.29f));
                break;
            case ForageForm.OmniGeode:
                Crown(Ground(8.03f,10.65f),7.82f,5.62f,13,.13f,.20f,
                    new(0,.46f),new(1.85f,.76f),new(3.46f,1),new(4.7f,.95f),
                    new(6.65f,.81f,-.15f),new(7.72f,.6f,-.40f),new(8.51f,.30f,-.43f));
                break;
            case ForageForm.Bar:Ingot(11.3f,5.95f,3.55f,.9f);break;
            case ForageForm.IridiumBar:Ingot(11.65f,6.6f,3.75f,1.13f);break;
            case ForageForm.RefinedQuartz:Ingot(10.02f,3.88f,2.8f,.78f);break;
            case ForageForm.RadioactiveBar:Ingot(12.22f,6.5f,4.0f,1.05f);break;
            case ForageForm.CopperOre:
                Crown(Ground(8.2f,9.75f),2.23f,1.63f,7,.21f,.17f,
                    new(0,.41f),new(.76f,.86f),new(1.64f,1),new(2.32f,.62f,-.32f),new(2.68f,.20f,-.43f));
                Crown(Ground(8.88f,7.95f),1.5f,1.17f,6,.32f,.1f,
                    new(0,.55f),new(1.05f,1),new(1.85f,.62f));
                break;
            case ForageForm.IronOre:
                Crown(Ground(6.74f,9.5f),2.36f,2.21f,8,.13f,.12f,
                    new(0,.49f),new(1.04f,.88f),new(2.35f,1),new(3.77f,.73f),new(4.5f,.34f,-.24f));
                Crown(Ground(9.73f,10.15f),2.02f,1.49f,7,.42f,.13f,
                    new(0,.42f),new(.83f,1),new(1.84f,.93f),new(2.58f,.47f,.21f));
                break;
            case ForageForm.Coal:
                Crown(Ground(7.7f,10.3f),3.17f,2.43f,9,.33f,.21f,
                    new(0,.58f),new(1.1f,.99f),new(2.68f,.96f),new(3.72f,.72f,.39f),new(4.2f,.34f,.47f));
                Crown(Ground(9.65f,10.77f),1.6f,1.28f,7,.27f,.13f,
                    new(0,.50f),new(.74f,1),new(2.08f,.79f),new(2.54f,.42f,.18f));
                break;
            case ForageForm.GoldOre:
                Crown(Ground(7.92f,10.55f),3.07f,2.49f,10,.2f,.20f,
                    new(0,.46f),new(1.12f,.81f),new(2.2f,1),new(3.29f,.82f),new(4.0f,.62f,-.32f));
                break;
            case ForageForm.IridiumOre:
                Crown(Ground(7.97f,10.11f),2.86f,2.33f,8,.35f,.17f,
                    new(0,.39f),new(.86f,.78f),new(1.61f,1),new(2.33f,.85f),new(3.07f,.49f));
                Spike(Point(7.56f,9.54f,1.38f),Point(7.15f,6.45f,3.75f),1.15f,.28f,5,.18f);
                Spike(Point(8.42f,9.8f,1.39f),Point(10.9f,8.5f,2.63f),1.04f,.35f,5,.19f);
                Spike(Point(6.64f,10.11f,.94f),Point(4.92f,10.12f,1.7f),1.16f,.28f,5,.35f);
                break;
            case ForageForm.RadioactiveOre:
                Crown(Ground(8.02f,10.3f),2.85f,2.45f,11,.10f,.19f,
                    new(0,.43f),new(.98f,.85f),new(2.31f,1),new(3.61f,.80f),new(4.31f,.47f,-.2f));
                break;
            case ForageForm.CinderShard:Cinder();break;
        }
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        void Ingot(float length,float breadth,float rise,float clip)
        {
            // All three planes use the same diagonal in world space.
            // The smaller flat top and clipped corners retain the mold
            // edge without changing the planted footprint.
            var center=Ground(8.02f,10.41f);
            var along=Vector3.Normalize(new Vector3(.675f,-.738f,0));
            var across=new Vector3(-along.Y,along.X,0);
            Vector2[] corners=new Vector2[8];
            float east=length*.5f,north=breadth*.5f;
            corners[0]=new(east,north-clip);
            corners[1]=new(east-clip,north);
            corners[2]=new(-east+clip,north);
            corners[3]=new(-east,north-clip);
            corners[4]=new(-east,-north+clip);
            corners[5]=new(-east+clip,-north);
            corners[6]=new(east-clip,-north);
            corners[7]=new(east,-north+clip);

            Vector3 Corner(int i,float height,float scale)
            {
                var v=corners[i%8];
                return center+scale*(along*v.X+across*v.Y)+Vector3.UnitZ*height;
            }
            for(int i=0;i<8;i++)
            {
                var foot=Corner(i,0,.83f);var nextFoot=Corner(i+1,0,.83f);
                var lower=Corner(i,rise*.26f,1);var nextLower=Corner(i+1,rise*.26f,1);
                var bevel=Corner(i,rise*.79f,.93f);var nextBevel=Corner(i+1,rise*.79f,.93f);
                var crown=Corner(i,rise,.79f);var nextCrown=Corner(i+1,rise,.79f);
                SpriteProfiles.Quad(faces,foot,nextFoot,nextLower,lower);
                SpriteProfiles.Quad(faces,lower,nextLower,nextBevel,bevel);
                SpriteProfiles.Quad(faces,bevel,nextBevel,nextCrown,crown);
                Cap(center,nextFoot,foot);
                Cap(center+Vector3.UnitZ*rise,crown,nextCrown);
            }
        }

        void Cinder()
        {
            Lobe(Point(8.15f,12.7f,1.22f),new(3.56f,2.28f,1.22f));
            Spike(Point(7.1f,12.43f,1.39f),Point(7.65f,3.0f,8.75f),1.55f,.39f,5,.2f);
            Spike(Point(8.75f,12.1f,1.44f),Point(12.91f,6.24f,7.5f),1.62f,.48f,5,.32f);
            Spike(Point(6.93f,12.05f,1.25f),Point(3.76f,8.9f,4.37f),1.23f,.33f,5,.4f);
            Spike(Point(8.83f,13.19f,1.05f),Point(12.0f,13.81f,2.77f),1.08f,.29f,5,.18f);
            Spike(Point(6.61f,13.46f,.78f),Point(4.7f,14.39f,1.77f),.83f,.27f,5,.3f);
        }

        void Quartz(bool fire)
        {
            var stem=Point(7.15f,12.45f,1.29f);
            Spike(stem,Point(fire?8.8f:6.16f,4.7f,7.36f),2.47f,fire?.47f:.64f,6,.15f);
            Spike(Point(8.97f,13.08f,1.14f),Point(11.85f,8.25f,5.87f),
                fire?1.85f:1.71f,.39f,5,.32f);
            Spike(Point(5.75f,13.75f,1.05f),Point(2.27f,8.83f,3.91f),
                1.62f,.26f,5,.20f);
            Spike(Point(7.45f,14.2f,.68f),Point(fire?10.95f:9.53f,12,3.45f),
                1.35f,.46f,5,.14f);
            Lobe(Point(7.9f,13.33f,1.35f),new(3.75f,2.34f,1.35f));
        }

        void Crown(Vector3 center,float wide,float deep,int sides,float phase,float irregularity,params Band[] bands)
        {
            Vector3 Vertex(int i,int level)
            {
                var section=bands[level];
                float angle=phase+(i%sides)*Tau/sides;
                float rough=1+irregularity*(.61f*Cos(angle*3.0f)+.24f*Sin(angle*5));
                return center+new Vector3(section.Lean+wide*Cos(angle)*rough*section.Radius,
                    deep*Sin(angle)*rough*section.Radius,section.Height);
            }
            int last=bands.Length-1;
            for(int i=0;i<sides;i++)
            {
                for(int j=0;j<last;j++)
                    SpriteProfiles.Quad(faces,Vertex(i,j),Vertex(i+1,j),Vertex(i+1,j+1),Vertex(i,j+1));
                Cap(center+new Vector3(bands[0].Lean,0,bands[0].Height),Vertex(i+1,0),Vertex(i,0));
                Cap(center+new Vector3(bands[last].Lean,0,bands[last].Height),Vertex(i,last),Vertex(i+1,last));
            }
        }

        void Spike(Vector3 bottom,Vector3 tip,float radius,float point,int sides,float turn)
        {
            var axis=Vector3.Normalize(tip-bottom);
            var side=Vector3.Cross(Vector3.UnitZ,axis);
            side=side.LengthSquared()>.0001f?Vector3.Normalize(side):Vector3.UnitX;
            var across=Vector3.Cross(axis,side);
            Vector3 At(Vector3 center,float r,int i)
            {
                float a=i*Tau/sides+turn;
                var p=center+r*(Cos(a)*side+Sin(a)*across*.78f);
                p.Z=Max(0,p.Z);
                return p;
            }
            var shoulder=Vector3.Lerp(bottom,tip,.67f);
            var flared=Vector3.Lerp(bottom,tip,.33f);
            for(int i=0;i<sides;i++)
            {
                var a=At(bottom,radius*.76f,i);var b=At(bottom,radius*.76f,i+1);
                var c=At(flared,radius,i+1);var d=At(flared,radius,i);
                var e=At(shoulder,radius*.84f,i+1);var f=At(shoulder,radius*.84f,i);
                var g=At(tip,point,i+1);var h=At(tip,point,i);
                SpriteProfiles.Quad(faces,a,b,c,d);
                SpriteProfiles.Quad(faces,d,c,e,f);
                SpriteProfiles.Quad(faces,f,e,g,h);
                Cap(bottom,b,a);
                Cap(tip,h,g);
            }
        }

        void Cap(Vector3 center,Vector3 a,Vector3 b)
        {
            var n=Vector3.Cross(a-center,b-center);
            if(n.LengthSquared()>1e-8f)faces.Add(new(center,a,b,Vector3.Normalize(n)));
        }

        void Lobe(Vector3 p,Vector3 r)=>PlantGeometry.Lobe(faces,p,r);
    }
}
