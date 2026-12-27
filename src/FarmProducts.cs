using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal static class FarmProducts
{
    readonly record struct Ring(float Z,float Scale,float Shift=0);

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        switch(art)
        {
            case ForageForm.Egg:Egg(8.05f,11.2f,2.85f,2.15f,5.1f,.18f);break;
            case ForageForm.LargeEgg:Egg(7.95f,11.65f,3.7f,2.8f,6.7f,-.28f);break;
            case ForageForm.DuckEgg:Egg(7.98f,12.25f,2.78f,2.2f,5.0f,-.29f);break;
            case ForageForm.VoidEgg:Egg(8.03f,11.88f,3.55f,2.62f,6.73f,-.12f);break;
            case ForageForm.GoldenEgg:Egg(7.55f,11.4f,3.15f,2.4f,5.72f,.15f);break;
            case ForageForm.DinosaurEgg:Egg(8.2f,10.7f,6.25f,4.67f,9.6f,-1.25f);break;
            case ForageForm.OstrichEgg:Egg(8.33f,12.0f,5.0f,3.91f,8.85f,-.92f);break;
            case ForageForm.CowMilk:Cow(false);break;
            case ForageForm.LargeCowMilk:Cow(true);break;
            case ForageForm.GoatMilk:Goat(false);break;
            case ForageForm.LargeGoatMilk:Goat(true);break;
            case ForageForm.Wool:Wool();break;
            case ForageForm.Cloth:Cloth();break;
            case ForageForm.DuckFeather:Feather();break;
            case ForageForm.RabbitFoot:RabbitFoot();break;
        }
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,
            separateShadowParts:true,physicalStencil:art==ForageForm.DuckFeather);

        void Egg(float x,float row,float wide,float deep,float z,float lean)
        {
            // The shoulder is wider near the bottom than the top. Roll
            // the crown towards the pointed end without moving its foot.
            Turn(At(x,row,0),wide,deep,20,false,
                new(0,.27f),new(z*.11f,.59f),new(z*.28f,.92f),new(z*.44f,1,lean*.1f),
                new(z*.61f,.91f,lean*.28f),new(z*.78f,.72f,lean*.58f),new(z*.93f,.42f,lean*.83f),
                new(z,.08f,lean));
        }

        void Cow(bool large)
        {
            var foot=At(8.15f,11.5f,0);
            float body=large?6.45f:6.2f, neck=large?8.22f:7.77f;
            Turn(foot,large?6.15f:4.95f,large?4.12f:3.55f,20,true,
                new(0,.8f),new(.63f,.95f),new(2.0f,1),new(body,.88f),
                new(body+.65f,.70f),new(neck,.63f),new(neck+.43f,.65f));
            Turn(foot,large?4.2f:3.3f,large?3.14f:2.69f,20,false,
                new(neck+.10f,.85f),new(neck+.62f,1),new(neck+1.95f,1),
                new(neck+2.38f,.9f),new(neck+2.38f,.67f),new(neck+2.08f,.62f));
        }

        void Goat(bool large)
        {
            var foot=At(large?9.18f:8.14f,large?11.15f:10.9f,0);
            Turn(foot,large?5.35f:4.75f,large?4.03f:3.46f,20,true,
                new(0,.8f),new(.65f,.97f),new(2.72f,1),new(5.48f,.94f),
                new(6.46f,.78f),new(7.48f,.62f),new(8.6f,.59f));
            Turn(foot+new Vector3(-.27f,0,0),large?3.08f:2.73f,2.25f,16,true,
                new(8.22f,.84f),new(8.72f,1),new(10.25f,.97f),new(10.58f,.86f));
            if(!large)return;
            Handle(At(3.55f,9.5f,4.3f),3.05f,1.92f,.73f);
        }

        void Handle(Vector3 middle,float wide,float tall,float thickness)
        {
            const int sides=18;
            Vector3 At(int i,bool inside,bool rear)
            {
                float angle=i*Tau/sides;
                float scale=inside?.59f:1;
                return middle+new Vector3(wide*scale*Cos(angle),rear?-thickness:thickness,tall*scale*Sin(angle));
            }
            for(int i=0;i<sides;i++)
            {
                var a=At(i,false,false);var b=At(i+1,false,false);
                var c=At(i+1,true,false);var d=At(i,true,false);
                var e=At(i,false,true);var f=At(i+1,false,true);
                var g=At(i+1,true,true);var h=At(i,true,true);
                SpriteProfiles.Quad(faces,a,d,c,b);
                SpriteProfiles.Quad(faces,e,f,g,h);
                SpriteProfiles.Quad(faces,a,b,f,e);
                SpriteProfiles.Quad(faces,d,h,g,c);
            }
        }

        void Wool()
        {
            Tuft(At(7.7f,9.96f,2.38f),new(5.35f,4.01f,2.38f));
            Tuft(At(4.7f,9.45f,2.02f),new(3.15f,2.9f,2.02f));
            Tuft(At(10.75f,10.73f,1.69f),new(3.45f,2.82f,1.69f));
            Tuft(At(8.86f,7.06f,3.44f),new(3.67f,2.28f,2.24f));
            Tuft(At(5.88f,6.05f,3.68f),new(3.14f,2.36f,1.98f));
        }

        void Cloth()
        {
            var center=At(8.1f,10.2f,0);
            Vector3 across=new(.73f,.683f,0),along=new(-.683f,.73f,0);
            Vector3 Corner(int i,float z,float widthScale)
            {
                float x=i is 0 or 3?-3.6f:3.6f;
                float y=i<2?-6.15f:6.15f;
                return center+widthScale*(x*across+y*along)+new Vector3(0,0,z);
            }
            for(int i=0;i<4;i++)
                SpriteProfiles.Quad(faces,Corner(i,0,.88f),Corner((i+1)%4,0,.88f),
                    Corner((i+1)%4,1.08f,1),Corner(i,1.08f,1));
            SpriteProfiles.Quad(faces,Corner(0,1.08f,1),Corner(1,1.08f,1),Corner(2,1.08f,1),Corner(3,1.08f,1));
            SpriteProfiles.Quad(faces,Corner(3,0,.88f),Corner(2,0,.88f),Corner(1,0,.88f),Corner(0,0,.88f));

            var roll=center+across*.65f;
            Cylinder(roll-along*5.85f+Vector3.UnitZ*2.72f,
                roll+along*5.8f+Vector3.UnitZ*2.53f,2.05f,1.72f);
        }

        void Feather()
        {
            var foot=At(1.58f,14.8f,.23f);
            var bow=At(7.32f,9.5f,.9f);
            var shoulder=At(9.64f,4.36f,2.34f);
            var end=At(5.1f,2.33f,2.8f);
            Cylinder(foot,bow,.52f,.43f);
            Cylinder(bow,shoulder,.43f,.31f);
            Cylinder(shoulder,end,.31f,.15f);
            PlantGeometry.Blade(faces,bow,At(4.42f,3.42f,1.95f),2.14f,1.7f);
            PlantGeometry.Blade(faces,bow,At(11.8f,5.1f,2.05f),2.2f,.96f);
            PlantGeometry.Blade(faces,shoulder,At(2.47f,3.72f,2.16f),2.26f,.93f);
        }

        void RabbitFoot()
        {
            var toe=At(3.4f,13.23f,.79f);
            var heel=At(10.46f,7.63f,1.88f);
            Cylinder(toe,heel,.97f,1.5f);
            Tuft(At(5.92f,11.35f,1.02f),new(2.65f,1.91f,1.02f));
            Tuft(At(7.8f,9.92f,1.47f),new(2.67f,2.18f,1.4f));
            Cylinder(heel,At(11.35f,7.02f,1.98f),1.72f,1.09f);
            Handle(At(12.25f,8.23f,2.05f),1.85f,1.4f,.50f);
        }

        void Turn(Vector3 foot,float width,float depth,int sides,bool squared,params Ring[] rings)
        {
            Vector3 Point(int i,Ring ring)
            {
                float angle=(i%sides)*Tau/sides;
                float u=Cos(angle),v=Sin(angle);
                if(squared){u=CopySign(Pow(Abs(u),.73f),u);v=CopySign(Pow(Abs(v),.73f),v);}
                return foot+new Vector3(ring.Shift+width*ring.Scale*u,depth*ring.Scale*v,ring.Z);
            }
            int end=rings.Length-1;
            for(int i=0;i<sides;i++)
            {
                for(int j=0;j<end;j++)
                    SpriteProfiles.Quad(faces,Point(i,rings[j]),Point(i+1,rings[j]),
                        Point(i+1,rings[j+1]),Point(i,rings[j+1]));
                Cap(foot+new Vector3(rings[0].Shift,0,rings[0].Z),Point(i+1,rings[0]),Point(i,rings[0]));
                Cap(foot+new Vector3(rings[end].Shift,0,rings[end].Z),Point(i,rings[end]),Point(i+1,rings[end]));
            }
        }

        void Cylinder(Vector3 start,Vector3 end,float a,float b)
        {
            const int sides=14;
            var axis=Vector3.Normalize(end-start);
            var across=Vector3.Normalize(Vector3.Cross(Vector3.UnitZ,axis));
            var up=Vector3.Cross(axis,across);
            Vector3 Point(Vector3 c,float r,int i)
            {
                float angle=i*Tau/sides;
                var p=c+r*(Cos(angle)*across+Sin(angle)*up*.84f);
                p.Z=Max(0,p.Z);
                return p;
            }
            for(int i=0;i<sides;i++)
            {
                var p=Point(start,a,i);var q=Point(start,a,i+1);
                var r=Point(end,b,i+1);var s=Point(end,b,i);
                SpriteProfiles.Quad(faces,p,q,r,s);
                Cap(start,q,p);
                Cap(end,s,r);
            }
        }

        void Cap(Vector3 a,Vector3 b,Vector3 c)
        {
            var n=Vector3.Cross(b-a,c-a);
            if(n.LengthSquared()>1e-8f)faces.Add(new(a,b,c,Vector3.Normalize(n)));
        }

        void Tuft(Vector3 center,Vector3 radii)=>PlantGeometry.Lobe(faces,center,radii);
    }
}
