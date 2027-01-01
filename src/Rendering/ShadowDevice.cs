using System.Numerics;
using System.Text;

namespace StardewPBR;

// All buffers and state belong to the private GL context. A mesh upload
// survives camera changes, both lights and all instances of the model.
internal sealed unsafe partial class ShadowDevice : IDisposable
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
    readonly delegate* unmanaged<uint> error;
    readonly int locations,projection,filterTint;
    readonly delegate* unmanaged<byte,byte,byte,byte,void> colorMask;
    bool filterPass;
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
    long frame;
    internal string Renderer {get;}
    internal int Uploads {get;private set;}
    internal int Draws {get;private set;}
    internal int InstancedDraws {get;private set;}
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
            draw=(delegate* unmanaged<uint,int,uint,void*,int,void>)Fn(gl.Legacy?"DrawElementsInstancedARB":"DrawElementsInstanced");
            error=(delegate* unmanaged<uint>)Fn("GetError");
            // Filtered shadows store depth in a floating point color target.
            // NV177 can return clip Z (e.g. 47.83) for gl_FragCoord.z here.
            // Interpolate clip Z and W together and apply the viewport depth
            // transform explicitly for both sun and perspective cube faces.
            depthProgram=Link((gl.Legacy?"attribute":"in")+" vec3 position; uniform mat4 light; uniform vec3 offsets["+Batch+"];"+
                (gl.Legacy?"varying":"out")+" vec2 clipZW;"+
                "void main(){gl_Position=light*vec4(position+offsets[gl_InstanceID],1.0);clipZW=gl_Position.zw;}",
                (gl.Legacy?"#define OUT gl_FragColor\n":"out vec4 OUT;\n")+
                (gl.Legacy?"varying":"in")+" vec2 clipZW;uniform vec3 filterTint;"+
                "void main(){float z=.5*(clipZW.x/clipZW.y)+.5;OUT=vec4(z,z,filterTint.r*256.+filterTint.g,filterTint.b);}");
            colorMask=(delegate* unmanaged<byte,byte,byte,byte,void>)Fn("ColorMask");
            ((delegate* unmanaged<uint,void>)Fn("UseProgram"))(depthProgram);
            int Uniform(string name)=>Location(depthProgram,name);
            projection=Uniform("light");locations=Uniform("offsets[0]");filterTint=Uniform("filterTint");
            uint id=0;
            ((delegate* unmanaged<int,uint*,void>)Fn(gl.Legacy?"GenVertexArraysAPPLE":"GenVertexArrays"))(1,&id);
            ((delegate* unmanaged<uint,void>)Fn(gl.Legacy?"BindVertexArrayAPPLE":"BindVertexArray"))(id);
            ((delegate* unmanaged<uint,void>)Fn("EnableVertexAttribArray"))(0);
            CheckError();
        }
        finally{gl.End();}
    }
    readonly uint depthProgram;
    uint Link(string vertex,string fragment)
    {
        nint Fn(string name)=>gl.Get(name);
        string header=gl.Legacy?"#version 120\n#extension GL_EXT_gpu_shader4 : require\n":"#version 150\n";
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
            fixed(byte* text=Encoding.ASCII.GetBytes(header+source+"\0"))
            {
                var ptr=text;
                ((delegate* unmanaged<uint,int,byte**,int*,void>)Fn("ShaderSource"))(shader,1,&ptr,null);
            }
            ((delegate* unmanaged<uint,void>)Fn("CompileShader"))(shader);
            Check(shader,true);
            ((delegate* unmanaged<uint,uint,void>)Fn("AttachShader"))(program,shader);
            ((delegate* unmanaged<uint,void>)Fn("DeleteShader"))(shader);
        }
        Attach(0x8B31,vertex);
        Attach(0x8B30,fragment);
        fixed(byte* name=Encoding.ASCII.GetBytes("position\0"))
            ((delegate* unmanaged<uint,uint,byte*,void>)Fn("BindAttribLocation"))(program,0,name);
        ((delegate* unmanaged<uint,void>)Fn("LinkProgram"))(program);
        Check(program,false);
        return program;
    }
    int Location(uint program,string symbol)
    {
        nint Fn(string name)=>gl.Get(name);
        fixed(byte* name=Encoding.ASCII.GetBytes(symbol+"\0"))
        {
            int id=((delegate* unmanaged<uint,byte*,int>)Fn("GetUniformLocation"))(program,name);
            return id>=0?id:throw new InvalidOperationException(symbol);
        }
    }
    sealed class TextureMemoryException:InvalidOperationException
    {
        internal TextureMemoryException():base("Shadow GL error 0x505 (out of memory)") { }
    }
    void CheckError()
    {
        uint code=error();
        if(code==0x505)throw new TextureMemoryException();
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
    void Render(LightView view,int left,int top,int w,int h,ModelInstance[] objects,int omit=int.MinValue,bool clip=false,bool opaqueOnly=false)
    {
        viewport(left,top,w,h);
        var matrix=view.Matrix;
        transform(clip?apertureMatrix:projection,1,0,(float*)&matrix);
        foreach(var item in objects)
        {
            if(item.Owner==omit || item.Model.Indices.Length==0 || (filterPass || opaqueOnly) && item.Transmission!=default ||
                !view.Intersects(item))continue;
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
                translations(clip?apertureOffsets:locations,count,(float*)chunk);
                draw(4,mesh.Indices.Length,0x1405,null,count);
                Draws++;
                if(count>1)InstancedDraws++;
            }
            offsets.Clear();lists.Push(offsets);
        }
        groups.Clear();
        if(!filterPass)return;

        // Opaque depth remains in red. Keep depth testing on so only the
        // first translucent surface before that blocker writes GBA. A closed
        // slime must filter once, not once per front, back and internal face.
        colorMask(0,1,1,1);
        foreach(var item in objects)
        {
            if(item.Transmission==default || item.Owner==omit || item.Model.Indices.Length==0 || !view.Intersects(item))continue;
            var c=item.Transmission*255;
            triple(filterTint,MathF.Round(c.X),MathF.Round(c.Y),MathF.Round(c.Z));
            Bind(item.Model);
            attribute(0,3,Float,0,sizeof(Vector3),null);
            chunk[0]=item.Offset;
            translations(locations,1,(float*)chunk);
            draw(4,item.Model.Indices.Length,0x1405,null,1);
            Draws++;
        }
        colorMask(1,0,0,0);
    }
    void Collect()
    {
        if(frame%16!=0)return;
        for(int slot=resident.Count-1;slot>=0;slot--)
        {
            var b=resident[slot];
            if(b.Model.TryGetTarget(out _))continue;
            uint v=b.Vertex,i=b.Index;
            delete(1,&v);delete(1,&i);
            resident[slot]=resident[^1];resident.RemoveAt(resident.Count-1);
        }
    }
    public void Dispose()
    {
        try
        {
            gl.Begin();
            try
            {
                foreach(var buffer in resident)
                {
                    uint v=buffer.Vertex,i=buffer.Index;
                    delete(1,&v);delete(1,&i);
                }
                ReleaseComposite();
                ((delegate* unmanaged<uint,void>)gl.Get("DeleteProgram"))(depthProgram);
            }
            finally{gl.End();}
        }
        finally{gl.Dispose();}
    }
}
