using System.Numerics;

namespace StardewPBR;

// Identify fixed world sprites by the exact source rectangle and location.
// UI cursors, passing actors and event overlays never share these owners.
internal static class TransportArt
{
    internal static Design Match(string location,string asset,int u,int v,int w,int h) =>
        (location,asset,u,v,w,h) switch
        {
            ("BusStop" or "Desert","loosesprites/cursors",288,1247,128,64)=>Design.Bus,
            ("IslandSouth","loosesprites/willysboat",192 or 288,0,96,208)=>Design.IslandBoat,
            ("IslandSouth","loosesprites/willysboat",192,208,32,16)=>Design.EastGangway,
            ("BoatTunnel","loosesprites/willysboat",4,259,156,122)=>Design.TunnelBoat,
            ("BoatTunnel","loosesprites/willysboat",160,192,16,32)=>Design.SouthGangway,
            ("BoatTunnel","loosesprites/willysboat",128,176,17,33)=>Design.TicketMachine,
            ("IslandSouth" or "IslandWest" or "IslandNorth" or "IslandEast","loosesprites/parrotplatform",
                0 or 48,0,48,68)=>Design.ParrotStation,
            _=>Design.None
        };

    internal static bool IsModel(Design design) => design is Design.Bus or Design.IslandBoat or Design.TunnelBoat or
        Design.EastGangway or Design.SouthGangway or Design.ParrotStation or Design.TicketMachine or
        Design.TrainEngine or Design.TrainPassenger or Design.TrainFreight or Design.IslandSuspension;

    internal static (int Width,int Height) Size(Design design) => design switch
    {
        Design.Bus or Design.TrainEngine or Design.TrainPassenger or Design.TrainFreight=>(128,64),
        Design.IslandBoat=>(96,208), Design.TunnelBoat=>(156,122),
        Design.EastGangway=>(32,16), Design.SouthGangway=>(16,32), Design.TicketMachine=>(17,33),
        Design.ParrotStation=>(48,68), Design.IslandSuspension=>(96,48), _=>default
    };

    internal static int Lift(Design design) =>
        design==Design.EastGangway?11:design==Design.SouthGangway?8:0;

    // Both the bus shadow and the boat wake are painted into their atlases.
    // Transparent cabin windows on the separate boat layer cover real walls.
    internal static bool SolidInk(Design model,int y,byte r,byte g,byte b,byte a) =>
        a>=128 && !((model==Design.Bus && y>=57 && r==40 && g==28 && b==22) ||
            (model==Design.IslandBoat && y>=153 && a<255) ||
            (model==Design.TunnelBoat && a<255));

    // XNA texture pixels are premultiplied. Preserve the lower cabin paint
    // before the semitransparent replica of its window is drawn over it.
    internal static uint Over(uint ink,uint beneath,int alpha)
    {
        if(alpha==255 || beneath==0)return ink;
        uint Channel(int shift)=>Math.Min(255u,(ink>>shift&255)+((beneath>>shift&255)*(uint)(255-alpha)+127)/255);
        return 0xff000000u | Channel(0) | Channel(8)<<8 | Channel(16)<<16;
    }
}

internal sealed partial class Builder
{
    internal static Structure Transport(Design design,int width,int height)
    {
        var builder=new Builder();
        int depth=builder.TransportBody(design);
        var result=new List<Facet>(builder.faces.Count);
        foreach(var (a,b,c,outside) in builder.faces)
        {
            var cross=Vector3.Cross(b-a,c-a);
            if(cross.LengthSquared()<1e-8f)continue;
            var normal=Vector3.Normalize(cross);
            result.Add(new(a,b,c,Vector3.Dot(normal,outside)<0?-normal:normal));
        }
        return new(result.ToArray(),width,height,depth,true);
    }

