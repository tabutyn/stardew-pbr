using System.Numerics;

namespace StardewPBR;

internal static class WaterSurface
{
    internal enum Bed:byte { Unknown, Land, Shallows, Lake }

    internal static Bed Reference(uint ink,bool islandAtlas=false)=>ink>>24<128?Bed.Unknown:
        PaintedWater(ink) || islandAtlas && IslandShallows(ink)?Bed.Lake:UnderWave(ink)?Bed.Shallows:Bed.Land;
    internal static bool Wave(Bed bed,uint ink)=>bed==Bed.Unknown?UnderWave(ink):bed!=Bed.Land;
    internal static bool Still(Bed bed,uint ink)=>bed==Bed.Unknown?PaintedWater(ink):bed==Bed.Lake;

    // Inspect map ink before the screen is tinted for dusk, rain or a fade.
    // A native animated wave can cross ochre soil on a mixed shore tile.
    // Its darker green and grey shallows still belong to the water.
    internal static bool UnderWave(uint ink)
    {
        int r=(byte)ink,g=(byte)(ink>>8),b=(byte)(ink>>16);
        return r-b<80 || r-g<28;
    }

    // Some atlases paint still ponds without a separate wave draw.
    internal static bool PaintedWater(uint ink)
    {
        int r=(byte)ink,g=(byte)(ink>>8),b=(byte)(ink>>16);
        return b>r+12 && b>g;
    }

    // The island's turquoise sea and the adjoining depth-transition
    // frames use green-dominant ink even where there is no wave draw.
    internal static bool IslandShallows(uint ink)=>ink is
        0xffadd300 or 0xff70af0e or 0xffccf74f or 0xff9dde00 or 0xffa8d500;

    // The native Buildings tile contains both rock and wash. Trace the
    // last solid rock row per column before animation or lighting is applied.
    internal static byte[] RockToes(ReadOnlySpan<uint> tile)
    {
        const int size=16;
        var toes=new byte[size];
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++)
            if(Reference(tile[y*size+x])==Bed.Land)toes[x]=(byte)(y+1);
        return toes;
    }

    // A translucent layer of foam is painted after the shore. Its frame
    // can change on each visit. Keep the opaque floor or water below it.
    internal static bool Foam(byte alpha,Kind below,TileInfo tile)=>
        alpha<255 && below is Kind.Ground or Kind.Water &&
        tile is {Water:true,Deck:false,Material:null};

    // Mirror the source point through the water plane before projection
    // (x, y - z). Keep subpixel positions until the final sample.
    internal static bool TryMirror(Vector3 point, float waterZ, out float row)
    {
        row = 0;
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) ||
            !float.IsFinite(point.Z) || !float.IsFinite(waterZ) || point.Z < waterZ)
            return false;
        double projection = point.Y + (double)point.Z - 2d * waterZ;
        if (Math.Abs(projection) > float.MaxValue) return false;
        row = (float)projection;
        return true;
    }

    internal static bool Receives(bool water, bool deck, bool foreground) =>
        water && !deck && !foreground;
}

// The two pieces of a native shoreline. Rock is the dry underpaint;
// water is a premultiplied foreground layer. In the native camera the
// projection of both pieces reconstructs the captured sprite.
internal sealed class ShorePaint
{
    internal readonly record struct Layers(uint Rock,uint Water)
    {
        internal uint Composed=>Over(Water,Rock);
    }

    readonly Dictionary<int,Layers> samples=new();
    readonly Dictionary<int,uint> foamOnPlane=new();
    internal Layers At(int i)=>samples.GetValueOrDefault(i);
    internal IEnumerable<KeyValuePair<int,Layers>> MixedWater=>samples.Where(p=>p.Value.Rock!=0 && p.Value.Water!=0);

    internal uint RockAtEdge(int i,int width,int height)
    {
        int x=i%width,y=i/width;
        for(int d=1;d<=8;d++)
        {
            if(y>=d && At(i-d*width).Rock is uint above && above!=0)return above;
            if(x>=d && At(i-d).Rock is uint left && left!=0)return left;
            if(x+d<width && At(i+d).Rock is uint right && right!=0)return right;
            if(y+d<height && At(i+d*width).Rock is uint below && below!=0)return below;
        }
        return 0;
    }

    internal uint Plane(int i,uint fallback)=>
        foamOnPlane.TryGetValue(i,out uint foam)?Over(foam,fallback):fallback;

    internal static uint Over(uint foreground,uint background)
    {
        int inverse=255-(byte)(foreground>>24);
        static uint Blend(uint front,uint back,int t,int shift)
        {
            int value=(byte)(front>>shift)+((byte)(back>>shift)*t+127)/255;
            return (uint)Math.Min(255,value)<<shift;
        }
        return Blend(foreground,background,inverse,0)|Blend(foreground,background,inverse,8)|
               Blend(foreground,background,inverse,16)|Blend(foreground,background,inverse,24);
    }

