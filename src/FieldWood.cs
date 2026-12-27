using System.Numerics;

namespace StardewPBR;

internal static class FieldWood
{
    internal static Structure HollowLog(int width,int height,int left,int top,byte[] ink)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        var mouth=At(9.5f,26.1f,5.45f);
        var end=At(25.2f,6.1f,5.45f);
        var axis=Vector3.Normalize(end-mouth);
        var cross=new Vector3(-axis.Y,axis.X,0);
        // The jagged break runs across the log on a shallower diagonal
        // than the bark rings further up the trunk.
        var cut=new Vector3(.94f,.345f,0);

        // The cut end looks down the length of a tube seated across
        // the ground plane. Put a solid back at the end of the split.
        var neck=Vector3.Lerp(mouth,end,.30f);
        var shoulder=Vector3.Lerp(mouth,end,.77f);
        var recess=Vector3.Lerp(mouth,end,.35f);
        const int sides=24;
        Vector3 Ring(Vector3 center,Vector3 across,float wide,float high,int i)
        {
            float angle=i*MathF.Tau/sides;
            return center+across*(wide*MathF.Cos(angle))+Vector3.UnitZ*(high*MathF.Sin(angle));
        }
        for(int i=0;i<sides;i++)
        {
            var a=Ring(mouth,cut,8.15f,5.45f,i);
            var b=Ring(mouth,cut,8.15f,5.45f,i+1);
            var c=Ring(neck,cross,10.35f,5.45f,i+1);
            var d=Ring(neck,cross,10.35f,5.45f,i);
            var e=Ring(shoulder,cross,9.2f,5.45f,i);
            var f=Ring(shoulder,cross,9.2f,5.45f,i+1);
            var g=Ring(end,cross,8.65f,5.0f,i);
            var h=Ring(end,cross,8.65f,5.0f,i+1);
            var holeA=Ring(mouth,cut,6.15f,3.85f,i);
            var holeB=Ring(mouth,cut,6.15f,3.85f,i+1);
            var rimA=Ring(recess,cross,4.7f,2.65f,i);
            var rimB=Ring(recess,cross,4.7f,2.65f,i+1);
            var outside=(a+b)*.5f-mouth;
            Face(a,b,c,d,outside);
            Face(d,c,f,e,outside);
            Face(e,f,h,g,outside);
            Face(a,holeA,holeB,b,-axis);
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

        int rear=(int)MathF.Ceiling(MathF.Max(0,-faces.Min(f=>MathF.Min(f.A.Y,MathF.Min(f.B.Y,f.C.Y)))));
        int front=(int)MathF.Ceiling(MathF.Max(0,faces.Max(f=>MathF.Max(f.A.Y,MathF.Max(f.B.Y,f.C.Y)))));
        var solid=new Structure(faces.ToArray(),width,height,rear,true,front,separateShadowParts:true);
        return SpriteSkin.Shape(solid,ink,false,preserveSolid:true,measuredContacts:true);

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

        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outward)
        {
            Triangle(a,b,c,outward);
            Triangle(a,c,d,outward);
        }
        void Triangle(Vector3 a,Vector3 b,Vector3 c,Vector3 outward)
        {
            var n=Vector3.Cross(b-a,c-a);
            if(n.LengthSquared()<1e-8f)return;
            faces.Add(Vector3.Dot(n,outward)<0?new(a,c,b,-Vector3.Normalize(n)):new(a,b,c,Vector3.Normalize(n)));
        }
    }
}
