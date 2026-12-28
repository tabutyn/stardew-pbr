namespace StardewPBR;

// Height belongs to the painted region, never the brightness of an
// individual blade. Read the same Back tiles through the spring palette
// in every season so tint, snow, moving shade and props cannot move feet.
internal static class GroundTiers
{
    internal const int Units=16;

    // Only continuous ground art may replace the base. Ignore trees,
    // grass sprites, crops, posts and other objects sharing this palette.
    internal static bool GrassOverlay(int tile)=>tile is 175 or 326 or 329 or 350 or 351 or
        352 or 355 or 376 or 380 or 391 or 394 or 405 or >=412 and <=416 or 419;

    // The tile window has one extra tile on each side. A bevel at a
    // capture boundary sees the same soil and turf as the full map.
    internal static byte[]? Fit(int w,int h,int[] frames,Func<int,int,int,uint> ink,
        List<(int Cell,int Tile)>? overlays=null)
    {
        int columns=(w+15)/16+2,rows=(h+15)/16+2;
        var palette=new Dictionary<uint,byte>();
        void Sample(int frame,byte level)
        {
            for(int y=0;y<16;y++)
            for(int x=0;x<16;x++)
            {
                uint color=ink(frame,x,y);
                if(color>>24>=200)palette[color]=level;
            }
        }
        Sample(329,2);
        Sample(380,2);
        Sample(351,2);
        Sample(175,1);
        Sample(226,0);
        Sample(587,0);
        var masks=new Dictionary<int,byte[]>();
        int stride=columns*16;
        byte[] paint=new byte[rows*16*stride];
        bool turf=false;
        void Stamp(int j,int id,bool overlay)
        {
            if(id<0)return;
            if(!masks.TryGetValue(id,out var mask))
            {
                mask=masks[id]=new byte[256];
                for(int v=0;v<16;v++)
                for(int u=0;u<16;u++)
                    mask[v*16+u]=palette.GetValueOrDefault(ink(id,u,v));
                turf|=mask.Any(p=>p>0);
            }
            int start=(j/columns*stride+j%columns)*16;
            for(int v=0;v<16;v++)
            {
                int row=start+v*stride;
                if(!overlay)Array.Copy(mask,v*16,paint,row,16);
                else for(int u=0;u<16;u++)
                    if(mask[v*16+u]!=0)paint[row+u]=mask[v*16+u];
            }
        }
        for(int j=0;j<frames.Length;j++)Stamp(j,frames[j],false);
        if(overlays!=null)
            foreach(var (cell,tile) in overlays)Stamp(cell,tile,true);
        if(!turf)return null;

        // Six texels across each vertex, separable and symmetric.
        // Trim sparse flecks and small flower holes back to level turf.
        int width=w+1;
        byte[] across=new byte[width*(h+6)],vertices=new byte[width*(h+1)];
        static int Filter(byte[] a,int i,int step)=>
            a[i-3*step]+3*a[i-2*step]+4*a[i-step]+4*a[i]+3*a[i+step]+a[i+2*step];
        for(int y=0;y<h+6;y++)
        for(int x=0;x<=w;x++)
            across[y*width+x]=(byte)Filter(paint,(13+y)*stride+16+x,1);
        for(int i=0;i<vertices.Length;i++)
        {
            int value=Filter(across,i+3*width,width);
            int band=value/256;
            int fraction=Math.Clamp((value%256-32+6)/12,0,Units);
            vertices[i]=(byte)(band*Units+fraction);
        }
        return vertices;
    }
}

internal sealed partial class Terrain
{
    bool hasTurf;
    void FitGroundTiers(Frame f)
    {
        if(f.Indoors || f.TurfHeights is not { } field)return;
        hasTurf=true;
        int stride=w+1;
        // Keep rock, stairs, water and authored slopes fixed. Roll the
        // turf down to their shared boundary on the flat side only.
        byte[] levels=(byte[])field.Clone();
        for(int i=0;i<w*h;i++)
        {
            int x=i%w,y=i/w;
            int j=i+y;
            if((levels[j]|levels[j+1]|levels[j+stride]|levels[j+stride+1])==0)continue;
            var tile=Tile(x,y);
            if(face[i]==0 && !tile.Water && !tile.Deck && !tile.Molten && !tile.OrbitBackdrop && !ExistingShelf(i) &&
                tile.Material==null && tile.SurfaceZ==null && !tile.MineCeiling &&
                tile.NativeGrade==null && CoastAt(x,y)==null &&
                (x==0 || elevation[i-1]==elevation[i]) && (x==w-1 || elevation[i+1]==elevation[i]) &&
                (y==0 || elevation[i-w]==elevation[i]) && (y==h-1 || elevation[i+w]==elevation[i]))continue;
            levels[j]=levels[j+1]=levels[j+stride]=levels[j+stride+1]=0;
        }
        // Bound the descent below one pixel per row. This keeps world Y
        // increasing even at a dark grass patch right against a cliff.
        const int step=GroundTiers.Units/2;
        for(int pass=0;pass<2;pass++)
        {
            int d=pass==0?1:-1;
            for(int k=0;k<levels.Length;k++)
            {
                int i=pass==0?k:levels.Length-1-k;
                int z=levels[i];
                if(z<=step)continue;
                if(k%stride!=0)z=Math.Min(z,levels[i-d]+step);
                if(k>=stride)z=Math.Min(z,levels[i-d*stride]+step);
                levels[i]=(byte)z;
            }
        }
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x,j=i+y;
            if((levels[j]|levels[j+1]|levels[j+stride]|levels[j+stride+1])==0)continue;
            if(levels[j]==levels[j+1] && levels[j]==levels[j+stride] &&
                levels[j]==levels[j+stride+1] && levels[j]%GroundTiers.Units==0)
            {
                elevation[i]+=(short)(levels[j]/GroundTiers.Units);
                continue;
            }
            float Z(int v)=>elevation[i]+levels[v]/(float)GroundTiers.Units;
            SetHilltopCell(x,y,new(Z(j),Z(j+1),Z(j+stride+1),Z(j+stride)),false);
        }
    }
}
