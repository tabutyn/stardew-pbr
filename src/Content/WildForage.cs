using System.Numerics;

namespace StardewPBR;

internal static class WildForage
{
    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);

        switch(art)
        {
            case ForageForm.Morel or ForageForm.Chanterelle or ForageForm.Mushroom or
                 ForageForm.RedCap or ForageForm.PurpleCap or ForageForm.MagmaCap:
                Mushroom();
                break;
            case ForageForm.Salmonberry or ForageForm.Grape or ForageForm.Blackberry:
                BerryCluster();
                break;
            case ForageForm.SpiceBerry or ForageForm.Plum or ForageForm.Coconut or ForageForm.CactusFruit or
                 ForageForm.Hazelnut or ForageForm.CrystalFruit:
                Fruit();
                break;
            case ForageForm.Daffodil or ForageForm.Dandelion or ForageForm.SweetPea or ForageForm.Crocus or ForageForm.Holly:
                Flowers();
                break;
            case ForageForm.Fiddlehead:
                Fern();
                break;
            default:
                Roots();
                break;
        }
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,
            separateShadowParts:art is ForageForm.Morel or ForageForm.Chanterelle or ForageForm.Mushroom or
                ForageForm.RedCap or ForageForm.PurpleCap or ForageForm.MagmaCap,
            physicalStencil:art is ForageForm.Horseradish or ForageForm.Daffodil or ForageForm.Leek or ForageForm.Dandelion);

        void Mushroom()
        {
            var foot=At(8.05f,13.5f,0);
            float stem=art switch
            {
                ForageForm.Morel=>4.2f,ForageForm.Chanterelle=>4.8f,ForageForm.Mushroom=>4.2f,
                ForageForm.PurpleCap=>3.4f,_=>4.1f
            };
            float width=art is ForageForm.RedCap or ForageForm.PurpleCap?2.05f:1.48f;
            Layered(foot,width,width*.87f,12,false,(0,.7f),(.9f,1),(stem-.7f,.66f),(stem+.18f,.91f));
            var crown=foot+new Vector3(art==ForageForm.Morel?.54f:0,-.62f,stem-.34f);
            switch(art)
            {
                case ForageForm.Morel:
                    Layered(crown,3.68f,2.69f,14,true,(0,.67f),(1.35f,.96f),(3.54f,1),
                        (5.72f,.78f),(7.48f,.43f),(8.13f,.21f));
                    break;
                case ForageForm.Chanterelle:
                    Layered(crown,6.13f,4.29f,18,true,(0,.34f),(1.46f,.64f),(3.35f,.94f),
                        (4.1f,1),(4.48f,.91f),(3.35f,.74f),(2.89f,.44f));
                    break;
                case ForageForm.RedCap:
                    Layered(crown,5.99f,4.65f,18,false,(0,.61f),(.95f,.91f),(2.95f,1),
                        (4.99f,.91f),(6.65f,.54f),(7.0f,.28f));
                    break;
                case ForageForm.PurpleCap:
                    Layered(crown,6.56f,4.7f,18,false,(0,.74f),(.7f,1),(2.57f,.9f),
                        (4.65f,.6f),(5.25f,.36f));
                    break;
                case ForageForm.MagmaCap:
                    Layered(crown,6.33f,4.72f,18,true,(0,.65f),(.96f,.91f),(3.08f,1),
                        (5.52f,.85f),(6.57f,.54f),(7.05f,.31f));
                    foreach(var (x,y,z) in new[]{
                        (-2.85f,-.47f,5.52f),(1.98f,-1.69f,6.29f),(3.48f,.85f,4.79f),(-.65f,1.59f,6.14f)})
                        Bulb(crown+new Vector3(x,y,z),1.03f,.91f,.83f);
                    break;
                default:
                    Layered(crown,6.12f,4.46f,16,false,(0,.59f),(.88f,1),(2.68f,.91f),
                        (4.05f,.6f),(4.7f,.33f));
                    break;
            }
        }

        void BerryCluster()
        {
            bool grape=art==ForageForm.Grape;
            bool black=art==ForageForm.Blackberry;
            var baseBerry=At(6.7f,13.4f,1.82f);
            Bulb(baseBerry,2.28f,1.99f,1.82f);
            var bunch=new[]{
                (4.8f,11.58f,2.2f,2.19f),(7.85f,11.6f,3.31f,2.55f),(10.65f,10.85f,3.49f,2.08f),
                (5.35f,8.35f,4.0f,2.44f),(8.58f,7.73f,5.11f,2.62f),(11.68f,8.18f,4.92f,2.11f),
                (5.94f,5.5f,6.0f,2.13f),(9.07f,5.25f,6.4f,2.35f)
            };
            foreach(var (x,row,z,radius) in bunch)
            {
                float r=black?radius*.87f:radius;
                Bulb(At(x,row,z),r,r*(grape?.83f:.76f),r*.89f);
            }
            var top=At(9.8f,5.23f,7.4f);
            Stem(At(8,8.5f,4.95f),top,.55f,.36f);
            Leaf(top,At(12.85f,4.83f,8.5f),1.34f,.7f);
            if(grape || black)Leaf(top,At(6.88f,2.17f,7.8f),1.53f,.68f);
        }

        void Fruit()
        {
            switch(art)
            {
                case ForageForm.Coconut:
                    Layered(At(7.85f,10.75f,0),6.04f,4.91f,15,false,(0,.52f),(1.36f,.86f),
                        (3.89f,1),(6.78f,.94f),(8.83f,.62f),(9.51f,.32f));
                    break;
                case ForageForm.Hazelnut:
                    Layered(At(8,12.54f,0),5.88f,4.65f,12,true,(0,.27f),(1.65f,.56f),(4.65f,.89f),
                        (6.28f,1),(7.45f,.79f),(8.66f,.43f));
                    break;
                case ForageForm.Plum:
                    Bulb(At(8.04f,11.4f,3.52f),5.14f,3.82f,3.52f);
                    Stem(At(8.05f,6.25f,6.06f),At(8.8f,4.45f,7.77f),.47f,.33f);
                    Leaf(At(8.44f,5.15f,7.35f),At(11.36f,4.48f,8.02f),1.14f,.54f);
                    break;
                case ForageForm.CactusFruit:
                    Bulb(At(7.85f,10.55f,4.15f),6.42f,4.48f,4.15f);
                    Bulb(At(5.2f,9.4f,5.05f),3.04f,2.49f,3.11f);
                    Bulb(At(10.2f,9.8f,5.35f),3.15f,2.55f,2.99f);
                    FaceFlower(At(9.1f,4.35f,8.8f),1.75f,5,false);
                    break;
                case ForageForm.CrystalFruit:
                    Bulb(At(7.8f,11.2f,2.5f),3.52f,3.09f,2.5f);
                    Layered(At(7.87f,11.3f,1.4f),5.42f,3.89f,8,true,(0,.51f),(1.35f,.79f),
                        (4.3f,1),(6.07f,.73f),(6.7f,.51f));
                    Leaf(At(8,7.7f,6.7f),At(3.35f,4.15f,7.25f),1.45f,.74f);
                    Leaf(At(8,7.7f,6.7f),At(12.44f,4.05f,7.59f),1.57f,.67f);
                    Bulb(At(8.15f,6.0f,7.5f),1.18f,.98f,1.09f);
                    break;
                default:
                    Bulb(At(7.85f,11.15f,3.62f),5.75f,4.1f,3.62f);
                    var hub=At(8.44f,6.5f,6.8f);
                    Stem(At(8,9.6f,5.8f),hub,.65f,.38f);
                    Leaf(hub,At(3.07f,5.1f,7.6f),1.39f,.65f);
                    Leaf(hub,At(11.45f,3.6f,8.6f),1.33f,.63f);
                    Leaf(hub,At(13.2f,6.87f,8.1f),1.11f,.56f);
                    break;
            }
        }

        void Roots()
        {
            var foot=At(7.95f,12.35f,0);
            switch(art)
            {
                case ForageForm.Horseradish:
                    Bulb(At(7.82f,11.7f,3.02f),4.36f,3.52f,3.02f);
                    RootLeaves(At(8,8.1f,5.3f),4.75f,3.7f,6);
                    break;
                case ForageForm.Leek:
                    Bulb(At(8.35f,12.18f,2.65f),3.02f,2.53f,2.65f);
                    Stem(foot+Vector3.UnitZ*2,At(8,8.8f,6.2f),1.23f,.54f);
                    RootLeaves(At(8,8.8f,5.95f),5.5f,3.94f,7);
                    break;
                case ForageForm.Onion:
                    Bulb(At(4.2f,12.12f,1.7f),2.05f,1.52f,1.7f);
                    var fork=At(10.2f,7.72f,4.55f);
                    Stem(At(4.86f,11.7f,2.23f),fork,.69f,.47f);
                    Leaf(fork,At(12.56f,2.8f,6.9f),.73f,.7f);
                    Leaf(fork,At(14.1f,6.02f,5.52f),.74f,.57f);
                    Leaf(fork,At(9.85f,3.2f,6.12f),.56f,.66f);
                    break;
                case ForageForm.CaveCarrot:
                    Bulb(At(4.75f,12.45f,1.53f),2.34f,1.79f,1.53f);
                    Bulb(At(6.9f,10.45f,2.45f),3.05f,2.65f,2.45f);
                    Bulb(At(8.6f,8.5f,3.3f),2.98f,2.7f,3.15f);
                    RootLeaves(At(10.34f,6.82f,5.15f),3.65f,2.68f,5);
                    break;
                case ForageForm.WinterRoot:
                    Layered(At(7.92f,13.02f,0),4.27f,3.15f,14,false,(0,.44f),(1.14f,.85f),
                        (3.35f,1),(5.52f,.71f),(6.27f,.34f));
                    Stem(At(8.3f,7.95f,5.05f),At(7.2f,6.09f,7.48f),.57f,.37f);
                    Stem(At(7.2f,6.09f,7.48f),At(6.1f,4.3f,8.12f),.37f,.23f);
                    break;
                case ForageForm.SnowYam:
                    Layered(At(8.05f,12.9f,0),3.74f,3.53f,14,false,(0,.49f),(1.85f,.83f),(4.55f,1),
                        (6.3f,.9f),(7.4f,.58f));
                    Leaf(At(8.16f,7.6f,6.84f),At(5.03f,3.63f,8.4f),.9f,.68f);
                    Leaf(At(8.17f,7.4f,7.1f),At(11.2f,3.46f,8.5f),1.02f,.57f);
                    break;
                case ForageForm.Truffle:
                    Bulb(At(8,11.48f,2.95f),6.05f,4.4f,2.95f);
                    Bulb(At(4.44f,10.45f,2.55f),3.65f,2.95f,2.4f);
                    Bulb(At(10.65f,8.77f,3.85f),3.83f,3.47f,2.91f);
                    Bulb(At(11.42f,12.36f,2.45f),2.63f,2.26f,1.95f);
                    break;
                default:
                    Bulb(At(5.37f,12.45f,1.77f),2.65f,2.0f,1.77f);
                    Bulb(At(7.9f,9.56f,2.8f),3.58f,2.85f,2.73f);
                    Bulb(At(4.78f,7.53f,3.01f),1.99f,2.04f,2.38f);
                    Bulb(At(10.92f,6.93f,3.74f),2.47f,2.27f,2.17f);
                    break;
            }
        }

        void Flowers()
        {
            var root=At(7.95f,13.5f,0);
            var fork=At(8.0f,10.55f,2.33f);
            Stem(root,fork,.62f,.46f);
            if(art==ForageForm.Holly)
            {
                RootLeaves(fork,5.45f,3.88f,5);
                foreach(var (x,row,z) in new[]{
                    (5.75f,10.7f,3.25f),(8.33f,10.28f,3.55f),(9.55f,8.28f,4.63f),(7.58f,7.4f,5.17f)})
                    Bulb(At(x,row,z),1.42f,1.38f,1.36f);
                return;
            }
            var crown=art switch
            {
                ForageForm.Daffodil=>At(8.36f,4.57f,7.9f),
                ForageForm.Dandelion=>At(10.76f,2.87f,8.6f),
                ForageForm.SweetPea=>At(7.58f,6.65f,6.45f),
                _=>At(8.07f,5.05f,7.28f)
            };
            Stem(fork,crown,.51f,.35f);
            RootLeaves(fork,4.65f,2.1f,art==ForageForm.Dandelion?6:5);
            FaceFlower(crown,art==ForageForm.Daffodil?3.75f:2.65f,art==ForageForm.Crocus?6:5,true);
            if(art==ForageForm.Dandelion)
            {
                var puff=At(4.18f,6.12f,7.01f);
                Stem(fork,puff,.44f,.29f);
                Bulb(puff,1.96f,1.44f,1.88f);
            }
            if(art==ForageForm.SweetPea)FaceFlower(At(10.4f,6.1f,6.9f),1.95f,5,true);
        }

        void Fern()
        {
            var root=At(8.8f,13.45f,0);
            var knot=At(8.05f,9.72f,3.3f);
            Stem(root,knot,.7f,.62f);
            var coil=At(8.85f,5.2f,6.38f);
            Stem(knot,coil,.64f,.53f);
            for(int i=0;i<10;i++)
            {
                Vector3 Twist(int k)
                {
                    float t=k/10f,a=t*MathF.Tau*1.15f;
                    return coil+new Vector3((2.4f-1.72f*t)*MathF.Cos(a),-.82f*t,
                        (2.4f-1.72f*t)*MathF.Sin(a));
                }
                Stem(Twist(i),Twist(i+1),.63f-.038f*i,.59f-.038f*i);
            }
            RootLeaves(knot,4.8f,2.9f,5);
        }

        void RootLeaves(Vector3 hub,float width,float high,int count)
        {
            for(int i=0;i<count;i++)
            {
                float angle=(i+.23f)*MathF.Tau/count;
                var end=hub+new Vector3(width*MathF.Cos(angle),width*.64f*MathF.Sin(angle),
                    high*(.78f+.14f*(i%3)));
                Leaf(hub,end,.93f+.22f*(i%2),.92f);
            }
        }

        void FaceFlower(Vector3 center,float radius,int petals,bool vertical)
        {
            Bulb(center,radius*.69f,radius*.41f,radius*.64f);
            for(int i=0;i<petals;i++)
            {
                float angle=i*MathF.Tau/petals;
                var tip=vertical?new Vector3(MathF.Cos(angle),.14f,MathF.Sin(angle)):
                    new Vector3(MathF.Cos(angle),MathF.Sin(angle),.4f);
                Bulb(center+tip*(radius*.83f),radius*.47f,radius*.41f,radius*.44f);
            }
        }

        void Stem(Vector3 a,Vector3 b,float start,float end)=>PlantGeometry.Stem(faces,a,b,start,end);
        void Bulb(Vector3 p,float x,float y,float z)=>PlantGeometry.Lobe(faces,p,new Vector3(x,y,z));
        void Leaf(Vector3 a,Vector3 b,float breadth,float arch)=>PlantGeometry.Blade(faces,a,b,breadth,arch);

        void Layered(Vector3 root,float rx,float ry,int sides,bool fluted,params (float Z,float Radius)[] rings)
        {
            Vector3 Point(int band,int i)
            {
                var (z,r)=rings[band];
                float a=(i%sides)*MathF.Tau/sides+.24f;
                float ripple=fluted?1+.07f*MathF.Cos(a*7+band*.65f):1;
                return root+new Vector3(rx*r*ripple*MathF.Cos(a),ry*r*ripple*MathF.Sin(a),z);
            }
            for(int j=0;j<sides;j++)
            {
                for(int i=1;i<rings.Length;i++)
                    SpriteProfiles.Quad(faces,Point(i-1,j),Point(i-1,j+1),Point(i,j+1),Point(i,j));
                var foot=root+Vector3.UnitZ*rings[0].Z;
                var topPoint=root+Vector3.UnitZ*rings[^1].Z;
                SpriteProfiles.Quad(faces,foot,Point(0,j+1),Point(0,j),foot);
                SpriteProfiles.Quad(faces,topPoint,Point(rings.Length-1,j),Point(rings.Length-1,j+1),topPoint);
            }
        }
    }
}
