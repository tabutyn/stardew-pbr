using System.Numerics;

namespace StardewPBR;

internal enum SiteLayer { Room, Floor, Ceiling, South, North, East, West, Actors, Under }
internal enum SiteValue { Outgoing, Direct, Incoming, Albedo }
internal sealed record SiteReading(Vector4 Material,Vector3 Sun,Vector3 Panel,float Visibility,
    Vector3 Other,Vector3 Incident,Vector3 Reflected,Vector3 Radiance,float Contributors);
internal sealed record SiteInfo(int Generation,int Count,int[] Ids,Vector3[] Positions,byte[] Types,SiteLayer Layer,SiteValue Value,int Peel)
{
    internal SiteReading? Reading {get;init;}
    internal string Describe(int pixel)
    {
        if(Ids[pixel]<0)return "No surface";
        var p=Positions[pixel];
        string kind=Types[pixel] switch {
            1=>"Actor",2=>"Farmer",3=>"Lamp",4=>"Floor",6=>"Ceiling",8=>"Flame",9=>"Screen",10=>"Sign",_=>"Surface"};
        return $"{kind}    Map {p.X:0.#}, {p.Y:0.#}, {p.Z:0.#}    Slot {Ids[pixel]/2}   Side {1+Ids[pixel]%2}";
    }
}

