using System.Numerics;

namespace StardewPBR;

internal enum ActorProfile { Default, Rounded, Armored, Winged, Serpent, Insect, Cattle }

// A pose keeps the same projection as the painted sprite. Two surfaces
// spread along the view ray, with narrower limbs and gaps between them.
internal sealed class ActorVolume
{
    readonly int left,top,stride,columns;
    readonly float[] depth;
    readonly float[]? centerline;
    internal bool OffsetFeet=>centerline!=null;
    readonly bool[] patches;
    public readonly float Reach;

    internal ActorVolume(Cutout pose,float widthFraction,ActorProfile profile=ActorProfile.Default)
    {
        left=pose.X-pose.Width/2;
        top=pose.Y-pose.Top;
        stride=pose.Width+1;
        depth=new float[stride*(pose.Top+1)];
        // Far hooves end up to two rows higher. The third row can be
        // the underside of the torso and must stay off the ground.
        // Move each tip back along its camera ray to the floor, blending
        // into the common body plane above the ankles. Keep jumps airborne.
        if(profile==ActorProfile.Cattle)
        {
            centerline=new float[depth.Length];
            for(int x=0;x<stride;x++)
            for(int gap=0;gap<=2 && gap<pose.Top;gap++)
            {
                int y=pose.Y-1-gap;
                if(!pose.Covers(left+x-1,y) && !pose.Covers(left+x,y))continue;
                for(int rise=gap;rise<gap+5 && rise<=pose.Top;rise++)
                    centerline[(pose.Top-rise)*stride+x]=-gap*(1-Math.Max(0,rise-gap-1)*.25f);
                break;
            }
        }
        var distance=new byte[depth.Length];
        for(int y=1;y<pose.Top;y++)
        for(int x=1;x<pose.Width;x++)
        {
            if(!pose.Covers(left+x-1,top+y-1) || !pose.Covers(left+x,top+y-1) ||
               !pose.Covers(left+x-1,top+y) || !pose.Covers(left+x,top+y))continue;
            int i=y*stride+x;
            distance[i]=(byte)(1+Math.Min(distance[i-stride],distance[i-1]));
        }
        float fraction=profile switch
        {
            ActorProfile.Rounded => .41f,
            ActorProfile.Armored => .31f,
            ActorProfile.Winged => .22f,
            ActorProfile.Serpent => .31f,
            ActorProfile.Insect => .16f,
            _ => widthFraction
        };
        float limit=Math.Clamp(pose.Width*fraction,.8f,9);
        // Keep broad torsos and shells deeper than cloth. Use the original
        // alpha contour to limit every profile, including narrow edges.
        float[] wingCore=profile is ActorProfile.Winged or ActorProfile.Insect?new float[stride]:Array.Empty<float>();
        if(wingCore.Length>0)
            for(int x=0;x<stride;x++)
                wingCore[x]=Math.Clamp(1-Math.Abs(left+x-pose.AnchorX)/Math.Max(1,pose.Width*.34f),0,1);
        for(int y=pose.Top;y>=0;y--)
        for(int x=pose.Width;x>=0;x--)
        {
            int i=y*stride+x;
            int radius=distance[i];
            if(radius>0)
                distance[i]=(byte)(radius=Math.Min(radius,1+Math.Min(distance[i+stride],distance[i+1])));
            float shift=centerline?[i]??0;
            float z=pose.AnchorY-(top+y)+shift;
            float half=profile switch
            {
                ActorProfile.Rounded => Math.Min(limit,.30f+radius*1.32f),
                ActorProfile.Armored => Math.Min(limit,.40f+radius*1.05f),
                ActorProfile.Serpent => Math.Min(limit,.24f+radius*1.22f),
                ActorProfile.Insect => Math.Min(limit*(.24f+.76f*wingCore[x]),
                    .12f+radius*(.15f+.44f*wingCore[x])),
                ActorProfile.Winged => Math.Min(limit*(.36f+.64f*wingCore[x]),
                    .22f+radius*(.28f+.52f*wingCore[x])),
                _ => Math.Min(limit,.38f+radius*.75f)
            };
            depth[i]=Math.Min(Math.Max(0,z)*.45f,half);
            Reach=Math.Max(Reach,depth[i]+Math.Abs(shift));
        }

        // Smooth contiguous interior quads at two texels per facet. Pose
        // contacts and rays still sample the same surface at source pixels.
        columns=pose.Width/2;
        patches=new bool[columns*(pose.Top/2)];
        for(int y=2;y+2<pose.Top;y+=2)
        for(int x=2;x+2<pose.Width;x+=2)
        {
            bool interior=true;
            for(int v=-1;v<=2 && interior;v++)
            for(int u=-1;u<=2 && interior;u++)
                interior=pose.Covers(left+x+u,top+y+v);
            if(!interior)continue;

            int a=y*stride+x,b=a+2,d=a+2*stride,c=d+2;
            patches[y/2*columns+x/2]=true;
            Average(a+1,a,b);
            Average(a+stride,a,d);
            Average(b+stride,b,c);
            Average(d+1,d,c);
            Average(a+stride+1,a,c);
        }
        void Average(int i,int a,int b)
        {
            depth[i]=(depth[a]+depth[b])*.5f;
            if(centerline!=null)centerline[i]=(centerline[a]+centerline[b])*.5f;
        }
    }

