using System.Numerics;

namespace StardewPBR;

internal enum TidalForm { None, Seaweed, Clam, Nautilus, Coral, Conch, Urchin, Cockle, Mussel, Oyster }

internal static class TidalForage
{
    internal static TidalForm Item(string? id)=>id switch {
        "(O)152"=>TidalForm.Seaweed, "(O)372"=>TidalForm.Clam, "(O)392"=>TidalForm.Nautilus,
        "(O)393"=>TidalForm.Coral, "(O)394"=>TidalForm.Conch, "(O)397"=>TidalForm.Urchin,
        "(O)718"=>TidalForm.Cockle, "(O)719"=>TidalForm.Mussel, "(O)723"=>TidalForm.Oyster, _=>TidalForm.None
    };

    internal static TidalForm Match(string? id,int columns,int x,int y)
    {
        var art=Item(id);
        return art!=TidalForm.None && columns==24 && x>=0 && x<384 && y>=0 && x%16==0 && y%16==0 &&
            int.TryParse(id.AsSpan(3),out int index) && index==x/16+y/16*columns?art:TidalForm.None;
    }

    internal static Form Surface(TidalForm art)=>art is TidalForm.Seaweed or TidalForm.Coral?Form.Shrub:Form.Stone;

    internal static Structure Build(TidalForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        switch(art)
        {
            case TidalForm.Clam:FanShell(false);break;
            case TidalForm.Cockle:FanShell(true);break;
            case TidalForm.Nautilus:CoilShell();break;
            case TidalForm.Conch:HollowShell();break;
            case TidalForm.Coral:Coral();break;
            case TidalForm.Seaweed:Seaweed();break;
            case TidalForm.Urchin:Urchin();break;
            case TidalForm.Mussel:ValveShell(false);break;
            case TidalForm.Oyster:ValveShell(true);break;
        }
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,
            separateShadowParts:art is TidalForm.Conch or TidalForm.Coral or TidalForm.Urchin);

        void FanShell(bool ridged)
        {
            var hinge=At(8.6f,ridged?13.9f:13.25f,.55f);
            float rx=ridged?5.45f:6.0f,reach=ridged?5.8f:6.37f,rise=ridged?3.6f:4.72f;
            Vector3 Layer(float l,float turn,bool upper)
            {
                float angle=(-1.19f+2.38f*turn);
                float scallop=l*(ridged?.32f:.15f)*MathF.Cos(turn*9*MathF.Tau);
                var shape=hinge+new Vector3((l*rx+scallop)*MathF.Sin(angle),
                    -l*reach*MathF.Cos(angle),l*rise*MathF.Cos(angle));
                float bulge=MathF.Sin(l*MathF.PI)*MathF.Cos(angle);
                return shape+(upper?1.8f:-.47f)*bulge*Vector3.UnitZ;
            }
            const int bands=4,teeth=18;
            for(int i=0;i<bands;i++)
            for(int j=0;j<teeth;j++)
            {
                float l0=i/(float)bands,l1=(i+1)/(float)bands,u0=j/(float)teeth,u1=(j+1)/(float)teeth;
                var a=Layer(l0,u0,true);var b=Layer(l0,u1,true);
                var c=Layer(l1,u1,true);var d=Layer(l1,u0,true);
                var belowA=Layer(l0,u0,false);var belowB=Layer(l0,u1,false);
                var belowC=Layer(l1,u1,false);var belowD=Layer(l1,u0,false);
                Quad(a,b,c,d,Vector3.UnitZ);
                Quad(belowB,belowA,belowD,belowC,-Vector3.UnitZ);
                if(j==0)Quad(a,d,belowD,belowA,-Vector3.UnitX);
                if(j==teeth-1)Quad(c,b,belowB,belowC,Vector3.UnitX);
            }
            PlantGeometry.Lobe(faces,hinge with {Z=1.07f},new Vector3(ridged?2.18f:2.54f,1.15f,1.07f));
        }