internal sealed unsafe partial class ShadowDevice
{
    internal SiteLayer SiteLayer {get;private set;}
    internal SiteValue SiteValue {get;private set;}
    internal int SiteDepth {get;private set;}
    (int X,int Y) pinnedPixel=(-1,-1);
    internal void PinSurface(int x=-1,int y=-1)
    {
        pinnedPixel=(x,y);
        Picture=null;imageDue=0;
        RepaintLighting();
    }
    internal void SelectSheet(SiteLayer layer,SiteValue value,int depth)
    {
        if(SiteLayer!=layer || SiteDepth!=depth)pinnedPixel=(-1,-1);
        SiteLayer=layer;SiteValue=value;SiteDepth=Math.Max(0,depth);
        Picture=null;
        RepaintLighting();
    }
    // Project actual resident samples, with an optional depth peel to inspect
    // overlapping objects. Only read a sheet when a new result is available.
    // Sender attachments group fronts and backs. Match VolumeShader.senderUV.
    static int SenderIndex(int i)=>i/(2*ProbeSolids.Row)*(2*ProbeSolids.Row)+
        i/2%ProbeSolids.Row+i%2*ProbeSolids.Row;
    SiteReading ReadSite(int id,Vector4 material)
    {
        int x=id%poseLight.W,y=id/poseLight.W;
        Vector4 Read(Image img)=>ReadLight(img,1,1,y,
            img==baseSites || img==gelSites || img==sunFilter?SenderIndex(x):x)[0];
        static Vector3 RGB(Vector4 c)=>new(c.X,c.Y,c.Z);
        Vector4 direct=Read(directSites),local=Read(baseSites);
        Vector3 transmission=spectral?RGB(Read(sunFilter)):new(local.W);
        Vector3 sun=SurfaceRadiometry.Bounce(material,lastInputs.Sky.Beam*transmission);
        var returned=Read(incomingSites);
        Vector3 incoming=RGB(returned);
        if(returnFramesLeft>0)incoming=Vector3.Lerp(incoming,RGB(Read(nextIncoming)),PreviousReturn);
        if(hasGel)incoming+=RGB(Read(gelSites))*GelWeight;
        return new(material,sun,Vector3.Max(default,RGB(direct)-RGB(local)),direct.W,
            Vector3.Max(default,RGB(local)-sun),incoming,SurfaceRadiometry.Bounce(material,incoming),RGB(Read(poseLight)),returned.W);
    }
    float GelWeight=>Math.Clamp(lastInputs.Indirect*.01f,0,1);
    void InspectSites()
    {
        if(Watching!=LightImage.Sites || contacts is not {} map || Lattice is not {} grid ||
            Picture?.Sites?.Generation==SurfaceGeneration || current==null || poseLight.Id==0)return;
        var data=map.PaintData;
        var rect=map.Region;
        bool alongX=SiteLayer is SiteLayer.West or SiteLayer.East;
        bool wall=alongX || SiteLayer is SiteLayer.North or SiteLayer.South;
        bool art=SiteLayer is SiteLayer.Room or SiteLayer.Actors;
        Vector3 view=SiteLayer switch {
            SiteLayer.West=>-Vector3.UnitX,SiteLayer.East=>Vector3.UnitX,
            SiteLayer.North=>-Vector3.UnitY,SiteLayer.South=>Vector3.UnitY,
            SiteLayer.Ceiling or SiteLayer.Under=>-Vector3.UnitZ,
            _ when art=>new(0,1,grid.Scale),_=>Vector3.UnitZ};
        int w=alongX?rect.Height:rect.Width,h=wall?map.Z:rect.Height;
        int len=w*h;
        var ids=new int[len];var xyz=new Vector3[len];var types=new byte[len];
        var z=new float[len];var previous=new float[len];Array.Fill(previous,float.PositiveInfinity);
        for(int peel=0;peel<=SiteDepth;peel++)
        {
            Array.Fill(ids,-1);Array.Fill(z,float.NegativeInfinity);
            for(int a=0;a<map.Count;a++)
            {
                var p=data[4*a];var face=data[4*a+2];
                int type=(int)p.W;
                if(type==0 || SiteLayer==SiteLayer.Room && type is 7 or 3 || (type==6)!=(SiteLayer==SiteLayer.Ceiling) ||
                    SiteLayer==SiteLayer.Actors && type>2 ||
                    SiteLayer==SiteLayer.Floor && (type<4 || MathF.Abs(face.Z)<.55f) ||
                    wall && MathF.Abs(alongX?face.X:face.Y)<.45f)continue;
                int x=(int)MathF.Floor(alongX?p.Y-rect.Top:p.X-rect.Left);
                int y=wall?map.Z-1-(int)MathF.Floor(p.Z-grid.Low.Z):(int)MathF.Floor(p.Y-rect.Top-(art?p.Z:0));
                if((uint)x>=w || (uint)y>=h)continue;
                int i=x+y*w;
                Vector3 pt=new(p.X,p.Y,p.Z);
                float d=SiteLayer==SiteLayer.Floor?-MathF.Abs(p.Z):Vector3.Dot(pt,view);
                if(d<=z[i] || d>=previous[i]-.001f)continue;
                float dot=face.X*view.X+face.Y*view.Y+face.Z*view.Z;
                ids[i]=2*a+(dot<0?1:0);
                z[i]=d;xyz[i]=pt+new Vector3(grid.MapOrigin,0);types[i]=(byte)type;
            }
            (previous,z)=(z,previous);
        }
        var img=SiteValue switch {SiteValue.Direct=>directSites,SiteValue.Incoming=>incomingSites,_=>poseLight};
        var values=SiteValue==SiteValue.Albedo?null:ReadLight(img,img.W,img.H);
        if(returnFramesLeft>0 && SiteValue==SiteValue.Incoming)
        {
            var prior=ReadLight(nextIncoming,img.W,img.H);
            for(int i=0;i<prior.Length;i++)values![i]=Vector4.Lerp(values[i],prior[i],PreviousReturn);
        }
        if(hasGel && SiteValue==SiteValue.Incoming)
        {
            var local=ReadLight(gelSites,img.W,img.H);
            for(int i=0;i<local.Length;i++)values![i]+=(local[SenderIndex(i)] with {W=0})*GelWeight;
        }
        var pixels=new Vector4[len];
        for(int i=0;i<len;i++)
        {
            int id=ids[i];
            if(id<0)continue;
            pixels[i]=values==null?data[4*(id/2)+1]:values[id];
        }
        int selected=(uint)pinnedPixel.X<w && (uint)pinnedPixel.Y<h?ids[pinnedPixel.X+w*pinnedPixel.Y]:-1;
        Picture=new(Watching,w,h,pixels,w/2,h/2)
            {Sites=new(SurfaceGeneration,map.ActiveCount,ids,xyz,types,SiteLayer,SiteValue,SiteDepth)
                {Reading=selected<0?null:ReadSite(selected,data[4*(selected/2)+1])}};
    }
}
