using System.Numerics;

namespace StardewPBR;

internal enum FieldWoodForm { None, HollowLog, Stump }

internal static class FieldWood
{
    internal static FieldWoodForm Match(Kind kind,bool native,int width,int height) =>
        native && width==32 && height==32?kind switch {
            Kind.FallenLog=>FieldWoodForm.HollowLog, Kind.Stump=>FieldWoodForm.Stump, _=>FieldWoodForm.None
        }:FieldWoodForm.None;

    internal static Structure Build(FieldWoodForm form,int width,int height,int left,int top,byte[] ink) =>
        form==FieldWoodForm.Stump?Stump(width,height,left,top,ink):HollowLog(width,height,left,top,ink);

    static Structure HollowLog(int width,int height,int left,int top,byte[] ink)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        var mouth=At(10.3f,23.4f,7.35f);
        var end=At(24.6f,7.3f,5.45f);
        var axis=Vector3.Normalize(end-mouth);
        // The near cut is oblique. Its upper lip leans back, exposing the bore.
        var normal=Vector3.Normalize(new Vector3(-.32f,1,.28f));
        var cross=Vector3.Normalize(new Vector3(normal.Y,-normal.X,0));
        var up=Vector3.Cross(cross,normal);

        // The cut end looks down the length of a tube seated across
        // the ground plane. Put a solid back at the end of the split.
        var neck=Vector3.Lerp(mouth,end,.30f);
        var shoulder=Vector3.Lerp(mouth,end,.77f);
        var recess=Vector3.Lerp(mouth,end,.35f);
        const int sides=24;
        Vector3 Ring(Vector3 center,Vector3 across,float wide,float high,int i)
        {
            float angle=i*MathF.Tau/sides;
            var p=center+across*(wide*MathF.Cos(angle))+up*(high*MathF.Sin(angle));
            return p with {Z=Math.Max(0,p.Z)};
        }
        for(int i=0;i<sides;i++)
        {
            var a=Ring(mouth,cross,8.1f,7.65f,i);
            var b=Ring(mouth,cross,8.1f,7.65f,i+1);
            var c=Ring(neck,cross,9.2f,6.45f,i+1);
            var d=Ring(neck,cross,9.2f,6.45f,i);
            var e=Ring(shoulder,cross,8.3f,6.2f,i);
            var f=Ring(shoulder,cross,8.3f,6.2f,i+1);
            var g=Ring(end,cross,8.65f,5.0f,i);
            var h=Ring(end,cross,8.65f,5.0f,i+1);
            var holeA=Ring(mouth,cross,6.55f,5.95f,i);
            var holeB=Ring(mouth,cross,6.55f,5.95f,i+1);
            var rimA=Ring(recess,cross,4.7f,2.65f,i);
            var rimB=Ring(recess,cross,4.7f,2.65f,i+1);
            var outside=(a+b)*.5f-mouth;
            Face(a,b,c,d,outside);
            Face(d,c,f,e,outside);
            Face(e,f,h,g,outside);
            Face(a,holeA,holeB,b,normal);
            Face(holeA,rimA,rimB,holeB,-outside);
            Triangle(recess,rimA,rimB,-axis);
            Triangle(end,g,h,axis);
        }

        Branch(At(15.1f,13.95f,6.0f),At(8.0f,9.7f,4.35f),1.9f,1.3f);
        Branch(At(8.0f,9.7f,4.35f),At(6.25f,6.1f,3.4f),1.45f,1.1f);
        Branch(At(6.25f,6.1f,3.4f),At(3.45f,1.8f,2.1f),1.15f,.85f);
        Branch(At(3.45f,1.8f,2.1f),At(1.5f,1.95f,1.6f),.85f,.46f);
        Branch(At(8.0f,9.7f,4.35f),At(3.7f,9.25f,1.7f),1.3f,.71f);
        Branch(At(3.7f,9.25f,1.7f),At(.9f,6.75f,.85f),.95f,.55f);
        Branch(At(17.15f,12.25f,6.35f),At(14.45f,6.9f,4.65f),1.38f,.84f);
        Branch(At(14.45f,6.9f,4.65f),At(17.15f,2.35f,3.3f),1.28f,.7f);
        Branch(At(25.4f,17.0f,5.85f),At(29.25f,22.65f,3.35f),1.75f,1.2f);
        Branch(At(29.25f,22.65f,3.35f),At(30.2f,31.3f,.7f),1.5f,.6f);
        Branch(At(29.65f,24.25f,2.85f),At(25.75f,27.4f,1.6f),1.12f,.71f);
        Branch(At(25.75f,27.4f,1.6f),At(22.0f,26.8f,.85f),1.0f,.55f);

        return Finish(faces,width,height,ink);