    // An opaque atlas may already mix foam and stone. Given nearby dry
    // rock, solve the premultiplied residual. Choose enough opacity to
    // represent every channel, retaining the original color exactly.
    internal static Layers Split(uint original,uint rock,int opacity)
    {
        rock|=0xff000000u;
        int Channel(int shift,int alpha)=>
            (byte)(original>>shift)-((byte)(rock>>shift)*(255-alpha)+127)/255;
        bool Fits(int a)=>(uint)Channel(0,a)<=a && (uint)Channel(8,a)<=a && (uint)Channel(16,a)<=a;
        int lo=Math.Clamp(opacity,0,255),hi=255;
        // When opacity increases a residual grows by at most one, so
        // once the channels fit, every greater opacity also fits.
        while(lo<hi)
        {
            int mid=(lo+hi)/2;
            if(Fits(mid))hi=mid;
            else lo=mid+1;
        }
        return new(rock,(uint)(Channel(0,lo)|Channel(8,lo)<<8|Channel(16,lo)<<16|lo<<24));
    }

    internal static ShorePaint Build(Frame frame,Terrain land)
    {
        var paint=new ShorePaint();
        int w=frame.Width,h=frame.Height;
        var reference=frame.ShoreReference!;
        var under=frame.Underlay;
        if(under==null)return paint;
        bool Wall(int i)=>land.Bank(i) || land.IsFace(i);
        bool Lake(int i)=>land.Visible(i) && frame.Sprites[frame.Owner[i]].Kind==Kind.Water;
        bool TerrainArt(int i)=>frame.Sprites[frame.Owner[i]].Kind is Kind.Water or Kind.Ground or Kind.Ridge or Kind.Paving;
        uint Ink(int i)=>OrbitArt.Rgb(frame,i);
        bool NearLake(int x,int y)
        {
            // All orientations can carry native wash, including the
            // south bank with the closest water above the painted lip.
            for(int d=1;d<=8;d++)
            {
                if(y+d<h && Lake((y+d)*w+x) || y>=d && Lake((y-d)*w+x) ||
                    x+d<w && Lake(y*w+x+d) || x>=d && Lake(y*w+x-d))return true;
                if(d<=4 && (x>=d && (y>=d && Lake((y-d)*w+x-d) || y+d<h && Lake((y+d)*w+x-d)) ||
                    x+d<w && (y>=d && Lake((y-d)*w+x+d) || y+d<h && Lake((y+d)*w+x+d))))return true;
            }
            return false;
        }

        for(int x=0;x<w;x++)
        {
            int waterRow=h+16;
            for(int y=h-1;y>=0;y--)
            {
                int i=y*w+x;
                if(Lake(i))
                {
                    waterRow=y;
                    if(land.ShoreDistance(i)<=24)
                        paint.samples[i]=new(0,Ink(i));
                    continue;
                }
                if(!Wall(i) || !TerrainArt(i) || waterRow-y>8 && !NearLake(x,y))continue;
                uint native=Ink(i),back=under[i];
                int red=(byte)native,green=(byte)(native>>8),blue=(byte)(native>>16);
                bool blueWater=WaterSurface.PaintedWater(native) &&
                    (reference[i] is WaterSurface.Bed.Shallows or WaterSurface.Bed.Lake ||
                     reference[i]==WaterSurface.Bed.Land && back>>24!=0 &&
                     !WaterSurface.PaintedWater(back) && blue>(byte)(back>>16)+20);
                // A neutral crest over warm backing is the wave pass on
                // the stone. An isolated gray rock in a gray bank stays rock.
                bool foam=(byte)back-(byte)(back>>16)>=30 &&
                    Math.Abs(red-green)<=24 && Math.Abs(blue-green)<=24 &&
                    Math.Abs(red-(byte)back)+Math.Abs(green-(byte)(back>>8))+
                    Math.Abs(blue-(byte)(back>>16))>=34;
                if(!blueWater && !foam)
                {
                    paint.samples[i]=new(native,0);
                    continue;
                }

                uint rock=reference[i]==WaterSurface.Bed.Land && (byte)(back>>24)!=0 &&
                    !WaterSurface.PaintedWater(back)?back:DryBacking(x,y);
                var split=Split(native,rock,foam?96:144);
                paint.samples[i]=split;

                // Unfold the coat at the toe onto the water plane. The
                // sprite retains its original coverage at the game angle.
                int target=waterRow+(waterRow-y-1);
                if(waterRow-y<=5 && target<h && Lake(target*w+x))
                    paint.foamOnPlane[target*w+x]=split.Water;
            }
        }
        return paint;

        uint DryBacking(int x,int y)
        {
            for(int d=1;d<=12;d++)
            {
                if(y>=d && Dry((y-d)*w+x,out uint ink))return ink;
                if(x>=d && Dry(y*w+x-d,out ink))return ink;
                if(x+d<w && Dry(y*w+x+d,out ink))return ink;
            }
            return 0xff514845u;
        }
        bool Dry(int i,out uint ink)
        {
            ink=under[i];
            return Wall(i) && TerrainArt(i) && reference[i]==WaterSurface.Bed.Land &&
                (byte)(ink>>24)!=0 && !WaterSurface.PaintedWater(ink);
        }
    }
}
