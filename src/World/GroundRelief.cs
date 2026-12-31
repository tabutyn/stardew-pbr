using System.Buffers;
using System.Numerics;

namespace StardewPBR;

// The Back tile supplies the material, the visible terrain paint supplies
// the height detail. This includes transitions painted over a base tile.
internal static class GroundRelief
{
    internal enum Finish : byte { None, Turf, Soil, Sand, Snow, Stone, Boards, Other, Packed }

    internal static Finish Classify(string sheet,int tile,string? type)
    {
        var asset=Terrain.MapAsset(sheet);
        bool outdoor=asset.EndsWith("_outdoorsTileSheet",StringComparison.OrdinalIgnoreCase);
        if(outdoor && tile is 206 or 463 or 589)return Finish.Packed;
        if(type is "Wood" or "Board")return Finish.Boards;
        if(type is "Stone" or "Cobblestone" ||
            asset.EndsWith("_town",StringComparison.OrdinalIgnoreCase) && GroundTiers.StoneTile(tile,true))return Finish.Stone;
        if(outdoor && asset.StartsWith("winter_",StringComparison.OrdinalIgnoreCase))return Finish.Snow;
        if(type=="Grass" || outdoor && tile==175)return Finish.Turf;
        if(type=="Sand" || asset.EndsWith("_beach",StringComparison.OrdinalIgnoreCase) ||
            asset.Equals("DesertTiles",StringComparison.OrdinalIgnoreCase) ||
            asset.Equals("island_tilesheet_1",StringComparison.OrdinalIgnoreCase) && tile==39)return Finish.Sand;
        if(type is "Dirt" or "HoeDirt" || outdoor && tile is 226 or 680)return Finish.Soil;
        return Finish.Other;
    }

    internal static bool Floor(Scene s,int i)=>s.Ground[i] && s.SurfaceNormal[i].Z>.45f &&
        s.Frame.Sprites[s.Frame.Owner[i]].Kind is Kind.Ground or Kind.Paving or Kind.Wood &&
        s.Terrain?.OpenWater(i)!=true;

    // World coordinates keep fine relief attached to the paint across
    // capture windows. Do not stamp a repeating 16x16 pattern on bare sand.
    static float Grain(int x,int y)
    {
        uint h=unchecked((uint)x*0x9e3779b1u+(uint)y*0x85ebca77u);
        h=unchecked((h^(h>>16))*0x7feb352du);
        return (h>>16)*(1f/32768)-1;
    }

    static Finish Material(Kind kind,Finish hint,int r,int g,int b)
    {
        if(kind==Kind.Wood)return Finish.Boards;
        if(kind==Kind.Paving)return Finish.Stone;
        if(g>r+12 && g>b+24)return Finish.Turf;
        if(hint!=Finish.None && hint!=Finish.Other)return hint;
        if(r>185 && g>145 && r>b+42 && g>b+32)return Finish.Soil;
        return Finish.Other;
    }

    static float Drift(int x,int y)
    {
        int u=x>>3,v=y>>2;
        float a=(x&7)*.125f,b=(y&3)*.25f;
        a*=a*(3-2*a);
        b*=b*(3-2*b);
        return (1-b)*((1-a)*Grain(u,v)+a*Grain(u+1,v))+
            b*((1-a)*Grain(u,v+1)+a*Grain(u+1,v+1));
    }

    // Heights in fractions of a physical source pixel. Turf has short,
    // upright marks. Sand has fine grains over broader shallow ripples.
    // Hard surfaces take their bevels entirely from the painted joints.
    static float Height(Finish finish,float tone,int x,int y)=>finish switch
    {
        Finish.Turf=>1.22f*tone+.035f*(Grain(x,y)+Grain(x,y-1)),
        Finish.Sand=>1.5f*tone+.074f*Grain(x,y)+.105f*Drift(x,y),
        Finish.Snow=>1.10f*tone+.018f*Grain(x,y),
        Finish.Soil=>1.7f*tone+.053f*Grain(x,y),
        Finish.Packed=>3.1f*tone+.055f*Grain(x,y),
        Finish.Stone=>2.15f*tone,
        Finish.Boards=>1.35f*tone,
        _=>1.15f*tone
    };

    // White drift over a blue, compacted base. Hue as well as
    // brightness matters, since both snow colours have full blue.
    internal static float SnowDepth(int r,int g,int b)=>
        Math.Clamp((r*2+g-b-208)/520f,0,.55f);

