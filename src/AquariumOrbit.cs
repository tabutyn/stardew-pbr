using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal sealed partial class Survey
{
    readonly record struct GlazePanel(Vector3 A,Vector3 B,Vector3 C,int Owner,Func<Vector3,Vector3,uint> Glaze,
        Vector3 Origin,Vector3 Normal,int Left,int Right,int Top,int Bottom);
    readonly record struct GlazeHit(int X,float Depth,int Panel);

    // Blend only after the opaque frame and its lighting have settled.
    // Two tanks can overlap when the camera turns. Sort actual fragment
    // depths so the near pane never receives the colour of a hidden one.
    void DrawGlazing()
    {
        var world=scene.Frame.World;
        if(!paint || artAngle || world.Aquariums.Count==0 && world.FixtureGlazing.Count==0)return;
        var panels=new List<GlazePanel>();
        int top=rh,bottom=0;
        foreach(var (id,tank) in world.Aquariums)AddPanels(id,tank.Glaze);
        foreach(int id in world.FixtureGlazing)
            if(world.Paint.TryGetValue(id,out var art))
            {
                var sprite=scene.Proxies[id].Art;
                AddPanels(id,(local,normal)=>sprite.Design switch
                {
                    Design.MapTradeTank=>FishShopFittings.Glaze(art,sprite,local,normal),
                    Design.MapCenterTank=>CenterRoomArt.Glaze(art,sprite,local,normal),
                    _=>GlassRoomArt.Glaze(art,sprite,local)
                });
            }

        void AddPanels(int id,Func<Vector3,Vector3,uint> glaze)
        {
            var proxy=scene.Proxies[id];
            if(proxy.Mesh is not { NativeContacts:true } mesh)return;
            float support=scene.Support(proxy)+proxy.Lift;
            var origin=new Vector3(proxy.Art.X,proxy.Front+support,support);
            foreach(var face in mesh.WorldFaces)
            {
                if(face.CastsShadow)continue;
                var a=Project(face.A+origin);var b=Project(face.B+origin);var c=Project(face.C+origin);
                var lo=Vector3.Min(a,Vector3.Min(b,c));var hi=Vector3.Max(a,Vector3.Max(b,c));
                int l=Math.Clamp((int)Floor(lo.X),0,rw),r=Math.Clamp((int)Ceiling(hi.X),0,rw);
                int t=Math.Clamp((int)Floor(lo.Y),0,rh),v=Math.Clamp((int)Ceiling(hi.Y),0,rh);
                if(l>=r || t>=v)continue;
                var ab=b-a;var ac=c-a;
                if(Abs(ab.X*ac.Y-ac.X*ab.Y)<.0001f)continue;
                panels.Add(new(a,ab,ac,id,glaze,origin,face.Normal,l,r,t,v));
                top=Math.Min(top,t);bottom=Math.Max(bottom,v);
            }
        }

        var hits=new List<GlazeHit>();
        for(int y=top;y<bottom;y++)
        {
            hits.Clear();
            for(int panelIndex=0;panelIndex<panels.Count;panelIndex++)
            {
                var p=panels[panelIndex];
                if(y<p.Top || y>=p.Bottom)continue;
                float row=y+.5f-p.A.Y;
                float inverse=1/(p.B.X*p.C.Y-p.C.X*p.B.Y);
                for(int x=p.Left;x<p.Right;x++)
                {
                    float dx=x+.5f-p.A.X;
                    float a=(dx*p.C.Y-p.C.X*row)*inverse,b=(p.B.X*row-dx*p.B.Y)*inverse;
                    if(a<-.00001f || b<-.00001f || a+b>1.00001f)continue;
                    float z=p.A.Z+a*p.B.Z+b*p.C.Z;
                    if(z>depth[y*rw+x]+.0001f)hits.Add(new(x,z,panelIndex));
                }
            }
            hits.Sort((a,b)=>a.X==b.X?a.Depth.CompareTo(b.Depth):a.X.CompareTo(b.X));
            foreach(var hit in hits)
            {
                int i=y*rw+hit.X;
                if(hit.Depth<=depth[i]+.0001f)continue;
                var panel=panels[hit.Panel];
                Vector3 local=Unproject(hit.X,y,hit.Depth)-panel.Origin;
                uint film=panel.Glaze(local,panel.Normal);
                if(film==0)continue;
                pixels[i]=materialChannel
                    ?Pack(ReviewLayers.MaterialColor(new Material(0,.17f),channel))
                    :WorldGeometry.IconInk(pixels[i],film,uint.MaxValue);
                depth[i]=hit.Depth;
                if(fragmentNormal==null)continue;
                fragmentNormal[i]=panel.Normal;fragmentOwner![i]=panel.Owner;fragmentMetal![i]=false;
            }
        }
    }
}
