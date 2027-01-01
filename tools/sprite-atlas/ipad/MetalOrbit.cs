using System.Net;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using StardewPBR;
using Camera=StardewPBR.Survey;

internal partial class Survey
{
    [DllImport("__Internal")] static extern int atlas_setup(IntPtr page);
    [DllImport("__Internal")] static extern void atlas_hide();
    [DllImport("__Internal")] static extern int atlas_upload([In] Vertex[] vertices,int count,[In] byte[] rgb,int width,int height);
    [DllImport("__Internal")] static extern int atlas_present([In] float[] camera,float x,float y,float width,float height);
    static bool enabled;
    internal static void SetupMotion(IntPtr page)=>enabled=atlas_setup(page)!=0;

    [StructLayout(LayoutKind.Sequential)]
    readonly record struct Vertex(Vector3 Point,uint Ink,Vector2 Shift,float Tone);
    sealed record MotionRequest(long Id,float Left,float Top,float Width,float Height,
        int W,int H,float X,float Y,float? Z,float AnchorX,float AnchorY,float Zoom,float Yaw,float Pitch);

    sealed partial class Session
    {
        internal MotionSource? displayed,inspector;
    }

    // Keep only the already rendered camera. A new map, draft or tile view
    // invalidates its handle. Drawing a drag does not run the world builder.
    sealed class MotionSource
    {
        static long sequence;
        readonly Preview preview;
        readonly Camera source;
        readonly ViewRequest view;
        internal readonly long Id=Interlocked.Increment(ref sequence);
        internal MotionSource(Preview map,Camera camera,ViewRequest request,WebHeaderCollection headers)
        {
            preview=map;source=camera;view=request;
            if(enabled)headers["X-Motion"]=Id.ToString();
        }

        internal bool Upload()
        {
            var scene=source.DisplayedScene;
            preview.TerrainPaint(view.TerrainOnly);
            var mesh=source.PublishedMesh;
            if(mesh==null)return false;
            const int max=3000000;
            int estimate=source.OnlyRoomSprite is { } single?single.Faces.Length*3:mesh.Ground.Count*6;
            if(estimate>max)return false;
            var vertices=new List<Vertex>(estimate);
            void Triangle(Vector3 a,Vector3 b,Vector3 c,Vector3 n,uint ink,Vector2 shift)
            {
                if(a==b || a==c || b==c)return;
                var calibration=Reconstruction.Game;
                float tone=(112+Vector3.Dot(calibration.Normal(n),new Vector3(-47,33,71))+
                    Math.Min(34,(a.Z+b.Z+c.Z)*.16f*calibration.ZScale))/255;
                vertices.Add(new(a,ink,shift,tone));vertices.Add(new(b,ink,shift,tone));vertices.Add(new(c,ink,shift,tone));
            }
            void Solid(Facet[] faces,Vector3 offset,int owner)
            {
                bool rim=scene.Frame.World.RoomTrim.TryGetValue(owner,out var trim);
                foreach(var f in faces)
                    Triangle(f.A+offset,f.B+offset,f.C+offset,f.Normal,0,new(0,rim?trim.PaintShift:0));
            }
            // Pack each distinct drawing once below the native map texture.
            // A merged panel can cross many colors without adding vertices.
            var offsets=new Dictionary<PatternStamp,int>();
            int rows=scene.H;
            foreach(var item in mesh.PatternPaint.Values)
            {
                var stamp=item.Stamp;
                if(offsets.ContainsKey(stamp))continue;
                if(stamp.Grid.Width>scene.W || (long)(rows+stamp.Grid.Height)*scene.W>32000000)return false;
                offsets.Add(stamp,rows);
                rows+=stamp.Grid.Height;
            }
            var rgb=scene.Frame.Rgb;
            if(offsets.Count>0)
            {
                var buffer=new byte[rows*scene.W*3];
                rgb.CopyTo(buffer,0);
                foreach(var (stamp,top) in offsets)
                for(int i=0;i<stamp.Ink.Length;i++)
                {
                    int j=3*((top+i/stamp.Grid.Width)*scene.W+i%stamp.Grid.Width);
                    uint color=stamp.Ink[i];
                    buffer[j]=(byte)color;buffer[j+1]=(byte)(color>>8);buffer[j+2]=(byte)(color>>16);
                }
                rgb=buffer;
            }
            if(source.OnlyRoomSprite is { } room)Solid(room.Faces,room.Offset,room.Owner);
            else
            {
                for(int i=0;i<mesh.Ground.Count;i++)
                {
                    var p=mesh.Ground[i];
                    uint ink=p.FixtureInk!=0?p.FixtureInk:p.Unpainted&&!p.RockSide&&!p.PaintHiddenGround?OrbitArt.UnpaintedBuilding:0;
                    var shift=Vector2.Zero;
                    if(p.Authored && mesh.PatternPaint.TryGetValue(i,out var item))
                    {
                        shift=new(-16*item.X,offsets[item.Stamp]-16*item.Y);
                        ink=0;
                    }
                    Triangle(p.A,p.B,p.C,p.N,ink,shift);
                    Triangle(p.A,p.C,p.D,p.N,ink,shift);
                }
                if(!source.OnlyGround)
                {
                    for(int i=0;i<scene.Proxies.Length;i++)
                    {
                        var p=scene.Proxies[i];
                        if(!WorldPrimitives.Placed(scene,p))continue;
                        if(p.Mesh==null || vertices.Count+3*p.Mesh.WorldFaces.Length>max)return false;
                        Solid(p.Mesh.WorldFaces,WorldPrimitives.Placement(p,scene.Support(p)+p.Lift),i);
                    }
                    if(scene.Sheets.Length!=0 || scene.Signs.Length!=0)return false;
                }
            }
            return vertices.Count>0 && atlas_upload(vertices.ToArray(),vertices.Count,
                rgb,scene.W,rows)!=0;
        }