        void CoilShell()
        {
            var shell=At(7.35f,9.8f,2.65f);
            PlantGeometry.Lobe(faces,shell,new Vector3(6.89f,4.22f,2.65f));
            PlantGeometry.Lobe(faces,At(5.05f,12.85f,1.55f),new Vector3(3.13f,2.15f,1.55f));
            Vector3 Whorl(float t)
            {
                float phi=.72f+t*7.9f;
                float scale=1-.86f*t;
                return shell+new Vector3(4.85f*scale*MathF.Cos(phi),3.1f*scale*MathF.Sin(phi),1.19f+1.15f*t);
            }
            for(int i=0;i<18;i++)
                Branch(Whorl(i/18f),Whorl((i+1)/18f),.56f-i*.018f,.54f-i*.018f);
        }

        void HollowShell()
        {
            var throat=At(10.75f,10.8f,3.48f);
            var tip=At(3.42f,4.98f,5.3f);
            PlantGeometry.Lobe(faces,At(9.45f,12.6f,1.32f),new Vector3(2.75f,1.88f,1.32f));
            var axis=Vector3.Normalize(tip-throat);
            var across=Vector3.Normalize(Vector3.Cross(axis,Vector3.UnitZ));
            var vertical=Vector3.Cross(across,axis);
            if(vertical.Z<0)vertical=-vertical;
            Vector3 AtRing(float along,float r,int i)
            {
                float a=i*MathF.Tau/16;
                return Vector3.Lerp(throat,tip,along)+across*(r*3.72f*MathF.Cos(a))+
                    vertical*(r*3.3f*MathF.Sin(a));
            }
            for(int i=0;i<16;i++)
            {
                var a=AtRing(0,1,i);var b=AtRing(0,1,i+1);
                var c=AtRing(.39f,.87f,i+1);var d=AtRing(.39f,.87f,i);
                var e=AtRing(.79f,.56f,i+1);var f=AtRing(.79f,.56f,i);
                var g=AtRing(1,.27f,i+1);var h=AtRing(1,.27f,i);
                var outer=(a+b)*.5f-throat;
                Quad(a,b,c,d,outer);
                Quad(d,c,e,f,outer);
                Quad(f,e,g,h,outer);
                Triangle(tip,h,g,axis);
                var lip=AtRing(0,.69f,i);var next=AtRing(0,.69f,i+1);
                var recess=AtRing(.37f,.41f,i);var recessNext=AtRing(.37f,.41f,i+1);
                Quad(a,lip,next,b,-axis);
                Quad(lip,recess,recessNext,next,-outer);
                Triangle(Vector3.Lerp(throat,tip,.46f),next:recessNext,p:recess,normal:-axis);
            }
        }

        void ValveShell(bool oyster)
        {
            Vector3 a=oyster?At(11.3f,11.5f,1.8f):At(6.05f,10.45f,1.75f);
            Vector3 b=oyster?At(7.81f,5.75f,3.2f):At(10.25f,5.55f,3.3f);
            var axis=Vector3.Normalize(b-a);
            var across=Vector3.Normalize(Vector3.Cross(axis,Vector3.UnitZ));
            var up=Vector3.Cross(across,axis);
            if(up.Z<0)up=-up;
            float wide=oyster?2.65f:2.19f,high=oyster?1.95f:1.65f;
            Vector3 Ring(float t,float r,int i)
            {
                float angle=i*MathF.Tau/12;
                float edge=oyster?1+.09f*MathF.Sin(angle*5+t*2):1;
                return Vector3.Lerp(a,b,t)+r*edge*(across*(wide*MathF.Cos(angle))+up*(high*MathF.Sin(angle)));
            }
            for(int i=0;i<12;i++)
            {
                var q=Ring(0,.49f,i);var p=Ring(0,.49f,i+1);
                var m=Ring(.49f,1,i);var n=Ring(.49f,1,i+1);
                var u=Ring(1,.55f,i);var v=Ring(1,.55f,i+1);
                var normal=(m+n)*.5f-Vector3.Lerp(a,b,.49f);
                Quad(q,m,n,p,normal);Quad(m,u,v,n,normal);
                Triangle(a,q,p,-axis);Triangle(b,v,u,axis);
            }
            PlantGeometry.Lobe(faces,Vector3.Lerp(a,b,.27f) with {Z=1.34f},
                new Vector3(oyster?2.25f:1.9f,1.75f,1.34f));
        }