    int TransportBody(Design design)
    {
        switch(design)
        {
            case Design.TrainEngine or Design.TrainPassenger or Design.TrainFreight:
                return RailBody(design);
            case Design.IslandSuspension:
                return SuspensionBridge();
            case Design.Bus:
                Roof(4,19,6,(0,37),(4,44),(124,45),(128,43));
                Roof(4,18,43,(0,39),(4,44),(8,46),(125,46),(128,43));
                Box(88,104,7,13,46,49);
                foreach(int x in new[]{40,104})
                {
                    Wheel(x,0,4);
                    Wheel(x,17,22);
                }
                return 22;
            case Design.IslandBoat:
                Hull(false,(15,43,53),(19,32,64),(26,22,74),(36,13,83),(49,9,87),
                    (115,8,88),(129,10,86),(137,16,80),(140,25,71));
                Gable(42,65,14,1,40,66,2,(19,54),(40,64),(45,66),(51,66),(56,64),(77,54));
                Box(44,52,66,70,64,71);
                Turn(48,119,3,3,12,(12,1),(75,.75f),(82,.75f),(86,1),(87,.62f));
                return 143;
            case Design.TunnelBoat:
                Hull(true,(3,16,44),(18,7,49),(88,4,52),(113,4,48),
                    (131,7,43),(146,15,39),(154,24,33));
                Gable(8,39,14,1,7,42,2,(63,51),(69,55),(119,55),(126,50));
                Box(89,99,32,40,54,64);
                Turn(8,41,3,3,12,(13,1),(62,1),(68,.66f),(71,.66f));
                return 54;
            case Design.EastGangway:
                Box(0,32,0,13,.5f,3);
                return 13;
            case Design.SouthGangway:
                Box(0,16,1,25,4,7);
                return 26;
            case Design.TicketMachine:
                Gable(1,8,0,1,0,9,1,(1,22),(4,24),(13,24),(16,21));
                return 9;
            default:
                Box(4,44,3,24,2,31);
                Box(13,35,1,12,0,4);
                Turn(24,15,23.5f,15,16,(30,.84f),(33,1),(39,.84f),(44,.52f),(47,.24f));
                foreach(int x in new[]{14,33})
                {
                    Box(x-1.5f,x+1.5f,16,19,39,47);
                    Box(x-6,x+7,15,20,46,48);
                }
                foreach(int x in new[]{8,40})
                    Turn(x,7,7,6,12,(.5f,.85f),(3,1),(12,1),(15,.88f));
                return 34;
        }
    }

    // The axle runs across the bus. Model the inner and outer tires
    // separately so the chassis leaves a clear route for low light.
    void Wheel(int x,int front,int rear,float radius=6.7f)
    {
        const int sides=16;
        Vector3 Point(int i,int depth)
        {
            float angle=i*(MathF.Tau/sides);
            return new(x+radius*MathF.Cos(angle),-depth,MathF.Max(0,radius-.45f+radius*MathF.Sin(angle)));
        }
        for(int i=0;i<sides;i++)
        {
            var a=Point(i,front);var b=Point(i+1,front);
            var c=Point(i+1,rear);var d=Point(i,rear);
            Quad(a,b,c,d,(a+b)*.5f-new Vector3(x,-front,radius));
            Tri(new(x,-front,radius),a,b,Vector3.UnitY);
            Tri(new(x,-rear,radius),c,d,-Vector3.UnitY);
        }
    }

    // The two sprites show opposite axes of the same vessel. Cross
    // sections narrow down to the waterline before the deck is capped.
    void Hull(bool alongX,params (float Run,float A,float B)[] stations)
    {
        Vector3 At(float along,float across,float z)=>alongX?new(along,-across,z):new(across,-along,z);
        for(int i=1;i<stations.Length;i++)
        {
            var (a,l,r)=stations[i-1];
            var (b,m,n)=stations[i];
            float c=(l+r)*.5f,d=(m+n)*.5f;
            var al=At(a,l,15);var ar=At(a,r,15);var bl=At(b,m,15);var br=At(b,n,15);
            var cl=At(a,l+(c-l)*.15f,0);var cr=At(a,r+(c-r)*.15f,0);
            var dl=At(b,m+(d-m)*.15f,0);var dr=At(b,n+(d-n)*.15f,0);
            Quad(al,ar,br,bl,Vector3.UnitZ);
            Quad(cl,cr,dr,dl,-Vector3.UnitZ);
            Quad(al,bl,dl,cl,At(0,-1,0));
            Quad(ar,br,dr,cr,At(0,1,0));
            if(i==1)Quad(al,ar,cr,cl,At(-1,0,0));
            if(i==stations.Length-1)Quad(bl,br,dr,dl,At(1,0,0));
        }
    }
}