    // 0 skips interior vertices already covered by the larger face.
    internal int Step(int x,int y)
    {
        x-=left;y-=top;
        int i=y/2*columns+x/2;
        if(x/2>=columns || (uint)i>=patches.Length || !patches[i])return 1;
        return ((x|y)&1)==0?2:0;
    }

    // Front sample at the centre of the game pixel. Gradients are in
    // projected X and Y, then transformed back into a unit world normal.
    internal float DepthAt(int x,int y)
    {
        int i=(y-top)*stride+x-left;
        return (depth[i]+depth[i+stride+1])*.5f;
    }

    internal float ShiftAt(int x,int y)
    {
        if(centerline==null)return 0;
        int i=(y-top)*stride+x-left;
        return (centerline[i]+centerline[i+stride+1])*.5f;
    }

    float Front(int i)=>depth[i]+(centerline?[i]??0);

    internal Vector3 NormalAt(int x,int y)
    {
        int a=(y-top)*stride+x-left,b=a+1,d=a+stride,c=d+1;
        float dx=(Front(b)+Front(c)-Front(a)-Front(d))*.5f;
        float dy=(Front(d)+Front(c)-Front(a)-Front(b))*.5f;
        return Vector3.Normalize(new(-dx,1-dy,dy));
    }

    // Clip first to the occupied art rectangle and the body's thickness.
    // Half-pixel steps retain the gaps between narrow legs and wings.
    internal bool Occludes(Cutout pose,float center,Vector3 origin,Vector3 ray,
        float start,float end)
    {
        if(start>=end)return false;
        float col=origin.X-pose.OffsetX*.25f-left;
        float row=origin.Y-origin.Z-pose.OffsetY*.25f-top;
        float dr=ray.Y-ray.Z;
        if(!Clip(col,ray.X,pose.Width,ref start,ref end) ||
           !Clip(row,dr,pose.Top,ref start,ref end))return false;
        float speed=Math.Max(Math.Abs(dr),Math.Max(Math.Abs(ray.X),Math.Abs(ray.Y)));
        int steps=Math.Max(1,(int)MathF.Ceiling(2*speed*(end-start)));
        float advance=(end-start)/steps;
        float t=start+advance*.5f;
        float u=col+t*ray.X,v=row+t*dr,offset=origin.Y-center+t*ray.Y;
        float dx=ray.X*advance,dy=dr*advance,dz=ray.Y*advance;
        for(int i=0;i<steps;i++,u+=dx,v+=dy,offset+=dz)
        {
            int x=(int)u,y=(int)v;
            if(!pose.Covers(left+x,top+y))continue;
            float a0=u-x,b0=v-y;
            int a=y*stride+x,b=a+1,d=a+stride,c=d+1;
            float Interpolate(float[] values)=>a0>=b0?
                values[a]+(values[b]-values[a])*a0+(values[c]-values[b])*b0:
                values[a]+(values[c]-values[d])*a0+(values[d]-values[a])*b0;
            float middle=centerline!=null?Interpolate(centerline):0;
            if(Math.Abs(offset-middle)<=Interpolate(depth))return true;
        }
        return false;
    }

    private static bool Clip(float point,float speed,float max,ref float first,ref float last)
    {
        float a=point+speed*first,b=point+speed*last;
        float low=Math.Min(a,b),high=Math.Max(a,b);
        if(high<0 || low>max)return false;
        if(low>=0 && high<=max)return true;
        if(Math.Abs(speed)<.00001f)return false;
        float enter=-point/speed,exit=(max-point)/speed;
        first=Math.Max(first,Math.Min(enter,exit));
        last=Math.Min(last,Math.Max(enter,exit));
        return last>first;
    }

    internal Vector3 Corner(int x,int y,float front,int side)
    {
        int i=(y-top)*stride+x-left;
        float offset=side*depth[i]+(centerline?[i]??0);
        return ArtCamera.Surface(x,y,front-y+offset);
    }
}
