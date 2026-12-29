namespace StardewPBR;

// Diagnostic only. The shipping assembly has no depth readback entry point.
internal static partial class ShadowBackend
{
    static readonly object gate=new();
    static ShadowDevice? device;
    static Action<string>? warn;
    internal static ShadowDevice? Device=>device;
    internal static void Start(Action<string> report)
    {
        lock(gate)
        {
            warn=report;
            if(device!=null)return;
            ShadowContext? context=null;
            try
            {
                context=new();
                device=new(context);
            }
            catch(Exception e)
            {
                context?.Dispose();
                report("Triangle shadows using CPU rasterization. "+e.Message);
            }
        }
    }
    internal static void Stop()
    {
        lock(gate){device?.Dispose();device=null;}
    }
    static partial void Compare(DepthField field,ModelInstance[] models,ref bool done)
    {
        lock(gate)
        {
            if(device!=null)
            {
                try{device.Render(field,models);done=true;return;}
                catch(Exception e)
                {
                    warn?.Invoke("GPU shadow pass failed. Switching to CPU triangles. "+e.Message);
                    device.Dispose();device=null;
                }
            }
        }
    }
}

internal sealed unsafe partial class ShadowDevice
{
    int width,height;
    internal int Passes {get;private set;}
    internal void Render(DepthField target,ModelInstance[] models)
    {
        gl.Begin();
        try
        {
            var read=(delegate* unmanaged<int,int,int,int,uint,uint,void*,void>)gl.Get("ReadPixels");
            if(frame==0)
            {
                uint id;
                ((delegate* unmanaged<int,uint*,void>)gl.Get("GenFramebuffers"))(1,&id);
                ((delegate* unmanaged<uint,uint,void>)gl.Get("BindFramebuffer"))(Framebuffer,id);
                ((delegate* unmanaged<int,uint*,void>)gl.Get("GenRenderbuffers"))(1,&id);
                ((delegate* unmanaged<uint,uint,void>)gl.Get("BindRenderbuffer"))(Renderbuffer,id);
                ((delegate* unmanaged<uint,uint,uint,uint,void>)gl.Get("FramebufferRenderbuffer"))(Framebuffer,0x8D00,Renderbuffer,id);
                ((delegate* unmanaged<uint,void>)gl.Get("DrawBuffer"))(0);
                ((delegate* unmanaged<uint,void>)gl.Get("ReadBuffer"))(0);
                ((delegate* unmanaged<uint,void>)gl.Get("Enable"))(0x0B71);
            }
            frame++;
            if(width<target.Width || height<target.Height)
            {
                width=Math.Max(width,target.Width);height=Math.Max(height,target.Height);
                ((delegate* unmanaged<uint,uint,int,int,void>)gl.Get("RenderbufferStorage"))
                    (Renderbuffer,0x8CAC,width,height);
                if(((delegate* unmanaged<uint,uint>)gl.Get("CheckFramebufferStatus"))(Framebuffer)!=0x8CD5)
                    throw new InvalidOperationException("Incomplete depth framebuffer");
            }
            ((delegate* unmanaged<uint,void>)gl.Get("Clear"))(0x0100);
            for(int i=0;i<target.Views.Length;i++)
                Render(target.Views[i],i%3*target.W,i/3*target.H,target.W,target.H,models);
            // Explicit depth comparison in the test harness only.
            fixed(float* dst=target.Values)read(0,0,target.Width,target.Height,Depth,Float,dst);
            CheckError();
            Passes++;
            Collect();
        }
        finally{gl.End();}
    }
}