        void Branch(Vector3 start,Vector3 finish,float first,float last)
        {
            const int count=10;
            var direction=Vector3.Normalize(finish-start);
            var across=Vector3.Normalize(new Vector3(-direction.Y,direction.X,0));
            var up=Vector3.Cross(direction,across);
            Vector3 Point(Vector3 center,float radius,int i)
            {
                float angle=i*MathF.Tau/count;
                return center+radius*(across*MathF.Cos(angle)+up*MathF.Sin(angle));
            }
            for(int i=0;i<count;i++)
            {
                var a=Point(start,first,i);
                var b=Point(start,first,i+1);
                var c=Point(finish,last,i+1);
                var d=Point(finish,last,i);
                Face(a,b,c,d,(a+b)*.5f-start);
                Triangle(start,a,b,-direction);
                Triangle(finish,c,d,direction);
            }
        }

        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outward)=>
            Quad(faces,a,b,c,d,outward);
        void Triangle(Vector3 a,Vector3 b,Vector3 c,Vector3 outward)=>
            Tri(faces,a,b,c,outward);
    }

    static Structure Stump(int width,int height,int left,int top,byte[] ink)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        var cut=At(15.7f,8.6f,14.5f);
        var foot=cut with {Z=0};
        const int sides=28;
        Vector3 Ring(float z,float rx,float ry,int i)
        {
            float angle=i*MathF.Tau/sides;
            return new(cut.X+rx*MathF.Cos(angle),cut.Y+ry*MathF.Sin(angle),z);
        }
        for(int i=0;i<sides;i++)
        {
            var a=Ring(0,11.15f,8.2f,i);
            var b=Ring(0,11.15f,8.2f,i+1);
            var c=Ring(6.75f,11.6f,8.6f,i+1);
            var d=Ring(6.75f,11.6f,8.6f,i);
            var e=Ring(13.2f,12.3f,8.1f,i);
            var f=Ring(13.2f,12.3f,8.1f,i+1);
            var g=Ring(cut.Z,11.35f,7.5f,i);
            var h=Ring(cut.Z,11.35f,7.5f,i+1);
            var outward=(a+b)*.5f-foot;
            Quad(faces,a,b,c,d,outward);
            Quad(faces,d,c,f,e,outward);
            Quad(faces,e,f,h,g,outward);
            Tri(faces,foot,b,a,-Vector3.UnitZ);
            Tri(faces,cut,g,h,Vector3.UnitZ);
        }

        // Each thick root starts on the trunk and ends on the actual
        // bottom edge of its own painted toe, including the side roots.
        Root(At(9,12,9),At(.9f,13.25f,0),3.65f,1.0f);
        Root(At(8.1f,15.6f,8.3f),At(1.1f,20.9f,0),4.05f,1.1f);
        Root(At(10.45f,18.1f,7.9f),At(.35f,31.95f,0),3.65f,.58f);
        Root(At(15.7f,19.8f,8.35f),At(15.85f,31.85f,0),3.7f,1.15f);
        Root(At(21.65f,18.25f,7.95f),At(31.7f,31.3f,0),3.6f,.55f);
        Root(At(22.65f,15.75f,8.1f),At(31.0f,21.45f,0),3.65f,1.2f);
        Root(At(22.95f,13.75f,8.75f),At(31.0f,14.25f,0),4.05f,.85f);
        return Finish(faces,width,height,ink);

        void Root(Vector3 shoulder,Vector3 toe,float widthAtTree,float widthAtToe)
        {
            var span=toe-shoulder;
            var side=Vector3.Normalize(new Vector3(-span.Y,span.X,0));
            var foot=shoulder with {Z=0};
            var middle=Vector3.Lerp(shoulder,toe,.54f) with {Z=shoulder.Z*.42f};
            const int arcs=8;
            Vector3 CrossSection(Vector3 peak,float halfWidth,int i)
            {
                float angle=i*MathF.PI/arcs;
                return (peak with {Z=peak.Z*MathF.Max(0,MathF.Sin(angle))})+side*(halfWidth*MathF.Cos(angle));
            }
            for(int i=0;i<arcs;i++)
            {
                var a=CrossSection(shoulder,widthAtTree,i);
                var b=CrossSection(shoulder,widthAtTree,i+1);
                var c=CrossSection(middle,widthAtTree*.68f,i+1);
                var d=CrossSection(middle,widthAtTree*.68f,i);
                var e=CrossSection(toe,widthAtToe,i);
                var f=CrossSection(toe,widthAtToe,i+1);
                var outside=(a+b)*.5f-foot;
                Quad(faces,a,b,c,d,outside);
                Quad(faces,d,c,f,e,outside);
                Tri(faces,foot,a,b,-span);
            }
            var a0=CrossSection(shoulder,widthAtTree,0);
            var b0=CrossSection(shoulder,widthAtTree,arcs);
            var a1=CrossSection(middle,widthAtTree*.68f,0);
            var b1=CrossSection(middle,widthAtTree*.68f,arcs);
            var a2=CrossSection(toe,widthAtToe,0);
            var b2=CrossSection(toe,widthAtToe,arcs);
            Quad(faces,a0,a1,b1,b0,-Vector3.UnitZ);
            Quad(faces,a1,a2,b2,b1,-Vector3.UnitZ);
        }
    }

    static Structure Finish(List<Facet> faces,int width,int height,byte[] ink)
    {
        int rear=(int)MathF.Ceiling(MathF.Max(0,-faces.Min(f=>MathF.Min(f.A.Y,MathF.Min(f.B.Y,f.C.Y)))));
        int front=(int)MathF.Ceiling(MathF.Max(0,faces.Max(f=>MathF.Max(f.A.Y,MathF.Max(f.B.Y,f.C.Y)))));
        var solid=new Structure(faces.ToArray(),width,height,rear,true,front,separateShadowParts:true);
        return SpriteSkin.Shape(solid,ink,false,preserveSolid:true,measuredContacts:true);
    }

    static void Quad(List<Facet> faces,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outward)
    {
        Tri(faces,a,b,c,outward);
        Tri(faces,a,c,d,outward);
    }

    static void Tri(List<Facet> faces,Vector3 a,Vector3 b,Vector3 c,Vector3 outward)
    {
        var n=Vector3.Cross(b-a,c-a);
        if(n.LengthSquared()<1e-8f)return;
        n=Vector3.Normalize(n);
        faces.Add(Vector3.Dot(n,outward)<0?new(a,c,b,-n):new(a,b,c,n));
    }
}