        internal bool Present(MotionRequest r)
        {
            if(r.W<1 || r.H<1 || r.Width<1 || r.Height<1 || r.Width>4096 || r.Height>4096 ||
               r.Zoom is <=0 or >128 || r.Pitch is <5 or >90)return false;
            // Use Survey's exact projection, including fitted solo objects and
            // the depth-derived pivot after panning. Only the basis changes.
            var scene=source.DisplayedScene;
            float z=r.Z??source.Pivot.Z;
            var pivot=view.Solo?source.Pivot:new Vector3(r.X,r.Y+z,z);
            var lens=new OrbitLens(r.W,r.H,pivot,new(r.AnchorX,r.AnchorY),r.Zoom*(source.Scale/view.Zoom));
            var cam=new Camera(scene.W,scene.H,new(r.Yaw,r.Pitch),false,[],[],lens:lens,calibration:Reconstruction.Game);
            var origin=cam.Project(pivot);
            Vector3 Axis(Vector3 axis)=>(cam.Project(pivot+axis*64)-origin)/64;
            var x=Axis(Vector3.UnitX);var y=Axis(Vector3.UnitY);var v=Axis(Vector3.UnitZ);
            var b=origin-x*pivot.X-y*pivot.Y-v*pivot.Z;
            float u=2f/r.W,t=-2f/r.H,d=1f/32768;
            float[] rows=[x.X*u,y.X*u,v.X*u,b.X*u-1,x.Y*t,y.Y*t,v.Y*t,b.Y*t+1,
                x.Z*d,y.Z*d,v.Z*d,b.Z*d+.5f,0,0,view.Plain?1:0,0];
            return atlas_present(rows,r.Left,r.Top,r.Width,r.Height)!=0;
        }
    }

    internal sealed partial class Builder
    {
        long resident,visible;
        internal bool Motion(string path,string body)
        {
            if(!enabled)return false;
            if(path=="/settled")
            {
                if(long.TryParse(body,out long id) && id==visible){atlas_hide();visible=0;}
                return true;
            }
            var r=JsonSerializer.Deserialize<MotionRequest>(body,web)!;
            var src=session.displayed?.Id==r.Id?session.displayed:
                session.inspector?.Id==r.Id?session.inspector:studio.displayed?.Id==r.Id?studio.displayed:null;
            if(src==null)return false;
            if(resident!=r.Id)
            {
                resident=0;
                if(!src.Upload())return false;
                resident=r.Id;
            }
            if(!src.Present(r))return false;
            visible=r.Id;
            return true;
        }
    }
}
