using System.Runtime.InteropServices;

namespace StardewPBR;

// The mod does not own MonoGame's GL state. Use a private drawable and
// restore the calling thread's previous context even on a driver failure.
// The production context shares textures and sync objects with the game.
// Only the diagnostic depth comparison runs without a game context.
internal sealed unsafe class ShadowContext : IDisposable
{
    const string GL="/System/Library/Frameworks/OpenGL.framework/OpenGL";
    [DllImport(GL)] static extern int CGLChoosePixelFormat(int[] attributes,out nint format,out int count);
    [DllImport(GL)] static extern int CGLCreateContext(nint format,nint share,out nint context);
    [DllImport(GL)] static extern int CGLDestroyPixelFormat(nint format);
    [DllImport(GL)] static extern int CGLDestroyContext(nint context);
    [DllImport(GL)] static extern nint CGLGetCurrentContext();
    [DllImport(GL)] static extern int CGLSetCurrentContext(nint ctx);
    readonly bool mac=OperatingSystem.IsMacOS();
    nint lib,context,window,previous,drawable;
    bool ownVideo;
    nint Sdl(string name)=>NativeLibrary.GetExport(lib,"SDL_"+name);
    nint Current()=>mac?CGLGetCurrentContext():((delegate* unmanaged[Cdecl]<nint>)Sdl("GL_GetCurrentContext"))();
    nint Window()=>mac?0:((delegate* unmanaged[Cdecl]<nint>)Sdl("GL_GetCurrentWindow"))();
    void Bind(nint target,nint ctx)
    {
        if((mac?CGLSetCurrentContext(ctx):((delegate* unmanaged[Cdecl]<nint,nint,int>)Sdl("GL_MakeCurrent"))(target,ctx))!=0)
            throw new InvalidOperationException("Cannot bind shadow context");
    }
    internal void Begin()
    {
        previous=Current();drawable=Window();
        Bind(window,context);
    }
    internal void End()=>Bind(drawable,previous);
    internal nint Get(string name)
    {
        if(mac)return NativeLibrary.GetExport(lib,"gl"+name);
        fixed(byte* symbol=System.Text.Encoding.ASCII.GetBytes("gl"+name+"\0"))
        {
            var address=((delegate* unmanaged[Cdecl]<byte*,nint>)Sdl("GL_GetProcAddress"))(symbol);
            if(address==0)throw new EntryPointNotFoundException(name);
            return address;
        }
    }
    internal readonly bool Legacy,Shared;
    internal ShadowContext(bool share=false,bool legacy=false)
    {
        try
        {
            Shared=share;
            if(mac)
            {
                lib=NativeLibrary.Load(GL);
                var parent=share?Current():0;
                if(share && parent==0)throw new InvalidOperationException("No game context");
                Legacy=legacy || share && *(byte*)((delegate* unmanaged<uint,nint>)Get("GetString"))(0x1F02)=='2';
                if(CGLChoosePixelFormat(new[]{99,Legacy?0x1000:0x3200,73,0},out var format,out int count)!=0 || count==0)
                    throw new InvalidOperationException("OpenGL 3.2 unavailable");
                try
                {
                    if(CGLCreateContext(format,parent,out context)!=0)throw new InvalidOperationException("CGL context failed");
                }
                finally{CGLDestroyPixelFormat(format);}
                return;
            }
            string file=OperatingSystem.IsWindows()?"SDL2.dll":"libSDL2-2.0.so.0";
            var root=Environment.GetEnvironmentVariable("PBR_SDL_DIRECTORY")??AppContext.BaseDirectory;
            if(!NativeLibrary.TryLoad(Path.Combine(root,file),out lib))lib=NativeLibrary.Load(file);
            const uint video=0x20;
            if(((delegate* unmanaged[Cdecl]<uint,uint>)Sdl("WasInit"))(video)==0)
            {
                if(((delegate* unmanaged[Cdecl]<uint,int>)Sdl("InitSubSystem"))(video)!=0)
                    throw new InvalidOperationException("SDL video unavailable");
                ownVideo=true;
            }
            var old=Current();var surface=Window();
            var get=(delegate* unmanaged[Cdecl]<int,int*,int>)Sdl("GL_GetAttribute");
            var set=(delegate* unmanaged[Cdecl]<int,int,int>)Sdl("GL_SetAttribute");
            if(share && old==0)throw new InvalidOperationException("No SDL game context");
            int major=2,minor=1,profile=0,shared=0;
            get(17,&major);get(18,&minor);get(21,&profile);get(22,&shared);
            try
            {
                set(17,3);set(18,2);set(21,1);set(22,share?1:0);
                byte title=0;
                window=((delegate* unmanaged[Cdecl]<byte*,int,int,int,int,uint,nint>)Sdl("CreateWindow"))(&title,0,0,1,1,10);
                if(window!=0)context=((delegate* unmanaged[Cdecl]<nint,nint>)Sdl("GL_CreateContext"))(window);
                if(context==0)throw new InvalidOperationException("SDL OpenGL 3.2 unavailable");
            }
            finally
            {
                set(17,major);set(18,minor);set(21,profile);set(22,shared);
                Bind(surface,old);
            }
        }
        catch{Dispose();throw;}
    }
    public void Dispose()
    {
        if(context!=0)
        {
            if(mac)CGLDestroyContext(context);
            else ((delegate* unmanaged[Cdecl]<nint,void>)Sdl("GL_DeleteContext"))(context);
        }
        if(window!=0)((delegate* unmanaged[Cdecl]<nint,void>)Sdl("DestroyWindow"))(window);
        if(ownVideo)((delegate* unmanaged[Cdecl]<uint,void>)Sdl("QuitSubSystem"))(0x20);
        ownVideo=false;
        if(lib!=0)NativeLibrary.Free(lib);
        context=window=lib=0;
    }
}
