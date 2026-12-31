using System.Numerics;

namespace StardewPBR;

internal enum NativeProp : byte { None, CrabBasket, Worms, SeedSpot }

internal static class GroundMarker
{
    internal const int Height=16;

    internal static NativeProp Match(bool seed,int x,int y,int width,int height)
    {
        int start=seed?160:368;
        return y==(seed?0:32) && height==Height && width==(seed?17:16) &&
            x>=start && x<=start+48 && (x-start)%16==0
            ?seed?NativeProp.SeedSpot:NativeProp.Worms:NativeProp.None;
    }

    static bool GroundInk(bool seed,uint ink)=>seed?(ink>>8&255)<72:(ink&255)<100;

    internal static PropShape? Fit(NativeProp kind,int width,bool mirror,ReadOnlySpan<uint> ink)
    {
        bool seed=kind==NativeProp.SeedSpot;
        if(kind is not (NativeProp.Worms or NativeProp.SeedSpot) ||
            width!=(seed?17:16) || ink.Length!=width*Height)return null;
        var art=new Cutout(width/2,Height,width,Height);
        var mask=new byte[ink.Length];
        var stalk=new bool[ink.Length];
        for(int i=0;i<ink.Length;i++)
        {
            int x=i%width,y=i/width;
            uint pixel=ink[y*width+(mirror?width-1-x:x)];
            if(pixel>>24<128)continue;
            art.Paint(x,y,pixel);
            mask[i]=1;
            stalk[i]=!GroundInk(seed,pixel);
        }
        if(art.Top==0)return null;

        // Adjacent pixels of the same stalk meet at a shared corner.
        // The three separate sprigs or worms have their own root rows.
        int stride=width+1;
        var front=new Vector3[stride*(Height+1)];
        var back=new Vector3[front.Length];
        for(int y=0;y<=Height;y++)
        for(int x=0;x<=width;x++)
        {
            int count=0;
            float z=0;
            for(int dy=-1;dy<=0;dy++)
            for(int dx=-1;dx<=0;dx++)
            {
                int sx=x+dx,sy=y+dy;
                if(!Stalk(sx,sy))continue;
                int nativeX=mirror?width-1-sx:sx;
                float root=seed?8.0f:nativeX is >=7 and <=9?7.8f:9.6f;
                z+=MathF.Max(.22f,(root-y)*.83f);
                count++;
            }
            if(count==0)continue;
            z/=count;
            int j=y*stride+x;
            front[j]=ArtCamera.Surface(x,y-Height,z);
            back[j]=ArtCamera.Surface(x,y-Height,MathF.Max(0,z-.63f));
        }

        bool Stalk(int x,int y)=>(uint)x<width && (uint)y<Height && stalk[y*width+x];
        var faces=new List<Facet>();
        for(int y=0;y<Height;y++)
        for(int x=0;x<width;x++)
        {
            int i=y*width+x;
            if(mask[i]==0)continue;
            if(!stalk[i])
            {
                // Dirt and painted contact marks receive light at ground
                // height. They never raise a casting column.
                var p=new Vector3(x,y-Height,0);
                faces.Add(new(p,p+Vector3.UnitX,p+Vector3.UnitX+Vector3.UnitY,Vector3.UnitZ,false));
                faces.Add(new(p,p+Vector3.UnitX+Vector3.UnitY,p+Vector3.UnitY,Vector3.UnitZ,false));
                continue;
            }

            int a=y*stride+x,b=a+1,d=a+stride,c=d+1;
            SpriteProfiles.Quad(faces,front[a],front[b],front[c],front[d]);
            SpriteProfiles.Quad(faces,back[a],back[d],back[c],back[b]);
            void Edge(int p,int q)=>SpriteProfiles.Quad(faces,front[q],front[p],back[p],back[q]);
            if(!Stalk(x,y-1))Edge(a,b);
            if(!Stalk(x+1,y))Edge(b,c);
            if(!Stalk(x,y+1))Edge(c,d);
            if(!Stalk(x-1,y))Edge(d,a);
        }
        var mesh=new Structure(faces.ToArray(),width,Height,Height,true,separateShadowParts:true);
        mesh.UsePaintedContacts();
        return new PropShape(art,new Proxy(new Sprite(Kind.Prop,0,0,width,Height),
            Form.Shrub,Height,mesh.Depth,mesh),ownPaint:true);
    }
}
