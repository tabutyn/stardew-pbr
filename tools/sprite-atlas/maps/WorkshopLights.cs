using System.Numerics;
using System.Runtime.InteropServices;
using StardewPBR;
using Camera=StardewPBR.Survey;

internal partial class Survey
{
    // Orthographic shadow maps give each lamp a single direction across
    // the work surface. A handle near the center represents overhead light.
    sealed class Directional
    {
        const int Size=384;
        readonly float[] depth=new float[Size*Size];
        readonly Vector3 center,right,up,toward;
        readonly float scale;
        internal Directional(WorldMesh mesh,Vector3 center,float span,Lamp position)
        {
            float x=Math.Clamp(position.X,-1,1),y=Math.Clamp(position.Y,-1,1);
            float z=Math.Max(.12f,1.4f-.90f*MathF.Sqrt(x*x+y*y));
            toward=Vector3.Normalize(new(x,y,z));
            right=x*x+y*y<1e-6f?Vector3.UnitX:Vector3.Normalize(Vector3.Cross(Vector3.UnitZ,toward));
            up=Vector3.Cross(toward,right);
            this.center=center;
            scale=Size/(span*2.5f);
            Array.Fill(depth,float.NegativeInfinity);
            foreach(var batch in mesh.Batches)
            {
                var delta=Vector3.Abs(Reconstruction.Game.Physical(batch.Center)-center);
                if((delta-Reconstruction.Game.Physical(batch.Radius)).X>span*2 ||
                   delta.Y-batch.Radius.Y>span*2 || delta.Z-batch.Radius.Z>span*2)continue;
                for(int i=batch.Start;i<batch.End;i++)
                {
                    var p=mesh.Ground[i];
                    if(p.Transmits)continue;
                    var a=Project(Reconstruction.Game.Physical(p.A));
                    var b=Project(Reconstruction.Game.Physical(p.B));
                    var c=Project(Reconstruction.Game.Physical(p.C));
                    var d=Project(Reconstruction.Game.Physical(p.D));
                    Raster(a,b,c);Raster(a,c,d);
                }
            }
        }
        Vector3 Project(Vector3 point)
        {
            var d=point-center;
            return new(Size*.5f+scale*Vector3.Dot(d,right),Size*.5f+scale*Vector3.Dot(d,up),Vector3.Dot(d,toward));
        }
        void Raster(Vector3 a,Vector3 b,Vector3 c)
        {
            var min=Vector3.Min(a,Vector3.Min(b,c));
            var max=Vector3.Max(a,Vector3.Max(b,c));
            int x1=Math.Max(0,(int)min.X),x2=Math.Min(Size-1,(int)max.X);
            int y1=Math.Max(0,(int)min.Y),y2=Math.Min(Size-1,(int)max.Y);
            if(x1>x2 || y1>y2)return;
            b-=a;c-=a;
            float det=b.X*c.Y-c.X*b.Y;
            if(MathF.Abs(det)<1e-6f)return;
            for(int y=y1;y<=y2;y++)
            for(int x=x1;x<=x2;x++)
            {
                float dx=x+.5f-a.X,dy=y+.5f-a.Y;
                float u=(dx*c.Y-dy*c.X)/det,v=(dy*b.X-dx*b.Y)/det;
                if(u<0 || v<0 || u+v>1)continue;
                int i=y*Size+x;
                depth[i]=Math.Max(depth[i],a.Z+u*b.Z+v*c.Z);
            }
        }
        internal float Light(Vector3 point,Vector3 normal)
        {
            float facing=Vector3.Dot(normal,toward);
            if(facing<=0)return 0;
            var s=Project(point);
            if(s.X<1 || s.X>=Size-1 || s.Y<1 || s.Y>=Size-1)return facing;
            // Scale the depth bias by shadow texel size and receiver slope.
            float test=s.Z+1.25f/(scale*Math.Max(.12f,facing));
            int x=(int)(s.X-.5f),y=(int)(s.Y-.5f),i=y*Size+x;
            float u=s.X-.5f-x,v=s.Y-.5f-y;
            float Sample(int k)=>depth[k]<=test?1:0;
            float visible=(1-v)*((1-u)*Sample(i)+u*Sample(i+1))+
                          v*((1-u)*Sample(i+Size)+u*Sample(i+Size+1));
            return visible*facing;
        }
    }

    static void DrawWorkshop(ViewRequest v,Camera camera,uint[] pixels,byte[] packet)
    {
        packet.AsSpan(pixels.Length*4).Fill(byte.MaxValue);
        if(camera.PublishedMesh is not { } mesh || camera.PickGround is not { } ids ||
           v.TileX is not int x || v.TileY is not int y || v.Layer==null ||
           !camera.DisplayedScene.Frame.World.PatternAt.TryGetValue((x,y,v.Layer),out var item) ||
           !mesh.Patterns.TryGetValue(item,out var range))return;
        var grid=item.Stamp.Grid;
        int left=item.X*16,top=item.Y*16;
        Directional? key=null,fill=null;
        if(v.Lights)
        {
            var lo=new Vector3(float.MaxValue);var hi=new Vector3(float.MinValue);
            void Include(Vector3 p){lo=Vector3.Min(lo,p);hi=Vector3.Max(hi,p);}
            for(int j=range.Start;j<range.End;j++)
            {
                var p=mesh.Ground[j];
                Include(p.A);Include(p.B);Include(p.C);Include(p.D);
            }
            var center=Reconstruction.Game.Physical((lo+hi)*.5f);
            float span=Math.Max(8,Reconstruction.Game.Physical(hi-lo).Length()*.74f);
            key=new(mesh,center,span,v.KeyLight??new(-.8f,.38f));
            fill=new(mesh,center,span,v.FillLight??new(.8f,.38f));
        }
        // Independent screen bands read the same two immutable shadow maps.
        void Shade(int begin,int end)
        {
            var uv=MemoryMarshal.Cast<byte,ushort>(packet.AsSpan(pixels.Length*4));
            int last=-1;
            Vector3 n=default;
            for(int i=begin;i<end;i++)
            {
                int id=ids[i]-1;
                bool target=id>=range.Start && id<range.End;
                if(id<0 || (!target && key==null) || camera.SurfaceAt(i%v.Width,i/v.Width) is not { } hit)continue;
                if(target)
                {
                    uv[i*2]=(ushort)Math.Clamp((int)((hit.X-left)*128),0,grid.Width*128-1);
                    uv[i*2+1]=(ushort)Math.Clamp((int)((hit.Y-hit.Z-top)*128),0,grid.Height*128-1);
                }
                if(key==null)continue;
                var at=Reconstruction.Game.Physical(hit);
                if(id!=last){last=id;n=Reconstruction.Game.Normal(mesh.Ground[id].N);}
                float light=.42f+.68f*key.Light(at,n)+.48f*fill!.Light(at,n);
                uint color=pixels[i];
                uint Channel(int bit)=>(uint)Math.Min(255,((color>>bit)&255)*light)<<bit;
                pixels[i]=0xff000000u|Channel(0)|Channel(8)|Channel(16);
            }
        }
        int bands=pixels.Length<65536?1:Math.Clamp(Environment.ProcessorCount-2,1,4);
        if(bands==1)Shade(0,pixels.Length);
        else Parallel.For(0,bands,b=>Shade(pixels.Length*b/bands,pixels.Length*(b+1)/bands));
    }
}
