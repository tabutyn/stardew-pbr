using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class RelicPickups
{
    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        switch(art)
        {
            case ForageForm.DwarfScroll:Scroll();break;
            case ForageForm.ChippedAmphora:Amphora();break;
            case ForageForm.AncientDoll:Doll(true,false);break;
            case ForageForm.GreenDoll:Doll(false,true);break;
            case ForageForm.RedDoll:Doll(false,false);break;
            case ForageForm.ElvishJewelry:Jewelry();break;
            case ForageForm.OrnamentalFan:Fan();break;
            case ForageForm.RareDisc:Disc();break;
            case ForageForm.ChickenRelic:Chicken();break;
            case ForageForm.DwarvishHelm:Helmet();break;
            case ForageForm.DwarfGadget:Gadget();break;
            case ForageForm.AncientDrum:Drum();break;
            case ForageForm.GoldenMask:Mask();break;
            case ForageForm.GoldenRelic:Tablet();break;
        }
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        void Turn(Vector3 foot,float w,float d,params Ring[] rings)=>
            PickupVessel.Turn(faces,foot,w,d,22,false,rings);
        void Bulb(Vector3 center,Vector3 radii)=>PlantGeometry.Lobe(faces,center,radii);
        void Tube(Vector3 start,Vector3 end,float r,float tip)
        {
            float length=Vector3.Distance(start,end);
            PickupVessel.Bottle(faces,start,end,r,r,new(0,.78f),new(Min(.28f,length*.16f),1),
                new(length*.83f,tip/r),new(length,tip/r*.85f));
        }

        void Scroll()
        {
            var leftRoll=At(4.27f,5.67f,1.98f);
            var rightRoll=At(11.78f,11.77f,1.88f);
            var cross=new Vector3(.61f,-.79f,0);
            Tube(leftRoll-cross*2.54f,leftRoll+cross*2.68f,1.98f,1.77f);
            Tube(rightRoll-cross*2.48f,rightRoll+cross*2.47f,1.88f,1.88f);
            var a=leftRoll-cross*2.22f+Vector3.UnitZ*.89f;
            var b=leftRoll+cross*2.22f+Vector3.UnitZ*.89f;
            var c=rightRoll+cross*2.25f+Vector3.UnitZ*.97f;
            var d=rightRoll-cross*2.25f+Vector3.UnitZ*.97f;
            SpriteProfiles.Quad(faces,a,b,c,d);
            var underside=Vector3.UnitZ*.42f;
            SpriteProfiles.Quad(faces,d-underside,c-underside,b-underside,a-underside);
            SpriteProfiles.Quad(faces,a,d,d-underside,a-underside);
            SpriteProfiles.Quad(faces,c,b,b-underside,c-underside);
            Tube(At(5.7f,10.64f,.42f),At(9.46f,5.64f,3.63f),.43f,.59f);
        }

        void Amphora()
        {
            var body=At(7.90f,12.56f,0);
            Turn(body,5.60f,4.23f,new(0,.53f),new(.48f,.80f),new(2.39f,1),new(4.17f,.91f),
                new(5.43f,.77f),new(6.26f,.52f),new(6.32f,.51f));
            const int sides=22;
            Vector3 Lip(int i,bool inner,bool low)
            {
                float a=Tau*i/sides,r=inner?.69f:1.0f;
                // The nick interrupts the far lip and leaves the mouth open.
                float notch=i%sides is 16 or 17?.95f:i%sides is 15 or 18?.45f:0;
                return body+new Vector3(3.26f*r*Cos(a),2.48f*r*Sin(a),
                    low?6.05f:7.71f-notch);
            }
            for(int i=0;i<sides;i++)
            {
                var a=Lip(i,false,true);var b=Lip(i+1,false,true);
                var c=Lip(i+1,false,false);var d=Lip(i,false,false);
                var e=Lip(i,true,true);var f=Lip(i+1,true,true);
                var g=Lip(i+1,true,false);var h=Lip(i,true,false);
                SpriteProfiles.Quad(faces,a,b,c,d);
                SpriteProfiles.Quad(faces,f,e,h,g);
                SpriteProfiles.Quad(faces,d,c,g,h);
            }
        }

        void Doll(bool ancient,bool green)
        {
            var feet=At(ancient?7.29f:8.15f,13.72f,0);
            var pelvis=feet+new Vector3(ancient?1.53f:0,-.05f,3.88f);
            var shoulders=pelvis+new Vector3(ancient?1.0f:0,0,3.98f);
            var head=shoulders+new Vector3(ancient?.50f:0,-.41f,1.82f);
            for(int side=-1;side<=1;side+=2)
            {
                var near=feet+new Vector3(side*2.05f,side*.48f,0);
                var leg=pelvis+new Vector3(side*.72f,-.12f,0);
                PlantGeometry.Stem(faces,near,leg,1.36f,.95f);
                var arm=shoulders+new Vector3(side*(green?3.98f:3.41f),side*.48f,-1.13f);
                Tube(shoulders+new Vector3(side*1.19f,0,-.32f),arm,.91f,.71f);
            }
            Bulb(pelvis+Vector3.UnitZ*1.85f,new(green?3.10f:2.48f,1.66f,2.47f));
            Bulb(head,new(ancient?1.83f:1.98f,1.56f,1.94f));
        }

        void Jewelry()
        {
            var center=At(8.03f,7.55f,4.79f);
            PickupVessel.Handle(faces,center,4.72f,3.86f,.54f);
            var gem=At(7.57f,11.88f,1.95f);
            Bulb(gem,new(2.77f,2.44f,1.95f));
            Turn(gem-Vector3.UnitZ*1.75f,1.96f,1.64f,new(0,.65f),new(1.21f,1),new(2.26f,.72f));
        }

        void Fan()
        {
            var stem=At(7.92f,13.21f,0);
            var hinge=stem+Vector3.UnitZ*3.87f;
            PlantGeometry.Stem(faces,stem,hinge,.94f,.57f);
            for(int i=0;i<7;i++)
            {
                float a=(i-3)*.43f;
                var tip=hinge+new Vector3(6.28f*Sin(a),-1.76f*Cos(a),5.01f*Cos(a)+.61f);
                PlantGeometry.Blade(faces,hinge,tip,.96f,.66f);
            }
        }

        void Disc()
        {
            var foot=At(8.15f,11.81f,0);
            Turn(foot,5.97f,4.77f,new(0,.84f),new(.37f,1),new(1.56f,1),new(1.98f,.92f),
                new(2.24f,.56f),new(2.25f,.31f),new(1.69f,.20f));
        }

        void Chicken()
        {
            var baseAt=At(7.44f,12.83f,0);
            Turn(baseAt,3.46f,3.04f,new(0,.76f),new(.61f,1),new(2.71f,.95f),new(3.33f,.71f));
            Bulb(baseAt+new Vector3(.51f,-.21f,5.1f),new(4.43f,2.69f,2.07f));
            Bulb(baseAt+new Vector3(-2.41f,-.12f,7.37f),new(1.64f,1.43f,2.31f));
            var feathers=baseAt+new Vector3(2.87f,.42f,5.45f);
            PlantGeometry.Blade(faces,feathers,baseAt+new Vector3(6.28f,.81f,7.92f),1.28f,.62f);
        }

        void Helmet()
        {
            var foot=At(8.04f,12.72f,0);
            const int sides=28;
            Vector3 Shell(int i,float scale,float z)
            {
                float a=Tau*i/sides;
                return foot+new Vector3(5.65f*scale*Cos(a),3.97f*scale*Sin(a),z);
            }
            for(int i=0;i<sides;i++)
            {
                // An open eye and face bay between the two cheek plates.
                bool front=i is >=4 and <=10;
                float start=front?3.45f:.25f;
                var outer0=Shell(i,.88f,start);var outer1=Shell(i+1,.88f,start);
                var upper0=Shell(i,1,4.88f);var upper1=Shell(i+1,1,4.88f);
                var ridge0=Shell(i,.69f,6.91f);var ridge1=Shell(i+1,.69f,6.91f);
                var inner0=Shell(i,.67f,start);var inner1=Shell(i+1,.67f,start);
                var inner2=Shell(i,.78f,4.48f);var inner3=Shell(i+1,.78f,4.48f);
                SpriteProfiles.Quad(faces,outer0,outer1,upper1,upper0);
                SpriteProfiles.Quad(faces,upper0,upper1,ridge1,ridge0);
                SpriteProfiles.Quad(faces,inner1,inner0,inner2,inner3);
                SpriteProfiles.Quad(faces,inner0,inner1,outer1,outer0);
                PickupVessel.Cap(faces,foot+Vector3.UnitZ*7.84f,ridge0,ridge1);
                PickupVessel.Cap(faces,foot+Vector3.UnitZ*7.02f,inner3,inner2);
            }
            // An inset rim around the neck holds the helmet level.
            Turn(foot,4.49f,2.96f,new(0,.89f),new(.37f,1),new(.95f,1),new(1.27f,.85f));
        }

        void Box(Vector3 a,Vector3 size)
        {
            var b=a+new Vector3(size.X,0,0);var c=a+new Vector3(size.X,size.Y,0);
            var d=a+new Vector3(0,size.Y,0);var t=Vector3.UnitZ*size.Z;
            SpriteProfiles.Quad(faces,d,c,b,a);
            SpriteProfiles.Quad(faces,a+t,b+t,c+t,d+t);
            SpriteProfiles.Quad(faces,a,b,b+t,a+t);
            SpriteProfiles.Quad(faces,b,c,c+t,b+t);
            SpriteProfiles.Quad(faces,c,d,d+t,c+t);
            SpriteProfiles.Quad(faces,d,a,a+t,d+t);
        }

        void Gadget()
        {
            var foot=At(7.96f,13.21f,0);
            Box(foot+new Vector3(-4.69f,-2.91f,0),new(9.38f,5.23f,2.01f));
            Box(foot+new Vector3(-3.52f,-2.12f,1.83f),new(7.04f,4.09f,3.08f));
            Box(foot+new Vector3(-4.93f,-2.96f,4.39f),new(9.86f,5.91f,4.39f));
            Box(foot+new Vector3(-3.64f,-2.52f,8.73f),new(7.28f,4.85f,.71f));
            Tube(foot+new Vector3(-6.49f,-.17f,6.76f),foot+new Vector3(6.50f,-.17f,6.76f),1.01f,.94f);
        }

        void Drum()
        {
            var foot=At(8.01f,11.55f,0);
            Turn(foot,4.78f,3.62f,new(0,.69f),new(.54f,.89f),new(2.30f,.99f),new(3.92f,.87f),
                new(5.58f,1),new(6.34f,1.04f),new(6.59f,.87f),new(6.31f,.71f));
        }

        void Mask()
        {
            var chin=At(8.19f,12.69f,0);
            Turn(chin,4.27f,1.93f,new(0,.69f),new(.75f,.88f),new(3.55f,1),
                new(5.81f,.86f),new(7.12f,.90f),new(7.67f,.72f));
            Bulb(chin+new Vector3(0,.89f,4.35f),new(.84f,1.63f,2.06f));
            for(int i=-1;i<=1;i+=2)
            {
                var cheek=chin+new Vector3(i*2.86f,.48f,4.28f);
                Bulb(cheek,new(1.31f,1.29f,2.38f));
                var brow=chin+new Vector3(i*3.1f,-.22f,6.48f);
                Tube(brow,brow+new Vector3(i*2.38f,.13f,2.53f),.89f,.44f);
            }
        }

        void Tablet()
        {
            var foot=At(7.99f,13.15f,0);
            Box(foot+new Vector3(-4.97f,-2.82f,0),new(9.94f,4.38f,1.19f));
            Box(foot+new Vector3(-5.28f,-2.48f,1.0f),new(10.56f,4.31f,6.94f));
            Box(foot+new Vector3(-4.72f,-2.16f,7.91f),new(9.44f,3.73f,.88f));
        }
    }
}