    // Reuse the capture's luma scratch after all cutouts are complete.
    // Only the final lighting normals persist on the scene.
    internal static void Apply(Scene s,float[] heights)
    {
        int w=s.W,h=s.H;
        var f=s.Frame;
        var camera=f.Reconstruction;
        var mask=ArrayPool<Finish>.Shared.Rent(w*h);
        try
        {
            void Sample(int first,int end)
            {
                for(int y=first;y<end;y++)
                {
                    var hint=Finish.None;
                    for(int x=0;x<w;x++)
                    {
                        if(x%16==0)hint=s.Terrain?.Tile(x,y).GroundFinish??Finish.None;
                        int i=y*w+x;
                        // The owning sprite already supplied the normal.
                        // Composite derivatives would emboss the next layer.
                        if(!Floor(s,i) || s.Terrain?.LayerAt(x,y,out _)==true){mask[i]=Finish.None;continue;}
                        uint ink=f.Underlay?[i]??0;
                        int r,g,b;
                        if(ink!=0){r=(byte)ink;g=(byte)(ink>>8);b=(byte)(ink>>16);}
                        else {r=f.Rgb[3*i];g=f.Rgb[3*i+1];b=f.Rgb[3*i+2];}
                        var finish=mask[i]=Material(f.Sprites[f.Owner[i]].Kind,hint,r,g,b);
                        float tone=(.32f*r+.53f*g+.15f*b)/255;
                        if(finish==Finish.Snow)
                            tone=SnowDepth(r,g,b);
                        heights[i]=Height(finish,tone,x+f.Area.X,y+f.Area.Y);
                    }
                }
            }

            void Shade(int first,int end)
            {
                for(int y=first;y<end;y++)
                for(int x=0;x<w;x++)
                {
                    int i=y*w+x;
                    var finish=mask[i];
                    if(finish==Finish.None)continue;
                    float center=heights[i];
                    float H(int j)=>mask[j]==finish && MathF.Abs(s.Height[j]-s.Height[i])<=1?heights[j]:center;
                    float left=x>0?H(i-1):center,right=x+1<w?H(i+1):center;
                    float up=y>0?H(i-w):center,down=y+1<h?H(i+w):center;
                    // A small forward bias preserves single-pixel checker
                    // strokes that cancel under a pure central difference.
                    float dx=.83f*(left-center)+1.17f*(center-right);
                    float dy=.83f*(up-center)+1.17f*(center-down);
                    float length=dx*dx+dy*dy;
                    if(length>.3025f)
                    {
                        float scale=.55f/MathF.Sqrt(length);
                        dx*=scale;dy*=scale;
                    }
                    var face=s.SurfaceNormal[i];
                    // Average only the broad slope of contiguous dry
                    // surfaces, never their painted detail or a cliff.
                    if(s.Terrain is { } land && !land.IsRamp(i) && face.Z>.65f)
                    {
                        var axis=face*4;
                        void Add(int j)
                        {
                            if(mask[j]==Finish.None || Math.Abs(s.Height[j]-s.Height[i])>1 ||
                                s.SurfaceNormal[j].Z<=.65f || land.IsRamp(j))return;
                            axis+=s.SurfaceNormal[j];
                        }
                        if(x>0)Add(i-1);
                        if(x+1<w)Add(i+1);
                        if(y>0)Add(i-w);
                        if(y+1<h)Add(i+w);
                        if(axis.X!=0 || axis.Y!=0)face=Vector3.Normalize(axis);
                    }
                    if(face==Vector3.UnitZ)
                        s.Normal[i]=Vector3.Normalize(new(dx,dy,camera.ZScale));
                    else
                    {
                        var n=camera.Normal(face);
                        var slope=new Vector3(dx,dy,-dy/camera.ZScale);
                        slope-=n*Vector3.Dot(n,slope);
                        s.Normal[i]=Vector3.Normalize(camera.Physical(n+slope*.45f));
                    }
                }
            }
            if(w*h>=131072 && Environment.ProcessorCount>=4)
            {
                int lanes=Math.Min(4,Environment.ProcessorCount-2);
                Parallel.For(0,lanes,j=>Sample(j*h/lanes,(j+1)*h/lanes));
                Parallel.For(0,lanes,j=>Shade(j*h/lanes,(j+1)*h/lanes));
            }
            else {Sample(0,h);Shade(0,h);}
        }
        finally {ArrayPool<Finish>.Shared.Return(mask);}
    }
}
