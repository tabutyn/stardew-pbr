using System.Numerics;

namespace StardewPBR;

internal static class MarketChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(MarketArt.Parts.All(part=>MarketArt.IsBoat(part.Model) && part.Match(0,0,
            part.Left/16+part.Top/16*MarketArt.TextureColumns) &&
            !part.Contains(part.Right,part.Top) && !part.Contains(part.Left,part.Bottom)),
            "market vessel atlas windows align without absorbing adjacent cells");
        check(!MarketArt.Ink(Design.MarketSubmarine,90,168,30,20,60,143) &&
            !MarketArt.Ink(Design.MarketMermaidShip,935,128,86,49,16,255) &&
            !MarketArt.Ink(Design.MarketPlantBoat,347,28,254,255,255,255) &&
            MarketArt.Ink(Design.MarketPlantBoat,312,28,145,110,76,255),
            "ship ownership excludes water tint, pier planks and neighboring festoon bulbs");
        foreach(var part in MarketArt.Parts)
        {
            int width=part.Right-part.Left,height=part.Bottom-part.Top;
            var mesh=Builder.Make(part.Model,width,height,Designs.Depth(part.Model,width,height,0));
            check(mesh.Radius.Y>=9 && mesh.Radius.Z>=(part.Model==Design.MarketDinghy?6:11) && mesh.Faces.Any(f=>f.Normal.X>.25f) &&
                mesh.Faces.Any(f=>f.Normal.X<-.25f) && mesh.Faces.Any(f=>f.Normal.Z>.5f),
                $"{part.Model} exposes curved sides and a deck to dynamic light");
        }
        check(MarketArt.LanternTile(1,1,926) && MarketArt.LanternTile(1,1,929) &&
            !MarketArt.LanternTile(1,2,1001) && !MarketArt.LanternTile(1,1,782) &&
            MarketArt.LanternInk(1048,194,255) && MarketArt.LanternInk(1000,194,255) && !MarketArt.LanternInk(1000,194,143) &&
            !MarketArt.LanternInk(991,194,255),
            "market floating lanterns group the authored lamp but leave the light spill on the water");
        var lamp=Builder.Make(Design.MarketFloatLantern,16,19,10);
        check(lamp.Hit(8,12,out float lampZ,out _) && lampZ>2 &&
            lamp.Faces.Any(f=>f.Normal.X>.4f) && lamp.Faces.Any(f=>f.Normal.Y<-.4f),
            "the floating lantern has a rounded platform and a raised globe");
        var hull=Builder.Make(Design.MarketMermaidShip,270,111,62);
        check(hull.Faces.Any(f=>f.A.X>219 && f.A.Z<16) &&
            hull.Faces.Where(f=>f.A.X>200).Max(f=>f.A.Z)<20,
            "the mermaid ship cabin leaves the long narrowing foredeck open");
        var sprite=new Sprite(Kind.Transport,100,110,270,111,221,62,Design.MarketMermaidShip);
        var proxy=Proxy.Fit(sprite);
        var siding=MarketArt.HiddenPaint(proxy,new Vector3(245,190,28),0);
        check(siding.X is >=127 and <=146 && siding.Y is >=129 and <=144,
            "unpainted cabin side samples timber without wrapping the painted sign around it");
    }
}