        void Coral()
        {
            var root=At(8.05f,13.3f,0);
            var fork=At(8.25f,10.35f,3.02f);
            PlantGeometry.Lobe(faces,root+Vector3.UnitZ*1.13f,new Vector3(3.42f,2.5f,1.13f));
            Branch(root,fork,1.3f,1.06f);
            foreach(var (x,row,z,twinX,twinRow,twinZ) in new[]{
                (3.35f,5.05f,4.7f,1.25f,3.45f,5.85f),(8.35f,5.4f,6.4f,8.65f,1.4f,8.85f),
                (12.65f,5.9f,5.6f,14.55f,3.15f,7.15f),(11.6f,10.5f,4.55f,15.05f,9.25f,5.4f),
                (4.45f,10.65f,3.9f,1.1f,9.2f,4.65f)})
            {
                var core=At(x,row,z);
                Branch(fork,core,1.02f,.72f);
                Branch(core,At(twinX,twinRow,twinZ),.71f,.29f);
                Branch(core,At((x+8)*.5f,row-1.25f,z+1.3f),.56f,.21f);
            }
        }

        void Urchin()
        {
            var core=At(8,9.7f,2.41f);
            PlantGeometry.Lobe(faces,core,new Vector3(3.65f,3.15f,2.41f));
            for(int i=0;i<10;i++)
            {
                float a=i*MathF.Tau/10;
                Vector3 outward=new(MathF.Cos(a),MathF.Sin(a),0);
                var root=core+outward*2.5f;
                Branch(root,core+outward*(5.3f+.5f*(i%2))+Vector3.UnitZ*(1.25f-.24f*(i%3)),.68f,.16f);
                if(i%2==0)
                {
                    var top=core+Vector3.UnitZ*1.75f+outward*.78f;
                    Branch(top,top+outward*2.15f+Vector3.UnitZ*1.66f,.48f,.11f);
                }
            }
        }

        void Seaweed()
        {
            var root=At(7.95f,13.4f,0);
            var fork=At(8.12f,10.0f,2.33f);
            Branch(root,fork,.92f,.67f);
            foreach(var (x,row,z) in new[]{
                (4.04f,3.5f,5.45f),(8.04f,1.55f,7.7f),(11.96f,2.18f,6.76f),
                (13.7f,9.05f,3.15f),(3.05f,10.85f,2.95f),(10.1f,13.22f,1.7f)})
            {
                var end=At(x,row,z);
                var middle=Vector3.Lerp(fork,end,.57f)+Vector3.UnitZ*1.15f;
                PlantGeometry.Blade(faces,fork,middle,.75f,.64f);
                PlantGeometry.Blade(faces,middle,end,1.08f,1.03f);
            }
        }

        void Branch(Vector3 a,Vector3 b,float lo,float hi)
        {
            var axis=Vector3.Normalize(b-a);
            var cross=Vector3.Normalize(Vector3.Cross(axis,MathF.Abs(axis.Z)<.92f?Vector3.UnitZ:Vector3.UnitX));
            var up=Vector3.Cross(axis,cross);
            Vector3 Ring(Vector3 v,float r,int i)
            {
                float t=i*MathF.Tau/7;
                return v+r*(cross*MathF.Cos(t)+up*MathF.Sin(t));
            }
            for(int i=0;i<7;i++)
            {
                var p=Ring(a,lo,i);var q=Ring(a,lo,i+1);
                var r=Ring(b,hi,i+1);var s=Ring(b,hi,i);
                Quad(p,q,r,s,(p+q+r+s)*.25f-(a+b)*.5f);
                Triangle(a,q,p,-axis);
                Triangle(b,s,r,axis);
            }
        }

        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal)
        {
            Triangle(a,b,c,normal);
            Triangle(a,c,d,normal);
        }

        void Triangle(Vector3 first,Vector3 next,Vector3 p,Vector3 normal)
        {
            first.Z=Math.Max(0,first.Z);
            next.Z=Math.Max(0,next.Z);
            p.Z=Math.Max(0,p.Z);
            var n=Vector3.Cross(next-first,p-first);
            if(n.LengthSquared()<1e-8f)return;
            n=Vector3.Normalize(n);
            faces.Add(Vector3.Dot(n,normal)>0?new(first,next,p,n):new(first,p,next,-n));
        }
    }
}
