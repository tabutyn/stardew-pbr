using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// Limbs start from the painted forks and extend into different depth
// planes. A round cross section continues through each bend.
internal static class BareTreeGeometry
{
    readonly record struct Joint(float X,float Row,float Depth,float Radius);

    internal static Structure Build(WildTreeProfile profile,int width,int height,int left,int foot,byte[] mask,bool detached=false)
    {
        var faces=new List<Facet>();
        switch(profile.Form)
        {
            case WildTreeForm.BareOak:Oak(false);break;
            case WildTreeForm.BareMaple:Maple(false);break;
            case WildTreeForm.BareMahogany:Mahogany();break;
            case WildTreeForm.BareRainOak:Oak(true);break;
            case WildTreeForm.BareRainMaple:Maple(true);break;
            case WildTreeForm.Fiddlehead:Fiddlehead();break;
        }
        if(profile.Mirror)PlantGeometry.Mirror(faces,WildTreeGeometry.Width-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:detached ? .25f : 0,
            tree:true,separateShadowParts:true,physicalStencil:detached || profile.Form!=WildTreeForm.Fiddlehead);

        Vector3 Position(Joint j)
        {
            // Near and rear branches occupy different planes around the
            // trunk. Increase separation gradually above the planted foot.
            float depth=j.Depth;
            if(profile.Form!=WildTreeForm.Fiddlehead)
                depth+=(depth+10)*.52f*Math.Clamp((82-j.Row)/32,0,1);
            return ArtCamera.Surface(j.X-left,j.Row-WildTreeGeometry.Height+foot,
                Max(0,WildTreeGeometry.Height-j.Row+depth));
        }

        void Oak(bool rain)
        {
            Branch(new(24,95,-1,5.4f),new(22,81,-6,5.3f),new(23.5f,68,-9,5.45f),
                new(24,53,-10,4.7f),new(24,36,-11,4.25f),new(23.5f,19,-12,3.6f),
                new(21.4f,5,-12,1.5f),new(19,1,-11,.52f));
            Branch(new(23.5f,55,-10,3.4f),new(13.6f,52,-5,2.75f),new(7,45,-2,1.3f),
                new(3.2f,40,0,.65f));
            Branch(new(24.8f,54,-9,3.65f),new(33.4f,48,-14,2.65f),
                new(40.6f,45,-18,1.45f),new(46,47,-19,.5f));
            Branch(new(23.3f,41,-11,2.85f),new(14.5f,35,-7,2.15f),
                new(8.3f,30,-4,1.1f),new(3.3f,23,-4,.5f));
            Branch(new(24.7f,35,-11,2.75f),new(31.3f,28,-16,2.15f),
                new(37.5f,20,-18,1.05f),new(40,11,-20,.55f));
            Branch(new(24,23,-11,2.25f),new(15.8f,16,-15,1.8f),
                new(10.4f,9,-18,.85f),new(9,2,-18,.35f));
            Branch(new(23.7f,18,-11,2.1f),new(29.4f,12,-9,1.4f),new(36,8,-8,.45f));
            if(rain)
            {
                Branch(new(22.4f,63,-9,3.5f),new(14.8f,57,-2,2.5f),new(9.6f,59,2,2.05f));
                Curl(7.3f,63,1,5.5f,1.65f,-.8f,1.34f);
                Branch(new(24.5f,64,-9,3.7f),new(36,62,-15,2.1f),
                    new(43,64,-17,1.5f),new(45,71,-18,.75f));
            }
        }

        void Maple(bool rain)
        {
            Branch(new(24,95,-1,5.4f),new(23.4f,77,-6.4f,4.7f),new(25,64,-8.8f,4.35f),
                new(25.7f,51,-10,4.15f),new(24.4f,34,-11,3.95f),
                new(23.2f,18,-10,3.05f),new(23.7f,3,-10,1.35f));
            Branch(new(25,62,-9,3.25f),new(14,56,-4,2.7f),new(6,50,.5f,1.4f),
                new(3.8f,46,1.7f,.6f));
            Branch(new(26,58,-9,3.25f),new(33.6f,52,-5,1.9f),new(39.3f,43,-1,1.1f),
                new(46,38,-1.5f,.55f));
            Branch(new(25.5f,52,-10,2.95f),new(17,41,-16,2.15f),
                new(11.5f,38,-20,1.25f),new(6.3f,30,-21.2f,.7f));
            Branch(new(25,42,-11,2.7f),new(32,37,-16,1.8f),new(37.5f,32,-19,1.2f),
                new(45,26,-20,.6f));
            Branch(new(23.8f,30,-11,2.5f),new(16.8f,26,-8,1.75f),new(9,17,-7,.85f));
            Branch(new(24.2f,24,-11,2.35f),new(31,19,-10,1.7f),new(35.5f,11,-11.5f,.8f));
            Branch(new(23.3f,17,-10,2),new(15.5f,12,-12,1.4f),new(11,5,-13.6f,.5f));
            if(rain)
            {
                Branch(new(24.9f,65,-9,3.2f),new(29.5f,61,-6.5f,2.25f),
                    new(41,56,-5,1.1f),new(46,55,-5,.5f));
                Branch(new(25.2f,62,-9,3),new(17,55,-16,2.25f),new(15.8f,44,-17,.65f));
            }
        }

        void Mahogany()
        {
            Branch(new(24,95,-1,6),new(24,80,-6.2f,5.15f),new(23.3f,64,-8,5.6f),
                new(24.5f,49,-9.55f,5.4f),new(24.2f,31,-10,4.6f),new(23.9f,12,-9,2.5f),
                new(22,6,-9,.6f));
            Branch(new(23.6f,60,-8.55f,3.8f),new(15,53,-3,3.1f),new(9.3f,43,1,1.75f),
                new(5.7f,40,2,.7f));
            Branch(new(24.5f,58,-9,4),new(32.2f,55,-13,3.1f),new(39.8f,56,-17,1.8f),
                new(45.3f,57,-17.5f,.8f));
            Branch(new(23.8f,48,-10,3.6f),new(16.8f,36,-15.75f,2.95f),
                new(12.5f,24,-19,1.75f),new(6.2f,17,-21,.6f));
            Branch(new(25.6f,46,-10,3.2f),new(32.5f,39,-6,2.75f),
                new(39,36,-3.5f,1.45f),new(45,38,-4,.63f));
            Branch(new(24,34,-10,3.25f),new(31,26,-13,2.45f),new(38.5f,24,-17,1.2f),
                new(43.8f,29,-17.6f,.55f));
            Branch(new(23.4f,32,-10,2.8f),new(21.8f,21,-13.8f,1.9f),new(18,11,-15,.5f));
        }

        void Fiddlehead()
        {
            Branch(new(24,95,-1,4.8f),new(25,81,-4.55f,5.1f),new(24.8f,67,-6,5.25f),
                new(23.6f,53,-6.8f,4.9f),new(23.25f,39,-6.25f,4.55f),new(22,25,-6,4.4f),
                new(21,17,-6,3.95f),new(19.65f,14.25f,-6,3.3f));
            Curl(30.5f,14.25f,-6,10.85f,3.3f,PI,1.7f);
            Branch(new(23.45f,58,-6.6f,2.75f),new(19.5f,53,-10,2.55f),new(17,47,-11.6f,2.1f));
            Curl(14.5f,43.8f,-11.75f,4.2f,1.9f,1.0f,1.28f);
            Branch(new(26.7f,75,-5.4f,2.75f),new(30.75f,69,-1.8f,2.4f),new(32.4f,64,-.6f,1.95f));
            Curl(35.15f,63,-.5f,3.4f,1.75f,PI*.92f,1.24f);
        }

        void Curl(float x,float row,float depth,float radius,float thickness,float angle,float turns)
        {
            const int steps=24;
            var path=new Joint[steps+1];
            for(int i=0;i<=steps;i++)
            {
                float t=i/(float)steps;
                float phi=angle+t*Tau*turns;
                float r=radius*(1-.93f*t);
                path[i]=new(x+Cos(phi)*r,row+Sin(phi)*r,
                    depth+.22f*r*(Cos(phi)-Cos(angle))+thickness*t,
                    thickness*(1-.75f*t));
            }
            Branch(path);
        }

        void Branch(params Joint[] joints)
        {
            const int sides=8;
            var rings=new Vector3[joints.Length,sides];
            var axis=joints.Select(Position).ToArray();
            for(int j=0;j<axis.Length;j++)
            {
                var direction=Vector3.Normalize(axis[Math.Min(axis.Length-1,j+1)]-axis[Math.Max(0,j-1)]);
                var sideways=Vector3.Normalize(Vector3.Cross(Vector3.UnitY,direction));
                var across=Vector3.Cross(direction,sideways);
                for(int i=0;i<sides;i++)
                {
                    float angle=i*Tau/sides;
                    var radial=Cos(angle)*sideways+Sin(angle)*across*.8f;
                    rings[j,i]=axis[j]+radial*joints[j].Radius;
                    rings[j,i].Z=Max(0,rings[j,i].Z);
                }
            }
            for(int i=0;i<sides;i++)
            {
                int next=(i+1)%sides,end=axis.Length-1;
                for(int j=0;j<end;j++)
                    SpriteProfiles.Quad(faces,rings[j,i],rings[j,next],rings[j+1,next],rings[j+1,i]);
                Disc(axis[0],rings[0,next],rings[0,i]);
                Disc(axis[end],rings[end,i],rings[end,next]);
            }
        }

        void Disc(Vector3 a,Vector3 b,Vector3 c)
        {
            var normal=Vector3.Cross(b-a,c-a);
            if(normal.LengthSquared()>1e-8f)faces.Add(new(a,b,c,Vector3.Normalize(normal)));
        }
    }
}
