using System.Buffers.Binary;
using System.IO.Compression;

namespace StardewPBR;

// Source rectangles are in native texture pixels. Never persist machine paths.
internal readonly record struct SpriteOrigin(string Asset,int X,int Y,int Width,int Height)
{
    internal static string? LocalName(string? name)
    {
        if(string.IsNullOrWhiteSpace(name))return null;
        string path=name.Replace('\\','/');
        return path.StartsWith('/') || path.Contains(':')?path[(path.LastIndexOf('/')+1)..]:path;
    }

    public override string ToString()=>$"{LocalName(Asset)}@{X},{Y},{Width},{Height}";
}

// Keep inventory identity separate from the actual part under the cursor.
// One exhibit can have several moving, independently shaded surfaces.
public sealed record NoteSurface(string Id,string Kind,string Form,int Owner,
    int X,int Y,int Width,int Height,string? Asset=null,string? Design=null,string? Pose=null)
{
    internal static NoteSurface Actor(Cutout body,MapWindow area,int index)
    {
        var shape=body.Prop;
        string kind=body.IsHeldTool?"Tool":body.IsFarmer?"Farmer":body.Gate!=null?"Gate":
            body.RailArt!=null?"Fence":shape?.Kind.ToString()??"Actor";
        string? design=shape!=null && shape.Design!=StardewPBR.Design.None?shape.Design.ToString():null;
        // Process-random hash codes and actor-array slots are not model IDs.
        // Hash just the occupied texels so a generic moving sheet still has
        // a reproducible pose identifier after a relaunch or palette swap.
        uint hash=2166136261;
        foreach(byte a in body.Silhouette)hash=unchecked((hash^(a==0?0u:1u))*16777619u);
        string pose=$"{body.Width}x{body.Height}-{hash:x8}";
        var asset=SpriteOrigin.LocalName(body.ReviewAsset);
        string id=body.ReviewId??(body.IsFarmer && !body.IsHeldTool?"actor:Farmer":
            design!=null?"design:"+design:
            asset!=null?$"actor:{kind}:{asset}":$"actor:{kind}:{pose}");
        return new(id,kind,shape?.Form.ToString()??"Cutout",-1-index,
            area.X+body.Left,area.Y+body.Y-body.Height,body.Width,body.Height,asset,design,pose);
    }

    internal static NoteSurface Static(Scene scene,int owner,string form)
    {
        var f=scene.Frame;
        if((uint)owner>=f.Sprites.Length)
            return new("surface:"+form,"Terrain",form,owner,f.Area.X,f.Area.Y,scene.W,scene.H);
        var sprite=f.Sprites[owner];
        string? design=sprite.Design!=StardewPBR.Design.None?sprite.Design.ToString():null;
        string? source=f.ReviewSources?.TryGetValue(owner,out var origin)==true?origin.ToString():null;
        string key=design!=null?"design:"+design:source!=null?$"sprite:{sprite.Kind}:{source}":
            $"sprite:{sprite.Kind}:{form}:{sprite.Width}x{sprite.Height}";
        return new(key,sprite.Kind.ToString(),form,owner,f.Area.X+sprite.X,f.Area.Y+sprite.Y,
            sprite.Width,sprite.Height,source,design);
    }
}

public sealed record NoteEvidence(string Camera,string Channel,string? Build,NoteSurface Surface,
    bool Positional,float? Yaw=null,float? Elevation=null,float? Zoom=null);

public sealed record NoteImage(string File,int Width,int Height,int X,int Y);

internal sealed record NotePicture(int Width,int Height,int X,int Y,uint[] Pixels)
{
    internal static void Crossfade(uint[] pixels,uint[] prior,byte amount)
    {
        for(int i=0;i<pixels.Length;i++)
        {
            uint a=pixels[i],b=prior[i];
            uint Mix(int shift)=>((((a>>shift)&255)*amount+((b>>shift)&255)*(255u-amount)+127)/255)<<shift;
            pixels[i]=Mix(0)|Mix(8)|Mix(16)|0xff000000;
        }
    }

    internal static NotePicture Mark(int width,int height,double x,double y,uint[] pixels)
    {
        if(width<=0 || height<=0 || pixels.Length!=checked(width*height))throw new ArgumentException("Invalid game image");
        int cx=Math.Clamp((int)Math.Floor(x),0,width-1),cy=Math.Clamp((int)Math.Floor(y),0,height-1);
        // Hollow black and magenta reticle. Leave the entire hit texel and
        // its immediate neighbours intact even at native source resolution.
        int unit=Math.Clamp(width/400,1,4);
        for(int v=Math.Max(0,cy-8*unit);v<=Math.Min(height-1,cy+8*unit);v++)
        for(int u=Math.Max(0,cx-8*unit);u<=Math.Min(width-1,cx+8*unit);u++)
        {
            int dx=Math.Abs(u-cx),dy=Math.Abs(v-cy);
            int r=Math.Max(dx,dy),d=Math.Min(dx,dy);
            if(r<3*unit || d>unit)continue;
            pixels[u+v*width]=r>=4*unit && r<8*unit && d<=(unit-1)/2?0xffff26ff:0xff100814;
        }
        return new(width,height,cx,cy,pixels);
    }

    // Encode the one readback on the CPU. No other frame, GPU upload or
    // native image library is needed. Ignore any residual layer alpha.
    internal void Write(Stream output)
    {
        output.Write(new byte[]{137,80,78,71,13,10,26,10});
        byte[] header=new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header,Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4),Height);
        header[8]=8;header[9]=2;
        Chunk(output,"IHDR",header);
        using var data=new MemoryStream();
        using(var compressor=new ZLibStream(data,CompressionLevel.Fastest,true))
        {
            var row=new byte[1+Width*3];
            for(int y=0;y<Height;y++)
            {
                for(int x=0;x<Width;x++)
                {
                    uint rgba=Pixels[y*Width+x];
                    row[3*x+1]=(byte)rgba;
                    row[3*x+2]=(byte)(rgba>>8);
                    row[3*x+3]=(byte)(rgba>>16);
                }
                compressor.Write(row);
            }
        }
        Chunk(output,"IDAT",data.GetBuffer().AsSpan(0,(int)data.Length));
        Chunk(output,"IEND",ReadOnlySpan<byte>.Empty);
    }

    static readonly uint[] crcTable=Enumerable.Range(0,256).Select(value=>{
        uint crc=(uint)value;
        for(int i=0;i<8;i++)crc=(crc&1)==0?crc>>1:(crc>>1)^0xedb88320u;
        return crc;
    }).ToArray();

    static void Chunk(Stream output,string name,ReadOnlySpan<byte> bytes)
    {
        Span<byte> word=stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(word,bytes.Length);
        output.Write(word);
        System.Text.Encoding.ASCII.GetBytes(name,word);
        output.Write(word);
        output.Write(bytes);
        uint crc=uint.MaxValue;
        foreach(byte value in word)crc=Update(crc,value);
        foreach(byte value in bytes)crc=Update(crc,value);
        BinaryPrimitives.WriteUInt32BigEndian(word,~crc);
        output.Write(word);

        static uint Update(uint crc,byte value)=>(crc>>8)^crcTable[(crc^value)&255];
    }
}
