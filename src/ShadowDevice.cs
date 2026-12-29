using System.Numerics;
using System.Text;

namespace StardewPBR;

// All buffers and state belong to the private GL context. A mesh upload
// survives camera changes, both lights and all instances of the model.
internal sealed unsafe class ShadowDevice : IDisposable
{
    const uint ArrayBuffer=0x8892,Elements=0x8893,Framebuffer=0x8D40,Renderbuffer=0x8D41;
    const uint Float=0x1406,Depth=0x1902;
    const int Batch=128;
    readonly ShadowContext gl;
    readonly delegate* unmanaged<uint,uint,void> bind;
    readonly delegate* unmanaged<int,uint*,void> generate,delete;
    readonly delegate* unmanaged<uint,nint,void*,uint,void> upload;
    readonly delegate* unmanaged<int,int,int,int,void> viewport;
    readonly delegate* unmanaged<uint,int,uint,byte,int,void*,void> attribute;
    readonly delegate* unmanaged<int,int,float*,void> translations;
    readonly delegate* unmanaged<int,int,byte,float*,void> transform;
    readonly delegate* unmanaged<uint,int,uint,void*,int,void> draw;
    readonly delegate* unmanaged<int,int,int,int,uint,uint,void*,void> read;
    readonly delegate* unmanaged<uint> error;
    readonly int locations,projection;
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<IndexedModel,Buffer> buffers=new();
    readonly List<Buffer> resident=new();
    readonly Dictionary<IndexedModel,List<Vector3>> groups=new();
    readonly Stack<List<Vector3>> lists=new();
    sealed class Buffer
    {
        internal uint Vertex,Index;
        internal readonly WeakReference<IndexedModel> Model;
        internal Buffer(IndexedModel m)=>Model=new(m);
    }
    int width,height;
    long frame;
    internal string Renderer {get;}
    internal int Uploads {get;private set;}
    internal int Draws {get;private set;}
    internal int InstancedDraws {get;private set;}
    internal int Passes {get;private set;}
    internal ShadowDevice(ShadowContext context)
    {
        gl=context;
        nint Fn(string name)=>gl.Get(name);
        gl.Begin();
        try
        {
            string Info(uint field)=>System.Runtime.InteropServices.Marshal.PtrToStringAnsi(
                ((delegate* unmanaged<uint,nint>)Fn("GetString"))(field))??"Unknown";
            Renderer=Info(0x1F01)+" / "+Info(0x1F02);
            bind=(delegate* unmanaged<uint,uint,void>)Fn("BindBuffer");
            generate=(delegate* unmanaged<int,uint*,void>)Fn("GenBuffers");
            delete=(delegate* unmanaged<int,uint*,void>)Fn("DeleteBuffers");
            upload=(delegate* unmanaged<uint,nint,void*,uint,void>)Fn("BufferData");
            viewport=(delegate* unmanaged<int,int,int,int,void>)Fn("Viewport");
            attribute=(delegate* unmanaged<uint,int,uint,byte,int,void*,void>)Fn("VertexAttribPointer");
            translations=(delegate* unmanaged<int,int,float*,void>)Fn("Uniform3fv");
            transform=(delegate* unmanaged<int,int,byte,float*,void>)Fn("UniformMatrix4fv");
            draw=(delegate* unmanaged<uint,int,uint,void*,int,void>)Fn("DrawElementsInstanced");
            read=(delegate* unmanaged<int,int,int,int,uint,uint,void*,void>)Fn("ReadPixels");
            error=(delegate* unmanaged<uint>)Fn("GetError");
            uint program=((delegate* unmanaged<uint>)Fn("CreateProgram"))();
            void Check(uint handle,bool shader)
            {
                int ok=0;
                ((delegate* unmanaged<uint,uint,int*,void>)Fn(shader?"GetShaderiv":"GetProgramiv"))
                    (handle,shader?0x8B81u:0x8B82u,&ok);
                if(ok!=0)return;
                byte* log=stackalloc byte[2048];
                int size=0;
                ((delegate* unmanaged<uint,int,int*,byte*,void>)Fn(shader?"GetShaderInfoLog":"GetProgramInfoLog"))
                    (handle,2048,&size,log);
                throw new InvalidOperationException(Encoding.UTF8.GetString(log,size));
            }
            void Attach(uint type,string source)
            {
                uint shader=((delegate* unmanaged<uint,uint>)Fn("CreateShader"))(type);
                fixed(byte* text=Encoding.ASCII.GetBytes("#version 150\n"+source+"\0"))
                {
                    var ptr=text;
                    ((delegate* unmanaged<uint,int,byte**,int*,void>)Fn("ShaderSource"))(shader,1,&ptr,null);
                }
                ((delegate* unmanaged<uint,void>)Fn("CompileShader"))(shader);
                Check(shader,true);
                ((delegate* unmanaged<uint,uint,void>)Fn("AttachShader"))(program,shader);
                ((delegate* unmanaged<uint,void>)Fn("DeleteShader"))(shader);
            }
            Attach(0x8B31,"in vec3 position; uniform mat4 light; uniform vec3 offsets["+Batch+"];"+
                "void main(){gl_Position=light*vec4(position+offsets[gl_InstanceID],1.0);}");
            Attach(0x8B30,"void main(){}");
            fixed(byte* name=Encoding.ASCII.GetBytes("position\0"))
                ((delegate* unmanaged<uint,uint,byte*,void>)Fn("BindAttribLocation"))(program,0,name);
            ((delegate* unmanaged<uint,void>)Fn("LinkProgram"))(program);
            Check(program,false);
            ((delegate* unmanaged<uint,void>)Fn("UseProgram"))(program);
            int Uniform(string symbol)
            {
                fixed(byte* name=Encoding.ASCII.GetBytes(symbol+"\0"))
                {
                    int id=((delegate* unmanaged<uint,byte*,int>)Fn("GetUniformLocation"))(program,name);
                    return id>=0?id:throw new InvalidOperationException(symbol);
                }
            }
            projection=Uniform("light");locations=Uniform("offsets[0]");
            uint id=0;
            ((delegate* unmanaged<int,uint*,void>)Fn("GenVertexArrays"))(1,&id);
            ((delegate* unmanaged<uint,void>)Fn("BindVertexArray"))(id);
            ((delegate* unmanaged<uint,void>)Fn("EnableVertexAttribArray"))(0);
            ((delegate* unmanaged<int,uint*,void>)Fn("GenFramebuffers"))(1,&id);
            ((delegate* unmanaged<uint,uint,void>)Fn("BindFramebuffer"))(Framebuffer,id);
            ((delegate* unmanaged<int,uint*,void>)Fn("GenRenderbuffers"))(1,&id);
            ((delegate* unmanaged<uint,uint,void>)Fn("BindRenderbuffer"))(Renderbuffer,id);
            ((delegate* unmanaged<uint,uint,uint,uint,void>)Fn("FramebufferRenderbuffer"))(Framebuffer,0x8D00,Renderbuffer,id);
            ((delegate* unmanaged<uint,void>)Fn("DrawBuffer"))(0);
            ((delegate* unmanaged<uint,void>)Fn("ReadBuffer"))(0);
            ((delegate* unmanaged<uint,void>)Fn("Enable"))(0x0B71);
            CheckError();
        }
        finally{gl.End();}
    }
    void CheckError()
    {
        uint code=error();
        if(code!=0)throw new InvalidOperationException($"Shadow GL error 0x{code:x}");
    }
    void Bind(IndexedModel model)
    {
        if(!buffers.TryGetValue(model,out var b))
        {
            uint vertex,index;
            generate(1,&vertex);generate(1,&index);
            bind(ArrayBuffer,vertex);bind(Elements,index);
            fixed(Vector3* v=model.Vertices)upload(ArrayBuffer,model.Vertices.Length*sizeof(Vector3),v,0x88E4);
            fixed(int* i=model.Indices)upload(Elements,model.Indices.Length*sizeof(int),i,0x88E4);
            buffers.Add(model,b=new(model){Vertex=vertex,Index=index});
            resident.Add(b);
            Uploads++;
        }
        else{bind(ArrayBuffer,b.Vertex);bind(Elements,b.Index);}
    }
    void Render(LightView view,int left,int top,int w,int h,ModelInstance[] objects)
    {
        viewport(left,top,w,h);
        var matrix=view.Matrix;
        transform(projection,1,0,(float*)&matrix);
        foreach(var item in objects)
        {
            if(item.Model.Indices.Length==0 || !view.Intersects(item))continue;
            if(!groups.TryGetValue(item.Model,out var offsets))
                groups.Add(item.Model,offsets=lists.Count!=0?lists.Pop():new());
            offsets.Add(item.Offset);
        }
        Vector3* chunk=stackalloc Vector3[Batch];
        foreach(var (mesh,offsets) in groups)
        {
            Bind(mesh);
            attribute(0,3,Float,0,sizeof(Vector3),null);
            for(int start=0;start<offsets.Count;start+=Batch)
            {
                int count=Math.Min(Batch,offsets.Count-start);
                for(int i=0;i<count;i++)chunk[i]=offsets[start+i];
                translations(locations,count,(float*)chunk);
                draw(4,mesh.Indices.Length,0x1405,null,count);
                Draws++;
                if(count>1)InstancedDraws++;
            }
            offsets.Clear();lists.Push(offsets);
        }
        groups.Clear();
    }
    internal void Render(DepthField target,ModelInstance[] models)
    {
        gl.Begin();
        try
        {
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
            // Native art still composites on the CPU. Read the atlas once,
            // never once per model, cube face or receiving pixel.
            fixed(float* dst=target.Values)read(0,0,target.Width,target.Height,Depth,Float,dst);
            CheckError();
            Passes++;
            if(frame%16==0)
            for(int slot=resident.Count-1;slot>=0;slot--)
            {
                var b=resident[slot];
                if(b.Model.TryGetTarget(out _))continue;
                uint v=b.Vertex,i=b.Index;
                delete(1,&v);delete(1,&i);
                resident[slot]=resident[^1];resident.RemoveAt(resident.Count-1);
            }
        }
        finally{gl.End();}
    }
    public void Dispose()=>gl.Dispose();
}
