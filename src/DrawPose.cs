using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// One transform in the capture window's source-pixel space. Mirroring is
// already baked into the model variant. Native rotation is about the draw
// pivot, which is often outside the cropped opaque rectangle.
internal readonly record struct DrawPose(Vector2 Origin,Vector2 Right,Vector2 Down)
{
    internal static int Pixel(float x)=>(int)Ceiling(x-.5f);
    internal static DrawPose From(Vector2 pivot,Vector2 anchor,Vector2 scale,float radians)
    {
        var (s,c)=SinCos(radians);
        var right=new Vector2(c,s)*scale.X;
        var down=new Vector2(-s,c)*scale.Y;
        return new(pivot-right*anchor.X-down*anchor.Y,right,down);
    }
    internal Vector2 At(float x,float y)=>Origin+Right*x+Down*y;
    internal bool Translation=>Right==Vector2.UnitX && Down==Vector2.UnitY;
    internal bool Safe=>float.IsFinite(Origin.X) && float.IsFinite(Origin.Y) &&
        Right.LengthSquared() is >=.0625f and <=9 && Down.LengthSquared() is >=.0625f and <=9;
}

internal sealed partial class PropShape
{
    internal Vector2 Origin(Cutout body)=>new(body.Left-art.Left,body.Y-art.Y);
    internal bool Fits(int width,int height)=>art.Left>=0 && art.Y-art.Height>=0 &&
        art.Left+art.Width<=width && art.Y<=height;

    internal Cutout Pose(Cutout body,DrawPose draw)
    {
        if(!draw.Safe)return body;
        var support=body.SupportAnchor??(body.AnchorX,body.AnchorY);
        int rise=body.AnchorY-body.Y;
        if(draw.Translation)
        {
            int x=DrawPose.Pixel(draw.Origin.X),y=DrawPose.Pixel(draw.Origin.Y);
            if(Origin(body)==new Vector2(x,y))return body;
            return Place(x,y,rise:rise,support:support);
        }
        // Transform the original surface and its alpha mask together. Never
        // re-fit a different model from an animated frame or rotate a prior pose.
        var a=draw.At(art.Left,art.Y-art.Height);
        var b=a+draw.Right*art.Width;
        var c=a+draw.Down*art.Height;
        var d=b+draw.Down*art.Height;
        var lo=Vector2.Min(Vector2.Min(a,b),Vector2.Min(c,d));
        var hi=Vector2.Max(Vector2.Max(a,b),Vector2.Max(c,d));
        int left=(int)Floor(lo.X),top=(int)Floor(lo.Y),bottom=(int)Ceiling(hi.Y);
        int w=(int)Ceiling(hi.X)-left,h=bottom-top;
        if(w<=0 || h<=0 || w>512 || h>512)return body;
        var ink=new Cutout(w/2,h,w,h);
        var u=draw.Right/draw.Right.LengthSquared();
        var v=draw.Down/draw.Down.LengthSquared();
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            var delta=new Vector2(left+x+.5f,top+y+.5f)-draw.Origin;
            int sx=(int)Floor(Vector2.Dot(delta,u)),sy=(int)Floor(Vector2.Dot(delta,v));
            if(art.Covers(sx,sy))ink.Paint(x,y,art.Pixel(sx,sy));
        }
        if(ink.Top==0)return body;
        float scale=draw.Down.Length();
        Vector3 Project(Vector3 point)
        {
            var p=draw.At(art.Left+point.X,art.Y+point.Y-point.Z);
            float z=Max(.05f,point.Z*scale);
            return new(p.X-left,p.Y-bottom+z,z);
        }
        var faces=new Facet[mesh.WorldFaces.Length];
        for(int i=0;i<faces.Length;i++)
        {
            var f=mesh.WorldFaces[i];
            var p=Project(f.A);var q=Project(f.B);var r=Project(f.C);
            var normal=Vector3.Cross(q-p,r-p);
            if(Vector3.Dot(Vector3.Cross(f.B-f.A,f.C-f.A),f.Normal)<0)normal=-normal;
            faces[i]=new(p,q,r,normal.LengthSquared()>1e-12f?Vector3.Normalize(normal):Vector3.UnitZ,f.CastsShadow);
        }
        var posed=new Structure(faces,w,h,Math.Max(1,h),true,Math.Max(1,(int)Ceiling(Top*scale)),separateShadowParts:true)
            {NativeContacts=true};
        var sprite=model.Art with {X=0,Y=0,Width=w,Height=h,BaseY=0};
        return new PropShape(ink,new Proxy(sprite,Form,h,posed.Depth,posed),ownPaint:true)
            .Place(left,top,rise:rise,support:support);
    }
}

// A frame publishes one immutable sequence to the normal camera, shadow
// maps, aperture, reflections, picking and orbit. Reusing an old *array*
// after an in-place pose edit would bypass the renderer's dirty checks.
internal sealed class PoseFrame
{
    Cutout[]? published;
    internal Cutout[] Publish(Cutout[] source,Dictionary<Cutout,Cutout> changes,HashSet<Cutout>? hidden=null)
    {
        bool filter=hidden?.Count>0;
        if(!filter && changes.Count==0){published=null;return source;}
        int count=source.Length;
        if(filter)foreach(var item in source)if(hidden!.Contains(item))count--;
        int i=0;
        Cutout[]? copy=published?.Length==count?null:new Cutout[count];
        foreach(var item in source)
        {
            if(filter && hidden!.Contains(item))continue;
            var next=changes.GetValueOrDefault(item,item);
            if(copy==null && published![i]!=next)
            {
                copy=new Cutout[count];
                Array.Copy(published,copy,i);
            }
            if(copy!=null)copy[i]=next;
            i++;
        }
        return published=copy??published!;
    }
}
